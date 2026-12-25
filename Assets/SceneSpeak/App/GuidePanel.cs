using System;
using System.Collections.Generic;
using System.Linq;
using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SceneSpeak.App
{
    /// <summary>The list of keywords, objects and ready-made scenes. Clicking an entry puts it in the command box.</summary>
    public sealed class GuidePanel : VisualElement
    {
        readonly Action<string> use; readonly ScrollView[] pages = new ScrollView[3]; readonly Button[] tabs = new Button[3]; readonly TextField find; readonly Label nothing, detail;
        readonly List<(VisualElement Item, VisualElement Header, int Page, string Text)> items = new List<(VisualElement, VisualElement, int, string)>(); int page;

        public bool Open { get => style.display == DisplayStyle.Flex; set { style.display = value ? DisplayStyle.Flex : DisplayStyle.None; if (value) find.schedule.Execute(() => find.Focus()).StartingIn(50); } }
        public bool Typing => find.focusController?.focusedElement is VisualElement e && (e == find || find.Contains(e));

        public GuidePanel(Action<string> use, Action close)
        {
            this.use = use; AddToClassList("guide");
            find = new TextField { maxLength = 40 }; find.AddToClassList("input"); find.AddToClassList("find"); find.textEdition.placeholder = "Search, for example: road, turn, lamp"; find.RegisterValueChangedCallback(e => Search(e.newValue));
            var head = Row("head", T("What you can say", "title"), B("Close", "tool", close)); head.Q<Button>().style.flexGrow = 0; Add(head); Add(find);
            var row = Row("tools"); string[] names = { "Keywords", "Objects", "Scenes" };
            for (int k = 0; k < 3; k++) { int n = k; tabs[k] = B(names[k], "tool", () => Turn(n)); row.Add(tabs[k]); pages[k] = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; pages[k].AddToClassList("page"); }
            Add(row); nothing = T("Nothing matches. Try a shorter word.", "note"); Add(nothing); foreach (var p in pages) Add(p); detail = T(" ", "detail"); Add(detail);
            Fill(); Turn(0); Search(""); Open = false;
        }

        static Label T(string text, string cls) { var l = new Label(text) { pickingMode = PickingMode.Ignore }; l.AddToClassList(cls); return l; }
        static Button B(string text, string cls, Action click) { var b = new Button(click) { text = text, focusable = false }; b.AddToClassList(cls); return b; }
        static VisualElement Row(string cls, params VisualElement[] children) { var e = new VisualElement(); e.AddToClassList(cls); foreach (var c in children) e.Add(c); return e; }

        void Fill()
        {
            pages[0].Add(T("Join as many as you like in one sentence with \"and\", \"then\" or a comma. Click an example to try it.", "note"));
            VisualElement header = null; string section = null;
            foreach (var k in Guide.Keywords)
            {
                if (k.Section != section) { section = k.Section; pages[0].Add(header = T(section, "section")); }
                var box = Row("entry", T(k.Title, "word"), T(k.What, "what"), T(string.Join(", ", k.Words), "words")); foreach (var x in k.Examples) { var t = x; box.Add(B(x, "try", () => use(t))); }
                Put(0, box, header, k.Title + " " + k.What + " " + string.Join(" ", k.Words) + " " + string.Join(" ", k.Examples));
            }
            pages[1].Add(T($"{Catalog.Types.Count} objects. Click one to add it, or use its name in a sentence. Point at one to see its other names.", "note"));
            foreach (var g in Catalog.Groups)
            {
                pages[1].Add(header = T(g.Name, "section")); var wrap = Row("wrap"); pages[1].Add(wrap);
                foreach (var id in g.Ids) { var t = id; var also = Catalog.Get(id).Synonyms; var b = B(id, "thing", () => use("add " + Article(t))); b.RegisterCallback<PointerEnterEvent>(e => detail.text = also.Length > 0 ? t + ": also " + string.Join(", ", also) : t); b.RegisterCallback<PointerLeaveEvent>(e => detail.text = " "); Put(1, b, header, id + " " + string.Join(" ", also) + " " + g.Name, wrap); }
            }
            pages[1].Add(header = T("Colours", "section")); var colours = Row("wrap"); pages[1].Add(colours);
            foreach (var c in Catalog.Colors) { var name = c.Key; var b = B(name, "thing", () => use("paint it " + name)); b.style.borderLeftWidth = 10; b.style.borderLeftColor = SceneView.Hex(c.Value); Put(1, b, header, name + " colour color", colours); }
            pages[2].Add(T("Whole scenes, ready to change. You can ask for more in the same sentence: \"build a park with a pond and six benches\".", "note")); var scenes = Row("wrap"); pages[2].Add(scenes);
            foreach (var id in Recipes.Steps.Keys.OrderBy(x => x)) { var t = id; Put(2, B(id, "thing", () => use("build " + Article(t))), null, id, scenes); }
        }

        static string Article(string x) => x == "stairs" ? "stairs" : ("aeiou".IndexOf(x[0]) >= 0 ? "an " : "a ") + x;

        void Put(int page, VisualElement e, VisualElement header, string text, VisualElement parent = null) { (parent ?? pages[page]).Add(e); items.Add((e, header, page, text.ToLowerInvariant())); }

        void Turn(int n) { page = n; for (int k = 0; k < 3; k++) { pages[k].style.display = k == n ? DisplayStyle.Flex : DisplayStyle.None; tabs[k].EnableInClassList("active", k == n); } Count(); }

        /// <summary>Shows what contains every word typed, and moves to a page that has something.</summary>
        void Search(string text)
        {
            var words = (text ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var kept = new HashSet<VisualElement>(); var found = new int[3];
            foreach (var i in items) { bool show = words.All(w => i.Text.Contains(w)); i.Item.style.display = show ? DisplayStyle.Flex : DisplayStyle.None; if (show) { found[i.Page]++; if (i.Header != null) kept.Add(i.Header); } }
            foreach (var h in items.Select(i => i.Header).Where(h => h != null).Distinct()) h.style.display = kept.Contains(h) ? DisplayStyle.Flex : DisplayStyle.None;
            string[] names = { "Keywords", "Objects", "Scenes" }; for (int k = 0; k < 3; k++) tabs[k].text = words.Length > 0 ? $"{names[k]} ({found[k]})" : names[k];
            if (words.Length > 0 && found[page] == 0 && found.Max() > 0) Turn(Array.FindIndex(found, f => f > 0)); else Count();
        }
        void Count() => nothing.style.display = items.Any(i => i.Page == page && i.Item.style.display != DisplayStyle.None) ? DisplayStyle.None : DisplayStyle.Flex;
    }
}
