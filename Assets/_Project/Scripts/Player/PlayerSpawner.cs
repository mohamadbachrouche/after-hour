using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// Creates the player body in an arena and resets it between runs (position, health, run-bound state).
    /// Why a spawner: the run flow calls IHeroSpawner.ResetHeroes without knowing the concrete hero classes.
    /// </summary>
    public sealed class PlayerSpawner : IHeroSpawner
    {
        readonly Arena _arena;
        public PlayerBody Player { get; private set; }

        public PlayerSpawner(Arena arena) { _arena = arena; }

        /// <summary>Creates the player GameObject "Player" under the arena at the configured spawn.</summary>
        public PlayerBody Create()
        {
            var go = new GameObject("Player");
            go.transform.SetParent(_arena.transform, false);
            Player = go.AddComponent<PlayerBody>();
            Player.Init(_arena, _arena.Config.Arena.playerSpawn);
            _arena.Roster.Add(Player);
            return Player;
        }

        public void ResetHeroes(bool fullHeal)
        {
            if (Player == null || Player.Removed)
            {
                var brain = Player != null ? Player.Brain : null;
                Create();
                Player.Brain = brain;
                _arena.Register<IPlayerInfo>(Player);
                return;
            }
            Player.ResetRunState();
            Player.Reposition(_arena.Config.Arena.playerSpawn, fullHeal);
        }
    }

    /// <summary>Installs the player (spawner service + IPlayerInfo) into every arena.</summary>
    public static class PlayerInstaller
    {
        [ArenaInstaller(30)]
        public static void Install(Arena a)
        {
            var spawner = new PlayerSpawner(a);
            a.Register<IHeroSpawner>(spawner);
            var body = spawner.Create();
            a.Register<IPlayerInfo>(body);
        }
    }
}
