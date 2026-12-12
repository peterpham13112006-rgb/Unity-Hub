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
        private float lastVisible, nextCapture;
        private bool captured;
        private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        private readonly List<bool> rendererStates = new List<bool>();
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
            if (entrance == null || !entrance.enabled || entrance.player == null)
            {
                Hide();
                return;
            }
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
            // Only the nearest visible doorway renders; its perspective follows the actual
            // camera, including the offset in third person, rather than a fixed photograph.
            if (!captured || texture == null || !texture.IsCreated() || Time.unscaledTime >= nextCapture)
            {
                captured = Render();
                nextCapture = Time.unscaledTime + .05f;
            }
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
                if (candidate == null || candidate.entrance == null || !candidate.entrance.enabled) continue;
                if (candidate.view == null)
                    candidate.view = candidate.entrance.player != null
                        ? candidate.entrance.player.GetComponent<IssumDoorInteraction>()?.view : null;
                if (candidate.view == null) continue;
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
            if (door.first == null || door.targetZone == null || entrance.room == null) return false;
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
            float largest = 0f, facing = 0f;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var cross = Vector3.Cross(vertices[indices[i + 1]] - vertices[indices[i]], vertices[indices[i + 2]] - vertices[indices[i]]);
                if (Mathf.Abs(cross.z) <= largest) continue;
                largest = Mathf.Abs(cross.z);
                facing = Mathf.Sign(cross.z);
            }
            if (largest <= .00000001f) return null;
            // Use the whole front silhouette. Picking only the two largest triangles could
            // select opposite sides of the leaf and leave a distorted/half-filled opening.
            var verts = new List<Vector3>();
            var triangles = new List<int>();
            var bounds = leaf.bounds;
            Vector3 center = door.first.localPosition + bounds.center;
            float plane = door.targetZone.center.z + .018f;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var cross = Vector3.Cross(vertices[indices[i + 1]] - vertices[indices[i]], vertices[indices[i + 2]] - vertices[indices[i]]);
                if (cross.z * facing <= 0f || Mathf.Abs(cross.z) < cross.magnitude * .75f) continue;
                for (int j = 0; j < 3; j++)
                {
                    Vector3 point = Vector3.Lerp(door.first.localPosition + vertices[indices[i + j]], center, .015f);
                    point.z = plane;
                    triangles.Add(verts.Count);
                    verts.Add(point);
                }
            }
            if (verts.Count == 0) return null;
            var mesh = new Mesh { name = "Door opening" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private bool Render()
        {
            const int height = 512;
            int width = Mathf.Clamp(Mathf.RoundToInt(height * surface.bounds.size.x / surface.bounds.size.y), 256, 512);
            if (texture == null || texture.width != width || texture.height != height)
            {
                if (texture != null) { texture.Release(); Destroy(texture); }
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Issum interior view" };
                material.SetTexture("_RoomTex", texture);
            }
            var room = entrance.room;
            var interior = entrance.InteriorDoor;
            if (interior == null) return false;
            var bounds = surface.bounds;
            Vector3 eye = entrance.door.transform.InverseTransformPoint(view.transform.position);
            eye = new Vector3(-eye.x, eye.y, bounds.center.z - eye.z);
            // The outside frame faces out; the inside frame faces into the room. A half
            // turn maps the viewer and reverses horizontal UVs without mirroring furniture.
            if (!IssumPortalProjection.Configure(previewCamera, interior.TransformPoint(eye),
                interior.TransformPoint(new Vector3(-bounds.max.x, bounds.min.y, 0)),
                interior.TransformPoint(new Vector3(-bounds.min.x, bounds.min.y, 0)),
                interior.TransformPoint(new Vector3(-bounds.max.x, bounds.max.y, 0)), 32f)) return false;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(.19f, .15f, .12f);
            previewCamera.cullingMask = view.cullingMask;
            previewCamera.targetTexture = texture;
            previewCamera.allowHDR = false;
            previewCamera.useOcclusionCulling = false;
            var decoration = entrance.ExitDecoration;
            bool decorationWasActive = decoration != null && decoration.activeSelf;
            bool roomWasActive = room.gameObject.activeSelf;
            room.gameObject.SetActive(true);
            hiddenRenderers.Clear();
            rendererStates.Clear();
            HideForCapture(exitBacking);
            HideForCapture(exitLatch);
            // Mặt cửa và biển phía trong không được che ô cửa trong ảnh chụp từ ngoài.
            if (decorationWasActive) decoration.SetActive(false);
            foreach (var cover in entrance.exitCover ?? System.Array.Empty<Renderer>()) HideForCapture(cover);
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
                for (int i = 0; i < hiddenRenderers.Count; i++)
                    if (hiddenRenderers[i] != null) hiddenRenderers[i].enabled = rendererStates[i];
                if (decorationWasActive) decoration.SetActive(true);
                if (!roomWasActive && IssumRoomEntrance.Active != entrance) room.gameObject.SetActive(false);
            }
        }

        private void HideForCapture(Renderer item)
        {
            if (item == null || hiddenRenderers.Contains(item)) return;
            hiddenRenderers.Add(item);
            rendererStates.Add(item.enabled);
            item.enabled = false;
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

    // A rectangular opening must project to all four texture corners at every eye position.
    // A symmetric FOV camera cannot do this when the player moves sideways or changes view.
    internal static class IssumPortalProjection
    {
        internal static bool Configure(Camera camera, Vector3 eye, Vector3 bottomLeft,
            Vector3 bottomRight, Vector3 topLeft, float far)
        {
            Vector3 right = bottomRight - bottomLeft;
            Vector3 up = topLeft - bottomLeft;
            float width = right.magnitude, height = up.magnitude;
            if (width < .001f || height < .001f) return false;
            right /= width;
            up /= height;
            Vector3 forward = Vector3.Cross(right, up).normalized;
            Vector3 offset = bottomLeft - eye;
            float distance = Vector3.Dot(offset, forward);
            if (distance < .012f || !float.IsFinite(distance)) return false;
            // Clip at the doorway, so the backs of facade walls never cover the room.
            float near = distance + .002f;
            far = Mathf.Max(far, near + 2f);
            float left = Vector3.Dot(offset, right) * near / distance;
            float bottom = Vector3.Dot(offset, up) * near / distance;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(forward, up));
            camera.nearClipPlane = near;
            camera.farClipPlane = far;
            camera.orthographic = false;
            camera.projectionMatrix = Matrix4x4.Frustum(left, left + width * near / distance,
                bottom, bottom + height * near / distance, near, far);
            return true;
        }
    }
}


