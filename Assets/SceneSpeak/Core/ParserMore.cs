using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>The part of the grammar that joins ideas: lists of actions, paths, "for each", "do the same", matching sizes and corrections.</summary>
    public sealed partial class CommandParser
    {
        static Ref Them() => new Ref { Pronoun = true, Plural = true, Text = "them" };
        /// <summary>What "with ..." belongs to: the thing just mentioned, unless the sentence named it.</summary>
        Ref Subject(string type = null) => subject ?? new Ref { Pronoun = true, Text = "it", Type = type, Implied = true };
        static bool IsFence(string type) => type == "fence" || type == "wall" || type == "barrier";
        static bool IsTrail(string type) => !string.IsNullOrEmpty(type) && (Catalog.Get(type).Path || Catalog.Get(type).Road || type == "railway" || type == "bridge");

        // Words that are both a thing and an action: "slide the table left", "fence the garden in".
        static readonly Dictionary<string, string> Doing = new Dictionary<string, string> { { "slide", "move" }, { "swing", "move" }, { "fence", "fence" }, { "wall", "fence" }, { "mirror", "mirror" }, { "present", "add" } };
        static readonly HashSet<string> Combinable = new HashSet<string> { "move", "rotate", "color", "grow", "shrink", "double", "halve", "flip", "tip", "upright", "duplicate", "scale", "face", "add", "delete", "center" };

        /// <summary>Clause forms that span several ideas. False (nothing consumed) when the clause is an ordinary one.</summary>
        bool Wider()
        {
            if (Is(Tok.Noun) && Doing.TryGetValue(Cur.Text, out var act) && (At(1).Kind == Tok.Det || At(1).Kind == Tok.Pron || At(1).Kind == Tok.All || (Cur.Text == "fence" || Cur.Text == "wall") && !Done(2) && (At(1).Text == "in" || At(1).Text == "off" || At(1).Kind == Tok.Around))) { var word = Cur.Text; pos++; Run(act, word); return true; }
            // "for each house add a tree"
            if (Is(Tok.Word) && (Cur.Text == "for" || Cur.Text == "per") && (At(1).Kind == Tok.All || At(1).Kind == Tok.Noun) || (Is(Tok.Rel) || Is(Tok.Both)) && At(1).Kind == Tok.All && ScanFor(Tok.Verb))
            {
                var way = Cur; pos++; int k = 0; while (At(k).Kind != Tok.Noun && !Done(k)) k++;
                if (At(k).Kind != Tok.Noun) { pos--; return false; }
                var r = OneRef(false); r.All = true; Take(Tok.Conj); if (Done()) throw Bad("Say what to do for each of them.");
                int from = result.Commands.Count; subject = r; Clause(); subject = null;
                foreach (var c in result.Commands.Skip(from))
                {
                    if (c.Op == Op.Add && c.Name == null && (c.Place == null || c.Place.Kind == RelationKind.None))
                    {
                        var kind = way.Kind == Tok.Rel && Enum.TryParse<RelationKind>(way.Value, out var named) ? named : RelationKind.Near;
                        if (way.Kind == Tok.Both) { c.Name = "sides"; c.Place = new Placement { Kind = RelationKind.Along, Sides = 2, Refs = { r } }; }
                        else c.Place = new Placement { Kind = kind, Loose = kind == RelationKind.Near, Refs = { r } };
                    }
                    else { if (c.Place != null) for (int i = 0; i < c.Place.Refs.Count; i++) if (c.Place.Refs[i].Pronoun) c.Place.Refs[i] = r; for (int i = 0; i < c.Targets.Count; i++) if (c.Targets[i].Pronoun) c.Targets[i] = r; }
                }
                return true;
            }
            // "move and rotate the table ..."
            if (Is(Tok.Verb) && Combinable.Contains(Cur.Value))
            {
                var verbs = new List<Token> { Cur }; int k = 1;
                while (true)
                {
                    int j = k; while (At(j).Kind == Tok.Conj) j++;
                    if (j == k && verbs.Count > 1 || j == k && At(j).Kind != Tok.Verb) break;
                    if (At(j).Kind != Tok.Verb || !Combinable.Contains(At(j).Value) || At(j).Value == "add") break;
                    verbs.Add(At(j)); k = j + 1;
                }
                if (verbs.Count > 1) { pos += k; if (StartsNoun()) { Several(verbs); return true; } pos -= k; }
            }
            return false;
        }

        /// <summary>One set of objects, several actions. What follows the objects is shared out: a direction to "move", an angle to "rotate", a colour to "paint".</summary>
        void Several(List<Token> verbs)
        {
            var waiting = new List<string>(); List<Ref> refs;
            if (verbs[0].Value == "add")
            {
                verb = lastVerb = "add"; verbText = verbs[0].Text; int from = result.Commands.Count; Add(false, false); refs = new List<Ref> { It() }; verbs.RemoveAt(0);
                if (result.Commands.Count == from) return;
            }
            else { verb = verbs[0].Value; verbText = verbs[0].Text; refs = Refs(); if (Is(Tok.Rel) && Cur.Text != "over") { var f = RelationBeforeChange(); if (f != null) { f.Off = false; refs[refs.Count - 1].Filters.Add(f); } } }
            foreach (var v in verbs)
            {
                var it = refs; bool done = true;
                switch (v.Value)
                {
                    case "flip": EmitTip(it, Pose.UpsideDown, true); break;
                    case "tip": EmitTip(it, Pose.OnSide, false); break;
                    case "upright": EmitTip(it, Pose.Upright, false); break;
                    case "duplicate": Emit(new Command { Op = Op.Duplicate, Targets = it }); break;
                    case "center": Emit(new Command { Op = Op.Move, Targets = it, Place = new Placement { Kind = RelationKind.Center } }); break;
                    case "delete": Emit(new Command { Op = Op.Delete, Targets = it }); break;
                    case "grow": Resize(it, 1.3f); break;
                    case "shrink": Resize(it, 0.75f); break;
                    case "double": Resize(it, 2); break;
                    case "halve": Resize(it, 0.5f); break;
                    default: waiting.Add(v.Value); done = false; break;
                }
                if (done && refs.Count > 0 && !refs[0].Pronoun) refs = new List<Ref> { It() };
            }
            verb = verbText = "make"; bool piece = !Done();
            while (piece)
            {
                int from = result.Commands.Count;
                if ((Is(Tok.Dir) || Is(Tok.To) && At(1).Kind == Tok.Dir) && !waiting.Contains("move") && waiting.Contains("rotate") || Is(Tok.Spin) || Is(Tok.Num) && (Done(1) || At(1).Kind == Tok.Spin)) Rotate(refs, 90);
                else if (waiting.Contains("move") && (Is(Tok.Dir) || Is(Tok.To) || Is(Tok.By))) { verb = verbText = "move"; Move(refs); verb = verbText = "make"; }
                else Alter(refs);
                refs = new List<Ref> { It() };
                foreach (var c in result.Commands.Skip(from)) waiting.Remove(c.Op == Op.Move || c.Op == Op.MoveBy ? "move" : c.Op == Op.Rotate || c.Op == Op.Face ? "rotate" : c.Op == Op.Recolor ? "color" : c.Op == Op.Resize ? "scale" : "");
                piece = false;
                if (Is(Tok.Conj) && !Done(1) && At(1).Kind != Tok.Verb && (At(1).Kind == Tok.Num && At(2).Kind == Tok.Unit || At(1).Kind == Tok.Dir || At(1).Kind == Tok.To || At(1).Kind == Tok.By || At(1).Kind == Tok.Color && Done(2) || At(1).Kind == Tok.Compare || At(1).Kind == Tok.Face || At(1).Kind == Tok.Pose || At(1).Kind == Tok.Rel || At(1).Kind == Tok.Reverse)) { pos++; piece = true; }
                else if (!Done() && !Is(Tok.With) && !Is(Tok.Verb) && !Is(Tok.Stop) && !Is(Tok.Except)) piece = result.Commands.Count > from;
            }
            // "move and rotate that building and duplicate it on both sides ...": the next part says where, and it will face the road.
            bool placedNext = false; int save = pos; while (Take(Tok.Conj)) { }
            if (Is(Tok.Verb) && (Cur.Value == "duplicate" || Cur.Value == "put" || Cur.Value == "move")) for (int k = 1; !Done(k); k++) if (At(k).Kind == Tok.Both || At(k).Kind == Tok.Along || At(k).Kind == Tok.Rel || At(k).Kind == Tok.NotOn) placedNext = true;
            pos = save;
            if (placedNext && waiting.Count > 0 && refs.Count > 0 && !refs[0].Pronoun) carry = refs;
            if (waiting.Contains("color")) throw Bad("Say which colour, for example \"blue\".");
            if (waiting.Contains("rotate") && !placedNext) Emit(new Command { Op = Op.Rotate, Targets = refs, Amount = 90 });
            if (waiting.Contains("move") && !placedNext)
            {
                if (result.Commands.Count == 0) throw Bad("Say where to move it, for example \"next to the sofa\" or \"2 metres left\".");
                result.Notes.Add("You didn't say where to move it, so it stays where it is.");
            }
            lastVerb = "make";
        }

        /// <summary>Another object follows: after "and", or straight on as people say it ("a fridge a stove and a sink").</summary>
        bool More(bool with)
        {
            if (Is(Tok.Conj) && (StartsNoun(1) || At(1).Kind == Tok.Word && ScanNew()) && !(At(1).Kind == Tok.All && At(2).Kind == Tok.With) && !HasStatementAhead()) { pos++; return true; }
            if (Is(Tok.Conj) && At(1).Kind == Tok.Conj) return false;
            if ((Is(Tok.Det) && Cur.Value == "a" || Is(Tok.Num) && At(1).Kind != Tok.Unit) && ScanNew(0)) return true;
            return false;
        }

        // ---- paths ----

        /// <summary>"a walkway up to each building", "a path from A to B", "a road connecting them": handled as a connection instead of a placement.</summary>
        bool Trail(Command c)
        {
            if (c.Op != Op.Add || !IsTrail(c.Type)) return false;
            bool path = Catalog.Get(c.Type).Path; var place = c.Place; var p = new Command { Op = Op.Path, Name = "lead", Type = c.Type, Color = c.Color, Scale = c.Scale, With = c.With, Vague = c.Vague, Count = c.Count };
            if (Is(Tok.Link)) { pos++; p.Name = "link"; p.Targets = Done() ? new List<Ref> { Them() } : Refs(); while (Is(Tok.To) || Is(Tok.With)) { pos++; p.Targets.AddRange(Refs()); } Emit(p); return true; }
            if (Is(Tok.Lead) && Cur.Value == "through") { pos++; p.Name = "through"; p.Targets = Is(Tok.Room) ? new List<Ref>() : Refs(); Take(Tok.Room); Emit(p); return true; }
            if (Is(Tok.Rel) && Cur.Text == "from")
            {
                int save = pos; pos++; var a = OneRef(false);
                if (Is(Tok.To) || Is(Tok.Lead)) { pos++; p.FaceTarget = a; p.Targets = PathRefs(); Emit(p); return true; }
                pos = save;
            }
            if (path && Is(Tok.Rel) && Cur.Value == "Between")
            {
                pos++; p.Name = "link"; p.Targets = Refs(); Emit(p); return true;
            }
            if (Is(Tok.Lead) || path && Is(Tok.To) && StartsNoun(1))
            {
                pos++; p.Targets = PathRefs();
                if (Is(Tok.Rel) && Cur.Text == "from") { pos++; p.FaceTarget = OneRef(false); }
                Emit(p); return true;
            }
            var each = path ? ForEachPlace() : null;
            if (each != null) { p.Targets = each.Refs; Emit(p); return true; }
            // "a house with a path", "each with a driveway"
            if (path && c.With && place == null && (Done() || Is(Tok.With) || Is(Tok.Verb) || Is(Tok.Det))) { p.Targets.Add(Subject()); Emit(p); return true; }
            return false;
        }

        /// <summary>"to the road and a mailbox next to it": the mailbox is another object, not another destination.</summary>
        List<Ref> PathRefs()
        {
            var list = new List<Ref> { OneRef(false) };
            while (Is(Tok.Conj) && StartsNoun(1) && !HasStatementAhead() && !(list[0].Indefinite ? false : At(1).Kind == Tok.Det && At(1).Value == "a" || At(1).Kind == Tok.Num || At(1).Kind == Tok.Noun && At(1).Plural)) { pos++; list.Add(OneRef(false)); }
            return list;
        }

        /// <summary>"connect the house to the road with a walkway", "connect them", "link the shop and the church with a road"</summary>
        void Connect()
        {
            var p = new Command { Op = Op.Path, Name = "link", Type = "walkway" };
            if (Is(Tok.Room)) { pos++; p.Targets.Add(Them()); } else p.Targets = Refs();
            if (Is(Tok.Mutual)) pos++;
            while (Is(Tok.To) || Is(Tok.With) && !(At(1).Kind == Tok.Det && At(1).Value == "a" || At(1).Kind == Tok.Noun && At(1).Plural || At(1).Kind == Tok.Num || At(1).Kind == Tok.Color) || Is(Tok.Lead)) { pos++; if (Is(Tok.Mutual)) { pos++; break; } p.Targets.AddRange(Refs()); }
            if (Is(Tok.With) || Is(Tok.By)) { pos++; var c = NewObject(out _); if (!IsTrail(c.Type)) throw new Fail(ErrorKind.InvalidValue, $"I can connect things with a walkway or a road, not with a {c.Type}."); p.Type = c.Type; p.Color = c.Color; p.Scale = c.Scale; }
            Emit(p);
        }

        // ---- repetition ----

        /// <summary>"for each house", "per table", "for the desk"</summary>
        Placement ForEachPlace()
        {
            if (!(Is(Tok.Word) && (Cur.Text == "for" || Cur.Text == "per") && (StartsNoun(1) || At(1).Kind == Tok.Pron) && ScanFor(Tok.Noun, Tok.Pron, Tok.Generic))) return null;
            bool per = Cur.Text == "per"; pos++; var r = OneRef(false); r.All |= per || r.Plural && !r.Pronoun;
            return new Placement { Kind = RelationKind.Near, Loose = true, Refs = { r } };
        }

        /// <summary>"every 4 metres", "3 metres apart"</summary>
        bool Spacing()
        {
            int k = Is(Tok.All) ? 1 : 0;
            if (At(k).Kind != Tok.Num || At(k + 1).Kind != Tok.Unit || At(k + 1).Value != "m" && At(k + 1).Value != "cm") return false;
            bool apart = At(k + 2).Kind == Tok.Layout && At(k + 2).Text == "apart";
            if (k == 0 && !apart) return false;
            every = At(k).Number * (At(k + 1).Value == "cm" ? 0.01f : 1); pos += k + 2; if (apart) pos++;
            if (every < 0.2f || every > Catalog.RoomHalf) throw Value("That spacing doesn't fit in the scene.");
            return true;
        }

        static bool Special(string rel) => rel.StartsWith("Viewer") || rel == "Roof" || rel == "End" || rel == "Ends" || rel == "Corners" || rel == "Toward" || rel == "Door";

        Placement SpecialPlace(float distance)
        {
            var t = Cur; pos++;
            if (t.Value == "Toward") return new Placement { Kind = RelationKind.Center, How = "toward" };
            if (t.Value == "Roof") { var on = Is(Tok.Word) && Cur.Text == "of" && pos++ > 0 ? OneRef(false) : new Ref { Pronoun = true, Text = "the roof" }; return new Placement { Kind = RelationKind.On, How = "roof", Refs = { on } }; }
            if (t.Value == "Door") return new Placement { Kind = RelationKind.Near, How = "door", Corner = t.Text.StartsWith("doorleft") ? "left" : t.Text.StartsWith("doorright") ? "right" : t.Text.StartsWith("doorsides") ? "both" : "", Refs = { OneRef(false) } };
            if (t.Value == "Corners") { var at = new Placement { Kind = RelationKind.Near, How = "corners", Word = t.Text }; if (t.Text.EndsWith(" of") && !Done()) at.Refs.Add(OneRef(false)); return at; }
            if (t.Value == "Ends") { var of = Done() || Is(Tok.With) ? new Ref { Pronoun = true, Text = "it" } : OneRef(false); return new Placement { Kind = RelationKind.Near, How = "ends", Refs = { of } }; }
            if (t.Value == "End") { if (Done()) throw Bad($"\"{t.Text}\" what? For example \"{t.Text} the road\"."); return new Placement { Kind = RelationKind.Near, How = "end", Refs = { OneRef(false) } }; }
            var side = t.Value.Substring(7);
            return new Placement { Kind = side == "front" || side == "near" ? RelationKind.InFront : Side(side), How = "viewer " + side, Distance = distance };
        }

        /// <summary>"another one on the other side", "add a tree across the road"</summary>
        void Opposite(Command c)
        {
            pos++; c.Place = c.Place ?? new Placement(); c.Place.How = "opposite"; c.Place.Kind = RelationKind.None;
            if (!Done() && StartsNoun()) c.Place.Refs.Add(OneRef(false));
            Emit(c);
        }

        void Same()
        {
            if (raw.Contains("color") || raw.Contains("colour")) { SkipToEnd(); Emit(new Command { Op = Op.Same, Name = "color" }); return; }
            if (Done()) { Emit(new Command { Op = Op.Same, Targets = { It() } }); return; }
            Emit(new Command { Op = Op.Same, Targets = Refs() });
        }

        /// <summary>"no, I meant a desk", "I meant blue", "I meant the other chair", "I meant 5"</summary>
        void Meant()
        {
            var c = new Command { Op = Op.Meant };
            while (Take(Tok.To)) { }
            if (Is(Tok.Color) && Done(1)) { c.Color = Cur.Value; pos++; }
            else if (Is(Tok.Num) && Done(1)) { c.Count = (int)Cur.Number; c.Name = "count"; pos++; }
            else if (Is(Tok.Dir) && Done(1)) { c.Direction = Vector(Cur.Value); c.Name = "direction"; pos++; }
            else if (Is(Tok.Det) && Cur.Value != "a" || Is(Tok.Pron)) { c.Name = "target"; c.Targets = Refs(); }
            else if (StartsNoun()) { var n = NewObject(out _); c.Type = n.Type; c.Color = n.Color; c.Count = n.Count; c.Scale = n.Scale; c.Floors = n.Floors; c.Vague = n.Vague; c.Name = "type"; }
            else { Clause(); return; }
            Emit(c);
        }

        // ---- spacing, matching, fencing ----

        /// <summary>"spread them out", "move the trees apart": the direction word comes after the objects.</summary>
        bool SpreadsOut()
        {
            for (int k = 0; !Done(k); k++) if (At(k).Text == "apart" || At(k).Text == "spread out" || At(k).Text == "out" && verb != "move" || At(k).Text == "further apart") { return !(Is(Tok.Num) && At(1).Kind != Tok.Unit || Is(Tok.Det) && Cur.Value == "a"); } else if (At(k).Kind == Tok.Rel || At(k).Kind == Tok.Around || At(k).Kind == Tok.Along) return false;
            return false;
        }

        void Spread(bool closer) { var refs = Refs(); SpreadTail(refs, closer); }

        void SpreadTail(List<Ref> refs, bool closer)
        {
            var c = new Command { Op = Op.Spread, Targets = refs, Amount = closer ? 0.6f : 1.6f, Place = new Placement() };
            while (!Done() && !Is(Tok.Verb) && !Is(Tok.With))
            {
                if (Spacing() || Is(Tok.By) && At(1).Kind == Tok.Num && At(2).Kind == Tok.Unit && pos++ >= 0 && SpacingBare()) { c.Place.Every = every; every = -1; }
                else if (Is(Tok.Bit)) { c.Amount = closer ? 0.8f : Float(Cur.Value) > 1 ? 2.2f : 1.3f; pos++; }
                else if (Is(Tok.Gone) || Is(Tok.Layout) || Is(Tok.Dir) || Is(Tok.By)) pos++;
                else break;
            }
            Emit(c);
        }

        bool SpacingBare() { every = Cur.Number * (At(1).Value == "cm" ? 0.01f : 1); pos += 2; return true; }

        void FenceIn()
        {
            string type = verbText == "wall" ? "wall" : "fence"; if (Is(Tok.Rel) || Is(Tok.Around)) pos++;
            var r = Refs(); if (Is(Tok.Rel) && Cur.Text == "in" && Done(1)) pos++; while (Take(Tok.Gone)) { }
            var c = new Command { Op = Op.Add, Name = "fence", Type = type, Place = new Placement { Kind = RelationKind.Around, Refs = r } };
            if (Is(Tok.With) && !Done(1)) { pos++; var n = NewObject(out _); if (n.Type == "gate") { c.Toggle = true; if (Is(Tok.Dir) && (Cur.Value == "front" || Cur.Value == "back" || Cur.Value == "left" || Cur.Value == "right")) { c.Toggle = false; var side = Side(Cur.Value); pos++; Emit(c); Emit(new Command { Op = Op.Add, Type = "gate", With = true, Place = new Placement { Kind = side } }); return; } } else if (IsFence(n.Type) || n.Type == "bush") { c.Type = n.Type; c.Color = n.Color; } else throw Leftover(); }
            Emit(c);
        }

        void Walk(bool start)
        {
            // "walk the dog to the tree" moves it; "walk to the house" is about the person at the screen.
            if (verbText == "walk" || verbText == "fly" || verbText == "visit" || verbText == "tour")
            {
                if (start && StartsNoun() && verbText == "walk" && !Is(Tok.Scene)) { verb = verbText = "move"; Move(Refs()); return; }
                if (!start && StartsNoun()) { verb = verbText = "move"; Move(Refs()); return; }
            }
            Ref to = null; if (start && !Done()) { while (Is(Tok.To) || Is(Tok.Lead) || Is(Tok.Rel) || Is(Tok.Around) || Is(Tok.Det) && At(1).Kind == Tok.Rel) pos++; if (StartsNoun() && ScanFor(Tok.Noun)) to = OneRef(false); }
            SkipToEnd(); Emit(new Command { Op = Op.Walk, Name = start ? "start" : "stop", FaceTarget = to });
        }

        /// <summary>Changes that compare with something else: "as tall as the tower", "each bigger than the last", "the other way".</summary>
        bool AlterMore(List<Ref> refs)
        {
            if (Is(Tok.Reverse)) { pos++; Emit(new Command { Op = Op.Rotate, Targets = refs, Amount = 180 }); return true; }
            if (Is(Tok.Ladder)) { Emit(new Command { Op = Op.Match, Name = "ladder", Targets = refs, Amount = Float(Cur.Value) }); pos++; return true; }
            if (Is(Tok.As))
            {
                if (Cur.Value == "same") { pos++; if (Is(Tok.Mutual)) pos++; Emit(new Command { Op = Op.Match, Name = "same", Targets = refs }); return true; }
                float f = Float(Cur.Value); var how = Cur.Text; pos++; var to = OneRef(false); if (to.Type == null && !to.Pronoun) to.Type = refs[0].Type ?? lastType;
                Emit(new Command { Op = Op.Match, Name = how.Contains("tall") || how.Contains("high") || how.Contains("height") ? "height" : how.Contains("long") || how.Contains("length") ? "length" : "size", Targets = refs, FaceTarget = to, Amount = f }); return true;
            }
            if (Is(Tok.Num) && (At(1).Kind == Tok.As || At(1).Kind == Tok.Unit && At(1).Value == "x" && At(2).Kind == Tok.As))
            {
                float n = Cur.Number; pos += At(1).Kind == Tok.As ? 1 : 2; pos++; var to = OneRef(false); Emit(new Command { Op = Op.Match, Name = "size", Targets = refs, FaceTarget = to, Amount = n }); return true;
            }
            if (Is(Tok.Along) || Is(Tok.Both) || Is(Tok.Rel) && Special(Cur.Value)) { Move(refs); return true; }
            return false;
        }

        // ---- copying ----

        /// <summary>Where the copies go: "on both sides of the road", "to the left", "across the street", "in a circle", "along the road".</summary>
        void CopyTo(Command c)
        {
            while (true)
            {
                if (Is(Tok.Both)) { bool each = Cur.Text.Contains("each"); pos++; var mid = Done() || Is(Tok.With) ? null : OneRef(false); c.Name = "sides"; c.PerSide = each; c.Place = new Placement { Kind = RelationKind.Along, Sides = 2, Every = every }; if (mid != null) c.Place.Refs.Add(mid); }
                else if (Is(Tok.NotOn) && Cur.Value == "across") { pos++; c.Name = "across"; c.Place = new Placement { Kind = RelationKind.On }; if (!Done() && StartsNoun()) c.Place.Refs.Add(OneRef(false)); }
                else if (Is(Tok.Dir)) { c.Place = new Placement { Kind = Side(Cur.Value == "me" ? "front" : Cur.Value) }; pos++; if (c.Place.Kind == RelationKind.Above) throw new Fail(ErrorKind.ImpossiblePlacement, "Copies can't float. Try \"stack them\" instead."); }
                else if (Is(Tok.Num) && At(1).Kind == Tok.Unit && At(1).Value == "m" && At(2).Kind == Tok.Dir) { float d = Cur.Number; pos += 2; c.Place = new Placement { Kind = Side(Cur.Value == "me" ? "front" : Cur.Value), Distance = d }; pos++; }
                else if (Is(Tok.Num) && (Done(1) || At(1).Kind == Tok.Unit && At(1).Value == "x" || At(1).Kind == Tok.Along || At(1).Kind == Tok.Layout)) { c.Count = (int)Math.Max(1, Math.Min(SceneEngine.MaxPerCommand, Cur.Number)); pos++; Take(Tok.Unit); }
                else
                {
                    var p = PlacementOrNull(false); if (p == null) break;
                    c.Place = p;
                }
                if (every > 0 && c.Place != null) { c.Place.Every = every; }
            }
            if (every > 0 && c.Place == null) c.Place = new Placement { Layout = Layout.Row, Every = every };
            every = -1;
        }
    }
}
