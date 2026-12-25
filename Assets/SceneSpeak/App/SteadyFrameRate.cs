using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SceneSpeak.App
{
    /// <summary>
    /// Lowers the resolution of the 3D view when frames take too long and raises it again when there is time to spare.
    /// The interface always stays sharp. Not used in the editor, where it would change the project's settings file.
    /// </summary>
    public sealed class SteadyFrameRate : MonoBehaviour
    {
        public static bool Full; // screenshots are taken at full resolution
        public static float Scale { get; private set; } = 1;
        float time; int frames;

        void Update()
        {
            if (Application.isEditor || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)) return;
            time += Time.unscaledDeltaTime; frames++;
            if (time > 0.5f)
            {
                float rate = frames / time; time = 0; frames = 0;
                if (rate < 28) Scale = Mathf.Max(0.55f, Scale - 0.08f); else if (rate > 40) Scale = Mathf.Min(1, Scale + 0.04f);
            }
            float want = Full ? 1 : Scale; if (Mathf.Abs(asset.renderScale - want) > 0.01f) asset.renderScale = want;
        }
    }
}
