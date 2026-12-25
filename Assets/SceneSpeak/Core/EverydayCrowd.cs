using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Armies, forests around things, and "leave only one": wordings whose meaning depends on how many of something there are.
    /// Like the rest of Everyday, each rule turns one sentence into a plainer one.
    /// </summary>
    public static partial class Everyday
    {
        const string Troops = "army|armies|troops|legion|battalion|regiment|platoon|horde|militia|warband", Fighters = "soldiers?|knights?|warriors?|men|troops|fighters?|guards?";
        const string Few = "one|two|three|four|five|six|seven|eight|nine|ten|\\d+";
        static readonly string[] Small = { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };
        static int HowMany(string w) { int i = Array.IndexOf(Small, w.ToLowerInvariant()); return i >= 0 ? i + 1 : int.TryParse(w, out int n) ? n : -1; }

        /// <summary>Soldiers stand in ranks: about twice as wide as deep, in even rows.</summary>
        static string Ranks(int n, string who)
        {
            if (n < 6) return $"{n} {who}"; int rows = Math.Max(2, (int)Math.Round(Math.Sqrt(n / 2.0))); while (rows > 2 && n % rows != 0) rows--; return $"{n} {who} in {rows} rows";
        }

        public static string Crowd(string text, SceneState scene)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = Regex.Replace(text, @"\b(?:a|one|1) hundred(?! and| \w+ty)\b", "100", How);
            // "an organised army of 60 soldiers"
            text = Regex.Replace(text, $@"\b(?:a|an|another|one|some)? ?(?:(?:organi[sz]ed|big|huge|large|massive|whole|entire|medieval|small|little|strong|full|marching) )*(?:{Troops})(?: (?:of|with) (?:about |around |roughly )?(\d+|{Few}) (\w+))?\b", m =>
            {
                if (Regex.IsMatch(text.Substring(0, m.Index), @"\b(?:the|this|that|my|our|other|enemy|whole|entire)\s*$", How)) return m.Value;
                int n = m.Groups[1].Success ? HowMany(m.Groups[1].Value) : Regex.IsMatch(m.Value, @"\b(?:big|huge|large|massive)\b", How) ? 60 : Regex.IsMatch(m.Value, @"\b(?:small|little)\b", How) ? 10 : 24;
                string who = m.Groups[2].Success && !Regex.IsMatch(m.Groups[2].Value, $"^(?:{Fighters})$", How) ? m.Groups[2].Value : "knights"; return (m.Value.StartsWith(" ") ? " " : "") + Ranks(Math.Max(1, n), who);
            }, How);
            // "make the army 100 soldiers": that many in all, not that many more
            var size = Regex.Match(text, $@"^\W*(?:please |create,? |so |and |now )*(?:make|turn|grow|increase|expand|bring|set)(?: up)? (?:the|this|that|my|our) (?:{Troops}|knights|soldiers)(?: (?:to|into|up to|have|be|has|number))? (\d+)(?: (?:{Fighters}|strong|people))*(?: big| large| strong| in total| in all)?(?:, (?:not|and not|instead of) .*)?\W*$", How);
            if (size.Success)
            {
                var all = scene.Objects.Where(o => o.Type == "knight").OrderBy(o => o.Id).ToList(); int want = HowMany(size.Groups[1].Value), more = want - all.Count;
                if (all.Count == 0) return "add " + Ranks(want, "knights"); if (more > 0) return $"add {Ranks(more, "knights")} next to {all[all.Count - 1].Name}";
                if (more < 0 && want > 0) return "delete " + string.Join(" and ", all.Skip(want).Select(o => o.Name)); return text;
            }
            text = Regex.Replace(text, $@"\b(the|this|that|my|our) (?:(?:organi[sz]ed|whole|entire|big) )*(?:{Troops})\b", "the knights", How);
            // "a forest around the village" is trees around it, not a patch of forest somewhere else
            text = Regex.Replace(text, @"\ba (?:(?:big|thick|dense|dark|large|small|deep) )*(?:forest|woods?|ring of trees|circle of trees) (?:that goes |going |which goes )?(?:all )?(?:around|surrounding|encircling) ", "40 trees around ", How);
            text = Regex.Replace(text, @"^\W*(?:please )?(?:surround|encircle|enclose|ring) (everything|it all|the (?:whole |entire )?(?:\w+ )?(?:village|city|town|kingdom|scene|world|place|area)) (?:with|by|in) (?:a (?:\w+ )?(?:forest|woods?)|lots of trees|many trees)\W*$", "add 40 trees around $1", How);
            text = Regex.Replace(text, @"^\W*(?:please )?(?:surround|encircle|enclose|ring) (everything|it all) (?:with|by|in) (.+?)\W*$", "add $2 around everything", How);
            text = Regex.Replace(text, @"\baround (?:it all|the (?:whole |entire )?(?:scene|world|place|area|(?:medieval )?(?:village|city|town)))(?=\W*$)", "around everything", How);
            text = Regex.Replace(text, @"\baround everything\b", "around all objects", How);
            return Fewer(text, scene);
        }

        /// <summary>"There are too many churches, leave only one": the others of that kind go, and nothing else.</summary>
        static string Fewer(string text, SceneState scene)
        {
            var m = Regex.Match(text, $@"^\W*(?:please )?(?:(?:remove|delete|get rid of|take away|clear)(?: all(?: of)?)?(?: the)? (?:but|except(?: for)?) (?<n>{Few}) (?<what>[a-z ]+?)|(?:leave|keep)(?: me)?(?: with)? (?:only|just) (?<n>{Few}) (?<what>[a-z ]+?)|(?:leave|keep) (?<n>{Few}) (?<what>[a-z ]+?) only|(?:remove|delete)(?: all)?(?: the)?(?: other| extra)? (?<what>[a-z ]+?)(?:,? (?:and|to|until|so|but)(?: \w+)?)? (?:leave|leaving|keep|keeping|except|but)(?: for)?(?: only| just)? (?<n>{Few})(?: of them)?|(?:there (?:are|is|'s) )(?:way |far )?too many (?<what>[a-z ]+?)[,.; ]+(?:(?:please|so|and|remove (?:some|them)|delete (?:some|them)|to) )*(?:leave|keep) (?:only |just )?(?<n>{Few})(?: of them)?)\W*$", How);
            if (!m.Success) return text; int n = HowMany(m.Groups["n"].Value); string what = Regex.Replace(m.Groups["what"].Value.Trim().ToLowerInvariant(), "^(?:of )?the ", ""); if (n < 1) return text;
            var kind = scene.Objects.Where(o => o.Type == what || Lexicon.Pluralize(o.Type) == what).OrderBy(o => o.Id).ToList();
            if (kind.Count == 0) { var t = Lexicon.Tokenize(what, new System.Collections.Generic.List<string>()); if (t.Count == 1 && t[0].Kind == Tok.Noun) kind = scene.Objects.Where(o => o.Type == t[0].Value).OrderBy(o => o.Id).ToList(); }
            return kind.Count <= n ? text : "delete " + string.Join(" and ", kind.Skip(n).Select(o => o.Name));
        }
    }
}
