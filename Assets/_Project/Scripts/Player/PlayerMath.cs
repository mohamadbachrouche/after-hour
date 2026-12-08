using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// Pure helper formulas of the player (cooldowns, fan angles, arc test) ported from the web game.
    /// Static and side-effect free so they are EditMode-testable and reusable by the ML environment.
    /// </summary>
    public static class PlayerMath
    {
        /// <summary>spaceCd(): ability cd scaled by the dash-cooldown stat (Ventilator etc. affect all Space abilities).</summary>
        public static float SpaceCooldown(float abilityCd, float statsDashCd, float baseDashCooldown)
            => abilityCd * (statsDashCd / Mathf.Max(0.0001f, baseDashCooldown));

        /// <summary>qCd(): ult charge gain acts as cooldown reduction for the Q abilities.</summary>
        public static float QCooldown(float abilityCd, float ultGain) => abilityCd / (1f + ultGain);

        /// <summary>Dash cooldown with the minimum enforced (max(1000 ms, dashCd) in the original).</summary>
        public static float DashCooldown(float statsDashCd, float minCooldown) => Mathf.Max(minCooldown, statsDashCd);

        /// <summary>Angle of bullet i of an n-bullet fan centred on the aim angle.</summary>
        public static float FanAngle(float baseAngle, int i, int n, float step) => baseAngle + (i - (n - 1) / 2f) * step;

        /// <summary>Is angle a inside the arc of the given total width centred on aim (wrapped)?</summary>
        public static bool InArc(float a, float aim, float width) => Mathf.Abs(SimMath.WrapAngle(a - aim)) <= width / 2f;

        /// <summary>Attack cooldown: base / (rate * poppers).</summary>
        public static float AttackCooldown(float baseCd, float rate, float popMul) => baseCd / (rate * popMul);

        /// <summary>Walking speed (px/s) with all multipliers of the original updateFrame.</summary>
        public static float MoveSpeed(float baseSpeed, float statSpeed, bool kingWhite, bool bloodBuff, float bloodMul,
            float popMul, bool bats, float batsMul, float kingMul = 1.3f)
        {
            float s = baseSpeed * statSpeed;
            if (kingWhite) s *= kingMul;
            if (bloodBuff) s *= bloodMul;
            s *= popMul;
            if (bats) s *= batsMul;
            return s;
        }
    }
}
