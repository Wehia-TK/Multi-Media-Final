using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>
    /// A language model that doesn't understand a sentence tends to answer with something big. Two of those answers would undo the
    /// user's work, so they are only let through when the sentence itself calls for them: building a whole new scene into the one
    /// that is there, and deleting everything.
    /// </summary>
    public static class RewriteGuard
    {
        const RegexOptions How = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Asks = new Regex(@"\b(?:build|create|add|generate|want|need|like|give|put|set up|have|somewhere|place (?:a|an|some)|show|turn (?:it|this) into|make (?:me |us )?(?:a|an|some|it)|imagine|draw)\b", How);
        static readonly Regex Clears = new Regex(@"\b(?:delete|remove|clear|erase|wipe|empty|start (?:over|again|fresh)|from scratch|reset|rid|clean|nothing|fresh|gone|blank|new scene|throw|trash|destroy|take)\b", How);
        static readonly Regex Everything = new Regex(@"^(?:delete|remove|clear|erase) (?:everything|all|all objects|it all|the scene|the whole scene)$|^clear$", How);
        static readonly Regex Scene = new Regex(@"^(?:build|create|make|add|generate|set up) (?:me )?(?:a|an|the|another) (?:\w+ )?(?:" + string.Join("|", Recipes.Steps.Keys.Concat(Recipes.Names.Keys).Distinct().OrderByDescending(k => k.Length).Select(Regex.Escape)) + @")(?: scene)?(?: with .*)?$", How);

        /// <summary>The answer without steps the sentence gives no reason for; null when nothing is left.</summary>
        public static string Check(string sentence, string scene, string answer)
        {
            if (answer == null || sentence == null) return answer; answer = Everyday.Renumber(sentence, answer); bool empty = string.IsNullOrWhiteSpace(scene);
            var kept = new List<string>();
            foreach (var part in answer.Split(';'))
            {
                var step = part.Trim(' ', '.'); if (step == "") continue;
                if (!empty && Everything.IsMatch(step) && !Clears.IsMatch(sentence)) continue;
                if (!empty && Scene.IsMatch(step) && !Asks.IsMatch(sentence)) continue;
                kept.Add(step);
            }
            return kept.Count == 0 ? null : string.Join("; ", kept);
        }
    }
}
