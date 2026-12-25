using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Time of day, weather, ground and lights: "make it a snowy night", "let it rain", "change the floor to sand",
    /// "turn off the lights", or tagged onto another command as in "build a city at night".
    /// A phrase only counts when every word in it belongs to this small vocabulary, so ordinary commands are never captured.
    /// </summary>
    public static class Ambience
    {
        static readonly Dictionary<string, string> Time = new Dictionary<string, string>
        {
            {"night","night"},{"nighttime","night"},{"night-time","night"},{"midnight","night"},{"day","noon"},{"daytime","noon"},{"daylight","noon"},{"noon","noon"},{"midday","noon"},{"afternoon","noon"},
            {"morning","morning"},{"sunrise","morning"},{"dawn","morning"},{"sunset","sunset"},{"evening","sunset"},{"golden","sunset"},{"dusk","dusk"},{"twilight","dusk"}
        };
        static readonly Dictionary<string, string> Sky = new Dictionary<string, string>
        {
            {"rain","rain"},{"raining","rain"},{"rainy","rain"},{"wet","rain"},{"snow","snow"},{"snowing","snow"},{"snowy","snow"},{"winter","snow"},{"fog","fog"},{"foggy","fog"},{"mist","fog"},{"misty","fog"},{"haze","fog"},{"hazy","fog"},
            {"storm","storm"},{"stormy","storm"},{"thunder","storm"},{"thunderstorm","storm"},{"lightning","storm"},{"cloudy","cloudy"},{"clouds","cloudy"},{"overcast","cloudy"},{"gloomy","cloudy"},{"sunny","clear"},{"sunshine","clear"},{"dry","clear"},{"summer","clear"}
        };
        static readonly Dictionary<string, string> Soil = new Dictionary<string, string>
        {
            {"grass","grass"},{"grassy","grass"},{"lawn","grass"},{"wood","wood"},{"wooden","wood"},{"parquet","wood"},{"indoor","wood"},{"stone","paving"},{"stones","paving"},{"cobblestone","paving"},{"cobblestones","paving"},{"cobbles","paving"},{"paving","paving"},{"pavement","paving"},{"brick","paving"},
            {"sand","sand"},{"sandy","sand"},{"desert","sand"},{"beach","sand"}
        };
        static readonly HashSet<string> Filler = new HashSet<string>("make making it its it's turn set change switch the a an time of day to into be is please let lets there with weather season start starting begin stop stopping end remove get rid no sky skies in at on during under outside scene for from and hour bit some very really heavy light lighting now again looks look like feel want i would i'd like".Split(' '));
        static readonly HashSet<string> SoilWords = new HashSet<string> { "ground", "floor", "terrain", "land", "surface" };
        static readonly HashSet<string> Lamps = new HashSet<string> { "light", "lights", "lamp", "lamps", "streetlights", "streetlight" };

        static string[] Words(string t) => new string(t.ToLowerInvariant().Select(c => char.IsLetter(c) || c == '\'' || c == '-' ? c : ' ').ToArray()).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        static List<Command> Read(string text)
        {
            var w = Words(text); var r = new List<Command>(); if (w.Length == 0 || w.Length > 14) return null;
            void Set(string what, string value) { r.RemoveAll(c => c.Name == what); r.Add(new Command { Op = Op.Ambience, Name = what, Color = value }); }
            if ((" " + string.Join(" ", w) + " ").Contains(" winter scene ") || (" " + string.Join(" ", w) + " ").Contains(" snow scene ")) return null; // a recipe
            // "turn off all the lights"
            var lamp = w.Where(x => x != "all" && x != "the" && x != "please" && x != "every" && x != "street" && x != "in" && x != "scene").ToList();
            if (lamp.Count == 3 && (lamp[0] == "turn" || lamp[0] == "switch") && (lamp[1] == "on" || lamp[1] == "off") && Lamps.Contains(lamp[2])) { Set("lights", lamp[1]); return r; }
            if (lamp.Count == 3 && (lamp[0] == "turn" || lamp[0] == "switch") && (lamp[2] == "on" || lamp[2] == "off") && Lamps.Contains(lamp[1])) { Set("lights", lamp[2]); return r; }
            if (lamp.Count == 2 && Lamps.Contains(lamp[0]) && (lamp[1] == "on" || lamp[1] == "off")) { Set("lights", lamp[1]); return r; }

            bool soil = w.Any(SoilWords.Contains), stop = w.Any(x => x == "stop" || x == "end" || x == "remove" || x == "no" || x == "rid" || x == "stopping"), sky = w.Any(x => x == "weather" || x == "sky" || x == "skies");
            bool day = false;
            for (int i = 0; i < w.Length; i++)
            {
                var x = w[i];
                if (soil && Soil.TryGetValue(x, out var g)) { Set("ground", g); continue; }
                if (soil && (x == "snow" || x == "snowy")) { Set("weather", "snow"); continue; }
                if (SoilWords.Contains(x)) continue;
                if (x == "day" && i > 1 && w[i - 1] == "of") continue;                          // "time of day"
                if (x == "day") { day = true; continue; }
                if (Time.TryGetValue(x, out var t)) { Set("time", t); continue; }
                if (Sky.TryGetValue(x, out var v)) { Set("weather", stop ? "clear" : v); continue; }
                if (x == "clear" && (sky || r.Count > 0)) { Set("weather", "clear"); continue; }
                if (x == "bright" && (day || w.Contains("day"))) { Set("weather", "clear"); continue; }
                if (!Filler.Contains(x)) return null;
            }
            // "a rainy day" is about the rain, but it isn't night either.
            if (day && r.All(c => c.Name != "time")) Set("time", "noon");
            if (r.Count == 0) return null;
            // A bare "rain", "add snow" is fine; "light" alone or an object name never gets here because it needs one of the words above.
            return r;
        }

        /// <summary>Takes the ambience part out of an utterance. What remains goes to the main parser; empty when nothing remains.</summary>
        public static string Extract(string text, List<Command> found)
        {
            text = (text ?? "").Trim().TrimEnd('.', '!', '?');
            foreach (var lead in new[] { "add ", "give me ", "create ", "can you ", "could you ", "let's ", "" })
                if (text.StartsWith(lead, StringComparison.OrdinalIgnoreCase)) { var all = Read(text.Substring(lead.Length)); if (all != null) { found.AddRange(all); return ""; } }

            // Whole clauses at either end: "make it night and add a lamp".
            foreach (var sep in new[] { "; ", ";", ", and ", ", then ", " and then ", " then ", ", ", " and ", ". " })
            {
                int a = text.IndexOf(sep, StringComparison.OrdinalIgnoreCase); if (a < 0) continue;
                var first = Read(text.Substring(0, a)); if (first != null) { found.AddRange(first); return Extract(text.Substring(a + sep.Length), found); }
                int b = text.LastIndexOf(sep, StringComparison.OrdinalIgnoreCase);
                var end = Read(text.Substring(b + sep.Length)); if (end != null) { var rest = Extract(text.Substring(0, b), found); found.AddRange(end); return rest; }
            }
            // In the middle: "add a house and make it night and add a car".
            var clause = System.Text.RegularExpressions.Regex.Match(text, @"(?:,|;|\band then\b|\bthen\b|\band\b)\s*((?:make|turn|set|let|change) (?:it|the time|the weather|the sky)\b.*?)(?=\s*(?:,|;|\band\b|\bthen\b))", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (clause.Success && Read(clause.Groups[1].Value) is List<Command> mid) { found.AddRange(mid); return Extract(text.Remove(clause.Index, clause.Length), found); }
            var white = System.Text.RegularExpressions.Regex.Match(text, @"\s*\b(?:all )?covered (?:in|with) snow\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (white.Success && white.Index > 0) { found.Add(new Command { Op = Op.Ambience, Name = "weather", Color = "snow" }); return Extract(text.Remove(white.Index, white.Length), found); }
            // A tail: "build a city at night", "a park in the rain", "a forest on a foggy morning".
            foreach (var p in new[] { " at ", " in ", " on ", " during ", " with ", " under " })
            {
                int b = text.LastIndexOf(p, StringComparison.OrdinalIgnoreCase); if (b < 0) continue;
                var tail = text.Substring(b + 1); if (Words(tail).Any(SoilWords.Contains)) continue;
                var r = Read(tail); if (r != null) { found.AddRange(r); return text.Substring(0, b); }
            }
            return text;
        }

        static readonly HashSet<string> Urban = new HashSet<string> { "building", "crossroad", "traffic light", "shop", "school", "hospital", "gas station", "parking meter", "phone booth" };

        static readonly HashSet<string> Plain = new HashSet<string> { "cube", "sphere", "cylinder", "cone", "person", "plant", "dog", "cat", "ball", "robot" };

        /// <summary>The ground to show: the one asked for, or one that suits what's in the scene.</summary>
        public static string GroundFor(SceneState s)
        {
            if (s.Ground != "") return s.Ground;
            if (s.Objects.Any(o => Urban.Contains(o.Type))) return "paving";
            if (s.Objects.Any(o => o.Def.Outdoor)) return "grass";
            return s.Objects.Any(o => !o.Def.Outdoor && !Plain.Contains(o.Type)) ? "wood" : "grass";
        }
    }
}
