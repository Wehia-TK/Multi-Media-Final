using System;
using System.Collections.Generic;

namespace SceneSpeak.Core
{
    /// <summary>Size, collision shape and placement affordances of one kind of object.</summary>
    public sealed class ObjectType
    {
        public string Id;
        public Vec3 Size;
        public string Color;
        /// <summary>Height of the surface things can rest on; negative when nothing can.</summary>
        public float SurfaceY = -1;
        public float SurfaceW, SurfaceD, SurfaceZ;
        /// <summary>What actually touches the ground when that is less than the outline (a helicopter's skids); 0 means the outline.</summary>
        public float FootW, FootD;
        /// <summary>Free height underneath; 0 when nothing fits below.</summary>
        public float Clearance;
        /// <summary>Lies on the floor and never blocks other objects (a rug).</summary>
        public bool Flat;
        /// <summary>Seats turn towards the table, desk or TV they are placed beside.</summary>
        public bool Seat;
        public bool FocusPoint;
        /// <summary>Roads join end to end and carry vehicles in lanes.</summary>
        public bool Road, Vehicle;
        /// <summary>A walkway: may start at a road and end at a door, and nothing big stands on it.</summary>
        public bool Path;
        /// <summary>Painted on a road (a crosswalk).</summary>
        public bool OnRoads;
        public bool Water, Floats;
        /// <summary>Has a surface on top, but "with" and "to" never mean up there.</summary>
        public bool Rooftop;
        /// <summary>Has a front that should look at the road it stands beside.</summary>
        public bool HasFront;
        /// <summary>Theme it is listed under, and whether it belongs outside.</summary>
        public string Group; public bool Outdoor;
        /// <summary>Can be built with any number of floors.</summary>
        public bool HasFloors;
        public const float FloorHeight = 2.8f, GroundHeight = 3.4f, RoofHeight = 0.8f; public const int MaxFloors = 150;
        readonly Dictionary<int, ObjectType> tall = new Dictionary<int, ObjectType>();

        public static float HeightOf(int floors) => GroundHeight + (floors - 1) * FloorHeight + RoofHeight;

        public ObjectType WithFloors(int floors)
        {
            if (!HasFloors || floors <= 0) return this;
            if (tall.TryGetValue(floors, out var t)) return t;
            float h = HeightOf(floors);
            t = (ObjectType)MemberwiseClone(); t.Fresh(); t.HasFloors = false; t.Size = new Vec3(Size.X, h, Size.Z); t.SurfaceY = h;
            t.Solids = new[] { new SolidBox(new Vec3(0, h / 2, 0), t.Size * 0.5f) };
            return tall[floors] = t;
        }
        /// <summary>Can be made longer without getting wider.</summary>
        public bool Stretches;
        /// <summary>Stands on the ground beside roads and ponds, never on them, unless someone asks for exactly that.</summary>
        public bool OffRoad;
        readonly Dictionary<float, ObjectType> longer = new Dictionary<float, ObjectType>();

        public ObjectType WithLength(float times)
        {
            if (!Stretches || times <= 0 || times == 1) return this;
            if (longer.TryGetValue(times, out var t)) return t;
            t = (ObjectType)MemberwiseClone(); t.Fresh(); t.Size = new Vec3(Size.X * times, Size.Y, Size.Z); t.SurfaceW = SurfaceW * times;
            t.Solids = Array.ConvertAll(Solids, b => new SolidBox(new Vec3(b.Center.X * times, b.Center.Y, b.Center.Z), new Vec3(b.Half.X * times, b.Half.Y, b.Half.Z), b.Yaw));
            return longer[times] = t;
        }

        /// <summary>A copy keeps its own list of variants, or a long road would be handed the short one's four-lane version.</summary>
        void Fresh() { posed = new ObjectType[4]; wider = new Dictionary<float, ObjectType>(); lanes = new Dictionary<(int, int, bool, bool), ObjectType>(); }

        Dictionary<float, ObjectType> wider = new Dictionary<float, ObjectType>();
        /// <summary>A wider or narrower path, river or wall of the same length.</summary>
        public ObjectType WithWidth(float times)
        {
            if (!Stretches || Road || times <= 0 || times == 1) return this;
            if (wider.TryGetValue(times, out var t)) return t;
            t = (ObjectType)MemberwiseClone(); t.Fresh(); t.Size = new Vec3(Size.X, Size.Y, Size.Z * times); t.SurfaceD = SurfaceD * times;
            t.Solids = Array.ConvertAll(Solids, b => new SolidBox(new Vec3(b.Center.X, b.Center.Y, b.Center.Z * times), new Vec3(b.Half.X, b.Half.Y, b.Half.Z * times), b.Yaw));
            return wider[times] = t;
        }

        /// <summary>A lane is wide enough for a bus with room on both sides; the pavement runs along the outside.</summary>
        public const float Lane = 3.4f, Pavement = 1.1f, BikeLane = 1.6f; public const int MaxLanes = 24;
        public static float RoadWidth(int lanes, bool bikes) => 2 * Pavement + Math.Max(1, lanes == 0 ? 2 : lanes) * Lane + (bikes ? 2 * BikeLane : 0);
        Dictionary<(int, int, bool, bool), ObjectType> lanes = new Dictionary<(int, int, bool, bool), ObjectType>();

        /// <summary>A road with another number of lanes. A crossing on it is as long as the lanes are wide.</summary>
        public ObjectType WithLanes(int along, int across, bool bikes, bool crossBikes)
        {
            if (!Road && !OnRoads || along == 0 && across == 0 && !bikes && !crossBikes) return this;
            if (lanes.TryGetValue((along, across, bikes, crossBikes), out var t)) return t;
            t = (ObjectType)MemberwiseClone(); t.Fresh(); float wide = RoadWidth(along, bikes); if (OnRoads) wide -= 2 * Pavement + .3f;
            t.Size = new Vec3(Stretches || OnRoads ? Size.X : RoadWidth(across, crossBikes), Size.Y, wide); t.SurfaceD = Math.Max(0, wide - 1); if (!Stretches && !OnRoads) t.SurfaceW = Math.Max(0, t.Size.X - 1);
            t.Solids = new[] { new SolidBox(new Vec3(0, Size.Y / 2, 0), t.Size * 0.5f) };
            return lanes[(along, across, bikes, crossBikes)] = t;
        }

        /// <summary>The part of a thing that is still above the ground when it has been pushed down into it.</summary>
        public ObjectType Buried(float depth)
        {
            if (depth <= 0) return this; depth = Math.Min(depth, Size.Y - 0.05f);
            var t = (ObjectType)MemberwiseClone(); t.Size = new Vec3(Size.X, Size.Y - depth, Size.Z); if (SurfaceY >= 0) t.SurfaceY = SurfaceY - depth > 0 ? SurfaceY - depth : -1; t.Clearance = Math.Max(0, Clearance - depth);
            var l = new List<SolidBox>(); foreach (var b in Solids) { float top = b.Center.Y + b.Half.Y - depth, low = Math.Max(0, b.Center.Y - b.Half.Y - depth); if (top - low > 0.01f) l.Add(new SolidBox(new Vec3(b.Center.X, (top + low) / 2, b.Center.Z), new Vec3(b.Half.X, (top - low) / 2, b.Half.Z), b.Yaw)); }
            t.Solids = l.ToArray(); return t;
        }
        public string[] Synonyms = Array.Empty<string>();
        /// <summary>Local collision boxes, origin at the centre of the base.</summary>
        public SolidBox[] Solids;
        public bool CanSupport => SurfaceY >= 0;

        ObjectType[] posed = new ObjectType[4];
        /// <summary>The same object after being tipped: size, collision boxes and usable surfaces in its new position.</summary>
        public ObjectType Posed(Pose pose)
        {
            if (pose == Pose.Upright) return this;
            var t = posed[(int)pose]; if (t != null) return t;
            float w = Size.X, h = Size.Y, d = Size.Z;
            Func<Vec3, Vec3> size = v => pose == Pose.UpsideDown ? v : pose == Pose.OnSide ? new Vec3(v.Y, v.X, v.Z) : new Vec3(v.X, v.Z, v.Y);
            Func<Vec3, Vec3> at = c => pose == Pose.UpsideDown ? new Vec3(c.X, h - c.Y, -c.Z) : pose == Pose.OnSide ? new Vec3(h / 2 - c.Y, w / 2 + c.X, c.Z) : new Vec3(c.X, d / 2 - c.Z, c.Y - h / 2);
            t = new ObjectType { Id = Id, Size = size(Size), Color = Color, Flat = Flat, OffRoad = OffRoad, Floats = Floats, Rooftop = Rooftop, HasFront = HasFront, Group = Group, Outdoor = Outdoor, Synonyms = Synonyms, Solids = new SolidBox[Solids.Length] };
            for (int i = 0; i < Solids.Length; i++) t.Solids[i] = new SolidBox(at(Solids[i].Center), size(Solids[i].Half));
            // A plain box still has a flat top whichever way it lies.
            if (Solids.Length == 1 && CanSupport && (SurfaceW == w || pose == Pose.UpsideDown)) { t.SurfaceY = t.Size.Y; t.SurfaceW = SurfaceW == w ? t.Size.X : SurfaceW; t.SurfaceD = SurfaceW == w ? t.Size.Z : SurfaceD; }
            return posed[(int)pose] = t;
        }
    }

    public enum Pose { Upright, UpsideDown, OnSide, OnBack }

    public static partial class Catalog
    {
        /// <summary>Half the width of the area that can be built on: 500 by 500 metres.</summary>
        public const float RoomHalf = 250f;
        /// <summary>Half the width of the area around the middle where scattered things land while the scene is small.</summary>
        public const float YardHalf = 30f;
        public static readonly Dictionary<string, ObjectType> Types = new Dictionary<string, ObjectType>();
        public static ObjectType Get(string id) => Types[id];

        static SolidBox B(float x, float y0, float z, float w, float h, float d) =>
            new SolidBox(new Vec3(x, y0 + h / 2, z), new Vec3(w / 2, h / 2, d / 2));

        static SolidBox[] Legged(float w, float h, float d, float top, float leg)
        {
            float x = w / 2 - leg / 2, z = d / 2 - leg / 2, lh = h - top;
            return new[] { B(0, lh, 0, w, top, d), B(-x, 0, -z, leg, lh, leg), B(x, 0, -z, leg, lh, leg), B(-x, 0, z, leg, lh, leg), B(x, 0, z, leg, lh, leg) };
        }

        static ObjectType Add(string id, float w, float h, float d, string color, bool flatTop, params string[] synonyms)
        {
            var t = new ObjectType { Id = id, Size = new Vec3(w, h, d), Color = color, Synonyms = synonyms, Solids = new[] { B(0, 0, 0, w, h, d) } };
            if (flatTop) { t.SurfaceY = h; t.SurfaceW = w; t.SurfaceD = d; }
            Types[id] = t;
            return t;
        }

        static Catalog()
        {
            var t = Add("table", 1.6f, 0.75f, 0.9f, "brown", true, "dining table", "coffee table");
            t.Clearance = 0.68f; t.Solids = Legged(1.6f, 0.75f, 0.9f, 0.07f, 0.08f); t.FocusPoint = true;
            t = Add("desk", 1.4f, 0.75f, 0.7f, "brown", true, "work desk", "office desk", "workbench");
            t.Clearance = 0.69f; t.Solids = Legged(1.4f, 0.75f, 0.7f, 0.06f, 0.06f); t.FocusPoint = true;
            t = Add("bench", 1.5f, 0.45f, 0.45f, "brown", true);
            t.Clearance = 0.38f; t.Solids = Legged(1.5f, 0.45f, 0.45f, 0.07f, 0.07f);

            t = Add("chair", 0.5f, 0.95f, 0.5f, "brown", true, "seat");
            t.SurfaceY = 0.45f; t.SurfaceW = 0.5f; t.SurfaceD = 0.42f; t.SurfaceZ = -0.04f; t.Seat = true;
            t.Solids = new[] { B(0, 0, 0, 0.5f, 0.45f, 0.5f), B(0, 0.45f, 0.21f, 0.5f, 0.5f, 0.08f) };
            t = Add("sofa", 2f, 0.85f, 0.9f, "gray", true, "couch", "settee", "sectional", "loveseat", "love seat", "futon");
            t.SurfaceY = 0.42f; t.SurfaceW = 1.6f; t.SurfaceD = 0.65f; t.SurfaceZ = -0.125f; t.Seat = true;
            t.Solids = new[] { B(0, 0, 0, 2f, 0.42f, 0.9f), B(0, 0.42f, 0.325f, 2f, 0.43f, 0.25f), B(-0.9f, 0.42f, -0.125f, 0.2f, 0.2f, 0.65f), B(0.9f, 0.42f, -0.125f, 0.2f, 0.2f, 0.65f) };
            t = Add("bed", 1.6f, 0.95f, 2.1f, "white", true);
            t.SurfaceY = 0.5f; t.SurfaceW = 1.6f; t.SurfaceD = 2f; t.SurfaceZ = -0.05f;
            t.Solids = new[] { B(0, 0, 0, 1.6f, 0.5f, 2.1f), B(0, 0.5f, 1f, 1.6f, 0.45f, 0.1f) };

            Add("shelf", 1f, 1.8f, 0.35f, "brown", true, "bookshelf", "bookcase", "book shelf", "book case");
            Add("cabinet", 1f, 0.9f, 0.5f, "white", true, "cupboard", "dresser", "drawer", "drawers", "chest", "sideboard", "tv stand", "console table");
            t = Add("rug", 3f, 0.02f, 2f, "red", true, "carpet", "mat"); t.Flat = true;
            Add("lamp", 0.3f, 0.5f, 0.3f, "yellow", false, "light", "table lamp", "desk lamp", "lantern", "light fixture", "lighting fixture", "chandelier", "bedside lamp");
            Add("plant", 0.4f, 0.7f, 0.4f, "green", false, "flower", "potted plant", "houseplant", "house plant", "flowerpot", "succulent", "fern", "greenery", "bamboo", "flowers", "pot plant");
            Add("vase", 0.2f, 0.35f, 0.2f, "blue", false, "jar", "urn", "pot", "flower vase");
            Add("book", 0.24f, 0.05f, 0.17f, "blue", true, "notebook");
            Add("cup", 0.12f, 0.12f, 0.09f, "white", false, "mug", "glass", "coffee cup");
            Add("laptop", 0.35f, 0.25f, 0.27f, "gray", false, "computer", "notebook computer").FocusPoint = true;
            Add("tv", 1.2f, 0.75f, 0.2f, "black", false, "television", "screen", "monitor", "tv set").FocusPoint = true;

            t = Add("tree", 2.2f, 4f, 2.2f, "green", false, "oak", "maple", "apple tree");
            t.Clearance = 1.8f; t.Solids = new[] { B(0, 0, 0, 0.3f, 1.8f, 0.3f), B(0, 1.8f, 0, 2.2f, 2.2f, 2.2f) };
            Add("bush", 0.9f, 0.7f, 0.9f, "green", false, "shrub", "hedge");
            Add("rock", 0.8f, 0.5f, 0.7f, "gray", false, "stone", "boulder");
            Add("car", 1.8f, 1.4f, 4f, "red", false, "automobile", "vehicle", "sedan").Vehicle = true;

            Add("cube", 0.6f, 0.6f, 0.6f, "blue", true, "box", "block", "crate", "cuboid");
            Add("sphere", 0.6f, 0.6f, 0.6f, "red", false, "ball", "football", "soccer ball", "basketball", "beach ball");
            t = Add("cylinder", 0.5f, 0.8f, 0.5f, "orange", true, "barrel", "column", "pillar");
            t.SurfaceW = t.SurfaceD = 0.35f; // square inscribed in the round top
            Add("cone", 0.6f, 0.8f, 0.6f, "purple", false, "traffic cone", "road cone");

            Add("fridge", 0.8f, 1.8f, 0.7f, "white", true, "refrigerator", "freezer");
            Add("stove", 0.7f, 0.9f, 0.65f, "white", true, "oven", "cooker");
            Add("bathtub", 1.7f, 0.6f, 0.8f, "white", false, "bath", "tub", "hot tub");
            Add("toilet", 0.4f, 0.8f, 0.65f, "white", false);
            Add("sink", 0.6f, 0.9f, 0.5f, "white", false, "basin", "washbasin");
            Add("streetlight", 0.5f, 3.5f, 0.5f, "black", false, "street light", "street lamp", "lamp post", "lamppost", "light pole");
            Add("house", 5f, 4.5f, 5f, "beige", false, "cabin", "hut", "home", "shed", "villa", "farmhouse", "bungalow").Solids = new[] { B(0, 0, 0, 4.4f, 2.6f, 4.5f), B(0, 2.6f, 0, 5f, 1.9f, 5f) };
            t = Types["house"]; t.SurfaceY = 4.5f; t.SurfaceW = .6f; t.SurfaceD = 4.6f; t.Rooftop = true;
            t = Add("building", 6f, ObjectType.HeightOf(5), 6f, "beige", true, "skyscraper", "apartment", "apartment building", "office building", "office block", "office tower", "tower", "tower block", "high rise", "highrise", "block of flats", "condo", "hotel", "fire station", "police station", "museum", "town hall", "city hall", "shopping mall", "restaurant");
            t.HasFloors = t.Rooftop = true;
            float road = ObjectType.RoadWidth(2, false);
            t = Add("street", 12f, 0.04f, road, "dark gray", true, "road", "highway", "avenue", "boulevard", "roadway"); t.Flat = t.Road = t.Stretches = true; t.SurfaceD = road - 1;
            t = Add("crossroad", road, 0.04f, road, "dark gray", true, "road crossing", "street corner"); t.Flat = t.Road = true; t.SurfaceW = t.SurfaceD = road - 1;
            Add("traffic light", 0.4f, 3.2f, 0.4f, "black", false, "traffic signal", "stoplight", "stop light", "traffic lights", "signal light");
            Add("bus", 2.4f, 2.9f, 8f, "yellow", false, "school bus", "coach").Vehicle = true;
            Add("truck", 2.2f, 2.7f, 5.6f, "blue", false, "lorry", "pickup", "pickup truck").Vehicle = true;
            Add("sign", 0.7f, 2.3f, 0.1f, "red", false, "stop sign", "road sign", "street sign", "signpost");
            Add("hydrant", 0.35f, 0.8f, 0.35f, "red", false, "fire hydrant");
            Add("fountain", 2.6f, 1.8f, 2.6f, "light gray", false, "water fountain");
            t = Add("pond", 6f, 0.03f, 4.5f, "blue", false, "water", "puddle", "small lake"); t.Flat = true;
            Add("fence", 2f, 1f, 0.1f, "white", false, "picket fence", "railing", "fencing");
            Add("tent", 2.4f, 1.6f, 2.4f, "orange", false, "teepee");
            Add("campfire", 0.9f, 0.6f, 0.9f, "orange", false, "fire", "bonfire", "fire pit", "camp fire").FocusPoint = true;
            Add("snowman", 0.9f, 1.7f, 0.9f, "white", false);
            Add("person", 0.5f, 1.75f, 0.35f, "blue", false, "man", "woman", "human", "someone", "somebody", "individual", "figure", "guy", "girl", "boy", "character", "people", "pedestrian", "kid", "child", "lady", "teacher", "adult", "teenager", "baby", "doctor", "nurse", "customer", "tourist", "runner", "jogger", "chef", "cook", "waiter", "waitress", "driver", "passenger", "guard", "soldier", "knight", "mom", "mum", "dad", "mother", "father", "grandma", "grandpa", "neighbor", "neighbour", "friend", "guest", "tenant", "citizen", "stranger", "dancer", "singer", "pupil", "lifeguard", "gardener", "builder", "firefighter", "cyclist", "farmer", "player", "worker", "student", "police officer", "policeman", "shopper", "visitor");
            Add("dog", 0.35f, 0.6f, 0.9f, "brown", false, "puppy");
            Add("cat", 0.2f, 0.35f, 0.5f, "orange", false, "kitten", "kitty");
            Add("bottle", 0.09f, 0.3f, 0.09f, "dark green", false, "wine bottle", "bottle of wine", "water bottle");
            t = Add("plate", 0.26f, 0.03f, 0.26f, "white", true, "dish", "bowl"); t.SurfaceW = t.SurfaceD = 0.18f;
            Add("candle", 0.08f, 0.2f, 0.08f, "red", false);
            Add("pillow", 0.5f, 0.15f, 0.35f, "light blue", false, "cushion");
            Add("mirror", 0.6f, 1.7f, 0.3f, "brown", false);
            Add("bin", 0.4f, 0.6f, 0.4f, "gray", false, "trash can", "garbage can", "trash bin", "rubbish bin", "dustbin", "wastebasket");
            foreach (var id in new[] { "building", "house", "tree", "fountain", "tent" }) Types[id].OffRoad = true;
            More();
        }

        public static readonly Dictionary<string, string> Colors = new Dictionary<string, string>
        {
            {"red","#D64541"},{"green","#4C9F50"},{"blue","#3F7FD1"},{"yellow","#F2C53D"},{"orange","#EE8434"},{"purple","#8657C2"},
            {"pink","#EC8FB3"},{"brown","#8A5A3B"},{"black","#26282C"},{"white","#F1EFEA"},{"gray","#8D939B"},{"cyan","#3FC1C9"},
            {"gold","#D4A72C"},{"beige","#D9C6A5"},{"turquoise","#2FB5A0"},{"light blue","#9CC9F0"},{"dark blue","#1F3F78"},
            {"light green","#A5D6A0"},{"dark green","#22592E"},{"dark red","#8C1F22"},{"light gray","#C4C8CC"},{"dark gray","#4A4E54"}
        };
    }
}
