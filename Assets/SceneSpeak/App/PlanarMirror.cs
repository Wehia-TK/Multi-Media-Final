using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SceneSpeak.App
{
    /// <summary>Draws the scene mirrored in the ground plane into a texture that polished floors, puddles and ponds sample.</summary>
    public sealed class PlanarMirror : MonoBehaviour
    {
        public Camera Main; public bool Wanted; public int HiddenLayer;
        Camera cam; RenderTexture target;

        void Start()
        {
            cam = new GameObject("Mirror camera").AddComponent<Camera>(); cam.transform.SetParent(transform); cam.depth = -10; cam.enabled = false;
            var d = cam.GetUniversalAdditionalCameraData(); d.renderPostProcessing = false; d.renderShadows = false; d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off;
            RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End;
        }

        void OnDestroy() { RenderPipelineManager.beginCameraRendering -= Begin; RenderPipelineManager.endCameraRendering -= End; if (target != null) target.Release(); }

        void Begin(ScriptableRenderContext c, Camera x) { Shader.SetGlobalFloat("_ScreenEffects", x == Main ? 1 : 0); if (x == cam) GL.invertCulling = true; }
        void End(ScriptableRenderContext c, Camera x) { if (x == cam) GL.invertCulling = false; }

        void LateUpdate()
        {
            bool on = Wanted && ScreenEffects.Quality > 0 && Main.transform.position.y > 0.05f;
            cam.enabled = on; Shader.SetGlobalFloat("_MirrorOn", on ? 1 : 0); if (!on) return;
            float s = ScreenEffects.Quality == 2 ? 0.75f : 0.5f; int w = Mathf.Max(64, (int)(Screen.width * s * SteadyFrameRate.Scale)), h = Mathf.Max(64, (int)(Screen.height * s * SteadyFrameRate.Scale));
            if (target == null || target.width != w || target.height != h) { if (target != null) target.Release(); target = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "Mirror" }; cam.targetTexture = target; Shader.SetGlobalTexture("_SpkMirror", target); }
            cam.fieldOfView = Main.fieldOfView; cam.nearClipPlane = Main.nearClipPlane; cam.farClipPlane = Mathf.Clamp(Main.transform.position.y * 2.5f, 90, 240); cam.aspect = Main.aspect; cam.clearFlags = CameraClearFlags.Skybox; cam.cullingMask = Main.cullingMask & ~(1 << HiddenLayer); cam.allowHDR = true;
            var flip = Matrix4x4.identity; flip.m11 = -1; var p = Main.transform.position; var f = Main.transform.forward; var u = Main.transform.up;
            cam.transform.SetPositionAndRotation(new Vector3(p.x, -p.y, p.z), Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z), new Vector3(-u.x, u.y, -u.z)));
            cam.worldToCameraMatrix = Main.worldToCameraMatrix * flip; cam.ResetProjectionMatrix();
            // Move the near plane onto the ground so nothing below it shows.
            var m = cam.worldToCameraMatrix; var n = m.MultiplyVector(Vector3.up).normalized; var at = m.MultiplyPoint(new Vector3(0, 0.05f, 0));
            cam.projectionMatrix = Main.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(at, n)));
        }
    }
}
