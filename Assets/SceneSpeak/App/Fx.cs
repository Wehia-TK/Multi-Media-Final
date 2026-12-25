using System.Collections.Generic;
using UnityEngine;

namespace SceneSpeak.App
{
    /// <summary>Particle systems: fire, sparks, smoke, spray, rain and snow. All use one procedural shader.</summary>
    public static class Fx
    {
        static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();
        static Material Mat(int mode)
        {
            if (mats.TryGetValue(mode, out var m) && m != null) return m;
            m = new Material(Resources.Load<Shader>("Shaders/Particle")); m.SetFloat("_Mode", mode); if (mode == 0) { m.SetFloat("_Src", 1); m.SetFloat("_Dst", 1); }
            return mats[mode] = m;
        }

        static ParticleSystem Make(string name, Transform parent, Vector3 at, int mode, int max, float rate, Vector2 life, Vector2 speed, Vector2 size, Color from, Color to, float gravity, bool world = true)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(-90, 0, 0); g.SetActive(false);
            var p = g.AddComponent<ParticleSystem>(); var m = p.main; m.maxParticles = max; m.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y); m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y); m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); m.gravityModifier = gravity; m.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var e = p.emission; e.rateOverTime = rate; var c = p.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(from.a, .15f), new GradientAlphaKey(to.a, .6f), new GradientAlphaKey(0, 1) }); c.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Mat(mode); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.SetActive(true); return p;
        }
        static void Cone(ParticleSystem p, float angle, float radius) { var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = angle; s.radius = radius; }
        static void Grow(ParticleSystem p, float a, float b) { var s = p.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, a, 1, b)); }

        public static void Fire(Transform t, Vector3 at, float k, bool smoke = true)
        {
            var f = Make("Flames", t, at, 0, 60, 34, new Vector2(.45f, .95f), new Vector2(.5f, 1.05f) * k, new Vector2(.28f, .5f) * k, new Color(1, .42f, .09f, .9f), new Color(1, .12f, .02f, .5f), 0, false); Cone(f, 7, .11f * k); Grow(f, 1, .25f);
            var s = Make("Sparks", t, at + Vector3.up * .2f * k, 0, 24, 7, new Vector2(.8f, 1.7f), new Vector2(.8f, 1.9f) * k, new Vector2(.02f, .04f) * k, new Color(1, .55f, .15f, 1), new Color(1, .2f, .03f, 1), -.05f); Cone(s, 22, .1f * k); var n = s.noise; n.enabled = true; n.strength = .5f;
            if (smoke) Smoke(t, at + Vector3.up * .5f * k, k * .8f, 5);
        }
        public static void Candle(Transform t, Vector3 at) { var f = Make("Flame", t, at, 0, 10, 14, new Vector2(.3f, .5f), new Vector2(.06f, .1f), new Vector2(.035f, .05f), new Color(1, .55f, .16f, 1), new Color(1, .25f, .04f, .6f), 0, false); Cone(f, 1, .002f); }
        public static void Smoke(Transform t, Vector3 at, float k, float rate)
        {
            var p = Make("Smoke", t, at, 1, 40, rate, new Vector2(2.4f, 4), new Vector2(.35f, .65f) * k, new Vector2(.35f, .6f) * k, new Color(.42f, .42f, .44f, .3f), new Color(.6f, .6f, .62f, .16f), -.01f); Cone(p, 8, .06f * k); Grow(p, .5f, 2.4f); var r = p.rotationOverLifetime; r.enabled = true; r.z = .4f; var v = p.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = .18f; v.y = 0; v.z = .05f;
        }
        /// <summary>The cloud of fine drops at the foot of a waterfall.</summary>
        public static void Mist(Transform t, Vector3 at)
        {
            var p = Make("Mist", t, at, 1, 60, 16, new Vector2(1.6f, 3), new Vector2(.35f, .9f), new Vector2(1.0f, 2.0f), new Color(.86f, .92f, .96f, .20f), new Color(.9f, .94f, .97f, .08f), .01f); Cone(p, 40, 1.3f); Grow(p, .6f, 1.9f);
        }
        public static void Spray(Transform t, Vector3 at)
        {
            var p = Make("Spray", t, at, 3, 420, 330, new Vector2(.75f, .98f), new Vector2(2.5f, 3.1f), new Vector2(.03f, .065f), new Color(.85f, .93f, 1, .75f), new Color(.85f, .93f, 1, .55f), .92f, false); Cone(p, 17, .03f);
        }
        public static ParticleSystem Rain(Transform t)
        {
            var p = Make("Rain", t, Vector3.zero, 2, 2600, 0, new Vector2(.75f, .85f), new Vector2(14, 16), new Vector2(.014f, .024f), new Color(.75f, .82f, .92f, .42f), new Color(.75f, .82f, .92f, .42f), 0); Sheet(p, 30);
            var r = p.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .035f; r.lengthScale = 1; var m = p.main; m.startRotation = 0; return p;
        }
        public static ParticleSystem Snow(Transform t)
        {
            var p = Make("Snow", t, Vector3.zero, 3, 3400, 0, new Vector2(6.5f, 8), new Vector2(1.1f, 1.5f), new Vector2(.03f, .075f), new Color(1, 1, 1, .95f), new Color(1, 1, 1, .95f), 0); Sheet(p, 30); var n = p.noise; n.enabled = true; n.strength = .55f; n.frequency = .3f; return p;
        }
        static void Sheet(ParticleSystem p, float size) { p.transform.localRotation = Quaternion.Euler(90, 0, 0); var s = p.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(size, size, .1f); }
        public static void Run(ParticleSystem p, bool on, float rate) { var e = p.emission; e.rateOverTime = on ? rate : 0; }
    }
}
