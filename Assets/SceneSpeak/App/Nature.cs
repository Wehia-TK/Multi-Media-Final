using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace SceneSpeak.App
{
    /// <summary>Everything grown in code: fractal trees, bushes, grass, their leaf and blade masks, and the water flow map.</summary>
    public static class Nature
    {
        sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Color> C = new List<Color>(); public readonly List<Vector2> U = new List<Vector2>(), Root = new List<Vector2>(); public readonly List<int>[] I;
            public Builder(int parts) { I = new List<int>[parts]; for (int k = 0; k < parts; k++) I[k] = new List<int>(); }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, subMeshCount = I.Length }; m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, U); if (Root.Count > 0) m.SetUVs(1, Root);
                for (int k = 0; k < I.Length; k++) m.SetTriangles(I[k], k); m.RecalculateBounds(); m.UploadMeshData(false); return m;
            }
        }
        static float F(Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ---- fractal trees ----

        static readonly Dictionary<int, Mesh> trees = new Dictionary<int, Mesh>(), bushes = new Dictionary<int, Mesh>();
        public const int Variants = 6;

        /// <summary>
        /// A branch splits into smaller copies of itself: each child is turned by the golden angle, bent outwards, shortened
        /// and thinned (the thickness follows da Vinci's rule, so cross-sections add up). The last levels carry leaf cards.
        /// </summary>
        public static Mesh Tree(int seed)
        {
            seed = Math.Abs(seed) % Variants; if (trees.TryGetValue(seed, out var done) && done != null) return done;
            var rnd = new Random(seed * 97 + 13); var b = new Builder(2); var tips = new List<(Vector3 p, Vector3 d)>(); bool tall = seed % 3 == 2; float turn = F(rnd, 0, 360);
            void Branch(Vector3 p, Vector3 d, float len, float r, int level)
            {
                const int rings = 3; int sides = level < 2 ? 9 : level < 4 ? 6 : 4; int first = b.V.Count; var side = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; float r1 = r * .72f; var bend = new Vector3(F(rnd, -1, 1), .55f, F(rnd, -1, 1)) * (level == 0 ? .05f : .16f);
                for (int k = 0; k <= rings; k++)
                {
                    float t = k / (float)rings; float rr = Mathf.Lerp(r, r1, t) * (level == 0 && k == 0 ? 1.55f : 1); var fwd = Vector3.Cross(side, d).normalized;
                    for (int s = 0; s <= sides; s++) { float a = s * Mathf.PI * 2 / sides; var n = side * Mathf.Cos(a) + fwd * Mathf.Sin(a); b.V.Add(p + n * rr); b.N.Add(n); b.C.Add(new Color(0, 1, 0, 1 - Mathf.Clamp01((p.y - .4f) / 3.6f) * .55f)); b.U.Add(new Vector2(s / (float)sides, p.y)); }
                    if (k < rings) { p += d * len / rings; d = (d + bend / rings * 1.6f).normalized; side = Vector3.ProjectOnPlane(side, d).normalized; }
                }
                for (int k = 0; k < rings; k++) for (int s = 0; s < sides; s++) { int i = first + k * (sides + 1) + s, j = i + sides + 1; b.I[0].AddRange(new[] { i, i + 1, j, i + 1, j + 1, j }); }
                if (level >= 4) tips.Add((p, d)); if (level == 5) return; if (level == 3) tips.Add((p, d));
                int kids = level == 0 ? 4 : level == 1 ? 3 : 2 + (rnd.NextDouble() < .35 ? 1 : 0); float spread = level == 0 ? (tall ? 27 : 42) : tall ? 28 : 35;
                for (int k = 0; k < kids; k++)
                {
                    turn += 137.5f; bool lead = k == 0 && level < 2; var axis = Quaternion.AngleAxis(turn, d) * Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized;
                    Branch(p, Quaternion.AngleAxis(lead ? spread * .25f : spread * F(rnd, .75f, 1.2f), axis) * d, len * F(rnd, .66f, .82f) * (level == 0 ? .52f : 1), r1 * Mathf.Pow(1f / kids, .42f), level + 1);
                }
            }
            Branch(new Vector3(0, -.05f, 0), Vector3.up, 1.75f, .13f, 0);
            Crown(b, 1, rnd, tips, 7, .34f, .56f);
            return trees[seed] = Fit(b, new Vector3(2.2f, 4, 2.2f), "Fractal tree " + seed, 1.7f);
        }

        /// <summary>Alpha-masked cards with normals that point away from the crown's middle, so it shades as one soft volume.</summary>
        static void Crown(Builder b, int part, Random rnd, List<(Vector3 p, Vector3 d)> tips, int each, float small, float large)
        {
            var mid = Vector3.zero; foreach (var t in tips) mid += t.p; mid /= Mathf.Max(1, tips.Count); float reach = .01f; foreach (var t in tips) reach = Mathf.Max(reach, (t.p - mid).magnitude); mid.y -= reach * .25f;
            each = Mathf.Max(1, Mathf.Min(each, 1500 / Mathf.Max(1, tips.Count)));
            foreach (var t in tips) for (int k = 0; k < each; k++)
            {
                var p = t.p + new Vector3(F(rnd, -1, 1), F(rnd, -.8f, 1), F(rnd, -1, 1)) * reach * .17f; float s = F(rnd, small, large) * .5f; var look = Quaternion.Euler(F(rnd, -60, 60), F(rnd, 0, 360), F(rnd, 0, 360)); var x = look * Vector3.right * s; var y = look * Vector3.up * s; float dist = Mathf.Clamp01((p - mid).magnitude / reach); float hue = F(rnd, 0, 1);
                int i = b.V.Count; int q = rnd.Next(4); var o = new Vector2(q % 2, q / 2) * .5f;
                for (int c = 0; c < 4; c++) { float cx = c == 1 || c == 2 ? 1 : -1, cy = c >= 2 ? 1 : -1; var v = p + x * cx + y * cy; b.V.Add(v); b.N.Add(((v - mid).normalized + Vector3.up * .25f).normalized); b.C.Add(new Color(hue, Mathf.Clamp01(.25f + dist * .8f + (p.y - mid.y) / reach * .15f), 0, .25f)); b.U.Add(o + new Vector2(cx * .5f + .5f, cy * .5f + .5f) * .5f); }
                b.I[part].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }

        /// <summary>Scales the plant into the box the solver uses, keeping the trunk upright and centred.</summary>
        static Mesh Fit(Builder b, Vector3 size, string name, float from)
        {
            float w = .01f, h = .01f; foreach (var v in b.V) { h = Mathf.Max(h, v.y); w = Mathf.Max(w, Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z))); }
            // A few stray twigs shouldn't shrink the whole crown, so scale by the bulk of it and pull the strays in.
            var spread = new List<float>(); foreach (var v in b.V) spread.Add(Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z))); spread.Sort(); w = Mathf.Max(.01f, spread[(int)(spread.Count * .93f)]);
            float kx = size.x / 2 / w, ky = size.y / h, hx = size.x / 2; for (int i = 0; i < b.V.Count; i++) { var v = b.V[i]; float k = Mathf.Lerp(1, kx, from <= 0 ? 1 : Mathf.Clamp01(v.y / from)); b.V[i] = new Vector3(Mathf.Clamp(v.x * k, -hx, hx), v.y * ky, Mathf.Clamp(v.z * k, -hx, hx)); }
            return b.Make(name);
        }

        public static Mesh Bush(int seed)
        {
            seed = Math.Abs(seed) % Variants; if (bushes.TryGetValue(seed, out var done) && done != null) return done;
            var rnd = new Random(seed * 31 + 5); var b = new Builder(1); var tips = new List<(Vector3, Vector3)>();
            for (int k = 0; k < 70; k++) { float a = k * 2.39996f, y = (k + .5f) / 70, r = Mathf.Sqrt(1 - y * y * .92f); var n = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); tips.Add((Vector3.Scale(n, new Vector3(.36f, .5f, .36f)) * F(rnd, .72f, 1) + Vector3.up * .08f, n)); }
            Crown(b, 0, rnd, tips, 4, .17f, .27f); return bushes[seed] = Fit(b, new Vector3(.95f, .7f, .95f), "Bush " + seed, 0);
        }

        /// <summary>Simple trees on the surrounding hills, merged into one mesh. The height formula repeats the one in Ground.shader.</summary>
        public static void Woods(MeshFilter into)
        {
            var rnd = new Random(21); var b = new Builder(2); int many = (int)Mathf.Min(1100, 420 * (Reach + 28) / 72); float bigger = 1 + (Reach - 44) * .003f;
            for (int k = 0; k < many; k++)
            {
                float a = F(rnd, 0, 6.283f), r = Reach + Mathf.Lerp(3, 53, Mathf.Sqrt((float)rnd.NextDouble())); var p = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); if (Mathf.PerlinNoise(p.x * .045f + 9, p.y * .045f + 9) < .43f) continue;
                float y = Hills(p) - .2f, h = F(rnd, 4.5f, 8.5f) * bigger, w = h * F(rnd, .28f, .38f); var root = new Vector3(p.x, y, p.y); float hue = F(rnd, 0, 1);
                int i = b.V.Count; for (int s = 0; s < 4; s++) { float t = s * 1.5708f; var n = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)); b.V.Add(root + n * h * .03f); b.V.Add(root + n * h * .015f + Vector3.up * h * .5f); for (int q = 0; q < 2; q++) { b.N.Add(n); b.C.Add(new Color(0, 1, 0, 1)); b.U.Add(Vector2.zero); } }
                for (int s = 0; s < 4; s++) { int x = i + s * 2, z = i + (s + 1) % 4 * 2; b.I[0].AddRange(new[] { x, x + 1, z, z, x + 1, z + 1 }); }
                var mid = root + Vector3.up * h * .64f;
                for (int c = 0; c < 22; c++)
                {
                    var d = UnityVector(rnd); var at = mid + Vector3.Scale(d, new Vector3(w, h * .33f, w)) * F(rnd, .55f, .95f); var look = Quaternion.Euler(F(rnd, -50, 50), F(rnd, 0, 360), F(rnd, 0, 360)); float s = h * F(rnd, .16f, .25f); int j = b.V.Count, q = rnd.Next(4); var o = new Vector2(q % 2, q / 2) * .5f;
                    for (int e = 0; e < 4; e++) { float cx = e == 1 || e == 2 ? 1 : -1, cy = e >= 2 ? 1 : -1; var v = at + look * new Vector3(cx * s, cy * s, 0); b.V.Add(v); b.N.Add(((v - mid).normalized + Vector3.up * .3f).normalized); b.C.Add(new Color(hue, Mathf.Clamp01(.5f + d.y * .5f), 0, 1)); b.U.Add(o + new Vector2(cx * .5f + .5f, cy * .5f + .5f) * .5f); }
                    b.I[1].AddRange(new[] { j, j + 2, j + 1, j, j + 3, j + 2 });
                }
            }
            if (into.sharedMesh != null) UnityEngine.Object.Destroy(into.sharedMesh); into.sharedMesh = b.Make("Woods");
        }

        public static MeshFilter MakeWoods(Transform parent)
        {
            var g = new GameObject("Woods", typeof(MeshFilter), typeof(MeshRenderer)) { layer = 4 }; g.transform.SetParent(parent); var shader = Resources.Load<Shader>("Shaders/Surface");
            var trunk = new Material(shader); trunk.SetColor("_BaseColor", new Color(.25f, .17f, .12f)); var leaves = new Material(shader); leaves.SetFloat("_Pattern", 6); leaves.SetFloat("_Cull", 0); leaves.SetTexture("_LeafTex", LeafMask()); leaves.SetColor("_BaseColor", new Color(.22f, .36f, .14f)); leaves.renderQueue = 2450;
            var m = g.GetComponent<MeshRenderer>(); m.sharedMaterials = new[] { trunk, leaves }; m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var f = g.GetComponent<MeshFilter>(); Woods(f); return f;
        }
        static Vector3 UnityVector(Random r) { float y = F(r, -.8f, 1), a = F(r, 0, 6.283f), s = Mathf.Sqrt(Mathf.Max(0, 1 - y * y)); return new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s); }
        static float Fract(float x) => x - Mathf.Floor(x);
        /// <summary>The random values behind the shaders' noise, as a repeating table.</summary>
        public static Texture2D Lattice()
        {
            var t = new Texture2D(256, 256, TextureFormat.RFloat, false, true) { name = "Noise lattice", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat }; var d = new float[65536];
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) d[y * 256 + x] = Hash(new Vector2(x, y)); t.SetPixelData(d, 0); t.Apply(false, true); return t;
        }
        static float Hash(Vector2 p) { p = new Vector2(Mathf.Repeat(p.x, 256), Mathf.Repeat(p.y, 256)); var q = new Vector3(Fract(p.x * .1031f), Fract(p.y * .1031f), Fract(p.x * .1031f)); float d = q.x * (q.y + 33.33f) + q.y * (q.z + 33.33f) + q.z * (q.x + 33.33f); q += Vector3.one * d; return Fract((q.x + q.y) * q.z); }
        static float Noise(Vector2 p) { var i = new Vector2(Mathf.Floor(p.x), Mathf.Floor(p.y)); var f = p - i; f = new Vector2(f.x * f.x * (3 - 2 * f.x), f.y * f.y * (3 - 2 * f.y)); return Mathf.Lerp(Mathf.Lerp(Hash(i), Hash(i + Vector2.right), f.x), Mathf.Lerp(Hash(i + Vector2.up), Hash(i + Vector2.one), f.x), f.y); }
        static float Fbm(Vector2 p) { float a = .5f, s = 0; for (int i = 0; i < 4; i++) { s += a * Noise(p); p = new Vector2(1.6f * p.x + 1.2f * p.y, -1.2f * p.x + 1.6f * p.y); a *= .5f; } return s; }
        /// <summary>How far from the middle the hills begin. Grows with the scene, so there is always open land to build on.</summary>
        public static float Reach = 44;
        public static float Hills(Vector2 p) { float t = Mathf.Clamp01((p.magnitude - Reach) / 54); return t <= 0 ? 0 : t * t * (3 - 2 * t) * (2 + 15 * Fbm(p * .021f + Vector2.one * 3.7f)) * (1 + (Reach - 44) * .006f); }

        // ---- grass ----

        public const float GrassArea = 62;
        /// <summary>A square of grass in 64 pieces. Atmosphere moves the pieces along with the camera, so it grows wherever one looks.</summary>
        public static GameObject Grass(Transform parent)
        {
            var root = new GameObject("Grass"); root.transform.SetParent(parent); var mat = new Material(Resources.Load<Shader>("Shaders/Surface")) { name = "Grass" }; mat.SetFloat("_Pattern", 14); mat.SetFloat("_Cull", 0); mat.SetFloat("_Smooth", .25f); mat.SetTexture("_LeafTex", BladeMask()); mat.SetColor("_BaseColor", new Color(.36f, .46f, .16f));
            // Grass takes its shadows and occlusion from the ground behind it, which saves drawing it a second time.
            mat.SetShaderPassEnabled("DepthNormals", false); mat.SetShaderPassEnabled("DepthOnly", false); mat.SetShaderPassEnabled("ShadowCaster", false);
            const int cells = 8; const float area = GrassArea; float cell = area / cells; var rnd = new Random(4);
            for (int cx = 0; cx < cells; cx++) for (int cz = 0; cz < cells; cz++)
            {
                var b = new Builder(1);
                for (int k = 0; k < 640; k++)
                {
                    var p = new Vector2(-area / 2 + (cx + (float)rnd.NextDouble()) * cell, -area / 2 + (cz + (float)rnd.NextDouble()) * cell); float clump = Mathf.PerlinNoise(p.x * .45f + 50, p.y * .45f + 50); if (clump < F(rnd, .1f, .55f)) continue;
                    float h = F(rnd, .10f, .20f) * (.6f + clump), w = F(rnd, .16f, .30f), a = F(rnd, 0, Mathf.PI), hue = F(rnd, 0, 1);
                    for (int q = 0; q < 2; q++, a += 1.5f) { var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * w; var o = new Vector3(p.x, -.04f, p.y); int i = b.V.Count; b.V.AddRange(new[] { o - d, o + d, o + d + Vector3.up * h, o - d + Vector3.up * h }); for (int c = 0; c < 4; c++) { b.N.Add(Vector3.up); b.C.Add(new Color(hue, c < 2 ? .15f : 1, 0, c < 2 ? 1 : .45f)); b.Root.Add(p); } b.U.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }); b.I[0].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); }
                }
                var g = new GameObject("Grass " + cx + " " + cz, typeof(MeshFilter), typeof(MeshRenderer)) { layer = 4 }; g.transform.SetParent(root.transform); g.GetComponent<MeshFilter>().sharedMesh = b.Make("Grass"); var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        public static Mesh Plane(float half, int n)
        {
            // An even grid, with ever longer steps around it that reach the horizon.
            const int far = 7; var at = new float[n + 1 + 2 * far]; for (int k = 0; k <= n; k++) at[k + far] = -half + 2 * half * k / n; float step = 2 * half / n;
            for (int k = 1; k <= far; k++) { step *= 1.9f; at[far - k] = at[far - k + 1] - step; at[n + far + k] = at[n + far + k - 1] + step; } n += 2 * far;
            var b = new Builder(1); for (int z = 0; z <= n; z++) for (int x = 0; x <= n; x++) { b.V.Add(new Vector3(at[x], 0, at[z])); b.N.Add(Vector3.up); b.C.Add(Color.white); b.U.Add(Vector2.zero); }
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { int i = z * (n + 1) + x; b.I[0].AddRange(new[] { i, i + n + 1, i + 1, i + 1, i + n + 1, i + n + 2 }); } var m = b.Make("Ground"); m.bounds = new Bounds(Vector3.zero, new Vector3(at[n] * 2, 60, at[n] * 2)); return m;
        }

        public static Mesh Water(float w, float d, bool round)
        {
            var b = new Builder(1); if (!round) return Quad(w * .5f, d * .5f);
            b.V.Add(Vector3.zero); for (int k = 0; k <= 48; k++) { float a = k * Mathf.PI / 24; b.V.Add(new Vector3(Mathf.Cos(a) * w / 2, 0, Mathf.Sin(a) * w / 2)); if (k > 0) b.I[0].AddRange(new[] { 0, k + 1, k }); } foreach (var _ in b.V) { b.N.Add(Vector3.up); b.C.Add(Color.white); b.U.Add(Vector2.zero); } return b.Make("Water");
        }
        static Mesh Quad(float x, float z) { var b = new Builder(1); b.V.AddRange(new[] { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) }); for (int i = 0; i < 4; i++) { b.N.Add(Vector3.up); b.C.Add(Color.white); b.U.Add(Vector2.zero); } b.I[0].AddRange(new[] { 0, 1, 2, 0, 2, 3 }); return b.Make("Water"); }

        // ---- textures ----

        static Texture2D leaf, blade, flow;

        /// <summary>Four different twigs in one texture. Alpha is the mask, red the leaf's shading with its veins.</summary>
        public static Texture2D LeafMask()
        {
            if (leaf != null) return leaf; const int n = 512, h = n / 2; var px = new Color32[n * n]; var shade = new float[n * n]; var alpha = new float[n * n];
            for (int i = 0; i < shade.Length; i++) shade[i] = .7f;
            void One(int ox, int oy, Vector2 at, float ang, float len, float wide, float tone)
            {
                Vector2 d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), s = new Vector2(-d.y, d.x); int r = (int)(len * h) + 3; var c = at * h;
                for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
                {
                    int X = (int)c.x + x, Y = (int)c.y + y; if (X < 2 || Y < 2 || X >= h - 2 || Y >= h - 2) continue; var q = new Vector2(X, Y) / h - at; float u = Vector2.Dot(q, d) / len, v = Vector2.Dot(q, s) / wide; if (u < 0 || u > 1) continue;
                    float edge = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, .75f)), .8f) - Mathf.Abs(v); if (edge <= 0) continue; float vein = Mathf.Min(Mathf.Abs(v) * 7, Mathf.Abs(Mathf.Repeat(u * 7 - Mathf.Abs(v) * 1.8f, 1) - .5f) * 5 + .55f); int i = (oy + Y) * n + ox + X;
                    alpha[i] = Mathf.Max(alpha[i], Mathf.Clamp01(edge * wide * h * .8f)); shade[i] = tone * Mathf.Lerp(.72f, 1, Mathf.Clamp01(vein)) * (v > 0 ? 1 : .88f);
                }
            }
            var rnd = new Random(9);
            for (int q = 0; q < 4; q++)
            {
                int ox = q % 2 * h, oy = q / 2 * h; float lean = F(rnd, -.25f, .25f);
                for (int k = 0; k < 13; k++) { float t = k / 13f; var p = new Vector2(.5f + lean * (t - .5f), .10f + t * .62f); float side = k % 2 == 0 ? 1 : -1; One(ox, oy, p, Mathf.PI / 2 - side * F(rnd, .5f, 1.15f), F(rnd, .25f, .36f), F(rnd, .055f, .085f), F(rnd, .75f, 1)); }
                One(ox, oy, new Vector2(.5f + lean * .3f, .62f), Mathf.PI / 2, .34f, .08f, 1);
            }
            for (int i = 0; i < px.Length; i++) { byte s = (byte)(shade[i] * 255); px[i] = new Color32(s, s, s, (byte)(alpha[i] * 255)); }
            leaf = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { anisoLevel = 4, wrapMode = TextureWrapMode.Clamp, mipMapBias = -.7f }; leaf.SetPixels32(px); leaf.Apply(true, true); return leaf;
        }

        static Texture2D BladeMask()
        {
            if (blade != null) return blade; const int w = 256, h = 128; var px = new Color32[w * h]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(170, 170, 170, 0); var rnd = new Random(3);
            for (int k = 0; k < 26; k++)
            {
                float x0 = F(rnd, 14, w - 14), tall = F(rnd, .45f, .98f) * h, lean = F(rnd, -22, 22), thick = F(rnd, 2.2f, 4.2f); byte tone = (byte)F(rnd, 150, 255);
                for (int y = 0; y < tall; y++) { float t = y / tall, c = x0 + lean * t * t, r = thick * (1 - t * t) + .4f; for (int x = (int)(c - r); x <= c + r; x++) if (x >= 0 && x < w) px[y * w + x] = new Color32(tone, tone, tone, 255); }
            }
            blade = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, mipMapBias = -.6f }; blade.SetPixels32(px); blade.Apply(true, true); return blade;
        }

        /// <summary>Directions the water moves in: two slow eddies and a drift between them, from the curl of a height field so it never piles up.</summary>
        public static Texture2D FlowMap()
        {
            if (flow != null) return flow; const int n = 128; var px = new Color[n * n]; float H(float x, float y) => Mathf.Sin(x * 6.283f) * Mathf.Cos(y * 6.283f) * .6f + Mathf.Sin((x + y) * 12.566f + 1) * .25f + Mathf.Cos((x * 2 - y) * 6.283f) * .3f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { const float e = .01f; float u = x / (float)n, v = y / (float)n; var c = new Vector2(H(u, v + e) - H(u, v - e), -(H(u + e, v) - H(u - e, v))) / (2 * e) * .1f; px[y * n + x] = new Color(Mathf.Clamp01(c.x * .5f + .5f), Mathf.Clamp01(c.y * .5f + .5f), 0, 1); }
            flow = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Repeat, name = "Flow map" }; flow.SetPixels(px); flow.Apply(false, true); return flow;
        }
    }
}
