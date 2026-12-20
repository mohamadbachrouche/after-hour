using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Enemies
{
    /// <summary>
    /// The original vampire AI (updateEnemies): every type chases the player's chase point
    /// (decoy while the player is hidden); glowstick ravers zigzag; the thrower flees when close,
    /// strafes at medium range and throws bottles. Melee vampires without an attack slot (<see cref="AttackSlots"/>)
    /// circle on a ring around the player instead of piling in. It only returns a <see cref="VampireCommand"/>;
    /// <see cref="VampireBody"/> executes it. Swap this brain for a bot/ML brain without touching rules.
    /// </summary>
    public sealed class ScriptedVampireBrain : IVampireBrain
    {
        readonly Arena _a;
        readonly EnemyDef _def;
        readonly float _phase;
        float _nextThrow;

        public ScriptedVampireBrain(Arena arena, EnemyDef def)
        {
            _a = arena; _def = def;
            var c = arena.Config.Enemies;
            _phase = arena.Rng.Range(0f, Mathf.PI * 2f);
            _nextThrow = arena.SimTime + (c.firstThrowMin + arena.Rng.Value * c.firstThrowRand) / Mathf.Max(0.1f, arena.Tempo);
        }

        public VampireCommand Decide(HostileBody body, float dt)
        {
            var cmd = new VampireCommand { SpeedMul = 1f };
            var hero = _a.Get<IPlayerInfo>()?.Body;
            if (hero == null) return cmd;
            var c = _a.Config.Enemies;
            bool hidden = hero.Hidden;
            Vector2 d = hero.ChasePoint - body.Position;
            float dist = d.magnitude;
            if (dist < 1e-3f) dist = 1e-3f;
            Vector2 dir = d / dist;
            if (_def.zigzag)
            {
                float s = Mathf.Sin(_a.SimTime * c.zigzagFreq + _phase) * c.zigzagAmp;
                dir += new Vector2(-d.y / dist * s, d.x / dist * s);
            }
            if (!_def.ranged && body is VampireBody vb && !vb.HasAttackSlot && c.attackSlots > 0)
            {
                // wait for a slot: back off inside the ring, circle on it, chase only from outside it
                Vector2 side = new Vector2(-d.y / dist, d.x / dist) * (_phase < Mathf.PI ? 1f : -1f);
                if (dist < c.slotWaitRadius) dir = -dir * 0.6f + side * 0.8f;
                else if (dist < c.slotWaitRadius + c.slotWaitBand) dir = side;
            }
            if (_def.ranged)
            {
                if (dist < c.fleeDist) dir = -dir;
                else if (dist < c.strafeDist) dir = new Vector2(-dir.y, dir.x) * c.strafeMul;
                if (_a.SimTime > _nextThrow && dist < c.throwRange && !hidden)
                {
                    _nextThrow = _a.SimTime + (c.throwMin + _a.Rng.Value * c.throwRand) / Mathf.Max(0.1f, _a.Tempo);
                    cmd.Throw = true;
                    cmd.ThrowTarget = hero.Position + hero.Velocity * c.bottleLead;
                }
            }
            cmd.MoveDir = dir;
            return cmd;
        }
    }
}
