using System.Collections.Generic;
using AfterHour.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// The characters / pickups / projectiles part of the Original presentation. Owns the entity visual factory (one
    /// <see cref="OriginalVisual"/> per spawned entity, pooled), ticks every visual once per frame, draws the game crosshair
    /// (L3941: a 6x6 white square with a 2x2 red dot at the mouse, depth 20000; the OS cursor is hidden like
    /// <c>cursor: none</c>) and tells the vampires when a blackout makes their eyes glow (from <see cref="OriginalLights"/>).
    /// Presentation only. Other parts reach it with <c>stage.Get&lt;OriginalCharacters&gt;()</c>.
    /// </summary>
    public sealed class OriginalCharacters : OriginalStage.IPart
    {
        public OriginalStage Stage { get; private set; }
        public OriginalFx Fx { get; private set; }
        public Transform Root { get; private set; }
        public OriginalVisualFactory Factory { get; private set; }
        /// <summary>True during a blackout: vampire eyes are visible (setBlackout).</summary>
        public bool Blackout { get; private set; }
        /// <summary>Beat position of the light clock (the dance party and the DJ move to it).</summary>
        public double BeatPos => _lights != null ? _lights.BeatPos : 0.0;
        /// <summary>Visual of an entity, if it has one (tests, boss part).</summary>
        public OriginalVisual VisualOf(SimEntity e) { foreach (var v in Live) if (v != null && v.E == e) return v; return null; }

        public readonly List<OriginalVisual> Live = new List<OriginalVisual>(256);
        readonly Dictionary<SimEntity, string> _markReason = new Dictionary<SimEntity, string>();
        PGraphics _cross;
        bool _hidCursor;
        OriginalLights _lights;

        public void Attach(OriginalStage stage)
        {
            Stage = stage;
            Fx = stage.Get<OriginalFx>();
            Root = new GameObject("Characters").transform;
            Root.SetParent(stage.transform, false);
            Factory = new OriginalVisualFactory(this);
            _cross = PGraphics.Create(Root, stage.Arena, 20000f, PBlend.Normal, "Crosshair");
            _cross.Visible = false;
            stage.Arena.Events.MarkRemoving += OnMarkRemoving;
            stage.Arena.Events.PhaseChanged += OnPhase;
            _lights = stage.Get<OriginalLights>();
            if (_lights != null) { _lights.BlackoutChanged += OnBlackout; Blackout = _lights.Blackout; }
            if (Application.isPlaying) { Cursor.visible = false; _hidCursor = true; }
        }

        public void Detach()
        {
            if (Stage != null && Stage.Arena != null && Stage.Arena.Events != null) { Stage.Arena.Events.MarkRemoving -= OnMarkRemoving; Stage.Arena.Events.PhaseChanged -= OnPhase; }
            if (_lights != null) _lights.BlackoutChanged -= OnBlackout;
            if (_hidCursor) Cursor.visible = true;
        }

        void OnBlackout(bool on) => Blackout = on;

        void OnPhase(RunPhase from, RunPhase to) { if (to == RunPhase.GameOver) StartDanceParty(); }

        /// <summary>
        /// startDanceParty (L2708): every living vampire, sorted by y, walks to a grid in front of the DJ and dances (3 styles) to
        /// the beat. Presentation only: the simulation is frozen in GameOver, so only the vampires' visuals move. Own RNG
        /// (Phaser Between = floor(rnd*(max-min+1))+min), seeded from the arena seed.
        /// </summary>
        public int StartDanceParty()
        {
            var list = new List<VampireVisual>();
            foreach (var v in Live) if (v is VampireVisual vv && !vv.Orphan && vv.CanDance) list.Add(vv);
            var keys = new Dictionary<VampireVisual, float>();
            foreach (var v in list) keys[v] = v.EntityY;
            var idx = new Dictionary<VampireVisual, int>(); for (int i = 0; i < list.Count; i++) idx[list[i]] = i;
            list.Sort((a, b) => { int c = keys[a].CompareTo(keys[b]); return c != 0 ? c : idx[a].CompareTo(idx[b]); });
            var rng = new System.Random(unchecked(Stage.Arena.Seed * 31 + Stage.Arena.Run.Wave * 977 + 0xDA17));
            int Between(int a, int b) => (int)System.Math.Floor(rng.NextDouble() * (b - a + 1) + a);
            int n = list.Count, cols = Mathf.Max(5, Mathf.CeilToInt(Mathf.Sqrt(n * 2.5f)));
            for (int i = 0; i < n; i++)
            {
                int row = i / cols, col = i % cols, nRow = Mathf.Min(cols, n - row * cols);
                float x = 320f + (col - (nRow - 1) / 2f) * 24f + (row % 2 != 0 ? 12f : 0f) + Between(-3, 3);
                float y = 112f + row * 18f + Between(-2, 2);
                list[i].StartDance(x, y, Between(0, 2));
            }
            return n;
        }

        void OnMarkRemoving(SimEntity mark, string reason) { if (mark != null) _markReason[mark] = reason; }

        /// <summary>Reason a mark was removed by the wave end ("collect" / "lost"), or null for a normal pickup.</summary>
        public string TakeMarkReason(SimEntity mark)
        {
            if (mark == null || !_markReason.TryGetValue(mark, out var r)) return null;
            _markReason.Remove(mark); return r;
        }

        /// <summary>PoolKeys whose tick already failed (ticks run every frame: report each kind once).</summary>
        readonly HashSet<string> _failedTicks = new HashSet<string>();

        public void Tick(float dt)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                var v = Live[i];
                if (v == null) { Live.RemoveAt(i); continue; }
                try { v.Tick(dt); }
                catch (System.Exception e) { if (_failedTicks.Add(v.PoolKey)) Debug.LogError("[AfterHour] visual tick failed (" + v.PoolKey + "): " + e); }
                if (v.Orphan && v.IsFinished) { Live.RemoveAt(i); Factory.Pool(v); }
            }
            Crosshair();
        }

        void Crosshair()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Application.isPlaying || Stage.Rig == null) { _cross.Visible = false; return; }
            var p = Stage.Rig.ScreenToSim(mouse.position.ReadValue());
            _cross.Visible = true;
            _cross.Clear();
            _cross.LineStyle(1f, 0xffffff, 1f); _cross.StrokeRect(Mathf.Round(p.x) - 3f, Mathf.Round(p.y) - 3f, 6f, 6f);
            _cross.FillStyle(0xe61e30, 1f); _cross.FillRect(Mathf.Round(p.x) - 1f, Mathf.Round(p.y) - 1f, 2f, 2f);
        }
    }

    /// <summary>
    /// Creates the "Visual" of every simulated entity from its VisualKey (player, partner, vampire.*, boss, boss_disc,
    /// boss_bass_ring, bullet, bullet.partner, waveshot, bottle, mark, toxic, chest, shard) with the original sprites, and
    /// pools them: <see cref="Release"/> takes the visual back (some keep animating as orphans: marks flying to the player,
    /// fading puddles). Unknown keys fall back to the coloured primitive. Registered as <c>art.Factory</c> by the module.
    /// </summary>
    public sealed class OriginalVisualFactory : IVisualFactory
    {
        readonly OriginalCharacters _ch;
        readonly PrimitiveVisualFactory _fallback = new PrimitiveVisualFactory();
        readonly Dictionary<string, Stack<OriginalVisual>> _pool = new Dictionary<string, Stack<OriginalVisual>>();
        Transform _poolRoot;
        readonly HashSet<string> _failedReleases = new HashSet<string>();

        public OriginalVisualFactory(OriginalCharacters ch) { _ch = ch; }

        /// <summary>The visual kind of a key, or null if the Original presentation has none for it.</summary>
        public static System.Type KindOf(string key)
        {
            if (key == null) return null;
            if (key.StartsWith("vampire.")) return typeof(VampireVisual);
            switch (key)
            {
                case "player": return typeof(PlayerVisual);
                case "partner": return typeof(PartnerVisual);
                case "boss": return typeof(BossVisual);
                case "boss_disc": return typeof(DiscVisual);
                case "boss_bass_ring": return typeof(BassRingVisual);
                case "bullet": case "bullet.partner": case "waveshot": return typeof(BulletVisual);
                case "bottle": return typeof(BottleVisual);
                case "mark": return typeof(MarkVisual);
                case "toxic": return typeof(ToxicVisual);
                case "chest": return typeof(ChestVisual);
                case "shard": return typeof(ShardVisual);
            }
            return null;
        }

        public GameObject Create(SimEntity e, Arena arena)
        {
            var kind = KindOf(e.VisualKey);
            if (kind == null) return _fallback.Create(e, arena);
            OriginalVisual v = null;
            if (_pool.TryGetValue(e.VisualKey, out var st) && st.Count > 0) { v = st.Pop(); }
            if (v != null) { v.Rebind(e); }
            else
            {
                var go = new GameObject("Visual");
                v = (OriginalVisual)go.AddComponent(kind);
                v.Setup(_ch, e);
            }
            _ch.Live.Add(v);
            return v.gameObject;
        }

        public bool Release(SimEntity e, GameObject visual)
        {
            var v = visual != null ? visual.GetComponent<OriginalVisual>() : null;
            if (v == null) return false;                       // fallback primitive: destroyed with the entity
            bool keep = false;
            try { keep = v.OnEntityRemoved(); }
            catch (System.Exception ex) { if (_failedReleases.Add(v.PoolKey)) Debug.LogError("[AfterHour] visual release failed (" + v.PoolKey + "): " + ex); }
            if (keep) { v.Orphan = true; visual.transform.SetParent(_ch.Root, false); return true; }
            _ch.Live.Remove(v);
            Pool(v);
            return true;
        }

        /// <summary>Unbinds a visual and parks it for reuse.</summary>
        public void Pool(OriginalVisual v)
        {
            v.Unbind(); v.Orphan = false;
            if (_poolRoot == null) { _poolRoot = new GameObject("VisualPool").transform; _poolRoot.SetParent(_ch.Root, false); }
            v.transform.SetParent(_poolRoot, false);
            v.gameObject.SetActive(false);
            if (!_pool.TryGetValue(v.PoolKey, out var st)) _pool[v.PoolKey] = st = new Stack<OriginalVisual>();
            if (st.Count < 128) st.Push(v); else Object.Destroy(v.gameObject);
        }
    }
}
