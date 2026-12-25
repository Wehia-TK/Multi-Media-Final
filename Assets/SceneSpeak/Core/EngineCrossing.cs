using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>Junctions, their corners, and a fence of its own for each house.</summary>
    public sealed partial class SceneEngine
    {
        /// <summary>"add another road crossing it": the road is cut in two, with a junction between the halves and a road leading away on both sides.</summary>
        string CrossRoads(Command c, SceneObject road)
        {
            float tile = road.Size.Z, unit = Catalog.Get("street").Size.X * road.Scale, size = road.Size.X; string first = null;
            // Each half should still be long enough for a lorry, so a short road grows first when there is room.
            var with = new HashSet<int>(s.Dependents(new[] { road.Id }).Select(d => d.Id)); float had = road.Length;
            foreach (float half in new[] { 12f, 9f, 6f }) { if (size >= tile + 2 * half) break; road.Length = (tile + 2 * half) / unit; if (Fits(road, with)) { size = road.Size.X; break; } road.Length = had; }
            if (size < tile + 2) { road.Length = (tile + 12) / unit; size = road.Size.X; if (!Fits(road, new HashSet<int>(s.Dependents(new[] { road.Id }).Select(d => d.Id)))) throw new Reject(ErrorKind.NoSpace, "The road is too short for a junction, and there is no room to make it longer."); }
            float reach = (size - tile) / 2 - 1; var on = s.Objects.Where(o => o != road && o.SupportId == road.Id).ToList();
            // On both sides if possible, else a road that only branches off to the side that is free.
            foreach (var (arm, back) in new[] { (12f, 12f), (9f, 9f), (6f, 6f), (4f, 4f), (12f, 0f), (0f, 12f), (6f, 0f), (0f, 6f) })
                for (float d = 0; d <= reach; d += 0.5f) foreach (int sg in d == 0 ? new[] { 1 } : new[] { 1, -1 })
                {
                    var safe = s.Clone(); var r = s.Find(road.Id); float x = sg * d; var centre = World(r, new Vec3(x, 0, 0)); centre.Y = 0;
                    if (on.Any(o => !o.Def.Vehicle && Math.Abs(Local(r, o.Position).X - x) < tile / 2 + o.Size.X / 2)) continue; // a crossing or a hole in the way
                    float a = size / 2 + x - tile / 2, b = size / 2 - x - tile / 2; float yaw = r.Yaw;
                    var hub = s.Create("crossroad", null, r.Scale); hub.Color = r.Color; hub.Lanes = hub.CrossLanes = r.Lanes; hub.Bikes = hub.CrossBikes = r.Bikes; hub.Yaw = yaw; hub.Position = centre; s.Objects.Add(hub);
                    SceneObject Piece(Vec3 at, float turn, float length) { var o = s.Create("street", null, r.Scale); o.Color = r.Color; o.Lanes = r.Lanes; o.Bikes = r.Bikes; o.Yaw = Norm(turn); o.Length = length / unit; o.Position = at; o.Position.Y = 0; s.Objects.Add(o); return o; }
                    var right = Piece(World(r, new Vec3(x + tile / 2 + b / 2, 0, 0)), yaw, b); var up = arm > 0 ? Piece(World(r, new Vec3(x, 0, tile / 2 + arm / 2)), yaw + 90, arm) : null; var down = back > 0 ? Piece(World(r, new Vec3(x, 0, -tile / 2 - back / 2)), yaw + 90, back) : null;
                    var left = World(r, new Vec3(x - tile / 2 - a / 2, 0, 0)); r.Length = a / unit; r.Position = left; r.Position.Y = 0;
                    var pieces = new[] { r, hub, right, up, down }.Where(p => p != null).ToArray(); var riders = new HashSet<int>(on.Select(o => o.Id)); var blocked = s.Objects.FirstOrDefault(o => !pieces.Contains(o) && !riders.Contains(o.Id) && !o.Def.Flat && pieces.Any(p => Bounds3.FlatGap(p.Bounds, o.Bounds) <= 0));
                    if (blocked != null || pieces.Any(p => !RelationChecker.InRoom(p)) || s.Objects.Any(o => !pieces.Contains(o) && !riders.Contains(o.Id) && o.Def.Flat && pieces.Any(p => p.Collides(o)))) { first = first ?? blocked?.Name; s = safe; continue; }
                    // Whatever stood on the road stands on the piece that is under it now.
                    foreach (var id in riders)
                    {
                        var o = s.Find(id); bool ok = false;
                        for (float shift = 0; shift < 5 && !ok; shift += 0.5f) foreach (int side in new[] { 1, -1 })
                        {
                            var was = o.Position; o.Position = was + new Vec3(side * shift, 0, 0).Rotated(yaw); var under = pieces.FirstOrDefault(p => Covers(p, o) && o.FitsOnSurfaceOf(p, 0.05f)); if (under != null) { o.SupportId = under.Id; if (Fits(o)) { ok = true; if (o.RefIds.Contains(road.Id) && !RelationChecker.Holds(s, o)) Forget(o); break; } }
                            o.Position = was;
                        }
                        if (!ok) { s = safe; r = null; break; }
                    }
                    if (r == null) continue;
                    foreach (var o in s.Objects) if (o.RefIds.Contains(road.Id) && !RelationChecker.Holds(s, o)) Forget(o);
                    NoteUse(c, new List<SceneObject> { hub }); s.SetFocus(new[] { hub.Id }); return arm > 0 && back > 0 ? "Added a second road that crosses the first." : "Added a second road that branches off the first. There was no room for it on the other side.";
                }
            throw new Reject(ErrorKind.NoSpace, first != null ? $"There isn't enough free room for a second road. {char.ToUpperInvariant(first[0]) + first.Substring(1)} is in the way." : "There isn't enough free room for a second road.");
        }

        /// <summary>"one on each corner": of a junction, a table, or, with neither, of the whole scene.</summary>
        void OnCorners(List<SceneObject> group, List<SceneObject> refs, HashSet<int> ignore)
        {
            var r = refs.Count > 0 ? refs[0] : s.Objects.LastOrDefault(o => o.Type == "crossroad" && !group.Contains(o));
            if (r == null) { foreach (var o in group) { if (!Solver.Place(s, o, RelationKind.Corner, new SceneObject[0], -1, ignore, out var no)) throw Refuse(no); ignore.Remove(o.Id); } return; }
            var order = new[] { (-1, 1), (1, 1), (1, -1), (-1, -1) }; bool top = r.Def.CanSupport && !r.Def.Flat && group.All(o => o.Size.X < r.Size.X / 2 && o.Size.Z < r.Size.Z / 2);
            for (int i = 0; i < group.Count; i++)
            {
                var o = group[i]; bool ok = false;
                for (int k = 0; k < 4 && !ok; k++)
                {
                    var (sx, sz) = order[(i + k) % 4]; if (o.Def.HasFront) o.Yaw = Norm(r.Yaw + (sz > 0 ? 0 : 180)); var size = o.Size;
                    for (float gap = top ? 0.04f : o.Def.Group == "Buildings" ? 1.6f : 0.25f; gap < (top ? 0.3f : 5) && !ok; gap += top ? 0.04f : 0.4f)
                    {
                        float hx = top ? r.Def.SurfaceW * r.Scale / 2 - gap - size.X / 2 : r.Size.X / 2 + gap + size.X / 2, hz = top ? r.Def.SurfaceD * r.Scale / 2 - gap - size.Z / 2 : r.Size.Z / 2 + gap + size.Z / 2;
                        o.Position = World(r, new Vec3(sx * hx, 0, sz * hz)); o.SupportId = top ? r.Id : 0; o.Position.Y = top ? r.SurfaceY : 0;
                        if (!Fits(o, ignore) || !top && s.Objects.Any(x => x != o && !ignore.Contains(x.Id) && x.Def.Road && Bounds3.FlatGap(x.Bounds, o.Bounds) < 0)) continue;
                        ok = true; if (top) SpatialSolver.Remember(o, RelationKind.On, new[] { r }, -1); else Forget(o);
                    }
                }
                if (!ok) throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for {(group.Count > 1 ? "a " + o.Type + " on every corner" : "the " + o.Type + " on a corner")} of the {r.Type}.");
                ignore.Remove(o.Id);
            }
        }

        /// <summary>"a fence around each house". All get the same width, so the first doesn't take the room of the next.</summary>
        string FenceEach(Command c, List<SceneObject> each)
        {
            Reject last = null; var made = new List<int>(); var anchors = s.Focus.ToList();
            foreach (float m in new[] { 1.2f, 0.8f, 0.5f, 0.3f })
            {
                var safe = s.Clone(); made.Clear();
                try
                {
                    foreach (var id in each.Select(o => o.Id)) { var one = Copy(c); var o = s.Find(id); one.With = false; one.Place = new Placement { Kind = RelationKind.Around, Refs = { new Ref { Type = o.Type, Number = o.Number, Definite = true, Text = o.Name } } }; FenceAround(one, m); made.AddRange(lastMade); }
                    lastMade = made.ToList(); s.SetFocus(c.With ? anchors : made); return $"Put a {c.Type}{(c.Toggle ? " with a gate" : "")} around each {(each.All(o => o.Type == each[0].Type) ? each[0].Type : "one")}, {each.Count} in all.";
                }
                catch (Reject e) { last = last ?? e; s = safe; }
            }
            throw last;
        }

        /// <summary>A big thing beside something that is hemmed in, by its fence for instance, goes beyond that.</summary>
        bool Further(SceneObject o, SceneObject r, RelationKind kind, HashSet<int> ignore)
        {
            var block = Block(new List<SceneObject> { r }); float yaw = o.Yaw; if (o.Def.Vehicle) return false;
            if (!Beyond(o, block, InWorld(kind, r), ignore)) { o.Yaw = yaw; return false; }
            Forget(o); notes.Add($"There was no room right beside {r.Name}, so I put {(o.Id == -1 ? "them" : "the " + o.Type)} a little further away."); return true;
        }

        /// <summary>The object nearest to the centre of a group: "the middle house".</summary>
        static SceneObject Middle(List<SceneObject> l)
        {
            var sum = new Vec3(); foreach (var o in l) sum += o.Position; var c = sum * (1f / l.Count); return l.OrderBy(o => Vec3.FlatDistance(o.Position, c)).First();
        }
    }
}
