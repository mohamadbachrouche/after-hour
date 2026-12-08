using UnityEngine;
using UnityEngine.InputSystem;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// The only class that reads keyboard and mouse (new Input System). WASD move, mouse aim via a ray onto
    /// the arena ground plane, LMB hold fire, RMB wave shot, wheel or R swap weapon, Space/Q abilities,
    /// F/G/H partner orders. "Pressed this frame" events are latched in Update and consumed by the next
    /// Decide() call, so no press is lost between render frames and fixed steps.
    /// </summary>
    public sealed class HumanInputBrain : MonoBehaviour, IPlayerBrain
    {
        /// <summary>Camera used to turn the mouse position into an arena point.</summary>
        public Camera Camera;

        bool _swap, _space, _q, _alt;
        PartnerOrder _order;
        Vector2 _aim;
        bool _hasAim;

        /// <summary>Adds the brain to the body's GameObject and makes it the body's brain.</summary>
        public static HumanInputBrain Attach(PlayerBody body, Camera camera)
        {
            var b = body.gameObject.AddComponent<HumanInputBrain>();
            b.Camera = camera;
            body.Brain = b;
            return b;
        }

        void Update()
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame) _swap = true;
                if (kb.spaceKey.wasPressedThisFrame) _space = true;
                if (kb.qKey.wasPressedThisFrame) _q = true;
                if (kb.fKey.wasPressedThisFrame) _order = PartnerOrder.Follow;
                if (kb.gKey.wasPressedThisFrame) _order = PartnerOrder.Hold;
                if (kb.hKey.wasPressedThisFrame) _order = PartnerOrder.Focus;
            }
            if (ms != null)
            {
                if (Mathf.Abs(ms.scroll.ReadValue().y) > 0.01f) _swap = true;
                if (ms.rightButton.wasPressedThisFrame) _alt = true;
            }
        }

        public PlayerCommand Decide(HeroBody body, float dt)
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            var cmd = new PlayerCommand();
            if (kb != null)
            {
                cmd.Move = new Vector2((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                                       (kb.sKey.isPressed ? 1f : 0f) - (kb.wKey.isPressed ? 1f : 0f));
            }
            if (ms != null) cmd.Fire = ms.leftButton.isPressed;
            var arena = body.Arena;
            if (arena != null && ms != null && TryMouseToSim(arena, ms.position.ReadValue(), out var p)) { _aim = p; _hasAim = true; }
            cmd.AimPoint = _hasAim ? _aim : body.Position + body.Facing * 50f;
            cmd.AltFire = _alt; cmd.SwapWeapon = _swap; cmd.Space = _space; cmd.Q = _q; cmd.Order = _order;
            _alt = _swap = _space = _q = false; _order = PartnerOrder.None;
            return cmd;
        }

        bool TryMouseToSim(Arena arena, Vector2 screen, out Vector2 sim)
        {
            sim = default;
            var cam = Camera != null ? Camera : Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, arena.transform.position);
            if (!plane.Raycast(ray, out float enter)) return false;
            sim = arena.ToSim(ray.GetPoint(enter));
            return true;
        }
    }
}
