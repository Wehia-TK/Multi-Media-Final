using UnityEngine;
using UnityEngine.InputSystem;

namespace SceneSpeak.App
{
    /// <summary>Right-drag orbits, middle-drag pans, wheel zooms. Follows the content until the user takes over.</summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        public Vector3 Target = new Vector3(0, 0.4f, 0);
        public float Yaw = 24, Pitch = 9, Distance = 12;
        public bool PointerOverUi;
        Vector3 target; float yaw, pitch, distance; bool manual;
        /// <summary>Keeps the current view until the scene is cleared or Recentre is pressed.</summary>
        public void Hold() => manual = true;
        public void Release() => manual = false;

        /// <summary>The bigger the scene, the further away one can go.</summary>
        public static float Most => Mathf.Max(110, Nature.Reach * 2.4f);

        void Start() { GetComponent<Camera>().farClipPlane = 2200; Jump(); }
        public void Jump() { target = Target; yaw = Yaw; pitch = Pitch; distance = Distance; Apply(); }

        /// <summary>Frames the given bounds unless the user has moved the camera.</summary>
        public void Frame(Bounds b, bool force = false)
        {
            if (manual && !force) return;
            manual = false;
            // A city is seen from above its streets and in front of the surrounding trees, even if that crops a tower.
            bool wide = Mathf.Max(b.extents.x, b.extents.z) > 14;
            Target = new Vector3(b.center.x, force || !wide ? b.center.y : Mathf.Min(b.center.y, 10f), b.center.z);
            if (!force && wide && Pitch < 28) { level = Pitch; Pitch = 28; } else if (!force && !wide && level >= 0) { Pitch = level; level = -1; }
            if (wide && !force) { b.SetMinMax(b.min, new Vector3(b.max.x, Mathf.Min(b.max.y, 10), b.max.z)); Distance = Mathf.Clamp(Fit(b) * (Mathf.Max(b.extents.x, b.extents.z) > 32 ? .85f : 1), 30, Most); return; }
            Distance = Mathf.Max(Mathf.Clamp(b.extents.magnitude * 2.0f + 1.5f + b.extents.y * .5f, 5, Most), Fit(b));
        }
        float level = -1;

        /// <summary>The nearest distance at which the whole box is inside the part of the window that the interface leaves free.</summary>
        float Fit(Bounds b)
        {
            var cam = GetComponent<Camera>(); float ty = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tx = ty * cam.aspect; var r = Quaternion.Euler(Pitch, Yaw, 0); var back = Quaternion.Inverse(r);
            for (float d = 5; d < Most; d *= 1.04f)
            {
                var at = From(Target, r, d); bool all = true;
                for (int i = 0; i < 8 && all; i++)
                {
                    var p = back * (b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)) - at);
                    all = p.z > 0.3f && p.x > -0.96f * p.z * tx && p.x < 0.56f * p.z * tx && p.y > -0.8f * p.z * ty && p.y < 0.95f * p.z * ty;
                }
                if (all) return d;
            }
            return Most;
        }

        // The side panel covers the right of the window, so aim slightly right to centre the scene in the free area.
        static Vector3 From(Vector3 target, Quaternion r, float d) => target - r * Vector3.forward * d + r * Vector3.right * d * 0.15f - r * Vector3.up * d * 0.045f;

        void LateUpdate()
        {
            var m = Mouse.current;
            if (m != null && !PointerOverUi)
            {
                var d = m.delta.ReadValue();
                if (m.rightButton.isPressed && d != Vector2.zero) { Yaw += d.x * 0.25f; Pitch = Mathf.Clamp(Pitch - d.y * 0.2f, 2, 88); manual = true; }
                if (m.middleButton.isPressed && d != Vector2.zero)
                {
                    var flat = Quaternion.Euler(0, Yaw, 0);
                    Target -= flat * new Vector3(d.x, 0, d.y) * Distance * 0.0015f;
                    float r = Nature.Reach; Target = new Vector3(Mathf.Clamp(Target.x, -r, r), Target.y, Mathf.Clamp(Target.z, -r, r)); manual = true;
                }
                float s = m.scroll.ReadValue().y;
                if (s != 0) { Distance = Mathf.Clamp(Distance * (s > 0 ? 0.9f : 1.11f), 1.5f, Most); manual = true; }
            }
            float k = 1 - Mathf.Exp(-9 * Time.deltaTime);
            target = Vector3.Lerp(target, Target, k); yaw = Mathf.LerpAngle(yaw, Yaw, k); pitch = Mathf.Lerp(pitch, Pitch, k); distance = Mathf.Lerp(distance, Distance, k);
            Apply();
        }

        void Apply()
        {
            var r = Quaternion.Euler(pitch, yaw, 0);
            // Never below the ground or inside a hill.
            transform.SetPositionAndRotation(From(target, r, distance), r);
            var at = transform.position; float low = Nature.Hills(new Vector2(at.x, at.z)); low += low > 0 ? 1.2f : 0.25f; if (at.y < low) transform.position = new Vector3(at.x, low, at.z);
        }
    }
}
