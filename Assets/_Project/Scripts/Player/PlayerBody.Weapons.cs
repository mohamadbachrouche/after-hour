using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>Weapons of the player: pistols, katana swings, Kick-Drum wave shot, weapon swap (port of L3684-3833).</summary>
    public sealed partial class PlayerBody
    {
        float _nextShot, _nextWaveShot, _nextSwitch;
        bool _leftHand = true;
        int _swingCount, _volley;

        float AimAngle(Vector2 from) => SimMath.Angle(from, _cmd.AimPoint);

        float PopMul(float now) => now < _poppersUntil ? Tun.poppersMul : 1f;

        /// <summary>Swaps pistols/katana (0.2 s cooldown unless silent).</summary>
        public void SwitchWeapon(bool silent)
        {
            float now = Now;
            if (!silent && now < _nextSwitch) return;
            _nextSwitch = now + Tun.weaponSwitchCooldown;
            UsingKatana = !UsingKatana;
            if (!silent) Arena.Events.RaiseCue(Cue.WeaponSwitch, Position);   // presentation only
        }

        void Attack(float now)
        {
            if (UsingKatana) SwingKatana(now); else FirePistol(now);
        }

        // ------------------------------------------------------------------ pistols
        void FirePistol(float now)
        {
            if (now < _nextShot) return;
            var t = Tun; var st = Stats;
            _nextShot = now + PlayerMath.AttackCooldown(t.pistolCooldown, st.fireRate, PopMul(now));
            Arena.Events.RaiseCue(Cue.PistolShot, Position);
            bool both = st.doubleShot;
            int sides = both ? 2 : 1;
            int n = 1 + Mathf.RoundToInt(st.fan);
            float firstSide = _leftHand ? -1f : 1f;
            _leftHand = !_leftHand;
            for (int s = 0; s < sides; s++)
            {
                float side = both ? (s == 0 ? -1f : 1f) : firstSide;
                var muzzle = Position + new Vector2(side * t.pistolHandOffset, 0f);
                float baseAng = AimAngle(muzzle);
                Arena.Events.RaiseMuzzleFlash(muzzle, baseAng);   // presentation only
                for (int i = 0; i < n; i++)
                    SpawnBullet(muzzle, PlayerMath.FanAngle(baseAng, i, n, t.fanSpread), -1f, HitKind.Pistol, Color.white);
                if (s == 0)
                {
                    _volley++;
                    if (st.hail && _volley % Mathf.Max(1, Mathf.RoundToInt(t.hailEvery)) == 0)   // Kugelhagel: 8 bullets in a ring
                        for (int i = 0; i < 8; i++) SpawnBullet(Position, baseAng + i * Mathf.PI / 4f, -1f, HitKind.Pistol, Color.white);
                }
            }
        }

        HeroProjectile SpawnBullet(Vector2 at, float ang, float dmg, string kind, Color tint)
        {
            var t = Tun; var st = Stats;
            var b = HeroProjectile.Spawn(Arena, at, ang, t.bulletSpeed, t.pistolRange * st.pistolRange, t.bulletRadius, false);
            b.Damage = dmg; b.HitKindId = kind; b.Tint = tint;
            b.Pierce = Mathf.RoundToInt(st.pierce);
            b.Bounces = Mathf.RoundToInt(st.ricochet);
            return b;
        }

        // ------------------------------------------------------------------ katana
        void SwingKatana(float now)
        {
            if (now < _nextShot) return;
            var t = Tun; var st = Stats; var a = Arena;
            _nextShot = now + PlayerMath.AttackCooldown(t.katanaCooldown, st.katanaRate, PopMul(now));
            _swingCount++;
            var c = Position;
            float ang = AimAngle(c);
            float r = t.katanaRadius * st.katanaRange;
            bool whirl = st.whirl && _swingCount % Mathf.Max(1, t.whirlEvery) == 0;
            a.Events.RaiseCue(Cue.KatanaSlash, c);
            float arc = t.katanaArc;
            float w0 = whirl ? Mathf.PI * 2f : arc;
            bool back = !whirl && st.backSlash;
            var dir = SimMath.FromAngle(ang);
            a.Events.RaiseAttackFx(whirl ? "katana_whirl" : "katana", c, dir);
            if (back) a.Events.RaiseAttackFx("katana", c, -dir);

            float dmg = t.katanaDamage + st.katanaDmg;
            var combat = a.Get<ICombat>();
            var list = a.Roster.Of(EntityKind.Vampire);
            for (int i = 0, n = list.Count; i < n; i++)
            {
                if (!(list[i] is HostileBody e) || !e.IsAlive || !e.Targetable) continue;
                var d = e.Position - c;
                if (d.magnitude > r + t.katanaReachBonus) continue;
                float ea = Mathf.Atan2(d.y, d.x);
                if (PlayerMath.InArc(ea, ang, w0) || (back && PlayerMath.InArc(ea, ang + Mathf.PI, arc)))
                    combat.DamageHostile(e, dmg, HitKind.Katana, ea);
            }
            var bosses = a.Roster.Of(EntityKind.Boss);
            for (int i = 0, n = bosses.Count; i < n; i++)
            {
                if (!(bosses[i] is HostileBody b) || !b.IsAlive || !b.Targetable) continue;
                var d = b.Position - c;
                float ea = Mathf.Atan2(d.y, d.x);
                if (d.magnitude <= r + t.katanaReachBonus + 10f && (PlayerMath.InArc(ea, ang, w0) || (back && PlayerMath.InArc(ea, ang + Mathf.PI, arc))))
                    combat.DamageHostile(b, dmg, HitKind.Katana);
            }
            if (st.bladeStorm) SpawnWaveShot(ang);
        }

        // ------------------------------------------------------------------ Kick-Drum wave shot
        void FireWaveShot(float now)
        {
            if (!Stats.waveAttack || !UsingKatana || now < _nextWaveShot) return;
            _nextWaveShot = now + Tun.waveShotCooldown;
            Arena.Events.RaiseCue(Cue.Subwoofer, Position);
            SpawnWaveShot(AimAngle(Position));
        }

        void SpawnWaveShot(float ang)
        {
            var t = Tun;
            var at = Position + SimMath.FromAngle(ang, 10f);
            var s = HeroProjectile.Spawn(Arena, at, ang, t.waveShotSpeed, t.waveShotRange, t.waveShotRadius, true);
            s.Damage = t.katanaDamage + Stats.katanaDmg;
            s.HitKindId = HitKind.Katana;
            s.Tint = new Color(1f, 0.2f, 0.25f);
        }
    }
}
