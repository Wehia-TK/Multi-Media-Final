using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>Objects called by their number: "house number one", "houses 1, 2 and 4", "houses one through four".</summary>
    public static partial class Everyday
    {
        static readonly string[] Counting = { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
        const string Digit = @"(?:\d{1,2}|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)";
        static readonly Regex Labelled = new Regex(@"\b(?<n>[a-z]{3,}) (?:number|no\.?|num\.?|nr\.?|#) ?(?<a>" + Digit + @")\b", How);
        static readonly Regex Owned = new Regex(@"\b(?<n>[a-z]{3,}) (?<a>" + Digit + @")(?='s? )", How);
        static readonly Regex Listed = new Regex(@"\b(?<n>[a-z]{3,}) (?<list>" + Digit + @"(?:(?:,? (?:and|&|plus) |, ?)(?:(?:\k<n>|the) )?" + Digit + @"\b)+)(?<next>(?:'s)?(?:[ ,]+[\w']+){0,3})", How);
        static readonly Regex Ranged = new Regex(@"\b(?<n>[a-z]{3,}) (?<a>" + Digit + @") ?(?<by>through|thru|to|until|till|up to|-|–) ?(?<again>[a-z]{3,} )?(?<b>" + Digit + @")\b(?<next>(?:[ ,]+[\w']+){0,2})", How);

        static int Value(string s) => int.TryParse(s, out var n) ? n : Array.IndexOf(Counting, s.ToLowerInvariant()) + 1;
        /// <summary>The object a word means, or null: "houses" is a house, "metres" is nothing.</summary>
        static string Thing(string word)
        {
            var t = Lexicon.Tokenize(word, new List<string>()); if (t.Count == 0 || t[0].Kind != Tok.Noun) return null; var one = Lexicon.NameOf(t[0]) ?? t[0].Value; return string.Equals(word, one, StringComparison.OrdinalIgnoreCase) || word.Length > 3 && word.EndsWith("s", StringComparison.OrdinalIgnoreCase) ? one : null;
        }
        static bool Several(string word, string one) => !string.Equals(word, one, StringComparison.OrdinalIgnoreCase);

        /// <summary>"house 1 and 2 red cars" and "house 1 and 2 metres left" count something else with their last number.</summary>
        static bool Counts(string next)
        {
            foreach (var t in Lexicon.Tokenize(next.Trim(' ', ','), new List<string>()))
            {
                if (t.Kind == Tok.Unit || t.Kind == Tok.Noun) return true;
                if (t.Kind != Tok.Color && t.Kind != Tok.Size) return false;
            }
            return false;
        }

        public static string Numbered(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text; text = Portion.Replace(text, m => Thing(m.Groups["n"].Value) != null ? m.Groups["n"].Value : m.Value);
            if (!Regex.IsMatch(text, @"[a-z] (?:number |no\.? ?|num\.? ?|nr\.? ?|# ?)?" + Digit + @"\b", How)) return text;
            text = Labelled.Replace(text, m => Thing(m.Groups["n"].Value) is string one ? one + " " + Value(m.Groups["a"].Value) : m.Value);
            text = Owned.Replace(text, m => Thing(m.Groups["n"].Value) is string one ? one + " " + Value(m.Groups["a"].Value) : m.Value);
            text = Apart.Replace(text, "");
            text = Ranged.Replace(text, m =>
            {
                var one = Thing(m.Groups["n"].Value); int a = Value(m.Groups["a"].Value), b = Value(m.Groups["b"].Value); if (one == null || b <= a || b - a > 11) return m.Value;
                bool twice = m.Groups["again"].Success, to = m.Groups["by"].Value.ToLowerInvariant() == "to"; if (twice && Thing(m.Groups["again"].Value.Trim()) != one) return m.Value;
                // "move house 1 to house 4" goes there; "turn house 1 to house 4 so that ..." means all four.
                if (to && !Several(m.Groups["n"].Value, one) && !Regex.IsMatch(m.Groups["next"].Value, @"^[ ,]*(?:all|so|such|until|should|must)\b", How)) return m.Value;
                if (Counts(m.Groups["next"].Value)) return m.Value;
                return string.Join(" and ", Enumerable.Range(a, b - a + 1).Select(i => one + " " + i)) + m.Groups["next"].Value;
            });
            text = Listed.Replace(text, m =>
            {
                var one = Thing(m.Groups["n"].Value); if (one == null || Counts(m.Groups["next"].Value)) return m.Value;
                return string.Join(" and ", Regex.Matches(m.Groups["list"].Value, @"\b" + Digit + @"\b", How).Cast<Match>().Select(d => one + " " + Value(d.Value))) + m.Groups["next"].Value;
            });
            text = Spelled.Replace(text, m => m.Groups["n"].Value is string n && Thing(n) == n.ToLowerInvariant() && !Counts(m.Groups["next"].Value) && !Regex.IsMatch(m.Groups["next"].Value, @"^ (?:times|x|percent|degrees?|more|of|by|at a time|after|behind the other|behind another|in front of|next to|on top|on each|on either|per)\b", How) ? n + " " + Value(m.Groups["a"].Value) + m.Groups["next"].Value : m.Value);
            return Each.Replace(text, "");
        }
        static readonly Regex Apart = new Regex(@"(?<=\b" + Digit + @") (?:individually|separately|one by one|each in turn)(?= )", How);
        // "turn house one around": only the words, "house 1" is fine as it is
        static readonly Regex Spelled = new Regex(@"(?<!\b(?:a|an|another|one|\d) )\b(?<n>[a-z]{3,}) (?<a>" + string.Join("|", Counting) + @")\b(?<next>(?: [\w']+){0,3})", How);
        // "the road segment", "the house model"
        static readonly Regex Portion = new Regex(@"\b(?<n>[a-z]{3,}) (?:segment|section|prop|asset|mesh)\b", How);
        // "house 1, house 2 and house 3 all look at the road", "rotate house 1 and house 2 individually"
        static readonly Regex Each = new Regex(@"(?<=\b[a-z]{3,} \d{1,2}),? (?:all|both)(?= )", How);

        /// <summary>
        /// Puts back the numbers a language model leaves out: for "swing house 2 round" it tends to answer "rotate the house", which means nothing
        /// when there are four.
        /// </summary>
        public static string Renumber(string sentence, string answer)
        {
            var said = Regex.Matches(Numbered(sentence ?? ""), @"\b(?<n>[a-z]{3,}) (?<a>" + Digit + @")\b", How).Cast<Match>().Select(m => (one: Thing(m.Groups["n"].Value), n: Value(m.Groups["a"].Value))).Where(x => x.one != null).Distinct().GroupBy(x => x.one).ToList();
            foreach (var g in said)
            {
                var bare = new Regex(@"\b(?:the|that|this) (?:(?:" + string.Join("|", Catalog.Colors.Keys) + @"|front) )*" + g.Key + @"\b(?! (?:\d{1,2}\b(?! ?(?:degrees?|met|m\b|times?|cm|percent|%))|to the|on the|in the|next|near))", How); var steps = answer.Split(';').Select(x => x.Trim()).Where(x => x != "").ToList(); var names = g.Select(x => g.Key + " " + x.n).ToList();
                var open = steps.Where(x => bare.IsMatch(x)).ToList(); if (open.Count == 0 || steps.Any(x => names.Any(n => Regex.IsMatch(x, @"\b" + n + @"\b", How)))) continue;
                if (names.Count == 1) steps = steps.Select(x => bare.Replace(x, names[0])).ToList();
                else if (open.Distinct().Count() == 1) { int at = steps.IndexOf(open[0]); var all = bare.Replace(open[0], string.Join(" and ", names), 1); steps = steps.Where(x => !bare.IsMatch(x)).ToList(); steps.Insert(Math.Min(at, steps.Count), all); }
                else if (open.Count == names.Count) { int k = 0; steps = steps.Select(x => bare.IsMatch(x) ? bare.Replace(x, names[k++]) : x).ToList(); }
                answer = string.Join("; ", steps);
            }
            return answer;
        }
    }
}
