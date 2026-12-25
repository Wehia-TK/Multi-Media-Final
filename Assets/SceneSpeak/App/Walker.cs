using SceneSpeak.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SceneSpeak.App
{
    /// <summary>First-person view: W A S D or arrows to walk, mouse to look, Shift to run, Space to jump. Footing decides where one can go.</summary>
    public sealed class Walker : MonoBehaviour
    {
        const float Pace = 2.6f, Run = 6.2f, Leap = 4.4f, Weight = 11;
        public bool Active { get; private set; }
        /// <summary>False while a command is being typed, so W A S D are letters.</summary>
        public bool Listening = true;
        /// <summary>Walks by itself; used by the demo script.</summary>
        public Vector3 Push;
        public Vec3 At { get; private set; }
        public float Yaw { get; private set; }

        OrbitCamera orbit; Camera cam; Footing footing; float pitch, fall, stride, bob, eye, fov; Vector3 speed;

        void Awake() { cam = GetComponent<Camera>(); orbit = GetComponent<OrbitCamera>(); fov = cam.fieldOfView; }

        /// <summary>Call after every change to the scene.</summary>
        public void Know(SceneState s)
        {
            footing = new Footing(s, (x, z) => Nature.Hills(new Vector2(x, z)));
            if (Active && footing.Blocked(At)) At = footing.Free(At); // something was built right here
        }

        public void Enter(SceneState s, SceneObject at)
        {
            Know(s); var start = at != null ? footing.InFrontOf(at) : Footing.Entrance(s, footing, orbit.Yaw);
            Place(start.At, start.Yaw, at == null ? 2 : Mathf.Clamp(Mathf.Atan2(Footing.Eye - at.Position.Y - at.Size.Y * .55f, Vec3.FlatDistance(start.At, at.Position)) * Mathf.Rad2Deg, -13, 30));
            if (Active) return;
            Active = true; orbit.enabled = false; cam.fieldOfView = 64;
        }

        public void Place(Vec3 at, float yaw, float look) { At = at; Yaw = yaw; pitch = look; fall = 0; speed = Vector3.zero; eye = at.Y; }

        public void Leave()
        {
            if (!Active) return;
            Active = false; orbit.enabled = true; cam.fieldOfView = fov; Hold(false);
        }

        /// <summary>Hides the mouse pointer and keeps it in the window while looking around.</summary>
        public void Hold(bool on) { Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        void Update()
        {
            if (!Active || footing == null) return;
            float dt = Mathf.Min(Time.deltaTime, .1f); var k = Keyboard.current; var m = Mouse.current; var want = Vector3.zero; bool jump = false;
            if (Listening && k != null)
            {
                float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0), z = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                want = Vector3.ClampMagnitude(new Vector3(x, 0, z), 1) * (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed ? Run : Pace); jump = k.spaceKey.isPressed;
                if (m != null && Cursor.lockState == CursorLockMode.Locked) { var d = m.delta.ReadValue(); Yaw += d.x * .11f; pitch = Mathf.Clamp(pitch - d.y * .1f, -80, 80); }
            }
            Step(want + Push, jump, dt);
        }

        /// <summary>One frame of walking; also used by the demo script.</summary>
        public void Step(Vector3 want, bool jump, float dt)
        {
            speed = Vector3.Lerp(speed, want, 1 - Mathf.Exp(-10 * dt)); var at = At; float far = 0;
            if (speed.sqrMagnitude > 1e-4f) { var to = footing.Move(at, new Vec3(speed.x, 0, speed.z).Rotated(Yaw) * dt); far = Vec3.FlatDistance(to, at); at = to; }
            float ground = footing.Ground(at); bool standing = at.Y <= ground + .03f && fall <= 0;
            if (standing) { at.Y = ground; fall = jump ? Leap : 0; }
            if (!standing || jump)
            {
                fall -= Weight * dt; var to = at; to.Y = Mathf.Max(ground, at.Y + fall * dt);
                if (fall > 0 && footing.Blocked(to)) fall = 0; else at = to; // bumped into something overhead
            }
            At = at; stride += far * 2.1f; bob = Mathf.Lerp(bob, standing && far > 0 ? 1 : 0, 1 - Mathf.Exp(-8 * dt));
            eye = standing ? Mathf.Lerp(eye, at.Y, 1 - Mathf.Exp(-14 * dt)) : at.Y; // stairs feel like a ramp
        }

        void LateUpdate()
        {
            if (!Active) return;
            transform.SetPositionAndRotation(new Vector3(At.X, eye + Footing.Eye + Mathf.Sin(stride * Mathf.PI) * .022f * bob, At.Z), Quaternion.Euler(pitch, Yaw, 0));
        }

        void OnDisable() => Hold(false);
    }
}
