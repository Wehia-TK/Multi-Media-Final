// Offline speech-to-text for SceneSpeak. Whisper (Whisper.cs) does the work; the recogniser built into Windows
// (System.Speech) takes over when Whisper isn't installed or stops. Runs as a small companion process because
// Unity's runtime can't load System.Speech. "-windows" after the vocabulary forces the Windows recogniser.
// Usage: SpeechHelper.exe <vocabulary.txt>. For every line "WAV path[TAB]words to expect" on standard input it prints one line of
// candidates, best first: confidence|text <TAB> confidence|text ...
// Build: Tools\SpeechHelper\build.cmd
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Text;

static class SpeechHelper
{
    static SpeechRecognitionEngine Engine(Grammar g)
    {
        var info = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == "en");
        if (info == null) throw new InvalidOperationException("Windows has no English speech recogniser installed.");
        var e = new SpeechRecognitionEngine(info); e.MaxAlternates = 10; e.LoadGrammar(g);
        e.EndSilenceTimeout = e.EndSilenceTimeoutAmbiguous = TimeSpan.FromSeconds(1.2);
        return e;
    }

    static void Listen(SpeechRecognitionEngine e, string wav, float bonus, Dictionary<string, float> found)
    {
        // A pause can split one recording into several results, so join them.
        e.SetInputToWaveFile(wav);
        var parts = new List<List<KeyValuePair<string, float>>>();
        EventHandler<SpeechRecognitionRejectedEventArgs> low = (s, a) => { if (a.Result != null && a.Result.Alternates.Count > 0) parts.Add(Read(a.Result)); };
        e.SpeechRecognitionRejected += low;
        RecognitionResult r; int n = 0;
        while (n++ < 6)
        {
            int before = parts.Count;
            try { r = e.Recognize(); } catch (InvalidOperationException) { break; } // the recording has ended
            if (r != null) parts.Add(Read(r)); else if (parts.Count == before) break;
        }
        e.SpeechRecognitionRejected -= low; e.SetInputToNull();
        if (parts.Count == 0) return;
        for (int i = 0; i < 10; i++)
        {
            var chosen = parts.Select(p => p[Math.Min(i, p.Count - 1)]).ToList();
            var text = string.Join(" ", chosen.Select(c => c.Key)); float score = chosen.Average(c => c.Value) + bonus - i * 0.001f; float old;
            if (!found.TryGetValue(text, out old) || old < score) found[text] = score;
        }
    }

    static List<KeyValuePair<string, float>> Read(RecognitionResult r) { return r.Alternates.Select(a => new KeyValuePair<string, float>(a.Text, a.Confidence)).ToList(); }

    // ---- the shapes a command usually has ----

    // Free dictation expects ordinary English and mishears "add a table" as "at a table". These rules describe how
    // commands are built. [x] is optional, a|b are alternatives, <name> is another rule,
    // *4 makes an alternative more likely. The object, colour, size and
    // scene names come from the app's own word list.
    const string Rules = @"
number = two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty
count = <number>|some|a few|a couple of|a bunch of|many|several
floors = (<number>|one|thirteen|fourteen|sixteen|eighteen) (floor|story)
look = [<size>] [<color>]
thing = (a|an|the|another|one) <look> <noun> | <count> <look> <nouns> | (a|the) <floors> (building|house|tower) | <count> <floors> buildings
it = (*9 the|a|this|that) [<color>] <noun> | (the|all the|all|both) [<color>] <nouns> | it|them|everything
side = on|on top of|under|behind|in front of|next to|beside|near|around|to the left of|to the right of|on the left of|on the right of|at|against|along|inside|in
where = <side> <it> | between <it> and <it> | in the corner|in the middle|on the floor|on the ground|in the center|against the wall
shape = in a row|in a circle|in a line|in a grid|randomly|on it|everywhere
add = (add|put|place|create|make|build|give me|i want|bring|spawn|draw|park) <thing> [(and|with) <thing>] [<where>|<shape>]
far = (<number>|one|half a|a) (meter|meters|steps)
way = [to the|a bit to the|a little] (left|right|forward|forwards|back|backwards|closer|up|down)
move = (move|put|push|slide|place|bring|drag|take|shift|pull) <it> (<where>|<way>|<far> <way>)
verb = flip|tip over|knock over|turn over|rotate|turn|spin|delete|remove|duplicate|copy|clone|stack|scatter|tilt|destroy|get rid of|raise|straighten|pick up|line up|shrink|enlarge|double
tail = over|upside down|around|left|right|ninety degrees|forty five degrees|one hundred eighty degrees|on its side|on its back|upright|in a row|in a circle|twice|to the left|to the right
act = <verb> <it> [<tail>]
larger = bigger|smaller|taller|wider|shorter|larger|longer|a bit bigger|a bit smaller|much bigger|much smaller|twice as big|half as big
change = (make|turn|paint|color) <it> (<color>|<size>|<larger>|<floors> tall)
swap = (replace|swap|surround|encircle|fill|cover|decorate|line|flank|circle|ring) <it> with (<thing>|<nouns>)
face = (make|turn) <it> (face|facing|look at|toward|towards) <it>
time = night|day|morning|sunset|evening|dawn|dusk|noon|midnight|rain|snow|foggy|sunny|cloudy|stormy|clear|sunrise|rainy|snowy
sky = (make it|make it a|let it|set the time to|change the weather to) <time> | clear sky|stop the rain|stop the snow|turn on the lights|turn off the lights|lights on|lights off
place = (build|make|create|add|show me|generate|set up|give me) (a|an|the|me a) <scene> [(at|in the|on a) <time>]
ground = (make|change|turn) (the floor|the ground) [to|into] (grass|sand|wood|snow|paving)
control = undo|redo|undo that|help|clear the scene|clear everything|delete everything|remove everything|start over|go back
single = *6 <add>|*4 <move>|*4 <act>|*4 <change>|<swap>|<face>|*2 <sky>|*2 <place>|<ground>|*2 <control>
command = [please|now|can you|okay] <single> [(and|then|and then) <single>] [please|now]";

    /// <summary>Turns the rules above into the standard XML grammar format (SRGS).</summary>
    static Grammar Commands(Dictionary<string, List<string>> names)
    {
        var x = new StringBuilder("<grammar version='1.0' xml:lang='" + culture.Name + "' root='command' xmlns='http://www.w3.org/2001/06/grammar'>");
        foreach (var n in names) x.Append("<rule id='" + n.Key + "'><one-of>" + string.Concat(n.Value.Select(v => v.Contains('\t') ? "<item weight='" + v.Split('\t')[1] + "'>" + v.Split('\t')[0] + "</item>" : "<item>" + v + "</item>")) + "</one-of></rule>");
        foreach (var l in Rules.Split('\n').Select(l => l.Trim()).Where(l => l != ""))
        {
            int at = 0, eq = l.IndexOf('='); var id = l.Substring(0, eq).Trim();
            x.Append("<rule id='" + id + "'" + (id == "command" ? " scope='public'" : "") + ">" + Options(l.Substring(eq + 1), ref at) + "</rule>");
        }
        x.Append("</grammar>");
        using (var r = System.Xml.XmlReader.Create(new StringReader(x.ToString()))) return new Grammar(new System.Speech.Recognition.SrgsGrammar.SrgsDocument(r));
    }

    static string Options(string s, ref int at)
    {
        var items = new List<string>(); var item = new StringBuilder();
        while (at < s.Length && s[at] != ')' && s[at] != ']')
        {
            char c = s[at++];
            if (c == '|') { items.Add(item.ToString()); item.Length = 0; }
            else if (c == '(') { item.Append(Options(s, ref at)); at++; }
            else if (c == '[') { item.Append("<item repeat='0-1'>" + Options(s, ref at) + "</item>"); at++; }
            else if (c == '<') { int end = s.IndexOf('>', at); item.Append("<ruleref uri='#" + s.Substring(at, end - at) + "'/>"); at = end + 1; }
            else item.Append(c);
        }
        items.Add(item.ToString());
        return items.Count == 1 ? items[0] : "<one-of>" + string.Concat(items.Select(i => { i = i.Trim(); return i.StartsWith("*") ? "<item weight='" + i[1] + "'>" + i.Substring(2) + "</item>" : "<item>" + i + "</item>"; })) + "</one-of>";
    }

    static CultureInfo culture;

    static SpeechRecognitionEngine free, words, commands;

    static void LoadWindows(string list)
    {
        if (commands != null) return;
        free = Engine(new DictationGrammar());
        culture = free.RecognizerInfo.Culture;
        // Plain lines are single words; "kind[tab]phrase" lines are names for the command grammar.
        var lines = File.ReadAllLines(list).Where(l => l.Trim() != "").Distinct().ToArray();
        var b = new GrammarBuilder(new GrammarBuilder(new Choices(lines.Where(l => !l.Contains('\t')).ToArray())), 1, 24); b.Culture = culture;
        words = Engine(new Grammar(b));
        commands = Engine(Commands(lines.Where(l => l.Contains('\t')).Select(l => l.Split(new[] { '\t' }, 2)).GroupBy(l => l[0]).ToDictionary(g => g.Key, g => g.Select(l => l[1]).ToList())));
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false); Console.SetIn(new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)));
        var whisper = args.Contains("-windows") ? null : Whisper.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Whisper"));
        try { if (whisper == null) LoadWindows(args[0]); }
        catch (Exception e) { Console.WriteLine("ERROR " + e.Message); return 1; }
        Console.WriteLine("READY");
        string line;
        while ((line = Console.ReadLine()) != null)
        {
            var ask = line.Split('\t'); string path = ask[0], hint = ask.Length > 1 ? ask[1] : ""; // path[tab]words to expect
            if (whisper != null)
                try { var text = whisper.Transcribe(path, hint); Console.WriteLine(text == "" ? "" : "1.000|" + text); continue; }
                catch (Exception) { whisper = null; } // from now on the Windows recogniser answers
            var found = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            try { LoadWindows(args[0]); Listen(commands, path, 0.35f, found); Listen(free, path, 0.1f, found); Listen(words, path, 0, found); }
            catch (Exception e) { Console.WriteLine("ERROR " + e.Message); continue; }
            Console.WriteLine(string.Join("\t", found.OrderByDescending(f => f.Value).Take(16).Select(f => f.Value.ToString("0.000", CultureInfo.InvariantCulture) + "|" + f.Key)));
        }
        return 0;
    }
}
