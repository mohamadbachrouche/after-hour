using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Boss;
using AfterHour.ML;

namespace AfterHour.Tests
{
    /// <summary>
    /// EditMode tests of the ML contract (no ML-Agents needed): observation sizes and ranges, action
    /// encode/decode round trips, reward terms, and the training arena guarantees - several arenas side
    /// by side evolve independently and the same seed reproduces the same run exactly.
    /// </summary>
    public class MLContractTests
    {
        readonly List<GameObject> _gos = new List<GameObject>();

        [TearDown]
        public void TearDown() { foreach (var g in _gos) if (g != null) Object.DestroyImmediate(g); _gos.Clear(); }

        TrainingArena MakeArena(int seed)
        {
            var go = new GameObject("TrainingArena_" + seed);
            _gos.Add(go);
            var ta = go.AddComponent<TrainingArena>();   // RequireComponent adds the Arena
            go.GetComponent<Arena>().AutoTick = false;
            ta.Seed = seed;
            ta.Begin();
            return ta;
        }

        static void Run(TrainingArena ta, int ticks) { for (int i = 0; i < ticks; i++) ta.StepOnce(Arena.FixedStep); }
        static int Ticks(float seconds) => Mathf.RoundToInt(seconds / Arena.FixedStep);

        static string Signature(TrainingArena ta)
        {
            var a = ta.Arena; var sb = new StringBuilder();
            sb.Append(a.Run.Kills).Append('|').Append(a.Run.Wave).Append('|').Append(a.TickCount).Append('|').Append(ta.Episodes);
            var p = a.Get<IPlayerInfo>().Body;
            sb.Append('|').Append(p.Position.x.ToString("F3")).Append(',').Append(p.Position.y.ToString("F3")).Append(',').Append(p.Hp.ToString("F2"));
            foreach (var e in a.Roster.Of(EntityKind.Vampire)) sb.Append('|').Append(e.Position.x.ToString("F3")).Append(',').Append(e.Position.y.ToString("F3"));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ sizes

        [Test]
        public void SizesAreConsistent()
        {
            Assert.AreEqual(MLContract.HeroCommon + 4, MLContract.PlayerObs);
            Assert.AreEqual(MLContract.HeroCommon + MLContract.PartnerExtras, MLContract.PartnerObs);
            Assert.AreEqual(7 + MLContract.ThreatSlots * MLContract.ThreatFeatures + MLContract.HostileSlots + 2 + MLContract.PartnerHold, MLContract.PartnerExtras);
            foreach (AgentRole r in System.Enum.GetValues(typeof(AgentRole)))
            {
                Assert.Greater(MLContract.ObservationSize(r), 10);
                Assert.Greater(MLContract.ContinuousSize(r) + MLContract.Branches(r).Length, 0);
                Assert.IsNotEmpty(MLContract.BehaviorName(r));
                Assert.Greater(MLContract.DecisionPeriod(r), 0);
            }
        }

        [Test]
        public void ObservationsHaveExactSizeAndStayInRange()
        {
            var ta = MakeArena(5);
            Run(ta, Ticks(11.7f));   // vampires, projectiles and the partner exist by now
            var a = ta.Arena;
            var player = a.Get<IPlayerInfo>().Body;
            var partner = a.Roster.Of(EntityKind.Partner).Count > 0 ? a.Roster.Of(EntityKind.Partner)[0] : null;
            SimEntity vampire = a.Roster.Of(EntityKind.Vampire).Count > 0 ? a.Roster.Of(EntityKind.Vampire)[0] : null;
            Assert.IsNotNull(vampire, "a vampire should be alive after 11.7 s");
            var entities = new Dictionary<AgentRole, SimEntity>
            {
                { AgentRole.Player, player }, { AgentRole.Partner, partner }, { AgentRole.Vampire, vampire },
                { AgentRole.Boss, BossBody.Spawn(a, new Vector2(320, 100), 10) },
            };
            foreach (var kv in entities)
            {
                Assert.IsNotNull(kv.Value, kv.Key + " entity missing");
                var b = new ObservationBuilder(kv.Key);
                var dst = new float[b.Size + 5];
                for (int i = b.Size; i < dst.Length; i++) dst[i] = 777f;
                b.Build(a, kv.Value, dst);
                Assert.AreEqual(b.Size, b.Written, kv.Key + " wrote the wrong number of floats");
                for (int i = 0; i < b.Size; i++)
                {
                    Assert.IsFalse(float.IsNaN(dst[i]) || float.IsInfinity(dst[i]), kv.Key + " obs " + i + " not finite");
                    Assert.LessOrEqual(Mathf.Abs(dst[i]), 1.0001f, kv.Key + " obs " + i + " out of range: " + dst[i]);
                }
                for (int i = b.Size; i < dst.Length; i++) Assert.AreEqual(777f, dst[i], "overflow past Size for " + kv.Key);
            }
        }

        [Test]
        public void HostileSlotsAreSortedByDistance()
        {
            var ta = MakeArena(9);
            Run(ta, Ticks(15f));
            var a = ta.Arena;
            var b = new ObservationBuilder(AgentRole.Player);
            var v = b.Build(a, a.Get<IPlayerInfo>().Body);
            int start = MLContract.HeroSelfFeatures + MLContract.OtherHeroFeatures;
            float last = 0f; int present = 0;
            for (int s = 0; s < MLContract.HostileSlots; s++)
            {
                float d = v[start + s * MLContract.HostileFeatures + 2];
                if (d <= 0f) continue;
                Assert.GreaterOrEqual(d, last - 1e-6f);
                last = d; present++;
            }
            Assert.Greater(present, 0, "player should see hostiles");
        }

        [Test]
        public void ObservationOfMissingEntityIsZero()
        {
            var b = new ObservationBuilder(AgentRole.Vampire);
            var v = b.Build(null, null);
            Assert.AreEqual(b.Size, v.Length);
            foreach (var f in v) Assert.AreEqual(0f, f);
        }

        // ------------------------------------------------------------------ actions

        [Test]
        public void VampireActionRoundTrip()
        {
            var c = new float[2]; var d = new int[1];
            var cmd = new VampireCommand { MoveDir = new Vector2(3f, 4f), SpeedMul = 1f, Throw = true };
            ActionDecoder.EncodeVampire(cmd, c, d);
            var back = ActionDecoder.DecodeVampire(c, d, new Vector2(7, 8), true);
            Assert.AreEqual(0.6f, back.MoveDir.x, 1e-4f); Assert.AreEqual(0.8f, back.MoveDir.y, 1e-4f);
            Assert.IsTrue(back.Throw); Assert.AreEqual(new Vector2(7, 8), back.ThrowTarget);
            Assert.IsFalse(ActionDecoder.DecodeVampire(c, d, Vector2.zero, false).Throw, "non-throwers never throw");
        }

        [Test]
        public void PlayerActionRoundTripAndClamp()
        {
            var c = new float[4]; var d = new int[4];
            var cmd = new PlayerCommand { Move = new Vector2(-1f, 0f), AimPoint = new Vector2(100, 200) + new Vector2(0, 50), Fire = true, Q = true };
            ActionDecoder.EncodePlayer(cmd, new Vector2(100, 200), c, d);
            var back = ActionDecoder.DecodePlayer(c, d, new Vector2(100, 200), Vector2.right);
            Assert.AreEqual(-1f, back.Move.x, 1e-4f);
            Assert.AreEqual(100f, back.AimPoint.x, 1e-3f); Assert.AreEqual(200f + MLContract.AimDistance, back.AimPoint.y, 1e-3f);
            Assert.IsTrue(back.Fire); Assert.IsTrue(back.Q); Assert.IsFalse(back.Space); Assert.IsFalse(back.SwapWeapon);
            // out of range values are clamped, diagonal normalised
            var wild = ActionDecoder.DecodePlayer(new[] { 5f, 5f, 0f, 0f }, new[] { 0, 0, 0, 0 }, Vector2.zero, Vector2.up);
            Assert.AreEqual(1f, wild.Move.magnitude, 1e-4f);
            Assert.AreEqual(MLContract.AimDistance, wild.AimPoint.magnitude, 1e-3f, "no aim input falls back to facing");
        }

        [Test]
        public void BossAndPartnerDecode()
        {
            var boss = ActionDecoder.DecodeBoss(new[] { 0f, 1f }, new[] { 3 }, new Vector2(1, 2), 50f);
            Assert.AreEqual(BossAttack.Bass, boss.Attack); Assert.AreEqual(50f, boss.Speed);
            Assert.AreEqual(BossAttack.Crowd, ActionDecoder.DecodeBoss(new[] { 0f, 0f }, new[] { 99 }, Vector2.zero, 1f).Attack);
            var c = new float[4]; var d = new int[1];
            ActionDecoder.EncodePartner(new PartnerCommand { Move = Vector2.right, AimPoint = new Vector2(10, 0), Fire = true }, Vector2.zero, c, d);
            var p = ActionDecoder.DecodePartner(c, d, Vector2.zero, Vector2.up);
            Assert.IsTrue(p.Fire); Assert.AreEqual(MLContract.AimDistance, p.AimPoint.x, 1e-3f);
        }

        // ------------------------------------------------------------------ rewards

        [Test]
        public void RewardTrackerReadsRunDeltas()
        {
            var ta = MakeArena(3);
            var a = ta.Arena;
            var player = new RewardTracker(a, AgentRole.Player, a.Get<IPlayerInfo>().Body);
            var vamp = new RewardTracker(a, AgentRole.Vampire, null);
            player.Collect(); vamp.Collect();
            a.Run.Kills += 3; a.Run.DamageTaken += 10;
            Assert.AreEqual(3 * RewardSpec.PlayerKill + 10 * RewardSpec.PlayerDamageTaken + RewardSpec.PlayerStepPenalty, player.Collect(), 1e-4f);
            Assert.AreEqual(10 * RewardSpec.VampireHeroDamage + RewardSpec.VampireStepPenalty, vamp.Collect(), 1e-4f);
            Assert.AreEqual(RewardSpec.PlayerStepPenalty, player.Collect(), 1e-6f, "second call has no new events");
            a.Events.RaiseWaveCleared(1);
            Assert.Greater(player.Collect(), 0.5f);
            Assert.Less(vamp.Collect(), 0f, "vampires are punished when the wave is cleared");
            player.Dispose(); vamp.Dispose();
        }

        [Test]
        public void PartnerIsPaidForItsOwnKillsNotTheTeams()
        {
            var ta = MakeArena(11);
            var a = ta.Arena;
            var t = new RewardTracker(a, AgentRole.Partner, null);
            t.Collect();
            a.Run.Kills += 10;   // the player's kills: worth nothing to the partner (the first partner hacked exactly this)
            Assert.AreEqual(RewardSpec.StepPenalty(AgentRole.Partner), t.Collect(), 1e-6f, "team kills pay nothing");
            SimEntity victim = a.Roster.Of(EntityKind.Vampire).Count > 0 ? a.Roster.Of(EntityKind.Vampire)[0] : a.Get<IPlayerInfo>().Body;
            var hit = new DamageInfo { Amount = 20f, Source = DamageSource.Partner };
            a.Events.RaiseDamage(victim, hit, 20f);
            float r = t.Collect();
            Assert.AreEqual(20f * RewardSpec.PartnerDamageDealt + RewardSpec.StepPenalty(AgentRole.Partner), r, 1e-5f, "own damage pays");
            t.Dispose();
        }

        [Test]
        public void PartnerGetsExtraCreditForThreatsToThePlayer()
        {
            var ta = MakeArena(13);
            var a = ta.Arena;
            var p = a.Get<IPlayerInfo>().Body;
            var f = a.Get<IVampireFactory>();
            var near = f.SpawnVampire("raver_tank", p.Position + new Vector2(30f, 0f), VampireSpawnOptions.Default);
            var far = f.SpawnVampire("raver_tank", p.Position + new Vector2(300f, 0f), VampireSpawnOptions.Default);
            var t = new RewardTracker(a, AgentRole.Partner, null);
            t.Collect();
            var hit = new DamageInfo { Amount = 10f, Source = DamageSource.Partner };
            a.Events.RaiseDamage(far, hit, 10f);
            float rFar = t.Collect();
            a.Events.RaiseDamage(near, hit, 10f);
            float rNear = t.Collect();
            Assert.AreEqual(rFar + 10f * RewardSpec.PartnerThreatDamage, rNear, 1e-5f, "hitting a vampire next to the player pays extra");
            t.Dispose();
        }

        [Test]
        public void PartnerSeesTheThreatsToThePlayer()
        {
            var ta = MakeArena(17);
            var a = ta.Arena;
            var p = a.Get<IPlayerInfo>().Body;
            var partner = a.Roster.Of(EntityKind.Partner)[0];
            var v = a.Get<IVampireFactory>().SpawnVampire("raver_tank", p.Position + new Vector2(-20f, 0f), VampireSpawnOptions.Default);
            Run(ta, Ticks(0.42f));   // past the spawn fade-in
            v.Position = p.Position + new Vector2(-20f, 0f);
            partner.Position = p.Position + new Vector2(200f, 0f);
            var b = new ObservationBuilder(AgentRole.Partner);
            var obs = b.Build(a, partner);
            Assert.AreEqual(b.Size, b.Written);
            int threat0 = MLContract.HeroCommon + 7;   // first threat slot: rel x, rel y, dist to player, LoS, present
            Assert.AreEqual(1f, obs[threat0 + 4], "a vampire next to the player is reported");
            Assert.Less(obs[threat0], 0f, "it is to the partner's left (x < 0)");
            Assert.Less(obs[threat0 + 2], 0.1f, "and close to the player");
        }

        [Test]
        public void VampireTeamRewardIsCountedOnceForTheTeam()
        {
            var ta = MakeArena(5);
            var a = ta.Arena;
            var team = new VampireTeamReward(a);
            var member = new RewardTracker(a, AgentRole.Vampire, null) { TeamTermsExternal = true };
            team.Collect(); member.Collect();
            a.Run.DamageTaken += 10;
            Assert.AreEqual(10 * RewardSpec.VampireHeroDamage, team.Collect(), 1e-4f, "hero damage goes to the team");
            Assert.AreEqual(RewardSpec.VampireStepPenalty, member.Collect(), 1e-6f, "a team member keeps only its own terms");
            Assert.AreEqual(0f, team.Collect(), 1e-6f, "second call has no new events");
            a.Events.RaiseWaveCleared(1);
            Assert.AreEqual(RewardSpec.VampireWaveCleared, team.Collect(), 1e-4f, "the team is punished when the wave is cleared");
            team.Dispose(); member.Dispose();
        }

        [Test]
        public void TerminalRewardsHaveTheRightSign()
        {
            Assert.Less(RewardSpec.Terminal(AgentRole.Player, EpisodeEndReason.PlayerDied), 0f);
            Assert.Greater(RewardSpec.Terminal(AgentRole.Vampire, EpisodeEndReason.PlayerDied), 0f);
            Assert.Greater(RewardSpec.Terminal(AgentRole.Boss, EpisodeEndReason.PlayerDied), 0f);
            Assert.Less(RewardSpec.Terminal(AgentRole.Partner, EpisodeEndReason.PlayerDied), 0f);
            Assert.Greater(RewardSpec.PartnerProximity(50f), 0f, "close to the player pays");
            Assert.Less(RewardSpec.PartnerProximity(110f), 0f, "where partner v6 stood costs");
            Assert.AreEqual(RewardSpec.PartnerPositionBonus, RewardSpec.PartnerPosition(0f), 1e-6f, "on the script's spot: full bonus");
            Assert.Less(RewardSpec.PartnerPosition(2.5f * RewardSpec.PartnerPositionRange), 0f, "far from it: a cost");
            Assert.Less(RewardSpec.PartnerProximity(400f), 0f);
        }

        // ------------------------------------------------------------------ training arenas

        [Test]
        public void ArenasSideBySideEvolveIndependentlyAndSeedsReproduce()
        {
            var seeds = new[] { 11, 22, 33, 44 };
            var arenas = new TrainingArena[4];
            for (int i = 0; i < 4; i++)
            {
                arenas[i] = MakeArena(seeds[i]);
                arenas[i].transform.position = new Vector3(i * 20f, 0f, 0f);
            }
            for (int t = 0; t < Ticks(10f); t++) foreach (var ta in arenas) ta.StepOnce(Arena.FixedStep);   // interleaved on purpose
            var sigs = new HashSet<string>();
            foreach (var ta in arenas) sigs.Add(Signature(ta));
            Assert.AreEqual(4, sigs.Count, "different seeds must give different runs");

            // same seed again, alone: identical to the arena that ran interleaved with others
            var solo = MakeArena(seeds[2]);
            solo.transform.position = new Vector3(500f, 0f, 0f);
            Run(solo, Ticks(10f));
            Assert.AreEqual(Signature(arenas[2]), Signature(solo), "same seed must reproduce the same run, wherever the arena sits");
        }

        [Test]
        public void TrainingPrefabKeepsItsConfigAndMlStaysOff()
        {
            // TrainingConfig must live in its own file, or the prefab stores a missing script and UseMl is lost
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Training/TrainingArena.prefab");
            Assert.IsNotNull(prefab, "training prefab exists");
            var cfg = prefab.GetComponent<TrainingConfig>();
            Assert.IsNotNull(cfg, "TrainingConfig is saved in the prefab (not a missing script)");
            Assert.IsFalse(cfg.UseMl, "ML stays off by default: the game plays with scripted brains");
        }

        [Test]
        public void TrainingAppSwitchesComeFromTheCommandLine()
        {
            var go = new GameObject("cfg"); _gos.Add(go);
            var cfg = go.AddComponent<TrainingConfig>();
            Assert.IsFalse(cfg.ApplyCommandLine(new[] { "Unity", "-batchmode" }), "no switches: nothing changes");
            Assert.IsFalse(cfg.UseMl);
            Assert.IsTrue(cfg.ApplyCommandLine(new[] { "app", "-afterhourTrain", "vampire", "-afterhourStartWaves", "8-30", "-afterhourEpisodeWaves", "4" }));
            Assert.IsTrue(cfg.UseMl); Assert.IsTrue(cfg.MlVampires);
            Assert.IsFalse(cfg.MlPartner); Assert.IsFalse(cfg.MlPlayer); Assert.IsFalse(cfg.MlBoss);
            Assert.AreEqual(8, cfg.StartWaveMin); Assert.AreEqual(30, cfg.StartWaveMax); Assert.AreEqual(4, cfg.EpisodeWaves);
            Assert.IsFalse(cfg.UseModelFor(AgentRole.Vampire), "the role being trained never uses a model");
            Assert.IsFalse(cfg.UseModelFor(AgentRole.Partner));
            cfg.ApplyCommandLine(new[] { "app", "-afterhourTrain", "vampire", "-afterhourInfer", "partner" });
            Assert.IsTrue(cfg.MlPartner, "the inferred role becomes an ML agent"); Assert.IsTrue(cfg.UseModelFor(AgentRole.Partner));
            Assert.IsFalse(cfg.UseModelFor(AgentRole.Vampire));
            cfg.ApplyCommandLine(new[] { "app", "-afterhourTrain", "partner", "-afterhourInfer", "vampire", "-afterhourInferShare", "0.5" });
            cfg.ApplyInferShare(1, 8);
            Assert.IsTrue(cfg.MlVampires, "arenas in the share keep the trained vampires");
            cfg.ApplyInferShare(6, 8);
            Assert.IsFalse(cfg.MlVampires, "the rest play the vampires scripted");
            Assert.IsTrue(cfg.MlPartner, "the trained role is never switched off");
            // evaluation without a trainer: only the named role is swapped, the bot player stays untouched
            var ev = new GameObject("ev").AddComponent<TrainingConfig>(); _gos.Add(ev.gameObject);
            ev.ApplyCommandLine(new[] { "app", "-afterhourInfer", "partner", "-afterhourOrders", "-afterhourSeed", "3" });
            Assert.IsTrue(ev.UseMl); Assert.IsTrue(ev.MlPartner); Assert.IsTrue(ev.UseModelFor(AgentRole.Partner));
            Assert.IsFalse(ev.MlPlayer); Assert.IsFalse(ev.MlVampires); Assert.IsFalse(ev.MlBoss);
            Assert.IsTrue(ev.BotOrders); Assert.AreEqual(3, ev.SeedOffset);
            var rng = new SimRandom(42);
            for (int i = 0; i < 200; i++)
            {
                int w = cfg.PickStartWave(rng, 10);
                Assert.That(w, Is.InRange(8, 30)); Assert.AreNotEqual(0, w % 10, "boss waves are skipped");
            }
        }

        [Test]
        public void EpisodesCanStartAtALaterWave()
        {
            var go = new GameObject("TrainingArena_late"); _gos.Add(go);
            var ta = go.AddComponent<TrainingArena>();
            go.GetComponent<Arena>().AutoTick = false;
            var cfg = go.AddComponent<TrainingConfig>();
            cfg.StartWaveMin = cfg.StartWaveMax = 15;
            ta.Seed = 9; ta.Begin();
            Assert.AreEqual(15, ta.Arena.Run.Wave, "the first episode starts at wave 15");
            Assert.AreEqual(RunPhase.Playing, ta.Arena.Phase);
            Assert.GreaterOrEqual(ta.Arena.Run.Level, 15, "with a build that matches the wave");
            Run(ta, Ticks(20f));
            Assert.Greater(ta.Arena.Roster.Of(EntityKind.Vampire).Count, 0, "vampires spawn");
        }

        [Test]
        public void TheBotKeepsChangingDirectionInLaterRuns()
        {
            // SimTime restarts at 0 with every run; the bot's strafe timer did not, so after a long run it circled in one
            // direction for the whole next run (and the evaluation got easier the longer it ran)
            var ta = MakeArena(41);
            var bot = new AfterHour.Player.BotPlayerBrain { GiveOrders = true, OrderMin = 1f, OrderMax = 2f };
            ((AfterHour.Player.PlayerBody)ta.Arena.Get<IPlayerInfo>()).Brain = bot;
            int orders = 0;
            ta.Arena.Events.PartnerOrderGiven += o => orders++;
            Run(ta, Ticks(20f));
            Assert.Greater(orders, 3, "orders in the first run");
            ta.EndEpisode(EpisodeEndReason.TimeLimit);
            orders = 0;
            Run(ta, Ticks(6f));
            Assert.Greater(orders, 0, "the timers start again with the new run");
        }

        [Test]
        public void PartnerSeesTheHoldOrderAndIsPaidForStaying()
        {
            var ta = MakeArena(19);
            var a = ta.Arena;
            var partner = (AfterHour.Partner.PartnerBody)a.Roster.Of(EntityKind.Partner)[0];
            var player = (AfterHour.Player.PlayerBody)a.Get<IPlayerInfo>();
            var b = new ObservationBuilder(AgentRole.Partner);
            var obs = b.Build(a, partner);
            int hold0 = MLContract.PartnerObs - MLContract.PartnerHold;
            Assert.AreEqual(0f, obs[hold0 + 2], "no hold order yet");
            var at = partner.Position;
            player.Brain = new HoldOnce();
            a.Step(Arena.FixedStep);
            Assert.AreEqual(PartnerOrder.Hold, player.PartnerOrder);
            Assert.Less(Vector2.Distance(at, partner.HoldPoint), 5f, "the spot where the order was given");
            partner.Position = partner.HoldPoint + new Vector2(-80f, 0f);
            obs = b.Build(a, partner);
            Assert.AreEqual(1f, obs[hold0 + 2]); Assert.Greater(obs[hold0], 0f, "the spot is to its right");
            Assert.Greater(RewardSpec.PartnerHold(5f), 0f); Assert.Less(RewardSpec.PartnerHold(100f), 0f);
        }

        sealed class HoldOnce : IPlayerBrain
        {
            bool _done;
            public PlayerCommand Decide(HeroBody body, float dt)
            {
                var c = new PlayerCommand { AimPoint = body.Position + Vector2.right * 50f, Order = _done ? PartnerOrder.None : PartnerOrder.Hold };
                _done = true; return c;
            }
        }

        [Test]
        public void EpisodeEndsAndRunRestarts()
        {
            var ta = MakeArena(77);
            ta.Config.MaxEpisodeSeconds = 5f;
            var reasons = new List<EpisodeEndReason>();
            ta.EpisodeEnded += r => reasons.Add(r);
            Run(ta, Ticks(6f));
            Assert.GreaterOrEqual(reasons.Count, 1);
            Assert.AreEqual(EpisodeEndReason.TimeLimit, reasons[0]);
            Assert.AreEqual(RunPhase.Playing, ta.Arena.Phase, "a new run started");
            Assert.Less(ta.Arena.SimTime, 5f);
        }
    }
}
