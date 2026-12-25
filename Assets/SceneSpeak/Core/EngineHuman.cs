using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>What people mean without saying it: fronts, sides of a road, several places at once, the inside of a fence.</summary>
    public sealed partial class SceneEngine
    {
        static readonly HashSet<string> Roadworks = new HashSet<string> { "traffic cone", "barrier" };

        /// <summary>Additions that mean more than their words; null when the ordinary way will do. May reword the command.</summary>
        string HumanAdd(ref Command c)
        {
            c = StandIn(c); if (c.Name == "total") return MakeIt(c);
            if (c.Inward != 0)
            {
                bool outward = c.Inward < 0, each = c.Inward == 2; c = Copy(c); c.Inward = 0; var said = Add(c); var made = lastMade.Select(s.Find).Where(o => o != null).ToList();
                var around = !each && c.Place != null && c.Place.Refs.Count > 0 && !c.Place.Refs[0].All ? made.SelectMany(o => o.RefIds).Distinct().Select(s.Find).Where(o => o != null && !made.Contains(o)).ToList() : new List<SceneObject>();
                if (each ? made.Count > 1 : outward || c.Place == null || c.Place.Kind != RelationKind.Around || !(c.Place.How.StartsWith("scene ") || around.Count == 0)) FaceInward(made, around, outward); return said; // a ring looks inwards by itself
            }
            // "a cabin in the woods" in an empty scene: the woods come first.
            if (c.Place != null && c.Place.How.StartsWith("scene ") && s.Objects.Count == 0 && c.Type != "" && Recipes.Steps.ContainsKey(c.Place.How.Substring(6)))
            { var name = c.Place.How.Substring(6); AddScene(new Command { Op = Op.AddScene, Name = name, Count = 1 }); notes.Add($"There was no {name} yet, so I built one."); }
            var p = c.Place;
            if (c.Type == "crossroad" && c.Count == 1 && c.Name == null && (p == null || p.Kind == RelationKind.None && p.Refs.Count == 0 && p.How == "") && !s.Objects.Any(o => o.Type == "crossroad") && s.Objects.Where(o => o.Type == "street").OrderByDescending(o => o.Size.X).FirstOrDefault() is SceneObject main) return CrossRoads(c, main);
            if (p == null || c.Name != null || c.Type == "") return null;
            if (c.Type == "crossroad" && p.Refs.Count == 1 && (p.Kind == RelationKind.Center || p.Kind == RelationKind.On) && Resolve(p.Refs[0], null, null) is List<SceneObject> way && way.Count == 1 && way[0].Type == "street") return CrossRoads(c, way[0]);
            // Things at a junction stand on its corners, not in the middle of the road.
            if (p.How == "" && c.Type != "" && p.Refs.Count == 1 && p.Refs[0].Type == "crossroad" && (p.Kind == RelationKind.Near || p.Kind == RelationKind.On || p.Loose) && !Catalog.Get(c.Type).Vehicle && !Catalog.Get(c.Type).Flat && !Roadworks.Contains(c.Type) && s.Objects.Any(o => o.Type == "crossroad"))
            { c = Copy(c); c.Place = new Placement { Kind = RelationKind.Near, How = "corners", Refs = p.Refs }; if (c.Vague && c.Count == 3) { c.Count = 4; c.Vague = false; } return null; }
            if (p.How == "corners" && p.Refs.Count == 1 && IsFence(p.Refs[0].Type ?? "") && s.Objects.Count(o => o.Type == p.Refs[0].Type) > 1)
            {   // the corners of what the fence encloses
                var sides = s.Objects.Where(o => IsFence(o.Type) || o.Type == "gate").ToList(); var towers = new List<SceneObject>(); int many = c.Vague || c.Count == 1 ? 4 : c.Count; Room(many); var paint = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color;
                var enclosed = Block(sides); enclosed.Type = p.Refs[0].Type; for (int i = 0; i < many; i++) towers.Add(New(c, paint)); OnCorners(towers, new List<SceneObject> { enclosed }, new HashSet<int>(towers.Select(o => o.Id)));
                NoteUse(c, towers); s.SetFocus(towers.Select(o => o.Id)); return $"Added {Describe(towers)} at the corners of the {p.Refs[0].Type}.";
            }
            if (p.How == "door" && p.Corner == "both") { c = Copy(c); c.Count = c.Vague ? 2 : c.Count * 2; c.Vague = false; c.Place = Same(p); c.Place.Corner = ""; return null; }
            if (p.How == "corners" && (c.Vague || c.Count == 1)) { c = Copy(c); c.Count = 4; c.Vague = false; return null; }
            bool scene = p.How.StartsWith("scene ") && p.Kind == RelationKind.Around; if (!scene && p.Refs.Count != 1) return null;
            if (p.How == "ends") { c = Copy(c); if (c.Vague || c.Count == 1) { c.Count = 2; c.Vague = false; } if (Resolve(p.Refs[0], null, null) is List<SceneObject> e && e.Count > 0 && !e[0].Def.Stretches) { c.Name = "sides"; c.Place = new Placement { Kind = RelationKind.Along, Sides = 2, Refs = p.Refs }; } return null; }
            var r = scene ? new Ref { All = true } : p.Refs[0]; var t = Catalog.Get(c.Type);
            if (c.With && p.Loose && !t.Vehicle && !t.Road && !t.OnRoads && !t.Flat && !Roadworks.Contains(c.Type) && Resolve(r, null, null) is List<SceneObject> l && l.Count > 0 && l.All(o => o.Def.Road && o.Def.Stretches))
            { var part = recipe != null ? FromRecipe(c) : null; if (part != null) return part; c = Copy(c); c.Place = new Placement { Kind = RelationKind.Along, Refs = p.Refs, Every = p.Every }; return AddAlong(c); }
            // "6 cars on the road" when there are several roads: what doesn't fit on one goes on the others.
            if (t.Vehicle && p.Kind == RelationKind.On && !scene && !r.Pronoun && !r.All && !r.Plural && r.Type == "street" && r.Number == 0 && r.Color == null && r.Ordinal == 0 && r.Side == null && r.Filters.Count == 0 && p.Layout == Layout.None && s.Objects.Count(o => o.Type == "street") > 1)
            {
                int cars = c.Vague ? 3 : c.Count; Room(cars); var keep = c.With ? s.Focus.ToList() : null; var cs = OnRoad(c, Guides(r, false)[0], cars, true);
                if (c.FaceTarget != null) FaceAll(cs, c.FaceTarget, c.Toggle); NoteUse(c, cs); s.SetFocus(keep != null && keep.Count > 0 ? keep : cs.Select(o => o.Id)); return $"Added {Describe(cs)}.";
            }
            var panels = FencePanels(p); bool ring = p.Kind == RelationKind.Around && r.All && r.Type == null && !r.Pronoun && !IsFence(c.Type) && s.Objects.Count > (scene ? 0 : 1); var over = panels == null && !scene ? Over(p, null) : null;
            if (over != null) return AddOver(c, over);
            if (panels == null && !ring) return null;
            var inside = scene ? PartsOf(p.How) : s.Objects.Where(o => !(o.Def.Flat && o.Size.X > 20)).ToList(); int count = c.Count;
            if (ring && c.Vague) { var b = Box(inside); var z = TypeOf(c).Size * c.Scale; count = Math.Max(4, Math.Min(16, (int)(2 * (b.Max.X - b.Min.X + b.Max.Z - b.Min.Z) / (Math.Max(z.X, z.Z) + 3)))); }
            Room(count); var color = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color; var anchors = c.With ? s.Focus.ToList() : null;
            for (; ; count--)
            {
                var safe = s.Clone(); var group = new List<SceneObject>(); for (int i = 0; i < count; i++) group.Add(New(c, color));
                try { if (ring) RingAround(group, inside, null, false); else InsideFence(group, panels, null); }
                catch (Reject) when (c.Vague && count > 1) { s = safe; inside = inside.Select(o => s.Find(o.Id)).ToList(); panels = panels?.Select(o => s.Find(o.Id)).ToList(); continue; }
                NoteUse(c, group); s.SetFocus(anchors != null && anchors.Count > 0 ? anchors : group.Select(o => o.Id));
                return $"Added {Describe(group)} {(scene ? $"around the {p.How.Substring(6)}" : ring ? "around everything" : $"inside the {panels[0].Type}")}.";
            }
        }

        /// <summary>The same for things that are already there.</summary>
        string HumanMove(Command c, List<SceneObject> movers)
        {
            if (Solver.Baseline || c.Place == null || c.Place.Refs.Count != 1) return null;
            var ids = new HashSet<int>(movers.Select(m => m.Id)); var p = c.Place; var r = p.Refs[0]; var panels = FencePanels(p); bool ring = p.Kind == RelationKind.Around && r.All && r.Type == null && !r.Pronoun && s.Objects.Count > movers.Count;
            if (panels != null && panels.Any(movers.Contains)) panels = null; var over = panels == null && !ring ? Over(p, ids) : null; if (panels == null && !ring && over == null) return null;
            if (over != null) foreach (var o in over) Detach(o, ids);
            var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id));
            Relocate(movers, () => { if (over != null) ShareOut(movers, p, over); else if (ring) RingAround(movers, s.Objects.Where(o => !ids.Contains(o.Id) && !waiting.Contains(o.Id)).ToList(), waiting, false); else InsideFence(movers, panels, waiting); });
            if (c.FaceTarget != null) FaceAll(movers, c.FaceTarget, c.Toggle); s.SetFocus(ids); return $"Moved {Describe(movers)}{(panels != null ? $" inside the {panels[0].Type}" : "")}.";
        }

        /// <summary>The middle is often taken, by a street for instance: the nearest free place will do.</summary>
        bool NearMiddle(SceneObject o, HashSet<int> ignore)
        {
            if (!Solver.Place(s, o, RelationKind.None, new SceneObject[0], -1, ignore, out _)) return false;
            notes.Add($"The middle is taken, so I put the {o.Type} as close to it as I could."); return true;
        }

        /// <summary>"the coffee table" is the one that was added as a coffee table; "the table" is the other one, unless we were just talking about it.</summary>
        List<SceneObject> ByName(Ref r, List<SceneObject> found)
        {
            if (found.Count < 2 || r.Type == null) return found;
            if (r.Called != null) { var named = found.Where(o => o.Called == r.Called).ToList(); return named.Count > 0 ? named : found; }
            if (r.Plural || r.All || r.Number > 0 || r.Ordinal != 0 || r.Side != null || r.SizeWord != null || found.Any(o => s.Focus.Contains(o.Id))) return found;
            var plain = found.Where(o => string.IsNullOrEmpty(o.Called)).ToList(); return plain.Count == 1 ? plain : found;
        }

        bool Stands(SceneObject o, Placement f, List<SceneObject> refs)
        {
            if (f.How.StartsWith("scene ")) { var parts = PartsOf(f.How); if (parts.Count == 0 || f.Kind == RelationKind.On) return o.Part == f.How.Substring(6) || !s.Objects.Any(x => x.Part == f.How.Substring(6)) || Inside(Box(parts), o); return RelationChecker.Holds(o, f.Kind, new[] { Block(parts) }, f.Distance); }
            if (refs.Count == 1 && (f.Kind == RelationKind.LeftOf || f.Kind == RelationKind.RightOf) && refs[0].Def.Road && refs[0].Def.Stretches && f.Word.Contains("side")) return SideOf(refs[0], o) == SideOfRoad(refs[0], f.Kind) && Bounds3.FlatGap(o.Bounds, refs[0].Bounds) < 8;
            return RelationChecker.Holds(o, refs.Count == 1 && f.How == "" ? InWorld(f.Kind, refs[0]) : f.Kind, refs, f.Distance);
        }

        // ---- which way is the front ----

        /// <summary>
        /// "In front of the house" is where its door is, "behind the car" is where its boot is. Things without a face of
        /// their own, such as a table, are seen from where the viewer sits. Left and right always are.
        /// </summary>
        static Placement Fronted(Placement p, List<SceneObject> refs)
        {
            if (p == null || refs.Count != 1 || p.How != "" || p.Kind != RelationKind.InFront && p.Kind != RelationKind.Behind) return p;
            // At an odd angle none of the four sides is where the door is: straight out from it, then.
            if (Doored(refs[0]) && refs[0].Pose == Pose.Upright && p.Layout == Layout.None && Between(refs[0].Yaw * 4, 0) > 32) { var out1 = Same(p); out1.How = p.Kind == RelationKind.InFront ? "before" : "after"; return out1; }
            var kind = InWorld(p.Kind, refs[0]); if (kind == p.Kind) return p;
            var q = Same(p); q.Kind = kind; return q;
        }

        static Placement Same(Placement p) => new Placement { Kind = p.Kind, Refs = p.Refs, Distance = p.Distance, Layout = p.Layout, Corner = p.Corner, Off = p.Off, Loose = p.Loose, How = p.How, Every = p.Every, Sides = p.Sides, Rows = p.Rows, Word = p.Word };

        static readonly HashSet<string> Faced = new HashSet<string> { "tv", "computer", "laptop", "fridge", "stove", "wardrobe", "fireplace", "whiteboard", "piano", "robot", "desk" };

        static RelationKind InWorld(RelationKind kind, SceneObject r)
        {
            if (kind != RelationKind.InFront && kind != RelationKind.Behind || r.Pose != Pose.Upright) return kind;
            var d = r.Def; if (!(d.HasFront || d.Seat || d.Vehicle || d.Group == "Buildings" || d.Group == "People and animals" || Faced.Contains(r.Type))) return kind;
            var f = new Vec3(0, 0, -1).Rotated(r.Yaw); if (kind == RelationKind.Behind) f = f * -1;
            return Math.Abs(f.X) > Math.Abs(f.Z) + 0.05f ? f.X < 0 ? RelationKind.LeftOf : RelationKind.RightOf : f.Z < 0 ? RelationKind.InFront : RelationKind.Behind;
        }

        // ---- things meant by another name ----

        static bool Pavement(Ref r) => r.Called == "sidewalk" || r.Called == "side walk" || r.Called == "pavement";

        /// <summary>"on the pavement", "along the path": without one of its own, the street has it.</summary>
        Command StandIn(Command c)
        {
            if (c.Place == null || c.Place.Refs.Count != 1 || c.Place.Refs[0].Type != "walkway" || c.Place.Refs[0].Indefinite || s.Objects.Any(o => o.Type == "walkway")) return c;
            if (!s.Objects.Any(o => o.Def.Road && o.Def.Stretches)) return c;
            bool people = Pavement(c.Place.Refs[0]); if (!people) notes.Add("There is no path, so I used the street.");
            c = Copy(c); c.Place = Same(c.Place); c.Place.Refs = new List<Ref> { new Ref { Type = "street", Definite = true, Text = "the street" } };
            if (c.Place.Kind == RelationKind.On && !(c.Type != null && c.Type != "" && Catalog.Get(c.Type).Vehicle)) { c.Place.Kind = RelationKind.Along; c.Place.Sides = 1; }
            return c;
        }

        // ---- several places at once ----

        /// <summary>
        /// "two cars in front of the houses", "a lighthouse behind the palm trees": several things are shared out over the
        /// places, a single one goes to the outermost place, and "on", "under" and "around" mean every one of them.
        /// Null when the place is a single object after all.
        /// </summary>
        List<SceneObject> Over(Placement p, HashSet<int> movers)
        {
            if (p == null || p.Refs.Count != 1 || p.How != "" || p.Layout != Layout.None && p.Layout != Layout.Row) return null;
            var r = p.Refs[0]; if (!r.Plural || r.All || r.Pronoun || r.Count == 1 || r.Type == null) return null;
            switch (p.Kind) { case RelationKind.None: case RelationKind.Between: case RelationKind.Along: case RelationKind.Around: case RelationKind.Link: return null; }
            var l = Resolve(r, null, movers); return l.Count > 1 ? l : null;
        }

        static float Reach(SceneObject o, RelationKind kind) => kind == RelationKind.InFront ? -o.Position.Z : kind == RelationKind.Behind ? o.Position.Z : kind == RelationKind.LeftOf ? -o.Position.X : kind == RelationKind.RightOf ? o.Position.X : -Vec3.FlatDistance(o.Position, new Vec3());

        /// <summary>Shares out a group over several reference objects.</summary>
        void ShareOut(List<SceneObject> group, Placement p, List<SceneObject> over)
        {
            var one = Same(p); one.Refs = new List<Ref>(); var waiting = new HashSet<int>(group.Select(g => g.Id)); Reject last = null;
            void Put(List<SceneObject> part, SceneObject r)
            {
                var refs = new List<SceneObject> { r }; var place = Fronted(Settle(one, part[0].Type, part[0].Scale, refs, part.Count > 1), refs);
                foreach (var g in part) waiting.Remove(g.Id);
                try { Arrange(part, place, refs, waiting, false); } catch (Reject) { foreach (var g in part) waiting.Add(g.Id); throw; }
            }
            if (group.Count == 1 && (Screen(group[0].Type) || group[0].Def.FocusPoint) && (p.Kind == RelationKind.InFront || p.Kind == RelationKind.Behind))
            {   // a screen or a piano for several seats stands before the middle of them
                var o = group[0]; var row = Block(over); bool ahead = p.Kind == RelationKind.InFront; o.Yaw = ahead ? 180 : 0; o.SupportId = 0;
                for (float gap = p.Distance >= 0 ? p.Distance : 0.8f; gap < 4; gap += 0.4f) { o.Position = new Vec3(row.Position.X, 0, row.Position.Z + (ahead ? -1 : 1) * (row.Size.Z / 2 + gap + o.Size.Z / 2)); if (Fits(o, waiting)) { Forget(o); return; } if (p.Distance >= 0) break; }
            }
            if (group.Count == 1)
            {
                foreach (var r in over.OrderByDescending(o => Reach(o, p.Kind)).ThenBy(o => Vec3.FlatDistance(o.Position, new Vec3()))) try { Put(group, r); return; } catch (Reject e) { last = last ?? e; }
                throw last;
            }
            var parts = over.Select(_ => new List<SceneObject>()).ToList(); for (int i = 0; i < group.Count; i++) parts[group.Count <= over.Count ? i * over.Count / group.Count : i % over.Count].Add(group[i]);
            var spare = Enumerable.Range(0, over.Count).Where(i => parts[i].Count == 0).Select(i => over[i]).ToList();
            for (int i = 0; i < over.Count; i++)
            {
                if (parts[i].Count == 0) continue;
                try { Put(parts[i], over[i]); continue; } catch (Reject e) { last = e; }
                bool ok = false; foreach (var r in spare.ToList()) try { Put(parts[i], r); spare.Remove(r); ok = true; break; } catch (Reject) { }
                if (!ok) throw last;
            }
        }

        string AddOver(Command c, List<SceneObject> over)
        {
            bool each = c.Place.Kind == RelationKind.On || c.Place.Kind == RelationKind.Under; int n = c.Vague || each && c.Count == 1 ? over.Count : c.Count; Room(n);
            var anchors = c.With ? s.Focus.ToList() : null; var color = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color; var made = new List<SceneObject>();
            for (int i = 0; i < n; i++) made.Add(New(c, color));
            ShareOut(made, c.Place, over); if (c.FaceTarget != null) FaceAll(made, c.FaceTarget, c.Toggle);
            foreach (var o in made) Park(o);
            NoteUse(c, made); s.SetFocus(anchors != null && anchors.Count > 0 ? anchors : made.Select(o => o.Id)); return $"Added {Describe(made)}.";
        }

        // ---- roads ----

        /// <summary>
        /// "on the left side of the road" is one of its long sides, not its end. A road that runs left to right is followed
        /// in that direction, so its left is the far side.
        /// </summary>
        static int SideOfRoad(SceneObject r, RelationKind kind)
        {
            var x = new Vec3(1, 0, 0).Rotated(r.Yaw); var left = Math.Abs(x.X) >= Math.Abs(x.Z) ? new Vec3(0, 0, 1) : new Vec3(-1, 0, 0);
            int sign = Local(r, r.Position + left).Z >= 0 ? 1 : -1; return kind == RelationKind.LeftOf ? sign : -sign;
        }

        bool BesideRoad(List<SceneObject> group, Placement p, List<SceneObject> refs, HashSet<int> alsoIgnore, bool keepYaw)
        {
            if (p == null || refs.Count != 1 || p.Kind != RelationKind.LeftOf && p.Kind != RelationKind.RightOf || !refs[0].Def.Stretches || !(refs[0].Def.Road || refs[0].Def.Path)) return false;
            var d = group[0].Def; if (d.Road || d.Vehicle || !p.Word.Contains("side")) return false;
            var r = refs[0]; if (LineUp(group, r, 1, SideOfRoad(r, p.Kind), p.Every, p.Distance, alsoIgnore, keepYaw, false, out _) == group.Count) return true;
            // They don't all fit along it, so the road grows with them.
            return Grow(r, group, 1, alsoIgnore, () => LineUp(group, r, 1, SideOfRoad(r, p.Kind), p.Every, p.Distance, alsoIgnore, keepYaw, false, out _) == group.Count);
        }

        /// <summary>Lengthens a road step by step until something fits along it; puts it back when it never does.</summary>
        bool Grow(SceneObject r, List<SceneObject> group, int sides, HashSet<int> alsoIgnore, Func<bool> fits)
        {
            var chain = Chain(r); var was = chain.Select(o => (o.Length, o.Position)).ToList(); var on = new HashSet<int>(group.Select(o => o.Id)); if (alsoIgnore != null) on.UnionWith(alsoIgnore);
            float have = r.Size.X, need = group.Sum(o => Math.Max(o.Size.X, o.Size.Z) + 1) / sides, first = Math.Max(2, (need - have) * (chain.Count > 1 ? 2 : 1));
            for (float more = first, step = first; have + more <= 2 * Catalog.RoomHalf && more < first + 16; more += step = 3)
            {
                if (Lengthen(chain, step, 0, on) < step - 0.6f) break;
                if (fits()) { notes.Add($"I made the {r.Type} longer so they all fit."); return true; }
            }
            for (int i = 0; i < chain.Count; i++) { chain[i].Length = was[i].Length; chain[i].Position = was[i].Position; } return false;
        }

        /// <summary>Vehicles on a road; when that one is full and it wasn't named in particular, on another.</summary>
        List<SceneObject> OnRoad(Command c, SceneObject r, int cars, bool others)
        {
            var on = new Placement { Kind = RelationKind.On }; if (c.Vague) return FillUp(c, on, new List<SceneObject> { r }, cars); Reject first = null; var safe = s.Clone();
            foreach (var id in new[] { r.Id }.Concat(others && c.Place.Refs[0].Number == 0 ? s.Objects.Where(o => o != r && o.Type == r.Type && o.Def.Stretches).OrderByDescending(o => o.Size.X).Select(o => o.Id) : new int[0]).ToList())
                try { var made = Create(c, on, new List<SceneObject> { s.Find(id) }, cars); if (id != r.Id) notes.Add($"{Up(r.Name)} was full, so I used {s.Find(id).Name}."); return made; } catch (Reject e) { first = first ?? e; s = safe.Clone(); }
            if (cars > 1 && others)
            {   // no single street has room for all of them
                var all = new List<SceneObject>(); foreach (var id in s.Objects.Where(o => o.Type == r.Type && o.Def.Stretches).OrderByDescending(o => o.Size.X).Select(o => o.Id).ToList()) if (all.Count < cars) try { all.AddRange(FillUp(c, on, new List<SceneObject> { s.Find(id) }, cars - all.Count)); } catch (Reject) { }
                if (all.Count == cars) { notes.Add("One street was too full, so I used several."); return all; } s = safe.Clone();
            }
            throw first;
        }

        /// <summary>"at both ends of the road": shared between the two ends; slim things stand on the verge, the rest across the end.</summary>
        void AtBothEnds(List<SceneObject> group, SceneObject r, HashSet<int> ignore)
        {
            for (int i = 0; i < group.Count; i++)
            {
                var o = group[i]; int sg = i % 2 == 0 ? 1 : -1;
                if (!(r.Def.Road && Math.Max(o.Size.X, o.Size.Z) < 1.6f && OnVerge(o, r, sg, i / 2 % 2 == 0 ? 1 : -1, ignore))) AtEnd(new List<SceneObject> { o }, r, ignore, sg);
                ignore.Remove(o.Id);
            }
        }

        bool OnVerge(SceneObject o, SceneObject r, int end, int side, HashSet<int> ignore)
        {
            foreach (int k in new[] { side * end, -side * end }) for (float back = 0.3f; back < 4; back += 0.4f) for (float gap = 0.25f; gap < 1.6f; gap += 0.4f)
            {
                o.Yaw = Norm(r.Yaw + (o.Def.HasFront && k < 0 ? 180 : 0)); o.SupportId = 0; o.Position = World(r, new Vec3(end * (r.Size.X / 2 - back - o.Size.X / 2), 0, k * (r.Size.Z / 2 + gap + o.Size.Z / 2))); o.Position.Y = 0;
                if (!Fits(o, ignore)) continue;
                SpatialSolver.Remember(o, RelationKind.Along, new[] { r }, -1); if (!RelationChecker.Holds(s, o)) Forget(o); return true;
            }
            return false;
        }

        // ---- inside a fence, around everything ----

        /// <summary>"five cows inside the fence": anywhere in the area the panels enclose.</summary>
        void InsideFence(List<SceneObject> group, List<SceneObject> panels, HashSet<int> alsoIgnore)
        {
            var what = panels[0].Type; var start = group.Select(g => g.Clone()).ToList(); int most = 0;
            foreach (float grow in new[] { 1f, 1.25f, 1.5f, 1.8f, 2.2f })
            {
                if (grow > 1 && !Widen(panels, grow)) continue;
                for (int i = 0; i < group.Count; i++) { group[i].Position = new Vec3(0, -100, 0); group[i].Yaw = start[i].Yaw; }
                int n = InsideBox(group, Box(panels), 0.35f, alsoIgnore); if (n == group.Count) { if (grow > 1) notes.Add($"I made the {what} bigger, so they all fit."); return; }
                if (grow > 1) Widen(panels, 1 / grow); most = Math.Max(most, n);
            }
            throw new Reject(ErrorKind.NoSpace, most == 0 ? $"There is no room left inside the {what}." : $"There is only room for {most} {(most == 1 ? group[0].Type : Plural(group[0].Type))} inside the {what}.");
        }

        /// <summary>Moves the panels of a ring outwards and lengthens them to match. False, and nothing changed, when something is in the way.</summary>
        /// <summary>A house that moves takes its fence along; one that grows pushes it outwards. Returns the panels that are settled.</summary>
        HashSet<int> FenceFollows(SceneObject a, SceneObject before, HashSet<int> pending)
        {
            var panels = s.Objects.Where(o => IsFence(o.Type) && o.Relation == RelationKind.Around && o.RefIds.Count == 1 && o.RefIds[0] == a.Id).ToList(); var done = new HashSet<int>(panels.Select(o => o.Id)); if (panels.Count < 3) return new HashSet<int>();
            var shift = a.Position - before.Position; shift.Y = 0; foreach (var o in panels) o.Position += shift;
            var wait = new HashSet<int>(pending); wait.UnionWith(done);
            bool Free() => panels.All(o => Fits(o, wait));
            if (Free()) return done;
            float half = Math.Max(before.Size.X, before.Size.Z) / 2, now = Math.Max(a.Size.X, a.Size.Z) / 2, margin = (Box(panels).Max.X - Box(panels).Min.X) / 2 - half, wanted = (now + margin) / Math.Max(0.1f, half + margin);
            foreach (float by in new[] { wanted, (now + 0.45f) / Math.Max(0.1f, half + margin), (now + 0.25f) / Math.Max(0.1f, half + margin) }) if (by > 1.001f && Widen(panels, by, wait)) return done;
            throw new Reject(ErrorKind.NoSpace, $"There isn't room there for {a.Name} and the {panels[0].Type} around it.");
        }

        bool Widen(List<SceneObject> panels, float by, HashSet<int> wait = null)
        {
            var b = Box(panels); var mid = new Vec3((b.Min.X + b.Max.X) / 2, 0, (b.Min.Z + b.Max.Z) / 2); var ids = new HashSet<int>(panels.Select(o => o.Id)); var gates = s.Objects.Where(o => o.Type == "gate" && Inside(new Bounds3(b.Min + new Vec3(-0.3f, 0, -0.3f), b.Max + new Vec3(0.3f, 0, 0.3f)), o)).ToList(); foreach (var g in gates) ids.Add(g.Id);
            var before = panels.Concat(gates).Select(o => (o, o.Position, o.Length)).ToList(); if (!panels.All(o => o.Def.Stretches || Catalog.Get(o.Type).Stretches)) return false;
            foreach (var (o, at, length) in before)
            {
                var d = (at - mid) * by; o.Position = mid + new Vec3(d.X, 0, d.Z); if (o.Type != "gate") o.Length = length * by;
                if (o.Type != "gate" && gates.Count > 0) { var dir = new Vec3(1, 0, 0).Rotated(o.Yaw); foreach (var g in gates) { var l = Local(o, World(o, new Vec3()) * 0 + (mid + new Vec3((g.Position.X - mid.X) * by, 0, (g.Position.Z - mid.Z) * by))); if (Math.Abs(l.Z) > 0.4f) continue; float edge = Math.Abs(l.X) - g.Size.X / 2, half = o.Size.X / 2; float add = edge - half; if (add > 0.02f && add < 3) { o.Length *= (o.Size.X + add) / o.Size.X; o.Position += dir * (Math.Sign(l.X) * add / 2); } } }
            }
            if (wait != null) ids.UnionWith(wait); bool ok = panels.Concat(gates).All(o => Fits(o, ids)); if (!ok) foreach (var (o, at, length) in before) { o.Position = at; o.Length = length; }
            return ok;
        }

        static bool Inside(Bounds3 b, SceneObject o) => o.Position.X >= b.Min.X && o.Position.X <= b.Max.X && o.Position.Z >= b.Min.Z && o.Position.Z <= b.Max.Z;

        /// <summary>What belongs to a ready-made scene ("scene park"); everything when it wasn't built as one.</summary>
        List<SceneObject> PartsOf(string how) { var name = how.Substring(6); var l = s.Objects.Where(o => o.Part == name).ToList(); return l.Count > 0 ? l : s.Objects.Where(o => o.Position.Y > -50 && !Born(o)).ToList(); }

        static SceneObject Block(List<SceneObject> l)
        {
            var b = Box(l); var size = new Vec3(b.Max.X - b.Min.X, Math.Max(0.1f, l.Max(o => o.Bounds.Max.Y)), b.Max.Z - b.Min.Z);
            return new SceneObject { Id = -1, Type = "cube", Position = new Vec3((b.Min.X + b.Max.X) / 2, 0, (b.Min.Z + b.Max.Z) / 2), CustomType = new ObjectType { Id = "group", Size = size, Solids = new[] { new SolidBox(new Vec3(0, size.Y / 2, 0), size * 0.5f) } } };
        }

        /// <summary>"a fountain in the park", "a skyscraper behind the park": relative to the area that scene covers.</summary>
        void InScene(List<SceneObject> group, Placement p, HashSet<int> alsoIgnore)
        {
            var parts = PartsOf(p.How).Where(o => !group.Contains(o)).ToList(); var name = p.How.Substring(6);
            if (parts.Count == 0) { Arrange(group, new Placement { Layout = p.Layout, Rows = p.Rows, Every = p.Every }, new List<SceneObject>(), alsoIgnore, false); return; }
            if (p.Kind == RelationKind.On || p.Kind == RelationKind.Floor || p.Kind == RelationKind.Center)
            {
                bool whole = parts.Count >= s.Objects.Count(o => !group.Contains(o));
                if (whole || p.Layout != Layout.None || InsideBox(group, Box(parts), 0.1f, alsoIgnore) < group.Count) Arrange(group, new Placement { Kind = p.Kind == RelationKind.Center ? p.Kind : RelationKind.Floor, Layout = p.Layout, Rows = p.Rows, Every = p.Every }, new List<SceneObject>(), alsoIgnore, false);
                return;
            }
            if (p.Kind == RelationKind.Around) { RingAround(group, parts, alsoIgnore, false); return; }
            var ignore = new HashSet<int>(group.Select(g => g.Id)); if (alsoIgnore != null) ignore.UnionWith(alsoIgnore); var refs = new[] { Block(parts) }; string why = null;
            var kind = p.Kind == RelationKind.Along ? RelationKind.Near : p.Kind;
            if (group.Count > 1 && Solver.PlaceLayout(s, group, p.Layout == Layout.None ? Layout.Row : p.Layout, kind, refs, p.Distance, ignore, out why)) { foreach (var o in group) Forget(o); return; }
            foreach (var o in group) { if (!Solver.Place(s, o, kind, refs, p.Distance, ignore, out why) && !Beyond(o, refs[0], kind, ignore)) throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for the {o.Type} beside the {name}."); Forget(o); ignore.Remove(o.Id); }
        }

        /// <summary>Further out in the same direction: the back of a park may be a street, with free ground on the other side.</summary>
        bool Beyond(SceneObject o, SceneObject block, RelationKind kind, HashSet<int> ignore)
        {
            var b = block.Bounds; var dirs = new[] { (RelationKind.RightOf, new Vec3(1, 0, 0)), (RelationKind.LeftOf, new Vec3(-1, 0, 0)), (RelationKind.InFront, new Vec3(0, 0, -1)), (RelationKind.Behind, new Vec3(0, 0, 1)) }.Where(d => kind == RelationKind.Near || kind == d.Item1).Select(d => d.Item2).ToList(); var roads = s.Objects.Where(x => (x.Def.Road || x.Def.Path) && x != o).ToList();
            for (float gap = 0.5f; gap < 30; gap += 0.5f) foreach (var d in dirs) for (int k = 0; k <= 16; k++) foreach (int sg in new[] { 1, -1 })
            {
                float reach = (d.X != 0 ? b.Max.X - b.Min.X + o.Size.X : b.Max.Z - b.Min.Z + o.Size.Z) / 2 + gap; o.SupportId = 0; o.Position = block.Position + d * reach + new Vec3(Math.Abs(d.Z), 0, Math.Abs(d.X)) * (sg * k * 0.5f); o.Position.Y = 0;
                if (Fits(o, ignore) && !roads.Any(x => Covers(x, o))) return true;
            }
            return false;
        }

        /// <summary>A car that ends up on a street, in front of a house for instance, is parked along it.</summary>
        void Park(SceneObject o)
        {
            if (Solver.Baseline || !o.Def.Vehicle || o.SupportId != 0 || o.Position.Y > 0.01f) return;
            var r = s.Objects.LastOrDefault(x => x.Def.Road && x.Def.Stretches && x != o && Covers(x, o)); if (r == null) return; var was = o.Clone(); var l = Local(r, o.Position); int side = l.Z >= 0 ? 1 : -1; float lane = Math.Abs(SpatialSolver.LanesFor(o, r)[0].At) * r.Scale;
            for (float d = 0; d < 6; d += 0.5f) foreach (int sg in new[] { 1, -1 })
            {
                o.Position = World(r, new Vec3(l.X + sg * d, r.Def.SurfaceY * r.Scale, side * lane)); o.Yaw = Norm(r.Yaw + (side < 0 ? -90 : 90)); o.SupportId = r.Id;
                if (!Fits(o)) continue; if (!RelationChecker.Holds(s, o)) SpatialSolver.Remember(o, RelationKind.On, new[] { r }, -1); return;
            }
            o.Position = was.Position; o.Yaw = was.Yaw; o.SupportId = was.SupportId;
        }

        /// <summary>Fills an area evenly; returns how many found a place.</summary>
        int InsideBox(List<SceneObject> group, Bounds3 b, float thick, HashSet<int> alsoIgnore)
        {
            float x0 = b.Min.X + thick, x1 = b.Max.X - thick, z0 = b.Min.Z + thick, z1 = b.Max.Z - thick; if (x1 - x0 < 1 || z1 - z0 < 1) return 0;
            var ignore = new HashSet<int>(group.Select(g => g.Id)); if (alsoIgnore != null) ignore.UnionWith(alsoIgnore); var mid = new Vec3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            for (int i = 0; i < group.Count; i++)
            {
                var o = group[i]; o.SupportId = 0; bool ok = false; var spots = new List<Vec3>();
                for (float x = x0; x <= x1; x += 0.4f) for (float z = z0; z <= z1; z += 0.4f) spots.Add(new Vec3(x, 0, z));
                // Spread them over the area, each a little away from the ones already there, and not all looking the same way.
                double a = i * 2.39996; float share = (float)Math.Sqrt((i + 0.3) / group.Count) * 0.42f; var want = mid + new Vec3((float)Math.Cos(a) * share * (x1 - x0), 0, (float)Math.Sin(a) * share * (z1 - z0));
                foreach (float turn in new[] { o.Def.Group == "People and animals" ? i * 137 % 360 : o.Yaw, 0f, 90f })
                {
                    o.Yaw = turn;
                    foreach (var at in spots.OrderBy(q => Vec3.FlatDistance(q, want)))
                    {
                        o.Position = at; var m = o.Bounds; if (m.Min.X < x0 || m.Max.X > x1 || m.Min.Z < z0 || m.Max.Z > z1 || !Fits(o, ignore)) continue;
                        ok = true; break;
                    }
                    if (ok) break;
                }
                if (!ok) return i;
                Forget(o); ignore.Remove(o.Id);
            }
            return group.Count;
        }

        static Bounds3 Box(List<SceneObject> l) => new Bounds3(new Vec3(l.Min(o => o.Bounds.Min.X), 0, l.Min(o => o.Bounds.Min.Z)), new Vec3(l.Max(o => o.Bounds.Max.X), 0, l.Max(o => o.Bounds.Max.Z)));

        List<SceneObject> FencePanels(Placement p)
        {
            if (p == null || p.Kind != RelationKind.On || p.Refs.Count != 1 || !IsFence(p.Refs[0].Type ?? "") || !p.Word.StartsWith("in") && !p.Word.StartsWith("within")) return null;
            var l = Matches(new Ref { Type = p.Refs[0].Type, Color = p.Refs[0].Color }); if (l.Count < 3) return null;
            // The ring put up last, when there are several.
            var last = l[l.Count - 1]; var ring = l.Where(o => o.RefIds.SequenceEqual(last.RefIds) && last.RefIds.Count > 0).ToList(); return ring.Count > 2 ? ring : l;
        }

        /// <summary>"benches around the playground": along the edge of everything that is there, evenly spread.</summary>
        void RingAround(List<SceneObject> group, List<SceneObject> inside, HashSet<int> alsoIgnore, bool inward)
        {
            var b = Box(inside); var ignore = new HashSet<int>(group.Select(g => g.Id)); if (alsoIgnore != null) ignore.UnionWith(alsoIgnore); var mid = new Vec3((b.Min.X + b.Max.X) / 2, 0, (b.Min.Z + b.Max.Z) / 2);
            for (float m = 0.8f; m < 6; m += 0.4f)
            {
                float deep = Math.Max(group[0].Size.Z, 0.3f) / 2, hx = (b.Max.X - b.Min.X) / 2 + m + deep, hz = (b.Max.Z - b.Min.Z) / 2 + m + deep, all = 4 * (hx + hz); var placed = new HashSet<int>(ignore); bool ok = true;
                for (int i = 0; i < group.Count && ok; i++)
                {
                    var o = group[i]; ok = false;
                    for (int k = 0; k < 9 && !ok; k++)
                    {
                        float t = ((i + 0.5f) / group.Count * all + (k % 2 == 0 ? 1 : -1) * (k + 1) / 2 * 0.5f + all) % all; Vec3 at; float yaw;
                        if (t < 2 * hx) { at = new Vec3(-hx + t, 0, -hz); yaw = 180; }
                        else if ((t -= 2 * hx) < 2 * hz) { at = new Vec3(hx, 0, -hz + t); yaw = SpatialSolver.YawTowards(new Vec3(-1, 0, 0)); }
                        else if ((t -= 2 * hz) < 2 * hx) { at = new Vec3(hx - t, 0, hz); yaw = 0; }
                        else { t -= 2 * hx; at = new Vec3(-hx, 0, hz - t); yaw = SpatialSolver.YawTowards(new Vec3(1, 0, 0)); }
                        o.Position = mid + at; o.SupportId = 0; if (inward || o.Def.Seat || o.Def.HasFront) o.Yaw = Norm(yaw); ok = Fits(o, placed);
                    }
                    placed.Remove(o.Id); Forget(o);
                }
                if (ok) return;
            }
            if (Rings(group, b, ignore)) return;
            throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for {group.Count} {Plural(group[0].Type)} around all of that.");
        }

        /// <summary>
        /// A crowd that doesn't fit in one neat circle, such as 21 cottages around a lake with a tower beside it: ring after ring,
        /// each using the places that are free. False, with everything back where it was, when even the seventh wide ring isn't enough.
        /// </summary>
        bool Rings(List<SceneObject> group, Bounds3 b, HashSet<int> alsoIgnore)
        {
            var was = group.Select(o => (o.Position, o.Yaw, o.SupportId)).ToList(); var ignore = new HashSet<int>(group.Select(g => g.Id)); if (alsoIgnore != null) ignore.UnionWith(alsoIgnore);
            var mid = new Vec3((b.Min.X + b.Max.X) / 2, 0, (b.Min.Z + b.Max.Z) / 2); float wide = group.Max(o => Math.Max(o.Size.X, o.Size.Z)), step = wide + Math.Max(0.5f, wide * 0.2f); int next = 0;
            void Put(SceneObject o, Vec3 at) { o.Position = mid + at; o.SupportId = 0; o.Yaw = Norm(SpatialSolver.YawTowards(at * -1)); }
            int full = 0; for (float m = 0.8f + wide / 2; next < group.Count && full < 7 && m < 60 + wide * 3;)
            {
                float hx = (b.Max.X - b.Min.X) / 2 + m, hz = (b.Max.Z - b.Min.Z) / 2 + m, all = 4 * (hx + hz); int slots = Math.Max(4, (int)(all / step)); var free = new List<Vec3>(); var o = group[next];
                for (int i = 0; i < slots; i++)
                {
                    float t = (i + 0.5f) / slots * all; Vec3 at = t < 2 * hx ? new Vec3(-hx + t, 0, -hz) : t < 2 * hx + 2 * hz ? new Vec3(hx, 0, -hz + t - 2 * hx) : t < 4 * hx + 2 * hz ? new Vec3(hx - (t - 2 * hx - 2 * hz), 0, hz) : new Vec3(-hx, 0, hz - (t - 4 * hx - 2 * hz));
                    Put(o, at); if (Fits(o, ignore)) free.Add(at);
                }
                int before = next, need = Math.Min(group.Count - next, free.Count);
                for (int i = 0; i < need; i++) { o = group[next]; Put(o, free[(int)((long)i * free.Count / need)]); if (Fits(o, ignore)) { ignore.Remove(o.Id); Forget(o); next++; } }
                if (next > before) { full++; m += step; } else m += 0.8f;
            }
            if (next == group.Count) return true;
            for (int i = 0; i < group.Count; i++) { group[i].Position = was[i].Position; group[i].Yaw = was[i].Yaw; group[i].SupportId = was[i].SupportId; }
            return false;
        }

        /// <summary>Turns a group towards the middle of what it stands around, or of itself.</summary>
        void FaceInward(List<SceneObject> made, List<SceneObject> around, bool outward)
        {
            var l = around.Count > 0 ? around : made; var b = Box(l); var mid = new Vec3((b.Min.X + b.Max.X) / 2, 0, (b.Min.Z + b.Max.Z) / 2);
            foreach (var o in made)
            {
                float old = o.Yaw; o.Yaw = Norm((float)Math.Round(SpatialSolver.YawTowards((mid - o.Position) * (outward ? -1 : 1)) / 5) * 5); if (!Fits(o)) o.Yaw = old;
            }
        }

        // ---- numbers that mean a total ----

        /// <summary>"actually make it two tables": the one that is there and one more.</summary>
        string MakeIt(Command c)
        {
            var have = Many(c.Targets); if (have.Count == 1 && s.Group.Contains(have[0].Id) && s.Group.Select(s.Find).Where(o => o != null).All(o => o.Type == have[0].Type) && c.Targets[0].Pronoun) have = s.Group.Select(s.Find).Where(o => o != null).ToList();
            c = Copy(c); c.Name = null; var said = "";
            if (have[0].Type != c.Type) { said = Replace(new Command { Op = Op.Replace, Targets = c.Targets, Type = c.Type, Color = c.Color, Scale = c.Scale, Floors = c.Floors, Length = c.Length, Pose = c.Pose, Called = c.Called }) + " "; have = s.Focus.Select(s.Find).ToList(); }
            else if (c.Color != null) foreach (var o in have) o.Color = PickColor(c.Color, o.Id, null);
            int more = c.Count - have.Count; c.Targets = new List<Ref>();
            if (more < 0) { var extra = have.Skip(c.Count).ToList(); said += Delete(new Command { Op = Op.Delete, Targets = extra.Select(o => new Ref { Type = o.Type, Number = o.Number, Text = o.Name }).ToList() }); have = have.Take(c.Count).ToList(); }
            else if (more > 0) { c.Count = more; c.Vague = false; c.Color = c.Color ?? have[0].Color; if (c.Scale == 1) c.Scale = have[0].Scale; var made = Create(c, new Placement { Kind = RelationKind.Near, Loose = true }, new List<SceneObject> { have[0] }, more); have = have.Concat(made).ToList(); said += $"Added {Describe(made)}."; }
            else if (said == "") said = $"There {(have.Count == 1 ? "is" : "are")} already {Describe(have)}.";
            s.SetFocus(have.Select(o => o.Id)); s.Group = have.Select(o => o.Id).ToList(); return said.Trim();
        }

        /// <summary>"a classroom with 4 rows of desks": the ready-made scene has desks already, so rows are taken away or added.</summary>
        string RowsOf(Command c, List<SceneObject> there)
        {
            var rows = there.GroupBy(o => (int)Math.Round(o.Position.Z * 2)).OrderBy(g => g.Key).Select(g => g.ToList()).ToList(); int want = Math.Abs(c.Place.Rows); if (rows.Count < 2) return null;
            if (want < rows.Count) { var gone = rows.Take(rows.Count - want).SelectMany(g => g).ToList(); var ids = gone.Select(o => o.Id).ToList(); ids.AddRange(s.Dependents(ids).Select(d => d.Id)); s.Objects.RemoveAll(o => ids.Contains(o.Id)); recipe.RemoveAll(ids.Contains); s.Focus.RemoveAll(ids.Contains); s.Group.RemoveAll(ids.Contains); lastMade.RemoveAll(ids.Contains); return $"Kept {want} rows of {Plural(c.Type)}."; }
            if (want == rows.Count) return $"It already has {want} rows of {Plural(c.Type)}.";
            var back = rows[0]; float step = rows[1][0].Position.Z - back[0].Position.Z; int made = 0;
            for (int k = 1; k <= want - rows.Count; k++) foreach (var o in back)
            {
                var own = s.Dependents(new[] { o.Id }); var n = Twin(o); n.Position.Z -= step * k; Forget(n); if (!Fits(n)) { s.Objects.Remove(n); continue; }
                made++; foreach (var d in own) { var t = Twin(d); t.Position.Z -= step * k; t.Relation = d.Relation; t.Distance = d.Distance; t.RefIds = d.RefIds.Select(i => i == o.Id ? n.Id : i).ToList(); t.SupportId = d.SupportId == o.Id ? n.Id : d.SupportId; if (!Fits(t)) s.Objects.Remove(t); }
            }
            return made > 0 ? $"Added {want - rows.Count} more row{(want - rows.Count == 1 ? "" : "s")} of {Plural(c.Type)}." : null;
        }

        /// <summary>The corner across from the one that was filled last.</summary>
        string CornerFor(Placement p, List<SceneObject> group)
        {
            if (p == null || p.Corner != "opposite") return p?.Corner ?? ""; float room = Solver.Room > 0 ? Solver.Room : s.Room;
            var taken = Enumerable.Reverse(s.History).Select(s.Find).Concat(Enumerable.Reverse(s.Objects)).FirstOrDefault(o => o != null && !group.Contains(o) && RelationChecker.Holds(o, RelationKind.Corner, new SceneObject[0], room));
            return taken == null ? "" : (taken.Position.X > 0 ? "left " : "right ") + (taken.Position.Z > 0 ? "front" : "back");
        }
    }
}
