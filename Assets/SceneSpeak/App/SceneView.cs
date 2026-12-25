using System.Collections.Generic;
using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Pose = SceneSpeak.Core.Pose;

namespace SceneSpeak.App
{
    /// <summary>Mirrors the engine's state as GameObjects, dresses them in procedural materials and animates the differences.</summary>
    public sealed class SceneView : MonoBehaviour
    {
        sealed class Lamp { public Light L; public float Power, Day; public bool Flicker, Halo = true; public float Seed; /* 1 and 2: the two sides of a siren, 3: a turning beam */ public int Turn; }
        sealed class Item { public Transform T, Pivot; public string Color; public Vector3 Pos, Scale; public Quaternion Rot; public readonly List<Lamp> Lamps = new List<Lamp>(); public GameObject Fx; public Built Key; public Vector3 Base; public float Depth, Sink, Size, Look = 1; public bool Still; public Renderer[] Near; public Renderer Far; public ParticleSystem[] Sparks; public readonly List<(Transform t, Vector3 axis, float speed)> Spin = new List<(Transform, Vector3, float)>(); public Transform[] Hang; }
        /// <summary>Everything that decides what an object's model looks like; when it changes the model is made again.</summary>
        struct Built : System.IEquatable<Built>
        {
            public string Type; public int Floors, Lanes, Cross; public float Length, Width; public bool Bikes, CrossBikes; public Pose Pose;
            public Built(SceneObject o) { bool sized = o.Def.Road || o.Def.OnRoads || o.Def.Stretches; Type = o.Type; Floors = o.Floors; Lanes = o.Lanes; Cross = o.CrossLanes; Bikes = o.Bikes; CrossBikes = o.CrossBikes; Pose = o.Pose; Length = sized ? o.Length : 1; Width = sized ? o.Width : 1; }
            public bool Equals(Built b) => Type == b.Type && Floors == b.Floors && Lanes == b.Lanes && Cross == b.Cross && Bikes == b.Bikes && CrossBikes == b.CrossBikes && Pose == b.Pose && Length == b.Length && Width == b.Width;
        }

        // Pattern numbers match Surface.shader.
        const int Petals = 0, Plain = 0, Wood = 1, Cloth = 2, Metal = 3, Concrete = 4, Brick = 5, Leaf = 6, Bark = 7, Rock = 8, Gloss = 9, Window = 10, Asphalt = 11, Tiles = 12, Screen = 13, Falling = 15, Molten = 16, Meadow = 17, Front = 18, Peak = 19;

        static readonly Dictionary<string, (string color, int pattern, float smooth, float metal, float scale)> Slots = new Dictionary<string, (string, int, float, float, float)>
        {
            {"Wood", ("#7A5236", Wood, .42f, 0, 1)}, {"Metal", ("#AEB3B9", Metal, .72f, 1, 1)}, {"Dark", ("#1B1D21", Plain, .45f, 0, 1)}, {"Light", ("#E6E2D9", Plain, .4f, 0, 1)}, {"Leaf", ("#4F7F3A", Plain, .35f, 0, 1)}, {"Trunk", ("#6B4A33", Bark, .12f, 0, 1)},
            {"Glass", ("#10181D", Plain, .95f, 0, 1)}, {"Clay", ("#B9654A", Concrete, .25f, 0, 1.4f)}, {"Paper", ("#EEE8DA", Plain, .2f, 0, 1)}, {"Screen", ("#05070A", Screen, .92f, 0, 1)}, {"Skin", ("#D9A183", Plain, .38f, 0, 1)}, {"Mirror", ("#F2F5F7", Plain, .985f, 1, 1)},
            {"Window", ("#10181D", Window, .95f, 0, 1)}, {"Stone", ("#A8A399", Concrete, .25f, 0, 1)}, {"Roof", ("#7D3B2C", Tiles, .25f, 0, 1)}, {"Rubber", ("#141416", Plain, .22f, 0, 1)}, {"Chrome", ("#D5D9DC", Plain, .93f, 1, 1)}, {"Cloth", ("#E4DFD6", Cloth, .1f, 0, 1)}, {"Door", ("#4A3123", Wood, .4f, 0, 1)},
            {"Gold", ("#D9A93F", Metal, .82f, 1, 1)}, {"Hay", ("#CDAA5C", Cloth, .1f, 0, .35f)}, {"Soil", ("#4B3727", Rock, .08f, 0, 3)}, {"Petal", ("#E88FB4", Plain, .3f, 0, 1)}, {"PetalB", ("#F2B632", Plain, .35f, 0, 1)}, {"Food", ("#B9803F", Plain, .3f, 0, 1)}, {"Sand", ("#DCC48F", Concrete, .1f, 0, 3)},
            {"Berry", ("#B3262B", Gloss, .75f, 0, 1)}, {"Brick", ("#9C5340", Brick, .2f, 0, 1)}, {"Paving", ("#8C8880", Concrete, .25f, 0, 1)}, {"Siren", ("#B3262B", Gloss, .85f, 0, 1)}, {"SirenBlue", ("#1E3F8F", Gloss, .9f, .2f, 1)},
            {"Rock", ("#7E7A72", Rock, .15f, 0, .6f)}, {"Snow", ("#E9EEF3", Plain, .45f, 0, 1)}, {"Lava", ("#1A1210", Molten, .3f, 0, 1)}, {"Fall", ("#9CC4D6", Falling, .8f, 0, 1)}, {"Ice", ("#A9D4E6", Gloss, .88f, 0, 1)}, {"Grass", ("#4F6B2A", Meadow, .12f, 0, 1)}, {"Copper", ("#5E9A86", Metal, .4f, .6f, 1)}
        };
        /// <summary>What an object's own colour is applied to.</summary>
        static readonly Dictionary<string, (int pattern, float smooth, float metal, float scale)> Tints = new Dictionary<string, (int, float, float, float)>
        {
            {"table", (Wood, .5f, 0, 1)}, {"desk", (Wood, .5f, 0, 1)}, {"bench", (Wood, .35f, 0, 1)}, {"chair", (Wood, .5f, 0, 1)}, {"shelf", (Wood, .45f, 0, 1)}, {"cabinet", (Wood, .45f, 0, 1)}, {"mirror", (Wood, .5f, 0, 1)}, {"fence", (Wood, .3f, 0, 1)}, {"cylinder", (Concrete, .3f, 0, 1)},
            {"sofa", (Cloth, .1f, 0, 1)}, {"bed", (Cloth, .1f, 0, 1)}, {"rug", (Cloth, .05f, 0, .6f)}, {"pillow", (Cloth, .1f, 0, 1)}, {"tent", (Cloth, .2f, 0, .5f)}, {"person", (Cloth, .1f, 0, 1)}, {"dog", (Cloth, .15f, 0, .7f)}, {"cat", (Cloth, .15f, 0, .8f)},
            {"car", (Gloss, .72f, .35f, 1)}, {"bus", (Gloss, .7f, .1f, 1)}, {"truck", (Gloss, .7f, .2f, 1)}, {"fridge", (Gloss, .7f, .1f, 1)}, {"stove", (Gloss, .7f, .1f, 1)}, {"hydrant", (Gloss, .55f, .1f, 1)}, {"sign", (Gloss, .5f, .1f, 1)}, {"vase", (Gloss, .85f, 0, 1)}, {"bathtub", (Gloss, .85f, 0, 1)}, {"toilet", (Gloss, .85f, 0, 1)}, {"sink", (Gloss, .85f, 0, 1)}, {"cup", (Gloss, .8f, 0, 1)}, {"plate", (Gloss, .85f, 0, 1)},
            {"rock", (Rock, .2f, 0, 1.6f)}, {"building", (Brick, .2f, 0, 1)}, {"house", (Brick, .2f, 0, 1)}, {"fountain", (Concrete, .3f, 0, 1.5f)}, {"streetlight", (Metal, .5f, .7f, 1)}, {"traffic light", (Metal, .45f, .6f, 1)}, {"bin", (Metal, .5f, .7f, 1)}, {"bottle", (Gloss, .95f, 0, 1)}, {"laptop", (Metal, .6f, .8f, 1)}, {"tree", (Leaf, .3f, 0, 1)}, {"bush", (Leaf, .3f, 0, 1)}, {"sphere", (Gloss, .8f, 0, 1)}, {"snowman", (Concrete, .3f, 0, 2)},
            {"walkway", (Concrete, .3f, 0, 1.2f)}, {"stairs", (Concrete, .3f, 0, 1)}, {"statue", (Concrete, .35f, 0, 2)}, {"church", (Concrete, .2f, 0, .8f)}, {"mosque", (Concrete, .2f, 0, .8f)}, {"hospital", (Concrete, .25f, 0, .8f)}, {"windmill", (Concrete, .2f, 0, 1)}, {"fireplace", (Concrete, .25f, 0, 2)},
            {"shop", (Brick, .2f, 0, 1)}, {"school", (Brick, .2f, 0, 1)}, {"castle", (Brick, .2f, 0, .4f)}, {"wall", (Brick, .2f, 0, 1)}, {"pyramid", (Brick, .15f, 0, .25f)},
            {"barn", (Wood, .25f, 0, .5f)}, {"well", (Wood, .3f, 0, 1)}, {"bridge", (Wood, .3f, 0, 1)}, {"gate", (Wood, .3f, 0, 1)}, {"door", (Wood, .4f, 0, 1)}, {"picnic table", (Wood, .3f, 0, 1)}, {"boat", (Wood, .4f, 0, 1)}, {"wardrobe", (Wood, .45f, 0, 1)}, {"nightstand", (Wood, .45f, 0, 1)}, {"stool", (Wood, .5f, 0, 1)}, {"clock", (Wood, .5f, 0, 1)}, {"easel", (Wood, .4f, 0, 1)}, {"crib", (Wood, .45f, 0, 1)}, {"bunk bed", (Wood, .4f, 0, 1)}, {"flower bed", (Petals, .3f, 0, 1)},
            {"armchair", (Cloth, .1f, 0, 1)}, {"lounger", (Cloth, .15f, 0, 1)}, {"umbrella", (Cloth, .15f, 0, .6f)}, {"floor lamp", (Cloth, .15f, 0, 1)}, {"flagpole", (Cloth, .15f, 0, 1)}, {"scarecrow", (Cloth, .1f, 0, 1)}, {"teddy bear", (Cloth, .05f, 0, 1.5f)}, {"pool table", (Cloth, .1f, 0, 1.5f)}, {"hay bale", (Cloth, .1f, 0, .35f)},
            {"horse", (Cloth, .25f, 0, .6f)}, {"cow", (Cloth, .2f, 0, .6f)}, {"pig", (Cloth, .25f, 0, .8f)}, {"sheep", (Cloth, .05f, 0, .35f)}, {"camel", (Cloth, .15f, 0, .6f)}, {"chicken", (Cloth, .15f, 0, 1)}, {"duck", (Cloth, .15f, 0, 1)}, {"bird", (Cloth, .15f, 0, 1)},
            {"police car", (Gloss, .72f, .3f, 1)}, {"taxi", (Gloss, .72f, .2f, 1)}, {"van", (Gloss, .7f, .2f, 1)}, {"ambulance", (Gloss, .7f, .1f, 1)}, {"fire truck", (Gloss, .75f, .2f, 1)}, {"motorcycle", (Gloss, .8f, .3f, 1)}, {"bicycle", (Gloss, .7f, .2f, 1)}, {"airplane", (Gloss, .7f, .2f, 1)}, {"helicopter", (Gloss, .7f, .2f, 1)}, {"train", (Gloss, .65f, .3f, 1)}, {"rocket", (Gloss, .75f, .2f, 1)}, {"sailboat", (Gloss, .7f, 0, 1)}, {"skateboard", (Gloss, .7f, 0, 1)},
            {"gas station", (Gloss, .5f, .1f, 1)}, {"lighthouse", (Gloss, .4f, 0, 1)}, {"phone booth", (Gloss, .7f, 0, 1)}, {"mailbox", (Gloss, .6f, .1f, 1)}, {"vending machine", (Gloss, .7f, .1f, 1)}, {"slide", (Gloss, .8f, 0, 1)}, {"piano", (Gloss, .93f, 0, 1)}, {"guitar", (Gloss, .85f, 0, 1)}, {"washing machine", (Gloss, .7f, 0, 1)}, {"microwave", (Gloss, .7f, .1f, 1)}, {"counter", (Gloss, .5f, 0, 1)}, {"apple", (Gloss, .8f, 0, 1)}, {"gift", (Gloss, .6f, 0, 1)}, {"globe", (Gloss, .8f, 0, 1)}, {"cake", (Plain, .35f, 0, 1)},
            {"tractor", (Gloss, .65f, .2f, 1)}, {"kiosk", (Gloss, .45f, 0, 1)}, {"suitcase", (Gloss, .6f, 0, 1)}, {"balloon", (Gloss, .92f, 0, 1)}, {"mushroom", (Gloss, .6f, 0, 1)}, {"pumpkin", (Gloss, .45f, 0, 1)}, {"silo", (Metal, .5f, .7f, 1)}, {"bucket", (Metal, .5f, .7f, 1)},
            {"towel", (Cloth, .05f, 0, .5f)}, {"rabbit", (Cloth, .1f, 0, 1)}, {"penguin", (Cloth, .35f, 0, 1)}, {"elephant", (Rock, .15f, 0, 1.2f)}, {"giraffe", (Cloth, .15f, 0, .6f)}, {"dinosaur", (Rock, .25f, 0, 1.5f)},
            {"dumpster", (Metal, .4f, .5f, 1)}, {"swing set", (Metal, .5f, .5f, 1)}, {"seesaw", (Metal, .5f, .4f, 1)}, {"water tower", (Metal, .45f, .7f, 1)}, {"wheelbarrow", (Metal, .5f, .5f, 1)}, {"ladder", (Metal, .55f, .5f, 1)}, {"parking meter", (Metal, .5f, .7f, 1)}, {"grill", (Metal, .5f, .6f, 1)}, {"trophy", (Metal, .85f, 1, 1)}, {"robot", (Metal, .7f, .8f, 1)}, {"barrier", (Metal, .5f, .2f, 1)},
            {"tower", (Metal, .6f, .5f, 1)}, {"castle wall", (Brick, .2f, 0, .4f)}, {"watchtower", (Brick, .2f, 0, .4f)}, {"factory", (Brick, .2f, 0, 1)}, {"station", (Brick, .2f, 0, 1)}, {"coffee shop", (Brick, .2f, 0, 1)}, {"clock tower", (Brick, .2f, 0, 1)}, {"warehouse", (Metal, .45f, .5f, 1)}, {"knight", (Metal, .8f, .9f, 1)}, {"cannon", (Metal, .5f, .7f, 1)}, {"greenhouse", (Metal, .5f, .5f, 1)}, {"bike rack", (Metal, .5f, .7f, 1)},
            {"cottage", (Concrete, .2f, 0, .8f)}, {"temple", (Concrete, .3f, 0, .8f)}, {"ruins", (Concrete, .2f, 0, .8f)}, {"arch", (Concrete, .25f, 0, .8f)}, {"obelisk", (Concrete, .25f, 0, .8f)}, {"stadium", (Concrete, .3f, 0, .8f)}, {"stonehenge", (Rock, .15f, 0, 1)}, {"dragon", (Rock, .35f, 0, 1.2f)}, {"mountain", (Rock, .15f, 0, .5f)}, {"cave", (Rock, .15f, 0, .7f)}, {"waterfall", (Rock, .2f, 0, .7f)},
            {"pagoda", (Gloss, .5f, 0, 1)}, {"metro station", (Gloss, .7f, .1f, 1)}, {"ferris wheel", (Gloss, .65f, .2f, 1)}, {"crane", (Gloss, .5f, .2f, 1)}, {"tram", (Gloss, .72f, .2f, 1)}, {"sports car", (Gloss, .85f, .4f, 1)}, {"limousine", (Gloss, .88f, .3f, 1)}, {"jeep", (Gloss, .55f, .2f, 1)}, {"swimming pool", (Gloss, .6f, 0, 1)}, {"crystal", (Gloss, .95f, .1f, 1)}, {"iceberg", (Gloss, .8f, 0, 1)},
            {"carousel", (Cloth, .2f, 0, .8f)}, {"pirate ship", (Wood, .35f, 0, .6f)}, {"treasure chest", (Wood, .4f, 0, 1)}, {"catapult", (Wood, .3f, 0, 1)}, {"log", (Bark, .12f, 0, 1)}, {"stump", (Bark, .12f, 0, 1)}
        };

        public Atmosphere Air;
        /// <summary>Strength of the glow around lamps in the air.</summary>
        [System.NonSerialized] public float Halo = 1;
        Shader surface; Material waterMat, glow, tail, red, amber, green, siren, sirenBlue; int signal = -1;
        readonly Dictionary<int, Item> items = new Dictionary<int, Item>();
        readonly List<Item> dying = new List<Item>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
        static readonly Vector4[] lampPos = new Vector4[16], lampCol = new Vector4[16];

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        public static Vector3 V(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        /// <summary>Loads every model and grows every tree once, so the first spawn isn't slower than the rest.</summary>
        public void Preload()
        {
            surface = Resources.Load<Shader>("Shaders/Surface");
            foreach (var id in Catalog.Types.Keys) Model(id);
            foreach (var id in new[] { "building_ground", "building_floor", "building_roof", "tower_ground", "tower_floor", "tower_roof", "ferris_wheel_spin", "ferris_wheel_cabin", "carousel_spin" }) Model(id); Builder3D.Tower(5, Model); Builder3D.Facade(5);
            for (int k = 0; k < Nature.Variants; k++) { Nature.Tree(k); Nature.Bush(k); } Nature.LeafMask();
            Material Lit(Color c) { var m = new Material(surface); m.SetColor("_BaseColor", c); m.SetFloat("_Smooth", .6f); return m; }
            glow = Lit(new Color(.95f, .9f, .75f)); tail = Lit(new Color(.45f, .02f, .02f)); red = Lit(new Color(.3f, .02f, .01f)); amber = Lit(new Color(.3f, .17f, .01f)); green = Lit(new Color(.01f, .22f, .06f)); siren = Lit(new Color(.4f, .01f, .01f)); sirenBlue = Lit(new Color(.01f, .03f, .4f));
            var ws = Resources.Load<Shader>("Shaders/Water"); waterMat = new Material(ws); waterMat.SetTexture("_Flow", Nature.FlowMap());
        }

        GameObject Model(string id)
        {
            if (!models.TryGetValue(id, out var m)) models[id] = m = Resources.Load<GameObject>("Models/" + id);
            return m;
        }

        Material Make(string key, Color c, int pattern, float smooth, float metal, float scale)
        {
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(surface) { name = key, enableInstancing = false }; m.SetColor("_BaseColor", c); m.SetFloat("_Pattern", pattern); m.SetFloat("_Smooth", smooth); m.SetFloat("_Metal", metal); m.SetFloat("_Scale", scale);
            if (pattern == Leaf) { m.SetFloat("_Cull", 0); m.SetTexture("_LeafTex", Nature.LeafMask()); m.renderQueue = 2450; }
            if (key == "Leaf") m.SetFloat("_Cull", 0);
            return materials[key] = m;
        }

        Material Mat(string slot, string color, in Built k)
        {
            string type = k.Type;
            slot = slot.Replace(" (Instance)", "");
            switch (slot) { case "Glow": return glow; case "Tail": return tail; case "Red": return red; case "Amber": return amber; case "Green": return green; }
            if (slot.StartsWith("Siren") && (type == "police car" || type == "ambulance" || type == "fire truck")) return slot == "Siren" ? siren : sirenBlue;
            // A brown road is a dirt track; any other colour tints the asphalt.
            bool road_ = type == "street" || type == "crossroad", dirt = road_ && (color.Contains("brown") || color == "beige" || color == "tan");
            if (dirt && slot == "Stone") return Make("Verge", Hex("#5B4A33"), Plain, .1f, 0, 1);
            if (slot == "Asphalt") { int L(int n) => n == 0 ? 2 : n; bool x = type == "crossroad"; var road = new Vector4(L(k.Lanes), k.Bikes ? 1 : 0, x ? L(k.Cross) : 0, x && k.CrossBikes ? 1 : 0); int kind = dirt ? 2 : !road_ || color == "dark gray" ? 1 : 3; var a = Make(kind == 1 ? "Asphalt " + road : "Asphalt " + road + color, Hex(Catalog.Colors[color]), Asphalt, .3f, 0, kind); a.SetVector("_Road", road); return a; }
            if (type == "building" && k.Floors >= Builder3D.Glass) type = "tower"; if (slot == "Facade") return Make($"Facade {color} {type}", Hex(Catalog.Colors[color]), Front, .3f, 0, type == "tower" ? 2 : 1);
            if (type == "mountain" && (slot == "Rock" || slot == "Snow" || slot == "Grass")) return Make("Mountain", Color.gray, Peak, .15f, 0, 1); if (type == "volcano" && (slot == "Rock" || slot == "Dark")) return Make("Volcano", Color.gray, Peak, .15f, 0, 2);
            if (slot != "Tint") { var s = Slots.TryGetValue(slot, out var x) ? x : Slots["Light"]; return Make(slot, Hex(s.color), s.pattern, s.smooth, s.metal, s.scale); }
            var t = Tints.TryGetValue(type, out var y) ? y : (pattern: Plain, smooth: .5f, metal: 0f, scale: 1f); var c = Hex(Catalog.Colors[color]);
            if (t.pattern == Leaf) c = color == "green" ? Hex("#5C8038") : color == "dark green" ? Hex("#2F5226") : color == "light green" ? Hex("#8FB155") : c;
            return Make($"{color} {t.pattern} {t.smooth} {t.scale}", c, t.pattern, t.smooth, t.metal, t.scale);
        }

        void Paint(Item item, string color)
        {
            foreach (var part in item.Pivot.GetComponentsInChildren<MeshRenderer>())
            {
                if (part.name == "Water") continue;
                var names = part.GetComponent<SlotNames>(); if (names == null) { names = part.gameObject.AddComponent<SlotNames>(); names.Names = System.Array.ConvertAll(part.sharedMaterials, m => m != null ? m.name : "Light"); }
                part.sharedMaterials = System.Array.ConvertAll(names.Names, n => Mat(n, color, item.Key));
            }
            item.Color = color;
        }

        // ---- building one object ----

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, params string[] slots)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(SlotNames)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<SlotNames>().Names = slots; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterials = new Material[slots.Length]; return r;
        }

        void Fill(Item i, SceneObject o)
        {
            var p = i.Pivot;
            switch (o.Type)
            {
                case "tree": Part(p, "Tree", Nature.Tree(o.Id), "Trunk", "Tint"); break;
                case "bush": Part(p, "Bush", Nature.Bush(o.Id), "Tint"); break;
                case "building":
                    int n = Mathf.Max(1, o.Floors > 0 ? o.Floors : 5); var near = Builder3D.Tower(n, Model); var far = Builder3D.Facade(n);
                    Part(p, "Building", near.mesh, near.slots).shadowCastingMode = ShadowCastingMode.Off; var shade = Part(p, "Facade", far.mesh, far.slots); shade.shadowCastingMode = ShadowCastingMode.ShadowsOnly; i.Far = shade; break;
                case "street": { var m = Builder3D.Street(o.Def.Size.X, o.Def.Size.Z); Part(p, "Road", m.mesh, m.slots); break; }
                case "crossroad": { var m = Builder3D.Junction(o.Def.Size.X, o.Def.Size.Z); Part(p, "Road", m.mesh, m.slots); break; }
                case "crosswalk": { var m = Builder3D.Crosswalk(o.Def.Size.X, o.Def.Size.Z); Part(p, "Stripes", m.mesh, m.slots); break; }
                case "pond": case "lake": case "river": Water(p, o.Type == "river" ? 2 : 1, o.Def.Size.X, o.Def.Size.Z, o.Type == "river" ? .014f : .012f, true); break;
                default:
                    var model = Model(o.Type); if (model == null) break; float tile = Tile(o.Type), wide = Catalog.Get(o.Type).Size.X * o.Length; int count = tile > 0 ? Mathf.Max(1, Mathf.RoundToInt(wide / tile)) : 1;
                    if (tile == 0) { Instantiate(model, p, false); break; }
                    for (int k = 0; k < count; k++) { var part = new GameObject("Part").transform; part.SetParent(p, false); part.localPosition = Vector3.right * (((k + .5f) / count - .5f) * wide); part.localScale = new Vector3(wide / (count * tile), 1, 1); Instantiate(model, part, false); }
                    break;
            }
            if (o.Type == "fountain") { Water(p, 0, 2.3f, 2.3f, .43f, false); Water(p, 0, 1.0f, 1.0f, 1.10f, false); }
            if (o.Type == "swimming pool") Water(p, 3, 10.2f, 5.2f, .10f, false); if (o.Type == "waterfall") Water(p, 1, 11.4f, 9f, .22f, false).localPosition += new Vector3(0, 0, -1.2f);
            if (o.Type == "ferris wheel") { var hub = Turning(i, "ferris_wheel_spin", new Vector3(0, 8.3f, 0), Vector3.forward, 7); i.Hang = new Transform[12]; for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6; var c = new GameObject("Cabin").transform; c.SetParent(hub, false); c.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 6.6f; Instantiate(Model("ferris_wheel_cabin"), c, false); i.Hang[k] = c; } }
            if (o.Type == "carousel") Turning(i, "carousel_spin", Vector3.zero, Vector3.up, 24);
            foreach (var r in p.GetComponentsInChildren<MeshRenderer>()) if (o.Def.Flat) r.shadowCastingMode = ShadowCastingMode.Off;

            i.Fx = new GameObject("Effects"); i.Fx.transform.SetParent(i.T, false);
            if (o.Pose != Pose.Upright) { if (o.Type == "lamp" || o.Type == "streetlight") AddLamp(i, new Vector3(0, .4f, 0), new Color(1, .75f, .45f), o.Type == "lamp" ? 1.4f : 6, 7, .3f); return; }
            switch (o.Type)
            {
                case "floor lamp": AddLamp(i, new Vector3(0, 1.32f, 0), new Color(1, .72f, .42f), 2.2f, 7, .25f); break;
                case "fireplace": Fx.Fire(i.Fx.transform, new Vector3(0, .1f, .02f), .42f, false); AddLamp(i, new Vector3(0, .5f, -.6f), new Color(1, .43f, .12f), 2.6f, 7, .5f, true); break;
                case "christmas tree": AddLamp(i, new Vector3(0, 1.2f, -.95f), new Color(1, .68f, .32f), 1.3f, 5, .25f); break;
                case "grill": Fx.Smoke(i.Fx.transform, new Vector3(0, 1.02f, 0), .3f, 3); break;
                case "train": Fx.Smoke(i.Fx.transform, new Vector3(0, 3.0f, -2.7f), .7f, 5); Beam(i, o); break;
                case "vending machine": AddLamp(i, new Vector3(-.1f, 1.2f, -.8f), new Color(.75f, .87f, 1), 1.1f, 3.5f, .1f); break;
                case "phone booth": AddLamp(i, new Vector3(0, 2.0f, 0), new Color(1, .9f, .7f), .9f, 3, 0); break;
                case "bus stop": AddLamp(i, new Vector3(0, 2.1f, -.1f), new Color(.9f, .95f, 1), 2.2f, 5, 0); break;
                case "gas station": AddLamp(i, new Vector3(0, 3.7f, -.9f), new Color(.95f, .97f, 1), 9, 10, 0); break;
                case "shop": AddLamp(i, new Vector3(0, 2.2f, -4.1f), new Color(1, .82f, .55f), 4, 6, 0); break;
                case "billboard": AddLamp(i, new Vector3(0, 3.6f, -2.2f), new Color(1, .95f, .85f), 5, 6, 0); break;
                case "lighthouse": AddLamp(i, new Vector3(0, 9.75f, 0), new Color(1, .85f, .55f), 16, 16, 0); foreach (int half in new[] { 0, 180 }) { AddLamp(i, new Vector3(0, 9.75f, 0), new Color(1, .9f, .7f), 260, 55, 0); var l = i.Lamps[i.Lamps.Count - 1]; l.L.type = LightType.Spot; l.L.spotAngle = 20; l.L.innerSpotAngle = 8; l.Turn = 3; l.Seed = half; l.Halo = false; } break;
                case "police car": case "ambulance": case "fire truck":
                    float up = o.Def.Size.Y + .1f; for (int n = 0; n < 2; n++) { AddLamp(i, new Vector3(n == 0 ? -.45f : .45f, up, o.Type == "police car" ? .1f : -o.Def.Size.Z / 2 + 1.2f), n == 0 ? new Color(1, .06f, .04f) : new Color(.08f, .2f, 1), 5, 8, .25f); i.Lamps[n].Turn = n + 1; } Beam(i, o); break;
                case "campfire": Fx.Fire(i.Fx.transform, new Vector3(0, .12f, 0), 1); AddLamp(i, new Vector3(0, .65f, 0), new Color(1, .43f, .12f), 7, 10, .45f, true); break;
                case "candle": Fx.Candle(i.Fx.transform, new Vector3(0, .165f, 0)); AddLamp(i, new Vector3(0, .26f, 0), new Color(1, .55f, .2f), .35f, 3.5f, .5f, true); break;
                case "fountain": Fx.Spray(i.Fx.transform, new Vector3(0, 1.72f, 0)); break;
                case "waterfall": Fx.Mist(i.Fx.transform, new Vector3(0, .4f, -.5f)); break;
                case "volcano": Fx.Smoke(i.Fx.transform, new Vector3(0, 13.2f, 0), 5.5f, 5); AddLamp(i, new Vector3(0, 15f, 0), new Color(1, .32f, .06f), 60, 30, .35f, true); break;
                case "factory": foreach (float x in new[] { -5.5f, -2.5f }) Fx.Smoke(i.Fx.transform, new Vector3(x, 11.6f, 4.2f), 2.2f, 4); AddLamp(i, new Vector3(3.5f, 4.2f, -6.6f), new Color(1, .82f, .55f), 7, 9, 0); break;
                case "castle": foreach (int s in new[] { -1, 1 }) AddLamp(i, new Vector3(s * 2.6f, 3.1f, -10.2f), new Color(1, .5f, .16f), 9, 11, .1f, true); break;
                case "cottage": Fx.Smoke(i.Fx.transform, new Vector3(1.6f, 5.0f, .6f), .7f, 3); AddLamp(i, new Vector3(0, 2.1f, -3.3f), new Color(1, .62f, .28f), 3, 6, 0, true); break;
                case "coffee shop": AddLamp(i, new Vector3(0, 2.3f, -4.0f), new Color(1, .76f, .45f), 4, 6, 0); break;
                case "metro station": AddLamp(i, new Vector3(0, 2.5f, -1.5f), new Color(.92f, .96f, 1), 5, 7, .15f); break;
                case "station": foreach (int s in new[] { -1, 1 }) AddLamp(i, new Vector3(s * 5, 3.4f, -6.4f), new Color(1, .84f, .6f), 7, 9, 0); break;
                case "stadium": foreach (int s in new[] { -1, 1 }) AddLamp(i, new Vector3(s * 14, 12, 0), new Color(.95f, .97f, 1), 90, 34, 0); break;
                case "carousel": AddLamp(i, new Vector3(0, 3.0f, 0), new Color(1, .8f, .5f), 9, 9, .1f); break;
                case "ferris wheel": AddLamp(i, new Vector3(0, 8.3f, -2f), new Color(.7f, .8f, 1), 12, 13, 0); break;
                case "pirate ship": AddLamp(i, new Vector3(0, 5.2f, 9f), new Color(1, .6f, .25f), 5, 9, 0, true); break;
                case "treasure chest": AddLamp(i, new Vector3(0, 1.0f, -.4f), new Color(1, .75f, .25f), .8f, 3, .4f); break;
                case "watchtower": AddLamp(i, new Vector3(0, 11.2f, 0), new Color(1, .55f, .2f), 8, 11, .1f, true); break;
                case "dragon": Fx.Fire(i.Fx.transform, new Vector3(0, 3.6f, -4.7f), .55f); AddLamp(i, new Vector3(0, 3.6f, -5.2f), new Color(1, .43f, .12f), 4, 8, .4f, true); break;
                case "house": Fx.Smoke(i.Fx.transform, new Vector3(1.2f, 4.45f, .6f), .8f, 4); break;
                case "lamp": AddLamp(i, new Vector3(0, .40f, 0), new Color(1, .72f, .42f), 1.5f, 6, .25f); break;
                case "streetlight": AddLamp(i, new Vector3(0, 3.05f, 0), new Color(1, .74f, .42f), 13, 13, 0); break;
                case "tv": AddLamp(i, new Vector3(0, .4f, -.45f), new Color(.45f, .65f, 1), .7f, 4, .15f, true); break;
                default: if (o.Def.Vehicle && o.Type != "bicycle") Beam(i, o); break;
            }
        }

        /// <summary>Headlights.</summary>
        static void Beam(Item i, SceneObject o) { AddLamp(i, new Vector3(0, .55f, -o.Def.Size.Z / 2 - 1.3f), new Color(1, .9f, .72f), 2.6f, 5, 0); i.Lamps[i.Lamps.Count - 1].Halo = false; }

        /// <summary>Length of one piece of the things that are built from repeated pieces; 0 for everything else.</summary>
        static float Tile(string type) => type == "walkway" || type == "railway" ? 1 : type == "fence" ? 2 : type == "wall" ? 3 : type == "castle wall" ? 6 : 0;

        /// <summary>A water surface. Form 0 is round, 1 a lake, 2 a river, 3 a rectangular pool.</summary>
        Transform Water(Transform p, int form, float w, float d, float y, bool shore)
        {
            string key = $"Water {form} {w} {d} {shore}"; if (!materials.TryGetValue(key, out var m)) { m = new Material(waterMat) { name = key }; m.SetVector("_Size", new Vector4(w, d, 0, 0)); m.SetFloat("_Form", form); m.SetFloat("_Shore", shore ? 1 : 0); if (!shore) m.SetColor("_BaseColor", form == 3 ? new Color(.10f, .42f, .55f) : new Color(.10f, .32f, .40f)); materials[key] = m; }
            var g = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer)) { layer = 4 }; g.transform.SetParent(p, false); g.transform.localPosition = Vector3.up * y; g.GetComponent<MeshFilter>().sharedMesh = Nature.Water(w, d, form == 0); g.GetComponent<MeshRenderer>().sharedMaterial = m; return g.transform;
        }

        /// <summary>Adds a part that keeps turning around an axis, so many degrees a second.</summary>
        Transform Turning(Item i, string model, Vector3 at, Vector3 axis, float speed)
        {
            var hub = new GameObject("Turning").transform; hub.SetParent(i.Pivot, false); hub.localPosition = at; var m = Model(model); if (m != null) Instantiate(m, hub, false); i.Spin.Add((hub, axis, speed)); return hub;
        }

        static void AddLamp(Item i, Vector3 at, Color c, float power, float range, float day, bool flicker = false)
        {
            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(i.Fx.transform, false); l.transform.localPosition = at; l.type = LightType.Point; l.color = c; l.range = range; l.shadows = LightShadows.None; l.intensity = 0;
            l.enabled = false; i.Lamps.Add(new Lamp { L = l, Power = power, Day = day, Flicker = flicker, Seed = i.Pos.x * 3 + i.Pos.z * 7 });
        }

        /// <summary>Turns the model inside its box so the tipped object still rests on its base point.</summary>
        static void SetPose(Item i, SceneObject o)
        {
            var z = Catalog.Get(o.Type).WithFloors(o.Floors).Size;
            switch (o.Pose)
            {
                case Pose.UpsideDown: i.Pivot.localRotation = Quaternion.Euler(180, 0, 0); i.Pivot.localPosition = new Vector3(0, z.Y, 0); break;
                case Pose.OnSide: i.Pivot.localRotation = Quaternion.Euler(0, 0, 90); i.Pivot.localPosition = new Vector3(z.Y / 2, z.X / 2, 0); break;
                case Pose.OnBack: i.Pivot.localRotation = Quaternion.Euler(90, 0, 0); i.Pivot.localPosition = new Vector3(0, z.Z / 2, -z.Y / 2); break;
                default: i.Pivot.localRotation = Quaternion.identity; i.Pivot.localPosition = Vector3.zero; break;
            }
            i.Base = i.Pivot.localPosition;
        }

        public void Sync(SceneState state)
        {
            alive.Clear();
            foreach (var o in state.Objects)
            {
                alive.Add(o.Id); var key = new Built(o); var pos = V(o.Position); var rot = Quaternion.Euler(0, o.Yaw, 0); Transform old = null;
                if (items.TryGetValue(o.Id, out var item) && !item.Key.Equals(key)) { old = item.Key.Type == o.Type ? item.T : null; Remove(item); items.Remove(o.Id); }
                if (item == null || !items.ContainsKey(o.Id))
                {
                    var root = new GameObject(o.Name).transform; root.SetParent(transform, false); var pivot = new GameObject("Model").transform; pivot.SetParent(root, false);
                    float depth = item != null ? item.Depth : 0; item = new Item { T = root, Pivot = pivot, Key = key, Pos = pos, Rot = rot, Depth = depth }; Fill(item, o); SetPose(item, o); float wide = o.Def.Stretches && !o.Def.Road && !o.Def.Water ? o.Width : 1; pivot.localScale = new Vector3(1, 1, wide);
                    item.Near = pivot.GetComponentsInChildren<Renderer>(); item.Sparks = item.Fx.GetComponentsInChildren<ParticleSystem>();
                    // A changed object stays where it was; a new one grows out of the ground.
                    if (old != null) { root.SetPositionAndRotation(old.position, old.rotation); root.localScale = old.localScale; } else { root.SetPositionAndRotation(pos + Vector3.up * (o.Def.Flat ? 0 : 0.25f), rot); root.localScale = Vector3.one * 0.01f; }
                    items[o.Id] = item;
                }
                var scale = Vector3.one * o.Scale; float sink = o.Sunk / o.Scale; if (item.Pos != pos || item.Rot != rot || item.Scale != scale || item.Sink != sink) item.Still = false;
                item.Pos = pos; item.Rot = rot; item.Scale = scale; item.Sink = sink; var size = o.Size; item.Size = Mathf.Max(size.X, size.Y, size.Z);
                if (item.Color != o.Color) Paint(item, o.Color);
            }
            gone.Clear(); foreach (var id in items.Keys) if (!alive.Contains(id)) gone.Add(id);
            foreach (var id in gone) { var i = items[id]; i.Scale = Vector3.zero; i.Still = false; dying.Add(i); items.Remove(id); }
            if (Air != null) Air.Show(state);
        }
        readonly HashSet<int> alive = new HashSet<int>(); readonly List<int> gone = new List<int>();

        Transform frame; Material frameGood, frameBad;
        /// <summary>Draws a frame on the ground around the chosen object: light when it can stand there, red when it can't.</summary>
        public void Mark(SceneObject o, bool fits)
        {
            if (frame == null)
            {
                if (o == null) return; frame = new GameObject("Frame").transform; frame.SetParent(transform, false); Material M(Color c) { var m = new Material(surface); m.SetColor("_BaseColor", Color.black); m.SetColor("_Glow", c); return m; } frameGood = M(new Color(.95f, .95f, .9f) * 1.6f); frameBad = M(new Color(1, .09f, .05f) * 2.2f);
                for (int k = 0; k < 4; k++) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(frame, false); g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; }
            }
            frame.gameObject.SetActive(o != null); if (o == null) return;
            var z = o.Size; float w = z.X / 2 + .15f, d = z.Z / 2 + .15f, thick = Mathf.Clamp(Mathf.Max(z.X, z.Z) * .012f, .025f, .14f); frame.SetPositionAndRotation(V(o.Position) + Vector3.up * (.03f + thick / 2), Quaternion.Euler(0, o.Yaw, 0));
            for (int k = 0; k < 4; k++) { var c = frame.GetChild(k); bool side = k < 2; float s = k % 2 == 0 ? 1 : -1; c.localPosition = side ? new Vector3(s * w, 0, 0) : new Vector3(0, 0, s * d); c.localScale = side ? new Vector3(thick, thick, 2 * d + thick) : new Vector3(2 * w + thick, thick, thick); c.GetComponent<Renderer>().sharedMaterial = fits ? frameGood : frameBad; }
        }

        static void Remove(Item i) { i.T.gameObject.SetActive(false); Destroy(i.T.gameObject); }

        /// <summary>Finishes all animations at once.</summary>
        public void Snap()
        {
            foreach (var i in items.Values) { i.T.SetPositionAndRotation(i.Pos, i.Rot); i.T.localScale = i.Scale; i.Depth = i.Sink; Lower(i); i.Still = true; }
            foreach (var i in dying) Remove(i);
            dying.Clear();
        }

        void Update()
        {
            float k = 1 - Mathf.Exp(-12 * Time.deltaTime);
            foreach (var i in items.Values) { if (!i.Still) Ease(i, k); if (i.Spin.Count > 0 && i.Look > 0) Turn(i); }
            if (Air != null && Time.frameCount % 5 == 0) Levels();
            for (int n = dying.Count - 1; n >= 0; n--)
            {
                Ease(dying[n], k);
                if (dying[n].T.localScale.x < 0.02f) { Remove(dying[n]); dying.RemoveAt(n); }
            }
            if (Air != null && glow != null) Shine();
        }

        /// <summary>Lamps, glowing materials, the traffic light cycle, and the list of lamps the volumetric pass draws halos for.</summary>
        void Shine()
        {
            float on = Air.Lamps; glow.SetColor("_Glow", new Color(1, .72f, .38f) * Mathf.Lerp(.35f, 7f, on)); tail.SetColor("_Glow", new Color(1, .03f, .02f) * Mathf.Lerp(.05f, 3.2f, on));
            float t = Time.time % 12; int phase = t < 5 ? 0 : t < 10 ? 2 : 1; if (phase != signal) { signal = phase; red.SetColor("_Glow", new Color(1, .05f, .02f) * (phase == 0 ? 7 : .05f)); amber.SetColor("_Glow", new Color(1, .5f, .03f) * (phase == 1 ? 6 : .05f)); green.SetColor("_Glow", new Color(.05f, 1, .35f) * (phase == 2 ? 5 : .05f)); }
            float beat = Mathf.Repeat(Time.time * 1.6f, 1), left = beat < .5f && beat % .18f < .1f ? 1 : 0, right = beat >= .5f && (beat - .5f) % .18f < .1f ? 1 : 0; siren.SetColor("_Glow", new Color(1, .04f, .03f) * (.1f + 9 * left)); sirenBlue.SetColor("_Glow", new Color(.05f, .16f, 1) * (.1f + 11 * right));
            int count = 0; var eye = Air.Cam.transform.position; lamps.Clear(); lit.Clear(); int most = ScreenEffects.Quality == 0 ? 16 : ScreenEffects.Quality == 1 ? 32 : 64;
            foreach (var i in items.Values) foreach (var l in i.Lamps)
            {
                float f = l.Flicker ? .78f + .44f * Mathf.PerlinNoise(Time.time * 5 + l.Seed, l.Seed) : 1, power = l.Power * Mathf.Lerp(l.Day, 1, on) * f; if (l.Turn == 1) power *= left; else if (l.Turn == 2) power *= right; else if (l.Turn == 3) l.L.transform.localRotation = Quaternion.Euler(9, Time.time * 28 + l.Seed, 0);
                if (power > .01f) { l.L.intensity = power; lit.Add((l, Mathf.Max(0, (l.L.transform.position - eye).magnitude - l.L.range))); } else if (l.L.enabled) l.L.enabled = false;
            }
            // Only the nearest lamps light their surroundings; the glow of the others is part of their material.
            lit.Sort(Nearest); for (int n = 0; n < lit.Count; n++) { var l = lit[n].Item1; bool use = n < most; if (l.L.enabled != use) l.L.enabled = use; if (use && l.Power > 1 && l.Halo) lamps.Add((l.L, lit[n].Item2)); }
            for (; count < Mathf.Min(16, lamps.Count); count++) { var l = lamps[count].Item1; var p = l.transform.position; lampPos[count] = new Vector4(p.x, p.y, p.z, l.range * .7f); var c = l.color.linear * l.intensity; lampCol[count] = new Vector4(c.r, c.g, c.b) * Halo; }
            Shader.SetGlobalVectorArray("_LampPos", lampPos); Shader.SetGlobalVectorArray("_LampCol", lampCol); Shader.SetGlobalInteger("_LampCount", count);
        }
        readonly List<(Light, float)> lamps = new List<(Light, float)>(); readonly List<(Lamp, float)> lit = new List<(Lamp, float)>(); static readonly System.Comparison<(Lamp, float)> Nearest = (a, b) => a.Item2.CompareTo(b.Item2);

        /// <summary>
        /// What is far away is drawn with less: a building becomes a box with painted windows, and things too small to be seen are left out.
        /// This is what keeps a city of a hundred buildings moving.
        /// </summary>
        void Levels()
        {
            var eye = Air.Cam.transform.position; float reach = (ScreenEffects.Quality == 0 ? .6f : ScreenEffects.Quality == 1 ? 1 : 1.6f) * Mathf.Tan(30 * Mathf.Deg2Rad) / Mathf.Tan(Air.Cam.fieldOfView * .5f * Mathf.Deg2Rad);
            foreach (var i in items.Values)
            {
                float far = (i.Pos - eye).magnitude - i.Size * .5f, show = (30 + i.Size * 75) * reach, swap = 48 * reach; float slack = i.Look > 0 ? 1.06f : 1; float look = far > show * slack ? 0 : i.Far != null && far > swap * (i.Look == .5f ? 1 : 1.08f) ? .5f : 1;
                if (look != i.Look)
                {
                    i.Look = look; foreach (var r in i.Near) if (r != null) { if (i.Far == null) r.enabled = look > 0; else if (r == i.Far) { r.enabled = look > 0; r.shadowCastingMode = look == 1 ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On; } else r.enabled = look == 1; }
                }
                foreach (var p in i.Sparks) if (p != null) { bool on = far < 60 + i.Size * 12; if (p.gameObject.activeSelf != on) p.gameObject.SetActive(on); }
            }
        }

        static void Turn(Item i)
        {
            foreach (var s in i.Spin) s.t.localRotation = Quaternion.AngleAxis(Time.time * s.speed, s.axis); if (i.Hang != null) foreach (var c in i.Hang) c.rotation = i.Pivot.rotation; // the cabins stay upright
        }

        static void Lower(Item i) { i.Pivot.localPosition = i.Base + Vector3.down * i.Depth; i.Fx.transform.localPosition = Vector3.down * i.Depth; }

        static void Ease(Item i, float k)
        {
            i.T.SetPositionAndRotation(Vector3.Lerp(i.T.position, i.Pos, k), Quaternion.Slerp(i.T.rotation, i.Rot, k));
            i.T.localScale = Vector3.Lerp(i.T.localScale, i.Scale, k); if (i.Depth != i.Sink) { i.Depth = Mathf.Lerp(i.Depth, i.Sink, k); if (Mathf.Abs(i.Depth - i.Sink) < .002f) i.Depth = i.Sink; Lower(i); } else if (i.Sink > 0) Lower(i);
            if ((i.T.position - i.Pos).sqrMagnitude < 1e-6f && (i.T.localScale - i.Scale).sqrMagnitude < 1e-7f && Quaternion.Angle(i.T.rotation, i.Rot) < .02f && i.Depth == i.Sink) { i.T.SetPositionAndRotation(i.Pos, i.Rot); i.T.localScale = i.Scale; i.Still = true; }
        }
    }

    /// <summary>Remembers which material slots a model was made with, so it can be recoloured.</summary>
    public sealed class SlotNames : MonoBehaviour { public string[] Names; }
}
