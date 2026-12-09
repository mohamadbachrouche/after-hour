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

        // ---------------- pooling of vampire models (instantiating skinned models mid-wave causes hitches)
        readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Stack<CharacterModel>> _pool = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Stack<CharacterModel>>();
        readonly System.Collections.Generic.Dictionary<GameObject, CharacterModel> _models = new System.Collections.Generic.Dictionary<GameObject, CharacterModel>();
        Transform _poolRoot;
        /// <summary>Parent of the (inactive) pool; set to the ArtDirector so the pool dies with the art layer (live theme switch).</summary>
        public Transform PoolParent;

        static bool Pooled(string role) => role == CharacterModels.Raver || role == CharacterModels.RaverGlow || role == CharacterModels.RaverTank || role == CharacterModels.RaverThrower;
        static string PoolKey(string role, bool elite) => elite ? role + "+e" : role;

        Transform PoolRoot()
        {
            if (_poolRoot == null)
            {
                var go = new GameObject("CharacterPool"); go.SetActive(false);
                if (PoolParent != null) go.transform.SetParent(PoolParent, false); else Object.DontDestroyOnLoad(go);
                _poolRoot = go.transform;
            }
            return _poolRoot;
        }

        /// <summary>Builds models ahead of time (at load) so waves never instantiate skinned meshes.</summary>
        public void Prewarm(string role, bool elite, int count)
        {
            var key = PoolKey(role, elite);
            if (!_pool.TryGetValue(key, out var st)) _pool[key] = st = new System.Collections.Generic.Stack<CharacterModel>();
            for (int i = 0; i < count; i++)
            {
                var cm = CharacterModels.Build(_lib, role, elite);
                if (cm == null) return;
                cm.Root.transform.SetParent(PoolRoot(), false);
                _models[cm.Root] = cm;
                st.Push(cm);
            }
        }

        public bool Release(SimEntity e, GameObject visual)
        {
            if (visual != null && _models.TryGetValue(visual, out var cm) && Pooled(cm.Role))
            {
                var anim = visual.GetComponent<CharacterAnimator>();
                if (anim != null) Object.Destroy(anim);
                visual.transform.SetParent(PoolRoot(), false);
                var key = PoolKey(cm.Role, cm.Elite);
                if (!_pool.TryGetValue(key, out var st)) _pool[key] = st = new System.Collections.Generic.Stack<CharacterModel>();
                st.Push(cm);
                return true;
            }
            return _fallback != null && _fallback.Release(e, visual);
        }

        public GameObject Create(SimEntity e, Arena arena)
        {
            string role = RoleOf(e.VisualKey ?? "");
            if (role != null)
            {
                try
                {
                    bool elite = e is VampireBody v ? v.Elite : (e.Kind == EntityKind.Vampire && e.VisualScale > 1.2f && role != CharacterModels.RaverTank);
                    CharacterModel cm = null;
                    if (Pooled(role) && _pool.TryGetValue(PoolKey(role, elite), out var st) && st.Count > 0) cm = st.Pop();
                    else
                    {
                        cm = CharacterModels.Build(_lib, role, elite);
                        if (cm != null) _models[cm.Root] = cm;
                    }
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
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterhourNoChars") >= 0) return;   // A/B perf switch
            var lib = CharacterLibrary.Load();
            if (lib == null || lib.Entries.Count == 0) { Debug.LogWarning("[AfterHour] CharacterLibrary missing (Tools > AfterHour > Build Character Library); using primitives."); return; }
            if (!ToonMaterials.Available) Debug.LogWarning("[AfterHour] AfterHour/Toon material templates missing; characters use fallback materials.");
            var factory = new ModelVisualFactory(art.Factory, lib, arena) { PoolParent = art.transform };
            art.Factory = factory;
            // prewarm the pool so mid-wave spawns never instantiate skinned models
            factory.Prewarm(CharacterModels.Raver, false, 16); factory.Prewarm(CharacterModels.RaverGlow, false, 10);
            factory.Prewarm(CharacterModels.RaverTank, false, 10); factory.Prewarm(CharacterModels.RaverThrower, false, 10);
            factory.Prewarm(CharacterModels.Raver, true, 3); factory.Prewarm(CharacterModels.RaverGlow, true, 3);
            factory.Prewarm(CharacterModels.RaverTank, true, 3); factory.Prewarm(CharacterModels.RaverThrower, true, 3);
            var go = new GameObject("BossBooth");
            go.transform.SetParent(art.transform, false);
            go.AddComponent<BossBoothDecor>().Attach(arena, lib, factory.Hub);
        }
    }
}
