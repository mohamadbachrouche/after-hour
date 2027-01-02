using System.Collections.Generic;
using AfterHour.Art.Original;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// Presentation layer of one arena. Runs the art modules (the Original presentation installs itself as one),
    /// creates a "Visual" child for every spawned entity through <see cref="Factory"/> and lets the factory recycle it
    /// on removal. Without modules it draws a flat greybox club from <c>Config.Arena</c> and coloured squares.
    /// Listens to arena events only; a failing visual is logged as an error (once per entity type) and never breaks gameplay.
    /// </summary>
    public sealed class ArtDirector : MonoBehaviour
    {
        /// <summary>Replace to swap the fallback squares for real art.</summary>
        public IVisualFactory Factory = new PrimitiveVisualFactory();
        /// <summary>Set by a club art module that builds the real environment.</summary>
        public bool SkipGreyboxClub;
        public CameraRig Rig => _rig;
        public Arena Arena => _arena;

        Arena _arena;
        CameraRig _rig;
        readonly HashSet<SimEntity> _visuals = new HashSet<SimEntity>();
        readonly HashSet<string> _failedCreate = new HashSet<string>(), _failedRelease = new HashSet<string>();

        public void Attach(Arena arena, CameraRig rig)
        {
            _arena = arena; _rig = rig;
            ArtModules.RunAll(arena, rig, this);
            if (!SkipGreyboxClub) BuildGreybox();
            arena.Events.EntitySpawned += OnSpawned;
            arena.Events.EntityRemoved += OnRemoved;
            foreach (EntityKind k in System.Enum.GetValues(typeof(EntityKind)))
            {
                var list = arena.Roster.Of(k);
                for (int i = 0; i < list.Count; i++) OnSpawned(list[i]);
            }
        }

        void OnDestroy()
        {
            if (_arena != null && _arena.Events != null) { _arena.Events.EntitySpawned -= OnSpawned; _arena.Events.EntityRemoved -= OnRemoved; }
        }

        void OnSpawned(SimEntity e)
        {
            if (e == null || _visuals.Contains(e)) return;
            try
            {
                var vis = Factory != null ? Factory.Create(e, _arena) : null;
                if (vis == null) return;
                vis.name = "Visual";
                vis.transform.SetParent(e.transform, false);
                _visuals.Add(e);
            }
            catch (System.Exception ex)
            {
                if (_failedCreate.Add(e.VisualKey ?? e.GetType().Name)) Debug.LogError("[AfterHour] visual creation failed for '" + e.VisualKey + "' (gameplay continues): " + ex);
            }
        }

        /// <summary>Lets a pooling factory recycle the visual before the entity's GameObject is destroyed.</summary>
        void OnRemoved(SimEntity e)
        {
            if (e == null || !_visuals.Remove(e)) return;
            var vis = e.transform.Find("Visual");
            if (vis == null || Factory == null) return;
            try { Factory.Release(e, vis.gameObject); }
            catch (System.Exception ex)
            {
                if (_failedRelease.Add(e.VisualKey ?? e.GetType().Name)) Debug.LogError("[AfterHour] visual release failed for '" + e.VisualKey + "': " + ex);
            }
        }

        /// <summary>Flat greybox club (only when no art module draws one): floor, blocking boxes, exits.</summary>
        void BuildGreybox()
        {
            var cfg = _arena.Config.Arena;
            var g = PGraphics.Create(transform, _arena, -10000f, PBlend.Normal, "Greybox");
            g.FillStyle(0x1a1720).FillRect(0, 0, cfg.width, cfg.height);
            g.FillStyle(0x3a3442);
            foreach (var b in cfg.boxes) g.FillRect(b.x, b.y, b.w, b.h);
            g.FillStyle(0x28e66e);
            foreach (var p in cfg.exits) g.FillRect(p.x - 10f, p.y - 6f, 20f, 12f);
        }
    }
}
