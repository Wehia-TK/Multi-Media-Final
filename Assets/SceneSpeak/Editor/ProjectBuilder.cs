using System.IO;
using System.Linq;
using SceneSpeak.App;
using SceneSpeak.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using SceneView = SceneSpeak.App.SceneView;

namespace SceneSpeak.EditorTools
{
    public static class ProjectBuilder
    {
        const string Root = "Assets/SceneSpeak/", ScenePath = Root + "SceneSpeak.unity";

        [MenuItem("SceneSpeak/1. Rebuild scene")]
        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var panel = Asset(Root + "App/Panel.asset", ScriptableObject.CreateInstance<PanelSettings>);
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "App/Theme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(1600, 900); panel.match = 1;
            EditorUtility.SetDirty(panel); SetUpRendering();

            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.fog = false; // Atmosphere.cs provides both

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(OrbitCamera)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox; cam.fieldOfView = 42; cam.nearClipPlane = 0.1f; cam.farClipPlane = 170; cam.allowHDR = true;
            var camData = cam.GetUniversalAdditionalCameraData(); camData.renderPostProcessing = true; camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1f, 0.95f, 0.87f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48, -35, 0);

            var volume = new GameObject("Post-processing", typeof(Volume)).GetComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = Look();
            var air = new GameObject("Atmosphere", typeof(PlanarMirror), typeof(Atmosphere)).GetComponent<Atmosphere>(); air.Sun = sun; air.Cam = cam; air.Mirror = air.GetComponent<PlanarMirror>(); air.Mirror.Main = cam;

            var app = new GameObject("SceneSpeak", typeof(UIDocument), typeof(SceneView), typeof(VoiceInput), typeof(AppController));
            var doc = app.GetComponent<UIDocument>(); doc.panelSettings = panel;
            var view = app.GetComponent<SceneView>(); view.Air = air;
            var c = app.GetComponent<AppController>(); c.View = view; c.Air = air; c.Voice = app.GetComponent<VoiceInput>(); c.Document = doc; c.Orbit = cam.GetComponent<OrbitCamera>();
            c.Style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "App/Style.uss");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "SceneSpeak"; PlayerSettings.companyName = "Multimedia Final Project";
            PlayerSettings.runInBackground = true; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
            Debug.Log("SceneSpeak scene built.");
        }

        static T Asset<T>(string path, System.Func<T> make) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) { a = make(); AssetDatabase.CreateAsset(a, path); }
            return a;
        }

        /// <summary>Adds the app's own passes to the renderer, turns off URP's occlusion (ours replaces it) and sizes the shadow map.</summary>
        static void SetUpRendering()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            foreach (var f in data.rendererFeatures) if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") f.SetActive(false);
            if (!data.rendererFeatures.Any(f => f is ScreenEffects))
            {
                var f = ScriptableObject.CreateInstance<ScreenEffects>(); f.name = "ScreenEffects"; AssetDatabase.AddObjectToAsset(f, data); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long id);
                var so = new SerializedObject(data); var list = so.FindProperty("m_RendererFeatures"); var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = f; map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id; so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(data);
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset"); rp.shadowDistance = 60; rp.shadowCascadeCount = 3; rp.supportsCameraOpaqueTexture = false; rp.msaaSampleCount = 1; EditorUtility.SetDirty(rp);
        }

        static VolumeProfile Look()
        {
            const string path = Root + "App/Look.asset"; AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path);
            T Put<T>() where T : VolumeComponent { var c = p.Add<T>(true); AssetDatabase.AddObjectToAsset(c, p); return c; }
            var bloom = Put<Bloom>(); bloom.threshold.value = 1.15f; bloom.intensity.value = 0.55f; bloom.scatter.value = 0.62f; bloom.highQualityFiltering.value = false;
            Put<Tonemapping>().mode.value = TonemappingMode.ACES;
            var tone = Put<ColorAdjustments>(); tone.postExposure.value = 0.25f; tone.contrast.value = 6; tone.saturation.value = 6;
            var v = Put<Vignette>(); v.intensity.value = 0.2f; v.smoothness.value = 0.5f;
            EditorUtility.SetDirty(p); return p;
        }

        /// <summary>Compares every imported model with the size and orientation the solver assumes.</summary>
        [MenuItem("SceneSpeak/2. Check models")]
        public static string CheckModels()
        {
            var bad = "";
            foreach (var t in Catalog.Types.Values)
            {
                if (t.Id == "tree" || t.Id == "bush" || t.Id == "pond") continue; // grown or drawn in code
                if (t.Id == "building")
                {
                    foreach (var (id, h) in new[] { ("building_ground", ObjectType.GroundHeight), ("building_floor", ObjectType.FloorHeight), ("building_roof", ObjectType.RoofHeight) })
                    {
                        var part = Resources.Load<GameObject>("Models/" + id); if (part == null) { bad += id + " missing; "; continue; }
                        var x = Object.Instantiate(part); var y = x.GetComponentInChildren<Renderer>().bounds; Object.DestroyImmediate(x); if ((y.size - new Vector3(6, h, 6)).magnitude > 0.02f) bad += $"{id} {y.size:F3}; ";
                    }
                    continue;
                }
                var go = Resources.Load<GameObject>("Models/" + t.Id);
                if (go == null) { bad += t.Id + " missing; "; continue; }
                var i = Object.Instantiate(go); var b = i.GetComponentInChildren<Renderer>().bounds; Object.DestroyImmediate(i);
                var size = SceneView.V(t.Size);
                if ((b.size - size).magnitude > 0.02f || (b.center - new Vector3(0, size.y / 2, 0)).magnitude > 0.02f) bad += $"{t.Id} {b.size:F3} at {b.center:F3}, expected {size:F3}; ";
            }
            // A chair's back must be on the +Z side: the front faces the viewer.
            var chair = Resources.Load<GameObject>("Models/chair"); var inst = Object.Instantiate(chair); var f = inst.GetComponentInChildren<MeshFilter>();
            var top = f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)).Where(v => v.y > 0.7f).Average(v => v.z); Object.DestroyImmediate(inst);
            if (top < 0.1f) bad += $"chair faces the wrong way (back at z={top:F2}); ";
            var message = bad == "" ? "All models match the catalog." : bad;
            Debug.Log(message); return message;
        }

        [MenuItem("SceneSpeak/3. Build Windows app")]
        public static void BuildWindows()
        {
            // One API keeps builds small and fast. The first build, with both APIs and the default font, drew garbled text; this one does not.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            var r = BuildPipeline.BuildPlayer(new[] { ScenePath }, (System.Environment.GetEnvironmentVariable("SCENESPEAK_BUILD") ?? "Builds/SceneSpeak") + "/SceneSpeak.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"Build {r.summary.result}: {r.summary.totalErrors} errors, {r.summary.totalSize / 1048576} MB");
        }
    }
}
