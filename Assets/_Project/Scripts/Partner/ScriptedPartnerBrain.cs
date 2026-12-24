using System;
using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Partner
{
    /// <summary>
    /// Scripted decision logic of the AI partner (IPartnerBrain). Reads the player's order (Follow, Hold,
    /// Focus), picks the best threat, keeps its distance to vampires and avoids walls, and returns a
    /// PartnerCommand. It never moves or shoots itself: PartnerBody executes the command, so a trained
    /// ML brain can replace this class later.
    /// </summary>
    public sealed class ScriptedPartnerBrain : IPartnerBrain, IRunResettable, IDisposable
    {
        readonly Arena _arena;
        readonly List<Vector2> _enemyPos = new List<Vector2>();
        readonly List<HostileBody> _enemies = new List<HostileBody>();
        readonly List<Vector2> _candPos = new List<Vector2>();
        readonly List<HostileBody> _cands = new List<HostileBody>();
        PartnerOrder _lastOrder = PartnerOrder.Follow;
        bool _holdPending;
        Vector2 _holdPoint;
        bool _hasHold;
        HostileBody _target;
        float _nextSwitch;

        public ScriptedPartnerBrain(Arena arena)
        {
            _arena = arena;
            _arena.Events.PartnerOrderGiven += OnOrder;
        }

        public void Dispose() { if (_arena != null && _arena.Events != null) _arena.Events.PartnerOrderGiven -= OnOrder; }

        void OnOrder(PartnerOrder o) { if (o == PartnerOrder.Hold) _holdPending = true; }

        /// <summary>New run: forget target, hold point and the switch timer (SimTime restarts at 0).</summary>
        public void ResetForRun()
        {
            _target = null; _nextSwitch = 0f; _hasHold = _holdPending = false; _lastOrder = PartnerOrder.Follow;
        }

        /// <summary>Current target (for debugging / UI).</summary>
        public HostileBody Target => _target;

        public PartnerCommand Decide(HeroBody partner, float dt)
        {
            var cfg = _arena.Config.Partner;
            var info = _arena.Get<IPlayerInfo>();
            var playerBody = info?.Body;
            Vector2 pos = partner.Position;
            Vector2 playerPos = playerBody != null ? playerBody.Position : pos;
            var order = info != null && info.PartnerOrder != PartnerOrder.None ? info.PartnerOrder : PartnerOrder.Follow;

            if ((order == PartnerOrder.Hold && _lastOrder != PartnerOrder.Hold) || _holdPending) { _holdPoint = pos; _hasHold = true; }
            _holdPending = false; _lastOrder = order;
            if (order == PartnerOrder.Hold && !_hasHold) { _holdPoint = pos; _hasHold = true; }

            CollectVampires();
            var focus = info?.FocusTarget;
            bool focusOk = order == PartnerOrder.Focus && focus != null && focus.Targetable;
            PickTarget(pos, playerPos, cfg, focusOk ? focus : null);

            // nearest vampire to the player decides which side "behind" is
            bool hasThreat = _enemies.Count > 0; Vector2 threat = Vector2.zero; float bestSq = float.MaxValue;
            for (int i = 0; i < _enemyPos.Count; i++)
            {
                float sq = (_enemyPos[i] - playerPos).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; threat = _enemyPos[i]; }
            }

            Vector2 goal;
            if (order == PartnerOrder.Hold)
                goal = (pos - _holdPoint).magnitude <= cfg.holdRadius ? pos : _holdPoint;
            else if (focusOk && (Vector2.Distance(pos, focus.Position) > cfg.range * 0.8f || !_arena.Geometry.HasLineOfSight(pos, focus.Position)))
                goal = focus.Position;
            else
                goal = PartnerLogic.FollowPoint(playerPos, pos, hasThreat, threat, cfg.followMin, cfg.followMax);

            Vector2 move;
            var rep = PartnerLogic.Repulsion(pos, _enemyPos, cfg.keepAwayFromEnemies);
            if (rep.sqrMagnitude > 1e-4f) move = rep.normalized;
            else
            {
                var delta = goal - pos;
                move = delta.magnitude > 2f ? delta / Mathf.Max(10f, delta.magnitude) : Vector2.zero; // ease in near the goal
            }
            move = PartnerLogic.AvoidWalls(_arena.Geometry, pos, move, partner.Radius, 14f);
            if (move.sqrMagnitude > 1f) move.Normalize();

            var cmd = new PartnerCommand { Move = move, AimPoint = pos + partner.Facing };
            if (_target != null)
            {
                cmd.AimPoint = _target.Position;
                cmd.Fire = Vector2.Distance(pos, _target.Position) <= cfg.range && _arena.Geometry.HasLineOfSight(pos, _target.Position);
            }
            return cmd;
        }

        void CollectVampires()
        {
            _enemies.Clear(); _enemyPos.Clear();
            var v = _arena.Roster.Of(EntityKind.Vampire);
            for (int i = 0; i < v.Count; i++)
                if (v[i] is HostileBody h && h.IsAlive && !h.Removed) { _enemies.Add(h); _enemyPos.Add(h.Position); }
        }

        void PickTarget(Vector2 pos, Vector2 playerPos, PartnerConfig cfg, HostileBody focus)
        {
            if (_target != null && (!_target.Targetable || _target.Removed)) _target = null;
            if (focus != null) { _target = focus; return; }
            if (_target != null && _arena.SimTime < _nextSwitch && Vector2.Distance(pos, _target.Position) <= cfg.range) return;

            _cands.Clear(); _candPos.Clear();
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i].Targetable && _arena.Geometry.HasLineOfSight(pos, _enemies[i].Position)) { _cands.Add(_enemies[i]); _candPos.Add(_enemies[i].Position); }
            var bosses = _arena.Roster.Of(EntityKind.Boss);
            for (int i = 0; i < bosses.Count; i++)
                if (bosses[i] is HostileBody b && !b.Removed && b.Targetable && _arena.Geometry.HasLineOfSight(pos, b.Position)) { _cands.Add(b); _candPos.Add(b.Position); }
            int best = PartnerLogic.PickBest(_candPos, pos, playerPos, cfg.range);
            var next = best >= 0 ? _cands[best] : null;
            if (next != _target) { _target = next; _nextSwitch = _arena.SimTime + cfg.targetSwitchCooldown; }
        }
    }
}
