using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// Timed passive item effects of the player (disco ball, fog machine, shards, poppers, laser show,
    /// drop the bass, strobe, dance king): port of updateTimedEffects / fireLaser. They tick in seconds of
    /// sim time, are reset by <see cref="ResetForWave"/> and only run while a wave is playing.
    /// </summary>
    public sealed partial class PlayerBody
    {
        float _dropBassAt, _strobeAt, _kingAt, _discoAt, _fogAt, _shardAt, _poppersAt, _poppersUntil, _laserAt, _strobeSlowUntil;
        bool _kingRed = true, _shieldReady = true, _unbreakUsed;
        readonly List<ShardHazard> _shards = new List<ShardHazard>();

        public bool KingRed => _kingRed;
        public float EnemySpeedMul => Now < _strobeSlowUntil ? Tun.strobeSlowMul : 1f;

        void ClearShards()
        {
            foreach (var s in _shards) if (s != null) s.Remove();
            _shards.Clear();
        }

        void UpdateTimedEffects(float now)
        {
            var s = Stats; var t = Tun; var a = Arena;
            _shards.RemoveAll(x => x == null || x.Removed);
            if (s.disco && now >= _discoAt)
            {
                if (_discoAt > 0f)
                    for (int i = 0; i < 8; i++) SpawnBullet(Position, i * Mathf.PI / 4f, t.discoDamage, HitKind.Disco, new Color(1f, 0.95f, 0.63f));
                _discoAt = now + t.discoEvery;
            }
            if (s.fog && now >= _fogAt)
            {
                if (_fogAt > 0f)
                {
                    a.Events.RaiseBlast(Position, t.fogRadius, 1.6f, false, "fog");
                    ApplyFog(Position, t.fogRadius, now + t.fogSlowTime);
                }
                _fogAt = now + t.fogEvery;
            }
            if (s.shards && now >= _shardAt)
            {
                if (_shardAt > 0f) SpawnShard();
                _shardAt = now + t.shardEvery;
            }
            if (s.poppers && now >= _poppersAt)
            {
                if (_poppersAt > 0f) { _poppersUntil = now + t.poppersTime; a.Events.RaiseMessage("float.poppers"); }
                _poppersAt = now + t.poppersEvery;
            }
            if (s.laser && now >= _laserAt)
            {
                if (_laserAt > 0f) FireLaser();
                _laserAt = now + t.laserEvery;
            }
            if (s.dropBass && now >= _dropBassAt)
            {
                if (_dropBassAt > 0f) a.Get<ICombat>()?.Blast(Position, t.dropBassRadius, t.dropBassDamage, 0.3f, false, HitKind.Blast);
                _dropBassAt = now + t.dropBassEvery;
            }
            if (s.strobe && now >= _strobeAt)
            {
                if (_strobeAt > 0f) { _strobeSlowUntil = now + t.strobeSlowTime; a.Events.RaiseAttackFx("strobe", Position, Position); }
                _strobeAt = now + t.strobeEvery;
            }
            if (s.danceKing && now >= _kingAt)
            {
                _kingRed = !_kingRed;
                _kingAt = now + t.danceKingEvery;
            }
        }

        void SpawnShard()
        {
            var go = new GameObject("Shard");
            go.transform.SetParent(Arena.transform, false);
            var sh = go.AddComponent<ShardHazard>();
            sh.Init(Arena, Position);
            Arena.Roster.Add(sh);
            _shards.Add(sh);
        }

        void FireLaser()
        {
            var a = Arena;
            var t = Tun;
            var from = Position;
            SimEntity target = a.Roster.Closest(EntityKind.Vampire, from, float.MaxValue, e => !(e is ITargetable tg) || tg.Targetable);
            if (target == null) target = a.Roster.Closest(EntityKind.Boss, from, float.MaxValue, e => !(e is ITargetable tg) || tg.Targetable);
            if (target == null) return;
            float ang = SimMath.Angle(from, target.Position);
            var dir = SimMath.FromAngle(ang);
            a.Events.RaiseAttackFx("laser", from, from + dir * t.laserLength);
            a.Events.RaiseCue(Cue.PistolShot, from);
            var combat = a.Get<ICombat>();
            for (int k = 0; k < 2; k++)
            {
                var list = a.Roster.Of(k == 0 ? EntityKind.Vampire : EntityKind.Boss);
                for (int i = 0, n = list.Count; i < n; i++)
                {
                    if (!(list[i] is HostileBody e) || !e.IsAlive || !e.Targetable) continue;
                    var d = e.Position - from;
                    float along = d.x * dir.x + d.y * dir.y;
                    float perp = -d.x * dir.y + d.y * dir.x;
                    if (along > 0f && Mathf.Abs(perp) < t.laserWidth)
                        combat.DamageHostile(e, t.laserDamage, HitKind.Laser, k == 0 ? ang : (float?)null);
                }
            }
        }
    }
}
