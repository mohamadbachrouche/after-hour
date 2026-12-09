using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Enemies;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// <see cref="IVisualFactory"/> that builds the toon-shaded character models (heroes, vampire types, boss) and
    /// attaches a <see cref="CharacterAnimator"/>. Keys it does not know, or models that fail to load, fall back to the
    /// previous factory (coloured primitives). Registered by <see cref="CharacterArtModule"/>.
    /// </summary>
    public sealed class ModelVisualFactory : IVisualFactory
    {
        readonly IVisualFactory _fallback;
        readonly CharacterLibrary _lib;
        public CharacterEventHub Hub { get; }
        bool _warned;

        public ModelVisualFactory(IVisualFactory fallback, CharacterLibrary lib, Arena arena)
        {
            _fallback = fallback; _lib = lib; Hub = new CharacterEventHub(arena);
        }

        /// <summary>Maps an entity art key to the role key in the library (or null).</summary>
        public static string RoleOf(string key)
        {
            switch (key)
            {
                case "player": return CharacterModels.Player;
                case "partner": return CharacterModels.Partner;
                case "boss": return CharacterModels.Boss;
                case "vampire.raver": return CharacterModels.Raver;
                case "vampire.raver_glow": return CharacterModels.RaverGlow;
                case "vampire.raver_tank": return CharacterModels.RaverTank;
                case "vampire.raver_thrower": return CharacterModels.RaverThrower;
                default: return null;
            }
        }

        static CharacterAnimator.Kind KindOf(string role)
        {
            switch (role)
            {
                case CharacterModels.Player: return CharacterAnimator.Kind.Player;
                case CharacterModels.Partner: return CharacterAnimator.Kind.Partner;
                case CharacterModels.Boss: return CharacterAnimator.Kind.Boss;
                case CharacterModels.RaverThrower: return CharacterAnimator.Kind.Thrower;
                case CharacterModels.RaverTank: return CharacterAnimator.Kind.Tank;
                default: return CharacterAnimator.Kind.Vampire;
            }
        }

        public GameObject Create(SimEntity e, Arena arena)
        {
            string role = RoleOf(e.VisualKey ?? "");
            if (role != null)
            {
                try
                {
                    bool elite = e is VampireBody v ? v.Elite : (e.Kind == EntityKind.Vampire && e.VisualScale > 1.2f && role != CharacterModels.RaverTank);
                    var cm = CharacterModels.Build(_lib, role, elite);
                    if (cm != null && cm.Anim != null)
                    {
                        cm.Root.AddComponent<CharacterAnimator>().Setup(cm, e, arena, Hub, KindOf(role));
                        return cm.Root;
                    }
                    if (cm != null) Object.Destroy(cm.Root);
                }
                catch (System.Exception ex)
                {
                    if (!_warned) { _warned = true; Debug.LogWarning("[AfterHour] character model '" + role + "' failed, using primitive: " + ex.Message); }
                }
            }
            return _fallback != null ? _fallback.Create(e, arena) : null;
        }
    }

    /// <summary>Registers the character models with the art director (order 10: before club / lighting / VFX modules).</summary>
    public static class CharacterArtModule
    {
        [ArtModule(10)]
        static void Attach(Arena arena, CameraRig rig, ArtDirector art)
        {
            var lib = CharacterLibrary.Load();
            if (lib == null || lib.Entries.Count == 0) { Debug.LogWarning("[AfterHour] CharacterLibrary missing (Tools > AfterHour > Build Character Library); using primitives."); return; }
            if (!ToonMaterials.Available) Debug.LogWarning("[AfterHour] AfterHour/Toon material templates missing; characters use fallback materials.");
            var factory = new ModelVisualFactory(art.Factory, lib, arena);
            art.Factory = factory;
            var go = new GameObject("BossBooth");
            go.transform.SetParent(art.transform, false);
            go.AddComponent<BossBoothDecor>().Attach(arena, lib, factory.Hub);
        }
    }
}
