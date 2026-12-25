using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Editing with the mouse. Every gesture ends in the same checks as a spoken command: things don't overlap, what stands on an object
    /// comes along, walkways are led to the new place, and one "undo" takes the whole gesture back.
    /// </summary>
    public sealed partial class SceneEngine
    {
        SceneState held; int heldId; readonly List<(int id, Vec3 from, float yaw)> riding = new List<(int, Vec3, float)>();

        /// <summary>The object in the hand, or null.</summary>
        public SceneObject Held => held == null ? null : State.Find(heldId);

        public bool Grab(int id)
        {
            var o = State.Find(id); if (o == null || held != null) return false;
            held = State; State = State.Clone(); heldId = id; riding.Clear(); s = State; notes = new List<string>();
            var on = new HashSet<int> { id }; bool grew = true; while (grew) { grew = false; foreach (var x in s.Objects) if (x.SupportId != 0 && on.Contains(x.SupportId) && on.Add(x.Id)) grew = true; }
            foreach (var x in s.Objects.Where(x => on.Contains(x.Id))) riding.Add((x.Id, x.Position, x.Yaw)); return true;
        }

        /// <summary>Holds the object over a point, turned by so many degrees. True when it could be let go right here.</summary>
        public bool Drag(float x, float z, float turn)
        {
            var o = Held; if (o == null) return false; var was = held.Find(heldId); s = State;
            var ids = new HashSet<int>(riding.Select(r => r.id)); var to = new Vec3(x, 0, z); o.Yaw = was.Yaw + turn; Settle(o, to, ids); bool ok = Fits(o, ids);
            foreach (var r in riding) if (r.id != heldId) { var c = State.Find(r.id); c.Position = o.Position + (r.from - was.Position).Rotated(turn); c.Yaw = r.yaw + turn; }
            return ok;
        }

        /// <summary>Puts it on the highest surface under it that can carry it, otherwise on the ground.</summary>
        void Settle(SceneObject o, Vec3 to, HashSet<int> ids)
        {
            o.Position = to; o.SupportId = 0; if (o.Sunk > 0 || o.Def.Road || o.Def.Path || o.Def.Flat && o.Size.X > 4) return;
            bool big = o.Def.HasFront && o.Size.X > 2 || o.Def.Vehicle || Math.Min(o.Size.X, o.Size.Z) > 2.5f; // nobody drops a house or a car on a roof
            foreach (var x in s.Objects.Where(x => !ids.Contains(x.Id) && x.Def.CanSupport && !(big && Doored(x)) && Vec3.FlatDistance(x.Position, to) < (x.Size.X + x.Size.Z) / 2 + 1).OrderByDescending(x => x.SurfaceY))
            {
                o.SupportId = x.Id; o.Position.Y = x.SurfaceY; if (RelationChecker.Supported(s, o)) return;
            }
            o.SupportId = 0; o.Position.Y = 0;
        }

        /// <summary>Puts everything back as it was when it was picked up.</summary>
        public void LetGo() { if (held == null) return; State = held; held = null; }

        /// <summary>Lets the object go. When the place is taken it goes to the nearest free one.</summary>
        public CommandResult Release()
        {
            var o = Held; if (o == null) return new CommandResult { Error = ErrorKind.InvalidValue, Message = "There is nothing in the hand." };
            var to = o.Position; float yaw = o.Yaw; LetGo(); var was = State.Find(heldId);
            if (Vec3.FlatDistance(to, was.Position) < 0.05f && Math.Abs(yaw - was.Yaw) < 0.5f) return new CommandResult { Message = "" };
            return ByHand(heldId, x =>
            {
                var ids = new HashSet<int>(s.Dependents(new[] { x.Id }).Select(d => d.Id)) { x.Id }; string said = null;
                Relocate(new List<SceneObject> { x }, () =>
                {
                    Forget(x); x.Yaw = (yaw % 360 + 360) % 360; Settle(x, to, ids);
                    if (Fits(x, ids)) { said = $"Moved {x.Name}{(x.SupportId != 0 && s.Find(x.SupportId) is SceneObject b ? $" onto {b.Name}" : "")}."; return; }
                    for (float r = 0.5f; r <= 40; r += r < 6 ? 0.5f : 2)
                        for (int k = 0, n = Math.Max(8, (int)(r * 4)); k < n; k++)
                        {
                            double a = 2 * Math.PI * k / n; Settle(x, new Vec3(to.X + r * (float)Math.Cos(a), 0, to.Z + r * (float)Math.Sin(a)), ids); if (!Fits(x, ids)) continue;
                            said = $"That place was taken, so I put {x.Name} right beside it."; return;
                        }
                    throw new Reject(ErrorKind.NoSpace, $"There is no free place for the {x.Type} there.");
                }); return said;
            });
        }

        public CommandResult Turn(int id, float degrees) => ByHand(id, x =>
        {
            var ids = new HashSet<int>(s.Dependents(new[] { x.Id }).Select(d => d.Id)) { x.Id };
            Relocate(new List<SceneObject> { x }, () => { x.Yaw = ((x.Yaw + degrees) % 360 + 360) % 360; if (!Fits(x, ids)) Nudge(x, ids); }); RequireFit(x, new HashSet<int>(s.Dependents(new[] { x.Id }).Select(d => d.Id)), "turn"); return $"Turned {x.Name}.";
        });

        /// <summary>Slides an object up out of the ground or down into it. A building that is all the way up gets another floor instead.</summary>
        public CommandResult Lift(int id, float metres) => ByHand(id, x => Raise(x, metres));

        /// <summary>The same while the mouse is still moving: every call replaces the one before, so the whole gesture is one step to undo.</summary>
        public CommandResult Stretch(int id, float metres, bool first)
        {
            if (first) pulled = false; if (pulled && undo.Count > 0) { State = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); pulled = false; }
            if (Math.Abs(metres) < 0.05f) return new CommandResult { Message = "" }; var r = Lift(id, metres); pulled = r.Ok; return r;
        }
        bool pulled;

        string Raise(SceneObject x, float metres)
        {
            if (x.Def.Flat || x.Def.Vehicle && metres < 0 && x.SupportId != 0) throw new Reject(ErrorKind.ImpossiblePlacement, $"The {x.Type} can't go up or down."); if (x.SupportId != 0) throw new Reject(ErrorKind.ImpossiblePlacement, $"{Capital(x.Name)} stands on {s.Find(x.SupportId).Name}, so it can't sink into the ground.");
            string said = null; Relocate(new List<SceneObject> { x }, () =>
            {
                float full = x.Size.Y + x.Sunk;
                if (metres < 0) { float before = x.Sunk; x.Sunk = Math.Min(full - Math.Min(0.4f, full / 2), x.Sunk - metres); if (x.Sunk - before < 0.01f) throw new Reject(ErrorKind.InvalidValue, $"Only the top of {x.Name} is left above the ground."); said = $"{Capital(x.Name)} is now {x.Sunk:0.#} metre{(Math.Abs(x.Sunk - 1) < 0.05f ? "" : "s")} in the ground."; return; }
                if (x.Sunk > 0.01f) { x.Sunk = Math.Max(0, x.Sunk - metres); if (x.Sunk < 0.05f) x.Sunk = 0; said = x.Sunk > 0 ? $"{Capital(x.Name)} is now {x.Sunk:0.#} metre{(Math.Abs(x.Sunk - 1) < 0.05f ? "" : "s")} in the ground." : $"{Capital(x.Name)} is all the way up."; return; }
                if (x.Type != "building") throw new Reject(ErrorKind.ImpossiblePlacement, $"{Capital(x.Name)} is all the way up already.");
                int now = x.Floors > 0 ? x.Floors : 5, add = Math.Max(1, (int)Math.Round(metres / ObjectType.FloorHeight)); if (now >= ObjectType.MaxFloors) throw new Reject(ErrorKind.InvalidValue, $"A building can have up to {ObjectType.MaxFloors} floors."); x.Floors = Math.Min(ObjectType.MaxFloors, now + add); said = $"{Capital(x.Name)} now has {x.Floors} floors.";
            });
            RequireFit(x, new HashSet<int>(s.Dependents(new[] { x.Id }).Select(d => d.Id)), metres < 0 ? "lower" : "raise"); return said;
        }

        CommandResult ByHand(int id, Func<SceneObject, string> change)
        {
            LetGo(); var clock = System.Diagnostics.Stopwatch.StartNew(); var before = State; var result = new CommandResult(); s = State.Clone(); notes = result.Notes; Begin();
            var x = s.Find(id); if (x == null) { result.Error = ErrorKind.MissingReference; result.Message = "It isn't there any more."; return result; }
            try { result.Message = change(x); s.SetFocus(new[] { id }); undo.Add(before); if (undo.Count > 100) undo.RemoveAt(0); redo.Clear(); State = s; }
            catch (Reject r) { State = before; result.Error = r.Kind; result.Message = r.Message; }
            result.SolveMs = clock.Elapsed.TotalMilliseconds; return result;
        }

        // ---- the same in words: "sink the building 3 meters", "raise the tower back up" ----

        const string Metres = @"(?:(?<n>\d+(?:\.\d+)?|a|one|two|three|four|five|six|seven|eight|nine|ten) ?(?:m|meters?|metres?)\b)?"; const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex[] Sinks =
        {
            new Regex(@"^\W*(?:please )?(?<v>sink|bury|submerge) (?<x>.+?)(?: (?:by )?" + Metres + @")?(?: down| deep| deeper)?(?: (?:in|into|under|below|beneath) (?:the )?(?:ground|earth|floor|soil))?\s*[.!]?$", Loose),
            new Regex(@"^\W*(?:please )?(?<v>lower|push|move|shift|slide|drop|press|put|bring) (?<x>.+?)(?: down)?(?: (?:by )?" + Metres + @")?(?: down| deep| deeper)?(?: (?:in|into|under|below|beneath) (?:the )?(?:ground|earth|soil)| underground)\s*[.!]?$", Loose),
            new Regex(@"^\W*(?:please )?(?<v>lower) (?<x>.+?)(?: down)? (?:by )?" + Metres + @"\s*[.!]?$", Loose),
            new Regex(@"^\W*(?:please )?(?<v>raise|lift|pull|bring|move|push|slide) (?<x>.+?)(?: back)?(?: up)?(?: (?:by )?" + Metres + @")?(?: up)?(?: (?:out of|from|above|from under|over) (?:the )?(?:ground|earth|soil))\s*[.!]?$", Loose),
            new Regex(@"^\W*(?:please )?(?<v>raise|lift|pull|bring) (?<x>.+?)(?: back)? up(?: (?:by )?" + Metres + @")?\s*[.!]?$", Loose), new Regex(@"^\W*(?:please )?(?<v>raise|lift) (?<x>.+?) (?:by )?" + Metres + @"\s*[.!]?$", Loose)
        };
        static readonly string[] Few = { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };

        /// <summary>The command for a sentence about sinking or raising something that stands on the ground; null for anything else.</summary>
        ParseResult Depth(string text)
        {
            for (int i = 0; i < Sinks.Length; i++)
            {
                var m = Sinks[i].Match(text ?? ""); if (!m.Success) continue; bool up = i >= 3; var n = m.Groups["n"].Value.ToLowerInvariant();
                if (i == 2 && n == "") continue; var p = parser.Parse("delete " + m.Groups["x"].Value); if (!p.Ok || p.Commands.Count != 1 || p.Commands[0].Op != Op.Delete || p.Commands[0].Targets.Count == 0) continue;
                List<SceneObject> list; var keep = s; var told = notes; try { s = State; notes = new List<string>(); list = Many(p.Commands[0].Targets); } catch (Reject) { return null; } finally { s = keep; notes = told; }
                // Raising a lamp is about where it hangs; only what is in the ground, or can grow, is meant here.
                if (i >= 4 && !list.All(o => o.Sunk > 0 || n != "" && o.Type == "building") || (i == 2 || i == 3) && list.Any(o => o.SupportId != 0)) return null;
                p.Commands[0].Op = Op.Sink; float far = n == "" ? 0 : n == "a" ? 1 : Array.IndexOf(Few, n) > 0 ? Array.IndexOf(Few, n) : float.Parse(n, System.Globalization.CultureInfo.InvariantCulture); p.Commands[0].Amount = up ? far : -far; p.Commands[0].Name = up ? "up" : "down"; return p;
            }
            return null;
        }

        string Sink(Command c)
        {
            var list = Many(c.Targets); string said = null; foreach (var x in list) said = Raise(x, c.Amount != 0 ? c.Amount : c.Name == "up" ? Math.Max(0.1f, x.Sunk) : -Math.Max(0.3f, (x.Size.Y + x.Sunk) * 0.3f));
            s.SetFocus(list.Select(x => x.Id)); return list.Count == 1 ? said : c.Name == "up" ? $"Raised {Describe(list)}." : $"{Capital(Describe(list))} went down into the ground.";
        }
    }
}
