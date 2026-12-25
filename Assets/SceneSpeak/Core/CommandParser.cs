using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Recursive-descent parser: utterance := clause (conjunction clause)*. Clauses may be commands ("flip the table"),
    /// statements ("the lamp should be blue"), fragments that continue the conversation ("bigger", "another one") or questions.
    /// An unknown verb is worked out from the rest of the sentence when that leaves one sensible meaning.
    /// </summary>
    public sealed partial class CommandParser
    {
        sealed class Fail : Exception { public ErrorKind Kind; public Fail(ErrorKind k, string m) : base(m) { Kind = k; } }

        List<Token> toks; int pos; ParseResult result; string lastVerb, verb = "", verbText = "", raw = "", lastType; Ref subject; float every; int rows;

        Token Cur => At(0);
        Token At(int k) => pos + k < toks.Count && pos + k >= 0 ? toks[pos + k] : new Token { Kind = Tok.End, Text = "", Value = "" };
        bool Is(Tok k) => Cur.Kind == k;
        bool Take(Tok k) { if (!Is(k)) return false; pos++; return true; }
        bool Done(int k = 0) => At(k).Kind == Tok.End || At(k).Kind == Tok.Conj || At(k).Kind == Tok.Stop;

        public ParseResult Parse(string text)
        {
            result = new ParseResult(); pos = 0; lastVerb = null; raw = (text ?? "").ToLowerInvariant(); lastType = null; subject = null; inner = false; carry = null; every = -1; rows = RowsIn(raw);
            toks = Lexicon.Tokenize(text ?? "", result.Notes);
            try
            {
                while (Take(Tok.Conj)) { }
                if (Is(Tok.End)) throw new Fail(ErrorKind.Empty, "Type or say a command, for example \"add a red chair next to the table\".");
                while (!Is(Tok.End))
                {
                    Clause();
                    // "make all the chairs red except chair 2"
                    var made = result.Commands.Count > 0 ? result.Commands[result.Commands.Count - 1] : null;
                    if (Is(Tok.Except) && made != null && made.Targets.Count > 0) Excepts(made.Targets[made.Targets.Count - 1]);
                    if (Is(Tok.Stop)) SkipReason();
                    if (Is(Tok.All) && At(1).Kind == Tok.With) { pos++; inner = true; } // "... each with a garden"
                    if (!Done() && !Is(Tok.With) && !Is(Tok.Verb)) SkipNoise();
                    if (Is(Tok.End)) break;
                    if (Is(Tok.With) || Is(Tok.Verb)) continue;
                    if (!Is(Tok.Conj)) throw Leftover();
                    while (Take(Tok.Conj)) { }
                }
            }
            catch (Fail f) { result.Error = f.Kind; result.Message = f.Message; result.Commands.Clear(); }
            return result;
        }

        /// <summary>"... so it's bigger", "... while keeping its name": the command is already complete, so the rest is only reported.</summary>
        void SkipReason()
        {
            var made = result.Commands.Count > 0 ? result.Commands[result.Commands.Count - 1] : null;
            int start = pos; while (!Is(Tok.End) && !(Is(Tok.Conj) && (At(1).Kind == Tok.Verb || At(1).Kind == Tok.Conj && At(2).Kind == Tok.Verb))) pos++;
            // "extend the road so it's a very long road": the reason says how much.
            var much = toks.Skip(start).Take(pos - start).Where(t => (t.Kind == Tok.Size || t.Kind == Tok.Compare) && AboutLength(t)).ToList();
            if (made != null && made.Op == Op.Resize && made.Name != null && much.Count > 0) { if (Float(much[0].Value) >= 1.8f) made.Name = "longest"; return; }
            result.Notes.Add($"Ignored \"{string.Join(" ", toks.Skip(start).Take(pos - start).Where(t => t.Text != "|").Select(t => t.Text))}\".");
        }

        /// <summary>Words after a complete command that carry no known meaning are ignored, and said to be.</summary>
        void SkipNoise()
        {
            int k = 0; bool unknown = false;
            while (!Done(k)) { var t = At(k).Kind; if (t == Tok.Word) unknown = true; else if (t != Tok.Det && t != Tok.Room && t != Tok.Scene && t != Tok.Generic && t != Tok.Bit && t != Tok.Pron && t != Tok.To && t != Tok.Be && !(t == Tok.Rel && At(k).Text.StartsWith("in"))) return; k++; }
            if (unknown) result.Notes.Add($"Ignored \"{string.Join(" ", toks.Skip(pos).Take(k).Select(t => t.Text))}\".");
            pos += k;
        }

        Fail Leftover() => new Fail(ErrorKind.NotUnderstood, $"I didn't understand \"{Rest()}\".");
        string Rest() => string.Join(" ", toks.Skip(pos).Take(6).Select(t => t.Text));
        Fail Bad(string m) => new Fail(ErrorKind.NotUnderstood, m);
        Fail Value(string m) => new Fail(ErrorKind.InvalidValue, m);
        bool inner; // "... each with a garden": about the things just added, not about what those were added to
        List<Ref> carry; // "move and rotate the house and duplicate it ...": what "it" is, although nothing has been done to it yet
        void Emit(Command c) { c.Inner = inner; inner = false; if (carry != null && c.Targets.Count == 1 && c.Targets[0].Pronoun && !c.Targets[0].OneOf) c.Targets = carry; carry = null; if (rows != 0 && c.Place != null && c.Place.Layout == Layout.Grid) c.Place.Rows = rows; if (c.Op == Op.Resize && (c.Name == null || c.Name == "length")) c.Tall = Height.IsMatch(raw) && !Width.IsMatch(raw); result.Commands.Add(c); }
        static readonly System.Text.RegularExpressions.Regex Height = new System.Text.RegularExpressions.Regex(@"\b(tall|taller|higher|lower|as high|height|shorter)\b"), Width = new System.Text.RegularExpressions.Regex(@"\b(big|bigger|huge|large|larger|small|smaller|wide|wider|size)\b");
        static Ref It() => new Ref { Pronoun = true, Plural = true, Text = "it" };

        // ---- clauses ----

        void Clause()
        {
            if (Is(Tok.Not)) throw Bad("I can't follow negative commands. Say what you want to happen instead.");
            int start = pos;
            if (Is(Tok.All) && At(1).Kind == Tok.With) { pos++; inner = true; }
            bool with = Take(Tok.With);
            if (LaneTalk()) return;
            if (Wider()) return;
            // "plant a tree", "park a car", "line of trees"
            if ((Is(Tok.Noun) && Cur.Text == "plant" || Is(Tok.Scene) && Cur.Text == "park") && (At(1).Kind == Tok.Det || At(1).Kind == Tok.Num || At(1).Kind == Tok.Pron || At(1).Kind == Tok.Layout)) { pos++; if (Is(Tok.Pron)) Run("put", "put"); else Run("add", "add"); return; }
            if (Is(Tok.Be) && (Cur.Text == "have" || Cur.Text == "need" || Cur.Text == "could use") && StartsNoun(1)) { pos++; Run("add", "have"); return; }
            if (Is(Tok.Verb)) { var v = Cur; pos++; if (Is(Tok.Not)) throw Bad("I can't follow negative commands."); Run(v.Value, v.Text); return; }
            if (with) { verb = "add"; lastVerb = "add"; Add(false, true); return; }
            if (Is(Tok.Ask)) { Ask(); return; }
            if (Is(Tok.Be) || Is(Tok.Word)) { Unusual(); return; }
            if (lastVerb == null || HasBe()) { if (Statement()) return; pos = start; }
            if (Fragment()) return;
            if (StartsNoun() || Is(Tok.Layout)) { Run(lastVerb ?? "add", lastVerb ?? "add"); return; }
            throw Bad($"I didn't understand \"{Rest()}\". Start with a verb such as add, move, flip or delete.");
        }

        bool HasBe() { for (int k = 0; !Done(k); k++) { if (At(k).Kind == Tok.Be) return true; if (At(k).Kind == Tok.Verb) return false; } return false; }

        /// <summary>"The lamp should be blue", "the sofa is too big", "the chairs belong around the table".</summary>
        bool Statement()
        {
            if (!HasBe() || !StartsNoun()) return false;
            int k = 0; while (At(k).Kind != Tok.Be) k++;
            var refs = Refs(false);
            if (!Is(Tok.Be)) return false;
            bool have = false; while (Is(Tok.Be) || Is(Tok.To)) { have = Cur.Value == "have"; pos++; }
            if (Is(Tok.Not)) throw Bad("I can't follow negative commands. Say what you want instead.");
            if (have && (Is(Tok.Det) && Cur.Value == "a" && !(At(1).Kind == Tok.Color && Done(2)) || Is(Tok.Num) && At(1).Kind != Tok.Floors || Is(Tok.Noun)))
            {   // "every house needs a tree", "the road should have lights on both sides"
                verb = verbText = lastVerb = "add"; if (refs.Count == 1) { subject = refs[0]; if (subject.Plural) subject.All = true; } Add(false, true); subject = null; return true;
            }
            verb = "make"; verbText = "make"; lastVerb = "make";
            Alter(refs); return true;
        }

        /// <summary>A few words about the thing just mentioned: "bigger", "blue", "a bit to the left", "upside down", "on the table", "another one".</summary>
        bool Fragment()
        {
            var k = Cur.Kind;
            if (k == Tok.Compare || k == Tok.Pose || k == Tok.Gone || k == Tok.Both || k == Tok.Face || k == Tok.Color && Done(1) || k == Tok.Size && Done(1) || k == Tok.As || k == Tok.Ladder || k == Tok.Reverse) { verb = verbText = "make"; Alter(new List<Ref> { It() }); return true; }
            if (k == Tok.Dir || k == Tok.Rel || k == Tok.Along || k == Tok.Around || k == Tok.By || k == Tok.Layout && !Cur.Value.StartsWith("=") || k == Tok.Num && At(1).Kind == Tok.Unit) { verb = verbText = "move"; Move(new List<Ref> { It() }); return true; }
            return false;
        }

        /// <summary>The clause starts with a word we don't know. Skip small talk, or infer the verb from what follows it.</summary>
        void Unusual()
        {
            int start = pos, k = 0;
            while (At(k).Kind == Tok.Word || At(k).Kind == Tok.Be || At(k).Kind == Tok.Bit) k++;
            if (At(k).Kind == Tok.Verb && k <= 4 && !Is(Tok.Be)) { pos += k; Clause(); return; }
            var word = Cur.Text;
            var original = Bad($"I didn't understand \"{Rest()}\". Start with a verb such as add, move, flip or delete.");
            if (Is(Tok.Be) || k > 2) throw original;
            pos += k;
            int notes = result.Notes.Count, commands = result.Commands.Count; string meant = null;
            try
            {
                bool creates = Is(Tok.Det) && Cur.Value == "a" || Is(Tok.Num);
                if (creates && ScanFor(Tok.Noun, Tok.Scene)) { meant = "add"; Run("add", "add"); }
                else if (StartsNoun())
                {
                    var refs = Refs(false); verb = verbText = "make";
                    if (Done()) throw original;
                    Alter(refs); meant = "change";
                }
                if (meant != null && Done()) { result.Notes.Insert(0, $"I took \"{word}\" to mean {meant}."); return; }
            }
            catch (Fail) { }
            pos = start; result.Notes.RemoveRange(notes, result.Notes.Count - notes); result.Commands.RemoveRange(commands, result.Commands.Count - commands);
            throw original;
        }

        bool ScanFor(params Tok[] kinds) { for (int k = 0; !Done(k); k++) if (kinds.Contains(At(k).Kind)) return true; return false; }

        void Run(string v, string text)
        {
            verb = lastVerb = v; verbText = text;
            if (v != "delete" && v != "save" && v != "load" && EndsGone()) { var gone = Refs(false); SkipToEnd(); Emit(new Command { Op = Op.Delete, Targets = gone }); return; }
            switch (v)
            {
                case "add": Add(false, false); break;
                case "put": if (text == "stand" && StartsNoun() && StandsUp()) { Tip(Pose.Upright, false); break; } Add(true, false); break;
                case "make": Make(); break;
                case "move": MoveOrAdd(); break;
                case "rotate": { var r = Refs(); if (OverEnd()) { pos++; EmitTip(r, Pose.UpsideDown, false); break; } Rotate(r, text.Contains("around") ? 180 : 90); break; }
                case "face": { var r = Refs(); if (Is(Tok.Be)) pos++; if (!Is(Tok.Face) && !Is(Tok.Rel) && !ToRef(false)) throw Leftover(); if (Is(Tok.Face)) Face(r); else { Take(Tok.To); if (Is(Tok.Rel)) pos++; Emit(new Command { Op = Op.Face, Targets = r, FaceTarget = OneRef(false) }); } break; }
                case "color": { var r = Refs(); Take(Tok.To); Recolor(r); break; }
                case "match": { var r = Refs(); Take(Tok.To); Take(Tok.With); Emit(new Command { Op = Op.Recolor, Targets = r, ColorFrom = OneRef(false) }); break; }
                case "scale": Scale(Refs()); break;
                case "grow": case "shrink": case "double": case "halve": Grow(v); break;
                case "delete": Delete(); break;
                case "keep": { var r = Refs(); Emit(new Command { Op = Op.Delete, Targets = { new Ref { All = true, Text = "everything else", Excepts = r } } }); break; }
                case "duplicate": Duplicate(1); break;
                case "flip": Tip(Pose.UpsideDown, true); break;
                case "tip": Tip(Pose.OnSide, false); break;
                case "upright": Tip(Pose.Upright, false); break;
                case "surround": Surround(); break;
                case "flank": Flank(false); break;
                case "line": if (ScanFor(Tok.With)) Flank(true); else Arrange(Layout.Row); break;
                case "connect": Connect(); break;
                case "mirror": Duplicate(1); break;
                case "same": Same(); break;
                case "meant": Meant(); break;
                case "spread": case "closer": Spread(v == "closer"); break;
                case "fence": FenceIn(); break;
                case "walk": case "stopwalk": Walk(v == "walk"); break;
                case "fill": case "decorate": Fill(v); break;
                case "stack": Arrange(Layout.Stack); break;
                case "scatter": if (text == "spread" && SpreadsOut()) Spread(false); else Arrange(Layout.Scatter); break;
                case "gather": Arrange(Layout.Grid); break;
                case "tidyup": Emit(new Command { Op = Op.Tidy, Targets = Done() || Is(Tok.Conj) ? new List<Ref>() : Refs() }); break;
                case "lineup": Arrange(Layout.Row); break;
                case "swap": Swap(); break;
                case "replace": Replace(); break;
                case "center": Emit(new Command { Op = Op.Move, Targets = Refs(), Place = new Placement { Kind = RelationKind.Center } }); break;
                case "give": Give(); break;
                case "repeat": Emit(new Command { Op = Op.Repeat, Count = Times() }); break;
                case "undo": while (!Done()) pos++; Emit(new Command { Op = Op.Undo }); break;
                case "redo": Emit(new Command { Op = Op.Redo }); break;
                case "clear":
                    // "clear the table" empties it; "clear the scene" is one phrase.
                    if (Is(Tok.Det) || Is(Tok.Noun)) { var on = OneRef(false); Emit(new Command { Op = Op.Delete, Targets = { new Ref { All = true, Text = "everything on it", Filters = { new Placement { Kind = RelationKind.On, Refs = { on } } } } } }); break; }
                    Take(Tok.Pron); Take(Tok.Room); Take(Tok.Gone); Emit(new Command { Op = Op.Clear }); break;
                case "help": Emit(new Command { Op = Op.Help }); break;
                case "save": case "load":
                    string name = "";
                    while (!Done()) { if (!(name == "" && (Is(Tok.Det) || Is(Tok.Room)))) name += (name == "" ? "" : " ") + Cur.Text; pos++; }
                    Emit(new Command { Op = v == "save" ? Op.Save : Op.Load, Name = name == "" ? "scene" : name }); break;
            }
        }

        void SkipToEnd() { while (!Done()) pos++; }
        int Times() { if (Is(Tok.Num) && (At(1).Kind == Tok.Unit || Done(1))) { int n = (int)Math.Max(1, Math.Min(20, Cur.Number)); pos++; Take(Tok.Unit); return n; } return 1; }

        /// <summary>"Throw the lamp away", "make the chair disappear", "get the lamp out of here".</summary>
        bool EndsGone()
        {
            if (!StartsNoun() || Is(Tok.Det) && Cur.Value == "a") return false;
            if (verb == "grow" || verb == "shrink" || verb == "double" || verb == "halve" || verb == "scale" || verb == "color" || verb == "scatter" || verb == "duplicate") return false; // "stretch the lamp out"
            int k = 0; while (!Done(k)) k++;
            var last = At(k - 1); if (k < 2) return false;
            if (last.Text == "out" && (verb == "edit" || verbText == "make" || verbText == "let" || verbText == "have")) return false; // "make it stand out"
            return last.Kind == Tok.Gone && last.Text != "to go" || last.Kind == Tok.Dir && last.Text == "away" && (verb == "put" || verbText == "take" || verbText == "send");
        }

        bool StandsUp() { int k = 0; while (!Done(k)) { if (At(k).Kind == Tok.Dir && At(k).Value == "up" || At(k).Kind == Tok.Pose && At(k).Value == "Upright") return true; k++; } return false; }

        /// <summary>"turn the table over": the word "over" with nothing after it.</summary>
        bool OverEnd() => (Is(Tok.Rel) && Cur.Text == "over" || Is(Tok.Conj) && false) && Done(1);

        bool StartsNoun(int k = 0)
        {
            var t = At(k).Kind;
            return t == Tok.Det || t == Tok.Num || t == Tok.Color || t == Tok.Size || t == Tok.Noun || t == Tok.All || t == Tok.Pron || t == Tok.Ordinal || t == Tok.Scene || t == Tok.Layout && At(k).Value.StartsWith("=") || t == Tok.Dir && At(k + 1).Kind == Tok.Noun;
        }

        void Ask()
        {
            var kind = Cur.Value; pos++;
            var c = new Command { Op = Op.Ask, Name = kind };
            if (kind == "what")
            {
                while (Is(Tok.Word) && (Cur.Text == "currently")) pos++;
                if (Is(Tok.Room) || Is(Tok.Rel) && At(1).Kind == Tok.Room || Is(Tok.Pron) && Cur.Value == "all" || Done()) { SkipToEnd(); Emit(c); return; }
                c.Place = Relation(false); if (c.Place == null) throw Leftover();
            }
            else if (Is(Tok.Generic)) { pos++; SkipToEnd(); }
            else { c.Targets.Add(OneRef(false)); c.Targets[0].Plural = c.Targets[0].Plural || kind == "count"; while (Is(Tok.Be) || Is(Tok.Verb) || Is(Tok.Pron)) pos++; }
            Emit(c);
        }

        // ---- add ----

        void Add(bool put, bool with)
        {
            // "I want the lamp to be blue", "I need the table bigger"
            if (!with && Is(Tok.Det) && Cur.Value == "the" && verbText != "add")
            {
                int save = pos; var refs = Refs();
                if (Is(Tok.To) && (At(1).Kind != Tok.Det || At(2).Kind == Tok.Color && Done(3)) && At(1).Kind != Tok.Pron || Is(Tok.Be) || Is(Tok.Color) || Is(Tok.Compare) || Is(Tok.Pose) || Is(Tok.Face) || OverEnd() || Is(Tok.Verb)) { while (Take(Tok.To) || Take(Tok.Be)) { } if (!Is(Tok.Verb) || verbText == "have" || verbText == "get") { verb = verbText = "make"; Alter(refs); return; } }
                pos = save; put = true;
            }
            every = -1;
            if (put && (Is(Tok.Pron) || Is(Tok.All) || NamesNumbered() || Is(Tok.Det) && Cur.Text == "the other")) { Move(Refs()); return; }
            if (Is(Tok.Num) && At(1).Kind == Tok.Copies || Is(Tok.Copies) || Is(Tok.Det) && At(1).Kind == Tok.Copies) { int n = Is(Tok.Num) ? (int)Cur.Number : 1; while (!Take(Tok.Copies)) pos++; Duplicate(n); return; }
            // "add 3 floors to the building"
            if ((Is(Tok.Num) || Is(Tok.Det) && Cur.Value == "a") && At(1).Kind == Tok.Floors && !(At(2).Kind == Tok.Noun)) { Floors(Is(Tok.Num) ? Cur.Number : 1, 2); return; }
            var pending = new List<Command>(); bool more = false;
            while (true)
            {
                every = -1; var c = NewObject(out bool the);
                c.MayMoveExisting = put && the; c.With = with; c.WithMore = more;
                if (Trail(c)) { if (More(with)) { more = with; continue; } return; }
                var layout = c.Place;
                c.Place = PlacementOrNull(true) ?? layout;
                if (layout != null && c.Place != layout && c.Place.Layout == Layout.None) c.Place.Layout = layout.Layout;
                if (Is(Tok.With) && At(1).Kind == Tok.Num && At(2).Kind == Tok.Floors) { c.Floors = FloorCount(At(1).Number); pos += 3; if (c.Place == null) c.Place = PlacementOrNull(true); }
                if (Is(Tok.Pose)) { c.Pose = (Pose)Enum.Parse(typeof(Pose), Cur.Value); pos++; }
                if (Is(Tok.Rel) && Cur.Text == "in" && At(1).Kind == Tok.Color) { pos++; c.Color = Cur.Value; pos++; }
                if (Is(Tok.Color) && Cur.Value == "*") { c.Color = "*"; pos++; }
                if (Is(Tok.Same)) { pos++; c.ColorFrom = OneRef(false); }
                if (Is(Tok.Ladder)) { c.Amount = Float(Cur.Value); pos++; }
                if (every > 0) { c.Place = c.Place ?? new Placement { Layout = Layout.Row }; c.Place.Every = every; }
                if (Is(Tok.Face) && Inwards(1) is int turn && turn != 0) { c.Inward = turn; pos += 2; }
                if (Is(Tok.Face)) { if (At(1).Kind == Tok.Mutual) { pos += 2; c.Inward = 2; } else { bool away = Cur.Value == "away"; pos++; if (Is(Tok.Dir)) { c.Direction = Vector(Cur.Value); pos++; } else c.FaceTarget = OneRef(false); c.Toggle = away; } }
                if (with && c.Place == null) c.Place = new Placement { Kind = RelationKind.Near, Loose = true, Refs = { Subject() } };
                // "put a lamp and a book on the table": the place applies to both.
                if (c.Place != null && c.Place.Refs.Count > 0 && !c.Place.Refs.Any(r => r.Pronoun || pending.Any(p => p.Type == r.Type)))
                    foreach (var p in pending) if (p.Place == null) p.Place = c.Place;
                if (Is(Tok.Both)) { Sides(c); pending.Add(c); }
                else if (Is(Tok.NotOn) && Cur.Value == "across") { Opposite(c); pending.Add(c); }
                else { if (c.Place != null && c.Place.Kind == RelationKind.Around && IsFence(c.Type)) c.Name = "fence"; pending.Add(c); Emit(c); }
                if (More(with)) { more = with; continue; }
                return;
            }
        }

        /// <summary>"add a chair and the table should be red": the second part is its own sentence.</summary>
        bool HasStatementAhead() { for (int k = 1; !Done(k); k++) if (At(k).Kind == Tok.Be) return true; return At(1).Kind == Tok.Pron || At(1).Kind == Tok.Color && Done(2); }
        bool ScanNew(int from = 1) { for (int k = from + (from == 0 ? 1 : 0); !Done(k); k++) { if (At(k).Kind == Tok.Noun) return true; if (At(k).Kind != Tok.Word && At(k).Kind != Tok.Color && At(k).Kind != Tok.Size) return false; } return false; }

        /// <summary>"lamps on both sides of the sofa": half on the left, half on the right.</summary>
        void Sides(Command c)
        {
            string how = Cur.Text; pos++; bool own = Is(Tok.All) && At(1).Kind == Tok.With; if (own) pos++; var before = result.Commands.LastOrDefault();
            var r = !(Done() || Is(Tok.With)) ? OneRef(false) : before?.Name == "sides" && before.Place.Refs.Count > 0 ? before.Place.Refs[0] : Subject(before?.Type);
            var side = new Command { Op = Op.Add, Name = "sides", Length = c.Length, Type = c.Type, Color = c.Color, Scale = c.Scale, Floors = c.Floors, Pose = c.Pose, With = c.With || r.Pronoun, Vague = c.Vague, Count = c.Count, PerSide = how.Contains("each side") || how.Contains("each end") || how.Contains("every side") || how.Contains("either side") && c.Count == 1, Place = new Placement { Kind = RelationKind.Along, Sides = 2, Every = every, Refs = { r } } };
            // "put the buildings on both sides of the road" means the ones that are there already.
            if (c.MayMoveExisting) Emit(new Command { Op = Op.Move, Name = "sides", Otherwise = new List<Command> { side }, Targets = { new Ref { Type = c.Type, Color = c.Color, Definite = true, Plural = c.Vague, Text = "the " + c.Type } }, Place = new Placement { Kind = RelationKind.Around, Refs = { r } } });
            else Emit(side);
            inner = own;
        }

        /// <summary>"put chair 2 ..." can only mean an existing object.</summary>
        bool NamesNumbered()
        {
            int k = 0;
            while (At(k).Kind == Tok.Det || At(k).Kind == Tok.Color || At(k).Kind == Tok.Size || At(k).Kind == Tok.Ordinal) { if (At(k).Kind == Tok.Ordinal) return true; k++; }
            return At(k).Kind == Tok.Noun && At(k + 1).Kind == Tok.Num && At(k + 2).Kind != Tok.Unit;
        }

        int FloorCount(float n)
        {
            if (n < 1 || n > ObjectType.MaxFloors) throw Value($"A building can have 1 to {ObjectType.MaxFloors} floors.");
            return (int)n;
        }

        Command NewObject(out bool the)
        {
            var c = new Command { Op = Op.Add }; the = false;
            bool counted = false, plural = false, same = false; string unknown = null; Layout layout = Layout.None;
            int start = pos, lines = 0; Token size = default;
            // Speech hears "two chairs" as "to chairs" and "four" as "for".
            if (Is(Tok.To) && (At(1).Kind == Tok.Noun && At(1).Plural || At(1).Kind == Tok.Color)) { pos++; c.Count = 2; counted = true; }
            if (Is(Tok.Word) && Cur.Text == "for" && At(1).Plural) { pos++; c.Count = 4; counted = true; }
            while (true)
            {
                var t = Cur;
                if (t.Kind == Tok.Det) { the |= t.Value == "the"; same |= t.Text == "another" || t.Text.Contains("more") || t.Text.Contains("extra") || t.Text.StartsWith("the same"); pos++; }
                else if (t.Kind == Tok.Num && At(1).Kind == Tok.Floors) { c.Floors = FloorCount(t.Number); pos += 2; }
                else if (t.Kind == Tok.Num && At(1).Kind == Tok.Word && (At(1).Text == "th" || At(1).Text == "stor")) pos += 2;
                else if (t.Kind == Tok.Num && At(1).Kind == Tok.Lanes && At(1).Value == "car") { c.Lanes = LaneCount(t.Number); pos += 2; }
                else if (t.Kind == Tok.Lanes && t.Value == "bike") { c.Bikes = true; pos++; }
                else if (t.Kind == Tok.Num && (At(1).Text == "rows of" || At(1).Text == "columns of")) { if (t.Number < 1 || t.Number > 20) throw Value("Use 1 to 20 rows."); rows = (int)t.Number * (At(1).Text == "rows of" ? 1 : -1); layout = Layout.Grid; c.Count = 4; lines = (int)t.Number; pos += 2; }
                else if (t.Kind == Tok.Num)
                {
                    if (t.Text == "one" && (same || unknown == null && c.Color != null) && Done(1)) { pos++; same = true; break; } // "another one", "a red one"
                    if (t.Number < 1 || t.Number != Math.Floor(t.Number)) throw Value($"I can't add {t.Text} objects. Use a whole number from 1 to {SceneEngine.MaxPerCommand}.");
                    if (t.Number > SceneEngine.MaxPerCommand) throw Value($"{t.Text} is too many at once. The limit is {SceneEngine.MaxPerCommand}.");
                    c.Count = (int)t.Number; counted = true; pos++;
                }
                else if (t.Kind == Tok.Size) { c.Scale = Float(t.Value); size = t; pos++; }
                else if (t.Kind == Tok.Color) { c.Color = t.Value; pos++; }
                else if (t.Kind == Tok.Pose) { c.Pose = (Pose)Enum.Parse(typeof(Pose), t.Value); pos++; }
                else if (t.Kind == Tok.Layout && t.Value.StartsWith("=")) { layout = (Layout)Enum.Parse(typeof(Layout), t.Value.Substring(1)); if (!counted) c.Count = 5; counted = true; pos++; }
                else if (t.Kind == Tok.Around && t.Text == "round" && (At(1).Kind == Tok.Noun || At(1).Kind == Tok.Color)) pos++; // "a round table"
                else if (t.Kind == Tok.Conj && t.Text == "|" && pos > start && unknown == null && (c.Scale != 1 || c.Color != null) && (At(1).Kind == Tok.Color || At(1).Kind == Tok.Size) && !Done(2)) pos++; // "a big, red chair"
                else if (t.Kind == Tok.Word && (t.Text == "for" || t.Text == "of" || t.Text == "if" || t.Text == "as" || t.Text == "per")) throw Leftover();
                else if (t.Kind == Tok.Word) { if (unknown != null) result.Notes.Add($"Ignored \"{unknown}\"."); unknown = t.Text; pos++; }
                else if (t.Kind == Tok.Scene && At(1).Kind == Tok.Noun) pos++; // "an office chair"
                else if (t.Kind == Tok.Scene) { c.Op = Op.AddScene; c.Name = t.Value; if (!counted) c.Count = 1; pos++; return c; }
                else if (t.Kind == Tok.Noun && At(1).Kind == Tok.Scene && (At(1).Value == "city" || At(1).Value == "town" || At(1).Value == "neighborhood") && (counted || c.Scale != 1) && Catalog.Get(t.Value).Group == "Buildings")
                {   // "a 100 building city"
                    c.Op = Op.AddScene; c.Type = lastType = t.Value; c.Called = Lexicon.NameOf(t); if (t.Text.StartsWith("skyscraper") && c.Floors == 0) c.Floors = 18; c.Name = At(1).Value; pos += 2; return c;
                }
                else if (t.Kind == Tok.Noun)
                {
                    while (At(1).Kind == Tok.Noun) pos++; // "car seat": the last noun names the object
                    c.Type = lastType = Cur.Value; c.Called = Lexicon.NameOf(Cur); plural = Cur.Plural; if (Cur.Text.StartsWith("main ")) c.Length = 2; if (Cur.Text.StartsWith("driveway") || Cur.Text.StartsWith("drive way")) c.Scale = 1.7f; if (Cur.Text.StartsWith("skyscraper") && c.Floors == 0) c.Floors = 18; pos++;
                    if (unknown != null) result.Notes.Add($"Ignored \"{unknown}\".");
                    while (Is(Tok.Color) || Is(Tok.Size)) { if (Is(Tok.Color)) c.Color = Cur.Value; else c.Scale = Float(Cur.Value); pos++; }
                    if ((Is(Tok.With) || Is(Tok.Word) && Cur.Text == "of" || Is(Tok.Rel)) && (At(1).Kind == Tok.Floors || At(1).Kind == Tok.Num && At(2).Kind == Tok.Floors)) pos++;
                    if (Is(Tok.Floors) && Cur.Value == "*") { c.Floors = -1; pos++; }
                    WithLanes(c);
                    if (Is(Tok.Num) && At(1).Kind == Tok.Floors) { c.Floors = FloorCount(Cur.Number); pos += 2; while (Is(Tok.Size) || Is(Tok.Dir) && Cur.Value == "up") pos++; }
                    break;
                }
                else break;
            }
            // "a road 40 meters long"
            if (c.Type != null && Is(Tok.Num) && At(1).Kind == Tok.Unit && (At(1).Value == "m" || At(1).Value == "cm") && AboutLength(At(2)) && Catalog.Get(c.Type).Stretches) { float m = Metres(); pos++; c.Length = Math.Max(1, Math.Min(m, 2 * Catalog.RoomHalf)) / Catalog.Get(c.Type).Size.X; if (m > 2 * Catalog.RoomHalf) result.Notes.Add($"The scene is {2 * Catalog.RoomHalf:0} metres wide, so that is how long it is."); size = default; }
            if (c.Type != null && c.Lanes == 0 && Catalog.Get(c.Type).Road && size.Text != null && size.Text.Contains("wide")) { c.Scale = 1; c.Lanes = 4; }
            if (c.Type != null && c.Lanes == 0 && c.Type == "street" && toks[pos - 1].Text != null && (toks[pos - 1].Text.StartsWith("highway") || toks[pos - 1].Text.StartsWith("motorway") || toks[pos - 1].Text.StartsWith("freeway"))) c.Lanes = 4;
            if (c.Type != null && size.Text != null && AboutLength(size) && Catalog.Get(c.Type).Stretches) { c.Scale = 1; c.Length = Float(size.Value) >= 1.8f ? 3 : Float(size.Value) > 1 ? 2 : 0.6f; }
            if (c.Type == null && same && unknown == null) c.Type = lastType ?? ""; // the kind of thing just mentioned
            if (c.Type == null)
            {
                if (unknown != null) throw Unknown(unknown);
                throw Bad(pos == start && !Is(Tok.End) ? $"I didn't understand \"{Rest()}\"." : "Say which object to add, for example \"a chair\".");
            }
            if (c.Floors > 0 && !(c.Type != "" && Catalog.Get(c.Type).HasFloors)) c.Type = c.Type == "house" ? "building" : throw Value($"Only buildings have floors, not a {c.Type}.");
            if (lines > 0) { c.Count *= lines; counted = true; if (c.Count > SceneEngine.MaxPerCommand) throw Value($"{c.Count} is too many at once. The limit is {SceneEngine.MaxPerCommand}."); }
            if (plural && !counted) { c.Count = 3; c.Vague = true; }
            if (layout != Layout.None) c.Place = new Placement { Layout = layout };
            return c;
        }

        Fail Unknown(string word)
        {
            result.Word = word; var kin = Kin.Offer(word); if (kin != null) return new Fail(ErrorKind.UnknownObject, kin);
            var s = Lexicon.Suggest(word);
            return new Fail(ErrorKind.UnknownObject, $"I don't have an object called \"{word}\"." + (s != null ? $" Did you mean {s}?" : " Say \"help\" for the list."));
        }

        // ---- placement ----

        Placement PlacementOrNull(bool adding)
        {
            Placement p = null;
            while (true)
            {
                if (Spacing()) { if (p == null && Done()) return null; continue; }
                if (Is(Tok.Layout) && !Cur.Value.StartsWith("=")) { p = p ?? new Placement(); p.Layout = (Layout)Enum.Parse(typeof(Layout), Cur.Value); pos++; continue; }
                if (p == null || p.Kind == RelationKind.None)
                {
                    var r = Relation() ?? (ToRef(true) ? ToPlace() : null) ?? ForEachPlace();
                    if (r != null) { r.Layout = p?.Layout ?? Layout.None; p = r; continue; }
                    if (adding && Is(Tok.Dir) && At(1).Kind != Tok.Noun)
                    {
                        var kind = Side(Cur.Value);
                        if (kind == RelationKind.Above) throw new Fail(ErrorKind.ImpossiblePlacement, "Objects can't float. Try placing it on something.");
                        pos++; p = new Placement { Kind = kind, Layout = p?.Layout ?? Layout.None }; continue;
                    }
                }
                return p;
            }
        }

        /// <summary>"to the table", "to it": a destination without a relationship.</summary>
        bool ToRef(bool strict) => Is(Tok.To) && (At(1).Kind == Tok.Det && At(1).Value == "the" || At(1).Kind == Tok.Pron || !strict && StartsNoun(1));
        Placement ToPlace() { pos++; return new Placement { Kind = RelationKind.Near, Loose = true, Refs = { OneRef(false) } }; }

        static RelationKind Side(string dir) => dir == "me" ? RelationKind.InFront : dir == "left" ? RelationKind.LeftOf : dir == "right" ? RelationKind.RightOf : dir == "front" ? RelationKind.InFront : dir == "back" ? RelationKind.Behind : RelationKind.Above;

        /// <summary>[distance] relation reference; null (nothing consumed) when no relation starts here.</summary>
        Placement Relation(bool allowFilter = true)
        {
            int save = pos;
            float distance = -1;
            Take(Tok.To);
            if (Is(Tok.Num) && At(1).Kind == Tok.Unit && (At(1).Value == "m" || At(1).Value == "cm"))
            {
                distance = Cur.Number * (At(1).Value == "cm" ? 0.01f : 1); pos += 2;
            }
            if (Is(Tok.Along)) { var one = Cur.Text.Contains("one side"); pos++; if (Done()) throw Bad("Along what? For example \"along the road\"."); return new Placement { Kind = RelationKind.Along, Distance = distance, Sides = one ? 1 : 0, Refs = { OneRef(false) } }; }
            if (Is(Tok.Rel) && Special(Cur.Value)) return SpecialPlace(distance);
            bool by = Is(Tok.By) && At(1).Kind != Tok.Num;
            bool turnAround = Is(Tok.Around) && Done(1); // "turn it around"
            if ((!Is(Tok.Rel) && !Is(Tok.Around) && !by) || turnAround || OverEnd() || Is(Tok.Rel) && Cur.Text.StartsWith("in") && Cur.Text.Length < 7 && At(1).Kind == Tok.Color && Done(2)) { pos = save; return null; }
            var word = Cur;
            // "in the living room", "around the room"
            if ((Is(Tok.Rel) || Is(Tok.Around)) && (At(1).Kind == Tok.Room || At(1).Kind == Tok.Det && At(1).Value == "the" && At(2).Kind == Tok.Scene && At(3).Kind != Tok.Noun))
            {
                if (At(1).Kind == Tok.Det && (Is(Tok.Around) || Enum.TryParse<RelationKind>(Cur.Value, out _))) { var at = Is(Tok.Around) ? RelationKind.Around : (RelationKind)Enum.Parse(typeof(RelationKind), Cur.Value); var scene = At(2).Value; var said = Cur.Text; pos += 3; if (at != RelationKind.Between && at != RelationKind.Above && at != RelationKind.Under) return new Placement { Kind = at, How = "scene " + scene, Word = said, Distance = distance }; pos -= 3; }
                bool all = Is(Tok.Around); pos += At(1).Kind == Tok.Room ? 2 : 3;
                return all ? new Placement { Layout = Layout.Scatter } : new Placement { Kind = RelationKind.Floor };
            }
            if (Is(Tok.Rel) && Cur.Value == "Off")
            {
                pos++; if (Done()) return new Placement { Kind = RelationKind.Floor };
                return new Placement { Kind = RelationKind.On, Off = true, Refs = { OneRef(false) } };
            }
            var kind = by ? RelationKind.Near : Is(Tok.Around) ? RelationKind.Around : (RelationKind)Enum.Parse(typeof(RelationKind), Cur.Value);
            pos++;
            if (distance < 0 && word.Text == "away from") distance = 3;
            if (distance > Catalog.RoomHalf * 2) throw Value("That distance is larger than the room.");
            var p = new Placement { Kind = kind, Word = word.Text, Distance = kind == RelationKind.On || kind == RelationKind.Under || kind == RelationKind.Between ? -1 : distance };
            if (kind == RelationKind.Corner)
            {
                var w = word.Text; p.Corner = w.Contains("opposite") ? "opposite" : (w.Contains("left") ? "left " : w.Contains("right") ? "right " : "") + (w.Contains("back") || w.Contains("top") || w.Contains("far") || w.Contains("rear") || w.Contains("upper") ? "back" : w.Contains("front") || w.Contains("bottom") || w.Contains("near") || w.Contains("lower") ? "front" : "");
            }
            if (kind == RelationKind.Center || kind == RelationKind.Floor || kind == RelationKind.Corner || kind == RelationKind.Wall) return p;
            if (Done()) throw Bad($"\"{word.Text}\" what? Name the object, for example \"{word.Text} the table\".");
            if (kind == RelationKind.Between)
            {
                var a = OneRef(false); p.Refs.Add(a);
                if (Is(Tok.Conj) && StartsNoun(1)) { pos++; p.Refs.Add(OneRef(false)); }
                else if (!a.Plural && !a.Pronoun && !a.All) throw Bad("\"Between\" needs two objects, for example \"between the sofa and the table\".");
            }
            else p.Refs.Add(OneRef(allowFilter));
            return p;
        }

        // ---- references ----

        List<Ref> Refs(bool filters = false)
        {
            var list = new List<Ref> { OneRef(false) };
            while (Is(Tok.Conj) && StartsNoun(1) && !HasStatementAhead()) { pos++; list.Add(OneRef(false)); }
            return list;
        }

        static readonly HashSet<string> Described = new HashSet<string> { "scale", "grow", "shrink", "double", "halve", "color", "rotate", "face", "replace", "swap" };

        Ref OneRef(bool allowFilter)
        {
            var r = new Ref(); int start = pos; string unknown = null; bool named = false;
            if (Is(Tok.Pron))
            {
                r.Pronoun = Cur.Value != "all"; r.All = Cur.Value == "all"; if (Cur.Text == "both of them" || Cur.Text == "all of them") r.All = true; r.Plural = Cur.Value != "it"; r.OneOf = Cur.Value == "one"; r.Text = Cur.Text; pos++;
                if (r.OneOf) r.Plural = false; if (r.Text.StartsWith("each") || r.Text.StartsWith("every")) r.All = r.Pronoun;
                if (r.All && Is(Tok.Rel) && Cur.Value != "Floor" && (verb == "delete" || allowFilter || verb == "make" || verb == "color")) { var f = Relation(false); if (f != null) { f.Off = false; r.Filters.Add(f); } }
                Excepts(r); return r;
            }
            // "that" or "this" on its own
            if (Is(Tok.Det) && (Cur.Text == "that" || Cur.Text == "this") && !StartsNoun(1) && At(1).Kind != Tok.Word && At(1).Kind != Tok.Generic) { r.Pronoun = true; r.Text = Cur.Text; pos++; return r; }
            while (!named)
            {
                var t = Cur;
                if (t.Kind == Tok.Det) { r.Definite |= t.Value != "a"; r.Indefinite |= t.Value == "a" && t.Text != "of the" && t.Text != "any"; r.Other |= t.Value == "other"; pos++; if (t.Text == "the others") { r.Plural = named = true; } }
                else if (t.Kind == Tok.All) { r.All = true; r.Each |= t.Text == "each" || t.Text == "every"; if (t.Value == "2") r.Step = 2; pos++; }
                else if (t.Kind == Tok.Ordinal && At(1).Kind == Tok.Num && At(1).Number >= 2 && At(1).Number <= 20 && At(1).Text != "one" && (Float(t.Value) == 1 || Float(t.Value) == -1)) { r.First = (int)(Float(t.Value) * At(1).Number); r.Plural = true; pos += 2; if (!(Is(Tok.Noun) || Is(Tok.Color) || Is(Tok.Size) || Is(Tok.Generic))) { r.Type = lastType; named = true; } }
                else if (t.Kind == Tok.Ordinal) { r.Ordinal = (int)Float(t.Value); pos++; if (r.Ordinal > 0 && (Done() || Is(Tok.Conj)) && !(Is(Tok.Conj) && At(1).Kind == Tok.Ordinal)) { r.Type = lastType; named = true; } }
                else if (t.Kind == Tok.Color && t.Value != "*") { r.Color = t.Value; pos++; }
                else if (t.Kind == Tok.Size) { r.SizeWord = Float(t.Value) > 1 ? "big" : "small"; r.Most |= t.Text.EndsWith("est"); pos++; }
                else if (t.Kind == Tok.Compare && Float(t.Value) != 0 && (At(1).Kind == Tok.Noun || At(1).Kind == Tok.Num)) { r.SizeWord = Float(t.Value) > 1 ? "big" : "small"; r.Most = t.Text.EndsWith("est"); pos++; } // "the bigger table"
                else if (t.Kind == Tok.Dir && (At(1).Kind == Tok.Noun || At(1).Kind == Tok.Num && At(1).Text == "one")) { r.Side = t.Value; pos++; } // "the left chair"
                else if (t.Kind == Tok.Pose && (At(1).Kind == Tok.Noun || At(1).Kind == Tok.Num)) pos++;
                else if (t.Kind == Tok.Around && t.Text == "round" && At(1).Kind == Tok.Noun) pos++;
                else if (t.Kind == Tok.Scene && At(1).Kind == Tok.Noun) pos++;
                else if (t.Kind == Tok.Num && t.Text == "one" && pos > start) { named = true; if (r.Type == null && (r.Ordinal != 0 || r.SizeWord != null || r.Color != null || r.Side != null)) r.Type = lastType; pos++; }
                else if (t.Kind == Tok.Num && At(1).Kind == Tok.Floors && At(2).Kind == Tok.Noun) pos += 2;
                else if (t.Kind == Tok.Num) { r.Count = (int)t.Number; r.Indefinite |= !r.Definite; pos++; }
                else if (t.Kind == Tok.Word && (t.Text == "middle" || t.Text == "central" || t.Text == "centre" || t.Text == "center") && (At(1).Kind == Tok.Noun || At(1).Kind == Tok.Num && At(1).Text == "one")) { r.Ordinal = 99; pos++; }
                else if (t.Kind == Tok.Generic) { if (t.Value != "") r.Family = t.Value; r.Plural = t.Text.EndsWith("s") || t.Text == "furniture"; if (r.Type == null && t.Text.EndsWith("ones")) r.Type = lastType; named = true; pos++; }
                else if (t.Kind == Tok.Word) { if (unknown != null) result.Notes.Add($"Ignored \"{unknown}\"."); unknown = t.Text; pos++; }
                else if (t.Kind == Tok.Noun)
                {
                    while (At(1).Kind == Tok.Noun) pos++;
                    r.Type = lastType = Cur.Value; r.Called = Lexicon.NameOf(Cur); r.Plural = Cur.Plural; named = true; if (Cur.Text.StartsWith("main ")) r.SizeWord = "big"; else if (Cur.Text.StartsWith("side ")) r.SizeWord = "small"; pos++;
                    if (Is(Tok.Num) && Cur.Number >= 1 && Cur.Number <= 4000 && Cur.Number == Math.Floor(Cur.Number) && !Cur.Text.Contains("turn") && !Cur.Text.Contains("around") && !Cur.Text.Contains("circle") && Cur.Text != "twice" && Cur.Text != "thrice" && Cur.Text != "two times" && At(1).Kind != Tok.Unit && At(1).Kind != Tok.Floors) { r.Number = (int)Cur.Number; pos++; }
                }
                else break;
            }
            if (!named)
            {
                if (unknown != null) throw Unknown(unknown);
                if (r.Ordinal == -1 || (r.Color != null && !r.All && pos > start + 1) || r.Other) named = true;
                else throw Bad(Is(Tok.End) ? "Say which object you mean, for example \"the red chair\"." : $"I didn't understand \"{Rest()}\".");
            }
            else if (unknown != null) result.Notes.Add($"Ignored \"{unknown}\".");
            if (r.Count > 1) r.Plural = true;
            // "delete the chair on the left"; with "move", only when a destination follows.
            if (Is(Tok.Dir) && r.Side == null && (Cur.Text.StartsWith("on the") || Cur.Text.StartsWith("at the") || Cur.Text.StartsWith("in the")) && (verb != "move" && verb != "put" || !Done(1))) { r.Side = Cur.Value; pos++; }
            r.Text = string.Join(" ", toks.Skip(start).Take(pos - start).Select(t => t.Text));
            if (allowFilter && !r.Pronoun) { var f = Relation(); if (f != null) r.Filters.Add(f); }
            // "make the lamp on the table bigger", "replace the lamp on the table with a vase"
            else if (!r.Pronoun && r.Type != null && Described.Contains(verb) && Is(Tok.Rel) && (At(1).Kind == Tok.Det && At(1).Value != "a") && At(2).Kind != Tok.Dir && StartsNoun(1)) { int was = pos; var f = Relation(); if (f != null && f.Refs.Count > 0) { f.Off = false; r.Filters.Add(f); } else pos = was; }
            if (r.All || r.Plural) Excepts(r);
            return r;
        }

        void Excepts(Ref r)
        {
            if (!Is(Tok.Except)) return;
            pos++; r.All = true; r.Excepts.Add(OneRef(false));
            while (Is(Tok.Conj) && StartsNoun(1)) { pos++; r.Excepts.Add(OneRef(false)); }
        }

        // ---- editing ----

        void Delete()
        {
            // "remove 2 floors from the building"
            if ((Is(Tok.Num) || Is(Tok.Det)) && At(1).Kind == Tok.Floors) { Floors(Is(Tok.Num) ? -Cur.Number : -1, 2); return; }
            if (Is(Tok.Room)) { pos++; Take(Tok.Gone); Emit(new Command { Op = Op.Clear }); return; }
            var refs = Refs();
            var f = Relation();
            if (f != null && f.Kind != RelationKind.Floor) { f.Off = false; refs[refs.Count - 1].Filters.Add(f); }
            while (Take(Tok.Gone)) { }
            if (Is(Tok.Dir) && Cur.Text == "away") pos++;
            Emit(new Command { Op = Op.Delete, Targets = refs });
        }

        /// <summary>"add 3 floors to the building", "make it 20 floors".</summary>
        void Floors(float change, int skip)
        {
            pos += skip; Ref r = It();
            if (Is(Tok.To) || Is(Tok.Rel)) { pos++; r = OneRef(false); }
            Emit(new Command { Op = Op.Floors, Targets = { r }, Amount = change, Toggle = true });
        }

        void MoveOrAdd()
        {
            // "bring a chair to the table" asks for a new one.
            if ((Is(Tok.Det) && Cur.Value == "a") && (verbText == "bring" || verbText == "send" || verbText == "roll" || verbText == "drive" || verbText == "walk" || verbText == "grab" || verbText == "take")) { Add(false, false); return; }
            Move(Refs());
        }

        void Move(List<Ref> refs)
        {
            var phrases = new List<Placement>(); Command by = null; Layout layout = Layout.None;
            // "move the building and make it red": the second verb says what to do.
            if (Is(Tok.Conj) && At(1).Kind == Tok.Verb && At(2).Kind == Tok.Pron && At(2).Value != "all") { pos++; var v = Cur; pos += 2; verb = lastVerb = v.Value; verbText = v.Text; if (v.Value == "make") Alter(refs); else Move(refs); return; }
            if (Is(Tok.NotOn))
            {
                bool across = Cur.Value == "across"; pos++; var off = new Placement { Kind = RelationKind.On, Refs = { OneRef(false) } };
                while (Is(Tok.Conj) && StartsNoun(1) || Is(Tok.Word) && Cur.Text == "or" && StartsNoun(1)) { pos++; off.Refs.Add(OneRef(false)); }
                Emit(new Command { Op = Op.Move, Name = across ? "across" : "off", Targets = refs, Place = off }); return;
            }
            if (Is(Tok.Mutual)) throw Leftover();
            // "put it back to red", "bring it back to normal"
            if (Is(Tok.To) && (At(1).Kind == Tok.Color || At(1).Kind == Tok.Compare || At(1).Kind == Tok.Pose || At(1).Kind == Tok.Size) && Done(2)) { verb = verbText = "make"; Alter(refs); return; }
            if (SpreadsOut()) { SpreadTail(refs, false); return; }
            if (Is(Tok.Reverse)) { pos++; Emit(new Command { Op = Op.Rotate, Targets = refs, Amount = 180 }); return; }
            while (true)
            {
                if (Is(Tok.Layout)) { layout = (Layout)Enum.Parse(typeof(Layout), Cur.Value.TrimStart('=')); pos++; continue; }
                if (OverEnd()) { pos++; EmitTip(refs, Pose.OnSide, false); return; }
                if (Is(Tok.Rel) && Cur.Text == "over" && (At(1).Kind == Tok.Num || At(1).Kind == Tok.Dir)) pos++; // "over a bit to the left"
                if (Is(Tok.Pose)) { EmitTip(refs, (Pose)Enum.Parse(typeof(Pose), Cur.Value), false); pos++; return; }
                if (Spacing()) continue;
                if (Is(Tok.Both)) { pos++; var mid = OneRef(false); Emit(new Command { Op = Op.Move, Name = "sides", Targets = refs, Place = new Placement { Kind = RelationKind.Around, Refs = { mid } } }); return; }
                if (Is(Tok.Face) && Cur.Text.StartsWith("toward")) { pos++; if (Is(Tok.Mutual)) { pos++; layout = Layout.Row; continue; } phrases.Add(new Placement { Kind = RelationKind.Near, Refs = { OneRef(false) } }); continue; }
                if (Is(Tok.Face)) { if (phrases.Count + (by == null ? 0 : 1) > 0 || layout != Layout.None) break; Face(refs); return; }
                var r = Relation(false) ?? (ToRef(true) ? ToPlace() : null);
                if (r != null)
                {
                    if (r.Off && r.Refs[0].Type != null && Catalog.Get(r.Refs[0].Type).Road) { r.Off = false; Emit(new Command { Op = Op.Move, Name = "off", Targets = refs, Place = r }); return; }
                    if (r.Off) { r.Off = false; refs[refs.Count - 1].Filters.Add(r); r = new Placement { Kind = RelationKind.Floor }; }
                    if (r.Kind == RelationKind.None) { layout = r.Layout; continue; }
                    phrases.Add(r); continue;
                }
                int save = pos; float d = 1; bool any = false;
                while (Is(Tok.By) || Is(Tok.To) || Is(Tok.Num) || Is(Tok.Dir) || Is(Tok.Unit))
                {
                    if (Is(Tok.Num)) { d = Cur.Number; if (At(1).Kind == Tok.Unit) { if (At(1).Value == "cm") d *= 0.01f; else if (At(1).Value != "m") break; pos++; } }
                    else if (Is(Tok.Dir))
                    {
                        if (Cur.Value == "up" || Cur.Value == "down") throw new Fail(ErrorKind.ImpossiblePlacement, "Objects stay on a surface, so I can't move them up or down. Try \"put it on the table\".");
                        if (by != null) throw Leftover();
                        by = new Command { Op = Op.MoveBy, Direction = Vector(Cur.Value), Name = verbText == "drive" || Cur.Text.StartsWith("forward") || Cur.Text.StartsWith("backward") || Cur.Text == "further forward" ? "own" : Cur.Value == "me" ? "viewer" : null };
                    }
                    pos++; any = true;
                }
                if (!any || by == null) { pos = save; break; }
                if (d <= 0 || d > Catalog.RoomHalf * 2) throw Value($"I can't move something {d:0.##} metres. Use a distance from 0 to {Catalog.RoomHalf * 2:0}.");
                by.Amount = d;
            }
            if (by != null)
            {
                refs[refs.Count - 1].Filters.AddRange(phrases);
                by.Targets = refs; Emit(by);
                // "2 metres left and 1 metre back"
                if (Is(Tok.Conj) && (At(1).Kind == Tok.Dir && At(2).Kind != Tok.Noun || At(1).Kind == Tok.Num && (At(2).Kind == Tok.Unit && At(3).Kind == Tok.Dir || At(2).Kind == Tok.Dir))) { pos++; Move(new List<Ref> { It() }); }
                return;
            }
            if (phrases.Count == 0 && layout == Layout.None) throw Done() ? Bad("Say where to move it, for example \"next to the sofa\" or \"2 metres left\".") : Leftover();
            var place = phrases.Count > 0 ? phrases[phrases.Count - 1] : new Placement();
            place.Layout = layout; if (every > 0) { place.Every = every; if (place.Kind != RelationKind.Along && layout == Layout.None) place.Layout = Layout.Row; every = -1; }
            refs[refs.Count - 1].Filters.AddRange(phrases.Take(phrases.Count - 1));
            var cmd = new Command { Op = Op.Move, Targets = refs, Place = place };
            if (Is(Tok.Face)) { cmd.Toggle = Cur.Value == "away"; pos++; cmd.FaceTarget = OneRef(false); }
            Emit(cmd);
        }

        static Vec3 Vector(string d) => d == "me" ? new Vec3(0, 0, -1) : d == "left" ? new Vec3(-1, 0, 0) : d == "right" ? new Vec3(1, 0, 0) : d == "front" ? new Vec3(0, 0, -1) : new Vec3(0, 0, 1);

        void Make()
        {
            // "make a table" and "make two red cubes" create; "make the table red" edits.
            if (Is(Tok.Num) && At(1).Kind == Tok.Copies || Is(Tok.Copies)) { Add(false, false); return; }
            bool oneOf = Is(Tok.Num) && Cur.Text == "one" && At(1).Kind == Tok.Det && At(1).Text == "of the" && At(2).Kind == Tok.Noun && At(3).Kind != Tok.End;
            if (oneOf) { var one = new Ref { Type = At(2).Value, Definite = true, Ordinal = 1, Text = "one of the " + At(2).Text }; lastType = one.Type; pos += 3; Alter(new List<Ref> { one }); return; }
            if ((Is(Tok.Det) && Cur.Value == "a") || Is(Tok.Num) || Is(Tok.Scene) || Is(Tok.Layout)) { lastVerb = "add"; Add(false, false); return; }
            if (Is(Tok.Room)) { pos++; while (Take(Tok.To) || Take(Tok.Be)) { } lastVerb = "add"; Add(false, false); return; } // "turn the room into a bedroom"
            bool bare = Is(Tok.Noun) || Is(Tok.Color) || Is(Tok.Size);
            int save = pos; var refs = Refs();
            if (bare && Done()) { pos = save; lastVerb = "add"; Add(false, false); return; } // "make chairs"
            var f = Is(Tok.Rel) && Cur.Text != "over" || Is(Tok.By) && At(1).Kind != Tok.Num ? RelationBeforeChange() : null;
            if (f != null) { f.Off = false; refs[refs.Count - 1].Filters.Add(f); }
            Alter(refs);
        }

        /// <summary>"make the chair next to the table red": a relationship followed by the change identifies the object.</summary>
        Placement RelationBeforeChange()
        {
            int save = pos; var f = Relation();
            if (f != null && Done()) { pos = save; return null; }
            return f;
        }

        /// <summary>What should become of some objects: colour, size, direction, position, pose or another kind of object.</summary>
        void Alter(List<Ref> refs)
        {
            while (true)
            {
                while (Take(Tok.To) || Take(Tok.Be)) { }
                if (Is(Tok.Det) && Cur.Value == "a" && (At(1).Kind == Tok.Color || At(1).Kind == Tok.Compare || At(1).Kind == Tok.Size) && Done(2)) pos++;
                if (AlterMore(refs)) { }
                else if (Is(Tok.Color) && At(1).Kind != Tok.Noun || Is(Tok.Same)) Recolor(refs);
                else if (Is(Tok.Num) && At(1).Kind == Tok.Unit && (At(1).Value == "m" || At(1).Value == "cm") && (At(2).Kind == Tok.Size || At(2).Kind == Tok.Compare) && AboutLength(At(2)))
                {
                    float m = Metres(); if (Is(Tok.Compare)) Lengthen(refs, "metres", Float(Cur.Value) < 1 ? -m : m); else Lengthen(refs, "total", m); pos++;
                }
                else if (AboutWidth(refs)) { }
                else if (Cur.Text != null && Cur.Text.StartsWith("fit") && !Is(Tok.Noun)) { while (!Done()) pos++; Emit(new Command { Op = Op.Lanes, Name = "fit", Targets = refs }); }
                else if (Is(Tok.Compare) || Is(Tok.Size) && At(1).Kind != Tok.Noun) { ToSize(refs); pos++; }
                else if (Is(Tok.NotOn)) Move(refs);
                else if (Is(Tok.Floors) && Cur.Value == "*") { Emit(new Command { Op = Op.Floors, Targets = refs, Name = "random" }); pos++; }
                else if (Is(Tok.Num) && At(1).Kind == Tok.Floors) { Emit(new Command { Op = Op.Floors, Targets = refs, Amount = FloorCount(Cur.Number) }); pos += 2; while (Is(Tok.Size)) pos++; }
                else if (Is(Tok.Num) && At(1).Kind == Tok.Unit && (At(1).Value == "x" || At(1).Value == "%")) Scale(refs);
                else if (Is(Tok.Pose)) { EmitTip(refs, (Pose)Enum.Parse(typeof(Pose), Cur.Value), false); pos++; }
                else if (OverEnd()) { pos++; EmitTip(refs, Pose.UpsideDown, false); }
                else if (Is(Tok.Verb) && Cur.Value == "swap") { pos++; SkipWords(); Emit(new Command { Op = Op.Swap, Targets = refs }); }
                else if (Is(Tok.Gone) && Cur.Text != "out" || Is(Tok.Verb) && Cur.Value == "delete") { pos++; Emit(new Command { Op = Op.Delete, Targets = refs }); }
                else if (Is(Tok.Face)) Face(refs);
                else if (Is(Tok.Num) && refs.Count == 1 && refs[0].Pronoun && (At(1).Kind == Tok.Noun || (At(1).Kind == Tok.Color || At(1).Kind == Tok.Size) && At(2).Kind == Tok.Noun)) { var c = NewObject(out _); if (c.Type == null) throw Leftover(); c.Name = "total"; c.Targets = refs; Emit(c); }
                else if (Is(Tok.Det) && Cur.Value == "a" || Is(Tok.Noun) || Is(Tok.Color) && At(1).Kind == Tok.Noun) { var c = NewObject(out _); if (c.Type == null) throw Leftover();
                    if (c.Length != 1 && refs.Count == 1 && (refs[0].Type == c.Type || refs[0].Pronoun)) { if (refs[0].Pronoun) refs = new List<Ref> { new Ref { Type = c.Type, Definite = true, Text = "the " + c.Type } }; Lengthen(refs, c.Length >= 3 ? "longest" : "length", c.Length); return; } // "make the road a very long road"
                    c.Op = Op.Replace; c.Targets = refs; Emit(c); }
                else if (verbText == "turn" && (Is(Tok.Around) || Is(Tok.Num) || Is(Tok.By) || Is(Tok.Dir) || Is(Tok.Spin)) || Is(Tok.Num) && At(1).Kind == Tok.Unit && At(1).Value == "deg") Rotate(refs, 90);
                else if (Is(Tok.Rel) || Is(Tok.Around) || Is(Tok.Dir) || Is(Tok.By) || Is(Tok.Both) || Is(Tok.Layout) || Is(Tok.Num) && At(1).Kind == Tok.Unit) Move(refs);
                else throw Done() ? Bad("Say how to change it, for example \"red\", \"bigger\" or \"upside down\".") : Is(Tok.Word) ? Bad($"I don't know how to make something \"{Cur.Text}\". I can change colour, size, height, length, direction and place.") : Leftover();
                // "make the sofa red and bigger"
                if (Is(Tok.Conj) && (At(1).Kind == Tok.Compare || At(1).Kind == Tok.Pose || At(1).Kind == Tok.As || At(1).Kind == Tok.Both || At(1).Kind == Tok.Face && At(1).Text != "face" || At(1).Kind == Tok.Num && (At(2).Kind == Tok.Floors || At(2).Kind == Tok.Unit) || (At(1).Kind == Tok.Color || At(1).Kind == Tok.Size) && Done(2))) { pos++; refs = new List<Ref> { It() }; continue; }
                return;
            }
        }

        void Recolor(List<Ref> refs)
        {
            var f = Relation(); if (f != null) { f.Off = false; refs[refs.Count - 1].Filters.Add(f); }
            Take(Tok.To); Take(Tok.With);
            if (Is(Tok.Same)) { pos++; Take(Tok.To); Emit(new Command { Op = Op.Recolor, Targets = refs, ColorFrom = OneRef(false) }); return; }
            if (!Is(Tok.Color)) throw Is(Tok.Word) ? Value($"I don't know the colour \"{Cur.Text}\".") : Bad("Say which colour, for example \"blue\".");
            Emit(new Command { Op = Op.Recolor, Targets = refs, Color = Cur.Value }); pos++;
        }

        int Inwards(int k) => At(k).Kind != Tok.Word ? 0 : At(k).Text.StartsWith("inward") ? 1 : At(k).Text.StartsWith("outward") ? -1 : 0;

        void Face(List<Ref> refs)
        {
            bool away = Cur.Value == "away"; pos++;
            if (Inwards(0) is int turn && turn != 0) { pos++; Emit(new Command { Op = Op.Face, Targets = refs, Name = "inward", Inward = turn }); return; }
            if (toks[pos - 1].Value == "fix" || toks[pos - 1].Value == "alike") { Emit(new Command { Op = Op.Face, Targets = refs, Name = toks[pos - 1].Value }); return; }
            if (Take(Tok.Mutual)) { Emit(new Command { Op = Op.Face, Targets = refs, Name = "mutual" }); return; }
            if (Is(Tok.Dir)) { Emit(new Command { Op = Op.Face, Targets = refs, Direction = Vector(Cur.Value), Name = Cur.Value == "me" ? "viewer" : null, Toggle = away }); pos++; return; }
            if (Take(Tok.Reverse)) { Emit(new Command { Op = Op.Rotate, Targets = refs, Amount = 180 }); return; }
            if (Is(Tok.Rel) && At(1).Kind != Tok.End) pos++;
            Emit(new Command { Op = Op.Face, Targets = refs, FaceTarget = OneRef(false), Toggle = away });
        }

        void Rotate(List<Ref> refs, float amount)
        {
            float sign = 1;
            var f = Is(Tok.Rel) ? RelationBeforeChange() ?? Relation() : null; if (f != null) refs[refs.Count - 1].Filters.Add(f);
            if (Is(Tok.Pose)) { EmitTip(refs, (Pose)Enum.Parse(typeof(Pose), Cur.Value), false); pos++; return; }
            if (Is(Tok.Face)) { Face(refs); return; }
            if (Take(Tok.Reverse)) { Emit(new Command { Op = Op.Rotate, Targets = refs, Amount = 180 }); return; }
            if (ToRef(true)) { pos++; Emit(new Command { Op = Op.Face, Targets = refs, FaceTarget = OneRef(false) }); return; }
            if (Take(Tok.Around)) amount = 180;
            while (Is(Tok.By) || Is(Tok.To) || Is(Tok.Num) || Is(Tok.Dir) || Is(Tok.Spin) || Is(Tok.Word) && (Cur.Text == "turn" || Cur.Text == "circle"))
            {
                if (Is(Tok.Num) && Cur.Text == "half") { amount = 180; Take(Tok.Num); while (Is(Tok.Bit) || Is(Tok.Word) || Is(Tok.Unit) || Is(Tok.Around)) pos++; if (Done()) break; continue; }
                if (Is(Tok.Num)) { amount = Cur.Number; if (At(1).Kind == Tok.Unit) { if (At(1).Value != "deg") throw Value("Rotation is measured in degrees."); pos++; } }
                else if (Is(Tok.Spin) || (Is(Tok.Dir) && Cur.Value == "left")) sign = -1;
                pos++;
            }
            if (Math.Abs(amount) > 3600) throw Value("Use an angle up to 3600 degrees.");
            Emit(new Command { Op = Op.Rotate, Targets = refs, Amount = amount * sign });
        }

        void Grow(string v)
        {
            var refs = Refs();
            if (verbText.Contains("exten") || verbText.Contains("long") || verbText.Contains("stretch") || verbText.Contains("short") || verbText.Contains("length")) { Extend(refs, v == "shrink"); return; }
            float factor = v == "grow" ? 1.3f : v == "shrink" ? 0.75f : v == "double" ? 2 : 0.5f;
            if (Is(Tok.Dir) && (Cur.Value == "up" || Cur.Value == "down")) pos++;
            Take(Tok.Gone); // "stretch it out"
            if (Is(Tok.To)) { Scale(refs); return; }
            if (Is(Tok.By) && At(1).Kind == Tok.Num || Is(Tok.Num))
            {
                Take(Tok.By); float n = Cur.Number; pos++;
                if (Is(Tok.Unit) && Cur.Value == "%") { pos++; factor = v == "shrink" ? 1 - n / 100 : 1 + n / 100; }
                else { Take(Tok.Unit); if (n == 0.5f) factor = v == "shrink" ? 0.5f : 1.5f; else factor = v == "shrink" ? 1 / n : n; }
            }
            Resize(refs, factor);
        }

        // ---- length ----

        static bool AboutLength(Token t) => t.Text.Contains("long") || t.Text.Contains("short") || t.Text.Contains("length");
        float Metres() { float m = Cur.Number * (At(1).Value == "cm" ? 0.01f : 1); pos += 2; return m; }

        /// <summary>Only roads can get longer without growing in every direction; the engine resizes anything else.</summary>
        void Lengthen(List<Ref> refs, string how, float amount, Vec3 towards = default) => Emit(new Command { Op = Op.Resize, Name = how, Targets = refs, Amount = amount, Direction = towards });

        void ToSize(List<Ref> refs)
        {
            float f = Float(Cur.Value); bool most = f >= 1.8f && (Is(Tok.Size) || Cur.Text.StartsWith("as long"));
            if (AboutLength(Cur)) Lengthen(refs, most ? "longest" : "length", f); else Resize(refs, f);
        }

        /// <summary>"extend the road", "... by 5 metres", "... to the left", "... to be very long", "extend the building by 3 floors".</summary>
        void Extend(List<Ref> refs, bool shorter)
        {
            string how = "length"; float amount = shorter ? 0.75f : 1.3f; var towards = new Vec3();
            while (!Done())
            {
                if (Is(Tok.Num) && At(1).Kind == Tok.Floors) { Emit(new Command { Op = Op.Floors, Targets = refs, Amount = shorter ? -Cur.Number : Cur.Number, Toggle = true }); pos += 2; return; }
                if (Is(Tok.Num) && At(1).Kind == Tok.Unit && (At(1).Value == "m" || At(1).Value == "cm")) { bool to = pos > 0 && toks[pos - 1].Kind == Tok.To; amount = Metres(); how = to ? "total" : "metres"; if (shorter && !to) amount = -amount; }
                else if (Is(Tok.Num)) { amount = Cur.Number; pos++; if (Is(Tok.Unit) && Cur.Value == "%") amount = shorter ? 1 - amount / 100 : 1 + amount / 100; else if (shorter && amount > 0) amount = 1 / amount; Take(Tok.Unit); how = "times"; }
                else if (Is(Tok.Dir)) { if (Cur.Value != "up" && Cur.Value != "down" && !Cur.Text.Contains("further") && !Cur.Text.Contains("farther") && Cur.Text != "back") towards = Vector(Cur.Value); pos++; }
                else if (Is(Tok.Size) || Is(Tok.Compare)) { if (Float(Cur.Value) >= 1.8f) how = "longest"; pos++; }
                else if (Is(Tok.By) || Is(Tok.To) || Is(Tok.Be) || Is(Tok.Bit) || Is(Tok.Gone) || Is(Tok.Det)) pos++;
                else break;
            }
            Lengthen(refs, how, amount, towards);
        }

        void Scale(List<Ref> refs)
        {
            Take(Tok.By); Take(Tok.To);
            if (Is(Tok.Dir) && At(1).Kind == Tok.Num) pos++;
            if (Is(Tok.Compare) || Is(Tok.Size)) { ToSize(refs); pos++; return; }
            if (Is(Tok.Dir) && (Cur.Value == "up" || Cur.Value == "down")) { Resize(refs, Cur.Value == "up" ? 1.3f : 0.75f); pos++; return; }
            if (!Is(Tok.Num)) throw Bad("Say how much, for example \"by 2\" or \"to 150 percent\".");
            float n = Cur.Number; pos++;
            if (Is(Tok.Unit)) { if (Cur.Value == "%") n /= 100; else if (Cur.Value != "x") throw Value("Give the size as a factor or a percentage."); pos++; }
            if (Is(Tok.Compare)) { n = Float(Cur.Value) > 1 ? 1 + n : 1 - n; pos++; } // "50% bigger"
            if (n == 0) throw Value("The size must be greater than zero.");
            Resize(refs, n);
        }

        /// <summary>A factor of 0 stands for "back to its normal size".</summary>
        void Resize(List<Ref> refs, float factor)
        {
            if (!(factor >= 0)) throw Value("The size must be greater than zero.");
            Emit(new Command { Op = Op.Resize, Targets = refs, Amount = factor });
        }

        // ---- wider actions ----

        void EmitTip(List<Ref> refs, Pose p, bool toggle) => Emit(new Command { Op = Op.Tip, Targets = refs, Pose = p, Toggle = toggle });

        void Tip(Pose pose, bool toggle)
        {
            var refs = Refs();
            while (!Done())
            {
                if (Is(Tok.Pose)) { pose = (Pose)Enum.Parse(typeof(Pose), Cur.Value); toggle = false; pos++; }
                else if (Is(Tok.Rel) && Cur.Value == "Off")
                {
                    pos++; var from = OneRef(false); refs[refs.Count - 1].Filters.Add(new Placement { Kind = RelationKind.On, Refs = { from } });
                    Emit(new Command { Op = Op.Move, Targets = refs, Place = new Placement { Kind = RelationKind.Floor } }); refs = new List<Ref> { It() };
                }
                else if (Is(Tok.Dir) && Cur.Value == "back" && pose == Pose.UpsideDown) { pose = Pose.Upright; toggle = false; pos++; }
                else if (Is(Tok.Rel) && (Cur.Text == "over" || Cur.Value == "Floor") || Is(Tok.Dir) || Is(Tok.Around) || Is(Tok.Num) || Is(Tok.Unit) || Is(Tok.By) || Is(Tok.Bit)) pos++;
                else if (Is(Tok.Rel)) { var f = Relation(); if (f != null) refs[refs.Count - 1].Filters.Add(f); }
                else break;
            }
            EmitTip(refs, pose, toggle);
        }

        /// <summary>"surround the table with chairs"</summary>
        void Surround()
        {
            string scene = Is(Tok.Det) && At(1).Kind == Tok.Scene && At(2).Kind != Tok.Noun ? At(1).Value : null; Ref mid; if (scene != null) { pos += 2; mid = new Ref { All = true }; } else mid = OneRef(false); Take(Tok.With); if (Is(Tok.By)) pos++;
            if (Done()) throw Bad("Surround it with what? For example \"surround the table with chairs\".");
            var place = scene != null ? new Placement { Kind = RelationKind.Around, How = "scene " + scene } : new Placement { Kind = RelationKind.Around, Refs = { mid } };
            // "with the chairs" uses the ones already there.
            if (Is(Tok.Pron) || Is(Tok.All) || Is(Tok.Det) && Cur.Value != "a") { Emit(new Command { Op = Op.Move, Targets = Refs(), Place = place }); return; }
            bool more = true;
            while (more)
            {
                var c = NewObject(out _); if (c.Op != Op.Add) throw Leftover(); c.Place = place; if (IsFence(c.Type) && scene == null) { c.Name = "fence"; c.Count = 1; c.Vague = false; } if (c.Vague && scene == null) c.Count = 0; Emit(c);
                more = Is(Tok.Conj) && StartsNoun(1) && !HasStatementAhead(); if (more) pos++;
            }
        }

        void Flank(bool rows)
        {
            var mid = OneRef(false); if (!Take(Tok.With) && !Is(Tok.By)) throw Leftover(); if (Is(Tok.By)) pos++;
            do
            {
                var c = NewObject(out _); if (c.Op != Op.Add) throw Leftover(); c.Name = "sides"; c.Fill = false; c.Place = new Placement { Kind = RelationKind.Along, Sides = 2, Refs = { mid } }; if (Spacing()) { c.Place.Every = every; every = -1; } Emit(c);
            } while (Is(Tok.Conj) && StartsNoun(1) && !HasStatementAhead() && Take(Tok.Conj));
        }

        /// <summary>"fill the room with trees", "cover the table with books", "decorate the sofa with a pillow"</summary>
        void Fill(string v)
        {
            Ref on = null; bool room = Is(Tok.Room) || Is(Tok.Det) && At(1).Kind == Tok.Scene;
            if (room) pos += Is(Tok.Room) ? 1 : 2; else on = OneRef(false);
            Take(Tok.Dir); // "fill it up"
            if (v == "decorate" && Done())
            {
                bool top = !room && (on.Type == null || Catalog.Get(on.Type).CanSupport && !Catalog.Get(on.Type).Rooftop && !Catalog.Get(on.Type).Road);
                if (top) foreach (var t in new[] { "vase", "candle" }) Emit(new Command { Op = Op.Add, Type = t, Place = new Placement { Kind = RelationKind.On, Refs = { on } } });
                else Emit(new Command { Op = Op.Add, Type = room ? "plant" : "bush", Count = room ? 5 : 4, Place = room ? new Placement { Layout = Layout.Scatter } : new Placement { Kind = RelationKind.Around, Refs = { on } } });
                return;
            }
            if (!Take(Tok.With)) { if (Is(Tok.Rel) && Cur.Text == "in") pos++; else throw Done() ? Bad("With what? For example \"fill the room with trees\".") : Leftover(); }
            do
            {
                var c = NewObject(out _); if (c.Op != Op.Add) throw Leftover();
                c.Fill = c.Vague && v == "fill"; c.Place = room ? new Placement { Layout = Layout.Scatter } : new Placement { Kind = RelationKind.Near, Loose = true, Refs = { on } };
                if (c.Vague && v == "decorate") { c.Vague = false; c.Count = room ? 6 : 3; }
                Emit(c);
            } while (Is(Tok.Conj) && StartsNoun(1) && !HasStatementAhead() && Take(Tok.Conj));
        }

        /// <summary>"stack three cubes", "stack the books on the table", "scatter rocks around the tree", "line up the chairs"</summary>
        void Arrange(Layout layout)
        {
            bool fresh = Is(Tok.Num) || Is(Tok.Det) && Cur.Value == "a" || Is(Tok.Word) || (Is(Tok.Noun) || Is(Tok.Color) || Is(Tok.Size)) && layout != Layout.Grid;
            if (fresh && !(Is(Tok.Num) && At(1).Kind == Tok.Det))
            {
                var c = NewObject(out _); var p = PlacementOrNull(true) ?? new Placement();
                if (p.Kind == RelationKind.On && layout == Layout.Scatter) p.Layout = Layout.None; else p.Layout = layout;
                if (layout == Layout.Scatter && c.Vague) c.Count = 6; else if (layout == Layout.Stack && c.Vague) c.Count = 4; else if (c.Vague) c.Count = 5;
                c.Place = p; Emit(c); return;
            }
            var refs = Refs(); Placement place = null;
            while (!Done()) { if (Is(Tok.Layout)) { layout = (Layout)Enum.Parse(typeof(Layout), Cur.Value.TrimStart('=')); pos++; } else if (Is(Tok.Dir) && (Cur.Value == "up" || Cur.Value == "down")) pos++; else if (Is(Tok.Around) && Done(1)) pos++; else { var r = Relation(false) ?? (ToRef(true) ? ToPlace() : null); if (r == null) break; if (r.Layout == Layout.None) place = r; } }
            if (Is(Tok.Face)) { Face(refs); return; }
            bool single = refs.Count == 1 && !refs[0].Plural && !refs[0].All && refs[0].Type != null;
            place = place ?? new Placement(); if (!single) place.Layout = layout;
            if (single && place.Kind == RelationKind.None) throw Bad("That needs more than one object, for example \"the chairs\".");
            Emit(new Command { Op = Op.Move, Targets = refs, Place = place });
        }

        /// <summary>"swap the table and the sofa" trades places; "swap the lamp for a vase" replaces.</summary>
        void Swap()
        {
            Take(Tok.Room); if (raw.Contains("color") || raw.Contains("colour")) { while (Is(Tok.Det) || Is(Tok.Word)) pos++; Emit(new Command { Op = Op.Swap, Name = "color", Targets = Done() ? new List<Ref> { Them() } : Refs() }); return; }
            var a = OneRef(false); while (Is(Tok.Word) && (Cur.Text == "positions" || Cur.Text == "locations" || Cur.Text == "position")) pos++;
            if (Is(Tok.Conj) && StartsNoun(1) && At(1).Kind != Tok.Det) { pos++; Emit(new Command { Op = Op.Swap, Targets = { a, OneRef(false) } }); SkipWords(); return; }
            if (Done() && !Is(Tok.Conj)) { Emit(new Command { Op = Op.Swap, Targets = { a } }); return; }
            if (Is(Tok.To) && At(1).Kind == Tok.Color) { Take(Tok.To); Recolor(new List<Ref> { a }); return; }
            bool forNew = Is(Tok.Word) && Cur.Text == "for" || Is(Tok.To);
            if (!forNew && !Is(Tok.With) && !Is(Tok.Conj)) throw Leftover();
            pos++;
            if ((Is(Tok.Det) && Cur.Value != "a" || Is(Tok.Pron) || NamesNumbered() || Is(Tok.Noun)) && !(forNew && !Is(Tok.Det)))
            {
                var b = OneRef(false); SkipWords(); Emit(new Command { Op = Op.Swap, Targets = { a, b } }); return;
            }
            var c = NewObject(out _); c.Op = Op.Replace; c.Targets.Add(a); Emit(c);
        }

        void SkipWords() { while (Is(Tok.Word) || Is(Tok.Around) && Done(1)) pos++; }

        void Replace()
        {
            var refs = Refs(); if (!Take(Tok.With) && !Take(Tok.By) && !(Is(Tok.Word) && Cur.Text == "for")) throw Done() ? Bad("Replace it with what? For example \"replace the lamp with a vase\".") : Leftover();
            if (Is(Tok.Word) && Cur.Text == "for") pos++;
            var c = NewObject(out _); if (c.Op != Op.Add || c.Type == "") throw Leftover(); c.Op = Op.Replace; c.Targets = refs; Emit(c);
        }

        void Duplicate(int count)
        {
            var refs = Refs(); if (Take(Tok.Conj) && !Is(Tok.Num)) pos--; int n = Times(); if (Is(Tok.Rel) == false && n > 1) count = n;
            var c = new Command { Op = Op.Duplicate, Targets = refs, Count = Math.Max(1, Math.Min(count, SceneEngine.MaxPerCommand)) };
            CopyTo(c); Emit(c);
        }

        /// <summary>"give the sofa a red colour", "give the table a lamp"</summary>
        void Give()
        {
            var r = OneRef(false); int save = pos; Take(Tok.Det);
            if (Is(Tok.Color) && (Done(1) || At(1).Kind == Tok.Word)) { Emit(new Command { Op = Op.Recolor, Targets = { r }, Color = Cur.Value }); pos++; SkipWords(); return; }
            pos = save;
            if (Is(Tok.Num) && At(1).Kind == Tok.Floors) { Emit(new Command { Op = Op.Floors, Targets = { r }, Amount = FloorCount(Cur.Number) }); pos += 2; return; }
            var c = NewObject(out _); c.Place = new Placement { Kind = RelationKind.Near, Loose = true, Refs = { r } }; Emit(c);
        }

        /// <summary>"in 2 rows", "into three columns" (negative)</summary>
        static int RowsIn(string text)
        {
            var m = System.Text.RegularExpressions.Regex.Match(text, @"\b(?:in|into) (\d|two|three|four|five|six) (rows|columns|lines)\b"); if (!m.Success) return 0;
            int n = "0 1 two three four five six".Split(' ').ToList().IndexOf(m.Groups[1].Value); if (n < 2 && !int.TryParse(m.Groups[1].Value, out n)) return 0;
            return m.Groups[2].Value == "columns" ? -n : n;
        }

        static float Float(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}
