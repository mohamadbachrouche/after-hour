using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Installs the Original presentation (Philipp's Phaser look) into the art layer: one <see cref="OriginalStage"/>
    /// under the ArtDirector that owns the club, lights, effects and entity sprites. It is the only presentation on
    /// main (the 3D themes live on branch 3d-brawl-stars). Why a module: ArtDirector stays generic and the Original
    /// layer only listens to arena events.
    /// </summary>
    public static class OriginalArtModule
    {
        [ArtModule(-100)]
        static void Attach(Arena arena, CameraRig rig, ArtDirector art)
        {
            art.SkipGreyboxClub = true;
            var go = new GameObject("Original");
            go.transform.SetParent(art.transform, false);
            var stage = go.AddComponent<OriginalStage>();
            stage.Attach(arena, rig, art);
            var chars = stage.Get<OriginalCharacters>();
            if (chars != null) art.Factory = chars.Factory;
        }
    }

    /// <summary>
    /// Root of the Original presentation of one arena. Parts register here in order (club, decor, lighting, characters,
    /// effects ...). Each part is a plain class with <c>Attach</c> and optional per-frame <c>Tick</c>, so the stage is the
    /// only MonoBehaviour that needs Update. New parts are added in Attach. Presentation only: parts read the arena and listen to its events.
    /// </summary>
    public sealed class OriginalStage : MonoBehaviour
    {
        public Arena Arena { get; private set; }
        public CameraRig Rig { get; private set; }
        public ArtDirector Art { get; private set; }
        /// <summary>Music position for the light show (set by the shell from the audio layer; null = no music).</summary>
        public System.Func<MusicPos> Music;
        public MusicPos MusicNow => Music != null ? Music() : default;

        /// <summary>One piece of the presentation (club, lights, characters, …).</summary>
        public interface IPart
        {
            void Attach(OriginalStage stage);
            void Tick(float dt);
            void Detach();
        }

        readonly System.Collections.Generic.List<IPart> _parts = new System.Collections.Generic.List<IPart>();

        public void Attach(Arena arena, CameraRig rig, ArtDirector art)
        {
            Arena = arena; Rig = rig; Art = art;
            // the parts, in build order (later parts may look up earlier ones with Get<T>)
            Add(new OriginalClub());
            Add(new OriginalDecor());
            Add(new OriginalLights());
            Add(new OriginalFx());            // characters, pickups, projectiles and generic effects (spec sections e, f)
            Add(new OriginalCharacters());
            Add(new OriginalBoss());          // Count 909: DJ / coffin / statue choreography and attack telegraphs
        }

        void Add(IPart p)
        {
            try { p.Attach(this); _parts.Add(p); }
            catch (System.Exception e) { Debug.LogError("[AfterHour] Original part " + p.GetType().Name + " failed: " + e); }
        }

        public T Get<T>() where T : class, IPart
        {
            for (int i = 0; i < _parts.Count; i++) if (_parts[i] is T t) return t;
            return null;
        }

        /// <summary>Parts whose tick already failed (ticks run every frame: report each part once).</summary>
        readonly System.Collections.Generic.HashSet<IPart> _failedTicks = new System.Collections.Generic.HashSet<IPart>();

        void Update() => Run(Time.deltaTime);

        void Run(float dt)
        {
            for (int i = 0; i < _parts.Count; i++)
            {
                try { _parts[i].Tick(dt); }
                catch (System.Exception e) { if (_failedTicks.Add(_parts[i])) Debug.LogError("[AfterHour] Original part " + _parts[i].GetType().Name + " tick failed: " + e); }
            }
        }

        /// <summary>Runs one presentation frame by hand (edit-mode snapshots).</summary>
        public void TickNow(float dt = -1f) => Run(dt >= 0f ? dt : Time.deltaTime);

        void OnDestroy()
        {
            for (int i = 0; i < _parts.Count; i++)
            {
                try { _parts[i].Detach(); }
                catch (System.Exception e) { Debug.LogError("[AfterHour] Original part " + _parts[i].GetType().Name + " detach failed: " + e); }
            }
            _parts.Clear();
        }
    }
}
