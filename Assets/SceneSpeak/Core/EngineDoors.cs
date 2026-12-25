using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Doors and facing. Every model's front, a building's door, a screen, a car's bonnet, looks along its own -z, so knowing
    /// where a door is and which way something faces is a matter of its yaw.
    /// </summary>
    public sealed partial class SceneEngine
    {
        /// <summary>A building someone can walk into: it has a door in the middle of its front.</summary>
        static bool Doored(SceneObject o) => o.Def.Group == "Buildings" && o.Def.HasFront && o.Type != "solar panel" || o.Type == "kiosk";

        static bool Upright(SceneObject o) => o.Pose == Pose.Upright && o.SupportId == 0;

        /// <summary>
        /// The yaw that points the front of one thing at another. A road is faced squarely, like the houses of a real street;
        /// turning towards its middle point would leave everything but the centre house askew.
        /// </summary>
        static float FacingYaw(SceneObject o, SceneObject t)
        {
            if (!t.Def.Stretches && !t.Def.Road)
            {
                // Something as wide as a building is faced squarely too by what stands right before one of its walls.
                var q = Local(t, o.Position); float dx = Math.Abs(q.X) / (t.Size.X / 2), dz = Math.Abs(q.Z) / (t.Size.Z / 2);
                if (t.Def.Group == "Buildings" && dx < 0.4f && dz > 1) return Norm(t.Yaw + (q.Z >= 0 ? 0 : 180)); if (t.Def.Group == "Buildings" && dz < 0.4f && dx > 1) return Norm(t.Yaw + (q.X >= 0 ? 90 : 270));
                return SpatialSolver.YawTowards(t.Position - o.Position);
            }
            var p = Local(t, o.Position); float x = Math.Abs(p.X) - t.Size.X / 2, z = Math.Abs(p.Z) - t.Size.Z / 2;
            bool end = t.Def.Stretches ? x > 0 && z <= 0 : x > z;
            return Norm(end ? SpatialSolver.YawTowards(new Vec3(-p.X, 0, 0).Rotated(t.Yaw)) : t.Yaw + (p.Z >= 0 ? 0 : 180));
        }

        static float Away(SceneObject o, SceneObject t) { var c = Closest(t, o.Position); return Vec3.FlatDistance(c, o.Position); }

        /// <summary>What each of several objects should face. "The road" is the one it stands at when there are several.</summary>
        Func<SceneObject, SceneObject> Aim(Ref target, List<SceneObject> movers)
        {
            if (!target.Pronoun && target.Number == 0 && target.Ordinal == 0 && target.Side == null)
            {
                var l = Matches(target).Where(x => !movers.Contains(x)).ToList();
                if (l.Count > 1 && (l.All(x => x.Def.Road || x.Def.Path || x.Type == "railway") || target.Plural || target.All))
                    return o => l.OrderBy(x => Away(o, x) - (o.RefIds.Contains(x.Id) ? 4 : 0) - x.Size.X * 0.01f).First();
            }
            var t = One(target, null); return o => t;
        }

        /// <summary>"The house is facing the wrong way": towards its road when it has one and doesn't face it yet, otherwise about turn.</summary>
        float Righted(SceneObject o)
        {
            var road = o.Def.HasFront ? s.Objects.Where(x => x != o && (x.Def.Road || x.Def.Path && !x.RefIds.Contains(o.Id)) && Away(o, x) < 14).OrderBy(x => Away(o, x) + (x.Def.Path ? 5 : 0)).FirstOrDefault() : null;
            if (road != null) { float to = FacingYaw(o, road); if (Between(o.Yaw, to) > 10) return to; }
            return Norm(o.Yaw + 180);
        }

        static float Between(float a, float b) { float d = Math.Abs(Norm(a) - Norm(b)); return Math.Min(d, 360 - d); }

        /// <summary>Which way something faces, in words: the nearest thing in front of it, or a side of the scene.</summary>
        /// <summary>"5 buildings were already part of it. 4 streets were already part of it." says the same thing twice.</summary>
        static string Included(string said) => System.Text.RegularExpressions.Regex.Replace(said, @"(?:\d+ ([\w ]+?) were already part of it\.(?: |$)){2,}", m =>
        {
            var l = m.Groups[1].Captures.Cast<System.Text.RegularExpressions.Capture>().Select(x => x.Value).ToList(); return "That includes " + string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1] + ". ";
        }).TrimEnd();

        string Faces(SceneObject o)
        {
            var f = new Vec3(0, 0, -1).Rotated(o.Yaw); string what = Doored(o) ? $"The door of {o.Name}" : Capital(o.Name);
            var seen = s.Objects.Where(x => x != o && x.SupportId != o.Id && o.SupportId != x.Id && !(x.Def.Path && x.RefIds.Contains(o.Id))).Select(x => (x, d: Closest(x, o.Position) - o.Position)).Where(q => { float l = (float)Math.Sqrt(q.d.X * q.d.X + q.d.Z * q.d.Z); return l > 0.05f && l < 16 && Dot(f, q.d) / l > 0.9f; })
                .OrderBy(q => Dot(f, q.d) + (q.x.Def.Road || q.x.Def.FocusPoint || Doored(q.x) ? 0 : 4)).Select(q => q.x).FirstOrDefault();
            string way = Math.Abs(f.X) > Math.Abs(f.Z) ? f.X < 0 ? "to the left" : "to the right" : f.Z < 0 ? "to the front, towards you" : "to the back";
            return $"{what} faces {(seen != null ? $"{seen.Name}, {way}" : way)}.";
        }

        // ---- looking at what matters ----

        static bool Watched(SceneObject r) => r.Def.FocusPoint || r.Def.Water || r.Type == "fountain" || r.Type == "statue" || r.Type == "goal" || r.Type == "easel";
        static bool Sits(SceneObject o) => o.Def.Seat || o.Type == "bench" || o.Type == "lounger";
        static bool Screen(string type) => type == "tv" || type == "whiteboard" || type == "fireplace";

        /// <summary>Does something placed beside another turn to it? Seats look at a screen, a fire or the water; a screen looks at the seats before it.</summary>
        internal static bool Attends(SceneObject o, SceneObject r, RelationKind kind) =>
            Sits(o) && Watched(r) || o.Type == "desk" && r.Type == "whiteboard" || r.Def.Road && o.Def.HasFront || Screen(o.Type) && kind == RelationKind.InFront && (r.Def.Seat || r.Type == "bed" || r.Type == "bunk bed" || r.Type == "desk" || r.Type == "table");

        /// <summary>Rows and grids are placed as one block; afterwards their members turn to what the block stands beside.</summary>
        void Attend(List<SceneObject> group, List<SceneObject> refs, HashSet<int> ignore)
        {
            if (refs.Count != 1 || group.Count < 2 || !group.All(o => (Sits(o) || o.Type == "desk" && refs[0].Type == "whiteboard") && Watched(refs[0]) || Screen(o.Type) && refs[0].Def.Seat)) return;
            var b = Box(group); var d = refs[0].Position - new Vec3((b.Min.X + b.Max.X) / 2, 0, (b.Min.Z + b.Max.Z) / 2); if (Math.Abs(d.X) + Math.Abs(d.Z) < 0.3f) return;
            float yaw = SpatialSolver.YawTowards(Math.Abs(d.X) > Math.Abs(d.Z) ? new Vec3(d.X, 0, 0) : new Vec3(0, 0, d.Z)); var was = group.Select(o => o.Yaw).ToList();
            foreach (var o in group) o.Yaw = yaw;
            if (group.Any(o => !Fits(o, ignore) || !RelationChecker.Holds(s, o))) for (int i = 0; i < group.Count; i++) group[i].Yaw = was[i];
        }

        // ---- at the door ----

        /// <summary>Before or behind a building that stands at an angle, in line with its door.</summary>
        bool StraightOut(List<SceneObject> group, SceneObject b, Placement p, HashSet<int> ignore, bool keepYaw)
        {
            int sg = p.How == "before" ? -1 : 1; float wide = group.Sum(o => o.Size.X + 0.3f) - 0.3f, at = -wide / 2; var was = group.Select(o => (o.Position, o.Yaw, o.SupportId)).ToList();
            foreach (float shift in new[] { 0f, 1, -1, 2, -2, 3, -3 })
            {
                bool all = true; float x = at + shift;
                foreach (var o in group)
                {
                    if (!keepYaw) o.Yaw = Attends(o, b, p.Kind) ? Norm(b.Yaw + (sg < 0 ? 180 : 0)) : Norm(b.Yaw); o.SupportId = 0; bool ok = false;
                    for (float gap = p.Distance >= 0 ? p.Distance : 0.3f; gap < 4 && !ok; gap += 0.3f) { o.Position = World(b, new Vec3(x + o.Size.X / 2, 0, sg * (b.Size.Z / 2 + gap + o.Size.Z / 2))); o.Position.Y = 0; ok = Fits(o, ignore); if (p.Distance >= 0) break; }
                    x += o.Size.X + 0.3f; if (!ok) { all = false; break; } ignore.Remove(o.Id);
                }
                if (all) { foreach (var o in group) SpatialSolver.Remember(o, RelationKind.Near, new[] { b }, -1); foreach (var o in group) if (!RelationChecker.Holds(s, o)) Forget(o); return true; }
                foreach (var o in group) ignore.Add(o.Id);
            }
            for (int i = 0; i < group.Count; i++) (group[i].Position, group[i].Yaw, group[i].SupportId) = was[i]; return false;
        }

        /// <summary>"a plant on each side of the door": against the front wall, leaving the way in free.</summary>
        void BesideDoor(List<SceneObject> group, SceneObject b, HashSet<int> ignore, string only)
        {
            for (int i = 0; i < group.Count; i++)
            {
                var o = group[i]; bool ok = false; o.Yaw = Norm(b.Yaw); o.SupportId = 0; var z = o.Size;
                foreach (int side in only == "left" ? new[] { -1 } : only == "right" ? new[] { 1 } : new[] { i % 2 == 0 ? -1 : 1, i % 2 == 0 ? 1 : -1 })
                {
                    for (float x = 0.95f + z.X / 2; x < b.Size.X / 2 + 1.5f && !ok; x += 0.15f) for (float gap = 0.12f; gap < 0.9f && !ok; gap += 0.15f)
                    { o.Position = World(b, new Vec3(side * x, 0, -(b.Size.Z / 2 + gap + z.Z / 2))); o.Position.Y = 0; ok = Fits(o, ignore) && !s.Objects.Any(r => r.Def.Path && Covers(r, o)); }
                    if (ok || group.Count > 1 && i < 2) break;
                }
                if (!ok) throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for the {o.Type} beside the door of {b.Name}.");
                SpatialSolver.Remember(o, RelationKind.Near, new[] { b }, -1); if (!RelationChecker.Holds(s, o)) Forget(o); ignore.Remove(o.Id);
            }
        }

        /// <summary>The strip of ground before a door that has to stay free, as something flat to test against.</summary>
        static SceneObject Doorstep(SceneObject h, float deep)
        {
            deep = Math.Max(1, Math.Min(6, deep)); return new SceneObject { Type = "cube", Position = World(h, new Vec3(0, 0, -(h.Size.Z + deep) / 2)), Yaw = h.Yaw, CustomType = new ObjectType { Id = "group", Size = new Vec3(1.8f, 2, deep), Solids = new[] { new SolidBox(new Vec3(0, 1, 0), new Vec3(.9f, 1, deep / 2)) } } };
        }

        /// <summary>Does the building's door look at this road, rather than one of its other walls?</summary>
        static bool AtDoor(SceneObject b, SceneObject road) { var p = Local(b, Closest(road, World(b, new Vec3(0, 0, -b.Size.Z / 2)))); float before = -p.Z - b.Size.Z / 2; return before > -0.1f && Math.Abs(p.X) < before * 1.5f + b.Size.X / 2; }

        /// <summary>Is this the walkway of that building? One that lost its link still is when it ends at the door.</summary>
        static bool Serves(SceneObject path, SceneObject b)
        {
            if (!path.Def.Path || b.Def.Path) return false; if (path.Relation == RelationKind.Link && path.RefIds.Contains(b.Id)) return true;
            if (path.Size.X > 9 || !b.Def.HasFront) return false; var door = World(b, new Vec3(0, 0, -b.Size.Z / 2)); var x = new Vec3(path.Size.X / 2, 0, 0); return Vec3.FlatDistance(World(path, x), door) < 1 || Vec3.FlatDistance(World(path, x * -1), door) < 1;
        }

        // ---- roads made of several pieces ----

        /// <summary>The streets that continue each other in one line, junctions included, from one end to the other.</summary>
        List<SceneObject> Chain(SceneObject road)
        {
            var line = s.Objects.Where(o => o.Type == road.Type && o.Def.Stretches && o.SupportId == 0 && Between(o.Yaw * 2, road.Yaw * 2) < 2 && Math.Abs(Local(road, o.Position).Z) < 0.5f).OrderBy(o => Local(road, o.Position).X).ToList();
            int a = line.IndexOf(road), b = a; float Gap(int i) => Local(road, line[i + 1].Position).X - Local(road, line[i].Position).X - (line[i + 1].Size.X + line[i].Size.X) / 2;
            float hub = 7.5f; foreach (var o in s.Objects) if (o.Type == "crossroad") hub = Math.Max(hub, Math.Max(o.Size.X, o.Size.Z) + 0.5f);
            while (a > 0 && Gap(a - 1) < hub) a--; while (b < line.Count - 1 && Gap(b) < hub) b++;
            return line.GetRange(a, b - a + 1);
        }

        SceneObject MainRoad() => s.Objects.Where(o => o.Type == "street" && o.SupportId == 0).OrderByDescending(o => Chain(o).Sum(x => x.Size.X)).ThenByDescending(o => o.Size.X).FirstOrDefault();

        /// <summary>Lengthens a road made of several pieces at its two ends. What stands on or beside it stays where it is. Returns the metres gained.</summary>
        float Lengthen(List<SceneObject> chain, float more, int only, HashSet<int> ignore)
        {
            var main = chain[0]; var axis = new Vec3(1, 0, 0).Rotated(main.Yaw); float got = 0;
            foreach (int end in only != 0 ? new[] { only } : new[] { 1, -1, 1 })
            {
                var o = end > 0 ? chain[chain.Count - 1] : chain[0]; float unit = o.Size.X / o.Length, had = o.Length; var at = o.Position; var riding = new HashSet<int>(s.Objects.Where(x => x.SupportId == o.Id).Select(x => x.Id)); if (ignore != null) riding.UnionWith(ignore);
                for (float d = only != 0 || got > more / 2 - 0.1f ? more - got : more / 2; d > 0.4f; d -= 0.5f)
                {
                    o.Length = had + d / unit; o.Position = at + axis * (end * d / 2);
                    if (Fits(o, riding) && !s.Objects.Any(x => x != o && x.SupportId == 0 && !riding.Contains(x.Id) && !x.Def.Flat && Covers(o, x))) { got += d; break; }
                    o.Length = had; o.Position = at;
                }
            }
            if (got < more - 0.6f && !Solver.Baseline)
            {   // something stands at the ends, a junction for instance: it moves along
                var ids = new HashSet<int>(chain.Select(o => o.Id)); if (ignore != null) ids.UnionWith(ignore); var ends = only != 0 ? new[] { only } : new[] { 1, -1, 1 };
                for (int k = 0; k < ends.Length; k++)
                {
                    int end = ends[k]; float d = ends.Length == 1 || k > 0 ? more - got : (more - got) / 2; if (d < 0.5f) break; var o = end > 0 ? chain[chain.Count - 1] : chain[0]; float unit = o.Size.X / o.Length;
                    d = Math.Min(d, Catalog.RoomHalf - Math.Abs(Dot(o.Position, axis) + 0) - 0); if (d < 0.5f) continue;
                    float can = MakeRoom(o.Position + axis * (end * o.Size.X / 2), axis * end, d, ids); if (can <= 0) continue; float had = o.Length; var at = o.Position; o.Length += can / unit; o.Position += axis * (end * can / 2); if (!RelationChecker.InRoom(o)) { o.Length = had; o.Position = at; continue; } got += can;
                }
                foreach (var o in s.Objects) if (o.Relation != RelationKind.None && !RelationChecker.Holds(s, o)) Forget(o);
            }
            foreach (var o in s.Objects) if (o.RefIds.Any(i => chain.Any(x => x.Id == i)) && !RelationChecker.Holds(s, o)) Forget(o);
            return got;
        }

        /// <summary>"make the road longer" when it consists of pieces; null when the ordinary way will do.</summary>
        string StretchRoads(Command c)
        {
            if (c.Name == null || c.Targets.Count != 1 || Solver.Baseline) return null;
            var r = c.Targets[0]; if (r.Pronoun || r.Type != "street" || r.Number != 0 || r.Ordinal != 0 || r.Side != null || r.Color != null || r.Filters.Count > 0) return null;
            var all = Matches(r); if (all.Count < 2 && r.SizeWord == null || all.Count == 0) return null;
            if (!r.Plural && !r.All && s.Focus.Count == 1 && all.Any(o => o.Id == s.Focus[0]) && Chain(s.Find(s.Focus[0])).Count == 1) return null;
            var lines = new List<List<SceneObject>>(); foreach (var o in all.OrderByDescending(o => Chain(o).Sum(x => x.Size.X)).ThenByDescending(o => o.Size.X)) if (!lines.Any(l => l.Contains(o))) lines.Add(Chain(o));
            bool one = !r.Plural && !r.All; if (one) lines = lines.Take(1).ToList(); if (lines.All(l => l.Count == 1)) return one ? Resize(Named(c, lines[0])) : null;
            var said = new List<string>(); Reject last = null; float Whole(List<SceneObject> l) => Vec3.FlatDistance(l[0].Position, l[l.Count - 1].Position) + (l[0].Size.X + l[l.Count - 1].Size.X) / 2; var before = lines.ToDictionary(l => l, Whole);
            foreach (var l in lines)
            {
                float Span() => Vec3.FlatDistance(l[0].Position, l[l.Count - 1].Position) + (l[0].Size.X + l[l.Count - 1].Size.X) / 2; float now = before[l], room = Catalog.RoomHalf * 2;
                float times = c.Name == "times" || c.Amount >= 1.8f ? c.Amount : c.Amount > 1 ? 1.5f : Math.Min(c.Amount, 0.67f), want = c.Name == "longest" ? Longest(c, now) : c.Name == "total" ? c.Amount : c.Name == "metres" ? now + c.Amount : now * times;
                if (l.Count == 1 || want < now) { try { said.Add(Resize(Named(c, l))); } catch (Reject e) { last = e; } continue; }
                if (Span() > now + 0.5f) { said.Add($"Another road is now {Span():0.#} metres long."); continue; } // it grew together with the one before
                var axis = new Vec3(1, 0, 0).Rotated(l[0].Yaw); float lean = Dot(axis, c.Direction), got = Lengthen(l, Math.Min(want, room) - now, Math.Abs(lean) > 0.5f ? Math.Sign(lean) : 0, null);
                if (got < 0.5f) { last = new Reject(ErrorKind.NoSpace, now > room - 0.5f ? "The road already reaches from one end of the scene to the other." : "There is no room to make the road longer. Something is standing at its ends. Say \"organize the buildings\" to line everything up along it."); continue; }
                if (now + got < want - 0.6f) notes.Add("That is as long as it can be here."); said.Add($"The {(l.Count > 2 || lines.Count == 1 ? "main " : "")}road is now {Span():0.#} metres long.");
            }
            if (said.Count > 3) said = new List<string> { $"All {lines.Count} roads are longer now." }; if (said.Count == 0) throw last; s.SetFocus(lines.SelectMany(l => l).Select(o => o.Id)); return string.Join(" ", said);
        }

        static Command Named(Command c, List<SceneObject> l) { var n = Copy(c); n.Targets = l.Select(o => new Ref { Type = o.Type, Number = o.Number, Definite = true, Text = o.Name }).ToList(); return n; }

        // ---- putting a town in order ----

        static readonly HashSet<string> Posts = new HashSet<string> { "streetlight", "traffic light", "sign", "hydrant", "parking meter", "mailbox", "bus stop", "phone booth" };

        /// <summary>
        /// "organize the city": buildings in line on both sides of the road, evenly spaced, with their doors to it and a walkway where they
        /// had one; lights along the kerb; everything else goes back to where it was, or to the nearest place that isn't in the way.
        /// The road grows when they don't fit.
        /// </summary>
        string TidyUp(Command c)
        {
            var asked = c.Targets.Count == 0 ? null : Many(c.Targets); if (asked != null && asked.All(o => o.Def.Path)) return Repave(asked); if (asked != null && !asked.Any(Doored)) return Straighten(asked);
            var fenced = new HashSet<int>(s.Objects.Where(o => IsFence(o.Type) || o.Type == "gate").SelectMany(o => o.RefIds));
            var homes = s.Objects.Where(o => Doored(o) && Upright(o) && !fenced.Contains(o.Id)).ToList(); var main = MainRoad();
            if (homes.Count == 0) return Straighten(s.Objects.Where(o => o.SupportId == 0).ToList());
            var old = s.Objects.ToDictionary(o => o.Id, o => o.Clone()); var linked = new HashSet<int>(); SceneObject sample = null;
            // Everything that can be put somewhere else is lifted out of the way first.
            foreach (var p in s.Objects.Where(o => o.Def.Path && homes.Any(h => Serves(o, h))).ToList()) { linked.Add(homes.First(h => Serves(p, h)).Id); sample = sample ?? p; s.Objects.Remove(p); s.Focus.Remove(p.Id); s.History.Remove(p.Id); s.Group.Remove(p.Id); foreach (var x in s.Objects.Where(x => x.SupportId == p.Id)) { x.SupportId = 0; x.Position.Y = 0; } }
            bool Stays(SceneObject o) => o.Def.Road || o.Def.Path || o.Type == "railway" || o.Def.Water || o.Def.Flat && o.Size.X > 8 || IsFence(o.Type) || o.Type == "gate" || fenced.Contains(o.Id);
            var lifted = s.Objects.Where(o => o.SupportId == 0 && !Stays(o)).ToList(); var ids = new HashSet<int>(lifted.Select(o => o.Id)); bool Carried(SceneObject o) { for (var x = o; x != null; x = s.Find(x.SupportId)) if (ids.Contains(x.Id)) return true; return false; }
            var riders = s.Objects.Where(o => o.SupportId != 0 && Carried(o)).ToList(); s.Objects.RemoveAll(o => ids.Contains(o.Id) || riders.Contains(o));
            foreach (var o in lifted) Forget(o);

            string where = main != null ? AlongRoads(homes, main) : InRows(homes);
            notes.RemoveAll(n => n.StartsWith("There are ") && n.Contains(", so I used ")); int told = notes.Count;
            var made = new List<SceneObject>(); foreach (var h in homes.Where(h => linked.Contains(h.Id)))
                try { var path = Lead(new Command { Type = sample.Type, Color = sample.Color, Scale = sample.Scale }, h, null); made.Add(path); } catch (Reject) { s.Objects.RemoveAll(o => o.Def.Path && !old.ContainsKey(o.Id) && !made.Contains(o)); }
            notes.RemoveRange(told, notes.Count - told); if (made.Count < linked.Count) notes.Add($"{linked.Count - made.Count} of the walkways no longer fit.");
            var rest = lifted.Except(homes).ToList(); var lights = rest.Where(o => o.Type == "traffic light").ToList(); var hub = s.Objects.FirstOrDefault(o => o.Type == "crossroad");
            if (main != null)
            {
                if (hub != null && lights.Count > 0) { var four = lights.Take(4).ToList(); Try(four, () => OnCorners(four, new List<SceneObject> { hub }, new HashSet<int>())); }
                foreach (var kind in new[] { "traffic light", "streetlight" })
                {
                    var l = rest.Where(o => o.Type == kind && !s.Objects.Contains(o)).ToList(); if (l.Count == 0) continue;
                    var streets = s.Objects.Where(o => o.Type == "street" && o.SupportId == 0).OrderByDescending(o => Chain(main).Contains(o)).ThenByDescending(o => o.Size.X).ToList(); if (l.Count < streets.Count * 2) streets = streets.Take(Math.Max(1, l.Count / 2)).ToList(); float total = streets.Sum(o => o.Size.X); int used = 0;
                    for (int i = 0; i < streets.Count; i++)
                    {
                        int n = i == streets.Count - 1 ? l.Count - used : Math.Min(l.Count - used, 2 * Math.Max(1, (int)Math.Round(l.Count * streets[i].Size.X / total / 2))); var part = l.GetRange(used, n); used += n; if (n == 0) continue;
                        s.Objects.AddRange(part); LineUp(part, streets[i], 2, 1, -1, -1, null, false, true, out _); foreach (var o in part.Where(o => o.Position.Y < -50)) { o.Position = old[o.Id].Position; s.Objects.Remove(o); }
                    }
                }
            }
            foreach (var o in rest.Where(o => !s.Objects.Contains(o)).OrderByDescending(o => o.Size.X * o.Size.Z)) Return(o, old[o.Id], homes);
            foreach (var r in riders.OrderBy(o => { int d = 0; for (int id = o.SupportId; id != 0 && old.TryGetValue(id, out var x); id = x.SupportId) d++; return d; }))
            { var on = s.Find(r.SupportId); var was = old[r.SupportId]; r.Position = on.Position + (old[r.Id].Position - was.Position).Rotated(on.Yaw - was.Yaw); r.Yaw = Norm(old[r.Id].Yaw + on.Yaw - was.Yaw); s.Objects.Add(r); }
            foreach (var o in s.Objects) if (o.RefIds.Count > 0 && (o.RefIds.Any(i => s.Find(i) == null) || !RelationChecker.Holds(s, o))) Forget(o);
            s.Objects = s.Objects.OrderBy(o => o.Id).ToList(); s.SetFocus(homes.Select(o => o.Id));
            return $"Organized {Describe(homes)} {where}.";
        }

        void Try(List<SceneObject> l, Action place) { var was = l.Select(o => o.Clone()).ToList(); s.Objects.AddRange(l); try { place(); } catch (Reject) { for (int i = 0; i < l.Count; i++) { s.Objects.Remove(l[i]); l[i].Position = was[i].Position; l[i].Yaw = was[i].Yaw; l[i].SupportId = was[i].SupportId; } } }

        /// <summary>Shares buildings out over the streets, half on each side, and lengthens the main road until all have a place.</summary>
        string AlongRoads(List<SceneObject> homes, SceneObject main)
        {
            var order = homes.OrderBy(h => Local(main, h.Position).X).ToList(); float wide = homes.Average(h => h.Size.X) + 1; bool longer = false;
            for (int round = 0; round < 14; round++)
            {
                foreach (float gap in new[] { 3.2f, 2.4f, 1.4f })
                {
                    var chain = Chain(main); var arms = s.Objects.Where(o => o.Type == "street" && o.SupportId == 0 && !chain.Contains(o)).OrderByDescending(o => o.Size.X).ToList(); int Room(SceneObject o) => 2 * (int)((o.Size.X + 1) / wide);
                    var streets = chain.Sum(Room) >= homes.Count ? chain : chain.Concat(arms).ToList(); if (streets.Sum(Room) < homes.Count) break;
                    // Every street gets its share, so that a short row isn't crammed while another is empty.
                    var share = streets.Select(o => 0).ToList(); for (int k = 0; k < homes.Count; k++) { int best = Enumerable.Range(0, streets.Count).Where(i => share[i] < Room(streets[i])).OrderBy(i => (share[i] + 1) / streets[i].Size.X).First(); share[best]++; }
                    var left = order.ToList(); bool ok = true;
                    for (int i = 0; i < streets.Count && ok; i++)
                    {
                        if (share[i] == 0) continue; var mine = left.Take(share[i]).ToList(); left.RemoveRange(0, share[i]); var far = mine.Where(h => Local(streets[i], h.Position).Z >= 0).ToList(); var near = mine.Except(far).ToList();
                        while (far.Count > near.Count + 1) { near.Add(far[far.Count - 1]); far.RemoveAt(far.Count - 1); } while (near.Count > far.Count) { far.Add(near[near.Count - 1]); near.RemoveAt(near.Count - 1); }
                        far = far.OrderBy(h => Local(streets[i], h.Position).X).ToList(); near = near.OrderBy(h => Local(streets[i], h.Position).X).ToList();
                        var group = Enumerable.Range(0, mine.Count).Select(k => k % 2 == 0 ? far[k / 2] : near[k / 2]).ToList(); s.Objects.AddRange(group);
                        ok = LineUp(group, streets[i], 2, 1, -1, gap, null, false, false, out _) == group.Count || LineUp(group, streets[i], 1, 1, -1, gap, null, false, false, out _) == group.Count || LineUp(group, streets[i], 1, -1, -1, gap, null, false, false, out _) == group.Count;
                    }
                    if (ok) { if (longer) notes.Add("I made the road longer so that every building has a place at it."); return $"along the road, on both sides, with {(homes.Count == 1 ? "its door" : "their doors")} facing it"; }
                    foreach (var h in homes) s.Objects.Remove(h);
                }
                if (Lengthen(Chain(main), 6, 0, null) < 0.5f) break; longer = true;
            }
            throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for {(homes.Count == 1 ? "the building" : homes.Count + " buildings")} along the road.");
        }

        /// <summary>Without a road: tidy rows with the doors to the front.</summary>
        string InRows(List<SceneObject> homes)
        {
            s.Objects.AddRange(homes); int columns = homes.Count < 5 ? homes.Count : (int)Math.Ceiling(Math.Sqrt(homes.Count)); foreach (var h in homes) h.Yaw = 0;
            Reject last = null; foreach (float gap in new[] { 4f, 2.5f, 1.2f }) try { Arrange(homes, homes.Count == 1 ? new Placement() : new Placement { Layout = Layout.Grid, Rows = -columns, Every = gap }, new List<SceneObject>(), null, false); return homes.Count == 1 ? "in the middle" : "in neat rows, with their doors to the front"; } catch (Reject e) { last = e; }
            throw last;
        }

        /// <summary>Puts something back where it was, or as near to it as it doesn't stand in a road or before a door.</summary>
        void Return(SceneObject o, SceneObject was, List<SceneObject> homes)
        {
            s.Objects.Add(o); o.Yaw = was.Yaw; o.SupportId = 0; var doors = homes.Where(h => s.Objects.Contains(h)).Select(h => Doorstep(h, 3.2f)).ToList();
            bool Free() => Fits(o) && !s.Objects.Any(x => x != o && (x.Def.Road && !o.Def.Vehicle && !Roadworks.Contains(o.Type) || x.Def.Path || x.Def.Water && !o.Def.Floats) && Covers(x, o)) && !doors.Any(d => Covers(d, o));
            for (float r = 0; r < 40; r += 0.5f)
            {
                int n = r == 0 ? 1 : Math.Max(8, (int)(r * 6)); for (int k = 0; k < n; k++) { o.Position = was.Position + new Vec3(0, 0, -r).Rotated(360f * k / n); o.Position.Y = 0; if (Free()) return; }
            }
            throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room to put {o.Name} back.");
        }

        /// <summary>Things that aren't a town: everything is turned square to the scene.</summary>
        /// <summary>"fix the walkways": those that lead to a door are laid again from the door to the road, those that lead nowhere are taken away, and doors without one get one.</summary>
        string Repave(List<SceneObject> paths)
        {
            var homes = s.Objects.Where(o => Doored(o) && Upright(o)).ToList(); if (homes.Count == 0) return Straighten(paths);
            var sample = paths[0].Clone(); int had = paths.Count, told = notes.Count; foreach (var p in paths) { foreach (var x in s.Objects.Where(x => x.SupportId == p.Id)) { x.SupportId = 0; x.Position.Y = 0; } s.Objects.Remove(p); s.Focus.Remove(p.Id); s.History.Remove(p.Id); s.Group.Remove(p.Id); }
            var made = new List<SceneObject>(); foreach (var h in homes) { if (s.Objects.Any(p => Serves(p, h))) continue; var safe = s.Clone(); try { made.Add(Lead(new Command { Type = sample.Type, Color = sample.Color, Scale = 1 }, h, null)); } catch (Reject) { s = safe; } }
            notes.RemoveRange(told, notes.Count - told); if (made.Count == 0) throw new Reject(ErrorKind.NoSpace, "There is no free way from the doors to a road."); made = made.Select(m => s.Find(m.Id)).Where(m => m != null).ToList(); s.SetFocus(made.Select(m => m.Id));
            if (made.Count < homes.Count) notes.Add($"{homes.Count - made.Count} of the buildings have no free way to a road."); return $"Laid {made.Count} {(made.Count == 1 ? sample.Type : Plural(sample.Type))} again, from the doors to the road.";
        }

        string Straighten(List<SceneObject> list)
        {
            int n = 0; foreach (var o in list.Where(o => o.SupportId == 0 && !(o.Def.Path && o.RefIds.Count > 0)))
            {
                float to = Norm((float)Math.Round(o.Yaw / 90) * 90), was = o.Yaw; if (Between(to, was) < 0.5f) continue;
                try { Relocate(new List<SceneObject> { o }, () => { var waiting = new HashSet<int>(s.Dependents(new[] { o.Id }).Select(d => d.Id)); o.Yaw = to; if (!Fits(o, waiting)) { o.Yaw = was; throw new Reject(ErrorKind.NoSpace, ""); } if (!RelationChecker.Holds(s, o)) Forget(o); }); n++; } catch (Reject) { }
            }
            if (n == 0) throw new Reject(ErrorKind.InvalidValue, "Everything here is straight already. Say how you want it, for example \"put the chairs in a row\" or \"spread the trees out\".");
            s.SetFocus(list.Select(o => o.Id)); return $"Straightened {n} {(n == 1 ? "object" : "objects")}.";
        }
    }
}
