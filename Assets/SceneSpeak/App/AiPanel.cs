using System;
using System.Threading.Tasks;
using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SceneSpeak.App
{
    public enum Assist { Off, Local, Claude }

    /// <summary>Chooses which AI, if any, rewords sentences the rules don't understand, and takes the user's Claude key.</summary>
    public sealed class AiPanel : VisualElement
    {
        readonly LlmRewriter local; readonly ClaudeRewriter claude; readonly Action changed;
        readonly Button[] choices = new Button[3]; readonly TextField key; readonly Label about, status; readonly VisualElement keyPart; readonly Button forget, measure;
        Assist shown; bool checking;

        /// <summary>What is in use. The panel can show another choice that isn't ready yet, such as Claude without a key.</summary>
        public Assist Mode { get; private set; }
        public bool Open { get => style.display == DisplayStyle.Flex; set { style.display = value ? DisplayStyle.Flex : DisplayStyle.None; key.value = ""; if (value) { shown = Mode; Refresh(); } } }

        static Label T(string text, string cls) { var l = new Label(text) { pickingMode = PickingMode.Ignore }; l.AddToClassList(cls); return l; }
        static Button B(string text, string cls, Action click) { var b = new Button(click) { text = text, focusable = false }; b.AddToClassList(cls); return b; }
        static VisualElement Row(string cls, params VisualElement[] children) { var e = new VisualElement(); e.AddToClassList(cls); foreach (var c in children) e.Add(c); return e; }

        public AiPanel(LlmRewriter local, ClaudeRewriter claude, Action changed, Action close, Action test)
        {
            this.local = local; this.claude = claude; this.changed = changed; AddToClassList("assist");
            var head = Row("head", T("AI assist", "title"), B("Close", "tool", close)); head.Q<Button>().style.flexGrow = 0; Add(head);
            Add(T("When a sentence is too unusual for the built-in rules, an AI can reword it. Everything else works without one.", "what"));
            var row = Row("tools"); row.style.marginTop = 10; string[] names = { "Off", "On this computer", "Claude" };
            for (int k = 0; k < 3; k++) { var mode = (Assist)k; choices[k] = B(names[k], "tool", () => _ = Choose(mode)); row.Add(choices[k]); }
            Add(row); about = T("", "what"); about.style.marginTop = 8; Add(about);
            key = new TextField { maxLength = 300, isPasswordField = true }; key.AddToClassList("input"); key.AddToClassList("find"); key.textEdition.placeholder = "Paste your Anthropic API key here"; key.textEdition.hidePlaceholderOnFocus = false;
            key.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { e.StopPropagation(); _ = Save(); } }, TrickleDown.TrickleDown);
            forget = B("Forget the key", "tool", Forget); keyPart = Row("keypart", key, Row("tools", B("Paste key", "tool", Paste), B("Save and use", "tool", () => _ = Save()), forget), measure = B("Measure it on the 70 test sentences (under $1)", "tool", test)); keyPart.style.marginTop = 10; Add(keyPart);
            status = T("", "what"); status.style.marginTop = 8; Add(status); Open = false;
        }

        /// <summary>At start-up: the last choice, or the local model when it is there and nothing was chosen yet. Scripted runs never use the paid service.</summary>
        public async Task Restore(bool scripted)
        {
            claude.Key = KeyStore.Load(); int was = PlayerPrefs.GetInt("assist", -1);
            if (!scripted && was == (int)Assist.Claude && claude.Key != null) Use(Assist.Claude, false);
            else if (was != (int)Assist.Off && await local.Available()) { _ = local.Warm(); Use(Assist.Local, false); }
        }

        void Use(Assist mode, bool remember = true) { Mode = shown = mode; if (remember) { PlayerPrefs.SetInt("assist", (int)mode); PlayerPrefs.Save(); } Refresh(); changed(); }

        async Task Choose(Assist mode)
        {
            shown = mode; Refresh();
            if (mode == Assist.Off) Use(mode);
            else if (mode == Assist.Local)
            {
                if (await local.Available()) { _ = local.Warm(); if (shown == mode) Use(mode); }
                else if (shown == mode) status.text = $"Ollama isn't running, or the {local.Model} model isn't installed. The README says how to set it up.";
            }
            else if (claude.Key != null) Use(mode); else key.Focus();
        }

        async Task Save()
        {
            if (checking) return; var typed = key.value.Trim(); key.value = "";
            if (!ClaudeRewriter.LooksRight(typed)) { status.text = typed == "" ? "Paste the key first." : "That doesn't look like a key. It is one long word that starts with sk-ant-."; return; }
            checking = true; status.text = "Checking the key...";
            try
            {
                var before = claude.Key; claude.Key = typed; var wrong = await claude.Check();
                if (wrong != null) { claude.Key = before; status.text = wrong; return; }
                bool kept = KeyStore.Save(typed); Use(Assist.Claude); if (!kept) status.text = "The key works, but it couldn't be saved, so it is only kept until the app closes.";
            }
            finally { checking = false; }
        }

        /// <summary>Takes the key from the clipboard, which also works when something else has the keyboard.</summary>
        void Paste()
        {
            var copied = (GUIUtility.systemCopyBuffer ?? "").Trim(); if (!ClaudeRewriter.LooksRight(copied)) { status.text = "What you copied doesn't look like a key. It is one long word that starts with sk-ant-."; return; }
            key.value = copied; status.text = "Pasted. Press Save and use.";
        }
        void Forget() { KeyStore.Forget(); claude.Key = null; if (Mode == Assist.Claude) Use(Assist.Off); shown = Assist.Claude; Refresh(); status.text = "The key was deleted from this computer. To stop it working anywhere, delete it in the Claude Console too."; }

        void Refresh()
        {
            for (int k = 0; k < 3; k++) choices[k].EnableInClassList("active", k == (int)shown);
            keyPart.style.display = shown == Assist.Claude ? DisplayStyle.Flex : DisplayStyle.None; forget.style.display = measure.style.display = claude.Key != null ? DisplayStyle.Flex : DisplayStyle.None;
            about.text = shown == Assist.Off ? "Only the built-in rules are used." : shown == Assist.Local ? $"Uses the {local.Model} model through Ollama. Free, and nothing leaves this computer. It takes a few seconds for each sentence it is asked about."
                : "Best with unusual sentences. It uses your own Anthropic API key, and each sentence it is asked about costs roughly one cent. That sentence and the list of objects in your scene are sent to Anthropic. Your voice is not.";
            status.text = shown != Assist.Claude ? "" : claude.Key == null ? "No key saved. You can create one in the Claude Console (platform.claude.com)." : "A key is saved, encrypted for your Windows account. It isn't stored with the project." + (claude.Asked > 0 ? $" Since the app started: {claude.Asked} sentences, about ${claude.Spent:0.00}." : "");
        }
    }
}
