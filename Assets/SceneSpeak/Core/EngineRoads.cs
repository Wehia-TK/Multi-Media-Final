using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>Lanes: a road that gets wider pushes everything beside it outwards, so nothing has to be moved by hand.</summary>
    public sealed partial class SceneEngine
    {
        static bool Paved(SceneObject o) => o.Def.Road && (o.Def.Stretches || o.Type == "crossroad");

        /// <summary>The roads a phrase is about. "The road", without a number, is the whole network: a street with a junction in it consists of many pieces.</summary>
        List<SceneObject> RoadsMeant(Command c)
        {
            var all = s.Objects.Where(o => o.Type == "street" && o.SupportId == 0).ToList(); if (c.Targets.Count == 0) return all;
            var r = c.Targets[0]; bool any = c.Targets.Count == 1 && !r.Pronoun && r.Number == 0 && r.Ordinal == 0 && r.Side == null && r.SizeWord == null && r.Filters.Count == 0 && r.Color == null && (r.Type == "street" || r.Type == "crossroad");
            if (any) return all; var list = Many(c.Targets);
            if (list.All(o => o.Type == "street")) return list.SelectMany(Chain).Distinct().ToList();
            return list;
        }

        string Lanes(Command c)
        {
            if (c.Name == "fit") return FitLane(c);
            var roads = RoadsMeant(c); if (roads.Count == 0) throw new Reject(ErrorKind.MissingReference, "There is no road yet. Say \"add a road\" first.");
            if (!roads.All(Paved))
            {
                if (c.Name != "width" && c.Name != "wide" && c.Name != "plus") throw new Reject(ErrorKind.InvalidValue, $"Only roads have lanes, and that is a {roads.First(o => !Paved(o)).Type}.");
                if (roads.All(o => o.Def.Stretches || o.Def.Path))
                {
                    foreach (var o in roads) { float now = o.Size.Z, to = c.Name == "width" ? o.Width * Factor(c.Amount) : o.Width * (c.Name == "wide" ? c.Amount : now + c.Amount) / now; if (to < 0.2f || to > 40) throw new Reject(ErrorKind.InvalidValue, $"The {o.Type} can't be that {(to < 1 ? "narrow" : "wide")}."); }
                    Refit(roads, o => { float now = o.Size.Z; o.Width *= c.Name == "width" ? Factor(c.Amount) : (c.Name == "wide" ? c.Amount : now + c.Amount) / now; }, "widen"); return $"{Capital(Describe(roads))} {(roads.Count == 1 ? "is" : "are")} now {roads[0].Size.Z:0.#} metres wide.";
                }
                if (c.Name != "width") foreach (var o in roads) c = Named(c, roads);
                return Resize(new Command { Op = Op.Resize, Targets = c.Targets, Amount = c.Name == "width" ? c.Amount : (c.Name == "wide" ? c.Amount : roads[0].Size.X + c.Amount) / roads[0].Size.X });
            }
            var lines = new List<List<SceneObject>>(); foreach (var o in roads.Where(o => o.Def.Stretches).OrderByDescending(o => o.Size.X)) if (!lines.Any(l => l.Contains(o))) lines.Add(Chain(o));
            if (lines.Count == 0) throw new Reject(ErrorKind.MissingReference, "There is no road there."); int lanes = 0; bool bikes = false, changed = false;
            foreach (var l in lines)
            {
                var r = l[0]; int had = r.Lanes == 0 ? 2 : r.Lanes; float n = had;
                if (c.Name == "count") n = c.Toggle ? had + c.Amount : c.Amount;
                else if (c.Name == "width") { bool vague = c.Amount == 1.3f || Math.Abs(c.Amount - 0.75f) < 0.02f; n = c.Amount > 1 ? Math.Max(had + (vague ? 2 : 1), (float)Math.Round(had * c.Amount)) : Math.Min(had - (vague && had > 3 ? 2 : 1), (float)Math.Round(had * c.Amount)); } // "wider": a lane more each way
                else if (c.Name == "wide" || c.Name == "plus") n = (float)Math.Round(((c.Name == "wide" ? c.Amount : r.Size.Z + c.Amount) / r.Scale - 2 * ObjectType.Pavement - (r.Bikes ? 2 * ObjectType.BikeLane : 0)) / ObjectType.Lane);
                if (n > ObjectType.MaxLanes) { n = ObjectType.MaxLanes; notes.Add($"{ObjectType.MaxLanes} lanes is the most a road can have."); }
                if (n < 1) { if (c.Name == "count" && c.Amount <= -had || c.Name == "count" && !c.Toggle && c.Amount < 1) throw new Reject(ErrorKind.InvalidValue, "A road needs at least one lane."); n = 1; }
                bikes = c.PerSide ? !c.Tall : r.Bikes; lanes = (int)n; if (lanes == had && bikes == r.Bikes) continue; changed = true; Widen(l, lanes, bikes);
            }
            s.SetFocus(lines.SelectMany(l => l).Select(o => o.Id)); string what = lines.Count > 1 || roads.Count > 1 ? "The roads" : "The road", has = what == "The road" ? "has" : "have";
            if (!changed) return c.PerSide ? $"{what} already {has} {(c.Tall ? "no" : "")} bike lanes.".Replace("  ", " ") : $"{what} already {has} {lanes} lane{(lanes == 1 ? "" : "s")}.";
            return $"{what} now {has} {lanes} lane{(lanes == 1 ? "" : "s")}{(bikes ? " and bike lanes on both sides" : c.PerSide ? " and no bike lanes" : "")}, {lines[0][0].Size.Z:0.#} metres wide in all.";
        }

        /// <summary>
        /// Cuts the ground open along a line and pulls the far side away, so there is always room at the end of a road. Whatever lies beyond the line moves
        /// as it is; roads, fences and paths that run through it get longer. Returns how many metres were possible.
        /// </summary>
        /// <summary>When a road is full, or too short for a tram, it gets longer instead of refusing.</summary>
        bool LongerRoad(SceneObject o, List<SceneObject> refs, HashSet<int> ignore)
        {
            var road = refs.FirstOrDefault(r => r.Def.Road && r.Def.Stretches); if (road == null) return false; float got = 0; var line = Chain(road); if (s.Objects.Any(r => r.Def.Road && !line.Contains(r)) && o.Size.Z < road.Size.X) return false; // there is another road to go to
            for (int k = 0; k < 4; k++)
            {
                float more = Lengthen(Chain(road), o.Size.Z + 6, 0, ignore); if (more <= 0.1f) return false; got += more;
                if (!Solver.Place(s, o, RelationKind.On, new[] { road }, -1, ignore, out _)) continue; notes.Add($"Made the road {got:0} metres longer, so that the {o.Type} fits."); return true;
            }
            return false;
        }

        float MakeRoom(Vec3 at, Vec3 dir, float d, HashSet<int> keep)
        {
            float Off(Vec3 p) => (p.X - at.X) * dir.X + (p.Z - at.Z) * dir.Z; var shift = new HashSet<int>(); var grow = new List<SceneObject>(); bool Runs(SceneObject o) => o.Def.Stretches && Math.Abs(Dot(new Vec3(1, 0, 0).Rotated(o.Yaw), dir)) > 0.99f;
            foreach (var o in s.Objects) { if (o.SupportId != 0 || keep.Contains(o.Id)) continue; float off = Off(o.Position); if (Runs(o) && off - o.Size.X / 2 < -0.5f && off + o.Size.X / 2 > -0.3f) grow.Add(o); else if (off > -0.3f) shift.Add(o.Id); }
            float Left(SceneObject o) { var b = o.Bounds; float t = float.MaxValue; if (Math.Abs(dir.X) > 0.01f) t = Math.Min(t, ((dir.X > 0 ? Catalog.RoomHalf - b.Max.X : Catalog.RoomHalf + b.Min.X)) / Math.Abs(dir.X)); if (Math.Abs(dir.Z) > 0.01f) t = Math.Min(t, ((dir.Z > 0 ? Catalog.RoomHalf - b.Max.Z : Catalog.RoomHalf + b.Min.Z)) / Math.Abs(dir.Z)); return t; }
            foreach (var o in s.Objects) if (shift.Contains(o.Id) || grow.Contains(o)) d = Math.Min(d, Left(o)); if (d < 0.5f) return 0;
            foreach (var o in s.Objects.Where(o => o.SupportId != 0).ToList()) { var root = o; for (int i = 0; i < 20 && root.SupportId != 0; i++) root = s.Find(root.SupportId) ?? root; if (shift.Contains(root.Id) || grow.Contains(root) && Off(o.Position) > 0) shift.Add(o.Id); }
            foreach (var o in s.Objects) if (shift.Contains(o.Id)) o.Position += dir * d; foreach (var o in grow) { float unit = o.Size.X / o.Length; o.Length += d / unit; o.Position += dir * (d / 2); }
            return d;
        }

        static float Factor(float f) => f > 1 ? Math.Max(1.4f, f) : f;

        /// <summary>
        /// Gives one line of road another width. Both sides of the whole scene move apart (or together) as they are, which keeps every distance and
        /// every walkway on that side as it was; roads that cross the line without a junction are lengthened by the difference.
        /// </summary>
        void Widen(List<SceneObject> line, int lanes, bool bikes)
        {
            var main = line[0]; float was = main.Size.Z, scale = main.Scale; var from = main.Position; var axis = new Vec3(1, 0, 0).Rotated(main.Yaw); var side = new Vec3(0, 0, 1).Rotated(main.Yaw);
            var before = line.ToDictionary(o => o.Id, o => o.Clone()); int store = lanes == 2 ? 0 : lanes; float wide = ObjectType.RoadWidth(store, bikes) * scale, d = (wide - was) / 2;
            float Off(Vec3 p) => (p.X - from.X) * side.X + (p.Z - from.Z) * side.Z;
            var hubs = s.Objects.Where(o => o.Type == "crossroad" && Math.Abs(Off(o.Position)) < 0.5f && line.Any(l => Math.Abs(Vec3.FlatDistance(l.Position, o.Position) - (l.Size.X + (Between(o.Yaw * 2, l.Yaw * 2) < 2 ? o.Size.X : o.Size.Z)) / 2) < 0.6f)).ToList();
            foreach (var h in hubs) before[h.Id] = h.Clone(); var safe = s.Clone();
            SceneObject Root(SceneObject o) { for (int i = 0; i < 20 && o.SupportId != 0; i++) { var up = s.Find(o.SupportId); if (up == null) break; if (before.ContainsKey(up.Id)) return up; o = up; } return o; }
            var move = new List<(SceneObject o, float by)>(); var ride = new List<SceneObject>();
            foreach (var o in s.Objects)
            {
                if (before.ContainsKey(o.Id)) continue; var root = Root(o); if (before.ContainsKey(root.Id)) { if (o.SupportId == root.Id) ride.Add(o); continue; }
                float off = Off(root.Position), deep = root.Def.Stretches && Between(root.Yaw * 2, main.Yaw * 2) > 88 ? root.Size.X / 2 : 0;
                if (Math.Abs(off) - deep > was / 2 - 0.4f || deep == 0 && Math.Abs(off) > was / 2 - 0.4f) move.Add((o, Math.Sign(off) * d));
                else if (o == root && deep > was / 2 && root.Def.Road) o.Length += 2 * d / (o.Size.X / o.Length);
            }
            foreach (var (o, by) in move) o.Position += side * by;
            foreach (var l in line) { l.Lanes = store; l.Bikes = bikes; }
            foreach (var h in hubs) if (Between(h.Yaw * 2, main.Yaw * 2) < 2) { h.Lanes = store; h.Bikes = bikes; } else { h.CrossLanes = store; h.CrossBikes = bikes; }
            float edge = Math.Max(1, before[main.Id].Lanes == 0 ? 2 : before[main.Id].Lanes) * ObjectType.Lane * scale / 2, now = lanes * ObjectType.Lane * scale / 2;
            foreach (var o in ride)
            {
                var r = s.Find(o.SupportId); var old = before[r.Id]; var l = Local(old, o.Position); if (o.Def.OnRoads) { o.Lanes = store; o.Bikes = bikes; continue; } float z = l.Z, up = o.Position.Y; float to;
                if (o.Def.Vehicle && r.Def.Stretches && Between(o.Yaw * 2, (r.Yaw + 90) * 2) < 40)
                {
                    var a = SpatialSolver.LanesFor(o, old).Where(x => Math.Sign(x.At) == Math.Sign(z) || x.At == 0).Select(x => x.At * scale).ToList(); var b = SpatialSolver.LanesFor(o, r).Where(x => Math.Sign(x.At) == Math.Sign(z) || x.At == 0).Select(x => x.At * scale).ToList();
                    int i = a.Count == 0 ? 0 : a.IndexOf(a.OrderBy(x => Math.Abs(x - z)).First()); to = b.Count == 0 ? z : b[Math.Min(i, b.Count - 1)];
                }
                else to = Math.Abs(z) > edge ? z + Math.Sign(z) * d : z * now / edge;
                foreach (var on in s.Objects.Where(x => x != o && s.Dependents(new[] { o.Id }).Any(y => y.Id == x.Id)).ToList()) on.Position += side * (to - z);
                o.Position = World(r, new Vec3(l.X, 0, to)); o.Position.Y = up;
            }
            // Narrowing can bring two vehicles into the same lane, and a longer wheelbase can overlap: those look for another spot on the same road.
            foreach (var o in ride.Where(o => !Fits(o)).ToList()) { var r = s.Find(o.SupportId); if (!Solver.Place(s, o, RelationKind.On, new[] { r }, -1, new HashSet<int>(s.Dependents(new[] { o.Id }).Select(x => x.Id)), out _)) { s = safe; throw new Reject(ErrorKind.NoSpace, $"The road can't get narrower while {o.Name} is on it."); } }
            var bad = d > 0 ? move.Select(m => m.o).FirstOrDefault(o => o.SupportId == 0 && !RelationChecker.InRoom(o)) : null; if (bad != null) { s = safe; throw new Reject(ErrorKind.NoSpace, $"There is no room to make the road wider: {bad.Name} would end up outside the scene."); }
            if (d < 0 && move.Any(m => m.o.SupportId == 0 && !Fits(m.o))) foreach (var (o, by) in move) o.Position += side * -by; // something at the end of the road is in the way of closing up
            foreach (var o in s.Objects) if (o.Relation != RelationKind.None && !RelationChecker.Holds(s, o)) Forget(o);
        }

        /// <summary>"make the bus fit in one lane"</summary>
        string FitLane(Command c)
        {
            var list = c.Targets.Count == 0 ? s.Objects.Where(o => o.Def.Vehicle).ToList() : Many(c.Targets); if (list.Count == 0) throw new Reject(ErrorKind.MissingReference, "There are no vehicles yet.");
            const float most = ObjectType.Lane - 0.7f; var big = list.Where(o => o.Def.Vehicle && o.Size.X > most).ToList(); foreach (var o in list) if (o.Def.Vehicle) Park(o);
            var off = list.Where(o => o.Def.Vehicle && o.SupportId != 0 && s.Find(o.SupportId).Def.Road && s.Find(o.SupportId).Def.Stretches && !SpatialSolver.LanesFor(o, s.Find(o.SupportId)).Any(l => Math.Abs(l.At * s.Find(o.SupportId).Scale - Local(s.Find(o.SupportId), o.Position).Z) < 0.35f)).ToList();
            if (big.Count > 0) Refit(big, o => o.Scale *= most / o.Size.X, "resize");
            foreach (var o in off) Solver.Place(s, o, RelationKind.On, new[] { s.Find(o.SupportId) }, -1, null, out _);
            s.SetFocus(list.Select(o => o.Id)); return big.Count == 0 && off.Count == 0 ? $"{Capital(Describe(list))} already fit{(list.Count == 1 ? "s" : "")} in one lane. A lane is {ObjectType.Lane:0.#} metres wide." : $"{Capital(Describe(list))} now fit{(list.Count == 1 ? "s" : "")} in one lane.";
        }
    }
}
