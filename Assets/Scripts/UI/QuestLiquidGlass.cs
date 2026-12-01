using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace IslandLife.UI
{
    // Chỉ lấy nền từ camera chính; không thêm camera, không đổi renderer asset hoặc nội dung nhiệm vụ.
    public sealed class QuestLiquidGlass : MonoBehaviour
    {
        public Camera source;
        public int CapturedFrames { get; private set; }
        public Texture Backdrop => backdrop;
        private Material glass, blur;
        private RenderTexture backdrop;
        private RTHandle handle;
        private GlassPass pass;
        private Rect lastPanel;
        public Rect Panel => lastPanel;
        public bool CompareOriginal { get; set; }

        private void Awake()
        {
            var face = Resources.Load<Shader>("IslandLifeUI/QuestLiquidGlass");
            var filter = Resources.Load<Shader>("IslandLifeUI/QuestGlassBlur");
            if (face != null && filter != null && face.isSupported && filter.isSupported)
            {
                glass = new Material(face) { hideFlags = HideFlags.HideAndDontSave };
                blur = new Material(filter) { hideFlags = HideFlags.HideAndDontSave };
                pass = new GlassPass(this);
            }
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != source || pass == null || !isActiveAndEnabled) return;
            int width = Mathf.Max(64, camera.pixelWidth / 3), height = Mathf.Max(64, camera.pixelHeight / 3);
            if (backdrop == null || backdrop.width != width || backdrop.height != height)
            {
                ReleaseBackdrop();
                backdrop = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Nền kính nhiệm vụ • 1/3 độ phân giải",
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                backdrop.Create(); handle = RTHandles.Alloc(backdrop);
                glass.SetTexture("_SceneTex", backdrop);
            }
            blur.SetVector("_Pixel", new Vector4(1f / width, 1f / height, 0, 0));
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        public void Draw(Rect panel, float scale)
        {
            lastPanel = panel;
            if (CompareOriginal)
            {
                GUI.DrawTexture(new Rect(panel.x, panel.y + 3, panel.width, panel.height), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, true, 0, new Color(.02f, .03f, .04f, .33f), 0, 11 * scale);
                GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                    new Color(.052f, .094f, .125f, .94f), 0, 11 * scale);
                return;
            }
            GUI.DrawTexture(new Rect(panel.x, panel.y + 4 * scale, panel.width, panel.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, new Color(.02f, .03f, .04f, .25f), 0, 14 * scale);
            if (glass == null || backdrop == null || CapturedFrames == 0)
            {
                GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                    new Color(.052f, .094f, .125f, .82f), 0, 14 * scale);
                return;
            }
            glass.SetVector("_Panel", new Vector4(panel.x / Screen.width, panel.y / Screen.height,
                panel.width / Screen.width, panel.height / Screen.height));
            glass.SetVector("_Size", new Vector4(panel.width, panel.height, 14 * scale, scale));
            Graphics.DrawTexture(panel, Texture2D.whiteTexture, glass);
        }

        private void ReleaseBackdrop()
        {
            handle?.Release(); handle = null;
            if (backdrop != null) { backdrop.Release(); Destroy(backdrop); backdrop = null; }
        }
        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            ReleaseBackdrop();
            if (glass != null) Destroy(glass);
            if (blur != null) Destroy(blur);
        }

        private sealed class GlassPass : ScriptableRenderPass
        {
            private readonly QuestLiquidGlass owner;
            public GlassPass(QuestLiquidGlass owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (owner.handle == null || resources.isActiveTargetBackBuffer) return;
                var destination = graph.ImportTexture(owner.handle);
                var desc = graph.GetTextureDesc(destination);
                desc.name = "Kính nhiệm vụ • làm mờ ngang"; desc.clearBuffer = false;
                var horizontal = graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(resources.activeColorTexture,
                    horizontal, owner.blur, 0), "Kính nhiệm vụ • ngang");
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(horizontal,
                    destination, owner.blur, 1), "Kính nhiệm vụ • dọc");
                owner.CapturedFrames++;
            }
        }
    }
}
