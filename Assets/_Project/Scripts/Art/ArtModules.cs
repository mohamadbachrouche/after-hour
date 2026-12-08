using System;
using System.Collections.Generic;
using System.Reflection;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// Marks a static method <c>void Attach(Arena arena, CameraRig rig, ArtDirector art)</c> that adds a
    /// presentation module (character models, club environment, lighting, VFX ...). Modules run in
    /// ascending order before the greybox club is built, so they can swap <see cref="ArtDirector.Factory"/>
    /// or set <see cref="ArtDirector.SkipGreyboxClub"/>. Why: the graphics pass is done by independent
    /// modules that never edit each other's files.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ArtModuleAttribute : Attribute
    {
        public readonly int Order;
        public ArtModuleAttribute(int order = 0) { Order = order; }
    }

    /// <summary>Finds and runs all [ArtModule] methods (once per ArtDirector). A failing module is logged, never fatal.</summary>
    public static class ArtModules
    {
        static List<(int, MethodInfo)> _mods;

        public static void RunAll(Arena arena, CameraRig rig, ArtDirector art)
        {
            if (_mods == null)
            {
                _mods = new List<(int, MethodInfo)>();
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (!asm.GetName().Name.StartsWith("AfterHour")) continue;
                    foreach (var t in asm.GetTypes())
                        foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                        {
                            var a = m.GetCustomAttribute<ArtModuleAttribute>();
                            if (a != null) _mods.Add((a.Order, m));
                        }
                }
                _mods.Sort((x, y) => x.Item1 != y.Item1 ? x.Item1.CompareTo(y.Item1) : string.CompareOrdinal(x.Item2.DeclaringType.FullName, y.Item2.DeclaringType.FullName));
            }
            foreach (var (_, m) in _mods)
            {
                try { m.Invoke(null, new object[] { arena, rig, art }); }
                catch (Exception e) { Debug.LogError("[AfterHour] art module " + m.DeclaringType.Name + " failed: " + (e.InnerException ?? e).Message); }
            }
        }
    }
}
