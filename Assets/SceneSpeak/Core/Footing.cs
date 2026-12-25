using System;
using System.Collections.Generic;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Where someone walking through the scene can stand and go. Uses the same solid boxes as the placement rules:
    /// low flat ones are ground, bridges and stairs can be climbed, everything else is in the way.
    /// </summary>
    public sealed class Footing
    {
        public const float Radius = 0.28f, Height = 1.72f, Eye = 1.62f, StepUp = 0.45f, Wade = 0.35f;
        /// <summary>How far from the middle one can walk: a good way past the outermost object.</summary>
        public readonly float Limit = 62;

        struct Block { public SolidBox Box; public float Top, Bottom, Reach; public bool Ground; }
        readonly List<Block> blocks = new List<Block>(); readonly List<SceneObject> ponds = new List<SceneObject>();
        /// <summary>Height of the bare land at a point.</summary>
        readonly Func<float, float, float> land;

        public Footing(SceneState s, Func<float, float, float> land = null)
        {
            this.land = land ?? ((x, z) => 0);
            foreach (var o in s.Objects) Limit = Math.Max(Limit, Vec3.FlatDistance(o.Position, new Vec3()) + Math.Max(o.Size.X, o.Size.Z) / 2 + 20);
            foreach (var o in s.Objects)
            {
                if (o.Def.Water && o.Def.Flat) { ponds.Add(o); continue; }
                var d = o.Def; bool ground = d.Flat || d.CanSupport || o.Type == "bridge" || o.Type == "stairs";
                foreach (var b in o.Solids())
                {
                    float top = b.Center.Y + b.Half.Y, bottom = b.Center.Y - b.Half.Y; if (!ground && top < 0.12f) continue; // an apple or a plate
                    blocks.Add(new Block { Box = b, Top = top, Bottom = bottom, Ground = ground, Reach = (float)Math.Sqrt(b.Half.X * b.Half.X + b.Half.Z * b.Half.Z) + Radius });
                }
            }
        }

        static float Gap(in Block b, Vec3 p)
        {
            float x = p.X - b.Box.Center.X, z = p.Z - b.Box.Center.Z; if (Math.Abs(x) > b.Reach || Math.Abs(z) > b.Reach) return 1e6f;
            var l = new Vec3(x, 0, z).Rotated(-b.Box.Yaw); float dx = Math.Max(Math.Abs(l.X) - b.Box.Half.X, 0), dz = Math.Max(Math.Abs(l.Z) - b.Box.Half.Z, 0);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The height the feet come to rest at. <paramref name="at"/>.Y is where they are now.</summary>
        public float Ground(Vec3 at)
        {
            float y = land(at.X, at.Z);
            foreach (var p in ponds)
            {
                var l = (at - p.Position).Rotated(-p.Yaw); var h = p.Size * 0.5f; float x = l.X / h.X, z = l.Z / h.Z, edge = x * x + z * z;
                if (edge < 1) y = Math.Min(y, -Wade * Math.Min(1, (1 - edge) * 3));
            }
            foreach (var b in blocks) if (b.Ground && b.Top > y && b.Top <= at.Y + StepUp && Gap(b, at) < 0.1f) y = b.Top;
            return y;
        }

        /// <summary>Would a person standing with their feet at this point be inside something?</summary>
        public bool Blocked(Vec3 at)
        {
            if (at.X * at.X + at.Z * at.Z > Limit * Limit) return true;
            foreach (var b in blocks)
            {
                if (b.Bottom >= at.Y + Height || b.Top <= at.Y + (b.Ground ? StepUp : 0.05f)) continue;
                if (Gap(b, at) < Radius) return true;
            }
            return false;
        }

        /// <summary>Takes a step, sliding along whatever is in the way.</summary>
        public Vec3 Move(Vec3 at, Vec3 step)
        {
            float far = (float)Math.Sqrt(step.X * step.X + step.Z * step.Z); int n = Math.Max(1, (int)Math.Ceiling(far / 0.15f)); step = step * (1f / n);
            for (int i = 0; i < n; i++)
            {
                bool moved = false;
                foreach (float turn in Turns)
                {
                    var to = at + step.Rotated(turn) * (float)Math.Cos(turn * Math.PI / 180); if (Blocked(to)) continue;
                    at = to; moved = true; break;
                }
                if (!moved) break;
            }
            return at;
        }
        static readonly float[] Turns = { 0, 15, -15, 30, -30, 45, -45, 60, -60, 75, -75, 88, -88 };

        /// <summary>The nearest free place to stand on the ground.</summary>
        public Vec3 Free(Vec3 near, float within = 30)
        {
            for (float r = 0; r <= within; r += 0.4f)
                for (int k = 0, n = Math.Max(1, (int)(r * 6)); k < n; k++)
                {
                    var p = new Vec3(near.X, 0, near.Z) + new Vec3(0, 0, -r).Rotated(360f * k / n); p.Y = land(p.X, p.Z);
                    if (Blocked(p)) continue; float g = Ground(p); if (g > p.Y + 0.3f || g < p.Y - 0.05f) continue; // not on a table, not in the pond
                    p.Y = g; return p;
                }
            return new Vec3(near.X, land(near.X, near.Z), near.Z);
        }

        /// <summary>A place in front of an object, far enough back to see it, and the direction to look in.</summary>
        public (Vec3 At, float Yaw) InFrontOf(SceneObject o)
        {
            var z = o.Size; float back = z.Z / 2 + Math.Min(9, Math.Max(1.3f, z.Y * 0.8f)); var at = Free(o.Position + new Vec3(0, 0, -back).Rotated(o.Yaw));
            return (at, LookAt(at, o.Position));
        }

        /// <summary>A place at the edge of the scene looking in: on the nearest road or path when there is one.</summary>
        public static (Vec3 At, float Yaw) Entrance(SceneState s, Footing f, float yaw)
        {
            if (s.Objects.Count == 0) return (f.Free(new Vec3()), yaw);
            var main = s.Objects.FindAll(o => o.Def.Path || o.Def.Road); var mid = new Vec3(); foreach (var o in s.Objects) mid += o.Position * (1f / s.Objects.Count);
            float Worth(SceneObject o) => Math.Min(o.Size.X, 60) - Vec3.FlatDistance(o.Position, mid) * .8f; main.Sort((a, b) => Worth(b).CompareTo(Worth(a)));
            if (main.Count > 0 && main[0].Def.Road)
            {
                // On the pavement of the longest road, at its end or, when that is far from everything, a little way before the first things along it.
                var r = main[0]; float end = Math.Max(0, r.Size.X / 2 - 2), side = r.Size.Z / 2 - ObjectType.Pavement * r.Scale / 2, first = end; foreach (var o in s.Objects) if (o != r && !o.Def.Road) first = Math.Min(first, (o.Position - r.Position).Rotated(-r.Yaw).X);
                float x = Math.Max(-end, Math.Min(end - 4, first - 8)); var at = f.Free(r.Position + new Vec3(x, 0, -side).Rotated(r.Yaw)); return (at, LookAt(at, r.Position + new Vec3(Math.Min(end, x + 40), 0, side).Rotated(r.Yaw)));
            }
            float reach = 0; var look = new Vec3(0, 0, 1).Rotated(yaw); foreach (var o in s.Objects) { var d = mid - o.Position; reach = Math.Max(reach, d.X * look.X + d.Z * look.Z + Math.Max(o.Size.X, o.Size.Z) / 2); }
            var stand = f.Free(mid - look * (Math.Min(reach, 25) + 2.5f)); return (stand, LookAt(stand, mid));
        }

        /// <summary>Camera heading (0 looks along +Z) from one point to another.</summary>
        public static float LookAt(Vec3 from, Vec3 to) => (float)(Math.Atan2(to.X - from.X, to.Z - from.Z) * 180 / Math.PI);
    }
}
