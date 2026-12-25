using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SceneSpeak.Core;

/// <summary>
/// Measures a set of phrasings written by write_sentences.py (report, section 5.2).
/// Usage: dotnet run -- set_b.json result.csv [model]
/// </summary>
static class Program
{
    // Each goal: the held-out sentence whose starting scene and outcome check it shares, and a plain command that must pass that check.
    static readonly (string goal, int like, string plain)[] Goals =
    {
        ("surround", 1, "surround the table with chairs"), ("flip", 5, "flip the table"), ("tip", 9, "knock over the lamp"),
        ("addplant", 13, "add a plant next to the sofa"), ("color", 17, "make the sofa red"), ("bigger", 21, "make the lamp bigger"),
        ("smaller", 25, "make the sofa smaller"), ("delete", 29, "delete the chair"), ("moveleft", 33, "move the sofa to the left"),
        ("swap", 37, "swap the table and the sofa"), ("stack", 41, "stack three cubes"), ("replace", 45, "replace the lamp with a vase"),
        ("corner", 49, "add a plant in the corner"), ("clear", 53, "clear the scene"), ("face", 57, "make the chair face the sofa"),
        ("book", 61, "add a book on the table"), ("dup", 64, "duplicate the chair"), ("livingroom", 68, "build a living room")
    };

    static BenchCase Case(string goal, string sentence)
    {
        var like = Benchmark.HeldOut()[Goals.First(g => g.goal == goal).like - 1];
        return new BenchCase { Category = "New", Setup = like.Setup, Command = sentence, Check = like.Check };
    }

    static string Cell(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    static int Main(string[] args)
    {
        foreach (var g in Goals)
            if (!Benchmark.Run(Case(g.goal, g.plain)).Passed) { Console.WriteLine($"The check for \"{g.goal}\" rejects a correct command."); return 1; }
        if (args.Length < 2) { Console.WriteLine("The checks are valid. Usage: dotnet run -- set_b.json result.csv [model]"); return 0; }

        var sentences = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(args[0]));
        var cases = sentences.SelectMany(p => p.Value.Select(s => (goal: p.Key, test: Case(p.Key, s)))).ToList();
        var model = args.Length > 2 && args[2] == "model" ? new LlmRewriter() : null;
        model?.Warm().GetAwaiter().GetResult();

        var lines = new List<string> { "goal,sentence,rules_correct,rules_result,with_model_correct,model_ms,model_rewrite,with_model_result" };
        int rules = 0, assisted = 0, wrong = 0; var times = new List<double>();
        foreach (var (goal, test) in cases)
        {
            var plain = Benchmark.Run(test); if (plain.Passed) rules++;
            var with = model == null ? null : Benchmark.RunWithModel(test, model);
            if (with != null) { if (with.Passed) assisted++; else if (with.Detail.StartsWith("OK")) wrong++; if (with.LlmMs > 0) times.Add(with.LlmMs); }
            lines.Add($"{goal},{Cell(test.Command)},{plain.Passed},{Cell(plain.Detail)},{with?.Passed},{with?.LlmMs:0},{Cell(with?.Rewrite)},{Cell(with?.Detail)}");
        }
        File.WriteAllLines(args[1], lines);
        Console.WriteLine($"Rules only: {rules}/{cases.Count}");
        if (model != null) Console.WriteLine($"With the local model: {assisted}/{cases.Count}, wrong but accepted: {wrong}, model used {times.Count} times, mean {times.DefaultIfEmpty().Average():0} ms");
        return 0;
    }
}
