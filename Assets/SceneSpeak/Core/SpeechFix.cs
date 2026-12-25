using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Spoken commands come back with words that only sound right: "make the boat 200 meters long" when the scene has a road and no boat.
    /// A word that means nothing here is compared by sound with the things that are in the scene. The original is always tried first.
    /// </summary>
    public static class SpeechFix
    {
        const RegexOptions How = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly (Regex, string)[] Rules =
        {
            (new Regex(@"^\W*(?:take|bake|mate|may|mike|makes|maker|made) (?=(?:the|all|it|them|every|this|that|these|those|my|their)\b.*\b(?:motors?|smaller|bigger|larger|longer|shorter|wider|narrower|taller|higher|faster|red|blue|green|white|black|yellow|long|wide|tall|fit)\b)", How), "make "),
            (new Regex(@"\b(cars?|bus(?:es)?|trucks?|vehicles?|vans?|taxis?|it|them|they|ones?) motors?\b", How), "$1 smaller"),
            (new Regex(@"^\W*at (?=(?:a|an|some|two|three|four|five|\d+) \w+)", How), "add "),
            (new Regex(@"(?<=\b(?:the|their|both|all|my) )(?:loads|ropes|roots|boats|robes|rows|rolls|growths)(?= (?:much |a lot |a bit |way )?(?:longer|wider|shorter|narrower|at least|very|as|twice|\d+|two|three))", How), "roads"), (new Regex(@"(?<=\b(?:the|their|my) )(?:load|rope|root|boat|robe|row|roll|growth|rode)(?= (?:much |a lot |a bit |way )?(?:longer|wider|shorter|narrower|at least|very|as|twice|\d+|two|three))", How), "road"),
            (new Regex(@"^\W*half (?=(?:a |an |the |some |all )?\w+s?\b(?! of)\w*)", How), "have "),
            (new Regex(@"\b(?:rose|rodes|rhodes) (?=(?:longer|wider|shorter|narrower|\d+))", How), "roads "),
            (new Regex(@"\b(?:by claims|bike lions|bike lines|bite lanes|bike planes|bike lane's|bicycle lines)\b", How), "bike lanes"), (new Regex(@"\b(?:walk ways?|walk away|walk aways|wok ways?|work ways?|walkaways?)\b", How), "walkways"),
            (new Regex(@"\b(?:street lie?ghts?|street lice|straight lights?|street flights?)\b", How), "streetlights"), (new Regex(@"\b(?:key ?osks?|chaos|chaosks?|kiosques?|key asks?|kias|khaki osk)\b", How), "kiosks"),
            (new Regex(@"\b(?:metros? stations?|matter station|metal station|metro stationed)\b", How), "metro station"), (new Regex(@"\b(?:water ?falls?|what a fall|water full|waterfowls?)\b", How), "waterfall"), (new Regex(@"\b(?:cast(?:le)? all|cassels?|council wall)\b", How), "castle")
        };

        /// <summary>
        /// Ordinary words that are no objects here but were certainly meant. Without this list "army" became "horse" and "square" became "watchtower",
        /// because those stood in the scene: a word the program doesn't know is not the same as a word that was misheard.
        /// </summary>
        static readonly HashSet<string> Real = new HashSet<string>((
            "army armies troops legion battalion regiment platoon horde militia soldier soldiers warrior warriors men enemy king queen prince princess lord villagers peasant archer archers crowd group team line lines row rows circle ring grid pile " +
            "square plaza piazza market center centre middle court courts courtyard village town city kingdom empire capital district quarter region area place spot corner corners edge edges border side sides top bottom front back left right north south east west " +
            "forest woods jungle desert beach island valley river stream ocean sea coast shore field fields meadow ground land grass sand snow water lava fire smoke sky sun moon star stars cloud clouds rain wind fog storm weather " +
            "style theme look mood feeling way kind type sort shape size color colour height width length distance space room gap level levels story stories floor floors window windows roof roofs wall walls entrance gate gates tower towers " +
            "modern medieval ancient old new big small large huge tiny tall short long wide narrow thick thin high low close far near other others same different random organized organised neat straight round main whole entire more less most few many much lot lots bit half double " +
            "scene world map view camera picture everything everyone something anything nothing thing things stuff object objects item items one ones time day morning evening hour minute second " +
            "net drum whale eagle parade satellite sword shield arrow bow banner flag torch cart wagon dungeon moat arena harbor dock mansion palace tavern inn monastery wizard witch monster ghost zombie alien robot " +
            "attack battle war fight defend march guard protect surround cover connect line order formation ranks").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

        /// <summary>The transcripts, followed by repaired versions of them.</summary>
        public static List<string> With(IReadOnlyList<string> heard, SceneState scene)
        {
            var all = heard.ToList(); foreach (var t in heard) { var ruled = Rule(t); foreach (var x in new[] { ruled, Sound(t, scene), Sound(ruled, scene) }) if (x != null && !all.Contains(x)) all.Add(x); }
            return all;
        }

        static string Rule(string t) { foreach (var (from, to) in Rules) t = from.Replace(t, to); return t; }

        static string Sound(string text, SceneState scene)
        {
            var here = scene.Objects.Select(o => o.Type).Distinct().ToList(); if (here.Count == 0 || Regex.IsMatch(text, @"\b(?:delete|remove|destroy|erase|clear|get rid)\b", How)) return text; // never guess what to throw away
            bool paths = Regex.IsMatch(text, @"\b(?:walkways?|paths?|sidewalks?)\b", How); // nobody lays a path to a car
            var names = new List<string>(); foreach (var id in here) { if (paths && Catalog.Get(id).Vehicle) continue; names.Add(id); if (id == "street") names.Add("road"); if (id == "bush" || id == "tree") continue; }
            bool about = Regex.IsMatch(text, @"\b(?:long|longer|length|wide|wider|lanes?|narrower|met(?:er|re)s?|highway)\b", How) && here.Contains("street");
            return Regex.Replace(text, @"(?<=\b(the|their|all|both|these|those|my|every|each|and|to|of|this|that|a|an|some|two|three|\d+)\s+(?:\w+ )?)[A-Za-z']{3,}", m =>
            {
                string w = m.Value.ToLowerInvariant(); var t = Lexicon.Tokenize(w, new List<string>()); bool many = w.EndsWith("s") && !w.EndsWith("ss");
                if (Real.Contains(w) || w.EndsWith("s") && Real.Contains(w.Substring(0, w.Length - 1))) return m.Value; // "night" isn't in that list: it sounds exactly like "knight"
                if (here.Any(h => h == w || h.EndsWith(" " + w) || h.StartsWith(w + " "))) return m.Value;
                // A real object that just isn't in the scene stays: the answer then says so. Only "make the boat 200 meters long" can't mean a boat.
                bool known = t.Count > 0 && t[0].Kind == Tok.Noun && t[0].Text == w; if (known && (!about || here.Contains(t[0].Value)) || !known && t.Count > 0 && t[0].Kind != Tok.Word) return m.Value;
                // What is being added can be anything; what is being changed must be there already.
                bool fresh = Regex.IsMatch(text.Substring(0, m.Index), @"\b(?:add|put|build|create|place|want|need|give me|with)(?: me)? (?:a|an|some|two|three|\d+) (?:\w+ )?$", How);
                string best = null; float low = known ? 0.6f : fresh ? 0.12f : 0.2f; string heard = Code(w);
                foreach (var n in known ? new List<string> { "road" } : fresh ? Catalog.Types.Keys.ToList() : names) { string like = Code(many ? Lexicon.Pluralize(n) : n); if (!known && Swap(heard[0], like[0]) > 0.3f) continue; float d = Distance(heard, like) - (about && n == "road" ? 0.12f : 0); if (d < low) { low = d; best = many ? Lexicon.Pluralize(n) : n; } }
                return best ?? m.Value;
            }, How);
        }

        /// <summary>A rough phonetic spelling: one letter per sound, all vowels alike.</summary>
        static string Code(string w)
        {
            var b = new StringBuilder(); w = w.Replace("ph", "f").Replace("ck", "k").Replace("sh", "S").Replace("ch", "S").Replace("wh", "w").Replace("kn", "n").Replace("x", "ks").Replace("qu", "kw").Replace("gh", "").Replace(" ", "");
            if (w.EndsWith("e") && w.Length > 3) w = w.Substring(0, w.Length - 1); if (w.EndsWith("es") && w.Length > 4) w = w.Substring(0, w.Length - 2) + "s";
            foreach (char c in w)
            {
                char k = "aeiouy".IndexOf(c) >= 0 ? 'V' : c == 'c' || c == 'q' ? 'k' : c == 'z' ? 's' : c == 'j' ? 'S' : c; if (k == 'h' || k == '\'') continue; if (b.Length > 0 && b[b.Length - 1] == k) continue; b.Append(k);
            }
            return b.ToString();
        }

        static float Swap(char a, char b)
        {
            if (a == b) return 0; string p = a < b ? $"{a}{b}" : $"{b}{a}";
            switch (p) { case "bp": case "dt": case "gk": case "fv": return 0.1f; case "Ss": return 0.3f; case "lr": case "mn": case "rw": return 0.5f; case "kp": case "kt": case "pt": case "bd": case "bg": case "dg": case "dp": case "gt": case "bt": case "dk": return 0.6f; }
            return a == 'V' || b == 'V' ? 1.2f : 1;
        }

        static float Distance(string a, string b)
        {
            var d = new float[a.Length + 1, b.Length + 1]; float Drop(char c) => c == 'V' ? 0.4f : c == 'r' || c == 'l' ? 0.6f : 1;
            for (int i = 1; i <= a.Length; i++) d[i, 0] = d[i - 1, 0] + Drop(a[i - 1]); for (int j = 1; j <= b.Length; j++) d[0, j] = d[0, j - 1] + Drop(b[j - 1]);
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) d[i, j] = Math.Min(d[i - 1, j - 1] + Swap(a[i - 1], b[j - 1]), Math.Min(d[i - 1, j] + Drop(a[i - 1]), d[i, j - 1] + Drop(b[j - 1])));
            return d[a.Length, b.Length] / Math.Max(1, Math.Max(a.Length, b.Length));
        }

        /// <summary>A few sentences in the style of a command, with the names of what is in the scene, so that the recogniser expects those words.</summary>
        public static string Hint(SceneState scene)
        {
            var here = scene.Objects.GroupBy(o => o.Type).OrderByDescending(g => g.Max(o => o.Id)).Select(g => g.Key == "street" ? "roads" : Lexicon.Pluralize(g.Key)).Where(n => n != "roads" && n != "walkways" && n != "cars" && n != "kiosks").Take(8).ToList();
            return "Make the army face the castle. Add an army of soldiers to the city square. Make the roads longer and wider. Make the cars smaller. Add walkways to the kiosks and the " + (here.Count > 0 ? string.Join(", ", here) : "buildings, trees, houses") + ".";
        }
    }
}
