using System.Collections.Generic;
using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SceneSpeak.App
{
    /// <summary>
    /// Meshes that depend on numbers and so can't come ready-made from Blender: roads with any number of lanes, crossings, and
    /// buildings with any number of floors, merged into one mesh so that a hundred of them can be drawn. Equal ones share a mesh.
    /// </summary>
    public static class Builder3D
    {
        static readonly Dictionary<string, (Mesh mesh, string[] slots)> done = new Dictionary<string, (Mesh, string[])>();

        sealed class Shape
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<string> slots = new List<string>(); readonly List<List<int>> parts = new List<List<int>>();
            List<int> Part(string slot) { int k = slots.IndexOf(slot); if (k < 0) { k = slots.Count; slots.Add(slot); parts.Add(new List<int>()); } return parts[k]; }
            public void Quad(string slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = v.Count; var up = Vector3.Cross(b - a, c - a).normalized; v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int k = 0; k < 4; k++) n.Add(up); Part(slot).AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            /// <summary>A box without a bottom.</summary>
            public void Box(string slot, float x0, float x1, float y0, float y1, float z0, float z1, string top = null)
            {
                Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
                Quad(top ?? slot, P(x0, y1, z0), P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0)); Quad(slot, P(x0, y0, z0), P(x0, y1, z0), P(x1, y1, z0), P(x1, y0, z0)); Quad(slot, P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), P(x0, y0, z1));
                Quad(slot, P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), P(x0, y0, z0)); Quad(slot, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));
            }
            public (Mesh, string[]) Make(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); var c = new Color[v.Count]; for (int k = 0; k < c.Length; k++) c[k] = Color.white; m.SetColors(c); m.subMeshCount = parts.Count; for (int k = 0; k < parts.Count; k++) m.SetTriangles(parts[k], k); m.RecalculateBounds(); m.UploadMeshData(true); return (m, slots.ToArray());
            }
        }

        const float Kerb = .07f, Walk = ObjectType.Pavement, High = .045f;

        public static (Mesh mesh, string[] slots) Street(float length, float width)
        {
            string key = $"street {length:0.00} {width:0.00}"; if (done.TryGetValue(key, out var m)) return m; var s = new Shape(); float x = length / 2, z = width / 2;
            s.Quad("Asphalt", new Vector3(-x, .012f, -z), new Vector3(-x, .012f, z), new Vector3(x, .012f, z), new Vector3(x, .012f, -z));
            foreach (int side in new[] { -1, 1 }) { float a = side * z, b = side * (z - Walk + Kerb), c = side * (z - Walk); s.Box("Asphalt", -x, x, 0, .04f, Mathf.Min(a, b), Mathf.Max(a, b)); s.Box("Stone", -x, x, 0, High, Mathf.Min(b, c), Mathf.Max(b, c)); }
            return done[key] = s.Make(key);
        }

        public static (Mesh mesh, string[] slots) Junction(float w, float d)
        {
            string key = $"junction {w:0.00} {d:0.00}"; if (done.TryGetValue(key, out var m)) return m; var s = new Shape(); float x = w / 2, z = d / 2;
            s.Quad("Asphalt", new Vector3(-x, .012f, -z), new Vector3(-x, .012f, z), new Vector3(x, .012f, z), new Vector3(x, .012f, -z));
            foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 })
            {
                float a = i * x, b = i * (x - Walk), c = j * z, e = j * (z - Walk); void B(string slot, float x0, float x1, float h, float z0, float z1) => s.Box(slot, Mathf.Min(x0, x1), Mathf.Max(x0, x1), 0, h, Mathf.Min(z0, z1), Mathf.Max(z0, z1));
                B("Asphalt", a, b + i * Kerb, .04f, c, e + j * Kerb); B("Stone", b, b + i * Kerb, High, c, e); B("Stone", a, b, High, e, e + j * Kerb);
            }
            return done[key] = s.Make(key);
        }

        /// <summary>White stripes that run along the road, from kerb to kerb.</summary>
        public static (Mesh mesh, string[] slots) Crosswalk(float w, float d)
        {
            string key = $"crosswalk {w:0.00} {d:0.00}"; if (done.TryGetValue(key, out var m)) return m; var s = new Shape(); int n = Mathf.Max(3, Mathf.RoundToInt(d / .95f)); float step = d / n;
            for (int k = 0; k < n; k++) { float z = -d / 2 + (k + .5f) * step; s.Box("Tint", -w / 2, w / 2, 0, .008f, z - .24f, z + .24f); }
            return done[key] = s.Make(key);
        }

        /// <summary>From this many floors on, a building is a tower with glass walls.</summary>
        public const int Glass = 14;

        /// <summary>The far-away stand-in for a building: a box whose windows are drawn by the shader. Also what casts its shadow.</summary>
        public static (Mesh mesh, string[] slots) Facade(int floors)
        {
            string key = "facade " + floors; if (done.TryGetValue(key, out var m)) return m; var s = new Shape(); float h = ObjectType.HeightOf(floors), wall = h - ObjectType.RoofHeight;
            s.Box("Facade", -2.87f, 2.87f, 0, wall, -2.87f, 2.87f, "Stone"); foreach (int k in new[] { -1, 1 }) { float a = k * 3f, b = k * 2.8f; s.Box("Stone", -3, 3, wall, h, Mathf.Min(a, b), Mathf.Max(a, b)); s.Box("Stone", Mathf.Min(a, b), Mathf.Max(a, b), wall, h, -2.8f, 2.8f); }
            return done[key] = s.Make(key);
        }

        /// <summary>Ground floor, storeys and roof as one mesh with one part per material.</summary>
        public static (Mesh mesh, string[] slots) Tower(int floors, System.Func<string, GameObject> model)
        {
            string key = "tower " + floors; if (done.TryGetValue(key, out var ready)) return ready; string kind = floors >= Glass ? "tower_" : "building_"; var slots = new List<string>(); var pieces = new List<List<CombineInstance>>(); float y = 0;
            for (int k = 0; k <= floors; k++)
            {
                var m = model(kind + (k == 0 ? "ground" : k == floors ? "roof" : "floor")); if (m == null) break;
                foreach (var f in m.GetComponentsInChildren<MeshFilter>())
                {
                    var names = f.GetComponent<MeshRenderer>().sharedMaterials; var at = Matrix4x4.Translate(Vector3.up * y) * f.transform.localToWorldMatrix;
                    for (int j = 0; j < f.sharedMesh.subMeshCount; j++) { string slot = j < names.Length && names[j] != null ? names[j].name.Replace(" (Instance)", "") : "Light"; int i = slots.IndexOf(slot); if (i < 0) { i = slots.Count; slots.Add(slot); pieces.Add(new List<CombineInstance>()); } pieces[i].Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = j, transform = at }); }
                }
                y += k == 0 ? ObjectType.GroundHeight : ObjectType.FloorHeight;
            }
            var parts = pieces.ConvertAll(p => { var x = new Mesh { indexFormat = IndexFormat.UInt32 }; x.CombineMeshes(p.ToArray(), true, true); return x; });
            var whole = new Mesh { name = key, indexFormat = IndexFormat.UInt32 }; whole.CombineMeshes(parts.ConvertAll(p => new CombineInstance { mesh = p, transform = Matrix4x4.identity }).ToArray(), false, false); whole.RecalculateBounds(); foreach (var p in parts) Object.Destroy(p); whole.UploadMeshData(true); return done[key] = (whole, slots.ToArray());
        }
    }
}
