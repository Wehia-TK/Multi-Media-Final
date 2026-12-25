using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak.Core
{
    /// <summary>Decides whether a spatial relationship holds, from final geometry only. Used by the solver and by the evaluation.</summary>
    public static class RelationChecker
    {
        const float Eps = 0.02f;
        public const float NearGap = 1.5f, SideGap = 4f;

        public static bool Holds(SceneObject o, RelationKind kind, IReadOnlyList<SceneObject> refs, float distance = -1)
        {
            var b = o.Bounds;
            if (refs.Count == 0)
            {
                switch (kind)
                {
                    case RelationKind.LeftOf: return o.Position.X <= -1;
                    case RelationKind.RightOf: return o.Position.X >= 1;
                    case RelationKind.InFront: return o.Position.Z <= -1;
                    case RelationKind.Behind: return o.Position.Z >= 1;
                    case RelationKind.Center: return Vec3.FlatDistance(o.Position, new Vec3()) <= 3;
                    case RelationKind.Corner: return In(WallGap(b, true, distance), 1.3f) && In(WallGap(b, false, distance), 1.3f);
                    case RelationKind.Wall: return In(Math.Min(WallGap(b, true, distance), WallGap(b, false, distance)), 0.6f);
                    default: return true;
                }
            }
            var r = refs[0];
            var rb = r.Bounds;
            float gap = Bounds3.FlatGap(b, rb);
            bool distanceOk = distance < 0 || Math.Abs(gap - distance) <= 0.25f;
            float dx = Math.Abs(o.Position.X - r.Position.X), dz = Math.Abs(o.Position.Z - r.Position.Z);
            float hx = (b.Max.X - b.Min.X + rb.Max.X - rb.Min.X) / 2, hz = (b.Max.Z - b.Min.Z + rb.Max.Z - rb.Min.Z) / 2;
            float side = Math.Max(SideGap, distance + 0.25f);
            switch (kind)
            {
                case RelationKind.On:
                    return Math.Abs(o.Position.Y - r.SurfaceY) <= Eps && o.FitsOnSurfaceOf(r, Eps);
                case RelationKind.Under:
                    var local = (o.Position - r.Position).Rotated(-r.Yaw);
                    return (o.Type == "rug" || o.Position.Y + o.Size.Y <= r.Position.Y + r.Def.Clearance * r.Scale + Eps)
                        && Math.Abs(local.X) <= r.Size.X / 2 && Math.Abs(local.Z) <= r.Size.Z / 2;
                case RelationKind.LeftOf: return distanceOk && b.Max.X <= rb.Min.X + Eps && rb.Min.X - b.Max.X <= side && dz <= dx + hz;
                case RelationKind.RightOf: return distanceOk && b.Min.X >= rb.Max.X - Eps && b.Min.X - rb.Max.X <= side && dz <= dx + hz;
                case RelationKind.InFront: return distanceOk && b.Max.Z <= rb.Min.Z + Eps && rb.Min.Z - b.Max.Z <= side && dx <= dz + hx;
                case RelationKind.Behind: return distanceOk && b.Min.Z >= rb.Max.Z - Eps && b.Min.Z - rb.Max.Z <= side && dx <= dz + hx;
                case RelationKind.Near: return distance < 0 ? gap <= NearGap + Eps : distanceOk;
                case RelationKind.Around: return gap <= 2.5f;
                case RelationKind.Along:
                {
                    var at = (o.Position - r.Position).Rotated(-r.Yaw); double turn = (o.Yaw - r.Yaw) * Math.PI / 180; float deep = (float)(Math.Abs(Math.Cos(turn)) * o.Size.Z + Math.Abs(Math.Sin(turn)) * o.Size.X) / 2, beside = Math.Abs(at.Z) - r.Size.Z / 2 - deep;
                    return Math.Abs(at.X) <= r.Size.X / 2 + 0.5f && beside >= -Eps && beside <= 4 + Eps;
                }
                case RelationKind.Link: return gap <= 0.6f && (refs.Count < 2 || Bounds3.FlatGap(b, refs[1].Bounds) <= 0.6f) || refs.Count == 2;
                case RelationKind.Between:
                    if (refs.Count < 2) return false;
                    var a = refs[0].Position; var ab = refs[1].Position - a; var ao = o.Position - a;
                    float len2 = ab.X * ab.X + ab.Z * ab.Z;
                    if (len2 < 1e-4f) return false;
                    float t = (ao.X * ab.X + ao.Z * ab.Z) / len2;
                    float lateral = Math.Abs(ao.X * ab.Z - ao.Z * ab.X) / (float)Math.Sqrt(len2);
                    return t > 0.15f && t < 0.85f && lateral <= 0.8f;
                default: return true;
            }
        }

        static bool In(float gap, float most) => gap >= -Eps && gap <= most;
        /// <summary>For corners and walls the distance is half the width of the room they belong to; negative means the whole world.</summary>
        static float WallGap(Bounds3 b, bool x, float room) => (room > 0 ? room : Catalog.RoomHalf) - (x ? Math.Max(-b.Min.X, b.Max.X) : Math.Max(-b.Min.Z, b.Max.Z));

        public static bool Holds(SceneState s, SceneObject o)
        {
            var refs = o.RefIds.Select(s.Find).ToList();
            if (refs.Any(r => r == null)) return false;
            return Holds(o, o.Relation, refs, o.Distance);
        }

        /// <summary>For three or more objects around another: no side may be left empty.</summary>
        public static bool Encircles(IReadOnlyList<SceneObject> group, SceneObject center)
        {
            if (group.Count < 3) return true;
            var angles = group.Select(g => Math.Atan2(g.Position.Z - center.Position.Z, g.Position.X - center.Position.X)).OrderBy(a => a).ToList();
            double widest = angles[0] + 2 * Math.PI - angles[angles.Count - 1];
            for (int i = 1; i < angles.Count; i++) widest = Math.Max(widest, angles[i] - angles[i - 1]);
            return widest <= Math.Min(Math.PI * 1.1, 2 * Math.PI / group.Count * 1.8);
        }

        /// <summary>Resting on the floor or fully on a support's surface.</summary>
        public static bool Supported(SceneState s, SceneObject o)
        {
            if (o.SupportId == 0) return Math.Abs(o.Position.Y) <= Eps;
            var sup = s.Find(o.SupportId);
            return sup != null && Math.Abs(o.Position.Y - sup.SurfaceY) <= Eps && o.FitsOnSurfaceOf(sup, Eps);
        }

        public static bool InRoom(SceneObject o)
        {
            var b = o.Bounds; const float h = Catalog.RoomHalf + Eps;
            return b.Min.X >= -h && b.Max.X <= h && b.Min.Z >= -h && b.Max.Z <= h;
        }

        public static int CountOverlaps(SceneState s)
        {
            int n = 0;
            for (int i = 0; i < s.Objects.Count; i++)
                for (int j = i + 1; j < s.Objects.Count; j++)
                    if (s.Objects[i].Collides(s.Objects[j])) n++;
            return n;
        }
    }
}
