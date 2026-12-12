using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FloatingIslandDefense
{
    [DefaultExecutionOrder(30)]
    public sealed class IssumRoomPreview : MonoBehaviour
    {
        public IssumRoomEntrance entrance;
        private static readonly List<IssumRoomPreview> previews = new List<IssumRoomPreview>();
        private static int selectedFrame = -1;
        private static IssumRoomPreview selected;
        private Camera view, previewCamera;
        private Renderer exitBacking, exitLatch;
        private MeshRenderer display;
        private Mesh surface;
        private Material material;
        private RenderTexture texture;
        private float lastVisible;
        private bool captured;
        public int CaptureCount { get; private set; }
        public RenderTexture CurrentView => display != null && display.enabled ? texture : null;

        private void OnEnable() => previews.Add(this);

        private void OnDisable()
        {
            previews.Remove(this);
            if (selected == this) { selected = null; selectedFrame = -1; }
            Hide();
            if (previewCamera != null) Destroy(previewCamera.gameObject);
            if (display != null) Destroy(display.gameObject);
            if (surface != null) Destroy(surface);
            if (material != null) Destroy(material);
            if (texture != null) { texture.Release(); Destroy(texture); }
            previewCamera = null;
            display = null;
            surface = null;
            material = null;
            texture = null;
        }

        private void LateUpdate()
        {
            if (entrance == null || entrance.player == null) return;
            if (entrance.door == null || !entrance.door.IsOpen || entrance.door.IsMoving)
            {
                captured = false;
                Hide();
                return;
            }
            if (view == null) view = entrance.player.GetComponent<IssumDoorInteraction>()?.view;
            if (view == null || IssumRoomEntrance.Active != null)
            {
                Hide();
                return;
            }
            SelectVisible();
            if (selected != this)
            {
                Hide();
                return;
            }
            if (display == null && !Create()) return;
            lastVisible = Time.unscaledTime;
            // Cửa giữ một ảnh ổn định thay vì bật phòng và vẽ thêm camera liên tục.
            if (!captured || texture == null || !texture.IsCreated())
                captured = Render();
            display.enabled = captured;
        }

        private static void SelectVisible()
        {
            if (selectedFrame == Time.frameCount) return;
            selectedFrame = Time.frameCount;
            selected = null;
            float nearest = float.PositiveInfinity;
            foreach (var candidate in previews)
            {
                if (candidate == null || candidate.entrance == null || candidate.view == null) continue;
                var door = candidate.entrance.door;
                if (door == null || door.targetZone == null || !door.IsOpen || door.IsMoving) continue;
                var eye = candidate.view.transform;
                Vector3 center = door.targetZone.bounds.center;
                Vector3 difference = center - eye.position;
                float distance = difference.sqrMagnitude;
                if (distance > 9f || distance >= nearest || Vector3.Dot(eye.forward, difference.normalized) < .45f ||
                    Vector3.Dot(eye.position - center, door.outward) < -.08f) continue;
                nearest = distance;
                selected = candidate;
            }
        }

        private bool Create()
        {
            var shader = Resources.Load<Shader>("IssumDoorwayInterior");
            if (shader == null) { enabled = false; return false; }
            var door = entrance.door;
            var filter = door.first.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) { enabled = false; return false; }
            surface = door.second != null ? GateSurface(door) : DoorSurface(door, filter.sharedMesh);
            if (surface == null) { enabled = false; return false; }
            var item = new GameObject("Interior visible through doorway");
            item.transform.SetParent(door.transform, false);
            item.AddComponent<MeshFilter>().sharedMesh = surface;
            display = item.AddComponent<MeshRenderer>();
            display.shadowCastingMode = ShadowCastingMode.Off;
            display.receiveShadows = false;
            display.enabled = false;
            material = new Material(shader);
            display.sharedMaterial = material;
            var cameraObject = new GameObject("Issum interior preview camera");
            cameraObject.transform.SetParent(door.transform, false);
            previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.enabled = false;
            var cameraData = previewCamera.GetUniversalAdditionalCameraData();
            cameraData.renderShadows = false;
            cameraData.renderPostProcessing = false;
            cameraData.requiresColorOption = CameraOverrideOption.Off;
            cameraData.requiresDepthOption = CameraOverrideOption.Off;
            previewCamera.allowMSAA = false;
            ApplyApertureUV(surface);
            var backing = entrance.room.Find("Exit backing");
            var latch = entrance.room.Find("Exit latch");
            exitBacking = backing != null ? backing.GetComponent<Renderer>() : null;
            exitLatch = latch != null ? latch.GetComponent<Renderer>() : null;
            return true;
        }

        private static void ApplyApertureUV(Mesh mesh)
        {
            var b = mesh.bounds;
            var vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(Mathf.InverseLerp(b.max.x,b.min.x,vertices[i].x),
                    Mathf.InverseLerp(b.min.y,b.max.y,vertices[i].y));
            mesh.uv = uv;
        }

        private static Mesh GateSurface(IssumDoor door)
        {
            float w = door.targetZone.size.x * .48f, h = door.targetZone.size.y * .89f;
            const float z = .035f;
            var mesh = new Mesh { name = "Castle arch opening" };
            mesh.vertices = new[] { new Vector3(-w, .015f, z), new Vector3(w, .015f, z),
                new Vector3(w, h * .76f, z), new Vector3(w * .56f, h, z),
                new Vector3(-w * .56f, h, z), new Vector3(-w, h * .76f, z) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh DoorSurface(IssumDoor door, Mesh leaf)
        {
            var indices = leaf.GetTriangles(0);
            var vertices = leaf.vertices;
            var largest = new[] { -1, -1 };
            var area = new[] { 0f, 0f };
            for (int i = 0; i < indices.Length; i += 3)
            {
                var cross = Vector3.Cross(vertices[indices[i + 1]] - vertices[indices[i]], vertices[indices[i + 2]] - vertices[indices[i]]);
                float measure = cross.sqrMagnitude;
                if (measure > area[0])
                {
                    largest[1] = largest[0]; area[1] = area[0];
                    largest[0] = i; area[0] = measure;
                }
                else if (measure > area[1]) { largest[1] = i; area[1] = measure; }
            }
            if (largest[1] < 0) return null;
            var verts = new Vector3[6];
            Vector3 center = Vector3.zero;
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = door.first.localPosition + vertices[indices[largest[i / 3] + i % 3]];
                center += verts[i] / verts.Length;
            }
            for (int i = 0; i < verts.Length; i++)
                verts[i] = Vector3.Lerp(verts[i], center, .035f) + Vector3.forward * .018f;
            var mesh = new Mesh { name = "Door opening" };
            mesh.vertices = verts;
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private bool Render()
        {
            const int height = 256;
            int width = Mathf.Clamp(Mathf.RoundToInt(height * surface.bounds.size.x / surface.bounds.size.y), 128, 384);
            if (texture == null || texture.width != width || texture.height != height)
            {
                if (texture != null) { texture.Release(); Destroy(texture); }
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Issum interior view" };
                material.SetTexture("_RoomTex", texture);
            }
            var room = entrance.room;
            var interior = entrance.InteriorDoor;
            if (interior == null) return false;
            float aperture = surface.bounds.size.y;
            previewCamera.transform.SetPositionAndRotation(interior.TransformPoint(new Vector3(0,aperture*.5f,-.38f)),
                interior.rotation);
            previewCamera.fieldOfView = Mathf.Clamp(2f*Mathf.Atan(aperture/.76f)*Mathf.Rad2Deg, 55f, 112f);
            previewCamera.aspect = width / (float)height;
            previewCamera.nearClipPlane = .025f;
            previewCamera.farClipPlane = entrance.Upgraded ? 12f : 4f;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(.19f, .15f, .12f);
            previewCamera.cullingMask = view.cullingMask;
            previewCamera.targetTexture = texture;
            previewCamera.allowHDR = false;
            previewCamera.useOcclusionCulling = false;
            var decoration = entrance.ExitDecoration;
            bool decorationWasActive = decoration != null && decoration.activeSelf;
            room.gameObject.SetActive(true);
            if (exitBacking != null) exitBacking.enabled = false;
            if (exitLatch != null) exitLatch.enabled = false;
            // Mặt cửa và biển phía trong không được che ô cửa trong ảnh chụp từ ngoài.
            if (decorationWasActive) decoration.SetActive(false);
            foreach (var cover in entrance.exitCover ?? System.Array.Empty<Renderer>()) if (cover != null) cover.enabled = false;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (!RenderPipeline.SupportsRenderRequest(previewCamera, request)) return false;
                RenderPipeline.SubmitRenderRequest(previewCamera, request);
                CaptureCount++;
                return texture.IsCreated();
            }
            finally
            {
                if (exitBacking != null) exitBacking.enabled = true;
                if (exitLatch != null) exitLatch.enabled = true;
                if (decorationWasActive) decoration.SetActive(true);
                foreach (var cover in entrance.exitCover ?? System.Array.Empty<Renderer>()) if (cover != null) cover.enabled = true;
                if (IssumRoomEntrance.Active != entrance) room.gameObject.SetActive(false);
            }
        }

        private void Hide()
        {
            if (display != null) display.enabled = false;
            if (texture != null && Time.unscaledTime - lastVisible > 2f)
            {
                if (previewCamera != null) previewCamera.targetTexture = null;
                texture.Release();
                Destroy(texture);
                texture = null;
            }
        }
    }
}


