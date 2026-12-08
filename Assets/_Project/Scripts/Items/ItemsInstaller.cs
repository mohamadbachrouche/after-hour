using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Items
{
    /// <summary>
    /// Registers the economy services of an arena: pickup factory, run flow (also a system), shop and
    /// level-up services. Interactive play saves to PlayerPrefs; batch mode / edit mode use the memory
    /// store so tests and training arenas never touch the player's save (swap via RunFlow.Store).
    /// </summary>
    public static class ItemsInstaller
    {
        [ArenaInstaller(10)]
        public static void Install(Arena arena)
        {
            arena.Register<IPickupFactory>(new PickupFactory(arena));
            var shop = new ShopService(arena.Config, arena.Rng);
            var level = new LevelUpService(arena.Config, arena.Rng);
            arena.Register(shop);
            arena.Register(level);
            IRunStore store = Application.isPlaying && !Application.isBatchMode ? new PlayerPrefsRunStore() : (IRunStore)new MemoryRunStore();
            var flow = new RunFlow(arena, shop, level, store);
            arena.Register<IRunFlow>(flow);
            arena.Register(flow);
            arena.Register<IShopView>(new ShopViewAdapter(flow));
        }
    }
}
