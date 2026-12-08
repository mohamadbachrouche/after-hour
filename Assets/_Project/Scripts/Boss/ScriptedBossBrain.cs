using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Boss
{
    /// <summary>
    /// The original boss AI: wander to random points on the dance floor and, every attackGap x pace
    /// seconds, start the next attack of the fight's cycled list. It only decides; BossBody executes.
    /// </summary>
    public sealed class ScriptedBossBrain : IBossBrain
    {
        readonly Arena _arena;
        readonly int _fight;
        int _attackIdx;
        float _nextAttack;
        Vector2 _wander;
        float _wanderUntil = -1f;
        bool _hasWander;

        public ScriptedBossBrain(Arena arena, int fight) { _arena = arena; _fight = fight; }

        public int AttackIndex => _attackIdx;

        public BossCommand Decide(HostileBody boss, float dt)
        {
            var b = boss as BossBody;
            var cmd = new BossCommand();
            if (b == null || !b.Live || b.Busy || b.Dashing) return cmd;
            var c = _arena.Config.Boss;
            float now = _arena.SimTime;
            if (!_hasWander || now > _wanderUntil || Vector2.Distance(_wander, b.Position) < 8f)
            {
                var r = c.wanderArea;
                _wander = new Vector2(_arena.Rng.Range(r.xMin, r.xMax), _arena.Rng.Range(r.yMin, r.yMax));
                _wanderUntil = now + c.wanderRetarget;
                _hasWander = true;
            }
            cmd.MoveDir = _wander - b.Position;
            cmd.Speed = c.wanderSpeed;
            if (now >= b.AttackNotBefore && now >= _nextAttack)
            {
                var a = BossMath.AttackAt(c, _fight, _attackIdx);
                _attackIdx++;
                _nextAttack = now + BossMath.AttackGap(c, _fight);
                if (a != BossAttack.None)
                {
                    cmd.Attack = a;
                    var p = _arena.Roster.Player;
                    cmd.AttackTarget = p != null ? p.Position : b.Position + Vector2.down;
                }
            }
            return cmd;
        }
    }
}
