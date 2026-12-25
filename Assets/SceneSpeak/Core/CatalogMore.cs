using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>The second hundred object types: paths, buildings, vehicles, park, farm, furniture and animals, with their collision shapes.</summary>
    public static partial class Catalog
    {
        static ObjectType Shape(ObjectType t, params SolidBox[] solids) { t.Solids = solids; return t; }
        static ObjectType Top(ObjectType t, float y, float w, float d, float z = 0) { t.SurfaceY = y; t.SurfaceW = w; t.SurfaceD = d; t.SurfaceZ = z; return t; }

        static void More()
        {
            // ---- paths and streets ----
            var t = Add("walkway", 4, .03f, 1.6f, "light gray", true, "path", "pathway", "footpath", "foot path", "sidewalk", "side walk", "walk way", "pavement", "driveway", "drive way", "trail", "garden path", "stone path", "alley");
            t.Flat = t.Stretches = t.Path = true;
            t = Add("crosswalk", 2.4f, .012f, 2 * ObjectType.Lane - .3f, "white", false, "zebra crossing", "pedestrian crossing", "cross walk"); t.Flat = t.OnRoads = true;
            t = Add("railway", 12, .26f, 2.5f, "brown", true, "train track", "train tracks", "railroad", "rail track", "railway track", "railway line", "rails", "tracks"); t.Flat = t.Stretches = true;
            Add("mailbox", .24f, 1.15f, .45f, "blue", false, "mail box", "postbox", "post box", "letterbox", "letter box");
            Shape(Add("bus stop", 3, 2.5f, 1.4f, "blue", false, "bus shelter", "busstop", "bus station"), B(0, 2.3f, 0, 3, .2f, 1.4f), B(0, 0, .62f, 2.9f, 2.3f, .1f), B(-1.42f, 0, 0, .1f, 2.3f, 1.2f), B(1.42f, 0, 0, .1f, 2.3f, 1.2f), B(0, 0, .38f, 1.9f, .47f, .34f)).Clearance = 2.2f;
            Shape(Add("billboard", 5, 5, .65f, "red", false, "advertisement", "ad board", "advertising board"), B(-1.6f, 0, .12f, .24f, 2.2f, .24f), B(1.6f, 0, .12f, .24f, 2.2f, .24f), B(0, 2.1f, -.1f, 5, 2.9f, .45f)).Clearance = 2;
            Add("barrier", 1.6f, 1.1f, .55f, "orange", false, "road barrier", "roadblock", "road block", "barricade", "traffic barrier", "construction barrier");
            Shape(Add("flagpole", 1.7f, 6, .36f, "red", false, "flag", "flag pole"), B(-.6f, 0, 0, .36f, 6, .36f), B(.1f, 4.7f, 0, 1.5f, 1.2f, .3f));
            Add("phone booth", .9f, 2.4f, .9f, "red", false, "telephone booth", "phone box", "telephone box", "telephone", "payphone");
            Add("parking meter", .2f, 1.3f, .15f, "gray", false, "parking machine");
            Add("dumpster", 2, 1.4f, 1.25f, "dark green", false, "garbage container", "trash container", "waste container", "skip bin");
            Add("vending machine", 1, 1.9f, .8f, "red", false, "soda machine", "drinks machine", "snack machine", "coke machine");

            // ---- garden, park and playground ----
            Add("flower bed", 2, .5f, .8f, "pink", false, "flowerbed", "flower garden", "flower box", "planter", "garden bed", "flower patch");
            Top(Shape(Add("picnic table", 1.8f, .75f, 1.6f, "brown", true, "picnic bench", "garden table", "outdoor table"), B(0, .3f, 0, 1.8f, .45f, .8f), B(0, 0, -.67f, 1.8f, .46f, .3f), B(0, 0, .67f, 1.8f, .46f, .3f)), .745f, 1.8f, .78f).FocusPoint = true;
            Shape(Add("swing set", 3, 2.2f, 1.6f, "red", false, "swing", "swingset", "playground swing"), B(-1.38f, 0, 0, .24f, 2.2f, 1.6f), B(1.38f, 0, 0, .24f, 2.2f, 1.6f), B(0, 2.05f, 0, 3, .15f, .1f), B(-.62f, .4f, 0, .5f, 1.7f, .22f), B(.62f, .4f, 0, .5f, 1.7f, .22f));
            Shape(Add("slide", .7f, 2, 2.9f, "yellow", false, "playground slide", "water slide"), B(0, 0, .9f, .7f, 2, 1), B(0, 0, .1f, .7f, 1.1f, .7f), B(0, 0, -.85f, .7f, .6f, 1.2f));
            Add("seesaw", .3f, 1, 3, "red", false, "see saw", "teeter totter");
            Top(Shape(Add("sandbox", 2, .35f, 2, "blue", true, "sand box", "sandpit", "sand pit"), B(0, 0, 0, 2, .17f, 2), B(-.93f, 0, 0, .14f, .28f, 2), B(.93f, 0, 0, .14f, .28f, 2), B(0, 0, -.93f, 2, .28f, .14f), B(0, 0, .93f, 2, .28f, .14f)), .17f, 1.7f, 1.7f);
            Top(Add("trampoline", 2.9f, .8f, 2.9f, "blue", true), .8f, 1.7f, 1.7f);
            Add("statue", 1, 3, 1, "light gray", false, "sculpture", "monument", "bust");
            Add("well", 1.6f, 2.4f, 1.5f, "brown", false, "water well", "wishing well", "stone well");
            Shape(Add("bridge", 2.6f, 1.8f, 7, "brown", false, "footbridge", "foot bridge", "wooden bridge"), Deck());
            Shape(Add("palm tree", 3.4f, 5, 3.4f, "green", false, "palm", "palmtree", "coconut tree", "date palm"), B(.15f, 0, 0, .7f, 3.4f, .45f), B(0, 3.3f, 0, 3.4f, 1.7f, 3.4f)).Clearance = 3.2f;
            Shape(Add("pine tree", 2.4f, 5, 2.4f, "dark green", false, "pine", "fir", "fir tree", "conifer", "spruce", "evergreen", "cedar", "cypress"), B(0, 0, 0, .4f, .7f, .4f), B(0, .6f, 0, 2.4f, 2.2f, 2.4f), B(0, 2.8f, 0, 1.4f, 2.2f, 1.4f));
            Shape(Add("christmas tree", 1.6f, 2.6f, 1.6f, "dark green", false, "xmas tree", "decorated tree"), B(0, 0, 0, .5f, .4f, .5f), B(0, .4f, 0, 1.6f, 1, 1.6f), B(0, 1.4f, 0, .9f, 1.2f, .9f)).Clearance = .39f;
            Shape(Add("umbrella", 2.4f, 2.4f, 2.4f, "red", false, "parasol", "beach umbrella", "sun umbrella", "patio umbrella", "sunshade"), B(0, 0, 0, .5f, .1f, .5f), B(0, .1f, 0, .08f, 1.7f, .08f), B(0, 1.7f, 0, 2.4f, .7f, 2.4f)).Clearance = 1.68f;
            Top(Shape(Add("lounger", .65f, .9f, 1.8f, "blue", true, "sun lounger", "beach chair", "deck chair", "deckchair", "sunbed", "sun bed", "lounge chair", "beach bed", "chaise longue", "sun chair"), B(0, 0, -.27f, .65f, .39f, 1.26f), B(0, 0, .63f, .65f, .9f, .54f)), .39f, .6f, 1.2f, -.27f);
            Add("grill", 1.1f, 1.1f, .56f, "black", false, "barbecue", "bbq", "barbeque", "bbq grill");
            Shape(Add("basketball hoop", 1.8f, 3.7f, 1.3f, "red", false, "basketball net", "basketball goal", "basket ball hoop", "hoop", "basketball ring"), B(0, 0, .45f, .9f, .2f, .35f), B(0, 0, .4f, .16f, 3.1f, .26f), B(0, 2.55f, -.05f, 1.8f, 1.1f, .3f), B(0, 2.25f, -.38f, .52f, .5f, .52f)).Clearance = 2.2f;
            Shape(Add("goal", 3, 2, 1.1f, "white", false, "soccer goal", "football goal", "goal post", "goalpost", "goal posts", "soccer net", "football net"), B(-1.46f, 0, 0, .1f, 2, 1.1f), B(1.46f, 0, 0, .1f, 2, 1.1f), B(0, 1.9f, -.5f, 3, .1f, .1f), B(0, 0, .4f, 3, .5f, .3f));

            // ---- farm ----
            Add("scarecrow", 1.2f, 1.75f, .4f, "blue", false, "scare crow");
            Add("hay bale", 1.1f, 1, 1, "yellow", false, "hay", "haystack", "hay stack", "bale of hay", "straw bale", "bale", "straw");
            Add("wheelbarrow", .62f, .6f, 1.45f, "green", false, "wheel barrow", "barrow", "garden cart");
            Add("ladder", .5f, 2.4f, .65f, "yellow", false, "step ladder", "stepladder");

            // ---- buildings and landmarks ----
            Add("shop", 7, 4.2f, 6.2f, "beige", false, "store", "market", "supermarket", "grocery store", "grocery", "bakery", "boutique", "convenience store", "mini market", "pharmacy", "mall");
            Shape(Add("church", 6, 11.3f, 10, "white", false, "chapel", "cathedral"), B(0, 0, 1, 6, 7.4f, 7.9f), B(0, 0, -3.8f, 2.8f, 11.3f, 2.9f));
            Shape(Add("mosque", 9.8f, 12, 8, "beige", false, "masjid"), B(0, 0, .5f, 8.2f, 4.7f, 7.6f), B(0, 4.7f, .8f, 5.2f, 5, 5.2f), B(-4.3f, 0, -3.3f, 1.3f, 12, 1.3f), B(4.3f, 0, -3.3f, 1.3f, 12, 1.3f));
            Add("barn", 7.2f, 6.8f, 9, "dark red", false, "farm house", "stable", "farm building");
            Shape(Add("lighthouse", 4, 12, 4, "red", false, "light house"), B(0, 0, 0, 4, 1.2f, 4), B(0, 1.2f, 0, 3, 10.8f, 3));
            Add("school", 12, 6.6f, 8, "orange", false, "schoolhouse", "high school", "primary school", "university", "college", "academy");
            Add("hospital", 10, 9, 8.2f, "white", false, "clinic", "medical center", "medical centre");
            Shape(Add("gas station", 8, 4.6f, 6, "red", false, "petrol station", "fuel station", "gasoline station", "service station", "filling station", "gas pump"), B(0, 0, 2.2f, 7.8f, 3.35f, 1.7f), B(0, 3.95f, -.6f, 8, .7f, 4.7f), B(-2.7f, 0, -.6f, .34f, 4, .34f), B(2.7f, 0, -.6f, .34f, 4, .34f), B(-1.6f, 0, -.6f, 1.6f, 1.7f, .8f), B(1.6f, 0, -.6f, 1.6f, 1.7f, .8f));
            Shape(Add("windmill", 5.6f, 8.4f, 3.4f, "white", false, "wind mill"), B(0, 0, .05f, 3.1f, 5.4f, 3), B(0, 5.2f, -.1f, 2.3f, 1.3f, 2.6f), B(0, 2.7f, -1.45f, 5.6f, 5.7f, .2f));
            Shape(Add("wind turbine", 6, 11.5f, 1.9f, "white", false, "turbine", "wind generator"), B(0, 0, 0, 1.2f, .2f, 1.2f), B(0, .2f, 0, .6f, 7.6f, .6f), B(0, 7.6f, .1f, .6f, .8f, 1.6f), B(0, 4.6f, -.63f, 6, 6.9f, .2f));
            Shape(Add("water tower", 3, 8, 3, "light gray", false, "water tank", "watertower"), B(0, 4.6f, 0, 3, 3.4f, 3), B(0, 0, 0, .3f, 4.6f, .3f), B(-1.2f, 0, -.7f, .3f, 4.6f, .3f), B(1.2f, 0, -.7f, .3f, 4.6f, .3f), B(-1.2f, 0, .7f, .3f, 4.6f, .3f), B(1.2f, 0, .7f, .3f, 4.6f, .3f)).Clearance = 4.4f;
            Shape(Add("pyramid", 11.4f, 7.6f, 11.4f, "beige", false, "egyptian pyramid", "great pyramid"), Enumerable.Range(0, 8).Select(i => B(0, i * .95f, 0, 11.4f - i * 1.42f, .95f, 11.4f - i * 1.42f)).ToArray());
            Add("solar panel", 1.6f, .85f, .95f, "blue", false, "solar cell", "photovoltaic panel");
            t = Add("wall", 3, 2.5f, .22f, "beige", false, "brick wall", "stone wall", "garden wall", "partition"); t.Stretches = true;
            Add("gate", 2, 1.35f, .16f, "brown", false, "entrance", "exit", "garden gate", "entrance gate", "fence gate");
            Add("door", 1, 2.1f, .16f, "brown", false, "doorway", "front door", "wooden door");
            Shape(Add("stairs", 1.25f, 2.4f, 2.4f, "light gray", false, "staircase", "stairway", "stair", "flight of stairs", "stair case"), Enumerable.Range(0, 8).Select(i => B(0, 0, -1.05f + i * .3f, 1.25f, .2f * (i + 1), .3f)).ToArray());

            // ---- vehicles ----
            foreach (var v in new[] { ("police car", 1.8f, 1.55f, 4f, "white", new[] { "cop car", "patrol car", "police cruiser", "police vehicle" }), ("taxi", 1.8f, 1.55f, 4f, "yellow", new[] { "cab", "taxi cab", "taxicab" }), ("van", 2.1f, 2.05f, 5f, "white", new[] { "minivan", "camper", "camper van", "delivery van", "minibus" }),
                ("ambulance", 2.1f, 2.5f, 5.4f, "white", new[] { "paramedic van" }), ("fire truck", 2.5f, 2.8f, 7.5f, "red", new[] { "fire engine", "firetruck", "fire brigade truck" }), ("bicycle", .5f, 1.05f, 1.7f, "red", new[] { "bike", "cycle", "push bike", "mountain bike" }), ("motorcycle", .7f, 1.1f, 2.05f, "red", new[] { "motorbike", "motor bike", "scooter", "moped", "motor cycle" }) })
                Add(v.Item1, v.Item2, v.Item3, v.Item4, v.Item5, false, v.Item6).Vehicle = true;
            Add("boat", 1.8f, 1, 4.3f, "brown", false, "rowboat", "row boat", "rowing boat", "canoe", "dinghy", "kayak", "fishing boat").Floats = true;
            Shape(Add("sailboat", 1.8f, 4.5f, 4.3f, "white", false, "yacht", "sail boat", "sailing boat", "ship"), B(0, 0, 0, 1.8f, 1.1f, 4.3f), B(0, 1.1f, 0, .4f, 3.4f, 3.8f)).Floats = true;
            Shape(Add("airplane", 9.4f, 3, 7.1f, "blue", false, "plane", "aeroplane", "jet", "aircraft", "air plane"), B(0, 0, .3f, 1.9f, 2, 6.5f), B(0, 1.85f, -.3f, 9.4f, .3f, 1.4f), B(0, 1.6f, 3.6f, 2.9f, 1.4f, .8f));
            Shape(Add("helicopter", 7, 3, 8.4f, "red", false, "chopper"), B(0, 0, -.7f, 1.9f, 2.6f, 3.4f), B(0, 1.4f, 2.4f, 1.2f, 1.6f, 3.9f), B(0, 2.75f, -.5f, 7, .2f, 7));
            Add("train", 2.4f, 3.1f, 8, "dark green", false, "locomotive", "steam train", "train engine", "railway engine");
            Add("rocket", 2.1f, 8, 2.1f, "red", false, "spaceship", "space ship", "spacecraft", "rocket ship", "space rocket", "missile", "space shuttle");
            Add("skateboard", .2f, .13f, .82f, "red", false, "skate board");

            // ---- furniture and rooms ----
            t = Top(Shape(Add("armchair", .92f, .98f, .88f, "dark green", true, "arm chair", "recliner", "easy chair", "throne"), B(0, 0, 0, .92f, .45f, .88f), B(0, .45f, .33f, .92f, .53f, .22f), B(-.38f, .45f, -.08f, .16f, .18f, .6f), B(.38f, .45f, -.08f, .16f, .18f, .6f)), .45f, .58f, .55f, -.08f); t.Seat = true;
            t = Top(Add("stool", .4f, .5f, .4f, "brown", true, "bar stool", "barstool", "footstool", "ottoman"), .5f, .28f, .28f); t.Seat = true;
            Add("wardrobe", 1.26f, 2.1f, .62f, "brown", true, "closet", "armoire");
            Add("nightstand", .5f, .54f, .46f, "white", true, "night stand", "bedside table", "side table", "end table", "bedside cabinet");
            Add("washing machine", .6f, .88f, .62f, "white", true, "washer", "laundry machine", "dishwasher", "tumble dryer", "dryer");
            Add("microwave", .5f, .3f, .39f, "light gray", true, "microwave oven", "toaster oven");
            Add("counter", 1.84f, .91f, .62f, "white", true, "kitchen counter", "countertop", "counter top", "kitchen island", "worktop", "bar", "bar counter", "reception", "reception desk", "checkout");
            Top(Shape(Add("bunk bed", 1, 1.8f, 2.1f, "light blue", true, "bunkbed", "double decker bed"), B(0, 0, 0, 1, .57f, 2.1f), B(0, 1.2f, 0, 1, .6f, 2.1f)), .57f, .8f, 1.9f);
            Add("crib", .72f, .95f, 1.3f, "white", false, "cot", "baby bed", "cradle", "baby crib");
            Add("fireplace", 1.6f, 1.2f, .54f, "beige", true, "fire place", "hearth", "mantelpiece").FocusPoint = true;
            Add("floor lamp", .45f, 1.7f, .45f, "beige", false, "standing lamp", "tall lamp");
            Add("clock", .54f, 2.1f, .36f, "brown", false, "grandfather clock", "wall clock");
            Top(Add("piano", 1.54f, 1.23f, .65f, "black", true, "upright piano", "grand piano"), 1.23f, 1.5f, .34f, .14f).FocusPoint = true;
            Add("guitar", .4f, 1.03f, .22f, "orange", false, "electric guitar", "acoustic guitar", "bass guitar");
            Add("whiteboard", 1.8f, 1.8f, .56f, "blue", false, "white board", "blackboard", "chalkboard", "black board", "chalk board").FocusPoint = true;
            Add("easel", .7f, 1.7f, .66f, "brown", false, "painting", "canvas", "art easel");
            Add("printer", .45f, .38f, .5f, "gray", false, "copier", "photocopier", "scanner");
            Add("speaker", .34f, 1, .36f, "black", true, "loudspeaker", "loud speaker", "stereo", "sound system");
            Top(Add("pool table", 2.4f, .85f, 1.3f, "green", true, "billiard table", "billiards table", "snooker table"), .825f, 2.1f, 1);

            // ---- small things ----
            Add("cake", .35f, .28f, .35f, "pink", false, "birthday cake"); Add("pizza", .4f, .035f, .4f, "orange", false, "food", "meal", "snack", "snacks", "dinner", "lunch"); Add("apple", .1f, .1f, .1f, "red", false, "fruit");
            Add("gift", .4f, .38f, .4f, "red", true, "present", "gift box", "christmas present"); Add("teddy bear", .4f, .5f, .34f, "brown", false, "teddy", "stuffed animal", "stuffed bear", "toy bear", "toy");
            Add("trophy", .24f, .33f, .17f, "gold", false, "award"); Add("globe", .34f, .44f, .34f, "blue", false, "world globe", "earth globe");

            // ---- animals and characters ----
            Add("horse", .6f, 1.75f, 2.1f, "brown", false, "pony", "stallion", "donkey"); Add("cow", .78f, 1.5f, 2.4f, "white", false, "bull", "ox", "cattle"); Add("pig", .48f, .8f, 1.06f, "pink", false, "hog", "piglet");
            Add("sheep", .52f, .92f, 1.3f, "white", false, "lamb", "goat", "ram"); Add("camel", .68f, 2.1f, 2.5f, "beige", false); Add("rabbit", .2f, .43f, .36f, "light gray", false, "bunny", "hare"); Add("penguin", .6f, .93f, .5f, "black", false); Add("elephant", 1.85f, 2.45f, 3.6f, "gray", false); Add("giraffe", .75f, 4.45f, 2.7f, "orange", false); Add("dinosaur", 1.4f, 3.3f, 5.3f, "green", false, "dino", "t rex", "trex", "tyrannosaurus"); Add("chicken", .22f, .44f, .4f, "white", false, "hen", "rooster");
            Add("duck", .2f, .33f, .42f, "brown", false, "duckling", "goose", "swan").Floats = true; Add("bird", .11f, .2f, .29f, "light blue", false, "pigeon", "parrot", "sparrow", "seagull"); Add("robot", .7f, 1.6f, .36f, "light gray", false, "android", "droid");

            // ---- what people asked for that was missing ----
            Add("tractor", 2.1f, 2.5f, 3.2f, "green", false, "farm tractor", "combine harvester", "harvester").Vehicle = true; Add("silo", 3.1f, 8, 3.2f, "light gray", false, "grain silo", "grain tower"); Add("kiosk", 2.5f, 2.9f, 2.9f, "red", false, "stall", "market stall", "food stand", "food stall", "snack bar", "ice cream stand", "lemonade stand", "booth", "newsstand");
            Add("towel", .8f, .025f, 1.7f, "blue", false, "beach towel", "picnic blanket"); Add("bucket", .32f, .43f, .32f, "gray", false, "pail"); Add("suitcase", .47f, .98f, .27f, "dark blue", false, "luggage", "baggage", "travel bag");
            Add("pumpkin", .5f, .46f, .5f, "orange", false, "squash"); Add("mushroom", .43f, .4f, .43f, "red", false, "toadstool"); Add("balloon", .34f, 1.83f, .34f, "red", true, "party balloon");

            foreach (var id in new[] { "tractor", "silo", "kiosk", "shop", "church", "mosque", "barn", "lighthouse", "school", "hospital", "gas station", "windmill", "wind turbine", "water tower", "pyramid", "palm tree", "pine tree", "christmas tree", "billboard", "bus stop", "statue", "well", "phone booth", "vending machine", "swing set", "slide", "seesaw", "sandbox", "trampoline", "goal", "basketball hoop", "umbrella", "picnic table", "flower bed", "dumpster", "stairs", "airplane", "helicopter", "rocket" }) Types[id].OffRoad = true;

            // Water carries what floats and nothing else.
            t = Types["pond"]; t.SurfaceY = .03f; t.SurfaceW = 5.2f; t.SurfaceD = 3.6f; t.Water = true;
            Types["fence"].Stretches = true;
            // The flat top of the deck, and the roofs of cars: a cat can sit there, but only when asked for.
            Top(Types["bridge"], .97f, 2.1f, 1); foreach (var (id, y, w, d, z) in new[] { ("car", 1.4f, 1.1f, 1.3f, .15f), ("van", 2.05f, 1.6f, 3, .4f), ("bus", 2.9f, 2, 6.5f, 0), ("truck", 2.7f, 2, 3.3f, .95f) }) { Top(Types[id], y, w, d, z); Types[id].Rooftop = true; }

            Wide();
            foreach (var g in Groups) foreach (var id in g.Ids) Types[id].Group = g.Name;
            foreach (var (id, w, d) in new[] { ("helicopter", 2.2f, 3f), ("pizza", .17f, .17f), ("cake", .17f, .17f), ("solar panel", .58f, .9f) }) { Types[id].FootW = w; Types[id].FootD = d; }
            foreach (var id in Groups[1].Ids.Concat(new[] { "bench", "streetlight", "sign", "bus stop", "billboard", "mailbox", "phone booth", "vending machine", "parking meter", "dumpster", "statue", "person", "traffic light", "barrier" })) Types[id].HasFront = id != "wind turbine" && id != "pyramid" && id != "water tower" && id != "tent";
            foreach (var id in Fronted) Types[id].HasFront = true;
            foreach (var x in Types.Values) x.Outdoor = x.Group != "Furniture" && x.Group != "Kitchen and bathroom" && x.Group != "Around the house" && x.Group != "Small things" && x.Group != "Shapes" && x.Group != "People and animals";
        }

        /// <summary>An arched deck in steps low enough to walk up, with a railing on both sides.</summary>
        static SolidBox[] Deck()
        {
            var l = new List<SolidBox>();
            for (int i = 0; i < 14; i++)
            {
                float z = -3.25f + i * .5f, top = .85f * (1 - z / 3.5f * (z / 3.5f)) + .12f; l.Add(B(0, 0, z, 2.5f, top, .5f));
                if (i % 2 == 0) foreach (var s in new[] { -1.22f, 1.22f }) l.Add(B(s, 0, z + .25f, .1f, top + .82f, 1));
            }
            return l.ToArray();
        }

        /// <summary>The object list as people browse it: by theme.</summary>
        public static readonly (string Name, string[] Ids)[] Groups =
        {
            ("Streets and paths", new[] { "street", "crossroad", "walkway", "crosswalk", "bridge", "railway", "streetlight", "traffic light", "sign", "bus stop", "billboard", "barrier", "bike rack", "parking meter", "mailbox", "hydrant", "phone booth", "dumpster", "vending machine", "flagpole" }),
            ("Buildings", new[] { "building", "house", "cottage", "shop", "coffee shop", "school", "hospital", "metro station", "station", "church", "mosque", "temple", "pagoda", "barn", "greenhouse", "factory", "warehouse", "stadium", "clock tower", "lighthouse", "gas station", "windmill", "wind turbine", "water tower", "crane", "solar panel", "tent", "igloo" }),
            ("Castles and legends", new[] { "castle", "castle wall", "watchtower", "ruins", "arch", "obelisk", "pyramid", "stonehenge", "cannon", "catapult", "knight", "dragon", "treasure chest" }),
            ("Walls and fences", new[] { "fence", "gate", "wall", "door", "stairs", "ladder" }),
            ("Vehicles", new[] { "car", "taxi", "police car", "bus", "truck", "van", "ambulance", "fire truck", "bicycle", "motorcycle", "boat", "sailboat", "airplane", "helicopter", "train", "rocket", "skateboard", "tractor", "sports car", "limousine", "jeep", "tram", "pirate ship" }),
            ("Nature", new[] { "tree", "pine tree", "palm tree", "christmas tree", "bush", "rock", "flower bed", "sunflower", "cactus", "reeds", "log", "stump", "crystal", "pond", "lake", "river", "waterfall", "hill", "mountain", "volcano", "cave", "iceberg", "campfire", "snowman", "mushroom" }),
            ("Parks and play", new[] { "bench", "picnic table", "fountain", "statue", "well", "swing set", "slide", "seesaw", "sandbox", "trampoline", "basketball hoop", "goal", "umbrella", "lounger", "grill", "kiosk", "swimming pool", "ferris wheel", "carousel" }),
            ("Farm", new[] { "scarecrow", "hay bale", "wheelbarrow", "silo", "pumpkin" }),
            ("Furniture", new[] { "table", "chair", "sofa", "armchair", "stool", "desk", "bed", "bunk bed", "crib", "shelf", "cabinet", "wardrobe", "nightstand" }),
            ("Kitchen and bathroom", new[] { "fridge", "stove", "sink", "counter", "microwave", "washing machine", "bathtub", "toilet" }),
            ("Around the house", new[] { "rug", "lamp", "floor lamp", "tv", "laptop", "printer", "speaker", "mirror", "fireplace", "clock", "piano", "guitar", "pool table", "whiteboard", "easel", "plant", "bin" }),
            ("Small things", new[] { "vase", "book", "cup", "plate", "bottle", "candle", "pillow", "cake", "pizza", "apple", "gift", "teddy bear", "trophy", "globe", "towel", "bucket", "suitcase", "balloon" }),
            ("People and animals", new[] { "person", "robot", "dog", "cat", "horse", "cow", "pig", "sheep", "camel", "chicken", "duck", "bird", "rabbit", "penguin", "elephant", "giraffe", "dinosaur" }),
            ("Shapes", new[] { "cube", "sphere", "cylinder", "cone" })
        };
    }
}
