using System.Collections.Generic;
using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SceneSpeak.App
{
    /// <summary>Sky, sun, weather, ground and grass. Eases towards whatever time and weather the scene asks for.</summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        struct Look
        {
            public Vector4 Top, Horizon, Soil, Sun; public Vector3 Dir; public float Night, Haze, HazeSun, Cloud, Wet, Snow, Wind;
            public static Look Lerp(Look a, Look b, float t) => new Look
            {
                Top = Vector4.Lerp(a.Top, b.Top, t), Horizon = Vector4.Lerp(a.Horizon, b.Horizon, t), Soil = Vector4.Lerp(a.Soil, b.Soil, t), Sun = Vector4.Lerp(a.Sun, b.Sun, t), Dir = Vector3.Slerp(a.Dir, b.Dir, t),
                Night = Mathf.Lerp(a.Night, b.Night, t), Haze = Mathf.Lerp(a.Haze, b.Haze, t), HazeSun = Mathf.Lerp(a.HazeSun, b.HazeSun, t), Cloud = Mathf.Lerp(a.Cloud, b.Cloud, t), Wet = Mathf.Lerp(a.Wet, b.Wet, t), Snow = Mathf.Lerp(a.Snow, b.Snow, t), Wind = Mathf.Lerp(a.Wind, b.Wind, t)
            };
        }

        public Light Sun; public Camera Cam; public PlanarMirror Mirror;
        /// <summary>How brightly lamps burn, 0 to 1.</summary>
        public float Lamps { get; private set; }
        public float Night => now.Night;

        Look now, goal; string lights = "", weather = "clear", ground; Material soil; ParticleSystem rain, snow; GameObject grass; MeshRenderer[] blades; Texture2D prints; byte[] pixels; float flash; string printKey;
        const int Res = 1024; float half = 30; MeshFilter woods, soilMesh; float nextStamp; float floor = 20, floorGoal = 20;

        static Vector3 Aim(float elevation, float azimuth) => -(Quaternion.Euler(elevation, azimuth, 0) * Vector3.forward);

        static Look At(string time)
        {
            var l = new Look { Wind = 1, HazeSun = 1 };
            switch (time)
            {
                case "night": l.Top = new Vector4(.016f, .026f, .068f); l.Horizon = new Vector4(.055f, .075f, .145f); l.Soil = new Vector4(.024f, .024f, .032f); l.Sun = new Vector4(.24f, .33f, .56f); l.Dir = Aim(40, -52); l.Night = 1; l.Haze = .013f; l.HazeSun = 1.5f; break;
                case "dusk": l.Top = new Vector4(.035f, .05f, .14f); l.Horizon = new Vector4(.23f, .17f, .25f); l.Soil = new Vector4(.05f, .04f, .045f); l.Sun = new Vector4(.55f, .30f, .28f); l.Dir = Aim(9, -62); l.Night = .7f; l.Haze = .012f; break;
                case "sunset": l.Top = new Vector4(.13f, .17f, .37f); l.Horizon = new Vector4(.88f, .46f, .26f); l.Soil = new Vector4(.15f, .11f, .09f); l.Sun = new Vector4(3.7f, 1.55f, .55f); l.Dir = Aim(13, -58); l.Night = .22f; l.Haze = .012f; l.HazeSun = 1.3f; break;
                case "morning": l.Top = new Vector4(.15f, .29f, .56f); l.Horizon = new Vector4(.74f, .69f, .64f); l.Soil = new Vector4(.18f, .17f, .14f); l.Sun = new Vector4(3.2f, 2.3f, 1.45f); l.Dir = Aim(24, 48); l.Haze = .008f; l.HazeSun = 1.4f; break;
                default: l.Top = new Vector4(.12f, .27f, .60f); l.Horizon = new Vector4(.52f, .67f, .85f); l.Soil = new Vector4(.20f, .19f, .16f); l.Sun = new Vector4(3.3f, 3.0f, 2.55f); l.Dir = Aim(46, -38); l.Haze = .004f; break;
            }
            return l;
        }

        static Look Target(SceneState s)
        {
            var l = At(s.Time); float grey = s.Weather == "clear" ? 0 : s.Weather == "snow" ? .55f : s.Weather == "fog" ? .6f : s.Weather == "storm" ? .95f : .8f;
            if (grey > 0)
            {
                float y = l.Horizon.x * .3f + l.Horizon.y * .5f + l.Horizon.z * .2f; var flat = new Vector4(y * .94f, y, y * 1.07f) * (s.Weather == "storm" ? .42f : s.Weather == "snow" ? 1.05f : .72f);
                l.Top = Vector4.Lerp(l.Top, flat * .8f, grey); l.Horizon = Vector4.Lerp(l.Horizon, flat, grey); l.Sun *= 1 - grey * .78f; if (l.Night > .5f) { l.Top *= 1.5f; l.Horizon *= 1.5f; l.Soil *= 1.6f; } l.Cloud = grey;
            }
            switch (s.Weather)
            {
                case "rain": l.Wet = 1; l.Haze += .008f; l.Wind = 1.7f; break;
                case "storm": l.Wet = 1; l.Haze += .012f; l.Wind = 3.4f; break;
                case "snow": l.Snow = 1; l.Haze += .005f; l.Wind = .8f; break;
                case "fog": l.Haze = .075f; l.Wind = .3f; break;
                case "cloudy": l.Wind = 1.6f; break;
            }
            return l;
        }

        public void Setup()
        {
            RenderSettings.skybox = new Material(Resources.Load<Shader>("Shaders/Sky")); RenderSettings.fog = false; Cam.clearFlags = CameraClearFlags.Skybox; ScreenEffects.Main = Cam;
            prints = new Texture2D(Res, Res, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp }; pixels = new byte[Res * Res]; prints.SetPixelData(pixels, 0); prints.Apply(); Shader.SetGlobalTexture("_Footprint", prints);
            soil = new Material(Resources.Load<Shader>("Shaders/Ground")); Shader.SetGlobalTexture("_SpkMirror", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_SpkLattice", Nature.Lattice());
            var g = new GameObject("Ground", typeof(MeshFilter), typeof(MeshRenderer)) { layer = 4 }; g.transform.SetParent(transform); soilMesh = g.GetComponent<MeshFilter>(); soilMesh.sharedMesh = Nature.Plane(Nature.Reach + 56, 56); g.GetComponent<MeshRenderer>().sharedMaterial = soil; g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            woods = Nature.MakeWoods(transform); Shader.SetGlobalFloat("_Reach", Nature.Reach); Shader.SetGlobalFloat("_PrintHalf", half); grass = Nature.Grass(transform); blades = grass.GetComponentsInChildren<MeshRenderer>(); grass.SetActive(false); Mirror.HiddenLayer = 4;
            rain = Fx.Rain(transform); snow = Fx.Snow(transform);
            goal = now = At("noon"); Apply();
        }

        public void Show(SceneState s, bool instantly = false)
        {
            goal = Target(s); lights = s.Lights; weather = s.Weather; var g = Ambience.GroundFor(s);
            if (g != ground) { ground = g; soil.SetFloat("_Kind", g == "wood" ? 1 : g == "paving" ? 2 : g == "sand" ? 3 : 0); }
            grass.SetActive(g == "grass" && ScreenEffects.Quality > 0);
            bool water = false; foreach (var o in s.Objects) if (o.Def.Water || o.Type == "fountain" || o.Type == "waterfall" || o.Type == "swimming pool") water = true;
            Mirror.Wanted = water || g == "wood" || s.Weather == "rain" || s.Weather == "storm";
            float far = s.Room; foreach (var o in s.Objects) { var b = o.Bounds; far = Mathf.Max(far, Mathf.Max(-b.Min.X, b.Max.X, Mathf.Max(-b.Min.Z, b.Max.Z)) + 1.5f); }
            floorGoal = Mathf.Clamp(Mathf.Ceil(far), 7, 400); Open(s);
            if (instantly || !Moving || Time.unscaledTime > nextStamp) { nextStamp = Time.unscaledTime + .2f; Stamp(s); } if (instantly) { now = goal; Apply(); }
        }

        /// <summary>Set while something is being dragged, when the ground is allowed to catch up a little later.</summary>
        [System.NonSerialized] public bool Moving;
        /// <summary>How far away the camera is from what it looks at.</summary>
        [System.NonSerialized] public float Sight = 12;
        static readonly float[] Lands = { 44, 60, 80, 105, 140, 185, 245, 310, 365 };

        /// <summary>Moves the hills and the trees on them outwards when the scene has grown, so nothing ends up under a hill.</summary>
        void Open(SceneState s)
        {
            float far = 0, square = 28; foreach (var o in s.Objects) { var b = o.Bounds; float x = Mathf.Max(-b.Min.X, b.Max.X), z = Mathf.Max(-b.Min.Z, b.Max.Z); square = Mathf.Max(square, x, z); var c = o.Position; far = Mathf.Max(far, Mathf.Sqrt(c.X * c.X + c.Z * c.Z) + Mathf.Max(o.Size.X, o.Size.Z) * .55f); }
            float grow = half; while (grow < square + 2) grow *= 1.5f; while (grow > 30 && grow / 1.5f > square + 6) grow /= 1.5f; if (grow != half) { half = grow; printKey = null; Shader.SetGlobalFloat("_PrintHalf", half); }
            int k = 0; while (k < Lands.Length - 1 && Lands[k] < far + 3) k++; if (Lands[k] == Nature.Reach) return;
            Nature.Reach = Lands[k]; Shader.SetGlobalFloat("_Reach", Nature.Reach); Nature.Woods(woods); float edge = Nature.Reach + 56; Destroy(soilMesh.sharedMesh); soilMesh.sharedMesh = Nature.Plane(edge, Mathf.Min(96, (int)(edge * .56f)));
        }

        /// <summary>Marks where objects stand, so displaced ground flattens and grass makes room.</summary>
        void Stamp(SceneState s)
        {
            var key = new System.Text.StringBuilder(); foreach (var o in s.Objects) key.Append(o.Id).Append(o.Position.X).Append(o.Position.Z).Append(o.Yaw).Append(o.Scale).Append(o.Length).Append(o.SupportId).Append(o.Lanes).Append(o.Width).Append(o.Bikes);
            if (key.ToString() == printKey) return; printKey = key.ToString();
            System.Array.Clear(pixels, 0, pixels.Length); float perMetre = Res / (half * 2), Half = half;
            foreach (var o in s.Objects)
            {
                if (o.Position.Y > 0.1f) continue;
                var boxes = o.Def.Flat ? new[] { new SolidBox(o.Position, o.Size * 0.5f, o.Yaw) } : new List<SolidBox>(o.Solids()).FindAll(b => b.Center.Y - b.Half.Y < 0.15f).ToArray();
                bool round = o.Def.Water && !o.Def.Stretches;
                foreach (var b in boxes)
                {
                    float r = Mathf.Sqrt(b.Half.X * b.Half.X + b.Half.Z * b.Half.Z) + .4f; int x0 = (int)((b.Center.X - r + Half) * perMetre), x1 = (int)((b.Center.X + r + Half) * perMetre), z0 = (int)((b.Center.Z - r + Half) * perMetre), z1 = (int)((b.Center.Z + r + Half) * perMetre);
                    for (int z = Mathf.Max(0, z0); z <= Mathf.Min(Res - 1, z1); z++) for (int x = Mathf.Max(0, x0); x <= Mathf.Min(Res - 1, x1); x++)
                    {
                        var p = new Vec3((x + .5f) / perMetre - Half - b.Center.X, 0, (z + .5f) / perMetre - Half - b.Center.Z).Rotated(-b.Yaw);
                        float d = round ? (Mathf.Sqrt(p.X * p.X / (b.Half.X * b.Half.X) + p.Z * p.Z / (b.Half.Z * b.Half.Z)) - .92f) * Mathf.Min(b.Half.X, b.Half.Z) : Mathf.Max(Mathf.Abs(p.X) - b.Half.X, Mathf.Abs(p.Z) - b.Half.Z); byte v = (byte)(Mathf.Clamp01(1 - Mathf.Max(d - .06f, 0) / .22f) * 255); int i = z * Res + x; if (v > pixels[i]) pixels[i] = v;
                    }
                }
            }
            prints.SetPixelData(pixels, 0); prints.Apply();
        }

        void Update()
        {
            if (grass.activeSelf) Follow();
            var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; float shade = Mathf.Clamp(Sight * 1.9f + 18, 60, 260); if (pipe != null && !Application.isEditor && Mathf.Abs(pipe.shadowDistance - shade) > shade * .06f) pipe.shadowDistance = shade;
            floor = Mathf.Lerp(floor, floorGoal, 1 - Mathf.Exp(-4 * Time.deltaTime)); soil.SetFloat("_Extent", floor);
            now = Look.Lerp(now, goal, 1 - Mathf.Exp(-2.2f * Time.deltaTime));
            flash = Mathf.Max(0, flash - Time.deltaTime * 4); if (weather == "storm" && Random.value < Time.deltaTime * .16f) flash = 1;
            Apply();
            bool wet = weather == "rain" || weather == "storm"; Fx.Run(rain, wet, weather == "storm" ? 2600 : 1500); Fx.Run(snow, weather == "snow", 420);
            var at = Cam.transform.position + Vector3.ProjectOnPlane(Cam.transform.forward, Vector3.up).normalized * 8; rain.transform.position = new Vector3(at.x, 11, at.z); snow.transform.position = new Vector3(at.x, 9, at.z);
        }

        /// <summary>Puts every piece of grass at the one of its places that is nearest to where the camera looks.</summary>
        void Follow()
        {
            var eye = Cam.transform.position; var to = Vector3.ProjectOnPlane(Cam.transform.forward, Vector3.up).normalized; var mid = eye + to * Mathf.Min(16, Sight * .6f); const float area = Nature.GrassArea; bool near = eye.y < 45;
            for (int k = 0; k < blades.Length; k++)
            {
                float x = -area / 2 + (k / 8 + .5f) * area / 8, z = -area / 2 + (k % 8 + .5f) * area / 8; var at = new Vector3(Mathf.Round((mid.x - x) / area) * area, 0, Mathf.Round((mid.z - z) / area) * area);
                if (blades[k].transform.position != at) blades[k].transform.position = at; blades[k].enabled = near && (new Vector3(x, 0, z) + at - eye).sqrMagnitude < 42 * 42; // too small to see further away
            }
        }

        void Apply()
        {
            float f = flash > 0 ? flash * (.6f + .4f * Mathf.Sin(flash * 40)) : 0; var bolt = new Vector4(.9f, 1f, 1.3f) * f;
            Shader.SetGlobalVector("_SkyTop", now.Top + bolt * .5f); Shader.SetGlobalVector("_SkyHorizon", now.Horizon + bolt * .6f); Shader.SetGlobalVector("_SkyGround", now.Soil); Shader.SetGlobalVector("_SunCol", now.Sun + bolt * 1.2f);
            Shader.SetGlobalVector("_SunDir", now.Dir.normalized); Shader.SetGlobalVector("_MoonDir", Aim(24, 200)); Shader.SetGlobalFloat("_Night", now.Night); Shader.SetGlobalFloat("_Wet", now.Wet); Shader.SetGlobalFloat("_Snow", now.Snow); Shader.SetGlobalFloat("_Wind", now.Wind); Shader.SetGlobalFloat("_CloudAmount", now.Cloud);
            Shader.SetGlobalFloat("_Haze", now.Haze * Mathf.Min(1, 70 / Mathf.Max(70, Mathf.Max(Sight, Nature.Reach * .6f)))); Shader.SetGlobalFloat("_HazeSun", now.HazeSun); // a wide view stays clear
            Sun.transform.rotation = Quaternion.LookRotation(-now.Dir.normalized); Sun.intensity = 1;
            float want = lights == "on" ? 1 : lights == "off" ? 0 : Mathf.Clamp01(now.Night * 1.3f + now.Cloud * .35f); Lamps = Mathf.MoveTowards(Lamps, want, Time.deltaTime * 1.5f);
        }
    }
}
