using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using IslandSurvival.Interaction;

namespace IslandSurvival.Player
{
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.Camera))]
    [DefaultExecutionOrder(-100)]
    public sealed class IssumFirstPersonView : MonoBehaviour
    {
        public PlayerController player;
        public Transform mapRoot;
        public Transform spawn;
        public float sensitivity = 2f;
        [Range(30f, 89f)] public float pitchLimit = 85f;
        public int hiddenPlayerLayer = 2;
        public Vector3 eyeLocalPosition;
        public bool enforceFirstPersonOnPlay = true;
        public bool externalMenu;
        private float _pitch, _yaw;
        private UnityEngine.Camera _camera;
        private CharacterController _capsule;
        private InteractionSystem _interaction;
        private CursorLockMode _previousLock;
        private bool _previousVisibility;
        private readonly RuntimeReport _report = new RuntimeReport();
        private float _nextReport;
        private IssumVillageCamera _villageCamera;
        public float LookYaw => _yaw;
        public float LookPitch => _pitch;
        public Quaternion AimRotation => Quaternion.Euler(_pitch,_yaw,0f);
        public Vector3 EyeWorldPosition => player != null ?
            player.transform.TransformPoint(eyeLocalPosition) + Vector3.up*SwimBob() : transform.position;
        public IssumVillageCamera VillageCamera => _villageCamera;

        [Serializable] private sealed class RuntimeReport
        {
            public bool actualPlayMode, configurationPassed, groundedObserved, noTerrainObserved;
            public int framesObserved, movementInputFrames, actualMovementFrames, mouseInputFrames, jumpRequests, jumpTakeoffs;
            public int mapMeshRenderers, errorsDuringObservation, enabledCameras, enabledListeners;
            public float eyeOffsetError, capsuleHeight, capsuleRadius;
            public string activeCamera;
            public string timestampUtc, scene, note = "Input counters are observations during user play, not synthetic automated input tests. Zero observations mean untested, not passed.";
            public List<string> errors = new List<string>();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            _previousLock = Cursor.lockState;
            _previousVisibility = Cursor.visible;
            _camera = GetComponent<UnityEngine.Camera>();
            _villageCamera = GetComponent<IssumVillageCamera>();
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (player == null) { enabled = false; return; }
            _capsule = player.GetComponent<CharacterController>();
            _interaction = player.GetComponent<InteractionSystem>();
            if(mapRoot==null)
                foreach(var root in gameObject.scene.GetRootGameObjects())if(root.name=="IssumTown"){mapRoot=root.transform;break;}
            if(eyeLocalPosition.y<=0f&&_capsule!=null)eyeLocalPosition=_capsule.center+Vector3.up*(_capsule.height*.4f);
            if(enforceFirstPersonOnPlay)
            {
                foreach(var root in gameObject.scene.GetRootGameObjects())
                {
                    foreach(var camera in root.GetComponentsInChildren<UnityEngine.Camera>(true))
                        if(camera!=_camera){camera.enabled=false;if(camera.CompareTag("MainCamera"))camera.tag="Untagged";}
                    foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))listener.enabled=listener.gameObject==gameObject;
                }
                _camera.enabled=true;_camera.orthographic=false;_camera.tag="MainCamera";_camera.depth=1;_camera.targetTexture=null;_camera.targetDisplay=0;
                _camera.ResetWorldToCameraMatrix();_camera.ResetProjectionMatrix();
            }
            transform.SetParent(player.transform,false);transform.localPosition=eyeLocalPosition;transform.localRotation=Quaternion.identity;transform.localScale=Vector3.one;
            _yaw = player.transform.eulerAngles.y;
            _pitch = 0f;
            _report.actualPlayMode = true;
            _report.scene = gameObject.scene.path;
            Application.logMessageReceived += ObserveLog;
            SetCursor(true);
        }

        public void AlignYaw(float yaw)
        {
            _yaw = Mathf.Repeat(yaw, 360f);
            if (_villageCamera != null) _villageCamera.Snap();
        }

        private static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            if (IslandLife.CoastalFieldNotes.BlocksGameplayInput) return;
            if (externalMenu && IslandLife.UI.IslandWorldMap.BlocksGameplayInput) return;
            if (player == null || !Application.isPlaying) return;
            if (Input.GetKeyDown(KeyCode.Escape)) SetCursor(false);
            else if (Input.GetMouseButtonDown(0) && Application.isFocused && (!externalMenu || Time.timeScale > 0f) && !IslandLife.UI.IslandWorldMap.BlocksGameplayInput && !(externalMenu && Input.GetKey(KeyCode.LeftAlt))) SetCursor(true);
            bool controlling = Cursor.lockState == CursorLockMode.Locked && Application.isFocused && Time.timeScale > 0f;
            if (controlling)
            {
                float x = Input.GetAxisRaw("Mouse X"), y = Input.GetAxisRaw("Mouse Y");
                _yaw = Mathf.Repeat(_yaw + x * sensitivity, 360f);
                _pitch = Mathf.Clamp(_pitch - y * sensitivity, -pitchLimit, pitchLimit);
                if (_villageCamera == null || !_villageCamera.FollowMovement)
                    player.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                if (Mathf.Abs(x) + Mathf.Abs(y) > .001f) _report.mouseInputFrames++;
                if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) + Mathf.Abs(Input.GetAxisRaw("Vertical")) > .01f) _report.movementInputFrames++;
                if (Input.GetKeyDown(KeyCode.Space)) _report.jumpRequests++;
            }
            _report.framesObserved++;
            if (_capsule != null && _capsule.isGrounded) _report.groundedObserved = true;
            if (player.CurrentPlanarSpeed > .06f) _report.actualMovementFrames++;
            _report.jumpTakeoffs = player.FirstPersonJumpTakeoffs;
            if (!externalMenu && Time.unscaledTime >= _nextReport)
            {
                _nextReport = Time.unscaledTime + 2f;
                SaveReport();
            }
        }

        private void LateUpdate()
        {
            if (player == null || !enforceFirstPersonOnPlay || _villageCamera != null) return;
            transform.localPosition = eyeLocalPosition + Vector3.up*SwimBob();
        }

        private float SwimBob() => player != null && player.IsSwimming ?
            Mathf.Sin(Time.time*(player.IsMoving?5.1f:2.4f))*.0065f : 0f;

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Application.isPlaying) SetCursor(false);
        }

        private void ObserveLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            _report.errorsDuringObservation++;
            if (_report.errors.Count < 20) _report.errors.Add(message + "\n" + stack);
        }

        private void SaveReport(bool refreshConfiguration=true)
        {
            try
            {
                _report.timestampUtc = DateTime.UtcNow.ToString("O");
                if(refreshConfiguration && mapRoot!=null && gameObject.scene.isLoaded)
                {
                _report.mapMeshRenderers = mapRoot.GetComponentsInChildren<MeshRenderer>(true).Length + mapRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                _report.noTerrainObserved = UnityEngine.Object.FindObjectsByType<Terrain>().Length == 0;
                _report.configurationPassed = player != null && player.firstPersonControls && _capsule != null && _capsule.enabled &&
                    _camera != null && _camera.enabled && !_camera.orthographic && transform.parent == player.transform &&
                    _camera.CompareTag("MainCamera") && (externalMenu ? _report.mapMeshRenderers >= 637 : _report.mapMeshRenderers == 637) &&
                    _report.noTerrainObserved && Vector3.Distance(transform.localPosition,eyeLocalPosition)<.001f;
                _report.eyeOffsetError=Vector3.Distance(transform.localPosition,eyeLocalPosition);
                _report.capsuleHeight=_capsule!=null?_capsule.height:0f;_report.capsuleRadius=_capsule!=null?_capsule.radius:0f;
                _report.enabledCameras=0;_report.enabledListeners=0;
                foreach(var root in gameObject.scene.GetRootGameObjects())
                {
                    foreach(var camera in root.GetComponentsInChildren<UnityEngine.Camera>(true))if(camera.isActiveAndEnabled){_report.enabledCameras++;_report.activeCamera=camera.name;}
                    foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))if(listener.isActiveAndEnabled)_report.enabledListeners++;
                }
                _report.configurationPassed &= _report.enabledCameras==1&&_report.enabledListeners==1;
                }
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../SketchfabReports"));
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "FPSRuntimeObservation.json"), JsonUtility.ToJson(_report, true));
            }
            catch (IOException) { /* A read-only player build must still be playable. */ }
            catch (UnauthorizedAccessException) { }
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= ObserveLog;
            if (!Application.isPlaying || player == null) return;
            if (!externalMenu) SaveReport(false);
            Cursor.lockState = _previousLock;
            Cursor.visible = _previousVisibility;
        }

        private void OnGUI()
        {
            if (!Application.isPlaying) return;
            var oldColor = GUI.color;
            GUI.color = Color.white;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                GUI.DrawTexture(new Rect(Screen.width * .5f - 2, Screen.height * .5f - 2, 4, 4), Texture2D.whiteTexture);
                if (_interaction != null && _interaction.HasInteractable)
                    GUI.Label(new Rect(Screen.width * .5f - 230, Screen.height * .5f + 28, 460, 70), _interaction.CurrentPrompt);
            }
            else if (!externalMenu) GUI.Box(new Rect(20, 20, 440, 52), "Click Game view to look around. Esc releases the cursor.\nWASD: move | Mouse: look | Space: jump | E: interact");
            GUI.color = oldColor;
        }
    }
}

