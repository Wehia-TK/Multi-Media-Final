using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SceneSpeak.Core
{
    /// <summary>Rewords a sentence into the app's own command language. The result is parsed and checked like anything typed.</summary>
    public interface IRewriter
    {
        /// <summary>Null when there is no useful answer.</summary>
        /// <param name="refusal">What the app answered, when it understood the words but couldn't do it.</param>
        Task<string> Rewrite(string text, string sceneObjects, string refusal = null);
    }

    /// <summary>
    /// The same job done by Claude over the internet, with the user's own key. It uses plain HTTPS requests because
    /// Anthropic's C# library is a NuGet package, which a Unity project can't reference directly.
    /// </summary>
    public sealed class ClaudeRewriter : IRewriter
    {
        public const string Model = "claude-opus-5-6";
        const int MaxCommands = 30;
        static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };

        public string Host = "https://api.anthropic.com";
        /// <summary>Only ever sent to Host, in a header. Never shown, logged or put in an error message.</summary>
        public string Key;
        /// <summary>Why the last request got no answer, in words for the user. Null when it was answered.</summary>
        public string Problem { get; private set; }
        /// <summary>Sentences answered since the app started, and what they cost in dollars at the model's list price.</summary>
        public int Asked { get; private set; }
        public double Spent { get; private set; }

        [DataContract] public sealed class Reply { [DataMember] public Block[] content; [DataMember] public string stop_reason; [DataMember] public Fault error; [DataMember] public Usage usage; }
        [DataContract] public sealed class Block { [DataMember] public string type; [DataMember] public string text; }
        [DataContract] public sealed class Fault { [DataMember] public string type; [DataMember] public string message; }
        [DataContract] public sealed class Usage { [DataMember] public double input_tokens, output_tokens, cache_creation_input_tokens, cache_read_input_tokens; }
        [DataContract] public sealed class Answer { [DataMember] public string[] commands; }

        static string prompt;
        /// <summary>Everything the parser understands, written from the same tables as the guide. It never changes while the app runs, so Anthropic can cache it.</summary>
        public static string Prompt { get { return prompt = prompt ?? Write(); } }

        static string Write()
        {
            var sb = new StringBuilder();
            sb.Append("You turn what a person says into commands for a 3D scene editor. The editor reads short English sentences by keyword; everything it understands is below. ")
              .Append("Answer with the commands that do what the person asked, in order, each one a short sentence that uses only these forms and names.\n\n")
              .Append("- Use only objects, colours and scenes from the lists. For something that is missing, use the listed one that looks or works most like it. If nothing is close, leave it out.\n")
              .Append("- \"Scene\" says what exists and where. Call those objects by the names given there. \"It\", \"them\" and \"that\" mean the objects after \"It =\", so name them.\n")
              .Append("- One command that covers the whole wish is better than many small ones: \"add trees along both sides of the road\", not ten single trees.\n")
              .Append("- Do what was asked and nothing extra. If the person describes a place or a mood instead of giving instructions, build it with up to 20 commands.\n")
              .Append("- Keep to the period and style of the scene. A medieval village gets dirt roads, wells, torches or campfires and knights, never asphalt streets, street lights or cars, unless the person asks for them.\n")
              .Append("- \"Make the army 100 soldiers\" or \"I want 100 trees\" is the total: subtract what is there. \"Leave only one church\" deletes the other churches by name and nothing else. Never delete a kind of object the person didn't mention.\n")
              .Append("- The sentence may come from speech recognition, so allow for misheard words.\n")
              .Append("- If it isn't about the scene, or its meaning can't be told, answer with an empty list.\n")
              .Append("- \"Refused\" is given when the editor read the sentence but wouldn't do it, and says why. If it misread the sentence, or the person used another word for something that is in the scene, answer with the right commands. If the reason is right, answer with an empty list: never pick a different object, a smaller number or another place, and never add a missing thing, just to have something that works.\n\nForms, with examples:\n");
            foreach (var k in Guide.Keywords) sb.Append(k.Title).Append(": ").Append(k.What).Append(" e.g. ").Append(string.Join(" / ", k.Examples)).Append('\n');
            sb.Append("\nObjects: ").Append(string.Join(", ", Catalog.Types.Keys)).Append("\nColours: ").Append(string.Join(", ", Catalog.Colors.Keys)).Append("\nScenes: ").Append(string.Join(", ", Recipes.Steps.Keys));
            return sb.ToString();
        }

        static string Body(string text, string scene, string refusal) =>
            "{\"model\":\"" + Model + "\",\"max_tokens\":4000,\"fallbacks\":\"default\",\"output_config\":{\"effort\":\"low\",\"format\":{\"type\":\"json_schema\",\"schema\":" +
            "{\"type\":\"object\",\"properties\":{\"commands\":{\"type\":\"array\",\"items\":{\"type\":\"string\"}}},\"required\":[\"commands\"],\"additionalProperties\":false}}}," +
            "\"system\":[{\"type\":\"text\",\"text\":" + LlmRewriter.Quote(Prompt) + ",\"cache_control\":{\"type\":\"ephemeral\"}}]," +
            "\"messages\":[{\"role\":\"user\",\"content\":" + LlmRewriter.Quote("Scene: " + (scene == "" ? "empty" : scene) + "\nSentence: " + text + (string.IsNullOrEmpty(refusal) ? "" : "\nRefused: " + refusal)) + "}]}";

        static T Read<T>(string json) where T : class
        {
            try { using (var s = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s); }
            catch (Exception e) when (e is SerializationException || e is FormatException || e is System.Xml.XmlException) { return null; }
        }

        async Task<(int Status, string Text)> Send(HttpMethod how, string path, string body)
        {
            Problem = null;
            if (!LooksRight(Key)) { Problem = "Claude needs an API key. Press \"AI assist\" to enter one."; return (0, null); }
            var m = new HttpRequestMessage(how, Host + path);
            m.Headers.TryAddWithoutValidation("x-api-key", Key); m.Headers.TryAddWithoutValidation("anthropic-version", "2026-10-21");
            if (body != null) { m.Headers.TryAddWithoutValidation("anthropic-beta", "server-side-fallback-2026-07-01"); m.Content = new StringContent(body, Encoding.UTF8, "application/json"); }
            try
            {
                var r = await http.SendAsync(m).ConfigureAwait(false); var text = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!r.IsSuccessStatusCode) Problem = Explain((int)r.StatusCode, Read<Reply>(text)?.error?.message);
                return ((int)r.StatusCode, text);
            }
            catch (HttpRequestException) { Problem = "Claude can't be reached. Check the internet connection."; }
            catch (TaskCanceledException) { Problem = "Claude took too long to answer."; }
            return (0, null);
        }

        static string Explain(int status, string said)
        {
            if (status == 401) return "Anthropic doesn't accept this API key. Check that it was copied completely and hasn't been deleted.";
            if (status == 404) return "This API key's account can't use " + Model + ".";
            if (status == 402 || status == 400 && (said ?? "").IndexOf("credit", StringComparison.OrdinalIgnoreCase) >= 0) return "The Anthropic account behind this key has no credit left. It can be topped up in the Claude Console under Billing.";
            if (status == 429) return "Claude is being asked too often for this account's limit. Try again in a minute.";
            if (status >= 500) return "Claude is busy or has a fault at the moment. Try again shortly.";
            return "Claude refused the request" + (string.IsNullOrEmpty(said) ? "." : ": " + said);
        }

        /// <summary>The shape of a key, so that a header can't be broken by a stray space or line break.</summary>
        public static bool LooksRight(string key) => key != null && Regex.IsMatch(key, @"^[A-Za-z0-9_\-]{20,300}$");

        /// <summary>Asks about the model, which costs nothing, to see whether the key works. Null when it does, otherwise what is wrong.</summary>
        public async Task<string> Check() { await Send(HttpMethod.Get, "/v1/models/" + Model, null).ConfigureAwait(false); return Problem; }

        public async Task<string> Rewrite(string text, string sceneObjects, string refusal = null)
        {
            text = Regex.Replace(text ?? "", @"\s+", " "); var body = Body(text, sceneObjects ?? "", refusal);
            for (int attempt = 0; ; attempt++)
            {
                var (status, json) = await Send(HttpMethod.Post, "/v1/messages", body).ConfigureAwait(false); bool again = attempt == 0;
                if (status == 429 || status >= 500) { if (again) { await Task.Delay(1200).ConfigureAwait(false); continue; } return null; }
                if (status != 200) return null;
                var r = Read<Reply>(json); if (r == null) { Problem = "Claude's answer couldn't be read."; return null; }
                if (r.usage is Usage u) { Asked++; Spent += (u.input_tokens * 4 + u.cache_creation_input_tokens * 5 + u.cache_read_input_tokens * .2 + u.output_tokens * 20) / 1e6; }
                if (r.stop_reason == "refusal") { Problem = "Claude declined to answer that one."; return null; }
                // Only a finished answer is used: a cut-off or malformed list could do half of what was asked.
                if (r.stop_reason != "end_turn") { if (again && r.stop_reason == "schema_enforcement_failed") continue; Problem = "Claude's answer was incomplete."; return null; }
                var a = Read<Answer>(string.Concat((r.content ?? new Block[0]).Where(b => b?.type == "text").Select(b => b.text)));
                if (a?.commands == null) { Problem = "Claude's answer couldn't be read."; return null; }
                var list = a.commands.Select(c => Regex.Replace(c ?? "", @"[\s;]+", " ").Trim(' ', '.')).Where(c => c != "").Take(MaxCommands).ToList();
                return list.Count == 0 ? null : RewriteGuard.Check(text, sceneObjects, string.Join("; ", list));
            }
        }
    }
}
