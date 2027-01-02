using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// Sets up an arena: registers the core services (Combat) and then runs every
    /// [ArenaInstaller] method found in the AfterHour assemblies, in ascending order.
    /// Used by the game scene, PlayMode tests and the ML training arenas alike.
    /// </summary>
    public static class ArenaBootstrap
    {
        static List<(int order, MethodInfo m)> _installers;

        public static void InstallAll(Arena arena)
        {
            arena.Register<ICombat>(new Combat(arena));
            foreach (var (_, m) in Installers()) m.Invoke(null, new object[] { arena });
            RequireServices(arena);
        }

        /// <summary>
        /// Stops with a clear error if a feature the game cannot run without did not install itself. Callers look services up with
        /// <c>Get&lt;T&gt;()?.</c>, so without this check a missing one would only show as damage, rewards or waves that never come.
        /// </summary>
        static void RequireServices(Arena arena)
        {
            arena.Require<ICombat>(); arena.Require<IPlayerInfo>(); arena.Require<IHeroSpawner>();
            arena.Require<IVampireFactory>(); arena.Require<IWaveInfo>(); arena.Require<IPickupFactory>();
            arena.Require<IRunFlow>(); arena.Require<IShopView>();
        }

        static List<(int, MethodInfo)> Installers()
        {
            if (_installers != null) return _installers;
            _installers = new List<(int, MethodInfo)>();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var n = asm.GetName().Name;
                if (!n.StartsWith("AfterHour")) continue;
                foreach (var t in asm.GetTypes())
                    foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        var a = m.GetCustomAttribute<ArenaInstallerAttribute>();
                        if (a == null) continue;
                        var ps = m.GetParameters();
                        if (ps.Length != 1 || ps[0].ParameterType != typeof(Arena)) { Debug.LogError("[AfterHour] bad installer " + t.Name + "." + m.Name); continue; }
                        _installers.Add((a.Order, m));
                    }
            }
            _installers.Sort((x, y) => x.Item1 != y.Item1 ? x.Item1.CompareTo(y.Item1) : string.CompareOrdinal(x.Item2.DeclaringType.FullName, y.Item2.DeclaringType.FullName));
            return _installers;
        }
    }
}
