using UnityEngine;
using UnityEngine.InputSystem;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// The only class that reads keyboard and mouse (new Input System). WASD move, mouse aim mapped into canvas
    /// pixels by the camera rig, LMB hold fire, RMB wave shot, wheel or R swap weapon, Space/Q abilities,
    /// F/G/H partner orders. "Pressed this frame" events are latched in Update and consumed by the next
    /// Decide() call, so no press is lost between render frames and fixed steps. Only presses made during a wave count: the Space
    /// that starts a wave or keys pressed in the pause menu must not dash or swap weapons afterwards.
    /// </summary>
    public sealed class HumanInputBrain : MonoBehaviour, IPlayerBrain
    {
        /// <summary>Maps a screen pixel (origin bottom-left) to an arena point (the presentation's camera knows the view).</summary>
        public System.Func<Vector2, Vector2> ScreenToSim;

        /// <summary>Is "Frau Muschel" on? Aims and fires at the closest vampire in weapon range until the mouse button is held.</summary>
        public System.Func<bool> AutoAim;

        /// <summary>Does a menu or text field own the keyboard and mouse? The hero then stands still (between waves the arena keeps running under the menu).</summary>
        public System.Func<bool> InputBlocked;

        bool _swap, _space, _q, _alt;
        PartnerOrder _order;
        Vector2 _aim;
        bool _hasAim;
        PlayerBody _owner;
        RunPhase _lastPhase = RunPhase.Title;

        /// <summary>Adds the brain to the body's GameObject and makes it the body's brain.</summary>
        public static HumanInputBrain Attach(PlayerBody body, System.Func<Vector2, Vector2> screenToSim)
        {
            var b = body.gameObject.AddComponent<HumanInputBrain>();
            b.ScreenToSim = screenToSim;
            b._owner = body;
            body.Brain = b;
            return b;
        }

        /// <summary>May presses of this frame become actions? Only if the wave runs and already ran a frame ago.</summary>
        public static bool AcceptsPresses(RunPhase lastFrame, RunPhase now) => lastFrame == RunPhase.Playing && now == RunPhase.Playing;

        /// <summary>Does auto-aim replace the mouse this tick? Not while the player fires, and not for the Focus order: that one marks the enemy under the mouse.</summary>
        public static bool AutoAims(bool enabled, bool firing, PartnerOrder order) => enabled && !firing && order != PartnerOrder.Focus;

        void DropPresses() { _alt = _swap = _space = _q = false; _order = PartnerOrder.None; }

        void Update()
        {
            var phase = _owner != null && _owner.Arena != null ? _owner.Arena.Phase : RunPhase.Playing;
            bool accept = AcceptsPresses(_lastPhase, phase) && !(InputBlocked?.Invoke() ?? false);
            _lastPhase = phase;
            if (!accept) { DropPresses(); return; }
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
            bool blocked = InputBlocked?.Invoke() ?? false;
            if (kb != null && !blocked)
            {
                cmd.Move = new Vector2((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                                       (kb.sKey.isPressed ? 1f : 0f) - (kb.wKey.isPressed ? 1f : 0f));
            }
            if (ms != null && !blocked) cmd.Fire = ms.leftButton.isPressed;
            var arena = body.Arena;
            if (arena != null && ms != null && TryMouseToSim(arena, ms.position.ReadValue(), out var p)) { _aim = p; _hasAim = true; }
            cmd.AimPoint = _hasAim ? _aim : body.Position + body.Facing * 50f;
            if (AutoAims(AutoAim?.Invoke() ?? false, cmd.Fire, _order) && AutoTarget(body) is SimEntity target) { cmd.AimPoint = target.Position; cmd.Fire = true; }
            cmd.AltFire = _alt; cmd.SwapWeapon = _swap; cmd.Space = _space; cmd.Q = _q; cmd.Order = _order;
            DropPresses();
            return cmd;
        }

        /// <summary>Port of autoTarget: closest vampire or boss inside the reach of the weapon in hand, null outside a wave.</summary>
        public static SimEntity AutoTarget(HeroBody body)
        {
            var arena = body.Arena;
            if (arena == null || arena.Phase != RunPhase.Playing) return null;
            var t = arena.Config.Tuning; var st = arena.Run.Stats;
            bool katana = arena.Get<IPlayerInfo>()?.UsingKatana ?? false;
            float range = katana ? t.katanaRadius * st.katanaRange + t.autoAimKatanaMargin : t.pistolRange * st.pistolRange;
            return arena.Roster.ClosestHostile(body.Position, range);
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
