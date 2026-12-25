using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>Whole districts: any number of buildings in blocks, with streets, junctions, lights, trees and traffic between them.</summary>
    public sealed partial class SceneEngine
    {
        static readonly string[] Facades = { "beige", "light gray", "brown", "dark red", "gray", "white", "light blue", "beige", "gold", "dark gray", "brown", "turquoise" };
        static readonly string[] Paints = { "red", "white", "blue", "black", "light gray", "yellow", "dark green", "orange", "dark blue", "turquoise", "gray" };
        static readonly (string type, int weight)[] Mix = { ("car", 60), ("taxi", 9), ("van", 7), ("truck", 5), ("bus", 5), ("motorcycle", 6), ("police car", 3), ("ambulance", 2), ("bicycle", 3) };

        /// <summary>
        /// Lays out <paramref name="c"/>.Count buildings. Two rows stand back to back in every block and face the streets in front of them; the
        /// number of columns and rows of blocks is chosen so that the district is as square as possible.
        /// </summary>
        string District(Command c, string name, bool life)
        {
            var kinds = c.Type == null || c.Type == "" ? name == "city" ? new[] { "building" } : new[] { "house", "house", "shop", "house" } : new[] { c.Type }; int n = c.Count;
            var built = new SceneEngine(); var b = built.State; var rnd = new Random(n * 31 + 7); float scale = c.Type == null ? 1 : c.Scale;
            var all = kinds.Distinct().Select(k => Catalog.Get(k).Size * scale).ToList(); float w = all.Max(z => z.X) + (kinds[0] == "building" ? 2.4f : 3.2f), d = all.Max(z => z.Z), front = kinds[0] == "building" ? 3.4f : 4.2f, back = kinds[0] == "building" ? 3 : 5;
            float road = ObjectType.RoadWidth(c.Lanes, c.Bikes), unit = Catalog.Get("street").Size.X, blockD = 2 * (d + front) + back, side = 1.4f; int row = Math.Max(2, Math.Min(6, (int)Math.Ceiling(Math.Sqrt(n) / 2))), cols = 1, rows = 1; float best = float.MaxValue;
            for (int q = 1; q <= 30; q++) { int r = (int)Math.Ceiling(n / (2f * row * q)); float x = q * (row * w + 2 * side + road), z = r * (blockD + road), rate = Math.Abs(x - z) + (q * r * 2 * row - n) * 1.5f; if (rate < best) { best = rate; cols = q; rows = r; } }
            float blockW = row * w + 2 * side, sizeX = cols * (blockW + road) + road, sizeZ = rows * (blockD + road) + road;
            if (Math.Max(sizeX, sizeZ) > 2 * Catalog.RoomHalf) throw new Reject(ErrorKind.InvalidValue, $"{n} {Plural(kinds[0])} need more ground than there is. The scene is {2 * Catalog.RoomHalf:0} metres wide.");
            SceneObject Make(string type, float x, float z, float yaw, string color = null)
            {
                var o = b.Create(type, color, 1); o.Position = new Vec3(x, 0, z); o.Yaw = Norm(yaw); if (o.Def.Road) { o.Lanes = o.CrossLanes = c.Lanes == 2 ? 0 : c.Lanes; o.Bikes = o.CrossBikes = c.Bikes; } b.Objects.Add(o); return o;
            }
            bool Keep(SceneObject o) { if (SpatialSolver.Valid(b, o, b.Objects.Where(x => x != o))) return true; b.Objects.Remove(o); return false; }
            float X(int i) => -sizeX / 2 + road / 2 + i * (blockW + road); float Z(int j) => -sizeZ / 2 + road / 2 + j * (blockD + road); var streets = new List<SceneObject>();
            for (int j = 0; j <= rows; j++) for (int i = 0; i < cols; i++) { var o = Make("street", X(i) + (blockW + road) / 2, Z(j), 0); o.Length = blockW / unit; streets.Add(o); }
            for (int i = 0; i <= cols; i++) for (int j = 0; j < rows; j++) { var o = Make("street", X(i), Z(j) + (blockD + road) / 2, 90); o.Length = blockD / unit; streets.Add(o); }
            for (int i = 0; i <= cols; i++) for (int j = 0; j <= rows; j++) Make("crossroad", X(i), Z(j), 0);
            // Empty plots are spread over the district instead of leaving the last block half empty.
            int plots = cols * rows * 2 * row, spare = plots - n; var free = new HashSet<int>(); for (int k = 0; k < spare; k++) free.Add((int)((k + 0.5f) * plots / spare)); int plot = 0, no = 0; var green = new List<Vec3>();
            for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++) for (int k = 0; k < 2 * row; k++, plot++)
            {
                bool far = k >= row; float x = X(i) + road / 2 + side + (k % row + 0.5f) * w, edge = far ? Z(j + 1) - road / 2 : Z(j) + road / 2; if (free.Contains(plot)) { green.Add(new Vec3(x, 0, edge + (far ? -1 : 1) * (front + d / 2))); continue; }
                var type = kinds[no++ % kinds.Length]; float deep = Catalog.Get(type).Size.Z * scale, z = edge + (far ? -1 : 1) * (front + deep / 2);
                var o = Make(type, x, z, far ? 180 : 0, c.Color != null ? PickColor(c.Color, no, null) : kinds[0] == "building" || type == "shop" ? Facades[rnd.Next(Facades.Length)] : no % 3 == 0 ? "light blue" : no % 4 == 0 ? "white" : null); o.Scale = scale; o.Called = c.Called ?? "";
                if (o.Def.HasFloors || Catalog.Get(type).HasFloors)
                {   // towers in the middle, lower buildings towards the edge
                    float mid = 1 - Math.Min(1, (float)Math.Sqrt(x * x / (sizeX * sizeX / 4) + z * z / (sizeZ * sizeZ / 4)) / 1.2f); o.Floors = c.Floors > 0 ? c.Called != null && c.Called.StartsWith("skyscraper") ? 14 + rnd.Next(18) : c.Floors : 2 + rnd.Next(5) + (int)(mid * mid * (8 + rnd.Next(18)));
                }
            }
            foreach (var g in green) { var o = Make(rnd.Next(5) == 0 ? "fountain" : "tree", g.X, g.Z, rnd.Next(360)); Keep(o); if (o.Type == "tree") for (int k = 0; k < 2; k++) Keep(Make(k == 0 ? "bench" : "bush", g.X + (k == 0 ? -1.2f : 1.6f), g.Z - 2, 0)); }
            // Lamps and trees take turns on the verge, clear of the doors, which are in the middle of each plot.
            for (int j = 0; j <= rows; j++) for (int i = 0; i < cols; i++) for (int k = 0; k <= row; k++) foreach (int sg in new[] { 1, -1 })
            {
                if (j == 0 && sg < 0 || j == rows && sg > 0) continue; float x = X(i) + road / 2 + side + k * w; if (k == 0) x += 0.4f; if (k == row) x -= 0.4f;
                bool lamp = (k + (sg > 0 ? 0 : 1)) % 2 == 0; var o = Make(lamp ? "streetlight" : "tree", x, Z(j) + sg * (road / 2 + (lamp ? 0.4f : 1.2f)), lamp ? sg > 0 ? 0 : 180 : rnd.Next(360)); if (!lamp) o.Scale = 0.6f + rnd.Next(4) * 0.06f; Keep(o);
            }
            for (int i = 1; i < cols; i++) for (int j = 1; j < rows; j++) for (int k = 0; k < 2; k++) { int sx = k == 0 ? 1 : -1, sz = k == 0 ? -1 : 1; Keep(Make("traffic light", X(i) + sx * (road / 2 + 0.35f), Z(j) + sz * (road / 2 + 0.35f), k == 0 ? 0 : 180)); }
            if (life)
            {
                Drive(b, new Command { Type = null }, Math.Max(6, (int)(n * 0.6f)), streets);
                for (int k = 0; k < Math.Max(4, n / 4); k++) { var r = streets[rnd.Next(streets.Count)]; int sg = rnd.Next(2) * 2 - 1; var o = b.Create("person", null, 1); o.Position = World(r, new Vec3(((float)rnd.NextDouble() - 0.5f) * (r.Size.X - 1), 0, sg * (r.Size.Z / 2 - ObjectType.Pavement / 2))); o.Position.Y = r.SurfaceY; o.SupportId = r.Id; o.Yaw = Norm(r.Yaw + 90 + rnd.Next(2) * 180); b.Objects.Add(o); Keep(o); }
            }
            if (life && n <= 200) foreach (var o in b.Objects.Where(Doored).ToList())
            {   // a path from the pavement to every door
                var way = Make("walkway", 0, 0, 0); way.Scale = 1; float gap = o.Type == "building" ? front : Math.Abs(Z(0) - Z(0)) + front; var dir = new Vec3(0, 0, -1).Rotated(o.Yaw); way.Length = (gap - 0.1f) / Catalog.Get("walkway").Size.X; way.Yaw = Norm(o.Yaw + 90); way.Position = o.Position + dir * (o.Size.Z / 2 + gap / 2); way.Position.Y = 0; if (Keep(way)) SpatialSolver.Remember(way, RelationKind.InFront, new[] { o }, -1);
            }
            foreach (var g in b.Objects.GroupBy(o => o.Type)) { int k = 1; foreach (var o in g) o.Number = k++; }
            var where = Copy(c); where.Name = name; var said = PutScene(where, built); if (c.Op == Op.AddScene) return $"Built a {name} with {n} {(kinds.Length > 1 ? "houses and shops" : Plural(kinds[0]))}, {s.Objects.Count} objects in all.";
            lastMade = s.Objects.Where(o => Born(o) && kinds.Contains(o.Type)).Select(o => o.Id).ToList(); s.SetFocus(lastMade); used = 0; notes.Add("I laid out streets between them, so every one of them can be reached."); return $"Added {n} {Plural(kinds[0])}.";
        }

        /// <summary>Puts moving traffic on roads: every vehicle in the middle of a lane, pointing the way that lane goes. Returns those that found room.</summary>
        static List<SceneObject> Drive(SceneState st, Command c, int count, List<SceneObject> roads)
        {
            var rnd = new Random(count * 17 + st.Objects.Count); var made = new List<SceneObject>(); float total = roads.Sum(r => r.Size.X); if (total < 1) return made; int sum = Mix.Sum(m => m.weight);
            var on = roads.ToDictionary(r => r.Id, r => st.Objects.Where(o => o.SupportId == r.Id).ToList());
            for (int k = 0; k < count; k++)
            {
                string type = c.Type; if (type == null) { int pick = rnd.Next(sum); foreach (var m in Mix) { if (pick < m.weight) { type = m.type; break; } pick -= m.weight; } }
                var o = st.Create(type, null, c.Scale); if (c.Color != null) o.Color = PickColor(c.Color, o.Id, null); else if (type == "car" || type == "motorcycle") o.Color = Paints[rnd.Next(Paints.Length)]; bool ok = false;
                for (int t = 0; t < 40 && !ok; t++)
                {
                    float at = (float)rnd.NextDouble() * total; var r = roads[roads.Count - 1]; foreach (var x in roads) { if (at < x.Size.X) { r = x; break; } at -= x.Size.X; }
                    float play = (r.Size.X - o.Size.Z) / 2 - 0.2f; if (play < 0) continue; var lanes = SpatialSolver.LanesFor(o, r); var lane = lanes[rnd.Next(lanes.Count)];
                    o.Position = World(r, new Vec3(((float)rnd.NextDouble() * 2 - 1) * play, 0, lane.At * r.Scale)); o.Position.Y = r.SurfaceY; o.Yaw = Norm(r.Yaw + lane.Way); o.SupportId = r.Id; var box = o.Bounds;
                    if (on[r.Id].Any(x => Bounds3.FlatGap(x.Bounds, box) < (t < 25 ? 1.2f : 0.3f))) continue; if (!SpatialSolver.Valid(st, o, st.Objects)) continue; ok = true; on[r.Id].Add(o);
                }
                if (!ok) foreach (var r in roads)
                {   // nearly full: look for the gaps one by one
                    float play = (r.Size.X - o.Size.Z) / 2 - 0.1f; foreach (var lane in SpatialSolver.LanesFor(o, r)) { for (float x = -play; x <= play && !ok; x += 0.4f) { o.Position = World(r, new Vec3(x, 0, lane.At * r.Scale)); o.Position.Y = r.SurfaceY; o.Yaw = Norm(r.Yaw + lane.Way); o.SupportId = r.Id; var box = o.Bounds; ok = !on[r.Id].Any(q => Bounds3.FlatGap(q.Bounds, box) < 0.2f) && SpatialSolver.Valid(st, o, st.Objects); } if (ok) break; }
                    if (ok) { on[r.Id].Add(o); break; }
                }
                if (!ok) break; st.Objects.Add(o); SpatialSolver.Remember(o, RelationKind.On, new[] { st.Find(o.SupportId) }, -1); made.Add(o);
            }
            return made;
        }

        /// <summary>Many vehicles are spread over all the roads there are.</summary>
        string Traffic(Command c, List<SceneObject> roads)
        {
            int homes = s.Objects.Count(Doored), want = c.Vague ? Math.Max(6, Math.Min(200, Math.Max((int)(homes * 0.6f), (int)(roads.Sum(r => r.Size.X) / 14)))) : c.Count; Room(want); var anchors = c.With ? s.Focus.ToList() : null;
            var made = Drive(s, c, want, roads); if (made.Count == 0 || made.Count < want && !c.Vague && made.Count < want * 0.6f) { foreach (var o in made) s.Objects.Remove(o); return null; }
            if (made.Count < want && !c.Vague) notes.Add($"There was only room for {made.Count} on the roads."); NoteUse(c, made); s.SetFocus(anchors != null && anchors.Count > 0 ? anchors : made.Select(o => o.Id)); return $"Added {Describe(made)}.";
        }
    }
}
