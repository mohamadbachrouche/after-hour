using System.Collections.Generic;
using System.IO;
using System.Text;
using AfterHour.Core;
using AfterHour.Items;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Editor
{
    /// <summary>
    /// Headless balance probe (SPEC §3.2): the bot plays waves 1..N (boss waves skipped, player kept
    /// alive) once with the ORIGINAL wave rules (cap 20+2w, original unlocks, no bands/elites/events,
    /// reward ×1) and once with the NEW rules, and compares kills, level-ups and Pfandmarken per wave.
    /// Used to calibrate xpMul / marksMul so a run gives about as many level-ups and purchases as
    /// the original. Batch: -executeMethod AfterHour.Editor.BalanceProbe.Run  → docs/balance_probe.md
    /// </summary>
    public static class BalanceProbe
    {
        const int Waves = 30;
        static readonly int[] Seeds = { 11, 22, 33 };

        [MenuItem("Tools/AfterHour/Balance Probe")]
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Balance probe (bot, god mode, boss waves skipped)\n");
            var orig = Probe(true); var neu = Probe(false);
            sb.AppendLine("| wave | kills orig | kills new | level orig | level new | marks orig | marks new | maxHp-scaled vampire HP new/orig |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            var cfg = GameConfig.LoadFromFolder(ConfigTools.ConfigDir);
            for (int w = 1; w <= Waves; w++)
            {
                if (cfg.Waves.IsBossWave(w)) continue;
                var b = cfg.Waves.Band(w);
                sb.AppendLine($"| {w} | {orig[w].kills:F0} | {neu[w].kills:F0} | {orig[w].level:F1} | {neu[w].level:F1} | {orig[w].marks:F0} | {neu[w].marks:F0} | {b.hpMul:F2} |");
            }
            float lo = orig[Waves].level, ln = neu[Waves].level, mo = orig[Waves].marks, mn = neu[Waves].marks;
            sb.AppendLine($"\n**After wave {Waves}:** level original {lo:F1} vs new {ln:F1} ({(ln / Mathf.Max(1, lo) - 1) * 100:+0;-0}%), marks earned original {mo:F0} vs new {mn:F0} ({(mn / Mathf.Max(1, mo) - 1) * 100:+0;-0}%).");
            sb.AppendLine($"\nConfig used: xpMul={cfg.Waves.xpMul}, marksMul={cfg.Waves.marksMul}, rewardMulEarly={cfg.Waves.rewardMulEarly}, fullFrom={cfg.Waves.rewardMulFullFromWave}.");
            File.WriteAllText("docs/balance_probe.md", sb.ToString());
            Debug.Log("[AfterHour] Balance probe written:\n" + sb);
        }

        struct Row { public float kills, level, marks; }

        static Row[] Probe(bool original)
        {
            var sum = new Row[Waves + 1];
            foreach (var seed in Seeds)
            {
                var cfg = GameConfig.LoadFromFolder(ConfigTools.ConfigDir);
                if (original) MakeOriginal(cfg);
                var go = new GameObject("ProbeArena");
                try
                {
                    var arena = go.AddComponent<Arena>();
                    arena.AutoTick = false;
                    arena.Initialise(cfg, seed);
                    ArenaBootstrap.InstallAll(arena);
                    var flow = (RunFlow)arena.Get<IRunFlow>();
                    flow.Store = new MemoryRunStore();
                    var decider = new BotRunDecider();
                    flow.StartNewRun();
                    var player = arena.Get<IPlayerInfo>();
                    int recorded = 0; int guard = 0;
                    while (arena.Run.Wave <= Waves && guard++ < 60 * 60 * 60)
                    {
                        if (arena.Phase == RunPhase.Playing) { player.Body.Hp = player.Body.MaxHp; arena.Step(1f / 60f); }
                        else if (arena.Phase == RunPhase.Intermission)
                        {
                            int done = arena.Run.Wave;
                            if (recorded != done)
                            {
                                recorded = done;
                                sum[done].kills += arena.Run.Kills; sum[done].level += arena.Run.Level; sum[done].marks += arena.Run.MarksEarned;
                                for (int i = 0; i < 4; i++) flow.Buy(i);      // spend like a player would (same in both rule sets)
                            }
                            int next = done + 1;
                            if (cfg.Waves.IsBossWave(next)) next++;
                            if (next > Waves) break;
                            flow.StartWave(next);
                        }
                        else if (arena.Phase == RunPhase.GameOver) break;
                        else decider.Decide(arena);   // level-up cards
                    }
                }
                finally { Object.DestroyImmediate(go); }
            }
            for (int w = 0; w <= Waves; w++) { sum[w].kills /= Seeds.Length; sum[w].level /= Seeds.Length; sum[w].marks /= Seeds.Length; }
            // boss waves: carry the previous value for the summary
            for (int w = 1; w <= Waves; w++) if (sum[w].kills == 0 && w > 1) sum[w] = sum[w - 1];
            return sum;
        }

        /// <summary>Turns the new wave rules back into the original web-game rules.</summary>
        static void MakeOriginal(GameConfig c)
        {
            var w = c.Waves;
            w.maxAliveBase = w.origMaxAliveBase; w.maxAlivePerWave = w.origMaxAlivePerWave;
            w.typeUnlockWave = (int[])w.origTypeUnlockWave.Clone();
            w.xpMul = 1; w.marksMul = 1; w.rewardMulEarly = 1;
            foreach (var b in w.bands) { b.hpMul = 1; b.dmgMul = 1; b.speedMul = 1; b.eliteChance = 0; b.traitChance = 0; b.typeWeightMul = new float[] { 1, 1, 1, 1 }; }
            w.endlessEliteChancePerWave = 0; w.endlessHpPerWave = 0;
            w.events = new WaveEventDef[0];
        }
    }
}
