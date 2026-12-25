using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    public enum Layout { None, Row, Grid, Circle, Stack, Scatter }

    /// <summary>
    /// Generate-and-test placement. Each relationship proposes candidate positions with a cost;
    /// candidates are tried cheapest first and the first one that satisfies every hard constraint
    /// (relationship, inside the room, supported, no overlap) is the minimum-cost valid placement.
    /// </summary>
    public sealed class SpatialSolver
    {
        struct Candidate { public Vec3 Pos; public float Yaw, Cost; public int Support; }

        /// <summary>Evaluation baseline: one fixed offset per relationship and no checks.</summary>
        public bool Baseline;
        public int CandidatesTested;
        /// <summary>The corner asked for, such as "back left"; empty for any.</summary>
        public string Corner = "";
        /// <summary>Free space asked for between the members of a row or grid; negative for a natural gap.</summary>
        public System.Func<SceneObject, SceneObject, RelationKind, HashSet<int>, bool> Further; // a place beyond what is in the way; set by the engine
        public float Spacing = -1;
        /// <summary>Where things go when nobody says where: the middle of the scene, or in front of the person walking in it.</summary>
        public Vec3 Middle;
        /// <summary>Where a person stands, so nothing is put on top of them.</summary>
        public Vec3? Avoid;
        /// <summary>"in 2 rows"; negative for columns.</summary>
        public int Rows;
        /// <summary>Half the width of the room whose corners and walls are meant.</summary>
        public float Room = Catalog.RoomHalf;
        /// <summary>How far from the middle scattered objects may land.</summary>
        public float ScatterReach = Catalog.YardHalf - 0.5f;

        public bool Place(SceneState s, SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs, float distance, ISet<int> ignore, out string why, bool keepYaw = false)
        {
            why = null;
            if (Baseline) { PlaceBaseline(o, kind, refs, distance); return true; }
            if (kind == RelationKind.Around && refs.Count > 0) return PlaceAround(s, new[] { o }, refs[0], distance, ignore, out why);
            if (!Feasible(o, kind, refs, out why)) return false;

            var obstacles = s.Objects.Where(x => x.Id != o.Id && (ignore == null || !ignore.Contains(x.Id))).ToList();
            if (refs.Count == 0 && (kind == RelationKind.Corner || kind == RelationKind.Wall)) distance = Room;
            float yaw0 = o.Yaw; var pos0 = o.Position; int sup0 = o.SupportId;
            bool open = refs.Count == 0 && kind != RelationKind.Corner && kind != RelationKind.Wall; var all = Candidates(s, o, kind, refs, distance, keepYaw, obstacles);
            foreach (var c in open ? all : all.OrderBy(c => c.Cost)) // places on open ground already come best first
            {
                CandidatesTested++;
                o.Position = c.Pos; o.Yaw = c.Yaw; o.SupportId = c.Support;
                if (Valid(s, o, obstacles) && RelationChecker.Holds(o, kind, refs, distance)) { Remember(o, kind, refs, distance); return true; }
            }
            o.Yaw = yaw0; o.Position = pos0; o.SupportId = sup0;
            why = NoRoom(o, kind, refs);
            return false;
        }

        public static void Remember(SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs, float distance)
        {
            o.Relation = refs.Count == 0 ? RelationKind.None : kind;
            o.RefIds = refs.Select(r => r.Id).ToList();
            o.Distance = distance;
        }

        public static bool Valid(SceneState s, SceneObject o, IEnumerable<SceneObject> obstacles)
        {
            if (!RelationChecker.InRoom(o) || !RelationChecker.Supported(s, o)) return false;
            foreach (var x in obstacles) if (o.Collides(x)) return false;
            return true;
        }

        static string A(SceneObject o) => o.CustomType != null ? "that group" : "the " + o.Type;

        static bool Feasible(SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs, out string why)
        {
            why = null;
            var r = refs.Count > 0 ? refs[0] : null;
            if (kind == RelationKind.On && r != null)
            {
                if (!r.Def.CanSupport) why = $"Nothing can rest on the {r.Type}.";
                else
                {
                    float w = r.Def.SurfaceW * r.Scale + 0.02f, d = r.Def.SurfaceD * r.Scale + 0.02f;
                    var foot = o.Foot; bool fits = (foot.X <= w && foot.Z <= d) || (foot.Z <= w && foot.X <= d);
                    if (!fits) why = $"{Cap(A(o))} is too big to fit on the {r.Type}.";
                }
            }
            else if (kind == RelationKind.Under && r != null)
            {
                if (o.Type == "rug" && !r.Def.Flat) { } // furniture simply stands on it
                else if (r.Def.Clearance <= 0) why = $"There is no space under the {r.Type}.";
                else if (o.Size.Y > r.Def.Clearance * r.Scale + 0.01f) why = $"{Cap(A(o))} is too tall to fit under the {r.Type}.";
            }
            return why == null;
        }

        static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        static string NoRoom(SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs)
        {
            string where;
            switch (kind)
            {
                case RelationKind.On: where = "on the " + refs[0].Type; break;
                case RelationKind.Under: where = "under the " + refs[0].Type; break;
                case RelationKind.Between: where = $"between the {refs[0].Type} and the {refs[1].Type}"; break;
                default: where = refs.Count > 0 ? "there beside the " + refs[0].Type : "in that part of the room"; break;
            }
            return $"There isn't enough free room for {A(o)} {where}.";
        }

        // ---- candidate generation ----

        IEnumerable<Candidate> Candidates(SceneState s, SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs, float distance, bool keepYaw, List<SceneObject> obstacles)
        {
            if (refs.Count == 0)
            {
                if (kind == RelationKind.Floor) return Floor(o, o.Position, obstacles, Nearby(o, o.Position), 3);
                if (kind == RelationKind.Corner) return Corners(o, obstacles);
                if (kind == RelationKind.Wall) return Walls(o, obstacles);
                Vec3 c = kind == RelationKind.LeftOf ? new Vec3(-5, 0, 0) : kind == RelationKind.RightOf ? new Vec3(5, 0, 0)
                       : kind == RelationKind.InFront ? new Vec3(0, 0, -5) : kind == RelationKind.Behind ? new Vec3(0, 0, 5) : kind == RelationKind.Center ? new Vec3() : Middle;
                return Floor(o, c, obstacles);
            }
            switch (kind)
            {
                case RelationKind.On: return Surface(o, refs[0], keepYaw, obstacles);
                case RelationKind.Under: return Beneath(o, refs[0]);
                case RelationKind.Between: return Between(s, o, refs[0], refs[1]);
                default: return Beside(s, o, kind, refs[0], distance, keepYaw);
            }
        }

        /// <summary>
        /// Free ground, best place first. The area is far too large to rate every spot in it, so rings around the wanted point are rated one
        /// after the other: no spot costs less than its distance, so once a ring is done everything cheaper than that ring is final.
        /// </summary>
        IEnumerable<Candidate> Floor(SceneObject o, Vec3 around, List<SceneObject> obstacles, IEnumerable<Candidate> first = null, float extra = 0)
        {
            float yaw = o.Yaw, support = o.SupportId; var open = first == null ? new List<Candidate>() : first.ToList(); const float ring = 6; float far = 0; foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) far = Math.Max(far, Vec3.FlatDistance(around, new Vec3(x * Catalog.RoomHalf, 0, z * Catalog.RoomHalf)));
            for (float inner = 0; inner <= far; inner += ring)
            {
                o.Yaw = yaw; open.AddRange(Ring(o, around, obstacles, inner, inner + ring).Select(c => { c.Cost += extra; return c; }));
                float sure = inner + ring + extra; bool last = inner + ring > far;
                foreach (var c in open.Where(c => last || c.Cost < sure).OrderBy(c => c.Cost).ThenBy(c => c.Pos.X).ThenBy(c => c.Pos.Z).ToList()) yield return c;
                open.RemoveAll(c => c.Cost < sure);
            }
        }

        IEnumerable<Candidate> Ring(SceneObject o, Vec3 around, List<SceneObject> obstacles, float inner, float outer)
        {
            const float step = 0.5f, near = 8; Func<SceneObject, bool> tall = q => Math.Min(q.Size.X, q.Size.Z) > 3 && q.Size.Y > 3; bool big = tall(o); // buildings leave room to walk between them
            float margin = outer + Math.Max(o.Size.X, o.Size.Z) + 4; var close = obstacles.Where(q => (q.SupportId == 0 || q.Def.Road || q.Def.Path) && Bounds3.FlatGap(q.Bounds, new Bounds3(around, around)) < margin).Select(q => (q, box: q.Bounds, way: q.Def.Road || q.Def.Path, room: big && tall(q) ? 3.5f : 0.7f)).Where(q => q.way || !q.q.Def.Flat && q.q.SupportId == 0).ToList();
            float x0 = Math.Max(-Catalog.RoomHalf, (float)Math.Floor(around.X - outer)), x1 = Math.Min(Catalog.RoomHalf, around.X + outer), z0 = Math.Max(-Catalog.RoomHalf, (float)Math.Floor(around.Z - outer)), z1 = Math.Min(Catalog.RoomHalf, around.Z + outer);
            // Fine steps close by, coarse ones further out.
            float pace = inner > near * 1.5f ? 1 : step;
            for (float x = x0; x <= x1; x += pace)
                for (float z = z0; z <= z1; z += pace)
                {
                    if ((Math.Abs(x - around.X) > near || Math.Abs(z - around.Z) > near) && (x != Math.Floor(x) || z != Math.Floor(z) || (int)(x + 1000) % 2 != 0 || (int)(z + 1000) % 2 != 0)) continue;
                    var p = new Vec3(x, 0, z);
                    float cost = Vec3.FlatDistance(p, around); if (cost < inner || cost >= outer) continue;
                    // Prefer a walkable margin, so unrelated objects don't look attached to each other.
                    o.Position = p;
                    var b = o.Bounds;
                    if (Avoid is Vec3 me && me.X > b.Min.X - 0.6f && me.X < b.Max.X + 0.6f && me.Z > b.Min.Z - 0.6f && me.Z < b.Max.Z + 0.6f) continue;
                    foreach (var other in close)
                        if (other.way) { if (Bounds3.FlatGap(b, other.box) <= 0) cost += 8; }
                        else cost += Math.Max(0, other.room - Bounds3.FlatGap(b, other.box)) * 4;
                    yield return new Candidate { Pos = p, Yaw = o.Yaw, Cost = cost };
                }
        }

        /// <summary>Floor positions in a fine grid around a point, nearest first.</summary>
        static IEnumerable<Candidate> Nearby(SceneObject o, Vec3 p)
        {
            for (int i = -12; i <= 12; i++) for (int j = -12; j <= 12; j++)
                yield return new Candidate { Pos = new Vec3(p.X + i * 0.25f, 0, p.Z + j * 0.25f), Yaw = o.Yaw, Cost = 0.25f * (float)Math.Sqrt(i * i + j * j) };
        }

        IEnumerable<Candidate> Corners(SceneObject o, List<SceneObject> obstacles)
        {
            for (int k = 0; k < 4; k++)
            {
                float sx = k % 2 == 0 ? -1 : 1, sz = k < 2 ? 1 : -1;
                if (Corner.Contains(sx < 0 ? "right" : "left") || Corner.Contains(sz > 0 ? "front" : "back")) continue;
                o.Yaw = sz > 0 ? 0 : 180; o.Position = new Vec3();
                float hx = o.Bounds.Max.X, hz = o.Bounds.Max.Z;
                var corner = new Vec3(sx * Room, 0, sz * Room);
                float used = obstacles.Count(x => Vec3.FlatDistance(x.Position, corner) < 3.5f) * 5; // spread several objects over the corners
                for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++)
                    yield return new Candidate { Pos = new Vec3(sx * (Room - hx - 0.1f - i * 0.25f), 0, sz * (Room - hz - 0.1f - j * 0.25f)), Yaw = sz > 0 ? 0 : 180, Cost = used + k * 0.1f + i + j };
            }
        }

        IEnumerable<Candidate> Walls(SceneObject o, List<SceneObject> obstacles)
        {
            for (int k = 0; k < 4; k++) // back, left, right, front
            {
                var into = k == 0 ? new Vec3(0, 0, -1) : k == 1 ? new Vec3(1, 0, 0) : k == 2 ? new Vec3(-1, 0, 0) : new Vec3(0, 0, 1);
                float yaw = YawTowards(into); o.Yaw = yaw; o.Position = new Vec3();
                float depth = k == 0 || k == 3 ? o.Bounds.Max.Z : o.Bounds.Max.X;
                for (int i = -(int)(Room * 2 - 2), most = (int)(Room * 2 - 2); i <= most; i++)
                {
                    var p = into * -(Room - depth - 0.05f) + (k == 0 || k == 3 ? new Vec3(i * 0.5f, 0, 0) : new Vec3(0, 0, i * 0.5f));
                    o.Position = p; o.Yaw = yaw; var b = o.Bounds; float crowd = 0;
                    foreach (var x in obstacles) if (!x.Def.Flat) crowd += Math.Max(0, 0.5f - Bounds3.FlatGap(b, x.Bounds)) * 6;
                    yield return new Candidate { Pos = p, Yaw = yaw, Cost = Math.Abs(i) * 0.5f + k * 4 + crowd };
                }
            }
        }

        /// <summary>Drops an object at a random free spot, optionally within reach of a reference. Seeded, so results repeat.</summary>
        public bool PlaceScattered(SceneState s, SceneObject o, SceneObject near, ISet<int> ignore, out string why)
        {
            var rnd = new Random(o.Id * 7919 + s.Objects.Count);
            var obstacles = s.Objects.Where(x => x.Id != o.Id && (ignore == null || !ignore.Contains(x.Id))).ToList();
            float reach = near == null ? ScatterReach : 3 + Math.Max(near.Size.X, near.Size.Z) / 2; var mid = near?.Position ?? new Vec3();
            for (int t = 0; t < 120; t++)
            {
                CandidatesTested++;
                o.Position = new Vec3(mid.X + ((float)rnd.NextDouble() * 2 - 1) * reach, 0, mid.Z + ((float)rnd.NextDouble() * 2 - 1) * reach);
                o.Yaw = rnd.Next(360); o.SupportId = 0;
                var b = o.Bounds; float space = t < 60 ? 0.6f : 0.1f;
                if (obstacles.Any(x => !x.Def.Flat && Bounds3.FlatGap(b, x.Bounds) < space) || !Valid(s, o, obstacles)) continue;
                Remember(o, RelationKind.None, new SceneObject[0], -1); why = null; return true;
            }
            o.Position = mid;
            return Place(s, o, RelationKind.Floor, new SceneObject[0], -1, ignore, out why);
        }

        /// <summary>The middle of every lane something may drive in, with its direction, from the outside of the road inwards. Bicycles have their own when there is one.</summary>
        public static List<(float At, float Way)> LanesFor(SceneObject o, SceneObject r)
        {
            int n = r.Lanes == 0 ? 2 : r.Lanes; var l = new List<(float, float)>(); float edge = n * ObjectType.Lane / 2;
            if (o.Type == "bicycle" || o.Type == "skateboard") { float at = r.Bikes ? edge + ObjectType.BikeLane / 2 : Math.Max(0, edge - .55f); l.Add((-at, -90)); l.Add((at, 90)); return l; }
            for (int i = 0; i < (n + 1) / 2; i++) { float at = edge - (i + .5f) * ObjectType.Lane; l.Add((-at, -90)); if (at > .01f) l.Add((at, 90)); }
            return l;
        }

        static IEnumerable<Candidate> Surface(SceneObject o, SceneObject r, bool keepYaw, List<SceneObject> obstacles)
        {
            var neighbours = obstacles.Where(x => x.SupportId == r.Id).Select(x => x.Bounds).ToList();
            float w = r.Def.SurfaceW * r.Scale, d = r.Def.SurfaceD * r.Scale;
            if (r.Def.Road && o.Def.Vehicle)
            {
                // Driving on the right, each in the middle of a lane.
                float reach = Math.Max(0, (w - o.Size.Z) / 2); int n = Math.Max(20, Math.Min(160, (int)Math.Ceiling(reach / 1.5f))), turn = 0;
                foreach (var (at, way) in LanesFor(o, r))
                {
                    for (int i = -n; i <= n; i++)
                    {
                        var local = new Vec3(reach * i / n, r.Def.SurfaceY * r.Scale, at * r.Scale);
                        o.Position = r.Position + local.Rotated(r.Yaw); o.Yaw = r.Yaw + way; var b = o.Bounds; float crowd = 0;
                        foreach (var x in neighbours) crowd += Math.Max(0, 1.2f - Bounds3.FlatGap(b, x)) * 3;
                        yield return new Candidate { Pos = o.Position, Yaw = o.Yaw, Support = r.Id, Cost = Math.Abs(local.X - (way < 0 ? -1.5f : 1.5f)) + crowd + turn * 0.1f };
                    }
                    turn++;
                }
                yield break;
            }
            var turns = keepYaw ? new[] { o.Yaw - r.Yaw } : new[] { 0f, 90f };
            foreach (float turn in turns)
            {
                var foot = o.Foot; float ow = turn == 90f ? foot.Z : foot.X, od = turn == 90f ? foot.X : foot.Z;
                float rx = Math.Max(0, (w - ow) / 2), rz = Math.Max(0, (d - od) / 2);
                const int n = 10;
                for (int i = -n; i <= n; i++) for (int j = -n; j <= n; j++)
                {
                    var local = new Vec3(rx * i / n, r.Def.SurfaceY * r.Scale, rz * j / n + r.Def.SurfaceZ * r.Scale);
                    o.Position = r.Position + local.Rotated(r.Yaw); o.Yaw = r.Yaw + turn;
                    var b = o.Bounds; float crowding = 0;
                    foreach (var x in neighbours) crowding += Math.Max(0, 0.12f - Bounds3.FlatGap(b, x)) * 8; // leave a gap when there is room
                    yield return new Candidate
                    {
                        Pos = o.Position, Yaw = o.Yaw, Support = r.Id,
                        Cost = (float)Math.Sqrt(rx * rx * i * i + rz * rz * j * j) / n + (turn == 90f ? 0.5f : 0) + crowding
                    };
                }
            }
        }

        static IEnumerable<Candidate> Beneath(SceneObject o, SceneObject r)
        {
            const int n = 10;
            for (int i = -n; i <= n; i++) for (int j = -n; j <= n; j++)
            {
                var local = new Vec3(r.Size.X / 2 * i / n, 0, r.Size.Z / 2 * j / n);
                foreach (float turn in new[] { 0f, 90f })
                    yield return new Candidate { Pos = r.Position + local.Rotated(r.Yaw), Yaw = r.Yaw + turn, Support = r.SupportId, Cost = (float)Math.Sqrt(local.X * local.X + local.Z * local.Z) + turn / 200 };
            }
        }

        /// <summary>The surfaces an object beside the reference may rest on: the reference's own support first, then the floor.</summary>
        static IEnumerable<(int id, float y, float cost)> Levels(SceneState s, SceneObject o, SceneObject r)
        {
            var sup = r.SupportId == 0 ? null : s.Find(r.SupportId);
            if (sup != null) yield return (sup.Id, sup.SurfaceY, 0);
            yield return (0, 0, sup == null ? 0 : 10);
        }

        static IEnumerable<Candidate> Beside(SceneState s, SceneObject o, RelationKind kind, SceneObject r, float distance, bool keepYaw)
        {
            float yaw = o.Yaw;
            foreach (var level in Levels(s, o, r))
            {
                bool raised = level.id != 0;
                float ideal = raised ? 0.04f : Math.Min(0.4f, 0.1f + 0.1f * Math.Max(o.Size.X, o.Size.Z));
                if (o.Def.Road && r.Def.Road) ideal = 0;
                float step = raised ? 0.04f : 0.2f;
                bool near = kind == RelationKind.Near || kind == RelationKind.Along;
                float limit = near ? RelationChecker.NearGap : RelationChecker.SideGap;
                for (int side = 0; side < 4; side++) // right, left, front, behind
                {
                    if (!near && kind != SideOf(side)) continue;
                    var dir = side == 0 ? new Vec3(1, 0, 0) : side == 1 ? new Vec3(-1, 0, 0) : side == 2 ? new Vec3(0, 0, -1) : new Vec3(0, 0, 1);
                    o.Yaw = keepYaw || !SceneEngine.Attends(o, r, kind) ? yaw : YawTowards(dir * -1);
                    float useYaw = o.Yaw;
                    o.Position = new Vec3();
                    Bounds3 b = o.Bounds, rb = r.Bounds;
                    float reach = side < 2 ? (b.Max.X - b.Min.X + rb.Max.X - rb.Min.X) / 2 : (b.Max.Z - b.Min.Z + rb.Max.Z - rb.Min.Z) / 2;
                    float slide = side < 2 ? (rb.Max.Z - rb.Min.Z) / 2 : (rb.Max.X - rb.Min.X) / 2;
                    slide = Math.Max(slide, 0.6f) + (raised ? 0 : 1f);
                    int steps = distance >= 0 ? 1 : (int)((limit - ideal) / step) + 1;
                    for (int g = 0; g < steps; g++)
                    {
                        float gap = distance >= 0 ? distance : ideal + g * step;
                        for (int k = -10; k <= 10; k++)
                        {
                            float lat = slide * k / 10;
                            var p = r.Position + dir * (reach + gap) + (side < 2 ? new Vec3(0, 0, lat) : new Vec3(lat, 0, 0));
                            p.Y = level.y;
                            yield return new Candidate { Pos = p, Yaw = useYaw, Support = level.id, Cost = level.cost + (gap - ideal) + 0.7f * Math.Abs(lat) + side * 0.15f };
                        }
                    }
                }
            }
            o.Yaw = yaw;
        }

        static RelationKind SideOf(int side) => side == 0 ? RelationKind.RightOf : side == 1 ? RelationKind.LeftOf : side == 2 ? RelationKind.InFront : RelationKind.Behind;

        static IEnumerable<Candidate> Between(SceneState s, SceneObject o, SceneObject a, SceneObject b)
        {
            var ab = b.Position - a.Position; ab.Y = 0;
            float len = Math.Max(0.01f, Vec3.FlatDistance(a.Position, b.Position));
            var across = new Vec3(-ab.Z / len, 0, ab.X / len);
            foreach (var level in Levels(s, o, a))
            {
                if (level.id != 0 && a.SupportId != b.SupportId) continue;
                for (int i = 0; i <= 14; i++) for (int j = -8; j <= 8; j++)
                {
                    float t = 0.15f + 0.05f * i, lat = 0.1f * j;
                    var p = a.Position + ab * t + across * lat; p.Y = level.y;
                    foreach (float turn in new[] { 0f, 90f })
                        yield return new Candidate { Pos = p, Yaw = o.Yaw + turn, Support = level.id, Cost = level.cost + Math.Abs(t - 0.5f) * len + Math.Abs(lat) + turn / 300 };
                }
            }
        }

        /// <summary>Yaw that turns an object's front (-Z) towards a direction.</summary>
        public static float YawTowards(Vec3 d) => (float)(Math.Atan2(-d.X, -d.Z) * 180 / Math.PI);

        // ---- groups ----

        /// <summary>Spreads objects evenly around a reference, all facing it.</summary>
        public bool PlaceAround(SceneState s, IReadOnlyList<SceneObject> group, SceneObject r, float distance, ISet<int> ignore, out string why)
        {
            why = null;
            var refs = new[] { r };
            var ids = new HashSet<int>(group.Select(g => g.Id));
            var obstacles = s.Objects.Where(x => !ids.Contains(x.Id) && (ignore == null || !ignore.Contains(x.Id))).ToList();
            var rb = r.Bounds;
            int n = group.Count;
            for (float gap = distance >= 0 ? distance : 0.1f; gap <= Math.Max(2.2f, distance); gap += 0.2f)
            {
                for (int mode = 0; mode < 2; mode++)           // 0: equal angles, 1: equal spacing along the perimeter
                    for (int phase = 0; phase < 8; phase++)
                    {
                        CandidatesTested++;
                        bool ok = true;
                        for (int i = 0; i < n && ok; i++)
                        {
                            var o = group[i];
                            float half = Math.Max(o.Size.X, o.Size.Z) / 2;
                            float hx = (rb.Max.X - rb.Min.X) / 2 + half + gap, hz = (rb.Max.Z - rb.Min.Z) / 2 + half + gap;
                            float u = (i + phase / 8f) / n;
                            var off = mode == 0 ? RayToRect(u * 2 * Math.PI - Math.PI / 2, hx, hz) : AlongRect(u, hx, hz);
                            o.Position = new Vec3(r.Position.X + off.X, 0, r.Position.Z + off.Z);
                            o.SupportId = 0;
                            // Along a straight side, face it squarely; past a corner, face the centre.
                            bool alongX = Math.Abs(off.X) <= (rb.Max.X - rb.Min.X) / 2, alongZ = Math.Abs(off.Z) <= (rb.Max.Z - rb.Min.Z) / 2;
                            o.Yaw = YawTowards(alongX ? new Vec3(0, 0, -off.Z) : alongZ ? new Vec3(-off.X, 0, 0) : off * -1);
                            ok = Valid(s, o, obstacles) && RelationChecker.Holds(o, RelationKind.Around, refs, distance);
                            for (int j = 0; j < i && ok; j++) ok = !o.Collides(group[j]);
                        }
                        if (ok && RelationChecker.Encircles(group, r))
                        {
                            foreach (var o in group) Remember(o, RelationKind.Around, refs, distance);
                            return true;
                        }
                    }
                if (distance >= 0) break;
            }
            why = $"There isn't enough free room for {n} {(n > 1 ? Lexicon.Pluralize(group[0].Type) : group[0].Type)} around the {r.Type}.";
            return false;
        }

        static Vec3 RayToRect(double angle, float hx, float hz)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            double k = Math.Min(hx / Math.Max(1e-6, Math.Abs(c)), hz / Math.Max(1e-6, Math.Abs(s)));
            return new Vec3((float)(c * k), 0, (float)(s * k));
        }

        static Vec3 AlongRect(float u, float hx, float hz)
        {
            float w = 2 * hx, d = 2 * hz, t = (u % 1) * 2 * (w + d);
            if (t < w) return new Vec3(-hx + t, 0, -hz);
            t -= w; if (t < d) return new Vec3(hx, 0, -hz + t);
            t -= d; if (t < w) return new Vec3(hx - t, 0, hz);
            return new Vec3(-hx, 0, hz - (t - w));
        }

        /// <summary>Places a row, grid or circle as one rigid block, then hands each member its slot.</summary>
        public bool PlaceLayout(SceneState s, IReadOnlyList<SceneObject> group, Layout layout, RelationKind kind, IReadOnlyList<SceneObject> refs, float distance, ISet<int> ignore, out string why)
        {
            int n = group.Count;
            float cw = group.Max(g => g.Size.X), cd = group.Max(g => g.Size.Z), h = group.Max(g => g.Size.Y);
            float gap = Spacing >= 0 ? Spacing : group[0].Def.FocusPoint && layout != Layout.Circle ? 1.4f : cw > 2.5f ? 1.2f : Math.Min(0.4f, 0.25f * Math.Max(cw, cd));
            var slots = new List<Vec3>(); var yaws = new float[n];
            float w, d;
            if (layout == Layout.Circle)
            {
                float cell = (float)Math.Sqrt(cw * cw + cd * cd) + gap;
                float radius = n < 2 ? 0 : Math.Max(cell * 0.6f, cell / 2 / (float)Math.Sin(Math.PI / n));
                for (int i = 0; i < n; i++)
                {
                    double a = 2 * Math.PI * i / n - Math.PI / 2;
                    var p = new Vec3((float)Math.Cos(a) * radius, 0, (float)Math.Sin(a) * radius);
                    slots.Add(p); yaws[i] = YawTowards(p * -1);
                }
                w = d = 2 * radius + cell;
            }
            else
            {
                bool sideways = kind == RelationKind.LeftOf || kind == RelationKind.RightOf;
                int cols = layout == Layout.Row ? (sideways && refs.Count > 0 ? 1 : n) : Rows > 0 ? Math.Max(1, (n + Rows - 1) / Rows) : Rows < 0 ? -Rows : (int)Math.Ceiling(Math.Sqrt(n));
                int rows = (n + cols - 1) / cols;
                for (int i = 0; i < n; i++) slots.Add(new Vec3((i % cols - (cols - 1) / 2f) * (cw + gap), 0, (i / cols - (rows - 1) / 2f) * (cd + gap)));
                w = cols * (cw + gap) - gap; d = rows * (cd + gap) - gap;
            }
            var block = new SceneObject
            {
                Id = -1, Type = group[0].Type,
                CustomType = new ObjectType { Id = "group", OffRoad = group[0].Def.OffRoad, Size = new Vec3(w, h, d), Solids = new[] { new SolidBox(new Vec3(0, h / 2, 0), new Vec3(w / 2, h / 2, d / 2)) } }
            };
            var skip = new HashSet<int>(ignore ?? new HashSet<int>()); skip.UnionWith(group.Select(g => g.Id));
            if (!Place(s, block, kind == RelationKind.Around ? RelationKind.Near : kind, refs, distance, skip, out why) && !(Further != null && !Baseline && refs.Count == 1 && distance < 0 && group[0].Def.Outdoor && (kind == RelationKind.InFront || kind == RelationKind.Behind || kind == RelationKind.LeftOf || kind == RelationKind.RightOf || kind == RelationKind.Near) && Further(block, refs[0], kind, skip))) return false;
            for (int i = 0; i < n; i++)
            {
                group[i].Position = block.Position + slots[i].Rotated(block.Yaw);
                group[i].Yaw = block.Yaw + yaws[i];
                group[i].SupportId = block.SupportId;
                Remember(group[i], kind, refs, -1);
                if (!RelationChecker.Holds(group[i], group[i].Relation, refs)) Remember(group[i], RelationKind.None, new SceneObject[0], -1);
            }
            return true;
        }

        // ---- baseline ----

        static void PlaceBaseline(SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs, float distance)
        {
            const float off = 1.5f;
            var p = refs.Count > 0 ? refs[0].Position : new Vec3();
            o.SupportId = refs.Count > 0 ? refs[0].SupportId : 0;
            switch (kind)
            {
                case RelationKind.On: if (refs.Count > 0) { p.Y += refs[0].Size.Y; o.SupportId = refs[0].Id; } break;
                case RelationKind.LeftOf: p.X -= off; break;
                case RelationKind.RightOf: case RelationKind.Near: case RelationKind.Around: p.X += off; break;
                case RelationKind.InFront: p.Z -= off; break;
                case RelationKind.Behind: p.Z += off; break;
                case RelationKind.Between: if (refs.Count > 1) p = (p + refs[1].Position) * 0.5f; break;
            }
            o.Position = p;
            Remember(o, kind, refs, distance);
        }
    }
}
