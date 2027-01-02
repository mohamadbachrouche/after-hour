using System;
using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Enemies;

namespace AfterHour.ML
{
    /// <summary>
    /// The vampires as one team: a single trained network (Resources/ML/AfterHourVampireTeam.bytes, trained in the headless
    /// simulator against the human-like test player) tells each vampire where around the player to go and when to throw its bottle.
    /// An extra input sets how hard it tries. Here it follows the player's health: the team presses a healthy player and lets go of
    /// a hurt one, so fights get close without ending at once. The bodies still apply all rules (speed, cooldowns, attack slots).
    /// Why a team and not one network per vampire: each one also sees from which sides the others already come.
    /// Same maths as VampireTeam in tools/headless/Vampires.cs, which trains it.
    /// </summary>
    public sealed class NeuralVampireTeam : IArenaSystem
    {
        const string File = "AfterHourVampireTeam";
        const int Period = 15;                          // ticks between two decisions of one vampire
        const int Inputs = MLContract.VampireObs + 5;   // what one vampire sees + pressure + vampires on each side
        const float Unit = 60f;                         // px per network unit
        const float MaxOffset = 300f;                   // furthest spot from the player that can be asked for
        const float NearRadius = 130f;                  // vampires this close count as surrounding the player
        const float SideFull = 8f;                      // this many vampires on one side = input 1

        readonly Arena _a; readonly PolicyNet _net;
        readonly List<TeamVampireBrain> _mates = new List<TeamVampireBrain>();
        readonly int[] _side = new int[4];
        readonly float[] _c = new float[2];

        /// <summary>0 = lets the player breathe .. 1 = presses as hard as it can.</summary>
        public float Pressure { get; private set; } = 1f;
        public int Order => 1003;

        public NeuralVampireTeam(Arena arena, PolicyNet net)
        {
            _a = arena; _net = net;
            arena.Events.EntityKilled += (victim, hit) => _mates.RemoveAll(m => m.Body == victim);
            arena.Events.PhaseChanged += (from, to) => { if (RunPhases.OutsideRun(to)) _mates.Clear(); };
        }

        /// <summary>The team network, or null when the game comes without one.</summary>
        public static PolicyNet LoadNet(string folder = null) => PolicyNet.Load(File, Inputs, folder);

        /// <summary>Takes over a vampire that has just been spawned.</summary>
        public void Join(VampireBody body)
        {
            var mate = new TeamVampireBrain(this, body);
            _mates.Add(mate);
            body.Brain = mate;
        }

        public void SimTick(float dt)
        {
            if (_a.Phase != RunPhase.Playing) return;
            var hero = _a.Get<IPlayerInfo>()?.Body;
            if (hero == null) return;
            Array.Clear(_side, 0, _side.Length);
            for (int i = 0; i < _mates.Count; i++)
            {
                var rel = _mates[i].Body.Position - hero.Position;
                if (rel.magnitude < NearRadius) _side[Side(rel)]++;
            }
            var w = _a.Config.Waves;
            Pressure = Mathf.InverseLerp(w.letGoBelowHp, w.pressAboveHp, hero.Hp / Mathf.Max(1f, hero.MaxHp));
        }

        static int Side(Vector2 d) => (d.x >= 0f ? 1 : 0) + (d.y >= 0f ? 2 : 0);

        /// <summary>One vampire of the team.</summary>
        sealed class TeamVampireBrain : IVampireBrain
        {
            public readonly VampireBody Body;
            readonly NeuralVampireTeam _team;
            readonly ObservationBuilder _obs = new ObservationBuilder(AgentRole.Vampire);
            readonly float[] _own = new float[MLContract.VampireObs], _in = new float[Inputs];
            readonly float _phase;
            int _wait; bool _throw; Vector2 _offset;

            public TeamVampireBrain(NeuralVampireTeam team, VampireBody body)
            {
                _team = team; Body = body;
                _phase = body.Position.x * 7f + body.Position.y * 3f;
                _wait = 1 + team._mates.Count % 5;                 // not everybody thinks in the same tick
            }

            public VampireCommand Decide(HostileBody body, float dt)
            {
                var cmd = new VampireCommand { SpeedMul = 1f };
                var a = _team._a; var hero = a.Get<IPlayerInfo>()?.Body;
                if (hero == null) return cmd;
                if (--_wait <= 0) { _wait = Period; Think(a, hero.ChasePoint); }

                var way = hero.ChasePoint + _offset - Body.Position;
                float len = way.magnitude;
                cmd.MoveDir = len > 3f ? way / len : Vector2.zero;
                var c = a.Config.Enemies;
                if (Body.Def.zigzag && len > 3f)                    // the glowstick raver keeps its walk
                    cmd.MoveDir += new Vector2(-way.y, way.x) / len * (Mathf.Sin(a.SimTime * c.zigzagFreq + _phase) * c.zigzagAmp);
                if (_throw && Body.CanThrow) { cmd.Throw = true; cmd.ThrowTarget = hero.Position + hero.Velocity * c.bottleLead; _throw = false; }
                return cmd;
            }

            void Think(Arena a, Vector2 hero)
            {
                _obs.Build(a, Body, _own);
                Array.Copy(_own, _in, _own.Length);
                int n = _own.Length, side = Side(Body.Position - hero);
                _in[n] = _team.Pressure;
                for (int i = 0; i < 4; i++) _in[n + 1 + i] = Mathf.Clamp01(_team._side[side ^ i] / SideFull);   // own side first
                _team._net.Decide(_in, _team._c, out int button, Body.CanThrow);
                // PolicyNet divides by its clip of 3
                _offset = Vector2.ClampMagnitude(new Vector2(_team._c[0], _team._c[1]) * (PolicyNet.ActionClip * Unit), MaxOffset);
                _throw = button == 1;
            }
        }
    }
}
