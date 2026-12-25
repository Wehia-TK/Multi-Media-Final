using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using SceneSpeak.Core;

namespace SceneSpeak.Tests
{
    /// <summary>The Claude option against a stand-in server on this computer. No key and no internet are needed, and nothing is spent.</summary>
    public class ClaudeTests
    {
        const string Key = "sk-ant-test-0000000000000000";

        /// <summary>Gives the listed replies in turn and keeps what was asked.</summary>
        sealed class Server : IDisposable
        {
            readonly HttpListener listener = new HttpListener(); public readonly List<(string Path, WebHeaderCollection Headers, string Body)> Asked = new List<(string, WebHeaderCollection, string)>();
            public readonly ClaudeRewriter Claude;

            public Server(params (int Status, string Body)[] replies)
            {
                var probe = new TcpListener(IPAddress.Loopback, 0); probe.Start(); int port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
                listener.Prefixes.Add($"http://localhost:{port}/"); listener.Start(); Claude = new ClaudeRewriter { Host = $"http://localhost:{port}", Key = Key };
                Task.Run(async () =>
                {
                    foreach (var (status, body) in replies)
                    {
                        HttpListenerContext c; try { c = await listener.GetContextAsync(); } catch (Exception) { return; }
                        using (var read = new System.IO.StreamReader(c.Request.InputStream, Encoding.UTF8)) Asked.Add((c.Request.Url.AbsolutePath, (WebHeaderCollection)c.Request.Headers, read.ReadToEnd()));
                        var bytes = Encoding.UTF8.GetBytes(body); c.Response.StatusCode = status; c.Response.ContentType = "application/json"; c.Response.OutputStream.Write(bytes, 0, bytes.Length); c.Response.Close();
                    }
                });
            }

            public string Ask(string text = "make it cosy", string scene = "") => Task.Run(() => Claude.Rewrite(text, scene)).GetAwaiter().GetResult();
            public void Dispose() => listener.Close();
        }

        static string Says(string answer, string stop = "end_turn") => "{\"id\":\"msg_1\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"claude-opus-5-6\",\"content\":[{\"type\":\"thinking\",\"thinking\":\"\",\"signature\":\"x\"},{\"type\":\"text\",\"text\":\"" + answer.Replace("\"", "\\\"") + "\"}],\"stop_reason\":\"" + stop + "\",\"stop_details\":null,\"usage\":{\"input_tokens\":100,\"cache_creation_input_tokens\":0,\"cache_read_input_tokens\":5000,\"output_tokens\":60,\"iterations\":[]}}";
        static string Fault(string type, string message) => "{\"type\":\"error\",\"error\":{\"type\":\"" + type + "\",\"message\":\"" + message + "\"}}";

        [Test]
        public void ClaudesAnswerBecomesCommandsThatRun()
        {
            using (var s = new Server((200, Says("{\"commands\":[\"add a fireplace.\",\"add an armchair in front of the fireplace\",\"\"]}"))))
            {
                var answer = s.Ask("somewhere warm to \"sit\", caf\u00e9 style", "red sofa 1"); Assert.AreEqual("add a fireplace; add an armchair in front of the fireplace", answer); Assert.IsNull(s.Claude.Problem);
                var e = new SceneEngine(); Assert.IsTrue(e.Execute(answer, true).Ok); Assert.AreEqual(2, e.State.Objects.Count);
                Assert.AreEqual(1, s.Claude.Asked); Assert.AreEqual(.0026, s.Claude.Spent, 1e-6);

                var (path, headers, body) = s.Asked[0]; Assert.AreEqual("/v1/messages", path); Assert.AreEqual(Key, headers["x-api-key"]); Assert.AreEqual("2026-10-21", headers["anthropic-version"]);
                Assert.IsFalse(body.Contains(Key)); StringAssert.Contains("\"model\":\"claude-opus-5-6\"", body); StringAssert.Contains("Scene: red sofa 1\\u000aSentence: somewhere warm to \\\"sit\\\", caf\\u00e9 style", body);
                using (var m = new System.IO.MemoryStream(Encoding.UTF8.GetBytes(body))) using (var r = System.Runtime.Serialization.Json.JsonReaderWriterFactory.CreateJsonReader(m, System.Xml.XmlDictionaryReaderQuotas.Max)) while (r.Read()) { } // throws if the request isn't valid JSON
            }
        }

        sealed class Says1 : IRewriter
        {
            readonly string answer; public int Asked; public string Refusal, Scene; public Says1(string a) { answer = a; }
            public Task<string> Rewrite(string text, string scene, string refusal = null) { Asked++; Refusal = refusal; Scene = scene; return Task.FromResult(answer); }
        }

        static BenchCase Case(string setup, string command) => new BenchCase { Category = "Test", Setup = setup, Command = command, Check = s => true };

        [TestCase("add a chair", "put a bush next to the armchair", "armchair")]
        [TestCase("add a lamp", "put the lamp down horizontally", "float")]
        [TestCase("add a gray sofa", "make the sofa lighter; make the sofa lighter; make the sofa lighter; make the sofa lighter", "lighter")]
        public void ClaudeSeesARefusalAndItsReason(string setup, string command, string reason)
        {
            var c = Case(setup, command); var m = new Says1("add a tree"); var row = Benchmark.RunWithModel(c, m, true);
            Assert.AreEqual(1, m.Asked); StringAssert.Contains(reason, m.Refusal); Assert.IsTrue(row.Passed, row.Detail);
            m = new Says1("add a tree"); Benchmark.RunWithModel(c, m); Assert.AreEqual(0, m.Asked); // the local model isn't asked
            row = Benchmark.RunWithModel(c, new Says1(null), true); Assert.IsFalse(row.Passed); StringAssert.Contains(reason, row.Detail);
            row = Benchmark.RunWithModel(c, new Says1("delete the violin"), true); StringAssert.Contains(reason, row.Detail); // a useless answer doesn't replace the reason
        }

        [TestCase("add two chairs", "delete the chair")]
        [TestCase("add a table", "add 5000 chairs")]
        [TestCase("add a table", "put 40 cubes on the table")]
        [TestCase("", "undo")]
        [TestCase("add a table", "add a chair")]
        public void WhatOnlyTheUserCanSettleIsNotAsked(string setup, string command)
        {
            var m = new Says1("add a tree"); Benchmark.RunWithModel(Case(setup, command), m, true); Assert.AreEqual(0, m.Asked);
        }

        [Test]
        public void AHalfUnderstoodSentenceIsReplacedOrKept()
        {
            var e = new SceneEngine(); e.Execute("add a table"); var first = e.Execute("add a chair"); first.Notes.Add("Ignored \"x\"."); Assert.IsTrue(first.Partly);
            Assert.AreSame(first, Benchmark.Retry(e, first, "delete the violin", true)); Assert.AreEqual(2, e.State.Objects.Count);
            Assert.IsTrue(Benchmark.Retry(e, first, "add a tree", true).Ok); Assert.AreEqual("tree", e.State.Objects[1].Type); Assert.AreEqual(2, e.State.Objects.Count);
        }

        [Test]
        public void TheReasonForARefusalIsSentAlong()
        {
            using (var s = new Server((200, Says("{\"commands\":[]}")), (200, Says("{\"commands\":[]}"))))
            {
                Task.Run(() => s.Claude.Rewrite("sit", "red chair 1", "There is no armchair.")).GetAwaiter().GetResult(); s.Ask("sit");
                StringAssert.Contains("Sentence: sit\\u000aRefused: There is no armchair.\"", s.Asked[0].Body); StringAssert.Contains("Sentence: sit\"", s.Asked[1].Body);
            }
        }

        [Test]
        public void ClaudeCanSayItDoesNotKnow()
        {
            using (var s = new Server((200, Says("{\"commands\":[]}")))) { Assert.IsNull(s.Ask("what time is it")); Assert.IsNull(s.Claude.Problem); }
        }

        [TestCase(401, "authentication_error", "invalid x-api-key", "doesn't accept")]
        [TestCase(400, "invalid_request_error", "Your credit balance is too low to access the Anthropic API.", "no credit")]
        [TestCase(402, "billing_error", "Payment problem", "no credit")]
        [TestCase(404, "not_found_error", "model: claude-opus-5-6", "can't use")]
        [TestCase(403, "permission_error", "Not allowed here", "Not allowed here")]
        public void AFailureIsExplainedInWords(int status, string type, string message, string expected)
        {
            using (var s = new Server((status, Fault(type, message)))) { Assert.IsNull(s.Ask()); StringAssert.Contains(expected, s.Claude.Problem); Assert.IsFalse(s.Claude.Problem.Contains(Key)); Assert.AreEqual(1, s.Asked.Count); }
        }

        [Test]
        public void ABusyServerIsAskedOnceMore()
        {
            using (var s = new Server((529, Fault("overloaded_error", "Overloaded")), (200, Says("{\"commands\":[\"add a car\"]}")))) { Assert.AreEqual("add a car", s.Ask()); Assert.IsNull(s.Claude.Problem); }
            using (var s = new Server((429, Fault("rate_limit_error", "Slow down")), (429, Fault("rate_limit_error", "Slow down")), (200, Says("{\"commands\":[\"add a car\"]}")))) { Assert.IsNull(s.Ask()); Assert.AreEqual(2, s.Asked.Count); StringAssert.Contains("too often", s.Claude.Problem); }
        }

        [Test]
        public void HalfAnAnswerIsNeverUsed()
        {
            using (var s = new Server((200, Says("{\"commands\":[\"delete everything\"]}", "max_tokens")))) { Assert.IsNull(s.Ask()); Assert.IsNotNull(s.Claude.Problem); }
            using (var s = new Server((200, Says("", "refusal")))) { Assert.IsNull(s.Ask()); StringAssert.Contains("declined", s.Claude.Problem); }
            using (var s = new Server((200, Says("{\"comm", "schema_enforcement_failed")), (200, Says("{\"commands\":[\"add a car\"]}")))) Assert.AreEqual("add a car", s.Ask());
            foreach (var junk in new[] { "", "<html>proxy login</html>", "[]", "null", Says("not json"), Says("{}") }) using (var s = new Server((200, junk))) { Assert.IsNull(s.Ask(), junk); Assert.IsNotNull(s.Claude.Problem, junk); }
        }

        [Test]
        public void WithoutAUsableKeyNothingIsSent()
        {
            foreach (var bad in new[] { null, "", "sk-ant-short", "sk-ant-0000000000000000\r\nx-other: 1", "sk-ant-0000 0000 0000 0000 0000" }) using (var s = new Server((200, Says("{\"commands\":[]}")))) { s.Claude.Key = bad; Assert.IsNull(s.Ask()); Assert.AreEqual(0, s.Asked.Count); StringAssert.Contains("needs an API key", s.Claude.Problem); }
            using (var s = new Server()) { s.Dispose(); Assert.IsNull(s.Ask()); StringAssert.Contains("can't be reached", s.Claude.Problem); }
        }

        [Test]
        public void AKeyIsCheckedWithoutSpendingAnything()
        {
            using (var s = new Server((200, "{\"type\":\"model\",\"id\":\"claude-opus-5-6\"}"), (401, Fault("authentication_error", "invalid x-api-key"))))
            {
                Assert.IsNull(Task.Run(() => s.Claude.Check()).GetAwaiter().GetResult()); Assert.AreEqual("/v1/models/claude-opus-5-6", s.Asked[0].Path); Assert.AreEqual("", s.Asked[0].Body);
                StringAssert.Contains("doesn't accept", Task.Run(() => s.Claude.Check()).GetAwaiter().GetResult());
            }
        }

        [Test]
        public void ClaudeIsToldEverythingInTheGuide()
        {
            foreach (var k in Guide.Keywords) foreach (var x in k.Examples) StringAssert.Contains(x, ClaudeRewriter.Prompt);
            foreach (var t in Catalog.Types.Keys) StringAssert.Contains(t, ClaudeRewriter.Prompt);
        }

        /// <summary>docs/GUIDE.md is the same text the program would write now. The file isn't there when the tests run outside the project.</summary>
        [Test]
        public void TheGuideDocumentIsUpToDate()
        {
            var file = System.IO.Path.Combine(Environment.GetEnvironmentVariable("SCENESPEAK_ROOT") ?? ".", "docs", "GUIDE.md"); if (!System.IO.File.Exists(file)) Assert.Ignore("docs/GUIDE.md not found");
            Assert.AreEqual(Guide.Markdown().Replace("\r", "").Trim(), System.IO.File.ReadAllText(file).Replace("\r", "").Trim());
        }
    }
}
