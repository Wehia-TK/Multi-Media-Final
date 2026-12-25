using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>The third set of object types: landscape, castles and legends, and the larger things of a city.</summary>
    public static partial class Catalog
    {
        /// <summary>Boxes that get smaller towards the top: the collision shape of a hill or a mountain.</summary>
        static SolidBox[] Mound(float w, float h, float d, float topW, float topD, int n) => Enumerable.Range(0, n).Select(i => { float k = n == 1 ? 0 : i / (n - 1f); return B(0, i * h / n, 0, w + (topW - w) * k, h / n, d + (topD - d) * k); }).ToArray();
        static SolidBox[] Four(float x, float z, float w, float h, float y = 0) => new[] { B(-x, y, -z, w, h, w), B(x, y, -z, w, h, w), B(-x, y, z, w, h, w), B(x, y, z, w, h, w) };

        static void Wide()
        {
            // ---- landscape ----
            var t = Add("lake", 34, .03f, 24, "blue", false, "lagoon", "reservoir", "big pond", "large pond"); t.Flat = t.Water = true; t.SurfaceY = .03f; t.SurfaceW = 29; t.SurfaceD = 19.5f;
            t = Add("river", 12, .03f, 7, "blue", false, "stream", "creek", "canal", "brook"); t.Flat = t.Water = t.Stretches = true; t.SurfaceY = .03f; t.SurfaceW = 12; t.SurfaceD = 5;
            Shape(Add("waterfall", 13, 9.4f, 10, "gray", false, "water fall", "waterfalls", "cascade"), B(0, 0, 2.6f, 12.6f, 7.5f, 4.6f), B(0, 0, -2.6f, 11.6f, .9f, 4.8f));
            Shape(Add("mountain", 40, 22, 40, "gray", false, "mountain peak", "snowy mountain", "cliff", "peak"), Mound(38, 21, 38, 3, 3, 10));
            Top(Shape(Add("hill", 50, 6, 50, "green", true, "hilltop", "mound", "knoll", "plateau"), Mound(45, 6, 45, 22, 22, 20)), 6, 19.8f, 19.8f);
            Shape(Add("volcano", 30, 14, 30, "gray", false), Mound(28, 14, 28, 5, 5, 8));
            Shape(Add("cave", 8, 4.6f, 7, "gray", false, "cavern", "grotto"), B(-3.2f, 0, 0, 1.6f, 3.4f, 7), B(3.2f, 0, 0, 1.6f, 3.4f, 7), B(0, 0, 2, 5, 4, 3), B(0, 3.2f, -.5f, 5, 1.3f, 5));
            Add("cactus", 1.1f, 2.5f, .5f, "dark green", false, "cacti", "saguaro"); Add("log", 2.4f, .9f, .56f, "brown", false, "tree trunk", "fallen tree", "wooden log"); Add("stump", 1.1f, .52f, 1.1f, "brown", true, "tree stump").Seat = false;
            Add("reeds", .9f, 1.3f, .9f, "green", false, "reed", "cattail", "cattails", "bulrush", "tall grass"); Add("crystal", 1.7f, 2.2f, 1.6f, "purple", false, "gem", "gemstone", "amethyst", "crystals", "magic crystal"); Add("sunflower", .5f, 1.85f, .2f, "yellow", false);
            Add("iceberg", 9, 4.6f, 7, "white", false, "glacier", "ice berg").Floats = true;

            // ---- castles and legends ----
            t = Shape(Add("castle", 18, 16.5f, 18, "light gray", false, "fortress", "palace", "fort", "citadel", "stronghold"), B(0, 0, 8, 18, 5.6f, 1.8f), B(-8, 0, 0, 1.8f, 5.6f, 16), B(8, 0, 0, 1.8f, 5.6f, 16), B(-5.2f, 0, -8, 7.5f, 5.6f, 1.8f), B(5.2f, 0, -8, 7.5f, 5.6f, 1.8f), B(0, 0, -7.7f, 3, 6, 1.6f), B(0, 0, 2.2f, 8.6f, 9, 7.4f), B(0, 9, 3.2f, 4, 7.5f, 4),
                B(-7.4f, 5, -7.4f, 3.2f, 6, 3.2f), B(7.4f, 5, -7.4f, 3.2f, 6, 3.2f), B(-7.4f, 5, 7.4f, 3.2f, 6, 3.2f), B(7.4f, 5, 7.4f, 3.2f, 6, 3.2f));
            t = Add("castle wall", 6, 5, 1.6f, "light gray", false, "city wall", "fortress wall", "battlement", "battlements", "rampart", "ramparts", "stone rampart", "defensive wall"); t.Stretches = true;
            Shape(Add("watchtower", 4.4f, 13, 4.4f, "light gray", false, "watch tower", "castle tower", "stone tower", "wizard tower", "guard tower", "turret", "round tower"), B(0, 0, 0, 3.7f, 9, 3.7f), B(0, 7.8f, 0, 4.4f, 1.6f, 4.4f), B(0, 9.4f, 0, 2.4f, 3.6f, 2.4f));
            Shape(Add("cottage", 6.2f, 5, 5.4f, "brown", false, "thatched cottage", "thatched house", "medieval house", "farm cottage", "old house"), B(0, 0, 0, 5.6f, 2.5f, 5), B(0, 1.8f, 0, 6.2f, 2.6f, 4.6f));
            Add("temple", 10, 7.8f, 14, "white", false, "greek temple", "roman temple", "parthenon", "pantheon", "ancient temple", "shrine");
            Shape(Add("pagoda", 8, 13.4f, 8.6f, "red", false, "japanese temple", "chinese temple", "asian temple", "dojo"), B(0, 0, 0, 8, 4.2f, 8.2f), B(0, 4.2f, 0, 6, 4.4f, 6), B(0, 8.6f, 0, 4, 4.8f, 4));
            Shape(Add("igloo", 4.2f, 2.2f, 5.2f, "white", false, "ice house", "snow hut"), B(0, 0, .5f, 4, 1.4f, 4), B(0, 1.4f, .5f, 2.4f, .8f, 2.4f), B(0, 0, -2, 1.8f, 1, 1.2f));
            Shape(Add("ruins", 7.8f, 4.5f, 5.8f, "beige", false, "ruin", "ancient ruins", "old ruins", "ruined temple"), B(0, 0, 0, 7.8f, .2f, 5.8f), B(-3.1f, 0, 0, 1, 4.5f, 5.2f), B(-1, 0, -2.1f, .9f, 2, .9f), B(1, 0, -2.1f, .9f, 4, .9f), B(3.1f, 0, -2.1f, .9f, 1, .9f), B(3.1f, 0, 2.1f, .9f, 2.8f, .9f));
            Shape(Add("arch", 8.4f, 7.9f, 3.2f, "beige", false, "archway", "triumphal arch", "arc de triomphe", "stone arch"), B(-2.95f, 0, 0, 2.5f, 6, 3), B(2.95f, 0, 0, 2.5f, 6, 3), B(0, 5.9f, 0, 8.4f, 2, 3.2f)).Clearance = 4;
            Add("obelisk", 2, 9, 2, "beige", false, "stone pillar", "monolith"); Shape(Add("stonehenge", 12.4f, 4, 12.4f, "gray", false, "stone circle", "standing stones", "stone henge"), Enumerable.Range(0, 12).Where(k => k != 4 && k != 9).Select(k => B(5.6f * (float)Math.Cos(k * Math.PI / 6), 0, 5.6f * (float)Math.Sin(k * Math.PI / 6), 1.1f, 4, 1.1f)).ToArray());
            Add("cannon", 1.15f, 1.15f, 2.7f, "black", false, "artillery"); Add("catapult", 2.2f, 2.9f, 3.6f, "brown", false, "trebuchet", "siege engine"); Add("treasure chest", .95f, .8f, .75f, "brown", false, "treasure", "pirate chest", "chest of gold", "treasure box");
            Shape(Add("dragon", 9, 4.8f, 9, "dark green", false, "wyvern"), B(0, 0, 0, 2.6f, 3.2f, 8.8f), B(0, 2.4f, .3f, 9, 2.4f, 3)); Add("knight", 1, 1.95f, .7f, "light gray", false, "suit of armor", "suit of armour", "warrior", "soldier", "guard", "medieval knight");
            Shape(Add("pirate ship", 6.8f, 14, 20.5f, "brown", false, "galleon", "tall ship", "old ship", "sailing ship", "viking ship"), B(0, 0, 0, 5.4f, 4.4f, 18.4f), B(0, 4.4f, 0, 6.6f, 9.6f, 11)).Floats = true;

            // ---- more of the city ----
            Shape(Add("metro station", 5.6f, 3.8f, 7.8f, "red", false, "metro", "subway", "subway station", "underground station", "metro entrance", "subway entrance", "metro stop", "tube station", "underground entrance", "subway stop"), B(-2.3f, 0, .4f, .3f, 2.4f, 6.8f), B(1.75f, 0, .4f, .3f, 2.4f, 6.8f), B(-.3f, 0, 3.7f, 4.3f, 3, .3f), B(-.3f, 2.4f, .2f, 5, 1.4f, 7.7f), B(2.45f, 0, -3.3f, .7f, 3.8f, .3f)).Clearance = 2.4f;
            Shape(Add("station", 20.6f, 9.2f, 10.4f, "beige", false, "station building", "railway building", "central station", "train station building", "train terminal"), B(0, 0, 1.4f, 20.4f, 5.4f, 7.4f), B(0, 5.4f, .6f, 6.4f, 3.8f, 6.6f), B(0, 3.5f, -3.9f, 19.4f, .4f, 2.6f), B(0, 5.4f, 1.4f, 20.4f, 1.6f, 4)).Clearance = 0;
            Shape(Add("ferris wheel", 14.8f, 15.2f, 5, "blue", false, "big wheel", "observation wheel", "giant wheel"), B(0, 0, 0, 10, 1, 5), B(0, 1, 0, 9, 7.6f, 3.6f), B(0, 1.4f, 0, 14.8f, 13.8f, 1.7f));
            Add("carousel", 7.8f, 5.6f, 7.8f, "red", false, "merry go round", "merry-go-round", "roundabout ride");
            t = Shape(Add("stadium", 61, 14.4f, 50, "blue", false, "football arena", "soccer stadium", "arena", "sports arena", "football stadium", "soccer arena"), B(0, 0, 21.5f, 60, 11, 7), B(0, 0, -21.5f, 60, 11, 7), B(-26, 0, 0, 9, 11, 36), B(26, 0, 0, 9, 11, 36)); Top(t, .09f, 38, 25);
            Shape(Add("factory", 16.4f, 11.6f, 11.6f, "dark red", false, "plant building", "power plant", "industrial building", "mill"), B(0, 0, 0, 16.4f, 7.3f, 11.6f), B(-4.1f, 7.3f, 4.2f, 5, 4.3f, 2)); Add("warehouse", 14, 7.2f, 18, "light gray", false, "depot", "storage building", "hangar", "ware house");
            Shape(Add("coffee shop", 7.8f, 5, 6.8f, "brown", false, "coffee house", "coffeeshop", "coffee store", "tea house", "diner", "bistro", "coffee bar", "restaurant", "pizzeria", "bakery"), B(0, 0, .85f, 7.8f, 4.3f, 5.1f), B(3.2f, 4.3f, -.9f, 1.2f, .7f, 1), B(-1.3f, 0, -2.7f, 5, .9f, 1.3f));
            Shape(Add("clock tower", 4.6f, 20, 4.6f, "brown", false, "big ben", "bell tower", "clocktower"), B(0, 0, 0, 4.6f, 16, 4.6f), B(0, 16, 0, 3, 4, 3));
            Shape(Add("crane", 19.4f, 23, 3.4f, "yellow", false, "tower crane", "construction crane", "building crane"), B(-4.5f, 0, 0, 3.4f, .6f, 3.4f), B(-4.5f, .6f, 0, 1.6f, 18.4f, 1.6f), B(0, 18.6f, 0, 19.4f, 2, 1.8f), B(4.5f, 6.8f, 0, 2.4f, 2, 1)).Clearance = 6.5f;
            Add("greenhouse", 5, 3.4f, 8, "white", false, "glass house", "glasshouse", "green house", "conservatory"); Add("bike rack", 2.4f, .8f, .6f, "gray", false, "bicycle rack", "bike stand", "bicycle stand", "bike parking");
            t = Shape(Add("swimming pool", 12, 1, 7, "light blue", false, "pool", "outdoor pool", "lap pool"), B(0, 0, 0, 12, .16f, 7)); t.Water = true; t.SurfaceY = .16f; t.SurfaceW = 9.4f; t.SurfaceD = 4.6f;
            Add("tram", 2.46f, 3.42f, 14, "red", false, "streetcar", "trolley", "tramway", "metro train", "subway train", "light rail").Vehicle = true; Add("sports car", 1.9f, 1.2f, 4.4f, "red", false, "race car", "racing car", "supercar", "super car", "convertible", "ferrari", "lamborghini", "racecar").Vehicle = true;
            Add("limousine", 1.95f, 1.45f, 7.4f, "black", false, "limo", "stretch limo").Vehicle = true; Add("jeep", 1.95f, 1.9f, 4.2f, "dark green", false, "suv", "off road car", "offroader", "4x4", "off-roader").Vehicle = true;

            foreach (var id in new[] { "waterfall", "mountain", "hill", "volcano", "cave", "cactus", "crystal", "iceberg", "castle", "castle wall", "watchtower", "cottage", "temple", "pagoda", "igloo", "ruins", "obelisk", "stonehenge", "metro station", "station", "ferris wheel", "carousel", "stadium", "factory", "warehouse", "coffee shop", "clock tower", "crane", "greenhouse", "bike rack", "dragon", "swimming pool", "arch" }) Types[id].OffRoad = true;
        }

        /// <summary>Which of the new types have a side people come in at or look at.</summary>
        static readonly string[] Fronted = { "waterfall", "cave", "castle", "watchtower", "cottage", "temple", "pagoda", "igloo", "metro station", "station", "ferris wheel", "carousel", "stadium", "factory", "warehouse", "coffee shop", "clock tower", "greenhouse", "treasure chest", "knight" };
    }
}
