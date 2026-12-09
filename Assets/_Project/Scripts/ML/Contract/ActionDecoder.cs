using UnityEngine;
using AfterHour.Core;

namespace AfterHour.ML
{
    /// <summary>
    /// Turns raw action arrays (continuous floats + discrete branch indices, as ML-Agents delivers them)
    /// into the command structs of the body+brain contract, and back (for heuristics / imitation).
    /// Pure and ML-Agents free. Continuous values are clamped to -1..1; aim values are directions
    /// scaled to <see cref="MLContract.AimDistance"/> pixels in front of the body.
    /// </summary>
    public static class ActionDecoder
    {
        static Vector2 Move(float[] c, int i)
        {
            var v = new Vector2(Mathf.Clamp(c[i], -1f, 1f), Mathf.Clamp(c[i + 1], -1f, 1f));
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        static Vector2 AimDir(float[] c, int i, Vector2 fallback)
        {
            var v = new Vector2(Mathf.Clamp(c[i], -1f, 1f), Mathf.Clamp(c[i + 1], -1f, 1f));
            return v.sqrMagnitude < 0.0025f ? fallback : v.normalized;
        }

        /// <summary>Vampire: c = [moveX, moveY], d = [throw 0/1]. The throw targets <paramref name="throwTarget"/> (only ranged types may throw).</summary>
        public static VampireCommand DecodeVampire(float[] c, int[] d, Vector2 throwTarget, bool canThrow)
        {
            return new VampireCommand
            {
                MoveDir = Move(c, 0), SpeedMul = 1f,
                Throw = canThrow && d[0] == 1, ThrowTarget = throwTarget,
            };
        }

        /// <summary>Boss: c = [moveX, moveY], d = [attack: 0 none, 1 discs, 2 scratch, 3 bass, 4 crowd].</summary>
        public static BossCommand DecodeBoss(float[] c, int[] d, Vector2 attackTarget, float moveSpeed)
        {
            int a = Mathf.Clamp(d[0], 0, 4);
            return new BossCommand { MoveDir = Move(c, 0), Speed = moveSpeed, Attack = (BossAttack)a, AttackTarget = attackTarget };
        }

        /// <summary>Partner: c = [moveX, moveY, aimX, aimY], d = [fire 0/1].</summary>
        public static PartnerCommand DecodePartner(float[] c, int[] d, Vector2 pos, Vector2 facing)
        {
            return new PartnerCommand
            {
                Move = Move(c, 0),
                AimPoint = pos + AimDir(c, 2, facing.sqrMagnitude > 0f ? facing.normalized : Vector2.right) * MLContract.AimDistance,
                Fire = d[0] == 1,
            };
        }

        /// <summary>Player: c = [moveX, moveY, aimX, aimY], d = [fire, space, q, swap].</summary>
        public static PlayerCommand DecodePlayer(float[] c, int[] d, Vector2 pos, Vector2 facing)
        {
            return new PlayerCommand
            {
                Move = Move(c, 0),
                AimPoint = pos + AimDir(c, 2, facing.sqrMagnitude > 0f ? facing.normalized : Vector2.right) * MLContract.AimDistance,
                Fire = d[0] == 1, Space = d[1] == 1, Q = d[2] == 1, SwapWeapon = d[3] == 1,
            };
        }

        // ------------------------------------------------------------ inverse (heuristic = scripted brain)

        static void PutMove(float[] c, Vector2 m)
        {
            if (m.sqrMagnitude > 1f) m.Normalize();
            c[0] = m.x; c[1] = m.y;
        }

        static void PutAim(float[] c, Vector2 pos, Vector2 aimPoint)
        {
            var d = aimPoint - pos;
            if (d.sqrMagnitude > 1e-6f) d.Normalize(); else d = Vector2.zero;
            c[2] = d.x; c[3] = d.y;
        }

        public static void EncodeVampire(in VampireCommand cmd, float[] c, int[] d)
        {
            PutMove(c, cmd.MoveDir.sqrMagnitude > 1e-8f ? cmd.MoveDir.normalized : Vector2.zero);
            d[0] = cmd.Throw ? 1 : 0;
        }

        public static void EncodeBoss(in BossCommand cmd, float[] c, int[] d)
        {
            PutMove(c, cmd.MoveDir.sqrMagnitude > 1e-8f ? cmd.MoveDir.normalized : Vector2.zero);
            d[0] = (int)cmd.Attack;
        }

        public static void EncodePartner(in PartnerCommand cmd, Vector2 pos, float[] c, int[] d)
        {
            PutMove(c, cmd.Move); PutAim(c, pos, cmd.AimPoint);
            d[0] = cmd.Fire ? 1 : 0;
        }

        public static void EncodePlayer(in PlayerCommand cmd, Vector2 pos, float[] c, int[] d)
        {
            PutMove(c, cmd.Move); PutAim(c, pos, cmd.AimPoint);
            d[0] = cmd.Fire ? 1 : 0; d[1] = cmd.Space ? 1 : 0; d[2] = cmd.Q ? 1 : 0; d[3] = cmd.SwapWeapon ? 1 : 0;
        }
    }
}
