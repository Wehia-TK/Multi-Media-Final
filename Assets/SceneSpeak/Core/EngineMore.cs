using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>Operations that join several ideas: things along a road, paths to doors, mirrored copies, fences, matching sizes and corrections.</summary>
    public sealed partial class SceneEngine
    {
        /// <summary>Where the person walking in the world stands and looks; null while looking from above.</summary>
        public (Vec3 Position, float Yaw)? Viewer;
        /// <summary>The object to start walking at, when the last command named one.</summary>
        public int WalkTo { get; private set; }

        /// <summary>What the last instruction asked the camera to look at; empty for the whole scene.</summary>
        public List<int> LookAt { get; private set; } = new List<int>();

        List<Command> done = new List<Command>();   // carried out so far in this utterance
        int bornFrom;                               // ids from here on were made by this utterance
        int used;                                   // the single thing added last
        List<Command> lastEdit = new List<Command>(); // the last change to something that was already there
        List<int> lastMade = new List<int>();       // everything the last addition made
        List<int> recipe;                           // the parts of a ready-made scene built by this utterance
        string placing;                             // what is being put somewhere
        List<int> scope;                            // what "with ..." belongs to
        List<Command> corrected;

        void Begin() { done = new List<Command>(); bornFrom = s.NextId; used = 0; scope = null; WalkTo = 0; corrected = null; lastMade.Clear(); recipe = null; placing = null; }

        bool Born(SceneObject o) => o.Id >= bornFrom;
        void NoteUse(Command c, List<SceneObject> made) { used = made.Count == 1 ? made[0].Id : 0; lastMade = made.Select(o => o.Id).ToList(); }
        SceneObject LastUsed(HashSet<int> exclude) => used == 0 || exclude != null && exclude.Contains(used) ? null : s.Find(used);
        static Vec3 Unit(Vec3 v) { float l = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z); return l < 1e-4f ? new Vec3(0, 0, -1) : new Vec3(v.X / l, 0, v.Z / l); }
        static Vec3 Toward(Vec3 a, Vec3 b) => Unit(b - a);
        static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Z * b.Z;
        static Vec3 Local(SceneObject r, Vec3 p) => (p - r.Position).Rotated(-r.Yaw);
        static Vec3 World(SceneObject r, Vec3 p) => r.Position + p.Rotated(r.Yaw);

        /// <summary>"with a walkway to each building" is about the buildings just mentioned, not every building in the scene.</summary>
        IEnumerable<SceneObject> Among(Ref r)
        {
            if (scope == null || r.Type == null) return s.Objects;
            var near = s.Objects.Where(o => scope.Contains(o.Id) && o.Type == r.Type).ToList();
            return near.Count > 0 ? near : s.Objects;
        }

        /// <summary>The objects a "once per object" command runs over.</summary>
        List<SceneObject> EachOf(Ref r, RelationKind kind, Command c = null)
        {
            // "a park with a pond and benches around it": the pond, not the park.
            if (r.Pronoun && !r.Implied && r.Type == null && c != null && c.WithMore && lastMade.Count > 0 && !IsFence(c.Type))
            { var l = lastMade.Select(s.Find).Where(o => o != null).ToList(); if (kind == RelationKind.On && l.All(o => o.Def.Seat) && s.Focus.Select(s.Find).Any(o => o != null && o.Def.CanSupport && !o.Def.Seat)) l.Clear(); /* the laptop goes on the desk, not on its chair */ if (l.Count > 0 && (kind != RelationKind.On || l.Any(o => o.Def.CanSupport))) return l; }
            if (r.Pronoun && r.Type != null) { var typed = s.Objects.Where(o => o.Type == r.Type && (Born(o) || s.Focus.Contains(o.Id))).ToList(); if (typed.Count > 0) return typed; }
            var all = Resolve(r, null, null); if (kind == RelationKind.On && r.Pronoun) all = Holders(all);
            if (kind == RelationKind.On && r.Pronoun && !all.Any(o => o.Def.CanSupport)) return Resolve(r, kind, null);
            return all;
        }

        static string Up(string t) => t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t.Substring(1);
        static bool IsFence(string type) => type == "fence" || type == "wall" || type == "barrier";

        /// <summary>"two chairs at each table and a candle on each one": candles go on the tables, although the chairs were mentioned last.</summary>
        List<SceneObject> Holders(List<SceneObject> l)
        {
            if (l.Count == 0 || placing == "pillow" || placing == "teddy bear" || placing == "cat" || placing == "person" || placing == "dog" || !l.All(o => o.Def.Seat && o.RefIds.Count > 0)) return l;
            var on = l.Select(o => s.Find(o.RefIds[0])).Where(o => o != null).Distinct().ToList(); return on.Count > 0 && on.All(o => o.Def.CanSupport && !o.Def.Seat) ? on : l;
        }

        /// <summary>"a chair next to a table", "park it next to a house": something indefinite that isn't there yet is part of the request.</summary>
        void Supply(Placement p)
        {
            if (p == null) return;
            foreach (var r in p.Refs)
                if (r.Type != null && (r.Indefinite || p.How == "roof") && Matches(r).Count == 0)
                {
                    var extra = Create(new Command { Type = r.Type }, r.Filters.Count == 1 && p.Kind != RelationKind.Between ? Same(r.Filters[0]) : new Placement { Layout = p.Kind == RelationKind.Between ? Layout.Row : Layout.None }, r.Filters.Count == 1 && p.Kind != RelationKind.Between ? PlaceRefs(r.Filters[0], null) : new List<SceneObject>(), Math.Max(1, r.Count));
                    foreach (var e in extra) if (r.Color != null) e.Color = r.Color;
                    if (p.Kind == RelationKind.Between && extra.Count == 2) { var gap = new Vec3(1.2f, 0, 0); extra[0].Position -= gap; extra[1].Position += gap; if (!Fits(extra[0]) || !Fits(extra[1])) throw new Reject(ErrorKind.NoSpace, "There isn't enough free room for that."); }
                    notes.Add($"I added {Describe(extra)} for that.");
                }
        }

        /// <summary>"a bush between each tree": one in every gap of a row.</summary>
        List<SceneObject> Gaps(Command c, List<SceneObject> row)
        {
            bool x = row.Max(o => o.Position.X) - row.Min(o => o.Position.X) >= row.Max(o => o.Position.Z) - row.Min(o => o.Position.Z);
            row = row.OrderBy(o => x ? o.Position.X : o.Position.Z).ToList(); var made = new List<SceneObject>(); int each = c.Vague ? 1 : c.Count; Room(each * (row.Count - 1));
            for (int i = 1; i < row.Count; i++) made.AddRange(Create(c, new Placement { Kind = RelationKind.Between }, new List<SceneObject> { row[i - 1], row[i] }, each));
            return made;
        }

        /// <summary>
        /// "a living room with a big red sofa": the ready-made scene already has a sofa, so that one changes.
        /// Null when the scene has nothing of the kind.
        /// </summary>
        string FromRecipe(Command c)
        {
            var there = recipe.Select(s.Find).Where(o => o != null && o.Type == c.Type).ToList(); if (there.Count == 0) return null;
            if (c.Place != null && c.Place.Layout == Layout.Grid && c.Place.Rows != 0 && RowsOf(c, there) is string rows) return rows;
            if (!c.Vague && c.Count > there.Count || c.Place != null && c.Place.Kind == RelationKind.Around && c.Place.Refs.Any(r => !r.Implied)) return null;
            var list = c.Vague ? there : there.Take(c.Count).ToList(); foreach (var o in list) { recipe.Remove(o.Id); if (c.Color != null) o.Color = PickColor(c.Color, o.Id, null); }
            NoteUse(c, list); var group = s.Group; s.SetFocus(lastMade); s.Group = lastMade.ToList(); var said = $"{Up(Describe(list))} {(list.Count == 1 ? "was" : "were")} already part of it.";
            void Try(Command x) { var safe = s.Clone(); int n = notes.Count; try { Apply(x); } catch (Reject) { s = safe; notes.RemoveRange(n, notes.Count - n); } s.SetFocus(lastMade); s.Group = lastMade.ToList(); }
            var it = new Ref { Pronoun = true, Plural = list.Count > 1, Text = list.Count > 1 ? "them" : "it" };
            if (c.Scale != 1) Try(new Command { Op = Op.Resize, Targets = { it }, Amount = c.Scale });
            if (c.Place != null && !c.Place.Refs.Any(r => r.Pronoun) && c.Name == null && (c.Place.Kind != RelationKind.None || c.Place.Layout != Layout.None && list.Count > 1)) Try(new Command { Op = Op.Move, Targets = { it }, Place = c.Place });
            if (c.FaceTarget != null) Try(new Command { Op = Op.Face, Targets = { it }, FaceTarget = c.FaceTarget, Toggle = c.Toggle });
            s.Group = group; return said;
        }

        /// <summary>Hangs a gate in a fence: in the opening when it has one, otherwise in the middle of the front.</summary>
        string GateIn(Command c)
        {
            var panels = s.Objects.Where(o => IsFence(o.Type) && o.Def.Stretches && o.Pose == Pose.Upright).ToList(); if (panels.Count == 0) return null;
            var recent = panels.Where(o => Born(o) || s.Focus.Contains(o.Id) || s.Group.Contains(o.Id)).ToList(); if (recent.Count > 0) panels = recent;
            var kind = c.Place?.Kind ?? RelationKind.None; Func<SceneObject, bool> flat = o => Math.Abs(new Vec3(1, 0, 0).Rotated(o.Yaw).X) > 0.7f;
            bool side = kind == RelationKind.LeftOf || kind == RelationKind.RightOf; var row = panels.Where(o => flat(o) != side).ToList(); if (row.Count == 0) row = panels;
            var pick = kind == RelationKind.Behind ? row.OrderByDescending(o => o.Position.Z).First() : kind == RelationKind.LeftOf ? row.OrderBy(o => o.Position.X).First() : kind == RelationKind.RightOf ? row.OrderByDescending(o => o.Position.X).First() : row.OrderBy(o => o.Position.Z).First();
            var line = panels.Where(o => Math.Abs(Local(pick, o.Position).Z) < 0.1f && Math.Abs((o.Yaw - pick.Yaw) % 180) < 1).OrderBy(o => Local(pick, o.Position).X).ToList();
            float Left(SceneObject o) => Local(pick, o.Position).X - o.Size.X / 2; float Right(SceneObject o) => Local(pick, o.Position).X + o.Size.X / 2;
            var gate = New(c, c.Color); float need = gate.Size.X + 0.04f, at = (Left(line[0]) + Right(line[line.Count - 1])) / 2; var here = pick.Clone();
            for (int i = 1; i < line.Count; i++) if (Left(line[i]) - Right(line[i - 1]) > 0.8f) { at = (Left(line[i]) + Right(line[i - 1])) / 2; break; }
            foreach (var o in line.ToList())
            {
                float a = Left(o), b = Right(o); if (b <= at - need / 2 || a >= at + need / 2) continue;
                var parts = new[] { (a, Math.Min(b, at - need / 2)), (Math.Max(a, at + need / 2), b) }.Where(p => p.Item2 - p.Item1 > 0.3f).ToList();
                if (parts.Count == 0) { s.Objects.Remove(gate); throw new Reject(ErrorKind.NoSpace, $"The {o.Type} is too short for a gate."); }
                for (int k = 0; k < parts.Count; k++)
                {
                    var p = k == 0 ? o : Twin(o); if (k > 0) { p.Relation = o.Relation; p.RefIds = o.RefIds.ToList(); }
                    p.Length = (parts[k].Item2 - parts[k].Item1) / (Catalog.Get(o.Type).Size.X * o.Scale); p.Position = World(here, new Vec3((parts[k].Item1 + parts[k].Item2) / 2, 0, 0));
                }
            }
            gate.Yaw = here.Yaw; gate.Position = World(here, new Vec3(at, 0, 0)); gate.Relation = here.Relation; gate.RefIds = here.RefIds.ToList(); if (!RelationChecker.Holds(s, gate)) Forget(gate);
            RequireFit(gate, null, "put"); NoteUse(c, new List<SceneObject> { gate }); s.SetFocus(new[] { gate.Id }); return $"Added {gate.Name} to the {here.Type}.";
        }

        /// <summary>What "along ..." or "on both sides of ..." refers to. Several paths mean all of them; of several roads the longest is the main one.</summary>
        List<SceneObject> Guides(Ref r, bool several)
        {
            if (r.Pronoun)
            {
                var it = EachOf(r, RelationKind.Along);
                if (r.Type == null && it.Count > 1 && it.Any(o => o.Def.Stretches)) it = it.Where(o => o.Def.Stretches).ToList();
                return it;
            }
            var found = Matches(r);
            if (found.Count == 0 && r.Type != null && !r.Plural && (r.Indefinite || r.Type == "street" && s.Objects.Any(Born))) found = Lacking(r);
            if (found.Count <= 1 || r.All || r.Plural) return found.Count == 1 ? found : Resolve(r, null, null);
            var born = found.Where(Born).ToList(); if (born.Count > 0) return several ? born : born.Take(1).ToList();
            if (s.Focus.Count == 1 && found.Any(o => o.Id == s.Focus[0])) return new List<SceneObject> { s.Find(s.Focus[0]) };
            if (several && found.All(o => o.Def.Path)) { notes.Add($"I did this for all {found.Count} {Plural(found[0].Type)}."); return found; }
            if (found[0].Def.Stretches)
            {
                var pick = found.OrderByDescending(o => o.Size.X).ThenBy(o => s.History.Contains(o.Id) ? -s.History.IndexOf(o.Id) : 1).First();
                notes.Add($"There are {found.Count} {Plural(pick.Type)}, so I used {pick.Name}."); return new List<SceneObject> { pick };
            }
            return Resolve(r, null, null);
        }

        /// <summary>Where a thing goes when nobody says: the middle of the scene, or in front of the person walking there.</summary>
        /// <summary>
        /// The world is 60 metres wide, but "the corner" of a living room is a few steps from the sofa: the room is as big as what stands in it.
        /// It stays the same until something stands outside it.
        /// </summary>
        float RoomFor(List<SceneObject> group)
        {
            var others = s.Objects.Where(o => !group.Contains(o)).Select(o => o.Bounds).ToList(); float size = group.Max(g => Math.Max(g.Size.X, g.Size.Z));
            float reach = others.Count == 0 ? 0 : others.Max(b => Math.Max(Math.Max(-b.Min.X, b.Max.X), Math.Max(-b.Min.Z, b.Max.Z)));
            if (s.Room > 0 && reach <= s.Room + 0.05f && size < s.Room) return s.Room;
            return s.Room = Math.Min(Catalog.RoomHalf, Math.Max(5, (float)Math.Ceiling(reach + 1 + size)));
        }

        Vec3 Center(Placement p, List<SceneObject> group)
        {
            Solver.Avoid = null;
            if (Viewer == null) return new Vec3();
            var v = Viewer.Value; Solver.Avoid = v.Position; float size = group.Max(g => Math.Max(g.Size.X, g.Size.Z)), d = 2.5f + size * 0.75f;
            string how = p?.How ?? ""; if (p != null && p.Distance >= 0) d = p.Distance + size / 2;
            var to = how.EndsWith("back") ? new Vec3(0, 0, -d) : how.EndsWith("left") ? new Vec3(-d, 0, 0) : how.EndsWith("right") ? new Vec3(d, 0, 0) : how.EndsWith("near") ? new Vec3(1, 0, d * 0.7f) : new Vec3(0, 0, d);
            var at = v.Position + to.Rotated(v.Yaw); const float edge = Catalog.RoomHalf - 1;
            return new Vec3(Math.Max(-edge, Math.Min(edge, at.X)), 0, Math.Max(-edge, Math.Min(edge, at.Z)));
        }

        // ---- along roads, paths and fences ----

        /// <summary>True when the footprint of a standing object touches a flat one.</summary>
        static bool Covers(SceneObject flat, SceneObject o)
        {
            Func<SceneObject, SolidBox> foot = x => new SolidBox(new Vec3(x.Position.X, 0, x.Position.Z), new Vec3(x.Size.X / 2, 1, x.Size.Z / 2), x.Yaw);
            return SolidBox.Overlap(foot(flat), foot(o), 0.03f);
        }

        /// <summary>
        /// Stands objects beside something long, evenly spaced and turned towards it, in its own direction, so it works for
        /// roads and paths at any angle. Alternate members go to the opposite side when both are wanted. Returns how many fitted.
        /// </summary>
        /// <summary>Set while buildings may take any free plot along a road instead of evenly shared ones.</summary>
        bool roam;

        int LineUp(List<SceneObject> group, SceneObject r, int sides, int side, float every, float distance, HashSet<int> ignore, bool keepYaw, bool partial, out string why)
        {
            why = null; int placed = 0; var start = group.Select(g => g.Clone()).ToList();
            var skip = new HashSet<int>(ignore ?? new HashSet<int>()); skip.UnionWith(group.Select(g => g.Id));
            var obstacles = s.Objects.Where(x => !skip.Contains(x.Id) && x != r).ToList(); if (!r.Def.Flat) obstacles.Add(r);
            var crossing = s.Objects.Where(x => x != r && (x.Def.Road || x.Def.Path || x.Type == "railway" || x.Def.Water) && !skip.Contains(x.Id)).ToList();
            var ways = Doored(group[0]) || !r.Def.Road ? new List<SceneObject>() : obstacles.Where(x => Doored(x) && x.SupportId == 0 && Away(x, r) < 14 && Between(x.Yaw, FacingYaw(x, r)) < 20).Select(x => Doorstep(x, Away(x, r))).ToList();
            float length = r.Size.X, half = r.Size.Z / 2;
            for (int k = 0; k < sides; k++)
            {
                var row = group.Where((g, i) => i % sides == k).ToList(); if (row.Count == 0) continue;
                int sg = k == 0 ? side : -side; float step = every > 0 ? every : length / row.Count, first = every > 0 ? -(row.Count - 1) / 2f * every : -length / 2 + step / 2;
                for (int i = 0; i < row.Count; i++)
                {
                    var o = row[i]; bool front = o.Def.HasFront && !keepYaw;
                    if (front || !keepYaw && o.Yaw == 0) o.Yaw = Norm(r.Yaw + (sg > 0 || !front ? 0 : 180));
                    double a = (o.Yaw - r.Yaw) * Math.PI / 180; float deep = (float)(Math.Abs(Math.Cos(a)) * o.Size.Z + Math.Abs(Math.Sin(a)) * o.Size.X) / 2;
                    float big = Math.Max(o.Size.X, o.Size.Z), ideal = distance >= 0 ? distance : o.Type == "house" ? 3.8f : big > 3 ? 1.2f : big > 1.2f ? 0.5f : 0.25f, x0 = first + i * step, play = roam ? length : Math.Min(Math.Max(step * 0.48f, 0.3f), 4); // a building takes any free plot
                    var tries = new List<(float cost, float x, float gap)>();
                    for (int g = 0; g < (distance >= 0 ? 1 : 14); g++)
                    {
                        float gap = ideal > 3 && distance < 0 ? ideal - g * 0.3f : ideal + g * 0.3f, cost = Math.Abs(gap - ideal) * 1.5f; if (gap < 0.6f && distance < 0 && ideal > 3 || g > 0 && gap > 3.8f) break; // houses have a front yard when there is room for one
                        for (float dx = 0; dx <= play; dx += 0.25f) { tries.Add((dx + cost, x0 + dx, gap)); if (dx > 0) tries.Add((dx + cost + 0.01f, x0 - dx, gap)); }
                    }
                    bool ok = false;
                    foreach (bool clear in ways.Count > 0 ? new[] { true, false } : new[] { false }) if (!ok) foreach (var t in tries.OrderBy(t => t.cost))
                    {
                        if (Math.Abs(t.x) > length / 2 + 0.3f) continue;
                        o.Position = World(r, new Vec3(t.x, 0, sg * (half + t.gap + deep))); o.Position.Y = 0; o.SupportId = 0; Solver.CandidatesTested++;
                        if (!SpatialSolver.Valid(s, o, obstacles) || crossing.Any(c => Covers(c, o)) || clear && ways.Any(w => Covers(w, o))) continue;
                        ok = true; break;
                    }
                    if (ok) { SpatialSolver.Remember(o, RelationKind.Along, new[] { r }, -1); obstacles.Add(o); placed++; continue; }
                    o.Position = new Vec3(0, -100, 0);
                    if (!partial) { for (int g = 0; g < group.Count; g++) { group[g].Position = start[g].Position; group[g].Yaw = start[g].Yaw; group[g].SupportId = start[g].SupportId; } why = $"There isn't enough free room for {(group.Count > 1 ? group.Count + " " + Plural(o.Type) : "the " + o.Type)} along the {r.Type}."; return 0; }
                }
            }
            return placed;
        }

        static float Norm(float yaw) { yaw %= 360; return yaw < 0 ? yaw + 360 : yaw; }

        static RelationKind[] Ends(SceneObject r) { var x = new Vec3(1, 0, 0).Rotated(r.Yaw); return Math.Abs(x.X) >= Math.Abs(x.Z) ? new[] { RelationKind.LeftOf, RelationKind.RightOf } : new[] { RelationKind.Behind, RelationKind.InFront }; }

        /// <summary>Which side of a road an object stands on, in the road's own frame.</summary>
        static int SideOf(SceneObject r, SceneObject o) => Local(r, o.Position).Z >= 0 ? 1 : -1;

        /// <summary>"trees along the road", "streetlights on each side of the walkway", "a bench on both sides of the statue"</summary>
        string AddAlong(Command c)
        {
            c = Copy(c); var place = c.Place; var anchors = c.With ? s.Focus.ToList() : null; var made = new List<SceneObject>();
            var guides = Guides(place.Refs[0], true); bool both = place.Sides == 2, linear = guides[0].Def.Stretches; var t = Catalog.Get(c.Type);
            if (t.HasFloors && c.Floors == 0 && (c.Vague || c.Count > 1)) c.Floors = -1;
            var color = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color;
            foreach (var r in guides)
            {
                if (r.Def.Road && t.Vehicle)
                {
                    int cars = c.Vague ? Math.Max(2, Math.Min(40, (int)(Math.Min(r.Size.X, 48) / 6 + Math.Max(0, r.Size.X - 48) / 12))) : c.Count * (c.PerSide ? 2 : 1); Room(cars);
                    made.AddRange(OnRoad(c, r, cars, guides.Count == 1)); continue;
                }
                var probe = new SceneObject { Type = c.Type, Scale = c.Scale, Length = c.Length }; float big = Math.Max(probe.Size.X, probe.Size.Z);
                if (!r.Def.Stretches)
                {
                    int half = c.PerSide ? c.Count : c.Vague ? (Math.Max(r.Size.X, r.Size.Z) > 3 && big < 1.5f ? 2 : 1) : Math.Max(1, c.Count / 2), rest = c.PerSide || c.Vague || c.Count == 1 ? half : c.Count - half; Room(half + rest);
                    var kinds = Ends(r); if (!both) { made.AddRange(Create(c, new Placement { Kind = RelationKind.Near, Layout = c.Count > 1 ? Layout.Row : Layout.None }, new List<SceneObject> { r }, Math.Max(1, c.Count))); continue; }
                    for (int k = 0; k < 2; k++) { int n = k == 0 ? rest : half; made.AddRange(Create(c, new Placement { Kind = kinds[k], Layout = n > 1 ? Layout.Row : Layout.None, Distance = place.Distance }, new List<SceneObject> { r }, n)); }
                    continue;
                }
                float every = place.Every, length = r.Size.X; bool post = big < 1.2f;
                int perSide = every > 0 ? (int)Math.Floor((length - 0.4f) / every) + 1
                    : Math.Max(1, Math.Min(60, (int)Math.Round(length / (r.Def.Path && post ? 2.5f : Math.Max(post ? 5 : 4, big + 2)))));
                int sides = both ? 2 : place.Sides == 1 ? 1 : c.Vague || every > 0 ? (r.Def.Road || r.Def.Path) ? 2 : 1 : c.Count >= 6 && c.Count % 2 == 0 ? 2 : 1;
                int count = c.Vague || every > 0 && c.Count == 1 ? perSide * sides : c.PerSide ? c.Count * 2 : sides == 2 && c.Count == 1 ? 2 : c.Count; Room(count);
                var group = new List<SceneObject>(); for (int i = 0; i < count; i++) group.Add(New(c, color));
                bool some = c.Vague || every > 0; string why = null; int fitted = 0;
                foreach (int side in new[] { 1, -1 }) { fitted = LineUp(group, r, sides, side, every, place.Distance, null, false, some, out why); if (fitted == count || sides == 2 && fitted > 0) break; }
                if (fitted < count && !some && every < 0 && sides == 1) fitted = LineUp(group, r, 2, 1, -1, place.Distance, null, false, false, out why);
                if (fitted < count && !some && every < 0 && r.Def.Road && group.All(Doored))
                { roam = true; foreach (int side in new[] { 1, -1 }) if (fitted < count) fitted = LineUp(group, r, sides, side, -1, place.Distance, null, false, false, out _); if (fitted < count && sides == 1) fitted = LineUp(group, r, 2, 1, -1, place.Distance, null, false, false, out _); roam = false; }
                if (fitted < count && !some && every < 0 && r.Def.Road && Grow(r, group, sides, null, () => LineUp(group, r, sides, 1, -1, place.Distance, null, false, false, out _) == count)) fitted = count;
                foreach (var o in group.Where(o => o.Position.Y < -50).ToList()) { s.Objects.Remove(o); group.Remove(o); }
                if (fitted == 0) throw Refuse(why ?? $"There isn't enough free room for {Plural(c.Type)} along the {r.Type}.");
                made.AddRange(group);
            }
            if (c.FaceTarget != null) FaceAll(made, c.FaceTarget, c.Toggle);
            NoteUse(c, made); s.SetFocus(anchors != null && anchors.Count > 0 ? anchors : made.Select(o => o.Id));
            return $"Added {Describe(made)} {(both ? "on both sides of" : "along")} {(guides.Count > 1 ? $"{guides.Count} {Plural(guides[0].Type)}" : "the " + guides[0].Type)}.";
        }

        void Room(int more) { if (s.Objects.Count + more > MaxObjects) throw new Reject(ErrorKind.InvalidValue, $"The scene is limited to {MaxObjects} objects."); }

        /// <summary>Additions that need more than one placement; null when the ordinary way will do.</summary>
        string AddWide(Command c)
        {
            if (!Solver.Baseline && c.Type != "" && !c.MayMoveExisting && c.FaceTarget == null && c.Name == null)
            {
                bool nowhere = c.Place == null || c.With && c.Place.Refs.All(r => r.Implied) && c.Place.Layout == Layout.None; var t = Catalog.Get(c.Type);
                // A hundred buildings need streets between them.
                if (!c.With && c.Place == null && c.Count >= 16 && !c.Vague && Doored(new SceneObject { Type = c.Type }) && c.Type != "kiosk") return District(c, c.Type == "building" ? "city" : "town", false);
                if (t.Vehicle && c.Type != "train" && (c.Vague || c.Count >= 4) && (nowhere && (c.Vague || c.Count >= 12) && (recipe != null || s.Objects.Count(Doored) >= 8) || c.Place != null && c.Place.Kind == RelationKind.On && c.Place.Refs.Count == 1 && c.Place.Refs[0].Type == "street" && c.Place.Refs[0].Number == 0 && c.Count >= (s.Objects.Count(o => o.Type == "street") == 1 ? 4 : 12)))
                { var roads = s.Objects.Where(o => o.Type == "street" && o.SupportId == 0).ToList(); if (roads.Count > 1 || roads.Count == 1 && roads[0].Size.X > 40) { var said = Traffic(c, roads); if (said != null) return said; } }
            }
            if (c.Type == "" && (c.Name != null || c.Place != null && (c.Place.How != "" || c.Place.Kind == RelationKind.Along)))
            {
                var same = LastUsed(null) ?? s.Focus.Select(s.Find).LastOrDefault(o => o != null) ?? throw new Reject(ErrorKind.MissingReference, "Another what? Name the object.");
                c = Copy(c); c.Type = same.Type; c.Color = c.Color ?? same.Color; if (c.Scale == 1) c.Scale = same.Scale; if (c.Floors == 0) c.Floors = same.Floors;
            }
            if (Solver.Baseline) return null;
            if (c.Type == "gate" && c.Count == 1 && (c.Place == null || c.Place.Refs.Count == 0 || c.Place.Refs[0].Pronoun || IsFence(c.Place.Refs[0].Type ?? "") || c.With)) { var gate = GateIn(c); if (gate != null) return gate; }
            if (recipe != null && c.With)
            {
                var part = FromRecipe(c); if (part != null) return part;
                int had = recipe.Select(s.Find).Count(o => o != null && o.Type == c.Type); if (had > 1 && had < c.Count && !c.Vague && c.Color == null && c.Scale == 1 && c.Name == null && (c.Place == null || c.Place.Refs.All(r => r.Implied))) { c = Copy(c); c.Count -= had; }
                if (c.Place != null && c.Place.Refs.Count == 1 && c.Place.Refs[0].Implied && c.Name == null && (c.WithMore || done[done.Count - 1].Op == Op.AddScene))
                {
                    // Something new for the whole scene: beside its road when it is a building, otherwise wherever there is room.
                    c = Copy(c); c.With = false; c.Place = null; var road = s.Objects.Where(o => o.Def.Road && o.Def.Stretches && Born(o)).OrderByDescending(o => o.Size.X).FirstOrDefault();
                    if (road != null && Catalog.Get(c.Type).HasFront && !Catalog.Get(c.Type).OnRoads)
                    {
                        Room(c.Count); var beside = new List<SceneObject>(); for (int i = 0; i < c.Count; i++) beside.Add(New(c, c.Color));
                        if (LineUp(beside, road, 1, 1, -1, -1, null, false, false, out _) > 0 || LineUp(beside, road, 1, -1, -1, -1, null, false, false, out _) > 0 || beside.Count > 1 && LineUp(beside, road, 2, 1, -1, -1, null, false, false, out _) > 0) { NoteUse(c, beside); s.SetFocus(lastMade); return $"Added {Describe(beside)}."; }
                        if (beside.All(Doored) && s.Objects.Where(Doored).All(Born))
                        {
                            foreach (var o in beside) o.Position = new Vec3(0, -100, 0); var safe = s.Clone(); int n = notes.Count;
                            try { TidyUp(new Command { Op = Op.Tidy }); NoteUse(c, beside); recipe.AddRange(lastMade); s.SetFocus(lastMade); return $"Added {Describe(beside)}."; } catch (Reject) { s = safe; notes.RemoveRange(n, notes.Count - n); beside = beside.Select(o => s.Find(o.Id)).ToList(); }
                        }
                        foreach (var o in beside) s.Objects.Remove(o);
                    }
                    return Add(c);
                }
            }
            scope = c.With && s.Focus.Count > 0 ? s.Focus.ToList() : null;
            try
            {
                if (c.Name == "sides" || c.Place != null && c.Place.Kind == RelationKind.Along) return AddAlong(c);
                if (c.Name == "fence") return FenceAround(c);
                // "a crosswalk across the road", "a bridge over the road" lie on it, not on its far side.
                if (c.Place != null && c.Place.How == "opposite" && c.Place.Refs.Count == 1 && (c.Type == "bridge" || Catalog.Get(c.Type).OnRoads)) { c = Copy(c); c.Place = new Placement { Kind = RelationKind.On, Refs = c.Place.Refs }; return Add(c); }
                if (c.Place != null && c.Place.How == "opposite") return AddOpposite(c);
            }
            finally { scope = null; }
            return null;
        }

        /// <summary>Placements the ordinary solver has no relation for. True when the group has been placed.</summary>
        bool ArrangeWide(List<SceneObject> group, Placement p, List<SceneObject> refs, HashSet<int> alsoIgnore, bool keepYaw)
        {
            if (Solver.Baseline) return false;
            var def = group[0].Def; var ignore = new HashSet<int>(group.Select(g => g.Id)); if (alsoIgnore != null) ignore.UnionWith(alsoIgnore); string why;
            if (p != null && p.How.StartsWith("viewer") && Viewer != null && p.Kind != RelationKind.None)
            { Arrange(group, new Placement { Layout = p.Layout, How = p.How, Distance = p.Distance }, new List<SceneObject>(), alsoIgnore, keepYaw); return true; }
            // "a driveway in front of the house" leads to its door.
            if (p != null && p.Kind == RelationKind.InFront && p.How == "" && p.Layout == Layout.None && group.Count == 1 && def.Path && refs.Count == 1 && Doored(refs[0]) && !keepYaw)
            {
                var o = group[0]; var b = refs[0]; var (at, yaw, on) = (o.Position, o.Yaw, o.SupportId); o.Yaw = Norm(b.Yaw + 90); o.SupportId = 0; o.Position = World(b, new Vec3(0, 0, -(b.Size.Z + o.Size.X) / 2 - Math.Max(0.02f, p.Distance))); o.Position.Y = 0;
                if (Fits(o, ignore)) { SpatialSolver.Remember(o, RelationKind.InFront, refs, p.Distance); if (RelationChecker.Holds(s, o)) return true; }
                o.Position = at; o.Yaw = yaw; o.SupportId = on;
            }
            // "a gas station next to the road" stands along it, not at its end.
            if (p != null && p.Kind == RelationKind.Near && p.How == "" && p.Distance < 0 && p.Layout == Layout.None && refs.Count == 1 && (refs[0].Def.Road || refs[0].Def.Path && def.HasFront) && refs[0].Def.Stretches && !def.Vehicle && !def.Flat && !keepYaw && LineUp(group, refs[0], 1, SideOf(refs[0], group[0]), -1, -1, alsoIgnore, keepYaw, false, out why) == group.Count) return true;
            if (p != null && p.Kind == RelationKind.Along && refs.Count == 1)
            {
                var r = refs[0];
                if (!r.Def.Stretches) { Arrange(group, new Placement { Kind = RelationKind.Near, Layout = group.Count > 1 ? Layout.Row : Layout.None }, refs, alsoIgnore, keepYaw); return true; }
                if (r.Def.Road && def.Vehicle) { Arrange(group, new Placement { Kind = RelationKind.On }, refs, alsoIgnore, keepYaw); return true; }
                int sides = p.Sides == 0 ? group.Count >= 6 && r.Def.Flat ? 2 : 1 : p.Sides, near = SideOf(r, group[0]);
                foreach (var (n, side) in new[] { (sides, near), (sides, -near), (2, near) }) if (LineUp(group, r, n, side, p.Every, p.Distance, alsoIgnore, keepYaw, false, out why) == group.Count) return true;
                if (r.Def.Road && p.Every < 0 && Grow(r, group, sides, alsoIgnore, () => LineUp(group, r, sides, near, -1, p.Distance, alsoIgnore, keepYaw, false, out _) == group.Count)) return true;
                throw Refuse($"There isn't enough free room for {(group.Count > 1 ? group.Count + " " + Plural(group[0].Type) : "the " + group[0].Type)} along the {r.Type}.");
            }
            if (p != null && p.How.StartsWith("scene ")) { InScene(group, p, alsoIgnore); return true; }
            if (p != null && (p.How == "before" || p.How == "after") && refs.Count == 1)
            {
                if (!StraightOut(group, refs[0], p, ignore, keepYaw)) { var q = Same(p); q.How = ""; q.Kind = InWorld(p.Kind, refs[0]); Arrange(group, q, refs, alsoIgnore, keepYaw); }
                return true;
            }
            if (p != null && p.How == "door" && refs.Count == 1) { BesideDoor(group, refs[0], ignore, p.Corner); return true; }
            if (p != null && p.How == "corners") { OnCorners(group, refs, ignore); return true; }
            if (p != null && p.How == "ends" && refs.Count == 1) { AtBothEnds(group, refs[0], ignore); return true; }
            if (BesideRoad(group, p, refs, alsoIgnore, keepYaw)) return true;
            if (p != null && p.How == "end" && refs.Count == 1) { AtEnd(group, refs[0], ignore); return true; }
            // Bridges and crossings go across; nothing else hangs in the air.
            if (group.Count == 1 && refs.Count == 1 && p != null && (group[0].Type == "bridge" && (refs[0].Def.Flat) || def.OnRoads && refs[0].Def.Road && refs[0].Def.Stretches))
            { Cross(group[0], refs[0], ignore); return true; }
            // "a crosswalk near the traffic lights" is on the road there.
            if (def.OnRoads && refs.Count > 0 && !refs[0].Def.Road && p != null && p.Kind != RelationKind.Along)
            {
                var way = s.Objects.Where(o => o.Def.Road && o.Def.Stretches && !group.Contains(o)).OrderBy(o => Bounds3.FlatGap(o.Bounds, refs[0].Bounds)).FirstOrDefault(); if (way == null) return false;
                foreach (var g in group) { Cross(g, way, ignore, Local(way, refs[0].Position).X); ignore.Remove(g.Id); } return true;
            }
            if (def.OnRoads && refs.Count == 0 && (p == null || p.Kind == RelationKind.None))
            {
                var road = s.Objects.LastOrDefault(o => o.Def.Road && o.Def.Stretches); if (road == null) return false;
                foreach (var g in group) { Cross(g, road, ignore); ignore.Remove(g.Id); }
                return true;
            }
            // Trains and boats look for their own ground when nothing else was said.
            if (refs.Count == 0 && (p == null || p.Kind == RelationKind.None && p.Layout == Layout.None) && (group[0].Type == "train" || def.Floats && group[0].Type != "duck"))
            {
                var under = s.Objects.LastOrDefault(o => group[0].Type == "train" ? o.Type == "railway" : o.Def.Water); if (under == null) return false;
                foreach (var g in group) { if (group[0].Type == "train" && !keepYaw) g.Yaw = under.Yaw + 90; if (!Solver.Place(s, g, RelationKind.On, new[] { under }, -1, ignore, out _, group[0].Type == "train")) return false; ignore.Remove(g.Id); }
                return true;
            }
            if (p != null && p.Kind == RelationKind.Above && refs.Count == 1 && (group[0].Type == "umbrella" || group[0].Type == "floor lamp" || group[0].Type == "streetlight" || def.Clearance > 1.5f)) { p.Kind = RelationKind.Near; return false; }
            // "park it in the driveway"
            if (def.Vehicle && refs.Count == 1 && refs[0].Def.Path && p != null && (p.Kind == RelationKind.On || p.Loose))
            {
                foreach (var g in group)
                {
                    bool ok = false; var r = refs[0];
                    for (int i = 0; i <= 12 && !ok; i++) foreach (int sg in new[] { 1, -1 })
                    {
                        g.Position = World(r, new Vec3(sg * i * 0.25f, 0, 0)); g.Position.Y = r.SurfaceY; g.Yaw = Norm(r.Yaw + 90); g.SupportId = r.Id;
                        if (!s.Objects.Any(x => x != g && x != r && !ignore.Contains(x.Id) && g.Collides(x)) && RelationChecker.InRoom(g) && g.FitsOnSurfaceOf(r, 0.4f)) { ok = true; break; }
                    }
                    if (!ok || !RelationChecker.Supported(s, g)) { g.SupportId = 0; g.Position.Y = 0; if (!Solver.Place(s, g, RelationKind.Near, new[] { r }, -1, ignore, out why)) throw Refuse(why); }
                    else SpatialSolver.Remember(g, RelationKind.On, new[] { r }, -1);
                    ignore.Remove(g.Id);
                }
                return true;
            }
            return false;
        }

        void Cross(SceneObject o, SceneObject r, HashSet<int> ignore, float from = 0)
        {
            float yaw0 = o.Yaw; bool wide = r.Def.Water; if (wide && o.Type == "bridge") o.Scale = Math.Max(o.Scale, (r.Size.Z + 0.8f) / o.Def.Size.Z);
            var taken = s.Objects.Where(x => x != o && !ignore.Contains(x.Id) && x.Type == o.Type).ToList();
            float end = Math.Max(0, r.Size.X / 2 - o.Size.X / 2); from = Math.Max(-end, Math.Min(end, from));
            for (float d = 0; d <= Math.Max(0.1f, end + Math.Abs(from)); d += 0.5f) foreach (int sg in new[] { 1, -1 })
            {
                if (d > 0 && Math.Abs(from + sg * d) > end + 0.01f) continue;
                o.Yaw = r.Yaw; o.Position = World(r, new Vec3(from + sg * d, 0, 0)); o.SupportId = 0; o.Position.Y = 0;
                if (o.Def.OnRoads) { o.Lanes = r.Lanes; o.Bikes = r.Bikes; o.SupportId = r.Id; o.Position.Y = r.SurfaceY; }
                if (taken.Any(x => Covers(x, o)) || s.Objects.Any(x => x != o && x != r && !ignore.Contains(x.Id) && o.Collides(x)) || !RelationChecker.InRoom(o)) continue;
                SpatialSolver.Remember(o, o.Def.OnRoads ? RelationKind.On : RelationKind.None, o.Def.OnRoads ? new[] { r } : new SceneObject[0], -1); return;
            }
            // Boats make way for a bridge.
            var afloat = wide ? s.Objects.Where(x => x != o && x.SupportId == r.Id && x.Def.Floats && !ignore.Contains(x.Id)).ToList() : new List<SceneObject>(); var were = afloat.Select(x => x.Clone()).ToList();
            for (float d = 0; afloat.Count > 0 && d <= r.Size.X / 2 - o.Size.X / 2; d += 0.5f) foreach (int sg in new[] { 1, -1 })
            {
                for (int i = 0; i < afloat.Count; i++) { afloat[i].Position = were[i].Position; afloat[i].Yaw = were[i].Yaw; }
                o.Yaw = r.Yaw; o.Position = World(r, new Vec3(sg * d, 0, 0)); o.SupportId = 0; o.Position.Y = 0; var left = new HashSet<int>(afloat.Where(o.Collides).Select(x => x.Id));
                if (s.Objects.Any(x => x != o && x != r && !ignore.Contains(x.Id) && !left.Contains(x.Id) && o.Collides(x)) || !RelationChecker.InRoom(o)) continue;
                bool all = true; int moved = left.Count; foreach (var x in afloat.Where(x => left.Contains(x.Id)).ToList()) { if (!Solver.Place(s, x, RelationKind.On, new[] { r }, -1, left, out _)) { all = false; break; } left.Remove(x.Id); }
                if (!all) continue; Forget(o); notes.Add($"I moved {(moved == 1 ? "a " + afloat[0].Type : "the boats")} aside for the {o.Type}."); return;
            }
            for (int i = 0; i < afloat.Count; i++) { afloat[i].Position = were[i].Position; afloat[i].Yaw = were[i].Yaw; }
            o.Yaw = yaw0; throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for the {o.Type} across the {r.Type}.");
        }

        /// <summary>"at the end of the road"</summary>
        void AtEnd(List<SceneObject> group, SceneObject r, HashSet<int> ignore, int only = 0)
        {
            foreach (var o in group)
            {
                bool ok = false; bool across = r.Size.X >= r.Size.Z || r.Def.Stretches; float half = (across ? r.Size.X : r.Size.Z) / 2;
                foreach (int sg in only != 0 ? new[] { only } : new[] { 1, -1 })
                {
                    var outward = (across ? new Vec3(sg, 0, 0) : new Vec3(0, 0, -sg)).Rotated(r.Yaw); o.Yaw = Norm(SpatialSolver.YawTowards(outward * -1)); o.SupportId = 0;
                    for (float gap = 0.3f; gap < 3 && !ok; gap += 0.4f) for (int k = 0; k <= 8 && !ok; k++) foreach (int m in new[] { 1, -1 })
                    {
                        var side = new Vec3(-outward.Z, 0, outward.X); o.Position = r.Position + outward * (half + gap + o.Size.Z / 2) + side * (m * k * 0.5f); o.Position.Y = 0;
                        if (Fits(o, ignore)) { ok = true; break; }
                    }
                    if (ok) break;
                }
                if (!ok) throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for the {o.Type} at the end of the {r.Type}. The {r.Type} may reach the edge of the scene.");
                SpatialSolver.Remember(o, RelationKind.Near, new[] { r }, -1); if (!RelationChecker.Holds(s, o)) Forget(o); ignore.Remove(o.Id);
            }
        }

        // ---- paths ----

        /// <summary>The middle of the front of a building, or of the side nearest to where the path comes from.</summary>
        static Vec3 Door(SceneObject b, Vec3 from)
        {
            var to = Local(b, from); float x = b.Size.X / 2, z = b.Size.Z / 2; bool front = b.Def.HasFront || b.Def.OffRoad && b.Def.Group == "Buildings";
            if (front && -to.Z > z * 0.6f && Math.Abs(to.X) < -to.Z * 3) return World(b, new Vec3(0, 0, -z));
            return Math.Abs(to.X) / Math.Max(x, 0.1f) > Math.Abs(to.Z) / Math.Max(z, 0.1f) ? World(b, new Vec3(Math.Sign(to.X) * x, 0, 0)) : World(b, new Vec3(0, 0, Math.Sign(to.Z) * z));
        }

        static Vec3 Closest(SceneObject r, Vec3 p) { var l = Local(r, p); float x = r.Size.X / 2, z = r.Size.Z / 2; if (r.Def.Stretches && x > 1.5f) x -= 0.8f; return World(r, new Vec3(Math.Max(-x, Math.Min(x, l.X)), 0, Math.Max(-z, Math.Min(z, l.Z)))); }

        /// <summary>Lays one path object from a to b, reaching slightly into both. False when something stands in the way.</summary>
        bool Lay(SceneObject path, Vec3 a, Vec3 b, float into, List<SceneObject> ends, HashSet<int> ignore)
        {
            var d = b - a; float l = (float)Math.Sqrt(d.X * d.X + d.Z * d.Z); if (l < 0.5f) return false;
            var u = Unit(d); a -= u * into; b += u * into; l += 2 * into;
            path.Length = l / (Catalog.Get(path.Type).Size.X * path.Scale); path.Yaw = Norm((float)(Math.Atan2(-u.Z, u.X) * 180 / Math.PI));
            path.Position = (a + b) * 0.5f; path.Position.Y = 0; path.SupportId = 0; path.RefIds = ends.Select(e => e.Id).ToList(); path.Relation = RelationKind.Link; path.Distance = -1; Solver.CandidatesTested++;
            if (!RelationChecker.InRoom(path)) return false;
            foreach (var x in s.Objects)
            {
                if (x == path || ends.Contains(x) || ignore != null && ignore.Contains(x.Id)) continue;
                if (path.Collides(x)) return false;
                if (!x.Def.Flat && x.SupportId == 0 && !x.Def.OffRoad && Math.Max(x.Size.X, x.Size.Z) < 9 && Covers(path, x)) return false; // don't pave over a bench
                if (x.Def.Water && Covers(path, x)) return false;
            }
            return true;
        }

        /// <summary>Finds a free straight route between two things: the direct one first, then ones that meet a road further along.</summary>
        bool Route(SceneObject path, SceneObject from, SceneObject to, HashSet<int> ignore)
        {
            var ends = new List<SceneObject> { to, from }; bool road = from.Def.Flat && from.Def.Stretches;
            Vec3 door = Door(to, road ? Closest(from, to.Position) : from.Position), start = road ? Closest(from, door) : Door(from, door); if (!road) door = Door(to, start);
            if (Lay(path, start, door, 0.12f, ends, ignore)) return true;
            var along = new Vec3(1, 0, 0).Rotated(from.Yaw);
            if (road) for (float d = 0.5f; d <= 6; d += 0.5f) foreach (int sg in new[] { 1, -1 })
                {
                    var p = start + along * (sg * d); if (Math.Abs(Local(from, p).X) > from.Size.X / 2 - 0.6f) continue;
                    if (Lay(path, p, door, 0.12f, ends, ignore)) return true;
                }
            // Another side of the building, or of what the path starts from.
            if (!(Doored(to) && road && AtDoor(to, from))) foreach (var a in Sides(to, start)) { if (Lay(path, road ? Closest(from, a) : start, a, 0.12f, ends, ignore)) return true; if (!road) foreach (var b in Sides(from, a)) if (Lay(path, b, a, 0.12f, ends, ignore)) return true; }
            return false;
        }

        static IEnumerable<Vec3> Sides(SceneObject b, Vec3 near) => new[] { new Vec3(0, 0, -b.Size.Z / 2), new Vec3(-b.Size.X / 2, 0, 0), new Vec3(b.Size.X / 2, 0, 0), new Vec3(0, 0, b.Size.Z / 2) }.Select(p => World(b, p)).OrderBy(p => Vec3.FlatDistance(p, near));

        SceneObject NewPath(Command c)
        {
            Room(1); var o = s.Create(c.Type, c.Color != null ? PickColor(c.Color, s.NextId, null) : null, c.Scale); s.Objects.Add(o); return o;
        }

        /// <summary>"a walkway up to each building", "connect the shop and the school with a road", "a path through the park"</summary>
        string Trail(Command c)
        {
            // "a town with roads connecting them": the ready-made scene comes with its own road.
            if (recipe != null && c.With && (c.Type == "street" || c.Type == "walkway") && c.Targets.All(r => r.Pronoun))
            { var own = recipe.Select(s.Find).FirstOrDefault(o => o != null && o.Type == c.Type); if (own != null) return $"Everything already stands along {own.Name}."; }
            var anchors = c.With ? s.Focus.ToList() : null; var made = new List<SceneObject>(); scope = anchors != null && anchors.Count > 0 ? anchors : null; string to;
            try
            {
                // "a house with a path leading to the road": from the road to the house.
                if (c.Name == "lead" && c.With && c.FaceTarget == null && c.Targets.Count == 1 && c.Targets[0].Type != null && Catalog.Get(c.Targets[0].Type).Road && anchors.Count > 0)
                { c = Copy(c); c.FaceTarget = c.Targets[0]; c.Targets = new List<Ref> { new Ref { Pronoun = true, Plural = true, Text = "them", Implied = true } }; }
                if (c.Name == "through") { made.Add(Through(c)); to = "through " + (c.Targets.Count == 0 ? "the scene" : "it"); }
                else
                {
                    var targets = new List<SceneObject>(); foreach (var r in c.Targets) targets.AddRange(r.Pronoun || r.All || r.Plural ? EachOf(r, RelationKind.Link) : Ends(r)); targets = targets.Distinct().ToList();
                    if (c.Name == "link" && targets.Count == 1 && s.Group.Contains(targets[0].Id) && c.Targets.All(t => t.Pronoun)) targets = s.Group.Select(s.Find).Where(o => o != null).ToList();
                    if (targets.Count > 1) targets.RemoveAll(o => made.Contains(o) || o.Def.Path && c.Type == "walkway");
                    targets.RemoveAll(o => o.SupportId != 0); if (targets.Count == 0) throw new Reject(ErrorKind.ImpossiblePlacement, "A path can only lead to something that stands on the ground.");
                    // "connect the houses to the road", "connect every house to the fountain": the last one is where they all lead.
                    var last = c.Targets[c.Targets.Count - 1]; SceneObject hub = c.FaceTarget != null ? Guides(c.FaceTarget, false)[0] : null;
                    if (hub == null && c.Name == "link" && targets.Count > 1 && c.Targets.Count > 1 && (targets[targets.Count - 1].Def.Road || (c.Targets[0].All || c.Targets[0].Plural) && !last.All && !last.Plural)) hub = targets[targets.Count - 1];
                    if (hub != null) targets.Remove(hub);
                    if (c.Name == "lead" || hub != null)
                    {
                        if (targets.Count > 1 && hub == null || hub != null && hub.Def.Road && targets.Count > 1)
                        {
                            var without = targets.Where(b => !s.Objects.Any(o => o.Type == c.Type && Serves(o, b))).ToList();
                            if (without.Count == 0) { s.SetFocus(targets.Select(o => o.Id)); return $"Every {(targets.All(o => o.Type == targets[0].Type) ? targets[0].Type : "one")} already has a {c.Type}."; }
                            if (without.Count < targets.Count) notes.Add($"{targets.Count - without.Count} already had one."); targets = without;
                        }
                        int missed = 0; Reject why = null; var safe = s.Objects.ToList();
                        foreach (var b in targets) try { made.Add(Lead(c, b, hub)); } catch (Reject e) when (targets.Count > 1) { why = why ?? e; missed++; s.Objects.RemoveAll(o => o.Type == c.Type && !safe.Contains(o) && !made.Contains(o)); }
                        if (made.Count == 0) throw why; if (missed > 0) notes.Add($"{missed} of them couldn't be reached: {why.Message}");
                        to = "to " + (targets.Count == 1 ? "the " + targets[0].Type : $"{targets.Count} {(targets.Select(x => x.Type).Distinct().Count() == 1 ? Plural(targets[0].Type) : "objects")}");
                    }
                    else
                    {
                        if (targets.Count < 2) throw new Reject(ErrorKind.MissingReference, $"Connect the {targets[0].Type} to what? For example \"connect the {targets[0].Type} to the road\".");
                        // Each one is joined to its nearest neighbour that is already joined.
                        var joined = new List<SceneObject> { targets[0] }; var left = targets.Skip(1).ToList(); int failed = 0;
                        while (left.Count > 0)
                        {
                            bool ok = false;
                            foreach (var (a, b) in left.SelectMany(b => joined.Select(a => (a, b))).OrderBy(q => Bounds3.FlatGap(q.a.Bounds, q.b.Bounds)).ToList())
                            {
                                var path = NewPath(c); if (!Route(path, a, b, null)) { s.Objects.Remove(path); continue; }
                                made.Add(path); joined.Add(b); left.Remove(b); ok = true; break;
                            }
                            if (!ok) { failed = left.Count; break; }
                        }
                        if (made.Count == 0) throw new Reject(ErrorKind.NoSpace, $"Something is in the way of a {c.Type} there, or they stand too close together.");
                        if (failed > 0) notes.Add($"{failed} of them couldn't be reached because something is in the way.");
                        to = "connecting " + (targets.Count == 2 ? $"{targets[0].Name} and {targets[1].Name}" : targets.Count - failed + " objects");
                    }
                }
            }
            finally { scope = null; }
            NoteUse(c, made); s.SetFocus(anchors != null && anchors.Count > 0 ? anchors : made.Select(o => o.Id));
            return $"Added {Describe(made)} {to}.";
        }

        /// <summary>A reference to where a path ends; an indefinite one that isn't there yet is added.</summary>
        List<SceneObject> Ends(Ref r)
        {
            var found = Matches(r);
            if (found.Count == 0 && r.Type != null && (r.Indefinite || r.Type == "street" && s.Objects.Any(Born))) return Lacking(r);
            if (found.Count > 1 && found[0].Def.Stretches) return Guides(r, false);
            if (found.Count > 1) { var born = found.Where(Born).ToList(); if (born.Count > 0) return born; }
            return Resolve(r, null, null);
        }

        /// <summary>Adds what a path should lead to. A road goes in front of what was just built, with room for the path.</summary>
        List<SceneObject> Lacking(Ref r)
        {
            var born = lastMade.Select(s.Find).Where(o => o != null && o.SupportId == 0 && !o.Def.Flat).ToList(); List<SceneObject> found = null;
            if (r.Type == "street" && born.Count > 0)
            {
                var first = born.OrderBy(o => o.Bounds.Min.Z).First();
                foreach (float d in new[] { 4f, 3, 6, 2, 8 }) { var safe = s.Clone(); try { found = Create(new Command { Type = r.Type }, new Placement { Kind = RelationKind.InFront, Distance = d }, new List<SceneObject> { s.Find(first.Id) }, 1); break; } catch (Reject) { s = safe; } }
            }
            found = found ?? Create(new Command { Type = r.Type }, new Placement(), new List<SceneObject>(), 1); foreach (var f in found) Forget(f);
            notes.Add($"There was no {r.Type} yet, so I added one."); return found;
        }

        /// <summary>A path to one building from a given start, else from the nearest road or path, else straight out of its door.</summary>
        SceneObject Lead(Command c, SceneObject b, SceneObject hub)
        {
            if (hub == b) throw new Reject(ErrorKind.ImpossiblePlacement, $"A {c.Type} can't lead from the {b.Type} to itself.");
            var path = NewPath(c); var start = hub ?? s.Objects.Where(o => o != path && o != b && (o.Def.Road || o.Def.Path && !Born(o)) && o.SupportId == 0 && Bounds3.FlatGap(o.Bounds, b.Bounds) < 22).OrderBy(o => Bounds3.FlatGap(o.Bounds, b.Bounds) + (o.Def.Path ? 3 : 0) + (Doored(b) && !AtDoor(b, o) ? 12 : 0)).FirstOrDefault();
            if (start == null)
            {
                var front = new Vec3(0, 0, -1).Rotated(b.Yaw); var door = Door(b, b.Position + front * 20); var ends = new List<SceneObject> { b };
                foreach (float l in new[] { 5f, 4, 3, 2 }) if (Lay(path, door + front * l, door, 0.05f, ends, null)) return path;
                foreach (var a in Sides(b, door)) foreach (float l in new[] { 5f, 3, 2 }) if (Lay(path, a + Toward(b.Position, a) * l, a, 0.05f, ends, null)) return path;
                throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for a {c.Type} in front of the {b.Type}.");
            }
            // A path to a blank wall is no use: a building whose door is on another side turns it to the road first.
            if (Doored(b) && start.Def.Road && !AtDoor(b, start))
            {
                float to = FacingYaw(b, start), was = b.Yaw; path.Position = new Vec3(0, -100, 0);
                try { Relocate(new List<SceneObject> { b }, () => { var waiting = new HashSet<int>(s.Dependents(new[] { b.Id }).Select(d => d.Id)) { path.Id }; b.Yaw = to; if (!Fits(b, waiting)) { b.Yaw = was; throw new Reject(ErrorKind.NoSpace, ""); } if (!RelationChecker.Holds(s, b)) Forget(b); }); notes.Add($"I turned {b.Name} so that its door faces the {start.Type}."); }
                catch (Reject) { b.Yaw = was; notes.Add($"The door of {b.Name} is on another side, so the {c.Type} doesn't lead to it."); }
            }
            // A house right at the kerb moves back to make room for its path.
            if (hub == null || hub.Def.Road) { float gap = Vec3.FlatDistance(Closest(start, b.Position), Door(b, Closest(start, b.Position))); if (gap < 3 && !b.Def.Flat) MakeWay(b, start, gap, path); }
            if (Route(path, start, b, null)) return path;
            // The nearest road is blocked: try another start before giving up.
            if (hub == null) foreach (var other in s.Objects.Where(o => o != path && o != b && o != start && (o.Def.Road || o.Def.Path && !Born(o)) && Bounds3.FlatGap(o.Bounds, b.Bounds) < 22 && (!Doored(b) || AtDoor(b, o))).OrderBy(o => Bounds3.FlatGap(o.Bounds, b.Bounds)).ToList()) if (Route(path, other, b, null)) return path;
            var hit = s.Objects.Where(x => x != path && x != b && x != start && !x.Def.Flat && Bounds3.FlatGap(x.Bounds, b.Bounds) + Bounds3.FlatGap(x.Bounds, start.Bounds) < Bounds3.FlatGap(b.Bounds, start.Bounds) + 1.5f).OrderBy(x => Bounds3.FlatGap(x.Bounds, start.Bounds)).FirstOrDefault();
            throw new Reject(ErrorKind.NoSpace, hit != null ? $"The {hit.Type} is in the way of a {c.Type} to {b.Name}." : $"There isn't enough free room for a {c.Type} between {b.Name} and the {start.Type}.");
        }

        /// <summary>One remark for all of them: nobody wants to read a hundred.</summary>
        void MovedBack(SceneObject b, SceneObject path)
        {
            const string head = "I moved "; int at = notes.FindLastIndex(x => x.StartsWith(head) && x.EndsWith($" back a little to make room for the {path.Type}.") || x.StartsWith(head) && x.EndsWith($" back a little to make room for the {Plural(path.Type)}."));
            if (at < 0) { notes.Add($"{head}{b.Name} back a little to make room for the {path.Type}."); return; }
            var m = System.Text.RegularExpressions.Regex.Match(notes[at], @"^I moved (\d+) things "); int n = m.Success ? int.Parse(m.Groups[1].Value) + 1 : 2; notes[at] = $"{head}{n} things back a little to make room for the {Plural(path.Type)}.";
        }

        void MakeWay(SceneObject b, SceneObject road, float gap, SceneObject path)
        {
            var away = Toward(Closest(road, b.Position), b.Position); if (gap < 0.01f) away = new Vec3(0, 0, SideOf(road, b)).Rotated(road.Yaw);
            Detach(road, new HashSet<int> { b.Id });
            var ids = new HashSet<int> { b.Id, path.Id }; var from = b.Position;
            for (float want = 3.8f; want > Math.Max(gap + 0.4f, 1); want -= 0.4f)
            {
                var safe = s.Objects.Select(o => (o, o.Clone())).ToList(); b.Position = from + away * (want - gap);
                var waiting = new HashSet<int>(s.Dependents(new[] { b.Id }).Select(d => d.Id)) { path.Id };
                if (Fits(b, waiting)) { b.Position = from; try { Relocate(new List<SceneObject> { b }, () => { b.Position = from + away * (want - gap); if (!RelationChecker.Holds(s, b)) Forget(b); }); MovedBack(b, path); return; } catch (Reject) { foreach (var (o, old) in safe) { o.Position = old.Position; o.Yaw = old.Yaw; o.SupportId = old.SupportId; o.Relation = old.Relation; o.RefIds = old.RefIds; o.Length = old.Length; } } }
                b.Position = from;
            }
        }

        /// <summary>The longest straight path that crosses a group of things, or the whole scene, without hitting anything.</summary>
        SceneObject Through(Command c)
        {
            var path = NewPath(c); var parts = c.Targets.Count == 0 ? s.Objects.Where(o => o != path).ToList() : recipe != null && c.Targets.All(r => r.Pronoun) ? s.Objects.Where(o => o != path && Born(o)).ToList() : c.Targets.SelectMany(r => EachOf(r, RelationKind.Link)).ToList(); if (recipe == null && c.Targets.Count == 1 && parts.Count == 1 && s.Group.Contains(parts[0].Id)) parts = s.Group.Select(s.Find).Where(o => o != null && o != path).ToList();
            if (parts.Count == 0) { foreach (float l in new[] { 16f }) Lay(path, new Vec3(-l / 2, 0, 0), new Vec3(l / 2, 0, 0), 0, new List<SceneObject>(), null); return path; }
            float x0 = parts.Min(o => o.Bounds.Min.X) - 1, x1 = parts.Max(o => o.Bounds.Max.X) + 1, z0 = parts.Min(o => o.Bounds.Min.Z) - 1, z1 = parts.Max(o => o.Bounds.Max.Z) + 1; const float edge = Catalog.RoomHalf - 1;
            x0 = Math.Max(-edge, x0); z0 = Math.Max(-edge, z0); x1 = Math.Min(edge, x1); z1 = Math.Min(edge, z1); float mx = (x0 + x1) / 2, mz = (z0 + z1) / 2; var tries = new List<(float cost, Vec3 a, Vec3 b)>();
            for (float d = -8; d <= 8; d += 0.5f) for (float lean = -5; lean <= 5; lean += 2.5f)
            {
                if (mx + d > x0 && mx + d < x1) tries.Add((Math.Abs(d) + Math.Abs(lean) * 0.6f, new Vec3(mx + d - lean, 0, z0), new Vec3(mx + d + lean, 0, z1)));
                if (mz + d > z0 && mz + d < z1) tries.Add((Math.Abs(d) + Math.Abs(lean) * 0.6f + 0.2f, new Vec3(x0, 0, mz + d - lean), new Vec3(x1, 0, mz + d + lean)));
            }
            var ends = new List<SceneObject>();
            foreach (var t in tries.OrderBy(t => t.cost)) if (Lay(path, t.a, t.b, 0, ends, null)) { Forget(path); return path; }
            foreach (float part in new[] { 0.6f, 0.4f }) foreach (var t in tries.OrderBy(t => t.cost)) foreach (float at in new[] { 0, 1 - part }) if (Lay(path, t.a + (t.b - t.a) * at, t.a + (t.b - t.a) * (at + part), 0, ends, null)) { Forget(path); return path; }
            throw new Reject(ErrorKind.NoSpace, $"There is no free line for a {c.Type} through there. Move a few things apart first.");
        }

        /// <summary>A path keeps leading to its building when either end moves.</summary>
        void FollowPath(SceneObject d, HashSet<int> pending)
        {
            var ends = d.RefIds.Select(s.Find).Where(o => o != null).ToList(); if (ends.Count == 0) { Forget(d); return; }
            bool ok;
            if (ends.Count > 1) ok = Route(d, ends[1], ends[0], pending);
            else { var front = new Vec3(0, 0, -1).Rotated(ends[0].Yaw); float l = Math.Max(1.5f, d.Size.X - 0.1f); var door = Door(ends[0], ends[0].Position + front * 20); ok = Lay(d, door + front * l, door, 0.05f, ends, pending); }
            if (ok) return;
            s.Objects.Remove(d); s.Focus.Remove(d.Id); s.History.Remove(d.Id); s.Group.Remove(d.Id);
            foreach (var o in s.Objects.Where(o => o.SupportId == d.Id)) { o.SupportId = 0; o.Position.Y = 0; }
            notes.Add($"The {d.Type} no longer reached the {ends[0].Type}, so I removed it.");
        }

        // ---- fences ----

        /// <summary>A rectangle of panels round some objects, with an opening where a path or road goes through, or a gate.</summary>
        string FenceAround(Command c, float only = 0)
        {
            var inside = c.Place.How.StartsWith("scene ") ? PartsOf(c.Place.How) : c.Place.Refs.SelectMany(r => EachOf(r, RelationKind.Around)).Distinct().ToList(); var type = Catalog.Get(c.Type);
            // A wall around a castle on a hill goes around the foot of the hill.
            for (int i = 0; i < inside.Count; i++) if (inside[i].SupportId != 0 && s.Find(inside[i].SupportId) is SceneObject land && land.Type == "hill") { notes.Add($"{Capital(inside[i].Name)} stands on {land.Name}, so I put it around that."); inside[i] = land; }
            inside = inside.Distinct().ToList(); var ids = new HashSet<int>(inside.Select(o => o.Id));
            if (only == 0 && inside.Count > 1 && c.Place.Refs.Any(r => r.Each)) return FenceEach(c, inside);
            foreach (var d in s.Dependents(ids)) if (!d.Def.Path && !IsRoad(d) && d.SupportId == 0 && Bounds3.FlatGap(d.Bounds, inside[0].Bounds) < 2.5f) { inside.Add(d); ids.Add(d.Id); }
            float x0 = inside.Min(o => o.Bounds.Min.X), x1 = inside.Max(o => o.Bounds.Max.X), z0 = inside.Min(o => o.Bounds.Min.Z), z1 = inside.Max(o => o.Bounds.Max.Z); var anchors = c.With ? s.Focus.ToList() : null;
            var flats = s.Objects.Where(o => o.Def.Path || IsRoad(o)).Where(o => !ids.Contains(o.Id)).ToList(); bool ladder = type.Stretches;
            foreach (float m in only > 0 ? new[] { only } : new[] { 1.2f, 0.8f, 1.6f, 0.5f, 2.2f, 3f, 4f })
            {
                var safe = s.Clone(); var made = new List<SceneObject>(); bool ok = true; float hx = (x1 - x0) / 2 + m, hz = (z1 - z0) / 2 + m; var mid = new Vec3((x0 + x1) / 2, 0, (z0 + z1) / 2);
                for (int side = 0; side < 4 && ok; side++) // front, right, back, left
                {
                    float yaw = side == 0 ? 0 : side == 1 ? 270 : side == 2 ? 180 : 90, w = (side % 2 == 0 ? hx : hz) * 2, off = side % 2 == 0 ? hz : hx; var outward = side == 0 ? new Vec3(0, 0, -1) : side == 1 ? new Vec3(1, 0, 0) : side == 2 ? new Vec3(0, 0, 1) : new Vec3(-1, 0, 0);
                    var dir = new Vec3(1, 0, 0).Rotated(yaw); var line = mid + outward * off; float trim = side % 2 == 1 ? type.Size.Z / 2 + 0.02f : 0; var spans = new List<(float a, float b)> { (-w / 2 + trim, w / 2 - trim) };
                    var openings = new List<(float at, float half)>(); if (side == 0 && c.Toggle) openings.Add((0, 1.02f));
                    foreach (var f in flats)
                    {
                        float min = float.MaxValue, max = float.MinValue; for (float t = -w / 2; t <= w / 2; t += 0.2f) { var l = Local(f, line + dir * t); if (Math.Abs(l.X) <= f.Size.X / 2 && Math.Abs(l.Z) <= f.Size.Z / 2) { min = Math.Min(min, t); max = Math.Max(max, t); } }
                        if (min <= max && max - min < w * 0.7f) openings.Add(((min + max) / 2, (max - min) / 2 + 0.25f)); else if (min <= max) ok = m >= 4;
                    }
                    foreach (var (at, half) in openings) spans = spans.SelectMany(p => at + half <= p.a || at - half >= p.b ? new[] { p } : new[] { (p.a, at - half), (at + half, p.b) }).Where(p => p.Item2 - p.Item1 > 0.35f).ToList();
                    foreach (var (a, b) in spans)
                    {
                        if (ladder) { var o = New(c, c.Color); o.Length = (b - a) / (type.Size.X * o.Scale); o.Yaw = yaw; o.Position = line + dir * ((a + b) / 2); made.Add(o); }
                        else { float each = Math.Max(type.Size.X, 0.3f) * c.Scale + 0.05f; int n = Math.Max(1, (int)((b - a) / each)); for (int i = 0; i < n; i++) { var o = New(c, c.Color); o.Yaw = yaw; o.Position = line + dir * (a + (b - a) * (i + 0.5f) / n); made.Add(o); } }
                    }
                    if (side == 0 && c.Toggle && ok) { var g = s.Create("gate", null, 1); g.Yaw = yaw; g.Position = line; s.Objects.Add(g); made.Add(g); }
                }
                var own = new HashSet<int>(made.Select(o => o.Id));
                if (ok && s.Objects.Count <= MaxObjects && made.All(o => RelationChecker.InRoom(o) && !s.Objects.Any(x => !own.Contains(x.Id) && o.Collides(x))))
                {
                    if (inside.Count == 1) foreach (var o in made) { SpatialSolver.Remember(o, RelationKind.Around, new[] { inside[0] }, -1); if (!RelationChecker.Holds(s, o)) Forget(o); }
                    NoteUse(c, made); s.SetFocus(anchors != null && anchors.Count > 0 ? anchors : made.Select(o => o.Id));
                    return $"Put a {c.Type}{(c.Toggle ? " with a gate" : "")} around {(inside.Count == 1 ? inside[0].Name : inside.Count + " objects")}.";
                }
                s = safe; inside = inside.Select(o => s.Find(o.Id)).ToList(); flats = flats.Select(o => s.Find(o.Id)).ToList();
            }
            throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for a {c.Type} around the {inside[0].Type}. Something stands too close to it.");
        }

        static bool IsRoad(SceneObject o) => o.Def.Road || o.Type == "railway";

        // ---- opposite sides and copies ----

        /// <summary>The place that mirrors another one across a road, or on the far side of a table.</summary>
        static void Mirror(SceneObject n, SceneObject o, SceneObject mid)
        {
            var l = Local(mid, o.Position); bool long_ = mid.Def.Stretches, x = !long_ && Math.Abs(l.X) / Math.Max(0.1f, mid.Size.X) > Math.Abs(l.Z) / Math.Max(0.1f, mid.Size.Z);
            var m = x ? new Vec3(-l.X, l.Y, l.Z) : new Vec3(l.X, l.Y, -l.Z); n.Position = World(mid, m); n.Position.Y = o.Position.Y; n.SupportId = o.SupportId;
            // Reflecting a direction: a chair that faced the table still does.
            var f = new Vec3(0, 0, -1).Rotated(o.Yaw - mid.Yaw); f = x ? new Vec3(-f.X, 0, f.Z) : new Vec3(f.X, 0, -f.Z); n.Yaw = Norm(SpatialSolver.YawTowards(f) + mid.Yaw);
        }

        SceneObject MiddleOf(SceneObject o)
        {
            var r = o.RefIds.Select(s.Find).FirstOrDefault(x => x != null); if (r != null) return r;
            if (o.SupportId != 0) return s.Find(o.SupportId);
            return s.Objects.Where(x => x != o && x.SupportId == 0 && (x.Def.Road || x.Def.FocusPoint || x.Def.Path)).OrderBy(x => Bounds3.FlatGap(x.Bounds, o.Bounds)).FirstOrDefault(x => Bounds3.FlatGap(x.Bounds, o.Bounds) < 6);
        }

        /// <summary>"another one on the other side", "add a tree across the road"</summary>
        string AddOpposite(Command c)
        {
            var refs = c.Place.Refs; var model = LastUsed(null) ?? s.Focus.Select(s.Find).LastOrDefault(o => o != null);
            var mid = refs.Count > 0 ? Guides(refs[0], false)[0] : model != null ? MiddleOf(model) : null; if (mid == null) throw new Reject(ErrorKind.MissingReference, "On the other side of what? Name the object, for example \"on the other side of the road\".");
            if (model == mid) model = s.Objects.LastOrDefault(o => o != mid && Bounds3.FlatGap(o.Bounds, mid.Bounds) < 4 && (o.RefIds.Contains(mid.Id) || o.Type == c.Type));
            var made = new List<SceneObject>();
            for (int i = 0; i < c.Count; i++)
            {
                var o = New(c, c.Color); made.Add(o); bool ok = false;
                if (model != null && i == 0) { Mirror(o, model, mid); ok = Fits(o) && (o.SupportId == 0 || RelationChecker.Supported(s, o)); if (ok) { SpatialSolver.Remember(o, RelationKind.Near, new[] { mid }, -1); if (!RelationChecker.Holds(s, o)) SpatialSolver.Remember(o, mid.Def.Stretches ? RelationKind.Along : RelationKind.None, mid.Def.Stretches ? new[] { mid } : new SceneObject[0], -1); } }
                if (ok) continue;
                int side = model == null ? 1 : -SideOf(mid, model);
                if (mid.Def.Stretches) { if (LineUp(new List<SceneObject> { o }, mid, 1, side, -1, -1, null, false, false, out string why) == 0) throw Refuse(why); continue; }
                o.SupportId = 0; o.Position.Y = 0; var l = model == null ? new Vec3(0, 0, 1) : model.Position - mid.Position;
                var kind = Math.Abs(l.X) > Math.Abs(l.Z) ? l.X > 0 ? RelationKind.LeftOf : RelationKind.RightOf : l.Z > 0 ? RelationKind.InFront : RelationKind.Behind;
                if (!Solver.Place(s, o, kind, new[] { mid }, -1, new HashSet<int>(made.Select(m => m.Id)), out string no)) throw Refuse(no);
            }
            NoteUse(c, made); s.SetFocus(made.Select(o => o.Id)); return $"Added {Describe(made)} on the other side of the {mid.Type}.";
        }

        SceneObject Twin(SceneObject o)
        {
            Room(1); var n = s.Create(o.Type, o.Color, o.Scale); n.Called = o.Called; n.Yaw = o.Yaw; n.Pose = o.Pose; n.Floors = o.Floors; n.Length = o.Length; n.Width = o.Width; n.Lanes = o.Lanes; n.CrossLanes = o.CrossLanes; n.Bikes = o.Bikes; n.CrossBikes = o.CrossBikes; n.Sunk = o.Sunk; n.Position = o.Position; s.Objects.Add(n); return n;
        }

        bool TurnedByHand => done.Any(d => d.Op == Op.Rotate || d.Op == Op.Face);

        /// <summary>Copies onto both sides, across, along a road, or in a row or circle with the original; null for a plain copy.</summary>
        string CopyWide(Command c, List<SceneObject> list)
        {
            if (Solver.Baseline || c.Place == null) return null;
            var place = c.Place; var made = new List<SceneObject>(); var what = Describe(list); Room(list.Count * c.Count); var ids = new HashSet<int>(list.Select(o => o.Id));
            if (c.Name == "sides")
            {
                var mid = place.Refs.Count > 0 ? Guides(place.Refs[0], false)[0] : null;
                if (mid == null)
                {
                    // "duplicate it on both sides": one copy to the left and one to the right.
                    foreach (var o in list) foreach (var kind in Ends(o)) for (int k = 0; k < c.Count; k++) { var n = Twin(o); made.Add(n); if (!Solver.Place(s, n, kind, new[] { o }, -1, new HashSet<int> { n.Id }, out string why, true)) throw Refuse(why); }
                    s.SetFocus(ids.Concat(made.Select(m => m.Id))); return $"Copied {what} to both sides.";
                }
                if (ids.Contains(mid.Id)) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {mid.Type} can't be on both sides of itself.");
                bool turned = TurnedByHand; var near = list; var far = list.Select(Twin).ToList();
                for (int k = 1; k < c.Count; k++) { near = near.Concat(list.Select(Twin)).ToList(); far = far.Concat(list.Select(Twin)).ToList(); }
                made = near.Concat(far).Except(list).ToList(); Detach(mid, ids); var copies = new HashSet<int>(made.Select(m => m.Id));
                Relocate(list, () =>
                {
                    var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id)); waiting.UnionWith(copies);
                    if (mid.Def.Stretches)
                    {
                        int side = SideOf(mid, list[0]);
                        // Things that already stand properly beside the road stay put; only the far side is new.
                        bool stays = c.Count == 1 && list.All(o => o.SupportId == 0 && SideOf(mid, o) == side && !Covers(mid, o) && Math.Abs(Local(mid, o.Position).X) < mid.Size.X / 2 && Bounds3.FlatGap(o.Bounds, mid.Bounds) <= 4.5f && Fits(o, waiting));
                        if (stays && !turned) { foreach (var o in list) if (o.Def.HasFront) { float old = o.Yaw; o.Yaw = Norm(mid.Yaw + (side > 0 ? 0 : 180)); if (!Fits(o, waiting)) o.Yaw = old; } }
                        else if (!stays && LineUp(near, mid, 1, side, place.Every, -1, waiting, turned, false, out string why) == 0) throw Refuse(why);
                        waiting.ExceptWith(near.Select(o => o.Id)); bool exact = stays;
                        for (int i = 0; i < far.Count && exact; i++) { Mirror(far[i], list[i % list.Count], mid); waiting.Remove(far[i].Id); exact = Fits(far[i], waiting) && !s.Objects.Any(x => x != mid && x.Def.Road && Covers(x, far[i])); if (exact) SpatialSolver.Remember(far[i], RelationKind.Along, new[] { mid }, -1); }
                        if (!exact) { waiting.UnionWith(far.Select(f => f.Id)); foreach (var f in far) if (turned) f.Yaw = Norm(f.Yaw + 180); if (LineUp(far, mid, 1, -side, place.Every, -1, waiting, turned, false, out string no) == 0) throw Refuse(no); }
                        return;
                    }
                    var kinds = Ends(mid); waiting.UnionWith(ids);
                    Arrange(near, new Placement { Kind = kinds[0], Layout = near.Count > 1 ? Layout.Row : Layout.None }, new List<SceneObject> { mid }, waiting, turned); waiting.ExceptWith(near.Select(o => o.Id));
                    Arrange(far, new Placement { Kind = kinds[1], Layout = far.Count > 1 ? Layout.Row : Layout.None }, new List<SceneObject> { mid }, waiting, turned);
                });
                s.SetFocus(ids.Concat(copies)); return $"Copied {what} so there is {(c.Count * list.Count == 1 ? "one" : (c.Count * list.Count).ToString())} on each side of the {mid.Type}.";
            }
            if (c.Name == "across")
            {
                var mid = place.Refs.Count > 0 ? Guides(place.Refs[0], false)[0] : MiddleOf(list[0]) ?? throw new Reject(ErrorKind.MissingReference, "On the other side of what? For example \"across the road\".");
                foreach (var o in list)
                {
                    var n = Twin(o); made.Add(n); Mirror(n, o, mid); if (Fits(n) && RelationChecker.Supported(s, n)) { if (mid.Def.Stretches) SpatialSolver.Remember(n, RelationKind.Along, new[] { mid }, -1); continue; }
                    if (mid.Def.Stretches) { if (LineUp(new List<SceneObject> { n }, mid, 1, -SideOf(mid, o), -1, -1, null, false, false, out string why) == 0) throw Refuse(why); continue; }
                    var l = o.Position - mid.Position; var kind = Math.Abs(l.X) > Math.Abs(l.Z) ? l.X > 0 ? RelationKind.LeftOf : RelationKind.RightOf : l.Z > 0 ? RelationKind.InFront : RelationKind.Behind; n.SupportId = 0; n.Position.Y = 0;
                    if (!Solver.Place(s, n, kind, new[] { mid }, -1, new HashSet<int> { n.Id }, out string no)) throw Refuse(no);
                }
                s.SetFocus(made.Select(m => m.Id)); s.Group = ids.Concat(made.Select(m => m.Id)).ToList(); return $"Copied {what} to the other side of the {mid.Type}.";
            }
            bool row = place.Kind == RelationKind.None && place.Layout == Layout.Row || place.Kind == RelationKind.Along;
            if (row && list.Count == 1)
            {
                var o = list[0]; var mid = place.Kind == RelationKind.Along ? Guides(place.Refs[0], false)[0] : null; bool beside = mid != null && mid.Def.Stretches && Bounds3.FlatGap(o.Bounds, mid.Bounds) < 4.5f && !(mid.Def.Road && o.Def.Vehicle);
                if (mid == null || beside)
                {
                    float size = o.Size.X, step = place.Every > 0 ? Math.Max(place.Every, size + 0.05f) : size + Math.Max(0.3f, size * 0.25f); var dir = new Vec3(1, 0, 0).Rotated(mid != null ? mid.Yaw : o.Yaw); int k = 0;
                    foreach (int sg in new[] { 1, -1 }) for (int i = 1; i <= 30 && k < c.Count; i++)
                    {
                        var n = Twin(o); n.Position = o.Position + dir * (sg * i * step); n.SupportId = o.SupportId;
                        if (Fits(n) && !s.Objects.Any(x => x != mid && (x.Def.Road || x.Def.Path) && !n.Def.Flat && x.Id != n.SupportId && Covers(x, n))) { if (mid != null) SpatialSolver.Remember(n, RelationKind.Along, new[] { mid }, -1); made.Add(n); k++; } else { s.Objects.Remove(n); if (place.Kind != RelationKind.Along) break; }
                    }
                    if (k == c.Count) { s.SetFocus(ids.Concat(made.Select(m => m.Id))); return $"Copied {what}{(c.Count > 1 ? $" {c.Count} times" : "")} in a row."; }
                    foreach (var m in made) s.Objects.Remove(m); made.Clear();
                }
            }
            if (place.Kind != RelationKind.None && place.Kind != RelationKind.Along || place.Layout == Layout.None && place.Kind == RelationKind.None) return null;
            // A circle, grid or loose group made of the original and its copies.
            var group = new List<SceneObject>(list); for (int k = 0; k < c.Count; k++) foreach (var o in list) { var n = Twin(o); group.Add(n); made.Add(n); }
            var guide = place.Kind == RelationKind.Along ? new List<SceneObject> { Guides(place.Refs[0], false)[0] } : new List<SceneObject>(); var all = new HashSet<int>(group.Select(g => g.Id));
            if (place.Layout == Layout.Scatter) { Arrange(made, place, guide, null, false); }
            else Relocate(list, () => Arrange(group, place, guide, new HashSet<int>(s.Dependents(ids).Select(d => d.Id)), false));
            s.SetFocus(all); return $"Copied {what}{(c.Count > 1 ? $" {c.Count} times" : "")}.";
        }

        string MoveToward(Command c)
        {
            var movers = Many(c.Targets); var ids = new HashSet<int>(movers.Select(m => m.Id));
            Relocate(movers, () =>
            {
                var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id));
                foreach (var o in movers) { o.Position = new Vec3(o.Position.X * 0.5f, 0, o.Position.Z * 0.5f); o.SupportId = 0; if (!Solver.Place(s, o, RelationKind.Floor, new SceneObject[0], -1, waiting, out string why)) throw Refuse(why); }
            });
            s.SetFocus(ids); return $"Moved {Describe(movers)} closer to the middle.";
        }

        // ---- spacing and sizes ----

        /// <summary>"spread them out", "3 metres apart", "closer together": positions scaled about their middle.</summary>
        string Spread(Command c)
        {
            var list = Many(c.Targets); if (list.Count == 1 && s.Group.Contains(list[0].Id) && c.Targets.All(t => t.Pronoun)) list = s.Group.Select(s.Find).Where(o => o != null).ToList();
            if (list.Count < 2) throw new Reject(ErrorKind.InvalidValue, "Spacing needs at least two objects.");
            var ids = new HashSet<int>(list.Select(o => o.Id)); list = list.Where(o => !ids.Contains(o.SupportId)).ToList(); var from = list.ToDictionary(o => o.Id, o => o.Position); var mid = new Vec3(); foreach (var o in list) mid += o.Position * (1f / list.Count);
            float every = c.Place?.Every ?? -1; bool wider = c.Amount > 1; var tries = new List<float>();
            if (every > 0) { for (float f = 0.2f; f < 8; f *= 1.04f) { foreach (var o in list) o.Position = At(f, o); if (Tightest(list) >= every - 0.02f) { tries.Add(f); break; } } foreach (var o in list) o.Position = from[o.Id]; }
            else for (float f = c.Amount; wider ? f > 1.05f : f < 0.96f; f += wider ? -0.1f : 0.05f) tries.Add(f);
            Vec3 At(float f, SceneObject o) { var p = mid + (from[o.Id] - mid) * f; p.Y = from[o.Id].Y; return p; }
            Reject last = null;
            foreach (float f in tries)
            {
                var safe = s.Clone();
                try
                {
                    Relocate(list, () => { var waiting = new HashSet<int>(s.Dependents(list.Select(o => o.Id)).Select(d => d.Id)); foreach (var o in list) o.Position = At(f, o); foreach (var o in list) { if (!Fits(o, waiting)) throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room to {(wider ? "spread them out" : "bring them closer together")} any further."); if (!RelationChecker.Holds(s, o)) Forget(o); } });
                    s.SetFocus(ids); return $"Moved {Describe(list)} {(every > 0 ? $"{every:0.##} metres apart" : wider ? "further apart" : "closer together")}.";
                }
                catch (Reject r) { last = r; s = safe; list = list.Select(o => s.Find(o.Id)).ToList(); }
            }
            if (wider && every <= 0 && list.Count > 2)
            {   // Not all of them can go as far as asked: each goes as far as it can.
                var ran = new HashSet<int>();
                foreach (var o in list.OrderByDescending(o => Vec3.FlatDistance(o.Position, mid)))
                {
                    var on = new HashSet<int>(s.Dependents(new[] { o.Id }).Select(d => d.Id)); var home = o.Position; if (on.Count > 0) continue;
                    foreach (float f in tries) { o.Position = At(f, o); if (Fits(o)) { ran.Add(o.Id); if (!RelationChecker.Holds(s, o)) Forget(o); break; } o.Position = home; }
                }
                if (ran.Count > 0) { if (ran.Count < list.Count) notes.Add($"{list.Count - ran.Count} of them had no room to move."); s.SetFocus(ids); return $"Moved {Describe(list.Where(o => ran.Contains(o.Id)).ToList())} further apart."; }
            }
            throw last ?? new Reject(ErrorKind.NoSpace, "There isn't enough free room for that spacing.");
        }

        static float Tightest(List<SceneObject> l)
        {
            float g = float.MaxValue; for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) g = Math.Min(g, Bounds3.FlatGap(l[i].Bounds, l[j].Bounds)); return g;
        }

        string Match(Command c)
        {
            var list = Many(c.Targets); if ((c.Name == "ladder" || c.Name == "same") && list.Count == 1 && s.Group.Contains(list[0].Id)) list = s.Group.Select(s.Find).Where(o => o != null).ToList();
            if (c.Name == "ladder") { if (list.Count < 2) throw new Reject(ErrorKind.InvalidValue, "That needs at least two objects."); Climb(list, c.Amount); s.SetFocus(list.Select(o => o.Id)); return $"Resized {Describe(list)} step by step."; }
            var to = c.Name == "same" ? list.OrderByDescending(o => o.Size.Y).First() : Guides(c.FaceTarget, false)[0]; float times = c.Name == "same" ? 1 : c.Amount; list = list.Where(o => o != to).ToList();
            if (list.Count == 0) throw new Reject(ErrorKind.InvalidValue, c.Name == "same" ? "That needs at least two objects." : "An object can't be compared with itself.");
            var size = new Dictionary<int, (float scale, int floors, float length)>();
            foreach (var o in list)
            {
                var plain = Catalog.Get(o.Type); float scale = o.Scale, length = o.Length; int floors = o.Floors;
                if (c.Name == "length" && plain.Stretches) length = Math.Max(0.2f, to.Size.X * times / (plain.Size.X * o.Scale));
                else if (plain.HasFloors)
                {
                    float goal = to.Size.Y * times / o.Scale; floors = Enumerable.Range(1, ObjectType.MaxFloors).OrderBy(f => Math.Abs(ObjectType.HeightOf(f) - goal)).First();
                    int now = to.Floors == 0 ? 5 : to.Floors; if (to.Type == o.Type && to.Scale == o.Scale) floors = Math.Max(1, Math.Min(ObjectType.MaxFloors, times > 1 ? Math.Max(now + 1, floors) : times < 1 ? Math.Min(now - 1, floors) : now));
                }
                else if (plain.Id == to.Type) scale = to.Scale * times;
                else { var a = o.Def.Size; var b = to.Size; scale = times * (c.Name == "height" ? b.Y / a.Y : Math.Max(b.Y, Math.Max(b.X, b.Z)) / Math.Max(a.Y, Math.Max(a.X, a.Z))); }
                if (scale < MinScale || scale > MaxScale) throw new Reject(ErrorKind.InvalidValue, $"The {o.Type} would have to be {scale * 100:0}% of its normal size. It can only be between {MinScale * 100:0}% and {MaxScale * 100:0}%.");
                size[o.Id] = (scale, floors, length);
            }
            Refit(list, o => { var z = size[o.Id]; o.Scale = z.scale; o.Floors = z.floors; o.Length = z.length; }, "resize");
            return c.Name == "same" ? $"Made {Describe(list.Concat(new[] { to }).ToList())} the same size." : $"Made {Describe(list)} {(times == 1 ? "match" : times > 1 ? "bigger than" : "smaller than")} {to.Name}.";
        }

        /// <summary>Each one bigger or smaller than the one before, keeping them in a row when they no longer fit side by side.</summary>
        void Climb(List<SceneObject> list, float factor)
        {
            var order = list.OrderBy(o => o.Id).ToList(); int n = order.Count; bool floors = order.All(o => Catalog.Get(o.Type).HasFloors);
            float f = n > 5 ? (float)Math.Pow(factor, 4.0 / (n - 1)) : factor, first = order.Average(o => o.Scale) * (float)Math.Pow(f, -(n - 1) / 2f);
            for (int i = 0; i < n; i++) if (floors) order[i].Floors = Math.Max(1, factor > 1 ? 3 + i * 3 : 3 + (n - 1 - i) * 3); else order[i].Scale = Math.Max(MinScale, Math.Min(MaxScale, first * (float)Math.Pow(f, i)));
            bool loose = order.All(o => o.SupportId == 0 && o.Relation == RelationKind.None) && n > 2; if (!loose && order.All(o => Fits(o))) return;
            foreach (var o in order.Where(o => o.SupportId == 0)) Forget(o); var refs = new List<SceneObject>(); var on = s.Find(order[0].SupportId); if (on != null) refs.Add(on);
            Relocate(order, () => Arrange(order, new Placement { Kind = on != null ? RelationKind.On : RelationKind.None, Layout = Layout.Row }, refs, new HashSet<int>(s.Dependents(order.Select(o => o.Id)).Select(d => d.Id)), false));
        }

        // ---- "do the same", "I meant" ----

        static Placement Deep(Placement p) => p == null ? null : new Placement { Kind = p.Kind, Refs = p.Refs.ToList(), Distance = p.Distance, Layout = p.Layout, Corner = p.Corner, Off = p.Off, Loose = p.Loose, How = p.How, Every = p.Every, Sides = p.Sides, Rows = p.Rows, Word = p.Word };
        static Command Deep(Command c) { var n = Copy(c); n.Targets = c.Targets.ToList(); n.Place = Deep(c.Place); n.Otherwise = c.Otherwise?.Select(Deep).ToList(); return n; }

        /// <summary>"do the same for the sofa": the last request again, about something else.</summary>
        string Same(Command c)
        {
            var source = done.Count > 0 ? done.ToList() : last; if (source.Count == 0) throw new Reject(ErrorKind.InvalidValue, "There is nothing to repeat yet.");
            var said = new List<string>();
            if (c.Name == "color")
            {
                if (source.Any(x => x.Op == Op.Swap)) return Swap(new Command { Op = Op.Swap, Name = "color", Targets = { new Ref { Pronoun = true, Plural = true, Text = "them" } } });
                var match = source.LastOrDefault(x => x.Op == Op.Match && x.FaceTarget != null); if (match != null) { var m = Deep(match); m.Op = Op.Recolor; m.ColorFrom = match.FaceTarget; return Apply(m); }
                throw new Reject(ErrorKind.InvalidValue, "Say which colour, for example \"make it blue\".");
            }
            // "add a sofa. do the same for a chair": another kind of thing in the same way.
            if (c.Targets.Count == 1 && c.Targets[0].Indefinite && c.Targets[0].Type != null && Matches(c.Targets[0]).Count == 0 && source.Any(x => x.Op == Op.Add && x.Targets.Count == 0))
            { foreach (var x in source) { var n = Deep(x); if (n.Op == Op.Add) { n.Type = c.Targets[0].Type; if (c.Targets[0].Color != null) n.Color = c.Targets[0].Color; n.Floors = 0; } said.Add(Apply(n)); } return string.Join(" ", said); }
            bool named = false; var targets = Many(c.Targets);
            foreach (var one in source.Where(x => x.Op != Op.Undo && x.Op != Op.Ask && x.Op != Op.Help && x.Op != Op.Walk && x.Op != Op.View))
            {
                var n = Deep(one);
                if (n.Targets.Count > 0) { if (!named || !n.Targets[0].Pronoun) n.Targets = c.Targets.ToList(); named = true; said.Add(Apply(n)); continue; }
                if (n.Op == Op.Add && n.Place != null && n.Place.Refs.Count > 0 && (!n.Place.Refs[0].Pronoun || !named))
                { n.Place.Refs[0] = c.Targets[0]; if (targets.Count > 1) { n.Place.Refs[0] = new Ref { Type = c.Targets[0].Type, Color = c.Targets[0].Color, All = true, Plural = true, Filters = c.Targets[0].Filters, Pronoun = c.Targets[0].Pronoun, Text = c.Targets[0].Text }; } n.With = false; named = true; said.Add(Apply(n)); continue; }
                if (named) said.Add(Apply(n));
            }
            if (!named && lastEdit.Count > 0 && done.Count == 0) { foreach (var x in lastEdit.Select(Deep)) { x.Targets = c.Targets.ToList(); said.Add(Apply(x)); } named = true; }
            if (!named) throw new Reject(ErrorKind.NotUnderstood, "I'm not sure what to repeat for that. Say the whole command, for example \"paint the lamp red\".");
            return string.Join(" ", said);
        }

        /// <summary>"no, I meant a desk": takes the last request back and carries it out with the correction.</summary>
        string Meant(Command c)
        {
            if (last.Count == 0 || undo.Count == 0) throw new Reject(ErrorKind.InvalidValue, "There is nothing to correct yet.");
            var again = last.Select(Deep).ToList(); var hit = Amend(again, c);
            if (hit == null) throw new Reject(ErrorKind.NotUnderstood, "I'm not sure what to correct. Say \"undo\" and then the whole command.");
            var focus = s.Focus.ToList(); s = undo[undo.Count - 1].Clone(); if (c.Targets.Any(t => t.Other)) s.Focus = focus.Where(f => s.Find(f) != null).ToList(); bornFrom = s.NextId;
            var said = new List<string>(); foreach (var x in again) { said.Add(Apply(x)); done.Add(x); }
            corrected = again; return "Corrected. " + string.Join(" ", said);
        }

        /// <summary>Changes the command that a correction is about; null when there is none.</summary>
        static Command Amend(List<Command> again, Command c)
        {
            Command hit = null;
            Func<Command, bool> creates = x => x.Op == Op.Add || x.Op == Op.Replace || x.Op == Op.Path;
            if (c.Name == "type")
            {
                hit = again.LastOrDefault(creates);
                if (hit != null) { hit.Type = c.Type; if (c.Color != null) hit.Color = c.Color; if (c.Count > 1) { hit.Count = c.Count; hit.Vague = c.Vague; } if (c.Scale != 1) hit.Scale = c.Scale; hit.Floors = c.Floors; }
                else { hit = again.FirstOrDefault(x => x.Targets.Count > 0); if (hit != null) hit.Targets = new List<Ref> { new Ref { Type = c.Type, Color = c.Color, Definite = true, Text = "the " + c.Type } }; }
            }
            else if (c.Name == "target")
            {
                hit = again.FirstOrDefault(x => x.Targets.Count > 0); if (hit != null) hit.Targets = c.Targets.ToList();
                else { hit = again.FirstOrDefault(x => x.Place != null && x.Place.Refs.Count > 0); if (hit != null) hit.Place.Refs[0] = c.Targets[0]; }
            }
            else if (c.Name == "count")
            {
                hit = again.LastOrDefault(x => x.Op == Op.Add || x.Op == Op.Duplicate || x.Op == Op.MoveBy || x.Op == Op.Floors || x.Op == Op.Rotate);
                if (hit != null) { if (hit.Op == Op.Add || hit.Op == Op.Duplicate) { if (c.Count < 1 || c.Count > MaxPerCommand) throw new Reject(ErrorKind.InvalidValue, $"Use a number from 1 to {MaxPerCommand}."); hit.Count = c.Count; hit.Vague = false; } else hit.Amount = Math.Sign(hit.Amount) * c.Count; }
            }
            else if (c.Name == "direction")
            {
                hit = again.LastOrDefault(x => x.Op == Op.MoveBy || x.Op == Op.Rotate || x.Op == Op.Face || x.Place != null);
                if (hit != null) { if (hit.Op == Op.MoveBy || hit.Op == Op.Face) hit.Direction = c.Direction; else if (hit.Op == Op.Rotate) hit.Amount = Math.Abs(hit.Amount) * (c.Direction.X < 0 ? -1 : 1); else hit.Place.Kind = c.Direction.X < 0 ? RelationKind.LeftOf : c.Direction.X > 0 ? RelationKind.RightOf : c.Direction.Z < 0 ? RelationKind.InFront : RelationKind.Behind; }
            }
            else if (c.Color != null) { hit = again.LastOrDefault(x => x.Op == Op.Recolor) ?? again.LastOrDefault(creates); if (hit != null) { hit.Color = c.Color; hit.ColorFrom = null; } }
            return hit;
        }
    }
}
