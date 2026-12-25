using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Asks a local Ollama model to reword a sentence the parser rejected. The answer is only text in our own
    /// command language: it goes back through the parser and all validation, so the model can't touch the scene.
    /// </summary>
    public sealed class LlmRewriter : IRewriter
    {
        public string Host = "http://localhost:11434", Model = "qwen3.5:4b";
        static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

        // Constant, so the server can reuse its cached evaluation of it; the scene goes in the user message.
        static readonly string Prompt =
            "You translate a user's sentence into commands for a 3D scene editor. Output only commands separated by \"; \", nothing else.\n" +
            "Write commands like these, with whatever objects, numbers, colors and places the sentence needs:\n" +
            "add a chair\nadd 3 small red chairs next to the table\nadd a bench in front of the house\nadd a plant in the corner\nadd a building with 6 floors behind the street\nadd a stack of 4 barrels\nadd 5 trees in a row\nadd 10 rocks scattered\nadd 4 benches along the path\nadd streetlights on both sides of the street\nadd a walkway up to the house\nsurround the table with chairs\nput a fence around the house\n" +
            "move the bench to the left of the tree\nmove the car 2 meters forward\nmove the bed to the corner\nmove the house across the street\nput house 1 and house 2 behind the street\nput house 3 in front of the street\nmake the street longer\nflip the bench upside down\ntip the barrel on its side\nstand the barrel upright\nrotate the car 90 degrees\nmake the tree bigger\nmake the tree smaller\nmake the car blue\nmake the bench face the tree\nmake the houses face the street\nmake house 2 face left\nrotate house 1 and house 3 180 degrees\nadd a person in front of house 2\norganize the buildings\nadd a walkway to every building\nswap the bench and the tree\nreplace the bench with a barrel\nduplicate the tree\nspread the trees out\n" +
            "delete the bench\ndelete everything\ndelete everything except the house\nundo\nwalk to the house\nbuild a park\nmake it night\nmake it rainy\nturn on the lights\n" +
            "Objects: " + string.Join(", ", Catalog.Types.Keys) + "\nColors: " + string.Join(", ", Catalog.Colors.Keys) + "\nSizes: small, big, huge\n" +
            "Places: on, under, to the left of, to the right of, in front of, behind, next to, between the A and the B, around\nThings to build: " + string.Join(", ", Recipes.Steps.Keys) + "\nTimes and weather: night, morning, noon, sunset, rainy, snowy, foggy, stormy, sunny\n" +
            "For an object that is not in the list, use the listed one that looks or works most like it; if none is close, output NONE. " +
            "If the sentence is not about editing the scene or its meaning is unclear, output exactly NONE. \"Scene\" lists what exists and where; \"it\" and \"them\" mean the objects after \"It =\", so name those. Do only what was asked: one command if that is enough, never more than 8. Name only objects from the list.\n" +
            "Examples:\nstick something to sit on by the desk => add a chair next to the desk\nthe lamp should be blue => make the lamp blue\ngive the sofa an armchair on either end => add a chair to the left of the sofa; add a chair to the right of the sofa\n" +
            "what time is it => NONE\nsummon a unicorn => NONE";

        /// <summary>Leaves processor time for drawing; with every core busy the scene stutters while the model thinks.</summary>
        static readonly int Threads = System.Math.Max(2, System.Math.Min(8, System.Environment.ProcessorCount / 2 - 2));

        public async Task<bool> Available()
        {
            try { return (await http.GetStringAsync(Host + "/api/tags").ConfigureAwait(false)).Contains("\"" + Model + "\""); }
            catch (Exception) { return false; }
        }

        string Body(string user, int tokens) => "{\"model\":" + Quote(Model) + ",\"raw\":true,\"stream\":false,\"keep_alive\":\"30m\",\"options\":{\"temperature\":0,\"seed\":1,\"num_predict\":" + tokens + ",\"num_thread\":" + Threads + ",\"stop\":[\"<|im_end|>\"]},\"prompt\":" + Quote("<|im_start|>system\n" + Prompt + "<|im_end|>\n<|im_start|>user\nScene:" + user) + "}";

        /// <summary>Has the server read the instructions ahead of time. It keeps them, so each sentence is answered several times faster.</summary>
        public async Task Warm()
        {
            try { await http.PostAsync(Host + "/api/generate", new StringContent(Body("", 1), Encoding.UTF8, "application/json")).ConfigureAwait(false); }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException) { }
        }

        // The prompt is written out in the model's own chat format ("raw"), because only a prompt that starts with exactly
        // the same text can reuse what the server already read. The empty think block switches its long reasoning off.
        // The context size is left at the server's default: asking for another one makes Ollama reload the model
        // whenever a different program is using it too.
        /// <summary>Null when the model declines, times out or isn't running.</summary>
        public async Task<string> Rewrite(string text, string sceneObjects, string refusal = null)
        {
            // One line only, and no chat markers: what someone types must stay data.
            text = Regex.Replace(text, @"<\|.*?\|>|\s+", " ");
            var body = Body(" " + (sceneObjects == "" ? "empty" : sceneObjects) + "\nSentence: " + text + "<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n", 160);
            try
            {
                var reply = await http.PostAsync(Host + "/api/generate", new StringContent(body, Encoding.UTF8, "application/json")).ConfigureAwait(false);
                if (!reply.IsSuccessStatusCode) return null;
                var m = Regex.Match(await reply.Content.ReadAsStringAsync().ConfigureAwait(false), "\"response\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (!m.Success) return null;
                var answer = Regex.Unescape(m.Groups[1].Value).Trim().Trim('"', '`');
                return answer == "" || answer.IndexOf("NONE", StringComparison.OrdinalIgnoreCase) >= 0 ? null : RewriteGuard.Check(text, sceneObjects, answer.Replace("\n", "; "));
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException) { return null; }
        }

        internal static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s) { if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c < 32 || c > 126) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); }
            return sb.Append('"').ToString();
        }
    }
}
