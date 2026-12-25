using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    public enum RelationKind { None, On, Under, LeftOf, RightOf, InFront, Behind, Near, Between, Around, Center, Above, Floor, Corner, Wall, Along, Link }

    [Serializable]
    public sealed class SceneObject
    {
        public int Id;
        public string Type;
        public int Number;
        public string Color;
        /// <summary>The word it was asked for with, when that says more than the type: "coffee table".</summary>
        public string Called = "";
        /// <summary>The ready-made scene it came with, so "behind the park" and "the trees in the park" mean that one.</summary>
        public string Part = "";
        /// <summary>Centre of the base.</summary>
        public Vec3 Position;
        public float Yaw;
        public float Scale = 1;
        public Pose Pose;
        public int Floors;             // buildings only
        public float Length = 1;       // roads only: how many times the normal length
        public float Width = 1;        // paths and rivers: how many times the normal width
        /// <summary>Roads: how many lanes, 0 for the usual two. A junction has a second number for the road that crosses it.</summary>
        public int Lanes, CrossLanes;
        /// <summary>Roads: a cycle lane along both edges.</summary>
        public bool Bikes, CrossBikes;
        /// <summary>How many metres of it are under the ground, for a building pushed down by hand.</summary>
        public float Sunk;
        public RelationKind Relation;
        public List<int> RefIds = new List<int>();
        /// <summary>Requested edge-to-edge distance in metres; negative when none was given.</summary>
        public float Distance = -1;
        /// <summary>Object this one rests on; 0 is the floor.</summary>
        public int SupportId;

        [NonSerialized] internal ObjectType CustomType; // bounding shape used while placing a row, grid or circle

        // The shape and the outline are asked for thousands of times while a place is being looked for, so the last answer is kept.
        [NonSerialized] ObjectType def; [NonSerialized] string defType; [NonSerialized] (int, float, float, int, int, bool, bool, Pose, float) defKey;
        [NonSerialized] ObjectType boxDef; [NonSerialized] Bounds3 box; [NonSerialized] (Vec3, float, float) boxKey;

        public ObjectType Def
        {
            get
            {
                if (CustomType != null) return CustomType;
                var key = (Floors, Length, Width, Lanes, CrossLanes, Bikes, CrossBikes, Pose, Sunk > 0 ? Sunk / Scale : 0);
                if (def != null && (object)defType == (object)Type && defKey.Equals(key)) return def;
                def = Catalog.Get(Type).WithFloors(Floors).WithLength(Length).WithWidth(Width).WithLanes(Lanes, CrossLanes, Bikes, CrossBikes).Posed(Pose).Buried(Sunk / Scale); defType = Type; defKey = key; return def;
            }
        }
        public string Name => Type + " " + Number;
        public Vec3 Size => Def.Size * Scale;
        /// <summary>The part that has to rest on whatever it stands on.</summary>
        public Vec3 Foot { get { var d = Def; return d.FootW > 0 ? new Vec3(d.FootW, d.Size.Y, d.FootD) * Scale : d.Size * Scale; } }
        public float SurfaceY => Position.Y + Def.SurfaceY * Scale;

        public SceneObject Clone()
        {
            var c = (SceneObject)MemberwiseClone();
            c.RefIds = new List<int>(RefIds);
            return c;
        }

        public Bounds3 Bounds
        {
            get
            {
                var shape = Def; if (boxDef == shape && boxKey.Item1.X == Position.X && boxKey.Item1.Y == Position.Y && boxKey.Item1.Z == Position.Z && boxKey.Item2 == Yaw && boxKey.Item3 == Scale) return box;
                boxDef = shape; boxKey = (Position, Yaw, Scale); double r = Yaw * Math.PI / 180;
                float c = (float)Math.Abs(Math.Cos(r)), s = (float)Math.Abs(Math.Sin(r));
                var z = Size;
                float hx = (z.X * c + z.Z * s) / 2, hz = (z.X * s + z.Z * c) / 2;
                return box = new Bounds3(new Vec3(Position.X - hx, Position.Y, Position.Z - hz), new Vec3(Position.X + hx, Position.Y + z.Y, Position.Z + hz));
            }
        }

        public IEnumerable<SolidBox> Solids()
        {
            foreach (var b in Def.Solids)
                yield return new SolidBox(Position + (b.Center * Scale).Rotated(Yaw), b.Half * Scale, Yaw + b.Yaw);
        }

        public bool Collides(SceneObject o)
        {
            var a = Bounds; var b = o.Bounds;
            if (a.Max.X <= b.Min.X || b.Max.X <= a.Min.X || a.Max.Z <= b.Min.Z || b.Max.Z <= a.Min.Z || a.Max.Y <= b.Min.Y || b.Max.Y <= a.Min.Y) return false;
            // Things stand on rugs and roads, but two of those can't overlap, and a house doesn't belong in the traffic.
            if (Def.OnRoads && o.Def.Road || o.Def.OnRoads && Def.Road) return false;
            if (Def.Path && (o.Def.Path || o.Def.Flat && !o.Def.Water) || o.Def.Path && Def.Flat && !Def.Water) return false; // paths cross each other and meet roads
            if ((Def.Path || Def.Water) && RefIds.Contains(o.Id) || (o.Def.Path || o.Def.Water) && o.RefIds.Contains(Id)) return false; // a path ends at its own door
            if (Def.Flat != o.Def.Flat) { var flat = Def.Flat ? this : o; var tall = Def.Flat ? o : this; if (!tall.Def.OffRoad || !(flat.Def.Road || flat.Def.Path || flat.Def.Water) || tall.SupportId == flat.Id) return false; }
            foreach (var x in Solids()) foreach (var y in o.Solids()) if (SolidBox.Overlap(x, y)) return true;
            return false;
        }

        /// <summary>True when this object's whole footprint lies on the reference's surface.</summary>
        public bool FitsOnSurfaceOf(SceneObject support, float slack = 0.01f)
        {
            if (!support.Def.CanSupport) return false;
            var h = Foot * 0.5f; if (support.Def.Road) slack += 1; // a wheel over the kerb is fine
            float w = support.Def.SurfaceW * support.Scale / 2 + slack, d = support.Def.SurfaceD * support.Scale / 2 + slack;
            for (int i = 0; i < 4; i++)
            {
                var corner = Position + new Vec3(i % 2 == 0 ? -h.X : h.X, 0, i < 2 ? -h.Z : h.Z).Rotated(Yaw);
                var local = (corner - support.Position).Rotated(-support.Yaw);
                if (Math.Abs(local.X) > w || Math.Abs(local.Z - support.Def.SurfaceZ * support.Scale) > d) return false;
            }
            return true;
        }
    }

    [Serializable]
    public sealed class SceneState
    {
        public List<SceneObject> Objects = new List<SceneObject>();
        public int NextId = 1;
        /// <summary>Half the width of the room meant by "the corner" and "the wall"; 0 until someone mentions one.</summary>
        public float Room;
        public string Time = "noon", Weather = "clear", Ground = "", Lights = "";
        /// <summary>What "it" and "them" refer to.</summary>
        public List<int> Focus = new List<int>();
        /// <summary>Earlier focus objects, most recent last.</summary>
        public List<int> History = new List<int>();
        /// <summary>The last group of several things, so "the second one" still works after "make the first one red".</summary>
        public List<int> Group = new List<int>();

        public SceneObject Find(int id) => Objects.FirstOrDefault(o => o.Id == id);

        public SceneState Clone() => new SceneState
        {
            Objects = Objects.Select(o => o.Clone()).ToList(), NextId = NextId, Room = Room, Time = Time, Weather = Weather, Ground = Ground, Lights = Lights,
            Focus = new List<int>(Focus), History = new List<int>(History), Group = new List<int>(Group)
        };

        public SceneObject Create(string type, string color, float scale)
        {
            int number = Objects.Where(o => o.Type == type).Select(o => o.Number).DefaultIfEmpty(0).Max() + 1;
            return new SceneObject { Id = NextId++, Type = type, Number = number, Color = color ?? Catalog.Get(type).Color, Scale = scale };
        }

        public void SetFocus(IEnumerable<int> ids)
        {
            Focus = ids.Distinct().ToList(); if (Focus.Count > 1) Group = Focus.ToList();
            foreach (var id in Focus) { History.Remove(id); History.Add(id); }
        }

        /// <summary>Everything resting on or positioned relative to the object, directly or through others, nearest first.</summary>
        public List<SceneObject> Dependents(IEnumerable<int> roots)
        {
            var seen = new HashSet<int>(roots);
            var result = new List<SceneObject>();
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var o in Objects)
                    if (!seen.Contains(o.Id) && (seen.Contains(o.SupportId) || o.RefIds.Any(seen.Contains)))
                    { seen.Add(o.Id); result.Add(o); grew = true; }
            }
            return result;
        }
    }
}
