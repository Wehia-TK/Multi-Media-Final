using System;
using System.Collections.Generic;

namespace SceneSpeak.Core
{
    /// <summary>"4 lanes", "add bike lanes to the road", "3 times wider", "20 metres wide".</summary>
    public sealed partial class CommandParser
    {
        int LaneCount(float n) { if (n < 1 || n != Math.Floor(n) || n > ObjectType.MaxLanes) throw Value($"A road can have 1 to {ObjectType.MaxLanes} lanes."); return (int)n; }

        /// <summary>"a road with 4 lanes and bike lanes": part of the new road, not a second thing.</summary>
        void WithLanes(Command c)
        {
            if (c.Type != "street" && c.Type != "crossroad") return;
            while (true)
            {
                int k = 0; while (At(k).Kind == Tok.With || k > 0 && At(k).Kind == Tok.Det || At(k).Kind == Tok.Conj && c.Lanes + (c.Bikes ? 1 : 0) > 0) k++; if (k == 0) return;
                if (At(k).Kind == Tok.Num && At(k + 1).Kind == Tok.Lanes && At(k + 1).Value == "car") { c.Lanes = LaneCount(At(k).Number); pos += k + 2; }
                else if (At(k).Kind == Tok.Lanes && At(k).Value == "bike") { c.Bikes = true; pos += k + 1; if (Is(Tok.Both)) pos++; }
                else return;
            }
        }

        static bool Road(Token t) => t.Kind == Tok.Noun && (t.Value == "street" || t.Value == "crossroad");

        /// <summary>A clause about the lanes of a road that is there already.</summary>
        bool LaneTalk()
        {
            int k = 0; while (!Done(k) && At(k).Kind != Tok.Lanes) k++; if (At(k).Kind != Tok.Lanes) return false;
            int last = k; while (true) { int j = last + 1; if (At(j).Kind == Tok.Conj) j++; while (At(j).Kind == Tok.Det || At(j).Kind == Tok.Num || At(j).Kind == Tok.With) j++; if (At(j).Kind != Tok.Lanes) break; last = j; }
            int noun = -1, it = -1, verbAt = -1; bool other = false, without = false, sides = false;
            for (int j = 0; j <= last || !Done(j); j++)
            {
                var t = At(j); if (Road(t)) noun = noun < 0 ? j : noun; else if (t.Kind == Tok.Noun || t.Kind == Tok.Scene) other = true; else if (t.Kind == Tok.Pron) it = it < 0 ? j : it; else if (t.Kind == Tok.Verb && verbAt < 0) verbAt = j; else if (t.Kind == Tok.Both || t.Text != null && t.Text.Contains("each side")) sides = true;
                if (t.Kind == Tok.Not || t.Kind == Tok.Gone && t.Text != "out" || t.Kind == Tok.Verb && t.Value == "delete" || t.Text == "no") without = true;
            }
            if (other) return false; bool adds = verbAt < 0 || At(verbAt).Value == "add" || At(verbAt).Value == "put" && !(noun >= 0 && At(noun - 1 < 0 ? 0 : noun - 1).Value == "the");
            // "add a 4 lane road", "a road with bike lanes" is a new one; "make the road a 4 lane road" isn't.
            if (noun > last && noun <= last + 3 && it < 0 && adds && !(At(noun - 1).Kind == Tok.Det && At(noun - 1).Value == "the") && At(last + 1).Kind != Tok.To && At(last + 1).Kind != Tok.Rel && At(last + 1).Kind != Tok.Both && At(last + 1).Kind != Tok.Along) return false;
            if (noun >= 0 && noun < k && adds && it < 0 && HasWith(noun, k) && !(noun > 0 && At(noun - 1).Kind == Tok.Det && At(noun - 1).Value == "the")) return false;
            var c = new Command { Op = Op.Lanes, Name = "count" }; bool cars = false;
            for (int j = 0; j <= last; j++)
            {
                if (At(j).Kind != Tok.Lanes) continue; if (At(j).Value == "bike") { c.PerSide = true; c.Tall = without; continue; }
                int n = j - 1; while (n > 0 && (At(n).Kind == Tok.Size || At(n).Kind == Tok.Det && !At(n).Text.StartsWith("a"))) n--; bool more = false; for (int q = 0; q < j; q++) more |= At(q).Text != null && (At(q).Text.Contains("another") || At(q).Text.Contains("more") || At(q).Text.Contains("extra") || At(q).Text.Contains("additional"));
                cars = true; c.Amount = n >= 0 && At(n).Kind == Tok.Num ? At(n).Number : 1; bool holds = n > 0 && (At(n - 1).Kind == Tok.With || At(n - 1).Kind == Tok.Be || At(n - 1).Kind == Tok.To);
                c.Toggle = without || more || verbAt >= 0 && At(verbAt).Value == "add" && !holds; if (sides) c.Amount *= 2; if (without) c.Amount = -c.Amount; if (!c.Toggle) c.Amount = LaneCount(c.Amount);
            }
            if (!cars) { c.Name = "bikes"; }
            if (noun >= 0) { int save = pos; int from = noun; while (from > 0 && (At(from - 1).Kind == Tok.Det || At(from - 1).Kind == Tok.All || At(from - 1).Kind == Tok.Num && At(from - 1).Kind != Tok.Lanes || At(from - 1).Kind == Tok.Size || At(from - 1).Kind == Tok.Color || At(from - 1).Kind == Tok.Ordinal) && !(from - 1 > 0 && At(from - 2).Kind == Tok.Lanes)) from--; pos += from; bool count = At(noun + 1 - from).Kind == Tok.Num && At(noun + 2 - from).Kind == Tok.Lanes; c.Targets = new List<Ref> { OneRef(false) }; if (count) c.Targets[0].Number = 0; pos = Math.Max(pos, save); int end = save + last + 1; if (pos < end) pos = end; }
            else { pos += last + 1; if (it >= 0) c.Targets = new List<Ref> { It() }; }
            while (!Done()) pos++; lastVerb = "make"; Emit(c); return true;
        }

        bool HasWith(int a, int b) { for (int j = a; j < b; j++) if (At(j).Kind == Tok.With) return true; return false; }

        /// <summary>Wider and narrower are about lanes on a road and about one side of everything else that has a length.</summary>
        bool AboutWidth(List<Ref> refs)
        {
            bool Wide(Token t) => t.Text != null && (t.Text.Contains("wide") || t.Text.Contains("width") || t.Text.Contains("narrow"));
            bool thing = refs.Count > 0 && refs[0].Type != null && !(Catalog.Get(refs[0].Type).Road || Catalog.Get(refs[0].Type).Path || Catalog.Get(refs[0].Type).Stretches); if (thing) return false;
            if (Is(Tok.Num) && At(1).Kind == Tok.Unit)
            {
                if (At(1).Value == "x" && (Wide(At(1)) || Wide(At(2)))) { Emit(new Command { Op = Op.Lanes, Name = "width", Targets = refs, Amount = Cur.Number }); pos += Wide(At(1)) ? 2 : 3; return true; }
                if (At(1).Value == "%" && Wide(At(2))) { float f = Cur.Number / 100; Emit(new Command { Op = Op.Lanes, Name = "width", Targets = refs, Amount = Float(At(2).Value) < 1 ? 1 - f : 1 + f }); pos += 3; return true; }
                if ((At(1).Value == "m" || At(1).Value == "cm") && Wide(At(2))) { bool more = At(2).Kind == Tok.Compare; float sign = Float(At(2).Value) < 1 ? -1 : 1, m = Metres(); Emit(new Command { Op = Op.Lanes, Name = more ? "plus" : "wide", Targets = refs, Amount = more ? m * sign : m }); pos++; return true; }
            }
            if (!(Is(Tok.Compare) || Is(Tok.Size) && At(1).Kind != Tok.Noun) || !Wide(Cur)) return false;
            float by = Float(Cur.Value); pos++;
            if (Is(Tok.By) && At(1).Kind == Tok.Num && At(2).Kind == Tok.Unit && (At(2).Value == "m" || At(2).Value == "cm")) { pos++; float m = Metres(); Emit(new Command { Op = Op.Lanes, Name = "plus", Targets = refs, Amount = by < 1 ? -m : m }); return true; }
            if (Is(Tok.By) && At(1).Kind == Tok.Num) { pos++; by = Cur.Number; pos++; Take(Tok.Unit); }
            Emit(new Command { Op = Op.Lanes, Name = "width", Targets = refs, Amount = by }); return true;
        }
    }
}
