using UnityEngine;
using UnityEngine.InputSystem;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// The only class that reads keyboard and mouse (new Input System). WASD move, mouse aim mapped into canvas
    /// pixels by the camera rig, LMB hold fire, RMB wave shot, wheel or R swap weapon, Space/Q abilities,
    /// F/G/H partner orders. "Pressed this frame" events are latched in Update and consumed by the next
    /// Decide() call, so no press is lost between render frames and fixed steps.
    /// </summary>
    public sealed class HumanInputBrain : MonoBehaviour, IPlayerBrain
    {
        /// <summary>Maps a screen pixel (origin bottom-left) to an arena point (the presentation's camera knows the view).</summary>
        public System.Func<Vector2, Vector2> ScreenToSim;

        bool _swap, _space, _q, _alt;
        PartnerOrder _order;
        Vector2 _aim;
        bool _hasAim;

        /// <summary>Adds the brain to the body's GameObject and makes it the body's brain.</summary>
        public static HumanInputBrain Attach(PlayerBody body, System.Func<Vector2, Vector2> screenToSim)
        {
            var b = body.gameObject.AddComponent<HumanInputBrain>();
            b.ScreenToSim = screenToSim;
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
            if (ScreenToSim == null) return false;
            sim = ScreenToSim(screen);
            return true;
        }
    }
}
