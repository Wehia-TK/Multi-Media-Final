using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SceneSpeak.App
{
    /// <summary>Connects input, engine, view and interface.</summary>
    public sealed class AppController : MonoBehaviour
    {
        public SceneView View; public OrbitCamera Orbit; public VoiceInput Voice; public UIDocument Document; public StyleSheet Style; public Atmosphere Air;

        public SceneEngine Engine { get; private set; }
        readonly LlmRewriter llm = new LlmRewriter(); readonly ClaudeRewriter claude = new ClaudeRewriter(); AiPanel assist;
        readonly Dictionary<int, Label> labels = new Dictionary<int, Label>();
        readonly List<string> past = new List<string>(); int recall;
        VisualElement root, labelLayer, welcome; ScrollView log; TextField input; Button mic, ai, names, quality; Label count; VisualElement meter; string hint = "surround the table with chairs";
        GuidePanel guide; Walker walker; Label toast, howTo; VisualElement overlay, dot; bool typing; float typingSince, toastUntil, howToUntil;
        bool showNames, busy; public bool Busy => busy;
        VisualElement hand; Label handName; int chosen; bool pressed, holding, lifting; Vector2 pressedAt; Vector3 grip; float gripHeight, turned, lifted;

        static readonly string[] Examples = { "build a city at night", "add a table with a lamp on it and surround it with chairs", "add a building next to a road with a walkway up to it and streetlights on each side of the walkway", "make a campsite on a foggy morning" };

        void Start()
        {
            Engine = new SceneEngine { Store = new FileStore() };
            Air.Setup(); View.Preload();
            ScreenEffects.Quality = PlayerPrefs.GetInt("quality", SystemInfo.graphicsDeviceVendorID == 0x8086 ? 1 : 2);
            // Run typical commands once on a throwaway scene, so the first real one isn't slowed by one-time compilation.
            var warmUp = new SceneEngine();
            foreach (var x in Examples) warmUp.Execute(x);
            warmUp.Execute("move the table 1 meter left"); warmUp.Execute("delete the sofa");
            BuildUi();
            Voice.Heard += list => { var t = Engine.BestOf(list); input.value = t; Submit(t, true); };
            Voice.Hint = () => SpeechFix.Hint(Engine.State); // what is in the scene is what people talk about
            Voice.Failed += m => Say(m, "error");
            Voice.Changed += p =>
            {
                mic.EnableInClassList("on", p == VoiceInput.Phase.Waiting || p == VoiceInput.Phase.Hearing); mic.text = p == VoiceInput.Phase.Idle ? "Speak" : p == VoiceInput.Phase.Thinking ? "Wait" : "Stop";
                if (p != VoiceInput.Phase.Idle) input.value = "";
                input.textEdition.placeholder = p == VoiceInput.Phase.Waiting ? "Listening. Say a command." : p == VoiceInput.Phase.Hearing ? "I can hear you..." : p == VoiceInput.Phase.Thinking ? "Working out what you said..." : hint;
            };
            var args = Environment.GetCommandLineArgs();
            _ = assist.Restore(args.Contains("-demo") || args.Contains("-benchmark"));
            gameObject.AddComponent<SteadyFrameRate>(); int demo = Array.IndexOf(args, "-demo");
            if (demo >= 0 && demo + 1 < args.Length) StartCoroutine(PlayScript(args[demo + 1]));
            if (args.Contains("-benchmark")) StartCoroutine(RunBenchmark(true, args.Contains("-model")));
        }

        // ---- interface ----

        Button Make(string text, string cls, Action click, string tip = null)
        {
            var b = new Button(click) { text = text, tooltip = tip, focusable = false }; b.AddToClassList(cls); return b;
        }

        static VisualElement Box(string cls, params VisualElement[] children)
        {
            var e = new VisualElement(); e.AddToClassList(cls); foreach (var c in children) e.Add(c); return e;
        }

        static Label Text(string t, string cls) { var l = new Label(t); l.AddToClassList(cls); return l; }

        void BuildUi()
        {
            root = Document.rootVisualElement; root.styleSheets.Add(Style); root.AddToClassList("root");
            root.pickingMode = PickingMode.Ignore;
            labelLayer = new VisualElement { pickingMode = PickingMode.Ignore }; labelLayer.AddToClassList("layer"); root.Add(labelLayer);

            count = Text("Empty scene", "count");
            names = Make("Names", "tool", () => { showNames = !showNames; names.EnableInClassList("active", showNames); }); names.EnableInClassList("active", showNames);
            ai = Make("AI assist: off", "tool", () => { assist.Open = !assist.Open; if (assist.Open) guide.Open = false; });
            quality = Make("", "tool", () => { ScreenEffects.Quality = (ScreenEffects.Quality + 1) % 3; PlayerPrefs.SetInt("quality", ScreenEffects.Quality); ShowQuality(); Air.Show(Engine.State); }, "How much work the graphics card does"); ShowQuality();
            log = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.Hidden }; log.AddToClassList("log");
            var side = Box("side",
                Box("head", Text("SceneSpeak", "title"), count),
                Box("tools", Make("Undo", "tool", () => Submit("undo")), Make("Redo", "tool", () => Submit("redo")), Make("Clear", "tool", () => Submit("clear the scene")), Make("Guide", "tool", () => { guide.Open = !guide.Open; if (guide.Open) assist.Open = false; })),
                Box("tools", Make("Day", "tool", () => Submit("make it day")), Make("Sunset", "tool", () => Submit("make it sunset")), Make("Night", "tool", () => Submit("make it night")), Make("Rain", "tool", () => Submit("make it rain")), Make("Snow", "tool", () => Submit("make it snow")), Make("Clear sky", "tool", () => Submit("clear sky"))),
                log,
                Box("tools", names, ai, quality),
                Box("tools", Make("Walk inside", "tool", () => StartWalk(0)), Make("Recentre", "tool", () => FrameScene(true)), Make("Benchmark", "tool", () => { if (!busy) StartCoroutine(RunBenchmark(false, assist.Mode == Assist.Local)); })));
            root.Add(side);

            welcome = Box("welcome", Text("Describe a scene", "hero"), Text("Type a command or press Speak. Try one of these:", "sub"));
            foreach (var x in Examples) { var t = x; welcome.Add(Make(x, "chip", () => Submit(t))); }
            welcome.Add(Text("Drag anything with the mouse to move it. The wheel turns it while you hold it, Shift and dragging up or down changes its height.", "sub"));
            welcome.Add(Text("Everything you can say is in the guide (F2). When the scene is ready, press \"Walk inside\".", "sub"));
            root.Add(welcome);

            input = new TextField { maxLength = 600 }; input.AddToClassList("input"); input.textEdition.placeholder = hint;
            input.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            mic = Make("Speak", "mic", () => Voice.Toggle(), "F1");
            meter = new VisualElement { pickingMode = PickingMode.Ignore }; meter.AddToClassList("meter"); mic.Add(meter);
            handName = Text("", "handname"); Button Tool(string t, string tip, Action click) => Make(t, "tool", () => { if (!busy && Chosen != null) click(); }, tip);
            hand = Box("hand", handName, Tool("Turn left", "15 degrees; the wheel does it while you drag", () => ByHand(Engine.Turn(chosen, -15))), Tool("Turn right", "15 degrees", () => ByHand(Engine.Turn(chosen, 15))), Tool("Higher", "Out of the ground, or another floor", () => ByHand(Engine.Lift(chosen, Chosen.Sunk > 0 ? 1 : ObjectType.FloorHeight))), Tool("Lower", "One metre into the ground", () => ByHand(Engine.Lift(chosen, -1))),
                Tool("Bigger", "", () => Submit("make " + Chosen.Name + " bigger")), Tool("Smaller", "", () => Submit("make " + Chosen.Name + " smaller")), Tool("Copy", "", () => Submit("duplicate " + Chosen.Name)), Tool("Delete", "", () => Submit("delete " + Chosen.Name)));
            hand.style.display = DisplayStyle.None; root.Add(hand);
            root.Add(Box("bar", mic, input, Make("Run", "run", () => Submit(input.value))));
            guide = new GuidePanel(x => { input.value = x; input.Focus(); input.schedule.Execute(() => input.cursorIndex = input.selectIndex = x.Length).StartingIn(30); }, () => { guide.Open = false; input.Focus(); }); root.Add(guide);

            assist = new AiPanel(llm, claude, ShowAssist, () => { assist.Open = false; input.Focus(); }, () => { if (!busy) StartCoroutine(MeasureClaude()); }); root.Add(assist);

            // Shown only while walking.
            toast = Text("", "said"); howTo = Text("W A S D to walk, mouse to look, Shift to run, Space to jump. Click something to call it \"it\".\nEnter to type a command, F1 to speak, Esc to go back.", "hint"); overlay = Box("toast", toast, howTo); dot = Box("dot");
            foreach (var e in new[] { overlay, dot, toast, howTo }) { e.pickingMode = PickingMode.Ignore; } overlay.style.display = dot.style.display = DisplayStyle.None; root.Add(overlay); root.Add(dot);
            walker = Orbit.gameObject.AddComponent<Walker>();
            // While walking, W A S D are for the feet. Without this the interface takes "W" as "go to the next field" and the letters after it are typed.
            void Swallow(EventBase e) { if (walker.Active && !typing) { e.StopImmediatePropagation(); root.focusController?.IgnoreEvent(e); } }
            root.RegisterCallback<NavigationMoveEvent>(Swallow, TrickleDown.TrickleDown); root.RegisterCallback<NavigationSubmitEvent>(Swallow, TrickleDown.TrickleDown); root.RegisterCallback<KeyDownEvent>(Swallow, TrickleDown.TrickleDown); root.RegisterCallback<KeyUpEvent>(Swallow, TrickleDown.TrickleDown);
            input.schedule.Execute(() => input.Focus()).StartingIn(100);
        }

        void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { if (walker.Active && input.value.Trim() == "") Type(false); else Submit(input.value); e.StopPropagation(); }
            else if (e.keyCode == KeyCode.Escape) e.StopPropagation(); // Update deals with it
            else if ((e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow) && past.Count > 0)
            {
                recall = Mathf.Clamp(recall + (e.keyCode == KeyCode.UpArrow ? -1 : 1), 0, past.Count);
                input.value = recall < past.Count ? past[recall] : ""; e.StopPropagation();
            }
        }

        void Say(string text, string cls)
        {
            if (walker != null && walker.Active && (cls == "reply" || cls == "error" || cls == "said")) { toast.text = text; toast.EnableInClassList("error", cls == "error"); toast.style.display = DisplayStyle.Flex; toastUntil = Time.unscaledTime + 3 + text.Length * .05f; }
            log.Add(Text(text, cls));
            while (log.childCount > 200) log.RemoveAt(0);
            log.schedule.Execute(() => log.scrollOffset = new Vector2(0, float.MaxValue)).StartingIn(30);
        }

        void ShowAssist() { ai.text = "AI: " + new[] { "off", "local", "Claude" }[(int)assist.Mode]; ai.EnableInClassList("active", assist.Mode != Assist.Off); }

        /// <summary>Asks the chosen AI. When Claude can't be reached, the local model stands in for it.</summary>
        async Task<string> Reword(string text, string scene, string refusal)
        {
            if (assist.Mode == Assist.Local) return await llm.Rewrite(text, scene);
            var answer = await claude.Rewrite(text, scene, refusal); if (claude.Problem == null) return answer;
            Say(claude.Problem, "note"); return refusal == null && await llm.Available() ? await llm.Rewrite(text, scene) : null;
        }

        void ShowQuality() => quality.text = "Quality: " + new[] { "low", "medium", "high" }[ScreenEffects.Quality];

        // ---- commands ----

        public void Submit(string text, bool spoken = false) { if (!busy) _ = Run(text ?? "", spoken); }

        async Task Run(string text, bool spoken)
        {
            if (text.Contains("sk-ant-")) { input.value = ""; Say("That looks like an API key, so I didn't keep it. Press \"AI\" at the bottom of the panel to enter it safely.", "error"); return; }
            busy = true;
            try
            {
                if (text.Trim() != "") { past.Add(text); Say(text, spoken ? "said" : "typed"); }
                recall = past.Count; Engine.Viewer = walker.Active ? (walker.At, walker.Yaw) : ((Vec3, float)?)null;
                var before = assist.Mode == Assist.Off ? "" : Benchmark.Names(Engine.State);
                var r = Engine.Execute(text); double modelMs = 0; string readAs = null;
                // Claude is also asked when only part of a sentence was understood; that part is on screen while it thinks.
                bool useClaude = assist.Mode == Assist.Claude, partly = useClaude && r.Partly;
                if (partly) Show();
                if (assist.Mode != Assist.Off && r.WorthAsking(text, useClaude))
                {
                    var wait = Text("Thinking about that one...", "note"); log.Add(wait);
                    var clock = Stopwatch.StartNew();
                    var reworded = await Reword(text, before, r.Doubtful(text) ? r.Message : null);
                    modelMs = clock.Elapsed.TotalMilliseconds; wait.RemoveFromHierarchy();
                    readAs = reworded;
                    if (reworded != null)
                    {
                        Say("Read as: " + reworded, "note"); r = Benchmark.Retry(Engine, r, reworded, partly);
                    }
                }
                foreach (var n in r.Notes) Say(n, "note");
                Record(text, spoken, readAs, r);
                double spawn = Show();
                Say(r.Message, r.Ok ? "reply" : "error");
                if (r.Ok) Say($"{r.ParseMs + r.SolveMs + spawn + modelMs:0.0} ms: parse {r.ParseMs:0.0}, solve {r.SolveMs:0.0}, spawn {spawn:0.0}" + (modelMs > 0 ? $", model {modelMs:0}" : ""), "time");
                if (r.Ok || spoken) input.value = "";
                var step = r.Ok ? r.Commands.LastOrDefault(c => c.Op == Op.Walk) : null;
                if (step != null && step.Name == "stop") StopWalk(); else if (step != null) StartWalk(Engine.WalkTo);
                if (r.Ok && r.Commands.LastOrDefault(c => c.Op == Op.View) is Command view) Look(view.Name);
                if (walker.Active) Type(false); else if (!assist.Open && !guide.Open) input.Focus();
            }
            finally { busy = false; }
        }

        /// <summary>"zoom in", "show me the city from above", "focus on the red car".</summary>
        void Look(string name)
        {
            if (walker.Active) StopWalk();
            if (name == "in" || name == "out") { Orbit.Distance = Mathf.Clamp(Orbit.Distance * (name == "in" ? 0.65f : 1.5f), 1.5f, OrbitCamera.Most); Orbit.Hold(); return; }
            if (name == "above") { Orbit.Pitch = 80; Orbit.Yaw = 0; } else if (name != "at" && name != "all") { Orbit.Yaw = name == "front" ? 0 : name == "back" ? 180 : name == "left" ? 90 : -90; Orbit.Pitch = 14; }
            var at = Engine.LookAt.Select(Engine.State.Find).Where(o => o != null).ToList(); Frame(at.Count > 0 ? at : Engine.State.Objects, true); Orbit.Hold();
        }

        /// <summary>Appends the command and what became of it to a file on this computer, so a misunderstanding can be looked up later.</summary>
        void Record(string text, bool spoken, string readAs, CommandResult r)
        {
            if (text.Trim() == "" || scripted) return; // the history is the user's own
            string Clean(string x) => (x ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
            try
            {
                var path = System.IO.Path.Combine(Application.persistentDataPath, "history.tsv");
                if (!System.IO.File.Exists(path)) System.IO.File.WriteAllText(path, "time\tinput\ttext\tAI read it as\tworked\tanswer\tnotes\n");
                System.IO.File.AppendAllText(path, string.Join("\t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), spoken ? "voice" : "typed", Clean(text), Clean(readAs), r.Ok ? "yes" : "no", Clean(r.Message), Clean(string.Join(" | ", r.Notes))) + "\n");
            }
            catch (System.IO.IOException) { } // for example open in a spreadsheet; never worth interrupting for
        }

        double Show()
        {
            var clock = Stopwatch.StartNew();
            View.Sync(Engine.State); if (walker.Active) walker.Know(Engine.State); if (!holding && chosen != 0) Choose(Chosen == null ? 0 : chosen);
            double ms = clock.Elapsed.TotalMilliseconds;
            int n = Engine.State.Objects.Count;
            count.text = n == 0 ? "Empty scene" : n == 1 ? "1 object" : n + " objects";
            welcome.style.display = n == 0 && log.childCount == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            FrameScene(false);
            return ms;
        }

        void FrameScene(bool force)
        {
            Frame(Engine.State.Objects, force);
        }

        void Frame(List<SceneObject> list, bool force)
        {
            if (list.Count == 0) { Orbit.Release(); return; }
            var b = new Bounds(SceneView.V(list[0].Position), Vector3.zero);
            foreach (var o in list) { var x = o.Bounds; b.Encapsulate(SceneView.V(x.Min)); b.Encapsulate(SceneView.V(x.Max)); }
            Orbit.Frame(b, force);
        }

        // ---- walking inside the scene ----

        void StartWalk(int target)
        {
            if (Engine.State.Objects.Count == 0) { Say("There is nothing to walk through yet. Build something first, for example \"build a park\".", "error"); return; }
            Choose(0); walker.Enter(Engine.State, target > 0 ? Engine.State.Find(target) : null); root.AddToClassList("walking"); View.Halo = .4f; overlay.style.display = dot.style.display = DisplayStyle.Flex; toast.style.display = DisplayStyle.None; howTo.style.display = DisplayStyle.Flex; howToUntil = Time.unscaledTime + 14;
            input.textEdition.placeholder = "Press Enter to type a command"; Type(false);
        }

        void StopWalk()
        {
            walker.Leave(); View.Halo = 1; Engine.Viewer = null; root.RemoveFromClassList("walking"); overlay.style.display = dot.style.display = DisplayStyle.None; input.textEdition.placeholder = hint; typing = false; Reachable(true); input.Focus();
        }

        /// <summary>While walking, the keyboard belongs either to the feet or to the command box.</summary>
        void Type(bool on)
        {
            typing = on; typingSince = Time.unscaledTime; walker.Listening = !on; walker.Hold(!on && !scripted); Reachable(on); if (on) input.Focus(); else { input.Blur(); if (!busy) input.SetValueWithoutNotify(""); }
        }
        bool scripted;
        /// <summary>Whether the command box can take the keyboard at all.</summary>
        void Reachable(bool on) { input.focusable = on; foreach (var e in input.Query<VisualElement>().Where(x => x is TextElement || x.name == TextField.textInputUssName).ToList()) if (e.parent != null && !(e is Label)) e.focusable = on; }

        void Update()
        {
            var k = Keyboard.current; bool settled = Time.unscaledTime - typingSince > .2f;
            if (k != null && k.f2Key.wasPressedThisFrame && !walker.Active) { guide.Open = !guide.Open; if (guide.Open) assist.Open = false; else input.Focus(); }
            if (k != null && k.escapeKey.wasPressedThisFrame) { if (walker.Active && typing) { input.value = ""; Type(false); } else if (walker.Active) StopWalk(); else if (guide.Open || assist.Open) { guide.Open = assist.Open = false; input.Focus(); } }
            if (walker.Active)
            {
                if (k != null && !typing && settled && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) Type(true);
                if (Time.unscaledTime > toastUntil) toast.style.display = DisplayStyle.None; if (Time.unscaledTime > howToUntil) howTo.style.display = DisplayStyle.None;
            }
            Air.Sight = walker.Active ? 12 : Orbit.Distance;
            meter.style.width = Length.Percent(Voice.Level * 100);
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) Voice.Toggle();
            var m = Mouse.current; if (m == null || root?.panel == null) return;
            if (walker.Active && !typing)
            {
                if (m.leftButton.wasPressedThisFrame && !busy) { if (UnityEngine.Cursor.lockState == CursorLockMode.Locked) PickObject(new Ray(Camera.main.transform.position, Camera.main.transform.forward)); else if (!scripted) walker.Hold(true); }
                return;
            }
            var p = m.position.ReadValue();
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(p.x, Screen.height - p.y)));
            Handle(m, p, hit != null);
            Orbit.PointerOverUi = hit != null || holding;
        }

        /// <summary>Clicking an object makes it the one "it" refers to.</summary>
        void PickObject(Ray ray)
        {
            var best = Under(ray, out _); if (best == null) return;
            Engine.State.SetFocus(new[] { best.Id });
            Say($"\"It\" is now {best.Name}.", walker.Active ? "reply" : "note"); if (!walker.Active) input.Focus();
        }

        SceneObject Under(Ray ray, out float near)
        {
            SceneObject best = null; near = float.MaxValue;
            foreach (var o in Engine.State.Objects)
                foreach (var s in o.Solids())
                {
                    var inv = Quaternion.Inverse(Quaternion.Euler(0, s.Yaw, 0));
                    var local = new Ray(inv * (ray.origin - SceneView.V(s.Center)), inv * ray.direction);
                    if (new Bounds(Vector3.zero, SceneView.V(s.Half) * 2).IntersectRay(local, out float d) && d < near) { near = d; best = o; }
                }
            return best;
        }

        // ---- editing with the mouse ----

        SceneObject Chosen => chosen == 0 ? null : Engine.State.Find(chosen);

        /// <summary>Click to choose, drag to move, wheel to turn, Shift and drag to raise or lower.</summary>
        void Handle(Mouse m, Vector2 p, bool overUi)
        {
            var cam = Camera.main; var k = Keyboard.current; bool shift = k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
            if (m.leftButton.wasPressedThisFrame && !overUi && !busy)
            {
                var ray = cam.ScreenPointToRay(p); var o = Under(ray, out float far); if (o == null) { Choose(0); return; }
                Choose(o.Id); Engine.State.SetFocus(new[] { o.Id }); Say($"\"It\" is now {o.Name}.", "note"); input.Focus(); pressed = true; pressedAt = p; gripHeight = Mathf.Min(ray.GetPoint(far).y, 12); grip = SceneView.V(o.Position) - Ground(ray); turned = lifted = 0; return;
            }
            if (!pressed) return;
            if (busy || Chosen == null || k != null && k.escapeKey.wasPressedThisFrame) { if (holding) { if (lifting) Engine.Stretch(chosen, 0, false); else Engine.LetGo(); Redraw(); } pressed = holding = false; Air.Moving = false; return; }
            if (!holding && (p - pressedAt).magnitude > 7) { lifting = shift; if (lifting) Engine.Stretch(chosen, 0, true); else if (!Engine.Grab(chosen)) { pressed = false; return; } holding = true; Air.Moving = true; Orbit.Hold(); }
            if (holding && lifting)
            {
                float metres = (p.y - pressedAt.y) * Mathf.Max(4, Vector3.Distance(cam.transform.position, SceneView.V(Chosen.Position))) * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 2 / Screen.height;
                if (Mathf.Abs(metres - lifted) > .15f || m.leftButton.wasReleasedThisFrame) { lifted = metres; last = Engine.Stretch(chosen, metres, false); Redraw(); if (!string.IsNullOrEmpty(last.Message)) handName.text = last.Message; }
                if (m.leftButton.wasReleasedThisFrame) { pressed = holding = false; Air.Moving = false; if (!string.IsNullOrEmpty(last.Message)) ByHand(last); }
            }
            else if (holding)
            {
                float s = m.scroll.ReadValue().y; if (s != 0) turned += s > 0 ? -15 : 15;
                var to = Ground(cam.ScreenPointToRay(p)) + grip; float most = Catalog.RoomHalf - 1; bool fits = Engine.Drag(Mathf.Clamp(to.x, -most, most), Mathf.Clamp(to.z, -most, most), turned); View.Sync(Engine.State); View.Mark(Chosen, fits);
                if (m.leftButton.wasReleasedThisFrame) { var r = Engine.Release(); pressed = holding = false; Air.Moving = false; if (r.Message != "") ByHand(r); else Redraw(); }
            }
            else if (m.leftButton.wasReleasedThisFrame) pressed = false;
        }
        CommandResult last;

        /// <summary>Where the ray meets the level at which the object was gripped, so it stays under the pointer.</summary>
        Vector3 Ground(Ray ray)
        {
            float d = ray.direction.y < -.02f ? (gripHeight - ray.origin.y) / ray.direction.y : 400; var at = ray.GetPoint(Mathf.Clamp(d, 0, 900)); return new Vector3(at.x, 0, at.z);
        }

        void Choose(int id) { chosen = id; var o = Chosen; hand.style.display = o != null && !walker.Active ? DisplayStyle.Flex : DisplayStyle.None; if (o != null) handName.text = char.ToUpperInvariant(o.Name[0]) + o.Name.Substring(1); View.Mark(o, true); }

        void Redraw() { Show(); Choose(chosen); }

        void ByHand(CommandResult r)
        {
            Record("(by hand)", false, null, r); Redraw(); Say(r.Message, r.Ok ? "reply" : "error"); foreach (var n in r.Notes) Say(n, "note"); input.Focus();
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || Engine == null || root?.panel == null) return;
            var seen = new HashSet<int>();
            if (showNames)
                foreach (var o in Engine.State.Objects.Count <= 150 ? Engine.State.Objects : Engine.State.Objects.OrderBy(o => (SceneView.V(o.Position) - cam.transform.position).sqrMagnitude).Take(150).ToList())
                {
                    var world = SceneView.V(o.Position) + Vector3.up * (o.Size.Y + 0.12f);
                    if (cam.WorldToViewportPoint(world).z <= 0) continue;
                    seen.Add(o.Id);
                    if (!labels.TryGetValue(o.Id, out var l)) { l = Text("", "name"); l.pickingMode = PickingMode.Ignore; labelLayer.Add(l); labels[o.Id] = l; }
                    if (l.text != o.Name) l.text = o.Name;
                    l.EnableInClassList("focus", Engine.State.Focus.Contains(o.Id));
                    var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, cam);
                    l.style.left = at.x; l.style.top = at.y;
                }
            foreach (var id in labels.Keys.Where(k => !seen.Contains(k)).ToList()) { labels[id].RemoveFromHierarchy(); labels.Remove(id); }
        }

        /// <summary>
        /// Plays a text file of commands. Lines starting with @ control the demo: @shot file, @wait seconds,
        /// @look yaw pitch, @zoom distance, @effect shadows|ao|light on|off, @quality 0-2, @walk x z yaw pitch (or @walk in, @walk off), @go seconds (walk forward), @guide on|off, @hear file (a spoken sentence from a WAV file), @drag name x z (moves an object with the mouse's own code), @lift name metres, @choose name, @fps label (appends to fps.txt), @baseline on|off (the fixed-offset placement used for comparison), @quit.
        /// </summary>
        IEnumerator PlayScript(string file)
        {
            yield return new WaitForSeconds(1); scripted = true;
            var folder = Path.GetDirectoryName(Path.GetFullPath(file));
            foreach (var line in File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l != "" && l[0] != '#'))
            {
                var w = line.Split(' '); UnityEngine.Debug.Log("[demo] " + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + " " + line);
                if (w[0] == "@shot") { SteadyFrameRate.Full = true; yield return new WaitForSeconds(1.5f); ScreenCapture.CaptureScreenshot(Path.Combine(folder, w[1])); yield return new WaitForSeconds(0.5f); SteadyFrameRate.Full = false; }
                else if (w[0] == "@wait") yield return new WaitForSeconds(float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture));
                else if (w[0] == "@look") { Orbit.Yaw = float.Parse(w[1]); Orbit.Pitch = float.Parse(w[2]); }
                else if (w[0] == "@walk")
                {
                    if (w[1] == "off") { StopWalk(); continue; } StartWalk(0); howTo.style.display = DisplayStyle.None; howToUntil = 0;
                    if (w.Length > 4) { float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); walker.Place(new Vec3(N(1), 0, N(2)), N(3), N(4)); }
                }
                else if (w[0] == "@go") { walker.Push = new Vector3(0, 0, 2.6f); yield return new WaitForSeconds(float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture)); walker.Push = Vector3.zero; }
                else if (w[0] == "@drag" || w[0] == "@lift" || w[0] == "@choose")
                {
                    float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); int from = w.Length - (w[0] == "@drag" ? 2 : w[0] == "@lift" ? 1 : 0); var o = Engine.State.Objects.Find(x => x.Name == string.Join(" ", w, 1, from - 1)); if (o == null) continue; Choose(o.Id); if (w[0] == "@choose") continue;
                    if (w[0] == "@lift") { ByHand(Engine.Lift(o.Id, N(from))); yield return new WaitForSeconds(.6f); continue; }
                    var a = o.Position; Engine.Grab(o.Id); for (float t = 0; t < 1; t += Time.deltaTime) { bool fits = Engine.Drag(Mathf.Lerp(a.X, N(from), t), Mathf.Lerp(a.Z, N(from + 1), t), 0); View.Sync(Engine.State); View.Mark(Chosen, fits); yield return null; }
                    Engine.Drag(N(from), N(from + 1), 0); ByHand(Engine.Release()); yield return new WaitForSeconds(.4f);
                }
                else if (w[0] == "@hear") { Voice.Play(Path.Combine(folder, w[1])); while (Voice.State != VoiceInput.Phase.Idle || busy) yield return null; yield return new WaitForSeconds(0.6f); }
                else if (w[0] == "@guide") guide.Open = w[1] == "on";
                else if (w[0] == "@baseline") Engine.Solver.Baseline = w[1] == "on";
                else if (w[0] == "@zoom") { Orbit.Distance = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); Orbit.Hold(); }
                else if (w[0] == "@effect") { bool on = w[2] == "on"; if (w[1] == "shadows") ScreenEffects.Shadows = on; else if (w[1] == "ao") ScreenEffects.Occlusion = on; else ScreenEffects.Volumetrics = on; }
                else if (w[0] == "@quality") { ScreenEffects.Quality = int.Parse(w[1]); ShowQuality(); }
                else if (w[0] == "@fps") { int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(4); File.AppendAllText(Path.Combine(folder, "fps.txt"), $"{line.Substring(4).Trim()},{(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0.0},{Screen.width}x{Screen.height},{SteadyFrameRate.Scale:0.00}\n"); }
                else if (w[0] == "@quit") Application.Quit();
                else { Submit(line); while (busy) yield return null; yield return new WaitForSeconds(0.6f); }
            }
            scripted = false;
        }

        // ---- benchmark ----

        IEnumerator RunBenchmark(bool quit, bool model)
        {
            busy = true; Say("Running the benchmark...", "note"); yield return null; yield return null;
            var cases = Benchmark.Labelled(); var rows = new List<BenchRow>(); var spawn = new List<double>();
            foreach (var c in cases.Take(20)) Benchmark.Run(c); // warm-up, so compilation time isn't measured
            foreach (var c in cases)
            {
                var e = Benchmark.Prepare(c); View.Sync(e.State); View.Snap(); yield return null;
                var before = e.State; var r = e.Execute(c.Command);
                rows.Add(Benchmark.Judge(c, e, before, r));
                if (r.Ok) { var clock = Stopwatch.StartNew(); View.Sync(e.State); spawn.Add(clock.Elapsed.TotalMilliseconds); View.Snap(); }
                yield return null;
            }
            var unseen = Benchmark.Unseen().Select(Benchmark.Run).ToList(); yield return null; var held = Benchmark.HeldOut().Select(Benchmark.Run).ToList(); yield return null;
            List<BenchRow> assisted = null;
            if (model)
            {
                Say("Asking the local model about the held-out phrases. This takes several minutes...", "note"); yield return null;
                var job = Task.Run(() => { llm.Warm().GetAwaiter().GetResult(); return Benchmark.HeldOut().Select(c => Benchmark.RunWithModel(c, llm)).ToList(); });
                while (!job.IsCompleted) yield return null;
                if (job.Status == TaskStatus.RanToCompletion) assisted = job.Result;
            }
            var spatial = Benchmark.Spatial(50); yield return null;
            var dir = Path.Combine(Application.persistentDataPath, "Benchmark"); Directory.CreateDirectory(dir);
            var summary = Benchmark.Summary(rows, unseen, held, assisted, spatial, spawn);
            File.WriteAllText(Path.Combine(dir, "commands.csv"), Benchmark.RowsCsv(rows));
            File.WriteAllText(Path.Combine(dir, "development.csv"), Benchmark.RowsCsv(unseen));
            File.WriteAllText(Path.Combine(dir, "heldout.csv"), Benchmark.RowsCsv(held));
            if (assisted != null) File.WriteAllText(Path.Combine(dir, "heldout_with_model.csv"), Benchmark.RowsCsv(assisted));
            File.WriteAllText(Path.Combine(dir, "spatial.csv"), Benchmark.SpatialCsv(spatial));
            File.WriteAllText(Path.Combine(dir, "spawn_ms.csv"), "spawn_ms\n" + string.Join("\n", spawn.Select(x => x.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))));
            File.WriteAllText(Path.Combine(dir, "summary.txt"), summary);
            View.Sync(Engine.State); View.Snap(); busy = false;
            Say(summary.TrimEnd(), "reply"); Say("Saved to " + dir, "note");
            if (quit) Application.Quit();
        }

        /// <summary>The held-out sentences with Claude's help. Separate from the benchmark, because it spends the user's credit.</summary>
        IEnumerator MeasureClaude()
        {
            busy = true; assist.Open = false; Say("Asking Claude about the held-out sentences the rules can't handle. This takes a few minutes...", "note"); yield return null;
            var rows = new List<BenchRow>(); string wrong = null; double before = claude.Spent;
            foreach (var c in Benchmark.HeldOut())
            {
                var job = Task.Run(() => Benchmark.RunWithModel(c, claude, true)); while (!job.IsCompleted) yield return null;
                if (job.Status != TaskStatus.RanToCompletion) { wrong = "Something went wrong with \"" + c.Command + "\"."; break; }
                rows.Add(job.Result); if (job.Result.LlmMs > 0 && claude.Problem != null) { wrong = claude.Problem; break; }
            }
            var dir = Path.Combine(Application.persistentDataPath, "Benchmark"); Directory.CreateDirectory(dir); busy = false;
            if (wrong != null) { Say("Stopped after " + rows.Count + " sentences: " + wrong, "error"); yield break; }
            File.WriteAllText(Path.Combine(dir, "heldout_with_claude.csv"), Benchmark.RowsCsv(rows)); var asked = rows.Where(r => r.LlmMs > 0).ToList();
            Say($"With Claude: {rows.Count(r => r.Passed)} of {rows.Count} held-out sentences right. It was asked about {asked.Count}, {(asked.Count > 0 ? asked.Average(r => r.LlmMs) / 1000 : 0):0.0} s each on average, and cost about ${claude.Spent - before:0.00}.", "reply"); Say("Saved to " + dir, "note");
        }
    }
}
