using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace SceneSpeak.App
{
    /// <summary>
    /// Adds the app's own screen-space passes to URP: soft contact-hardening shadows and ambient occlusion before the
    /// scene is shaded, and volumetric light before post-processing. Only the main camera uses them.
    /// </summary>
    public sealed class ScreenEffects : ScriptableRendererFeature
    {
        public static Camera Main;
        /// <summary>0 low, 1 medium, 2 high.</summary>
        public static int Quality = 1;
        public static bool Shadows = true, Occlusion = true, Volumetrics = true; // switched off for comparison pictures

        Material material; ShadePass shade; HazePass haze;

        public override void Create()
        {
            shade = new ShadePass { renderPassEvent = RenderPassEvent.AfterRenderingPrePasses + 1 };
            haze = new HazePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (Main == null || data.cameraData.camera != Main) return;
            if (material == null) { var s = Resources.Load<Shader>("Shaders/Effects"); if (s == null || !s.isSupported) return; material = CoreUtils.CreateEngineMaterial(s); }
            shade.Setup(material); haze.Setup(material);
            renderer.EnqueuePass(shade); if (Volumetrics) renderer.EnqueuePass(haze);
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(material); material = null; }

        abstract class Base : ScriptableRenderPass
        {
            protected Material Mat; static readonly int BlurDir = Shader.PropertyToID("_BlurDir");
            sealed class Data { public TextureHandle Source; public Material Mat; public int Pass; public Vector4 Blur; public bool Clear; }

            public void Setup(Material m) { Mat = m; ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal); }

            protected static TextureHandle Texture(RenderGraph graph, UniversalCameraData cam, string name, GraphicsFormat format, float scale)
            {
                var d = cam.cameraTargetDescriptor; d.msaaSamples = 1; d.depthStencilFormat = GraphicsFormat.None; d.graphicsFormat = format;
                d.width = Mathf.Max(1, (int)(d.width * scale)); d.height = Mathf.Max(1, (int)(d.height * scale));
                return UniversalRenderer.CreateRenderGraphTexture(graph, d, name, false, FilterMode.Bilinear);
            }

            protected void Draw(RenderGraph graph, ContextContainer frame, string name, TextureHandle source, TextureHandle target, int pass, Vector4 blur = default, int global = 0, bool white = false)
            {
                using var b = graph.AddRasterRenderPass<Data>(name, out var d, profilingSampler);
                var r = frame.Get<UniversalResourceData>();
                d.Source = source; d.Mat = Mat; d.Pass = pass; d.Blur = blur; d.Clear = white;
                if (source.IsValid()) b.UseTexture(source);
                if (r.cameraDepthTexture.IsValid()) b.UseTexture(r.cameraDepthTexture);
                if (r.cameraNormalsTexture.IsValid()) b.UseTexture(r.cameraNormalsTexture);
                b.UseAllGlobalTextures(true); b.SetRenderAttachment(target, 0, AccessFlags.ReadWrite); b.AllowGlobalStateModification(true); b.AllowPassCulling(false);
                if (global != 0) b.SetGlobalTextureAfterPass(target, global);
                b.SetRenderFunc(static (Data x, RasterGraphContext c) =>
                {
                    if (x.Clear) { c.cmd.ClearRenderTarget(false, true, Color.white); return; }
                    c.cmd.SetGlobalVector(BlurDir, x.Blur);
                    if (x.Source.IsValid()) Blitter.BlitTexture(c.cmd, x.Source, new Vector4(1, 1, 0, 0), x.Mat, x.Pass); else Blitter.BlitTexture(c.cmd, new Vector4(1, 1, 0, 0), x.Mat, x.Pass);
                });
            }
        }

        sealed class ShadePass : Base
        {
            static readonly int Shadow = Shader.PropertyToID("_SpkShadow"), Ao = Shader.PropertyToID("_SpkAO"), Taps = Shader.PropertyToID("_Taps");

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var cam = frame.Get<UniversalCameraData>(); var light = frame.Get<UniversalLightData>(); var none = TextureHandle.nullHandle;
                Mat.SetInteger(Taps, Quality == 0 ? 8 : Quality == 1 ? 12 : 24);
                Mat.SetFloat("_LightSize", 0.05f); Mat.SetFloat("_AoRadius", 0.9f);
                float ss = Quality == 2 ? 1 : 0.7f, sa = Quality == 2 ? 0.7f : 0.5f;
                Vector4 px = new Vector4(1f / (cam.cameraTargetDescriptor.width), 0, 0.02f, 0), py = new Vector4(0, 1f / (cam.cameraTargetDescriptor.height), 0.02f, 0);
                // Without anything casting shadows URP leaves the shadow map unset, so there is nothing to sample.
                if (Shadows && light.mainLightIndex != -1 && frame.Get<UniversalRenderingData>().cullResults.GetShadowCasterBounds(light.mainLightIndex, out _))
                {
                    var a = Texture(graph, cam, "_SpkShadowA", GraphicsFormat.R8_UNorm, ss); var b = Texture(graph, cam, "_SpkShadowB", GraphicsFormat.R8_UNorm, ss); var c = Texture(graph, cam, "_SpkShadowC", GraphicsFormat.R8_UNorm, 1);
                    Draw(graph, frame, "PCSS", none, a, 0); Draw(graph, frame, "PCSS blur X", a, b, 2, px); Draw(graph, frame, "PCSS blur Y", b, c, 2, py, Shadow);
                }
                else Draw(graph, frame, "No shadows", none, Texture(graph, cam, "_SpkShadowC", GraphicsFormat.R8_UNorm, 1), 0, default, Shadow, true);
                if (Occlusion)
                {
                    var a = Texture(graph, cam, "_SpkAoA", GraphicsFormat.R8_UNorm, sa); var b = Texture(graph, cam, "_SpkAoB", GraphicsFormat.R8_UNorm, sa); var c = Texture(graph, cam, "_SpkAoC", GraphicsFormat.R8_UNorm, 1);
                    Draw(graph, frame, "GTAO", none, a, 1); Draw(graph, frame, "GTAO blur X", a, b, 2, px * new Vector4(1.6f, 1, 1.5f, 0).x); Draw(graph, frame, "GTAO blur Y", b, c, 2, py * 1.6f, Ao);
                }
                else Draw(graph, frame, "No occlusion", none, Texture(graph, cam, "_SpkAoC", GraphicsFormat.R8_UNorm, 1), 1, default, Ao, true);
            }
        }

        sealed class HazePass : Base
        {
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var cam = frame.Get<UniversalCameraData>(); var none = TextureHandle.nullHandle; float s = Quality == 2 ? 0.5f : 0.34f;
                Mat.SetInteger("_Steps", Quality == 0 ? 10 : Quality == 1 ? 16 : 28);
                var a = Texture(graph, cam, "_SpkHazeA", GraphicsFormat.R16G16B16A16_SFloat, s); var b = Texture(graph, cam, "_SpkHazeB", GraphicsFormat.R16G16B16A16_SFloat, s); var c = Texture(graph, cam, "_SpkHazeC", GraphicsFormat.R16G16B16A16_SFloat, s);
                Vector4 px = new Vector4(1f / (cam.cameraTargetDescriptor.width * s), 0, 0.2f, 0), py = new Vector4(0, 1f / (cam.cameraTargetDescriptor.height * s), 0.2f, 0);
                Draw(graph, frame, "Volumetric light", none, a, 3); Draw(graph, frame, "Volumetric blur X", a, b, 2, px); Draw(graph, frame, "Volumetric blur Y", b, c, 2, py);
                Draw(graph, frame, "Volumetric composite", c, frame.Get<UniversalResourceData>().activeColorTexture, 4);
            }
        }
    }
}
