using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace SceneSpeak.Core
{
    public interface ISceneStore
    {
        void Save(string name, SceneState state);
        /// <summary>Null when no scene has that name.</summary>
        SceneState Load(string name);
    }

    public sealed class CommandResult
    {
        public bool Ok => Error == ErrorKind.None;
        /// <summary>Worth offering to the language model: the wording or the object wasn't recognised.</summary>
        public bool NeedsHelp => Error == ErrorKind.NotUnderstood || Error == ErrorKind.UnknownObject;
        /// <summary>Something was done, but some words were skipped.</summary>
        public bool Partly => Ok && Notes.Any(n => n.StartsWith("Ignored"));
        /// <summary>
        /// Refused for a reason that may rest on a misreading, such as "There is no armchair" beside a chair. Only Claude is asked about these.
        /// Not included: a choice only the user can make (which chair?), a number over a limit, and having nothing to undo or repeat.
        /// </summary>
        public bool Doubtful(string text) => Error == ErrorKind.MissingReference || Error == ErrorKind.ImpossiblePlacement || Error == ErrorKind.NoSpace && !(text ?? "").Any(char.IsDigit)
            || Error == ErrorKind.InvalidValue && !(text ?? "").Any(char.IsDigit) && !Message.StartsWith("There is nothing");
        /// <summary>Whether a language model should see the sentence.</summary>
        public bool WorthAsking(string text, bool claude) => NeedsHelp || claude && (Partly || Doubtful(text));
        public ErrorKind Error;
        public string Message;
        public List<string> Notes = new List<string>();
        public List<Command> Commands = new List<Command>();
        public double ParseMs, SolveMs;
    }

    /// <summary>Validates and applies utterances. Each one is a transaction: it fully succeeds or changes nothing.</summary>
    public sealed partial class SceneEngine
    {
        public const int MaxPerCommand = 500, MaxObjects = 4000;
        const float MinScale = 0.1f, MaxScale = 20f;

        sealed class Reject : Exception { public ErrorKind Kind; public Reject(ErrorKind k, string m) : base(m) { Kind = k; } }

        public SceneState State { get; private set; } = new SceneState();
        public readonly SpatialSolver Solver = new SpatialSolver();
        public ISceneStore Store;
        readonly CommandParser parser = new CommandParser();
        readonly List<SceneState> undo = new List<SceneState>(), redo = new List<SceneState>();
        SceneState s; List<string> notes;

        List<Command> last = new List<Command>();   // for "do that again"

        /// <summary>Runs one utterance. A lenient run (AI-reworded text) keeps the parts that work and reports the rest.</summary>
        public CommandResult Execute(string text, bool lenient = false) => Run(text, lenient, true);

        /// <summary>
        /// Speech recognition offers several transcripts. The best one is the first that is a command this scene can
        /// carry out; failing that, the first that at least parses; failing that, the recogniser's own favourite.
        /// </summary>
        public string BestOf(IReadOnlyList<string> transcripts)
        {
            string parses = null, works = null; int worksNotes = 0; var all = SpeechFix.With(transcripts, State);
            foreach (var t in all)
            {
                var r = Run(t, false, false);
                int n = r.Notes.Count(x => x.StartsWith("Ignored") || x.StartsWith("I took") || x.StartsWith("Read ") || x.StartsWith("I don't have") || x.StartsWith("Skipped"));
                if (r.Ok && n == 0) return t;
                if (r.Ok && (works == null || n < worksNotes)) { works = t; worksNotes = n; }
                if (parses == null && r.Error != ErrorKind.NotUnderstood && r.Error != ErrorKind.UnknownObject && r.Error != ErrorKind.Empty && r.Error != ErrorKind.InvalidValue) parses = t;
            }
            return works ?? parses ?? (all.Count > transcripts.Count ? all[all.Count - 1] : transcripts[0]);
        }

        ParseResult Parse(string text, bool lenient)
        {
            if (!lenient) return ParseOne(text);
            var all = new ParseResult(); ParseResult bad = null;
            foreach (var part in text.Split(';', '\n').Where(x => x.Trim() != ""))
            {
                var p = ParseOne(part);
                if (p.Ok) { all.Commands.AddRange(p.Commands); all.Notes.AddRange(p.Notes); }
                else { bad = bad ?? p; all.Notes.Add($"Skipped \"{part.Trim()}\": {p.Message}"); }
            }
            return all.Commands.Count > 0 ? all : bad ?? parser.Parse("");
        }

        ParseResult ParseOne(string text)
        {
            text = Everyday.Crowd(text, State); var deep = Depth(text); if (deep != null) return deep;
            var left = new List<string>(); bool door = State.Objects.Any(o => o.Type == "door" || o.Type == "gate" && text != null && text.IndexOf("entrance", StringComparison.OrdinalIgnoreCase) >= 0); text = Everyday.Plain(Everyday.City(Everyday.Doors(Everyday.Asked(Everyday.Numbered(Everyday.Possible(Everyday.Breath(text), left)), door), door))); var chat = Everyday.Reply(text); var view = Everyday.View(text);
            if (view.name != null)
            {
                if (view.target == "") return new ParseResult { Commands = { new Command { Op = Op.View, Name = view.name } } };
                var what = parser.Parse("delete " + view.target); if (what.Ok && what.Commands.Count == 1 && what.Commands[0].Op == Op.Delete && what.Commands[0].Targets.Count > 0) { what.Commands[0].Op = Op.View; what.Commands[0].Name = view.name; } return what;
            }
             if (chat != null) return new ParseResult { Commands = { new Command { Op = Op.Help, Name = chat } } };
            var mood = new List<Command>(); var rest = Ambience.Extract(text, mood);
            if (mood.Count == 0) { var only = Lenient(text); only.Notes.AddRange(left); return only; }
            var p = rest.Trim() == "" ? new ParseResult() : Lenient(rest);
            if (!p.Ok) { var whole = parser.Parse(text); if (whole.Ok) p = whole; p.Notes.AddRange(left); return p; }
            p.Commands.AddRange(mood); p.Notes.AddRange(left); return p;
        }

        /// <summary>"add a table with a tablecloth and two candles": one unknown thing in a list doesn't stop the others; it is left out and mentioned.</summary>
        /// <summary>"... and curtains": a single word nobody knows at the end of a list is an unknown object, too.</summary>
        static ParseResult Named(ParseResult p)
        {
            var m = p.Ok || p.Error != ErrorKind.NotUnderstood ? null : System.Text.RegularExpressions.Regex.Match(p.Message ?? "", "^I didn't understand \"([a-z]{3,})\"");
            if (m != null && m.Success) { p.Error = ErrorKind.UnknownObject; p.Word = m.Groups[1].Value; p.Message = $"I don't have \"{p.Word}\"."; }
            return p;
        }

        ParseResult Lenient(string text)
        {
            var p = Named(parser.Parse(text)); if (p.Ok || p.Error != ErrorKind.UnknownObject || string.IsNullOrEmpty(p.Word) || Solver.Baseline) return p;
            var said = new List<string>(); string now = text;
            for (int i = 0; i < 3; i++)
            {
                var next = Everyday.Without(now, p.Word); if (next == null) return parser.Parse(text);
                said.Add(p.Message); now = next; p = Named(parser.Parse(now)); if (p.Ok) { if (!p.Commands.Any(c => c.Op == Op.Add || c.Op == Op.AddScene)) break; p.Notes.AddRange(said); return p; }
                if (p.Error != ErrorKind.UnknownObject || string.IsNullOrEmpty(p.Word)) break;
            }
            return parser.Parse(text);
        }

        CommandResult Run(string text, bool lenient, bool commit)
        {
            var clock = Stopwatch.StartNew();
            var parsed = Parse(text, lenient);
            var result = new CommandResult { ParseMs = clock.Elapsed.TotalMilliseconds, Notes = parsed.Notes, Commands = parsed.Commands };
            if (!parsed.Ok) { result.Error = parsed.Error; result.Message = parsed.Message; return result; }
            clock.Restart();
            var before = State; s = State.Clone(); notes = parsed.Notes; Begin();
            var said = new List<string>(); bool edited = false; Reject first = null;
            var steps = new List<Command>();
            foreach (var c in parsed.Commands)
                if (c.Op == Op.Repeat) for (int i = 0; i < c.Count; i++) steps.AddRange(steps.Count > 0 ? new List<Command> { steps[steps.Count - 1] } : last);
                else if (c.Op == Op.Meant && steps.Count > 0) { var again = steps.Select(Deep).ToList(); if (Amend(again, c) != null) steps = again; else steps.Add(c); } // corrected before it was done
                else steps.Add(c);
            try
            {
                if (steps.Count == 0) throw new Reject(ErrorKind.InvalidValue, "There is nothing to repeat yet.");
                foreach (var c in steps)
                {
                    if (c.Op == Op.Undo || c.Op == Op.Redo)
                    {
                        if (steps.Count > 1) throw new Reject(ErrorKind.InvalidValue, "Use undo and redo on their own.");
                        if (!commit) return result;
                        said.Add(Step(c.Op == Op.Undo)); continue;
                    }
                    if (!commit && (c.Op == Op.Save || c.Op == Op.Load)) return result;
                    var safe = lenient ? s.Clone() : null;
                    try
                    {
                        said.Add(Apply(c)); done.Add(c);
                        if (c.Op != Op.Save && c.Op != Op.Help && c.Op != Op.Ask && c.Op != Op.Walk && c.Op != Op.View) edited = true;
                    }
                    catch (Reject r) when (lenient) { s = safe; first = first ?? r; notes.Add("Skipped a step: " + r.Message); }
                }
                if (said.Count == 0) throw first;
                var shifted = notes.Where(n => n.StartsWith("I moved ") && n.EndsWith(" a little to make room.")).ToList(); if (shifted.Count > 3) { notes.RemoveAll(shifted.Contains); notes.Add($"I moved {shifted.Count} of them a little to make room."); }
                int missed = steps.Count - said.Count; result.Message = Included(string.Join(" ", said)) + (missed > 0 ? $" But {missed} of the {steps.Count} steps couldn't be done; the reasons are above." : "");
                if (!commit) return result;
                if (edited)
                {
                    var edits = parsed.Commands.Where(c => c.Targets.Count > 0 && (c.Op == Op.Recolor || c.Op == Op.Resize || c.Op == Op.Rotate || c.Op == Op.Tip || c.Op == Op.Floors)).ToList(); if (edits.Count > 0) lastEdit = edits;
                    undo.Add(before); if (undo.Count > 100) undo.RemoveAt(0); redo.Clear(); State = s;
                    if (parsed.Commands.All(c => c.Op != Op.Repeat && c.Op != Op.Load && c.Op != Op.Meant && c.Op != Op.Same)) last = parsed.Commands; else if (corrected != null) last = corrected;
                }
            }
            catch (Reject r)
            {
                State = before; result.Notes.RemoveAll(n => n.StartsWith("There was no ")); // what had been added for it is gone again
                result.Error = r.Kind; result.Message = r.Message;
            }
            result.SolveMs = clock.Elapsed.TotalMilliseconds;
            return result;
        }

        string Step(bool back)
        {
            var from = back ? undo : redo; var to = back ? redo : undo;
            if (from.Count == 0) throw new Reject(ErrorKind.InvalidValue, back ? "There is nothing to undo." : "There is nothing to redo.");
            to.Add(State); State = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
            return back ? "Undone." : "Redone.";
        }

        string Apply(Command c)
        {
            if (c.Inner && lastMade.Any(i => s.Find(i) != null)) s.SetFocus(lastMade.Where(i => s.Find(i) != null).ToList());
            switch (c.Op)
            {
                case Op.Add: return Add(c);
                case Op.Move: return Move(c);
                case Op.MoveBy: return MoveBy(c);
                case Op.Path: return Trail(c);
                case Op.Same: return Same(c);
                case Op.Meant: return Meant(c);
                case Op.Spread: return Spread(c);
                case Op.Match: return Match(c);
                case Op.Tidy: return TidyUp(c);
                case Op.View:
                    LookAt = c.Targets.Count > 0 ? Many(c.Targets).Select(o => o.Id).ToList() : new List<int>(); if (LookAt.Count > 0) { s.SetFocus(LookAt); return $"Looking at {Describe(Many(c.Targets))}."; }
                    return c.Name == "in" ? "Moved closer." : c.Name == "out" ? "Moved back." : c.Name == "above" ? "This is the view from above." : c.Name == "all" ? "Here is the whole scene." : $"This is the view from the {c.Name}.";
                case Op.Walk:
                    if (c.Name == "stop") return "Back to the view from above.";
                    if (c.FaceTarget != null) WalkTo = One(c.FaceTarget, null).Id;
                    return "Walk with W A S D and look around with the mouse. Press Esc to come back.";
                case Op.Rotate: return Turn(c, o => o.Yaw + c.Amount, $"Turned {{0}} {Math.Abs(c.Amount):0.#} degrees.");
                case Op.Face: return Face(c);
                case Op.Resize: return Resize(c);
                case Op.Lanes: return Lanes(c);
                case Op.Sink: return Sink(c);
                case Op.Recolor:
                {
                    var list = Many(c.Targets);
                    var color = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color;
                    bool shade = color == "-" || color == "+"; var had = list.Select(o => o.Color).ToList();
                    foreach (var o in list) o.Color = PickColor(color, o.Id, o.Color);
                    s.SetFocus(list.Select(o => o.Id));
                    if (shade && list.Select(o => o.Color).SequenceEqual(had)) throw new Reject(ErrorKind.InvalidValue, $"{Capital(list[0].Name)} is {list[0].Color}, and I don't have a {(color == "-" ? "darker" : "lighter")} shade of that.");
                    if (shade) return $"Coloured {Describe(list)} {string.Join(" and ", list.Select(o => o.Color).Distinct())}.";
                    return $"Coloured {Describe(list)} {(color == "*" ? list.Count == 1 ? list[0].Color : "in different colours" : color)}.";
                }
                case Op.Ambience:
                    switch (c.Name)
                    {
                        case "time": s.Time = c.Color; return $"It is now {c.Color}.";
                        case "weather": s.Weather = c.Color; return c.Color == "clear" ? "The sky is clear." : $"Weather set to {c.Color}.";
                        case "ground": s.Ground = c.Color; return $"The ground is now {c.Color}.";
                        default: s.Lights = c.Color; return $"Lights {c.Color}.";
                    }
                case Op.Tip: return Tip(c);
                case Op.Swap: return Swap(c);
                case Op.Replace: return Replace(c);
                case Op.Floors: return SetFloors(c);
                case Op.AddScene: return AddScene(c);
                case Op.Ask: return Answer(c);
                case Op.Delete: return Delete(c);
                case Op.Duplicate: return Duplicate(c);
                case Op.Clear: s.Objects.Clear(); s.Focus.Clear(); s.History.Clear(); s.Ground = ""; return "Cleared the scene.";
                case Op.Save:
                    if (Store == null) throw new Reject(ErrorKind.InvalidValue, "Saving isn't available here.");
                    Store.Save(c.Name, s.Clone()); return $"Saved as \"{c.Name}\".";
                case Op.Load:
                    var loaded = Store?.Load(c.Name);
                    if (loaded == null) throw new Reject(ErrorKind.MissingReference, $"There is no saved scene called \"{c.Name}\".");
                    s = loaded; return $"Loaded \"{c.Name}\".";
                default: return c.Op == Op.Help && c.Name != null ? c.Name : "You can add, move, surround, stack, scatter, flip, tip, rotate, resize, colour, swap, replace, copy or delete things, change the time of day, weather and ground, and ask for whole scenes such as a park or a city. You can join several of these in one sentence. The guide (press Guide or F2) lists every keyword and all " + Catalog.Types.Count + " objects. Say \"walk inside\" to look around on foot.";
            }
        }

        // ---- adding and moving ----

        /// <summary>The next darker or lighter colour there is.</summary>
        static string Shade(string of, bool darker)
        {
            if (of == null) return darker ? "dark gray" : "light gray";
            var steps = darker ? "white>light gray>gray>dark gray>black pink>red>dark red yellow>gold>brown>black orange>brown beige>brown light blue>blue>dark blue cyan>turquoise>dark green light green>green>dark green purple>dark blue"
                : "black>dark gray>gray>light gray>white dark red>red>pink>white brown>beige>white gold>yellow>white orange>yellow dark blue>blue>light blue>white turquoise>cyan>light blue dark green>green>light green>white purple>pink";
            int i = (" " + steps.Replace("light ", "light_").Replace("dark ", "dark_") + " ").IndexOf(of.Replace(' ', '_') + ">", StringComparison.Ordinal); if (i < 0) return of;
            var rest = (" " + steps.Replace("light ", "light_").Replace("dark ", "dark_") + " ").Substring(i + of.Length + 1); int end = rest.IndexOfAny(new[] { '>', ' ' }); return rest.Substring(0, end).Replace('_', ' ');
        }

        static string PickColor(string color, int seed, string not)
        {
            if (color == "-" || color == "+") return Shade(not, color == "-");
            if (color != "*") return color;
            var all = Catalog.Colors.Keys.Where(k => k != not && !k.Contains(" ") && k != "black" && k != "gray").ToList();
            return all[new Random(seed * 31 + 7).Next(all.Count)];
        }

        string Add(Command c)
        {
            if (!Solver.Baseline && c.MayMoveExisting && c.Vague && c.Place != null && c.Place.Kind == RelationKind.Along && c.Name == null && c.Type != "" && new Ref { Type = c.Type, Color = c.Color, Definite = true, Plural = true, Text = "the " + Plural(c.Type) } is Ref those && Matches(those).Count > 1)
                return Move(new Command { Op = Op.Move, Targets = { those }, Place = c.Place, FaceTarget = c.FaceTarget, Toggle = c.Toggle });
            if (!Solver.Baseline) { var human = HumanAdd(ref c); if (human != null) return human; }
            var wide = AddWide(c); if (wide != null) return wide;
            if (c.Type == "")
            {
                var same = s.Focus.Select(s.Find).LastOrDefault(o => o != null) ?? throw new Reject(ErrorKind.MissingReference, "Another what? Name the object.");
                c = Copy(c); c.Type = same.Type; c.Color = c.Color ?? same.Color; c.Floors = c.Floors > 0 ? c.Floors : same.Floors; if (c.Scale == 1) c.Scale = same.Scale;
            }
            if (c.MayMoveExisting && (c.Count == 1 || c.Vague))
            {
                var r = new Ref { Type = c.Type, Color = c.Color, Definite = true, Plural = c.Vague, Text = "the " + c.Type };
                if (Matches(r).Count > 0) return Move(new Command { Op = Op.Move, Targets = { r }, Place = c.Place ?? new Placement { Kind = RelationKind.Center }, FaceTarget = c.FaceTarget });
                notes.Add($"There was no {c.Type} yet, so I added {(c.Vague ? "some" : "one")}.");
            }
            if (c.Floors == 0 && Catalog.Get(c.Type).HasFloors && (c.Count > 1 || c.Vague)) { c = Copy(c); c.Floors = -1; } // a skyline rather than clones
            var anchors = c.With ? s.Focus.ToList() : null;

            placing = c.Type; Supply(c.Place);

            // "a cup on each table", "four tables with a lamp": once per object.
            var each = new List<SceneObject> { null };
            if (c.Place != null && c.Place.Refs.Count == 1 && c.Place.Kind != RelationKind.Between && (c.Place.Refs[0].All || c.With && c.Place.Refs[0].Pronoun))
                each = EachOf(c.Place.Refs[0], c.Place.Kind, c);
            // "four houses each with a driveway and a car in the driveway": one in each of the new driveways.
            else if (c.With && c.Place != null && c.Place.Refs.Count == 1 && c.Place.Kind != RelationKind.Between && c.Place.Refs[0] is Ref one && one.Type != null && !one.Plural && !one.Indefinite && one.Number == 0 && one.Ordinal == 0 && Matches(one).Where(Born).ToList() is List<SceneObject> own && own.Count > 1)
                each = own;
            var made = new List<SceneObject>();
            if (c.Place != null && c.Place.Kind == RelationKind.Between && c.Place.Refs.Count == 1 && Resolve(c.Place.Refs[0], null, null) is List<SceneObject> inRow && inRow.Count > 2) { made = Gaps(c, inRow); each.Clear(); }
            foreach (var target in each)
            {
                var refs = target != null ? new List<SceneObject> { target } : PlaceRefs(c.Place, null);
                var place = Fronted(Settle(c.Place, c.Type, c.Scale, refs, c.Count > 1 || c.Vague), refs);
                int count = c.Vague && c.Count == 3 && place.Layout == Layout.Scatter && refs.Count == 0 ? 10 : c.Count;
                if (c.Vague && refs.Count > 0 && place.Kind == RelationKind.Around) count = Encircling(c, refs[0]);
                else if (c.Vague && c.Fill) count = place.Kind == RelationKind.On ? 16 : Math.Max(8, Math.Min(40, (int)(260 / Math.Max(4, Footprint(c)))));
                else if (c.Vague && c.Count == 0) count = 6;
                else if (c.Vague && each.Count > 1 && place.Kind != RelationKind.Around) count = 1;
                if (s.Objects.Count + (c.Fill ? 1 : count) > MaxObjects) throw new Reject(ErrorKind.InvalidValue, $"The scene is limited to {MaxObjects} objects.");
                // A number the user gave is a promise; a vague amount shrinks until it fits.
                for (; ; count--)
                {
                    var safe = c.Vague ? s.Clone() : null;
                    try { made.AddRange(c.Fill ? FillUp(c, place, refs, count) : Create(c, place, refs, count)); break; }
                    catch (Reject) when (c.Vague && !c.Fill && count > 1)
                    {
                        s = safe; made = made.Select(m => s.Find(m.Id)).ToList(); refs = refs.Select(r => s.Find(r.Id)).ToList();
                    }
                }
            }
            if (c.FaceTarget != null) FaceAll(made, c.FaceTarget, c.Toggle);
            else if (c.Direction.X != 0 || c.Direction.Z != 0) foreach (var o in made) { o.Yaw = SpatialSolver.YawTowards(c.Direction); RequireFit(o, null, "turn"); }
            foreach (var o in made) Park(o);
            if (c.Amount > 0 && made.Count > 1) Climb(made, c.Amount);
            NoteUse(c, made);
            s.SetFocus(anchors != null && anchors.Count > 0 && recipe == null ? anchors : made.Select(o => o.Id));
            // "add a small tree and a big tree. make them the same size": both; "a sofa facing the tv with a table between them": the sofa and the tv.
            if (!c.With && done.Count > 0 && done[done.Count - 1].Op == Op.Add) s.Group = s.Objects.Where(Born).Select(o => o.Id).ToList();
            else if (made.Count == 1 && !c.With) { var with = c.FaceTarget != null ? Resolve(c.FaceTarget, null, null) : made[0].RefIds.Select(s.Find).Where(o => o != null).ToList(); if (with.Count == 1 && with[0] != made[0]) s.Group = new List<int> { with[0].Id, made[0].Id }; }
            return $"Added {Describe(made)}.";
        }

        static Command Copy(Command c) => new Command { Op = c.Op, Type = c.Type, Color = c.Color, Count = c.Count, Scale = c.Scale, Length = c.Length, Lanes = c.Lanes, Bikes = c.Bikes, MayMoveExisting = c.MayMoveExisting, Vague = c.Vague, Fill = c.Fill, With = c.With, Pose = c.Pose, Toggle = c.Toggle, Floors = c.Floors, ColorFrom = c.ColorFrom, Place = c.Place, FaceTarget = c.FaceTarget, Direction = c.Direction, Name = c.Name, PerSide = c.PerSide, Amount = c.Amount, WithMore = c.WithMore, Targets = c.Targets, Otherwise = c.Otherwise, Called = c.Called, Inward = c.Inward, Tall = c.Tall };

        static ObjectType TypeOf(Command c) => Catalog.Get(c.Type).WithFloors(Math.Max(0, c.Floors)).WithLength(c.Length).WithLanes(c.Lanes, c.Lanes, c.Bikes, c.Bikes).Posed(c.Pose);
        static float Footprint(Command c) { var z = TypeOf(c).Size * c.Scale; return (z.X + 0.6f) * (z.Z + 0.6f); }

        /// <summary>A natural number of objects to go round something, from its perimeter.</summary>
        static int Encircling(Command c, SceneObject r)
        {
            var z = TypeOf(c).Size * c.Scale; float each = Math.Max(z.X, z.Z);
            float around = 2 * (r.Size.X + r.Size.Z + 2 * each);
            return Math.Max(4, Math.Min(12, (int)(around / (each + 0.55f))));
        }

        SceneObject New(Command c, string color)
        {
            var o = s.Create(c.Type, null, c.Scale); o.Called = c.Called ?? ""; o.Pose = c.Pose; o.Length = c.Length; if (o.Def.Road) { o.Lanes = o.CrossLanes = c.Lanes == 2 ? 0 : c.Lanes; o.Bikes = o.CrossBikes = c.Bikes; } o.Floors = Math.Max(0, c.Floors); if (color != null) o.Color = PickColor(color, o.Id, null);
            if (c.Floors < 0 && Catalog.Get(c.Type).HasFloors) o.Floors = 2 + (o.Number * 7 + 3) % 13;
            else if (c.Floors < 0) o.Scale *= 0.7f + (o.Number * 5 % 9) * 0.1f;
            s.Objects.Add(o); return o; // added first so numbering advances; unplaced ones are ignored while placing
        }

        List<SceneObject> Create(Command c, Placement place, List<SceneObject> refs, int count)
        {
            var color = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color;
            var made = new List<SceneObject>();
            for (int i = 0; i < count; i++) made.Add(New(c, color));
            Arrange(made, place, refs, null, false);
            return made;
        }

        /// <summary>Adds up to a number of objects, stopping quietly when no more fit.</summary>
        List<SceneObject> FillUp(Command c, Placement place, List<SceneObject> refs, int count)
        {
            var made = new List<SceneObject>();
            for (int i = 0; i < count && s.Objects.Count < MaxObjects; i++)
            {
                var o = New(c, c.Color); string why;
                bool ok = place.Kind == RelationKind.None ? Solver.PlaceScattered(s, o, null, null, out why) : Solver.Place(s, o, place.Kind, refs, -1, null, out why);
                if (ok) { made.Add(o); continue; }
                s.Objects.Remove(o); if (made.Count == 0) throw Refuse(why); break;
            }
            return made;
        }

        /// <summary>Decides what a loose "to", "with" or "at" means for these particular objects.</summary>
        Placement Settle(Placement p, string type, float scale, List<SceneObject> refs, bool several)
        {
            var t = Catalog.Get(type);
            if (p == null || p.Kind == RelationKind.None && p.Layout == Layout.None)
            {
                // Vehicles belong on the road when there is one, and roads continue each other.
                if (Solver.Baseline || !(t.Vehicle || t.Road) || several && t.Vehicle && s.Objects.Count(o => o.Def.Road) == 0) return p ?? new Placement();
                var road = s.Objects.LastOrDefault(o => o.Def.Road && o.Pose == Pose.Upright);
                if (road == null) return p ?? new Placement();
                refs.Add(road); return new Placement { Kind = t.Vehicle ? RelationKind.On : RelationKind.RightOf, Loose = true };
            }
            if (!p.Loose || refs.Count == 0) return p;
            var r = refs[0];
            // "a street with some houses": along it, never in the middle of the traffic.
            if (r.Def.Road && r.Def.Stretches && !t.Vehicle && !t.Road && !t.OnRoads && !t.Flat && !Roadworks.Contains(type)) return new Placement { Kind = RelationKind.Along, Refs = p.Refs, Sides = several ? 0 : 1, Loose = true }; var probe = new SceneObject { Type = type, Scale = scale, Position = r.Position, Yaw = r.Yaw };
            bool small = Math.Max(probe.Size.X, probe.Size.Z) < 0.75f * Math.Max(r.Def.SurfaceW, r.Def.SurfaceD) * r.Scale && (probe.Size.Y < 1.2f || r.Def.Road);
            var kind = r.Def.CanSupport && !r.Def.Rooftop && (small || t.Vehicle && r.Def.Road) && !(t.Seat && r.Def.FocusPoint) ? RelationKind.On : t.Seat && r.Def.FocusPoint && several ? RelationKind.Around : RelationKind.Near;
            return new Placement { Kind = kind, Layout = p.Layout, Distance = p.Distance, Loose = true };
        }

        void FaceAll(List<SceneObject> list, Ref target, bool away = false)
        {
            var aim = Aim(target, list);
            foreach (var o in list)
            {
                var t = aim(o); float To() => Norm(FacingYaw(o, t) + (away ? 180 : 0)); o.Yaw = To();
                if (!Fits(o) && Born(o)) { var at = o.Position; bool ok = false; for (float d = 0.2f; d < 3 && !ok; d += 0.2f) for (int k = 0; k < 12 && !ok; k++) { o.Position = at + new Vec3(0, 0, d).Rotated(k * 30); o.Yaw = To(); ok = Fits(o); } if (ok) { Forget(o); continue; } o.Position = at; }
                if (!Fits(o)) throw new Reject(ErrorKind.NoSpace, $"There isn't room to turn the {o.Type} that way.");
            }
        }

        void Arrange(List<SceneObject> group, Placement p, List<SceneObject> refs, HashSet<int> alsoIgnore, bool keepYaw)
        {
            if (ArrangeWide(group, p, refs, alsoIgnore, keepYaw)) return;
            var kind = p?.Kind ?? RelationKind.None; float distance = p?.Distance ?? -1;
            // "under the streetlight" is beside the pole.
            if (kind == RelationKind.Under && refs.Count == 1 && refs[0].Def.Clearance <= 0 && refs[0].Size.Y > 1.5f && Math.Max(refs[0].Size.X, refs[0].Size.Z) < 1 && refs[0].Def.Group != "People and animals") kind = RelationKind.Near;
            if (kind == RelationKind.Above) throw new Reject(ErrorKind.ImpossiblePlacement, "Objects can't float in the air. Try \"on\" instead.");
            var ignore = new HashSet<int>(group.Select(g => g.Id)); if (alsoIgnore != null) ignore.UnionWith(alsoIgnore);
            if (kind == RelationKind.Corner || kind == RelationKind.Wall) Solver.Room = RoomFor(group);
            Solver.Further = Further; Solver.Corner = CornerFor(p, group); Solver.Spacing = p?.Every ?? -1; Solver.Rows = p?.Rows ?? 0; Solver.Middle = Center(p, group);
            string why;
            if (p != null && p.Layout == Layout.Stack && group.Count > 1)
            {
                // Largest at the bottom; each one rests on the one below.
                var order = group.OrderByDescending(g => g.Size.X * g.Size.Z).ToList();
                for (int i = 0; i < order.Count; i++)
                {
                    if (i > 0 && !order[i - 1].Def.CanSupport) throw new Reject(ErrorKind.ImpossiblePlacement, $"A {order[i - 1].Type} doesn't have a flat top, so nothing can be stacked on it.");
                    if (!Solver.Place(s, order[i], i == 0 ? kind : RelationKind.On, i == 0 ? refs : new List<SceneObject> { order[i - 1] }, i == 0 ? distance : -1, ignore, out why)) throw i > 0 && order[i].Type == order[i - 1].Type && why.Contains("too big") ? new Reject(ErrorKind.ImpossiblePlacement, $"{Capital(Plural(order[i].Type))} can't be stacked, because their flat part is too small to hold another one.") : Refuse(why);
                    ignore.Remove(order[i].Id);
                }
                return;
            }
            if (p != null && p.Layout == Layout.Scatter && (kind == RelationKind.None || refs.Count > 0 && kind != RelationKind.On && kind != RelationKind.Under && kind != RelationKind.Between))
            {
                foreach (var o in group) { if (!Solver.PlaceScattered(s, o, refs.FirstOrDefault(), ignore, out why)) throw Refuse(why); ignore.Remove(o.Id); }
                return;
            }
            if (p != null && p.Layout != Layout.None && p.Layout != Layout.Scatter && !(kind == RelationKind.Around && p.Layout == Layout.Circle) && group.Count > 1)
            { if (!Solver.PlaceLayout(s, group, p.Layout, kind, refs, distance, ignore, out why)) throw Refuse(why); if (!keepYaw && p.Layout != Layout.Circle) Attend(group, refs, ignore); return; }
            if (kind == RelationKind.Around && refs.Count > 0 && group.Count > 1 && !Solver.Baseline)
            { if (!Solver.PlaceAround(s, group, refs[0], distance, ignore, out why) && !(distance < 0 && refs[0].SupportId == 0 && group.Count > 2 && Rings(group, refs[0].Bounds, ignore))) throw Refuse(why); return; }
            // Several things beside a road are spread along it; several things beside something narrow stand in a row.
            bool side = kind == RelationKind.Behind || kind == RelationKind.InFront || kind == RelationKind.LeftOf || kind == RelationKind.RightOf;
            if (side && group.Count > 20 && refs.Count == 1 && !refs[0].Def.Road && !group[0].Def.Road && !Solver.Baseline && Solver.PlaceLayout(s, group, Layout.Grid, kind, refs, distance, ignore, out _)) { if (!keepYaw) Attend(group, refs, ignore); return; } // a crowd stands in a block, not in one long row
            if (side && group.Count > 1 && refs.Count == 1 && !Solver.Baseline)
            {
                if (refs[0].Def.Road && refs[0].Def.Stretches && !group[0].Def.Road && Math.Abs(refs[0].Yaw % 180) < 1 && (kind == RelationKind.Behind || kind == RelationKind.InFront) && LineUp(group, refs[0], 1, kind == RelationKind.Behind == (Math.Abs(refs[0].Yaw % 360) < 90) ? 1 : -1, -1, distance, ignore, keepYaw, false, out _) == group.Count) return;
                var width = kind == RelationKind.Behind || kind == RelationKind.InFront ? refs[0].Size.X : refs[0].Size.Z;
                if (group.Sum(g => g.Size.X) > width && Solver.PlaceLayout(s, group, Layout.Row, kind, refs, distance, ignore, out _)) { if (!keepYaw) Attend(group, refs, ignore); return; }
            }
            foreach (var o in group)
            {
                if (!Solver.Place(s, o, kind, refs, distance, ignore, out why, keepYaw) &&
                    !((side || kind == RelationKind.Near) && refs.Count == 1 && distance < 0 && o.Def.Outdoor && o.Size.X > 2 && !Solver.Baseline && Further(o, refs[0], kind, ignore)) &&
                    !(kind == RelationKind.Center && refs.Count == 0 && NearMiddle(o, ignore)) &&
                    !(kind == RelationKind.On && refs.Count > 0 && o.Def.Vehicle && !Solver.Baseline && LongerRoad(o, refs, ignore)) &&
                    !(p != null && p.Loose && Solver.Place(s, o, refs.Count > 0 && !refs[0].Def.Road && kind != RelationKind.Near ? RelationKind.Near : RelationKind.None, refs[0].Def.Road ? new List<SceneObject>() : refs, -1, ignore, out _))) throw Refuse(why);
                ignore.Remove(o.Id);
            }
        }

        static Reject Refuse(string why) => new Reject(why.Contains("enough free room") ? ErrorKind.NoSpace : ErrorKind.ImpossiblePlacement, why);

        string Move(Command c)
        {
            if (c.Name == "sides") return MoveToSides(c);
            if (c.Name == "off") return MoveOff(c);
            if (c.Name == "across") return MoveAcross(c);
            if (c.Place != null && c.Place.How == "toward") return MoveToward(c);
            c = StandIn(c);
            if (c.Targets.Count == 1 && c.Targets[0].Type == "person" && c.Targets[0].All && c.Place != null && !s.Objects.Any(o => o.Type == "person")) { notes.Add("There was nobody yet, so I added some people."); return Add(new Command { Op = Op.Add, Type = "person", Count = 3, Vague = true, Place = new Placement { Kind = c.Place.Kind, Refs = c.Place.Refs, How = c.Place.How, Word = c.Place.Word }, FaceTarget = c.FaceTarget, Toggle = c.Toggle }); }
            var movers = Many(c.Targets); placing = movers[0].Type;
            var human = HumanMove(c, movers); if (human != null) return human;
            // "duplicate it 3 times and line them up": the original belongs in the row too.
            if (c.Place != null && c.Place.Layout != Layout.None && c.Place.Kind == RelationKind.None && c.Targets.All(t => t.Pronoun && t.Plural) && s.Group.Count > movers.Count && movers.All(m => s.Group.Contains(m.Id))) movers = s.Group.Select(s.Find).Where(o => o != null).ToList();
            var ids = new HashSet<int>(movers.Select(m => m.Id)); Supply(c.Place);
            var refs = PlaceRefs(c.Place, ids);
            var place = Fronted(c.Place != null && c.Place.Loose ? Settle(c.Place, movers[0].Type, movers[0].Scale, refs, movers.Count > 1) : c.Place, refs);
            foreach (var r in refs) Detach(r, ids);
            // "line the houses up along the road": with their walkways, and on a longer road when they need one.
            bool street = place != null && place.Kind == RelationKind.Along && place.Every < 0 && refs.Count == 1 && refs[0].Def.Road && refs[0].Def.Stretches && movers.Count > 1 && movers.All(Doored) && c.FaceTarget == null && !TurnedByHand; var safe = street ? s.Clone() : null;
            if (street && (movers.Count > 6 || s.Objects.Any(p => movers.Any(m => Serves(p, m))))) return TidyUp(new Command { Op = Op.Tidy, Targets = c.Targets });
            try { Relocate(movers, () => { Arrange(movers, place, refs, new HashSet<int>(s.Dependents(ids).Select(d => d.Id)), false); foreach (var o in movers) Park(o); }); }
            catch (Reject e) when (street && e.Kind == ErrorKind.NoSpace) { s = safe; return TidyUp(new Command { Op = Op.Tidy, Targets = c.Targets }); }
            if (c.FaceTarget != null) FaceAll(movers, c.FaceTarget, c.Toggle);
            s.SetFocus(ids);
            return $"Moved {Describe(movers)}.";
        }

        /// <summary>"put the buildings on both sides of the road": half on each side.</summary>
        string MoveToSides(Command c)
        {
            if (c.Otherwise != null && Matches(c.Targets[0]).Count == 0) { notes.Add($"There was no {c.Otherwise[0].Type} yet, so I added some."); return string.Join(" ", c.Otherwise.Select(Add)); }
            var movers = Many(c.Targets); var mid = Guides(c.Place.Refs[0], false)[0];
            if (movers.Contains(mid)) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {mid.Type} can't be on both sides of itself.");
            // One thing can't be in two places: use another of its kind when there is one, otherwise add one.
            var other = movers.Count == 1 ? s.Objects.Where(x => x != movers[0] && x != mid && x.Type == movers[0].Type).OrderBy(x => Vec3.FlatDistance(x.Position, mid.Position)).FirstOrDefault() : null;
            if (other != null) { movers.Add(other); notes.Add($"I used {other.Name} for the other side."); }
            if (movers.Count == 1)
            {
                var o = movers[0]; var twin = s.Create(o.Type, o.Color, o.Scale); twin.Pose = o.Pose; twin.Floors = o.Floors; twin.Length = o.Length; twin.Width = o.Width; twin.Lanes = o.Lanes; twin.Bikes = o.Bikes; twin.Sunk = o.Sunk; twin.Yaw = o.Yaw; twin.Position = o.Position;
                if (s.Objects.Count >= MaxObjects) throw new Reject(ErrorKind.InvalidValue, $"The scene is limited to {MaxObjects} objects.");
                s.Objects.Add(twin); movers.Add(twin); notes.Add($"One {o.Type} can't be on both sides, so I added a second one.");
            }
            var ids = new HashSet<int>(movers.Select(m => m.Id)); Detach(mid, ids);
            var kinds = Ends(mid); Reject tight = null; var safe = s.Clone();
            if (mid.Def.Road && movers.Count > 1 && movers.All(Doored) && c.Place.Every < 0 && (Chain(mid).Count > 1 || s.Objects.Any(p => movers.Any(m => Serves(p, m))))) return TidyUp(new Command { Op = Op.Tidy, Targets = c.Targets });
            // No room as things stand: line the whole street up afresh, longer if need be.
            if (mid.Def.Road && movers.Count > 1 && movers.All(Doored) && !TurnedByHand) try { Half(); } catch (Reject e) when (e == tight || e.Kind == ErrorKind.NoSpace) { s = safe; return TidyUp(new Command { Op = Op.Tidy, Targets = c.Targets }); }
            else Half();
            s.SetFocus(ids);
            return $"Moved {Describe(movers)} to both sides of the {mid.Type}.";
            void Half() => Relocate(movers, () =>
            {
                var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id)); waiting.UnionWith(ids);
                if (mid.Def.Stretches) { if (LineUp(movers, mid, 2, SideOf(mid, movers[0]), c.Place.Every, -1, waiting, TurnedByHand, false, out string why) == 0) { tight = Refuse(why); throw tight; } return; }
                for (int side = 0; side < 2; side++)
                {
                    var half = movers.Where((m, i) => i % 2 == side).ToList();
                    Arrange(half, new Placement { Kind = kinds[side], Layout = half.Count > 1 ? Layout.Row : Layout.None }, new List<SceneObject> { mid }, waiting, false);
                    waiting.ExceptWith(half.Select(h => h.Id));
                }
            });
        }

        /// <summary>"move the house across the street": to the opposite side of it.</summary>
        string MoveAcross(Command c)
        {
            var movers = Many(c.Targets); var ids = new HashSet<int>(movers.Select(m => m.Id)); var mid = One(c.Place.Refs[0], null, ids);
            var from = movers[0].Position - mid.Position; var side = mid.Def.Road ? new Vec3(0, 0, 1).Rotated(mid.Yaw) : Math.Abs(from.X) > Math.Abs(from.Z) ? new Vec3(1, 0, 0) : new Vec3(0, 0, 1);
            var to = side * (from.X * side.X + from.Z * side.Z > 0 ? -1 : 1);
            var kind = Math.Abs(to.X) > Math.Abs(to.Z) ? to.X < 0 ? RelationKind.LeftOf : RelationKind.RightOf : to.Z < 0 ? RelationKind.InFront : RelationKind.Behind;
            Detach(mid, ids);
            Relocate(movers, () => Arrange(movers, new Placement { Kind = kind, Layout = movers.Count > 1 ? Layout.Row : Layout.None }, new List<SceneObject> { mid }, new HashSet<int>(s.Dependents(ids).Select(d => d.Id)), false));
            s.SetFocus(ids);
            return $"Moved {Describe(movers)} to the other side of the {mid.Type}.";
        }

        /// <summary>"move the buildings so they are not on the road": only those that are in the way move, to the nearest free ground.</summary>
        string MoveOff(Command c)
        {
            var movers = Many(c.Targets); var refs = new List<SceneObject>();
            foreach (var r in c.Place.Refs) { var q = new Ref { Type = r.Type, Color = r.Color, Number = r.Number, Ordinal = r.Ordinal, Pronoun = r.Pronoun, Text = r.Text, Definite = r.Definite, Plural = true }; refs.AddRange(Resolve(q, null, null)); }
            refs.RemoveAll(movers.Contains);
            var where = "the " + string.Join(" and the ", refs.Select(r => r.Type).Distinct().Select(t => refs.Count(r => r.Type == t) > 1 ? Plural(t) : t));
            var blocked = movers.Where(m => refs.Any(r => m.SupportId == r.Id || Bounds3.FlatGap(m.Bounds, r.Bounds) < 0.05f)).ToList();
            s.SetFocus(movers.Select(m => m.Id));
            if (blocked.Count == 0) return $"{Capital(Describe(movers))} {(movers.Count == 1 ? "is" : "are")} already clear of {where}.";
            var ids = new HashSet<int>(blocked.Select(m => m.Id));
            Relocate(blocked, () =>
            {
                var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id)); waiting.UnionWith(ids);
                foreach (var o in blocked)
                {
                    // Try each side of what it stands on, nearest first.
                    var from = o.Position; SceneObject best = null; string why = null;
                    foreach (var r in refs.Where(r => o.SupportId == r.Id || Bounds3.FlatGap(o.Bounds, r.Bounds) < 0.05f).ToList())
                        foreach (var k in new[] { RelationKind.Behind, RelationKind.InFront, RelationKind.LeftOf, RelationKind.RightOf })
                        {
                            var t = o.Clone(); if (!Solver.Place(s, t, k, new[] { r }, -1, waiting, out why, true) || refs.Any(x => Bounds3.FlatGap(t.Bounds, x.Bounds) < 0.05f)) continue;
                            if (best == null || Vec3.FlatDistance(t.Position, from) < Vec3.FlatDistance(best.Position, from)) best = t;
                        }
                    if (best == null) throw Refuse(why ?? $"There isn't enough free room beside {where}.");
                    o.Position = best.Position; o.Yaw = best.Yaw; o.SupportId = best.SupportId; o.Relation = best.Relation; o.RefIds = best.RefIds; o.Distance = best.Distance; waiting.Remove(o.Id);
                }
            });
            return $"Moved {Describe(blocked)} clear of {where}.";
        }

        /// <summary>
        /// "Move the table next to the chair" when the chair is there because of the table: the chair stops
        /// depending on the table. If the chair physically rests on it, the request is impossible.
        /// </summary>
        void Detach(SceneObject r, HashSet<int> movers)
        {
            var dependents = new HashSet<int>(s.Dependents(movers).Select(d => d.Id));
            for (var o = r; o != null && dependents.Contains(o.Id); o = s.Find(o.SupportId))
            {
                if (movers.Contains(o.SupportId)) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {r.Type} is resting on what you want to move.");
                o.Relation = RelationKind.None; o.RefIds.Clear(); o.Distance = -1;
            }
        }

        string MoveBy(Command c)
        {
            var movers = Many(c.Targets);
            var ids = new HashSet<int>(movers.Select(m => m.Id));
            // "drive the car forward" goes the way the car points; anything else goes the way the screen shows.
            Func<SceneObject, Vec3> way = o => c.Name == "own" && o.Def.Vehicle ? (c.Direction.Z != 0 ? new Vec3(0, 0, c.Direction.Z) : c.Direction).Rotated(o.Yaw) : c.Name == "viewer" && Viewer != null ? Toward(o.Position, Viewer.Value.Position) : c.Direction;
            Relocate(movers, () =>
            {
                foreach (var o in movers) if (!ids.Contains(o.SupportId)) o.Position += way(o) * c.Amount;
                foreach (var o in movers) if (ids.Contains(o.SupportId)) o.Position += way(s.Find(o.SupportId)) * c.Amount;
                var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id));
                foreach (var o in movers)
                {
                    if (o.SupportId != 0 && !RelationChecker.Supported(s, o)) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {o.Type} would fall off the {s.Find(o.SupportId).Type}. Try a smaller distance.");
                    if (!RelationChecker.InRoom(o)) throw new Reject(ErrorKind.ImpossiblePlacement, $"That would push the {o.Type} out of the room.");
                    var hit = s.Objects.FirstOrDefault(x => x != o && !waiting.Contains(x.Id) && o.Collides(x));
                    if (hit != null) throw new Reject(ErrorKind.NoSpace, $"The {hit.Type} is in the way." + (hit.Def.Road ? $" Say \"move it across the {hit.Type}\" to put it on the other side." : ""));
                    if (!RelationChecker.Holds(s, o)) SpatialSolver.Remember(o, RelationKind.None, new SceneObject[0], -1);
                }
            });
            s.SetFocus(ids);
            return $"Moved {Describe(movers)}.";
        }

        string Turn(Command c, Func<SceneObject, float> yaw, string message)
        {
            var list = Many(c.Targets);
            Relocate(list, () =>
            {
                var waiting = new HashSet<int>(s.Dependents(list.Select(o => o.Id)).Select(d => d.Id));
                int stuck = 0;
                foreach (var o in list) { float was = o.Yaw; o.Yaw = yaw(o) % 360; if (!Fits(o, waiting)) Nudge(o, waiting); if (list.Count > 6 && stuck < list.Count - 1 && !Fits(o, waiting)) { o.Yaw = was; if (stuck++ == 0) notes.Add("Some had no room to turn and stayed as they were."); continue; } RequireFit(o, waiting, "turn"); if (!RelationChecker.Holds(s, o)) Forget(o); }
            });
            s.SetFocus(list.Select(o => o.Id));
            return string.Format(message, Describe(list));
        }

        string Face(Command c)
        {
            if (c.Targets.Count == 1 && c.FaceTarget?.Type == "street" && !c.Targets[0].Pronoun && !c.Targets[0].Plural && !c.Targets[0].All && c.Targets[0].Number == 0 && s.Focus.Count != 1 && Matches(c.Targets[0]) is List<SceneObject> several && several.Count > 1 && several.All(Doored))
            { c = Copy(c); c.Targets = new List<Ref> { new Ref { Type = c.Targets[0].Type, Family = c.Targets[0].Family, Color = c.Targets[0].Color, Plural = true, Definite = true, Text = c.Targets[0].Text } }; notes.Add($"There are {several.Count}, so I turned all of them."); }
            var list = Many(c.Targets); var aim = c.FaceTarget != null ? Aim(c.FaceTarget, list) : null; var t = aim?.Invoke(list[0]);
            if (aim != null && list.Count > 1 && list.Contains(t)) { list.Remove(t); c = Copy(c); c.Targets = list.Select(o => new Ref { Type = o.Type, Number = o.Number, Definite = true, Text = o.Name }).ToList(); aim = Aim(c.FaceTarget, list); t = aim(list[0]); }
            if (c.Name == "fix") return Turn(c, Righted, "Turned {0} around.");
            if (c.Name == "alike") { if (list.Count < 2) throw new Reject(ErrorKind.MissingReference, "That needs at least two objects."); float first = list[0].Yaw; return Turn(c, o => first, "Turned {0} the same way."); }
            if (c.Name == "inward") { var ring = Many(c.Targets); FaceInward(ring, new List<SceneObject>(), c.Inward < 0); s.SetFocus(ring.Select(o => o.Id)); return $"Turned {Describe(ring)} {(c.Inward < 0 ? "outwards" : "inwards")}."; }
            if (c.Name == "mutual")
            {
                if (list.Count < 2) throw new Reject(ErrorKind.MissingReference, "That needs at least two objects.");
                var sum = new Vec3(); foreach (var o in list) sum += o.Position;
                return Turn(c, o => SpatialSolver.YawTowards((sum - o.Position) * (1f / (list.Count - 1)) - o.Position), "Turned {0} to face each other.");
            }
            // On a street a car can only point one way or the other.
            if (t != null && list.All(o => o.Def.Vehicle && o.SupportId != 0 && s.Find(o.SupportId).Def.Road))
                return Turn(c, o => { var r = s.Find(o.SupportId); return Norm(SpatialSolver.YawTowards(new Vec3(Local(r, t.Position).X - Local(r, o.Position).X > 0 != c.Toggle ? 1 : -1, 0, 0).Rotated(r.Yaw))); }, "Turned {0} " + (c.Toggle ? "away from " : "to face ") + "the " + t.Type + ".");
            return Turn(c, o =>
            {
                if (aim != null && o == aim(o)) throw new Reject(ErrorKind.ImpossiblePlacement, "An object can't face itself.");
                if (t != null) return Norm(FacingYaw(o, aim(o)) + (c.Toggle ? 180 : 0));
                return SpatialSolver.YawTowards((c.Name == "viewer" && Viewer != null ? Viewer.Value.Position - o.Position : c.Direction) * (c.Toggle ? -1 : 1));
            }, "Turned {0} " + (c.Toggle ? "away from " : "to face ") + (t != null ? "the " + t.Type : "that way") + ".");
        }

        /// <summary>"very long" is a few times what it was; "as long as possible" goes from one end of the ground to the other.</summary>
        static float Longest(Command c, float now) => c.Amount > 4 ? Catalog.RoomHalf * 2 : Math.Min(Catalog.RoomHalf * 2, Math.Max(120, now * 2.5f));

        /// <summary>Makes roads longer or shorter, sliding them along when one end has no room left.</summary>
        string Stretch(Command c, List<SceneObject> list)
        {
            bool most = false;
            foreach (var o in list)
            {
                float unit = Catalog.Get(o.Type).Size.X * o.Scale, now = unit * o.Length, room = Catalog.RoomHalf * 2;
                // "longer" means clearly longer on something that is already twelve metres.
                float times = c.Name == "times" ? c.Amount : c.Amount >= 1.8f ? c.Amount : c.Amount > 1 ? 1.5f : c.Amount == 0 ? 1 / o.Length : Math.Min(c.Amount, 0.67f);
                float want = c.Name == "longest" ? Longest(c, now) : c.Name == "total" ? c.Amount : c.Name == "metres" ? now + c.Amount : now * times;
                if (want < 2) throw new Reject(ErrorKind.InvalidValue, $"A {o.Type} has to be at least 2 metres long.");
                bool longer = want > now + 0.01f; most |= want > room; want = Math.Min(want, room);
                bool pushes = longer && !Solver.Baseline && o.Type == "street" && o.SupportId == 0;
                var along = new Vec3(1, 0, 0).Rotated(o.Yaw); var from = o.Position; float before = o.Length;
                float lean = along.X * c.Direction.X + along.Z * c.Direction.Z, offset = from.X * along.X + from.Z * along.Z;
                Relocate(new List<SceneObject> { o }, () =>
                {
                    var waiting = new HashSet<int>(s.Dependents(new[] { o.Id }).Select(d => d.Id));
                    for (float size = want; !longer || size > now + 0.4f; size -= 0.5f)
                    {
                        float slack = Math.Abs(size - now) / 2; o.Length = size / unit;
                        var shifts = new List<float> { Math.Abs(lean) > 0.5f ? Math.Sign(lean) * slack : 0, Math.Max(-slack, Math.Min(slack, -offset)) };
                        for (float d = 0.5f; d <= slack; d += 0.5f) { shifts.Add(d); shifts.Add(-d); }
                        foreach (var d in shifts) { o.Position = from + along * d; if (Fits(o, waiting)) { most |= size < want - 0.01f; if (!RelationChecker.Holds(s, o)) Forget(o); return; } }
                        if (!longer || pushes) break;
                    }
                    o.Length = before; o.Position = from;
                    if (pushes) { float got = Lengthen(new List<SceneObject> { o }, want - now, Math.Abs(lean) > 0.5f ? Math.Sign(lean) : 0, null); if (got > 0.5f) { most |= got < want - now - 0.6f; return; } o.Length = before; o.Position = from; }
                    throw new Reject(ErrorKind.NoSpace, now > room - 0.5f ? $"The {o.Type} already reaches from one end of the scene to the other." : $"There is no room to make the {o.Type} longer. Something is standing at its ends.");
                });
            }
            if (most) notes.Add("That is as long as it can be here.");
            s.SetFocus(list.Select(o => o.Id));
            return $"{Capital(Describe(list))} {(list.Count == 1 ? "is" : "are")} now {list[0].Size.X:0.#} metres long.";
        }

        string Resize(Command c)
        {
            var pieces = StretchRoads(c); if (pieces != null) return pieces;
            if (c.Name != null && c.Name != "shorter" && !Solver.Baseline && c.Targets.Count == 1 && !c.Targets[0].Plural && !c.Targets[0].All)
            {
                // Something at the end of a road needn't stop it: it grows as far as it can, on the other side if need be.
                var safe = s.Clone(); int told = notes.Count;
                try { return ResizeAll(c); }
                catch (Reject r) when (r.Kind == ErrorKind.NoSpace)
                {
                    s = safe; var road = Matches(c.Targets[0]); if (c.Targets[0].Pronoun) road = Many(c.Targets); if (road.Count != 1 || road[0].Type != "street") throw; float was = road[0].Size.X, all = Catalog.RoomHalf * 2;
                    float want = c.Name == "longest" ? Longest(c, was) : c.Name == "total" ? c.Amount : c.Name == "metres" ? was + c.Amount : was * (c.Name == "times" || c.Amount >= 1.8f ? c.Amount : 1.5f); if (want < was + 1) throw;
                    if (Lengthen(new List<SceneObject> { road[0] }, Math.Min(want, all) - was, 0, null) < 1) throw; notes.RemoveRange(told, notes.Count - told); if (road[0].Size.X < want - 0.6f) notes.Add("That is as long as it can be here."); s.SetFocus(new[] { road[0].Id });
                    return $"{Capital(road[0].Name)} is now {road[0].Size.X:0.#} metres long.";
                }
            }
            return ResizeAll(c);
        }

        string ResizeAll(Command c)
        {
            var list = Many(c.Targets);
            if (c.Name != null)
            {
                if (list.All(o => o.Def.Stretches)) return Stretch(c, list);
                if (c.Name == "metres" || c.Name == "total") throw new Reject(ErrorKind.InvalidValue, $"Only roads, paths, fences and walls can be given a length. For the {list.First(o => !o.Def.Stretches).Type}, say \"bigger\" or \"smaller\".");
                if (c.Name == "longest") c.Amount = 1.8f;
            }
            foreach (var o in list)
                if (c.Amount > 0 && (o.Scale * c.Amount < MinScale - 1e-4f || o.Scale * c.Amount > MaxScale + 1e-4f))
                    throw new Reject(ErrorKind.InvalidValue, $"The {o.Type} can only be between {MinScale * 100:0}% and {MaxScale * 100:0}% of its normal size.");
            if (c.Tall && c.Amount > 0 && list.All(o => Catalog.Get(o.Type).HasFloors))
            {   // a taller building gets more floors, not wider windows
                Refit(list, o => { int to = (int)Math.Round(o.Floors * c.Amount); o.Floors = Math.Max(1, Math.Min(ObjectType.MaxFloors, to == o.Floors ? to + (c.Amount > 1 ? 1 : -1) : to)); }, "resize");
                return list.Count == 1 ? $"{Capital(list[0].Name)} now has {list[0].Floors} floor{(list[0].Floors == 1 ? "" : "s")}." : $"{Capital(Describe(list))} are {(c.Amount > 1 ? "taller" : "lower")} now.";
            }
            Refit(list, o => o.Scale = c.Amount > 0 ? o.Scale * c.Amount : 1, "resize");
            return $"Resized {Describe(list)}.";
        }

        /// <summary>Changes the shape of some objects, solving their relationship again when the old spot no longer works.</summary>
        void Refit(List<SceneObject> list, Action<SceneObject> change, string verb)
        {
            Relocate(list, () =>
            {
                var waiting = new HashSet<int>(s.Dependents(list.Select(o => o.Id)).Select(d => d.Id));
                foreach (var o in list)
                {
                    change(o);
                    if (Fits(o, waiting) && RelationChecker.Holds(s, o)) continue;
                    var refs = o.RefIds.Select(s.Find).ToList();
                    if (o.Relation != RelationKind.None && Solver.Place(s, o, o.Relation, refs, o.Distance, waiting, out _, true)) continue;
                    if (o.SupportId == 0 && Solver.Place(s, o, RelationKind.Floor, new SceneObject[0], -1, waiting, out _)) continue;
                    RequireFit(o, waiting, verb);
                }
            });
            s.SetFocus(list.Select(o => o.Id));
        }

        string SetFloors(Command c)
        {
            var list = Many(c.Targets);
            if (c.Name == "random")
            {   // "make them different heights"
                int turn = list.Count > 0 ? list[0].Floors + 3 : 0; int i = 0; var tall = list.ToDictionary(o => o.Id, o => 2 + (i++ * 7 + turn) % 13); i = 0; var size = list.ToDictionary(o => o.Id, o => 0.75f + i++ * 5 % 7 * 0.09f);
                Refit(list, o => { if (Catalog.Get(o.Type).HasFloors) o.Floors = tall[o.Id]; else o.Scale = size[o.Id]; }, "resize"); return $"Gave {Describe(list)} different heights.";
            }
            foreach (var o in list)
            {
                if (!Catalog.Get(o.Type).HasFloors) throw new Reject(ErrorKind.InvalidValue, $"Only buildings have floors, and that is a {o.Type}. Try \"replace it with a building\".");
                float n = c.Toggle ? (o.Floors == 0 ? 5 : o.Floors) + c.Amount : c.Amount;
                if (n < 1 || n > ObjectType.MaxFloors) throw new Reject(ErrorKind.InvalidValue, $"A building can have 1 to {ObjectType.MaxFloors} floors.");
            }
            Refit(list, o => o.Floors = (int)(c.Toggle ? (o.Floors == 0 ? 5 : o.Floors) + c.Amount : c.Amount), "extend");
            return $"{Capital(Describe(list))} now {(list.Count == 1 ? "has" : "have")} {list[0].Floors} floor{(list[0].Floors == 1 ? "" : "s")}.";
        }

        static string Capital(string x) => char.ToUpperInvariant(x[0]) + x.Substring(1);

        // ---- tipping, swapping, replacing ----

        /// <summary>Flips or tips objects. Whatever stood on them falls to the floor, as it would.</summary>
        string Tip(Command c)
        {
            var list = Many(c.Targets); var ids = new HashSet<int>(list.Select(o => o.Id)); var to = new Dictionary<int, Pose>();
            foreach (var o in list)
            {
                var pose = c.Toggle && o.Pose != Pose.Upright ? Pose.Upright : c.Pose;
                if (Catalog.Get(o.Type).Flat && pose != Pose.Upright && (Catalog.Get(o.Type).Road || o.Def.Water || pose != Pose.UpsideDown)) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {o.Type} lies flat on the ground, so it can't be tipped over.");
                to[o.Id] = pose;
            }
            var falling = s.Objects.Where(o => ids.Contains(o.SupportId) && !ids.Contains(o.Id) && s.Find(o.SupportId).Pose != to[o.SupportId]).ToList();
            foreach (var o in s.Objects.Where(o => (o.Relation == RelationKind.Under || o.Relation == RelationKind.On) && o.RefIds.Any(ids.Contains))) Forget(o);
            foreach (var o in falling) o.SupportId = 0;
            Relocate(list, () =>
            {
                var waiting = new HashSet<int>(s.Dependents(ids).Select(d => d.Id)); waiting.UnionWith(falling.Select(f => f.Id));
                foreach (var o in list)
                {
                    o.Pose = to[o.Id];
                    if (Fits(o, waiting) && RelationChecker.Holds(s, o)) continue;
                    var refs = o.RefIds.Select(s.Find).ToList();
                    if (o.Relation != RelationKind.None && Solver.Place(s, o, o.Relation, refs, o.Distance, waiting, out _, true)) continue;
                    if (!Solver.Place(s, o, RelationKind.Floor, new SceneObject[0], -1, waiting, out string why)) throw Refuse(why);
                }
            });
            Drop(falling);
            s.SetFocus(ids);
            var p = to[list[0].Id];
            return p == Pose.UpsideDown ? $"Flipped {Describe(list)} upside down." : p == Pose.Upright ? $"Stood {Describe(list)} upright." : $"Tipped {Describe(list)} onto {(list.Count > 1 ? "their" : "its")} {(p == Pose.OnSide ? "side" : "back")}{(list.Count > 1 ? "s" : "")}.";
        }

        static void Forget(SceneObject o) { o.Relation = RelationKind.None; o.RefIds.Clear(); o.Distance = -1; }

        /// <summary>Lets objects that lost their support fall to the nearest free floor.</summary>
        void Drop(List<SceneObject> falling)
        {
            foreach (var o in falling) o.SupportId = 0;
            var left = new HashSet<int>(falling.Select(f => f.Id));
            foreach (var o in falling)
            {
                left.Remove(o.Id);
                Relocate(new List<SceneObject> { o }, () =>
                {
                    var waiting = new HashSet<int>(s.Dependents(new[] { o.Id }).Select(d => d.Id)); waiting.UnionWith(left);
                    if (!Solver.Place(s, o, RelationKind.Floor, new SceneObject[0], -1, waiting, out string why)) throw Refuse(why);
                });
            }
            if (falling.Count == 1) notes.Add($"The {falling[0].Type} dropped to the floor."); else if (falling.Count > 1) notes.Add($"{falling.Count} things dropped to the floor.");
        }

        string Swap(Command c)
        {
            var pair = Many(c.Targets); if (pair.Count < 2 && s.Group.Count == 2 && c.Targets.All(t => t.Pronoun)) pair = s.Group.Select(s.Find).Where(o => o != null).ToList();
            if (c.Name == "color" && pair.Count == 2) { var first = pair[0].Color; pair[0].Color = pair[1].Color; pair[1].Color = first; s.SetFocus(pair.Select(o => o.Id)); return $"Swapped the colours of {pair[0].Name} and {pair[1].Name}."; }
            if (pair.Count != 2) throw new Reject(ErrorKind.AmbiguousReference, $"Swapping needs exactly two objects, but that matches {pair.Count}.");
            SceneObject a = pair[0], b = pair[1];
            for (var o = a; o != null; o = s.Find(o.SupportId)) if (o.SupportId == b.Id) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {a.Type} is resting on the {b.Type}.");
            for (var o = b; o != null; o = s.Find(o.SupportId)) if (o.SupportId == a.Id) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {b.Type} is resting on the {a.Type}.");
            Relocate(pair, () =>
            {
                var a0 = a.Clone(); var b0 = b.Clone();
                Forget(a); Forget(b);
                var waiting = new HashSet<int>(s.Dependents(pair.Select(o => o.Id)).Select(d => d.Id));
                a.Position = b0.Position; a.SupportId = b0.SupportId; b.Position = a0.Position; b.SupportId = a0.SupportId;
                foreach (var o in pair)
                {
                    var skip = new HashSet<int>(waiting); if (o == a) skip.Add(b.Id);
                    if (Fits(o, skip)) continue;
                    var on = s.Find(o.SupportId); string why;
                    if (on != null ? !Solver.Place(s, o, RelationKind.On, new[] { on }, -1, skip, out why) : !Solver.Place(s, o, RelationKind.Floor, new SceneObject[0], -1, skip, out why)) throw Refuse(why);
                }
            });
            s.SetFocus(pair.Select(o => o.Id));
            return $"Swapped {a.Name} and {b.Name}.";
        }

        /// <summary>Turns objects into another type in place, keeping their relationships.</summary>
        string Replace(Command c)
        {
            var list = Many(c.Targets); var what = Describe(list); var ids = new HashSet<int>(list.Select(o => o.Id));
            var type = TypeOf(c);
            var falling = s.Objects.Where(o => ids.Contains(o.SupportId) && (!type.CanSupport || Math.Max(o.Size.X, o.Size.Z) > Math.Max(type.SurfaceW, type.SurfaceD) * c.Scale)).ToList();
            foreach (var o in falling) { Forget(o); o.SupportId = 0; }
            foreach (var o in s.Objects.Where(o => o.Relation == RelationKind.Under && o.RefIds.Any(ids.Contains))) Forget(o);
            var color = c.ColorFrom != null ? One(c.ColorFrom, null).Color : c.Color; var stands = new List<(SceneObject, SceneObject)>();
            Refit(list, o =>
            {
                int number = s.Objects.Where(x => x.Type == c.Type && x != o).Select(x => x.Number).DefaultIfEmpty(0).Max() + 1;
                o.Type = c.Type; o.Called = c.Called ?? ""; o.Number = number; o.Scale = c.Scale; o.Length = c.Length; o.Pose = c.Pose; o.Floors = c.Floors; o.Color = color != null ? PickColor(color, o.Id, null) : type.Color;
                if (o.SupportId != 0 && !o.FitsOnSurfaceOf(s.Find(o.SupportId)) && o.Relation == RelationKind.None) o.SupportId = 0;
                if (o.SupportId != 0 && s.Find(o.SupportId) is SceneObject under && !under.Def.Flat && !under.Def.Rooftop && under.SurfaceY > 0.25f && o.Size.Y > 1.3f) { Forget(o); o.SupportId = 0; stands.Add((o, under)); }
                if (o.SupportId == 0) o.Position.Y = 0;
            }, "put");
            foreach (var (o, by) in stands) Solver.Place(s, o, RelationKind.Near, new[] { by }, -1, null, out _);
            Drop(falling); s.SetFocus(ids);
            return $"Replaced {what} with {Describe(list)}.";
        }

        // ---- whole scenes ----

        /// <summary>Builds the recipe in an empty scene of its own, then places the result here as one block.</summary>
        string AddScene(Command c)
        {
            if (Built(c.Name)) { if (c.Count == 1 && c.Scale > 1) { c = Copy(c); c.Count = c.Scale >= 1.8f ? 100 : 40; c.Scale = 1; } if (c.Count > 1) return District(c, c.Name, true); }
            if (!Recipes.Compact.TryGetValue(c.Name, out var compact) || s.Objects.Count == 0) return AddScene(c, Recipes.Steps[c.Name]);
            var safe = s.Clone(); int told = notes.Count;
            try { return AddScene(c, Recipes.Steps[c.Name]); }
            catch (Reject r) when (r.Kind == ErrorKind.NoSpace || r.Kind == ErrorKind.InvalidValue) { s = safe; notes.RemoveRange(told, notes.Count - told); var said = AddScene(c, compact); notes.Add($"There was only room for a small {c.Name}."); return said; }
        }

        static bool Built(string name) => name == "city" || name == "town" || name == "neighborhood";

        string AddScene(Command c, string steps)
        {
            var built = new SceneEngine(); built.Solver.ScatterReach = 8;
            foreach (var step in steps.Split(';'))
            {
                var r = built.Execute(step);
                if (!r.Ok) throw new Reject(r.Error, $"I couldn't finish the {c.Name}: {r.Message}");
            }
            return PutScene(c, built);
        }

        /// <summary>Moves everything from a scratch scene into this one as a single block, beside what is there already.</summary>
        string PutScene(Command c, SceneEngine built)
        {
            var parts = built.State.Objects;
            if (built.State.Weather != "clear") s.Weather = built.State.Weather;
            if (built.State.Ground != "" && s.Objects.Count == 0) s.Ground = built.State.Ground;
            if (s.Objects.Count + parts.Count > MaxObjects) throw new Reject(ErrorKind.InvalidValue, $"The scene is limited to {MaxObjects} objects.");
            float x0 = parts.Min(o => o.Bounds.Min.X), x1 = parts.Max(o => o.Bounds.Max.X), z0 = parts.Min(o => o.Bounds.Min.Z), z1 = parts.Max(o => o.Bounds.Max.Z), h = parts.Max(o => o.Bounds.Max.Y);
            var size = new Vec3(x1 - x0, h, z1 - z0);
            var block = new SceneObject { Id = -1, Type = "cube", CustomType = new ObjectType { Id = "group", Size = size, Solids = new[] { new SolidBox(new Vec3(0, h / 2, 0), size * 0.5f) } } };
            // "build a park behind the house"
            bool there = false;
            if (c.Place != null && c.Place.Refs.Count > 0 && s.Objects.Count > 0 && (c.Place.Kind == RelationKind.LeftOf || c.Place.Kind == RelationKind.RightOf || c.Place.Kind == RelationKind.InFront || c.Place.Kind == RelationKind.Behind || c.Place.Kind == RelationKind.Near))
            {
                List<SceneObject> refs; try { refs = PlaceRefs(c.Place, null); } catch (Reject r) when (r.Kind == ErrorKind.AmbiguousReference && c.Place.Refs.Count == 1) { refs = s.Objects.Where(o => o.Type == c.Place.Refs[0].Type).ToList(); if (refs.Count == 0) throw; } there = refs.Count > 0 && Beyond(block, refs.Count == 1 ? refs[0] : Block(refs), refs.Count == 1 ? InWorld(c.Place.Kind, refs[0]) : c.Place.Kind, new HashSet<int>());
                if (!there) notes.Add($"There was no room for a whole {c.Name} there, so I put it somewhere else.");
            }
            if (!there && !Solver.Place(s, block, RelationKind.None, new SceneObject[0], -1, null, out _)) throw new Reject(ErrorKind.NoSpace, $"There isn't enough free room for a whole {c.Name}. Say \"clear everything\" first, or remove a few things.");
            var shift = block.Position - new Vec3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            var id = parts.ToDictionary(o => o.Id, o => s.NextId++); id[0] = 0;
            foreach (var o in parts)
            {
                var n = o.Clone(); n.Id = id[o.Id]; n.SupportId = id[o.SupportId]; n.RefIds = o.RefIds.Select(r => id[r]).ToList(); n.Position += shift; n.Part = c.Name;
                n.Number = s.Objects.Where(x => x.Type == n.Type).Select(x => x.Number).DefaultIfEmpty(0).Max() + 1;
                s.Objects.Add(n);
            }
            s.SetFocus(parts.Select(o => id[o.Id])); recipe = parts.Select(o => id[o.Id]).ToList();
            return $"Built {("aeio".IndexOf(c.Name[0]) >= 0 ? "an" : "a")} {c.Name} with {parts.Count} objects.";
        }

        // ---- questions ----

        string Answer(Command c)
        {
            if (c.Name == "what")
            {
                var l = s.Objects.ToList();
                if (c.Place != null) { var refs = PlaceRefs(c.Place, null); l = l.Where(o => !refs.Contains(o) && Stands(o, c.Place, refs)).ToList(); }
                return l.Count == 0 ? c.Place != null ? "Nothing." : "The scene is empty." : Capital(Describe(l)) + ".";
            }
            if (c.Name == "count" && c.Targets.Count == 0) return Counted(s.Objects.Count, "object");
            if (c.Name == "count") { var r = c.Targets[0]; return Counted(Matches(r).Count, r.Type ?? "object"); }
            return string.Join(" ", Resolve(c.Targets[0], null, null).Take(5).Select(o => c.Name == "facing" ? Faces(o) : c.Name == "color" ? $"{Capital(o.Name)} is {o.Color}." : Where(o)));
        }

        static string Counted(int n, string type) => n == 1 ? $"There is 1 {type}." : $"There are {(n == 0 ? "no" : n.ToString())} {Plural(type)}.";

        string Where(SceneObject o)
        {
            string name = Capital(o.Name);
            if (o.SupportId != 0) return $"{name} is on {s.Find(o.SupportId).Name}.";
            var near = s.Objects.Where(x => x != o && x.SupportId == 0 && !x.Def.Flat).OrderBy(x => Bounds3.FlatGap(o.Bounds, x.Bounds)).FirstOrDefault();
            string x0 = o.Position.X < -2 ? "left" : o.Position.X > 2 ? "right" : "", z0 = o.Position.Z < -2 ? "front" : o.Position.Z > 2 ? "back" : "";
            string area = x0 + z0 == "" ? "in the middle" : $"at the {(z0 + " " + x0).Trim()}";
            return $"{name} is {area} of the scene" + (near != null && Bounds3.FlatGap(o.Bounds, near.Bounds) < 1.5f ? $", next to {near.Name}." : ".");
        }

        bool Fits(SceneObject o, HashSet<int> ignore = null) => SpatialSolver.Valid(s, o, s.Objects.Where(x => x != o && (ignore == null || !ignore.Contains(x.Id))));

        /// <summary>A step aside, up to three metres, when something is in the way of a turn.</summary>
        void Nudge(SceneObject o, HashSet<int> ignore)
        {
            var at = o.Position; var tries = new List<Vec3>(); for (int x = -12; x <= 12; x++) for (int z = -12; z <= 12; z++) tries.Add(new Vec3(x * 0.25f, 0, z * 0.25f));
            foreach (var d in tries.OrderBy(d => Vec3.FlatDistance(d, new Vec3())))
            {
                o.Position = at + d; if (Vec3.FlatDistance(d, new Vec3()) > 3 || !Fits(o, ignore) || !RelationChecker.Holds(s, o)) continue;
                if (d.X != 0 || d.Z != 0) notes.Add($"I moved {o.Name} a little to make room."); return;
            }
            o.Position = at;
        }

        void RequireFit(SceneObject o, HashSet<int> ignore, string verb)
        {
            if (!Fits(o, ignore)) throw new Reject(ErrorKind.NoSpace, $"There isn't room to {verb} the {o.Type} here. Move it or its neighbours first.");
        }

        /// <summary>
        /// Runs a change to some objects, then brings along everything that depends on them. Each dependent first
        /// tries to keep its offset (turning with whatever carries it); if that breaks a constraint it is solved again.
        /// </summary>
        void Relocate(List<SceneObject> movers, Action change)
        {
            if (Solver.Baseline) { change(); return; }
            var ids = movers.Select(m => m.Id).ToList();
            var before = s.Objects.ToDictionary(o => o.Id, o => o.Clone());
            change();
            // The change may have given a mover a new anchor, so look the dependents up afterwards.
            var dependents = s.Dependents(ids);
            var pending = new HashSet<int>(dependents.Select(d => d.Id));
            foreach (var id in ids) if (s.Find(id) is SceneObject held && before[id] is SceneObject was && (held.Size.X != was.Size.X || held.Size.Z != was.Size.Z || Vec3.FlatDistance(held.Position, was.Position) > 0.01f || held.Yaw != was.Yaw)) foreach (var settled in FenceFollows(held, was, pending)) { pending.Remove(settled); dependents.RemoveAll(o => o.Id == settled); }
            foreach (var d in Ordered(dependents))
            {
                var anchorId = d.SupportId != 0 && (pending.Contains(d.SupportId) || ids.Contains(d.SupportId) || !d.RefIds.Any(r => ids.Contains(r))) ? d.SupportId : d.RefIds.FirstOrDefault();
                pending.Remove(d.Id);
                if (d.Relation == RelationKind.Link) { FollowPath(d, pending); continue; }
                var a = s.Find(anchorId); if (a == null) { Forget(d); continue; } var a0 = before[anchorId];
                var refs = d.RefIds.Select(s.Find).ToList();
                bool carried = d.SupportId == anchorId || d.Relation == RelationKind.On || d.Relation == RelationKind.Under || d.Relation == RelationKind.Around || d.Relation == RelationKind.Along;
                float turn = carried ? a.Yaw - a0.Yaw : 0;
                var old = d.Clone();
                d.Position = a.Position + (old.Position - a0.Position).Rotated(turn);
                d.Yaw = old.Yaw + turn;
                if (d.SupportId != 0) { var sup = s.Find(d.SupportId); d.Position.Y = sup.SurfaceY; } else d.Position.Y = 0;
                if (Fits(d, pending) && RelationChecker.Holds(s, d)) continue;

                d.Position = old.Position; d.Yaw = old.Yaw;
                if (Fits(d, pending) && RelationChecker.Holds(s, d)) continue; // e.g. still between both objects
                var kind = d.Relation == RelationKind.None ? RelationKind.On : d.Relation;
                if (d.Relation == RelationKind.None) refs = new List<SceneObject> { a };
                if (kind == RelationKind.Around) kind = RelationKind.Near;
                if (!Solver.Place(s, d, kind, refs, d.Distance, pending, out _))
                    throw new Reject(ErrorKind.NoSpace, $"There isn't room there for the {d.Type} that goes with the {a.Type}.");
            }
        }

        /// <summary>Supports before what they carry, references before what refers to them.</summary>
        static IEnumerable<SceneObject> Ordered(List<SceneObject> list)
        {
            var left = new List<SceneObject>(list);
            while (left.Count > 0)
            {
                var next = left.FirstOrDefault(d => !left.Any(o => o != d && (o.Id == d.SupportId || d.RefIds.Contains(o.Id)))) ?? left[0];
                left.Remove(next); yield return next;
            }
        }

        // ---- deleting and copying ----

        /// <summary>The rest of a stack comes down onto whatever held the deleted piece, a table for instance.</summary>
        bool Lower(SceneObject o, Dictionary<int, int> under)
        {
            int id = o.SupportId; while (under.TryGetValue(id, out int next)) id = next;
            var held = s.Find(id); if (held == null) return false;
            var was = o.Clone(); o.SupportId = held.Id; o.Position.Y = held.SurfaceY;
            var riding = new HashSet<int>(s.Dependents(new[] { o.Id }).Select(d => d.Id)); bool fits = Fits(o, riding);
            o.SupportId = was.SupportId; o.Position = was.Position; if (!fits) return false;
            Relocate(new List<SceneObject> { o }, () => { o.SupportId = held.Id; o.Position.Y = held.SurfaceY; });
            return true;
        }

        string Delete(Command c)
        {
            var list = Many(c.Targets);
            // "clear the table" takes the whole stack, not just the cube that touches the table.
            if (c.Targets.Any(t => t.All && t.Type == null && t.Family == null && t.Filters.Any(f => f.Kind == RelationKind.On)))
                for (int i = 0; i < list.Count; i++) list.AddRange(s.Objects.Where(o => o.SupportId == list[i].Id && !list.Contains(o)).ToList());
            string what = Describe(list);
            var gone = new HashSet<int>(list.Select(o => o.Id)); var under = list.ToDictionary(o => o.Id, o => o.SupportId);
            s.Objects.RemoveAll(o => gone.Contains(o.Id));
            s.Focus.RemoveAll(gone.Contains); s.History.RemoveAll(gone.Contains);
            var falling = s.Objects.Where(o => gone.Contains(o.SupportId)).ToList();
            foreach (var o in s.Objects.Where(o => o.RefIds.Any(gone.Contains))) { o.Relation = RelationKind.None; o.RefIds.Clear(); o.Distance = -1; }
            Drop(falling.Where(o => !Lower(o, under)).ToList());
            return $"Deleted {what}.";
        }

        string Duplicate(Command c)
        {
            var list = Many(c.Targets); var made = new List<SceneObject>();
            var wide = CopyWide(c, list); if (wide != null) return wide;
            if (s.Objects.Count + list.Count * c.Count > MaxObjects) throw new Reject(ErrorKind.InvalidValue, $"The scene is limited to {MaxObjects} objects.");
            var refs = PlaceRefs(c.Place, null);
            for (int k = 0; k < c.Count; k++) foreach (var o in list)
            {
                var n = s.Create(o.Type, o.Color, o.Scale); n.Called = o.Called; n.Yaw = o.Yaw; n.Pose = o.Pose; n.Floors = o.Floors; n.Length = o.Length; n.Width = o.Width; n.Lanes = o.Lanes; n.CrossLanes = o.CrossLanes; n.Bikes = o.Bikes; n.CrossBikes = o.CrossBikes; n.Sunk = o.Sunk; s.Objects.Add(n); made.Add(n);
                Arrange(new List<SceneObject> { n }, c.Place ?? new Placement { Kind = RelationKind.Near }, c.Place == null || refs.Count == 0 && c.Place.Kind != RelationKind.None && c.Place.Kind != RelationKind.Center && c.Place.Kind != RelationKind.Corner && c.Place.Kind != RelationKind.Wall && c.Place.Kind != RelationKind.Floor ? new List<SceneObject> { k == 0 ? o : made[made.Count - 1 - list.Count] } : refs, null, true);
            }
            s.SetFocus(made.Select(o => o.Id)); s.Group = list.Concat(made).Select(o => o.Id).ToList();
            return $"Copied {Describe(list)}{(c.Count > 1 ? $" {c.Count} times" : "")}.";
        }

        // ---- references ----

        static string Describe(List<SceneObject> l)
        {
            if (l.Count == 1) return l[0].Name;
            return string.Join(" and ", l.GroupBy(o => o.Type).Select(g => g.Count() == 1 ? "1 " + g.Key : $"{g.Count()} {Plural(g.Key)}"));
        }

        static string Plural(string t) => t == "sheep" || t == "stairs" ? t : t == "church" || t == "bench" || t == "couch" ? t + "es" : t == "shelf" ? "shelves" : t.EndsWith("ch") || t.EndsWith("sh") || t.EndsWith("x") || t == "bus" ? t + "es" : t == "person" ? "people" : t == "snowman" ? "snowmen" : t + "s";

        List<SceneObject> Matches(Ref r)
        {
            // "make the second one taller": the second of the kind we are talking about.
            string type = r.Type; if (type == null && !r.Pronoun && !r.Plural && !r.All && (r.Ordinal != 0 || r.Side != null || r.SizeWord != null || r.Color != null || r.Other)) { var about = s.Focus.Select(s.Find).Where(o => o != null).Select(o => o.Type).Distinct().ToList(); if (about.Count == 1 && s.Objects.Count(o => o.Type == about[0]) > 1) type = about[0]; }
            var found = Among(r).Where(o => (type == null || o.Type == type) && (r.Family == null || o.Def.Group == r.Family && (r.Family != "Buildings" || Doored(o)) && o.Type != "person" && o.Type != "robot") && (r.Color == null || o.Color == r.Color || o.Color.EndsWith(" " + r.Color)) && (r.Number == 0 || o.Number == r.Number)).ToList();
            // "the houses" where only other buildings stand, "the building" where there is a single house
            if (found.Count == 0 && type != null && r.Color == null && r.Number == 0 && r.Called == null && (type == "building" || type == "house" && r.Plural) && !r.Indefinite && !s.Objects.Any(o => o.Type == type))
            { var other = Among(r).Where(Doored).ToList(); if (other.Count > 0 && (r.Plural || r.All || other.Count == 1)) { found = other; var said = $"There is no {type}, so I took {(other.Count == 1 ? other[0].Name : "the other buildings")}."; if (!notes.Contains(said)) notes.Add(said); } }
            found = ByName(r, found);
            foreach (var f in r.Filters)
            {
                var refs = PlaceRefs(f, null);
                var kept = found.Where(o => !refs.Contains(o) && Stands(o, f, refs)).ToList();
                if (kept.Count == 0 && found.Count == 1 && !r.All && r.Type != null) notes.Add($"I used the only {found[0].Type}, although it isn't {System.Text.RegularExpressions.Regex.Replace(f.Kind.ToString(), "(?<!^)([A-Z])", " $1").ToLowerInvariant()} there.");
                else found = kept;
            }
            foreach (var e in r.Excepts) { var not = e.Pronoun ? s.Focus.Select(s.Find).ToList() : Matches(new Ref { Type = e.Type, Color = e.Color, Number = e.Number, Ordinal = e.Ordinal, Filters = e.Filters, Side = e.Side, SizeWord = e.SizeWord }); found = found.Except(not).ToList(); }
            if (r.Other) { var rest = found.Where(o => !s.Focus.Contains(o.Id)).ToList(); if (rest.Count > 0) found = rest; }
            if (found.Count > 1 && r.Side != null)
            {
                bool facing = (r.Side == "left" || r.Side == "right") && found.Max(o => o.Position.X) - found.Min(o => o.Position.X) < 1; // two sides of a road that runs left to right
                Func<SceneObject, float> far = o => facing ? o.Position.Z * (r.Side == "left" ? 1 : -1) : r.Side == "left" ? -o.Position.X : r.Side == "right" ? o.Position.X : r.Side == "front" ? -o.Position.Z : o.Position.Z;
                if (r.Plural) { float mid = found.Average(far); found = found.Where(o => far(o) > mid).ToList(); } else found = new List<SceneObject> { found.OrderByDescending(far).First() };
            }
            if (found.Count > 1 && r.SizeWord != null && !r.Plural)
            {
                Func<SceneObject, float> big = o => o.Size.X * o.Size.Y * o.Size.Z; float best = r.SizeWord == "big" ? found.Max(big) : found.Min(big);
                found = found.Where(o => Math.Abs(big(o) - best) < 1e-3f * best).ToList();
                if (found.Count > 1 && r.Most) { notes.Add($"{found.Count} are the same size, so I took {found[0].Name}."); found = found.Take(1).ToList(); }
            }
            if (r.First != 0) found = r.First > 0 ? found.Take(r.First).ToList() : found.Skip(Math.Max(0, found.Count + r.First)).ToList();
            if (r.Ordinal == 99 && found.Count > 0) found = new List<SceneObject> { Middle(found) };
            else if (r.Ordinal == -1 && found.Count > 0) found = new List<SceneObject> { found[found.Count - 1] };
            else if (r.Ordinal > 0) found = r.Ordinal <= found.Count ? new List<SceneObject> { found[r.Ordinal - 1] } : new List<SceneObject>();
            if (r.Step > 1) found = found.Where((o, i) => i % r.Step == 0).ToList();
            return found;
        }

        /// <summary>What a name can also mean when nothing goes by it: "the shop" is the coffee shop when that is the only one.</summary>
        static readonly Dictionary<string, string[]> Alike = new Dictionary<string, string[]>
        {
            { "shop", new[] { "coffee shop", "kiosk" } }, { "coffee shop", new[] { "shop" } }, { "house", new[] { "cottage" } }, { "cottage", new[] { "house" } }, { "pond", new[] { "lake", "swimming pool", "river" } }, { "lake", new[] { "pond", "river" } }, { "river", new[] { "lake" } }, { "castle wall", new[] { "wall" } }, { "wall", new[] { "castle wall" } },
            { "car", new[] { "sports car", "taxi", "jeep", "limousine", "police car", "van" } }, { "sports car", new[] { "car" } }, { "boat", new[] { "sailboat", "pirate ship" } }, { "sailboat", new[] { "pirate ship", "boat" } }, { "train", new[] { "tram" } }, { "tram", new[] { "train" } }, { "metro station", new[] { "station" } }, { "station", new[] { "metro station" } }, { "person", new[] { "knight" } }
        };

        List<SceneObject> Resolve(Ref r, RelationKind? use, HashSet<int> exclude)
        {
            if (r.Pronoun)
            {
                var focus = s.Focus.Select(s.Find).Where(o => o != null && (exclude == null || !exclude.Contains(o.Id))).ToList();
                // "surround it with chairs and put a lamp on it": one thing, so what the chairs stand around.
                if (r.Text == "it" && !r.Plural && !r.Implied && focus.Count > 1 && focus[0].RefIds.Count == 1 && focus.All(o => o.RefIds.Count == 1 && o.RefIds[0] == focus[0].RefIds[0]) && s.Find(focus[0].RefIds[0]) is SceneObject middle && (exclude == null || !exclude.Contains(middle.Id)) && (use != RelationKind.On || middle.Def.CanSupport)) return new List<SceneObject> { middle };
                if (use != null)
                {
                    // "put a lamp on it and a book on it": skip back to something that can actually hold the book.
                    Func<SceneObject, bool> able = o => use == RelationKind.On ? o.Def.CanSupport : use != RelationKind.Under || o.Def.Clearance > 0 || placing == "rug";
                    if (!focus.Any(able) || focus.Count == 0)
                        focus = Enumerable.Reverse(s.History).Select(s.Find).Where(o => o != null && (exclude == null || !exclude.Contains(o.Id)) && able(o)).Take(1).ToList();
                    else if (use != RelationKind.Between) focus = r.Plural || focus.Count == 1 ? new List<SceneObject> { focus.Last(able) } : new List<SceneObject> { LastUsed(exclude) is SceneObject u && able(u) && use != RelationKind.On ? u : focus.Last(able) };
                }
                else if (r.Plural && focus.Count == 1 && s.Group.Contains(focus[0].Id) && r.Text != "it") focus = s.Group.Select(s.Find).Where(o => o != null && (exclude == null || !exclude.Contains(o.Id))).ToList();
                else if (r.Plural && focus.Count == 1 && (r.Text == "them" || r.Text == "these" || r.Text == "those") && lastMade.Count(i => s.Find(i) != null) > 1) focus = lastMade.Select(s.Find).Where(o => o != null && (exclude == null || !exclude.Contains(o.Id))).ToList(); // several things, so not the one street they stand beside
                if (r.OneOf && focus.Count + s.Group.Count > 0) { var many = s.Group.Select(s.Find).Where(o => o != null).ToList(); return new List<SceneObject> { (many.Count > 0 ? many : focus)[0] }; }
                if (focus.Count == 0) throw new Reject(ErrorKind.MissingReference, $"I'm not sure what \"{r.Text}\" refers to. Name the object instead.");
                return focus;
            }
            var found = Matches(r);
            if (found.Count == 0 && r.Type != null && r.Number == 0 && Alike.TryGetValue(r.Type, out var kin)) foreach (var id in kin) if (found.Count == 0 && s.Objects.Any(o => o.Type == id)) { var as_ = r.Type; r.Type = id; try { found = Matches(r); } finally { r.Type = as_; } }
            if (exclude != null && found.Count > 1) found = found.Where(o => !exclude.Contains(o.Id)).ToList();
            if (found.Count == 0 && r.All && s.Objects.Count > 0 && (r.Excepts.Count > 0 || r.Filters.Count > 0)) throw new Reject(ErrorKind.MissingReference, r.Filters.Count > 0 ? $"There is nothing {Words(r.Filters[0])}." : "There is nothing else in the scene.");
            if (found.Count == 0) throw new Reject(ErrorKind.MissingReference, r.Type != null ? $"There is no {(r.Color != null ? r.Color + " " : "")}{r.Type}{(r.Number > 0 ? " " + r.Number : "")} in the scene{(s.Objects.Any(o => o.Type == r.Type) ? "" : $" yet. Say \"add {("aeiou".IndexOf(r.Type[0]) >= 0 ? "an" : "a")} {r.Type}\" first")}." : s.Objects.Count == 0 ? "The scene is empty, so there is nothing to refer to yet." : $"I can't find {Named(r)} in the scene.");
            // "add 3 desks and put a laptop on each desk": the new ones, unless all of them are asked for.
            if ((r.All || r.Plural) && r.Type != null && r.Number == 0 && r.Color == null && r.First == 0 && r.Side == null && !r.Other && r.Filters.Count == 0 && !System.Text.RegularExpressions.Regex.IsMatch(r.Text ?? "", @"\ball\b"))
            { var fresh = found.Where(Born).ToList(); if (fresh.Count > 1 && fresh.Count < found.Count) found = fresh; }
            if (r.All) return found;
            if (r.Plural)
            {
                if (r.Count > found.Count) throw new Reject(ErrorKind.MissingReference, $"There {(found.Count == 1 ? "is" : "are")} only {found.Count}, not {r.Count}.");
                if (r.Count > 0 && r.Count < found.Count && r.Definite) throw new Reject(ErrorKind.AmbiguousReference, $"There are {found.Count} to choose from. Which {r.Count} do you mean?");
                return r.Count > 0 ? found.Take(r.Count).ToList() : found;
            }
            if (found.Count > 1)
            {
                // Only the object being talked about can settle it; otherwise ask.
                if (s.Focus.Count == 1 && found.Any(o => o.Id == s.Focus[0])) return new List<SceneObject> { s.Find(s.Focus[0]) };
                if (use != null && r.Number == 0 && found.All(o => o.Def.Stretches && o.Def.Road)) { var road = found.OrderByDescending(o => o.Size.X).First(); notes.Add($"There are {found.Count} {Plural(road.Type)}, so I used {road.Name}."); return new List<SceneObject> { road }; }
                var names = string.Join(", ", found.Take(4).Select(o => $"{o.Name} ({o.Color})"));
                throw new Reject(ErrorKind.AmbiguousReference, $"There are {found.Count} matches: {names}. Say which one, for example \"{found[0].Name}\".");
            }
            return found;
        }

        static string Words(Placement p) => (p.Kind == RelationKind.On ? "on" : p.Kind == RelationKind.Under ? "under" : p.Kind == RelationKind.Near ? "next to" : "there, relative to") + (p.Refs.Count > 0 ? " " + p.Refs[0].Text : "");

        static string Named(Ref r)
        {
            string noun = r.Family == "Buildings" ? r.Plural ? "buildings" : "building" : r.Type == null ? "object" : r.Plural ? Plural(r.Type) : r.Type;
            return (r.Plural || r.All ? "any " : r.Number > 0 ? "" : "a ") + (r.Color != null ? r.Color + " " : "") + noun + (r.Number > 0 ? " " + r.Number : "");
        }

        SceneObject One(Ref r, RelationKind? use, HashSet<int> exclude = null)
        {
            var l = Resolve(r, use, exclude);
            if (l.Count > 1) throw new Reject(ErrorKind.AmbiguousReference, $"That matches {l.Count} objects. Name one of them.");
            return l[0];
        }

        List<SceneObject> Many(List<Ref> refs)
        {
            var list = refs.SelectMany(r => Resolve(r, null, null)).Distinct().ToList();
            return list;
        }

        List<SceneObject> PlaceRefs(Placement p, HashSet<int> movers)
        {
            var list = new List<SceneObject>();
            if (p == null) return list;
            foreach (var r in p.Refs)
            {
                if (p.Kind == RelationKind.Between && p.Refs.Count == 1)
                {
                    var pair = Resolve(r, p.Kind, movers); if (pair.Count == 1 && s.Group.Count == 2 && s.Group.Contains(pair[0].Id)) pair = s.Group.Select(s.Find).Where(o => o != null).ToList();
                    if (pair.Count != 2) throw new Reject(ErrorKind.AmbiguousReference, $"\"Between\" needs exactly two objects, but that matches {pair.Count}.");
                    list.AddRange(pair);
                }
                else list.Add(One(r, p.Kind, movers));
            }
            if (movers != null && list.Any(o => movers.Contains(o.Id))) throw new Reject(ErrorKind.ImpossiblePlacement, "An object can't be placed relative to itself.");
            if (p.Kind == RelationKind.Between && list.Count == 2 && list[0] == list[1]) throw new Reject(ErrorKind.AmbiguousReference, "\"Between\" needs two different objects.");
            return list;
        }
    }
}
