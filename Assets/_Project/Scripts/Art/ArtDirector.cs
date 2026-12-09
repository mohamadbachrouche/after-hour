using System.Collections.Generic;
using AfterHour.Core;
using TMPro;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// Presentation layer of one arena. Builds the greybox club from <c>Config.Arena</c>, creates a "Visual"
    /// child for every spawned entity (through <see cref="Factory"/>, primitives by default), flashes entities
    /// white when hit and shows pooled floating damage numbers. Listens to arena events only; a missing or
    /// failing visual is logged once and never breaks gameplay.
    /// </summary>
    public sealed class ArtDirector : MonoBehaviour
    {
        /// <summary>Replace to swap primitives for models (graphics pass).</summary>
        public IVisualFactory Factory = new PrimitiveVisualFactory();
        /// <summary>Set by a club art module that builds the real environment.</summary>
        public bool SkipGreyboxClub;
        public CameraRig Rig => _rig;
        public Arena Arena => _arena;

        sealed class Handle { public Renderer[] Renderers; public float FlashUntil; }

        const float FlashTime = 0.09f;
        const int PoolSize = 32;

        Arena _arena;
        CameraRig _rig;
        Transform _club;
        readonly Dictionary<SimEntity, Handle> _handles = new Dictionary<SimEntity, Handle>();
        readonly List<Handle> _flashing = new List<Handle>();
        readonly List<SimEntity> _prune = new List<SimEntity>();
        MaterialPropertyBlock _white;
        float _nextPrune;
        bool _warned;

        // floating damage numbers (ring buffer pool)
        TextMeshPro[] _nums; float[] _numBirth; Vector3[] _numStart; int _numNext;
        static string[] _numStrings;
        const float NumLife = 0.7f;

        public void Attach(Arena arena, CameraRig rig)
        {
            _arena = arena; _rig = rig;
            _white = new MaterialPropertyBlock();
            _white.SetColor("_BaseColor", Color.white); _white.SetColor("_Color", Color.white);
            // art modules (characters, club, lighting, VFX ...) may replace the factory / the greybox club
            ArtModules.RunAll(arena, rig, this);
            if (!SkipGreyboxClub) BuildClub();
            arena.Events.EntitySpawned += OnSpawned;
            arena.Events.EntityRemoved += OnRemoved;
            arena.Events.DamageDealt += OnDamage;
            // entities that already exist (heroes spawned by installers)
            foreach (EntityKind k in System.Enum.GetValues(typeof(EntityKind)))
            {
                var list = arena.Roster.Of(k);
                for (int i = 0; i < list.Count; i++) OnSpawned(list[i]);
            }
            BuildNumberPool();
        }

        /// <summary>
        /// Takes the whole art layer down so another one (e.g. the other club theme) can be attached to the same,
        /// still running arena: stops listening, removes every entity visual it created, then destroys itself (club,
        /// lights, post volumes, VFX pools and the character pool live under this object).
        /// </summary>
        public void Detach()
        {
            if (_arena != null && _arena.Events != null) { _arena.Events.EntitySpawned -= OnSpawned; _arena.Events.EntityRemoved -= OnRemoved; _arena.Events.DamageDealt -= OnDamage; }
            foreach (var kv in _handles)
            {
                if (kv.Key == null) continue;
                var vis = kv.Key.transform.Find("Visual");
                if (vis == null) continue;
                vis.name = "Visual(old)";            // the new layer's lookups by name must not find it
                vis.gameObject.SetActive(false);
                Destroy(vis.gameObject);
            }
            _handles.Clear(); _flashing.Clear();
            _arena = null;
            // inactive at once: Destroy only happens at the end of the frame, and the next layer's modules search
            // the scene (e.g. for a directional key light) while building
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_arena != null && _arena.Events != null) { _arena.Events.EntitySpawned -= OnSpawned; _arena.Events.EntityRemoved -= OnRemoved; _arena.Events.DamageDealt -= OnDamage; }
        }

        // ------------------------------------------------------------------ entities
        void OnSpawned(SimEntity e)
        {
            if (e == null || _handles.ContainsKey(e)) return;
            try
            {
                var vis = Factory != null ? Factory.Create(e, _arena) : null;
                if (vis == null) return;
                vis.name = "Visual";
                vis.transform.SetParent(e.transform, false);
                _handles[e] = new Handle { Renderers = vis.GetComponentsInChildren<Renderer>() };
            }
            catch (System.Exception ex)
            {
                if (!_warned) { _warned = true; Debug.LogWarning("[AfterHour] visual creation failed (gameplay continues): " + ex.Message); }
            }
        }

        /// <summary>Lets a pooling factory recycle the visual before the entity's GameObject is destroyed.</summary>
        void OnRemoved(SimEntity e)
        {
            if (e == null || !_handles.TryGetValue(e, out var h)) return;
            if (h.Renderers != null) for (int i = 0; i < h.Renderers.Length; i++) if (h.Renderers[i] != null) h.Renderers[i].SetPropertyBlock(null);
            _handles.Remove(e);
            _flashing.Remove(h);
            var vis = e.transform.Find("Visual");
            if (vis == null || Factory == null) return;
            try { Factory.Release(e, vis.gameObject); }
            catch (System.Exception ex) { Debug.LogWarning("[AfterHour] visual release failed: " + ex.Message); }
        }

        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            if (victim == null) return;
            if (_handles.TryGetValue(victim, out var h) && h.Renderers != null)
            {
                bool wasIdle = h.FlashUntil <= 0f;
                h.FlashUntil = Time.time + FlashTime;
                for (int i = 0; i < h.Renderers.Length; i++) if (h.Renderers[i] != null) h.Renderers[i].SetPropertyBlock(_white);
                if (wasIdle) _flashing.Add(h);
            }
            if (applied > 0.5f) ShowNumber(victim, applied, hit.IsCrit);
        }

        void Update()
        {
            if (_arena == null) return;
            float now = Time.time;
            for (int i = _flashing.Count - 1; i >= 0; i--)
            {
                var h = _flashing[i];
                if (now < h.FlashUntil) continue;
                for (int r = 0; r < h.Renderers.Length; r++) if (h.Renderers[r] != null) h.Renderers[r].SetPropertyBlock(null);
                h.FlashUntil = 0f;
                _flashing.RemoveAt(i);
            }
            UpdateNumbers(now);
            if (now >= _nextPrune)
            {
                _nextPrune = now + 2f;
                _prune.Clear();
                foreach (var kv in _handles) if (kv.Key == null) _prune.Add(kv.Key);
                for (int i = 0; i < _prune.Count; i++) { _flashing.Remove(_handles[_prune[i]]); _handles.Remove(_prune[i]); }
            }
        }

        // ------------------------------------------------------------------ damage numbers
        void BuildNumberPool()
        {
            if (_numStrings == null) { _numStrings = new string[1000]; for (int i = 0; i < 1000; i++) _numStrings[i] = i.ToString(); }
            _nums = new TextMeshPro[PoolSize]; _numBirth = new float[PoolSize]; _numStart = new Vector3[PoolSize];
            var root = new GameObject("DamageNumbers").transform; root.SetParent(transform, false);
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Num");
                go.transform.SetParent(root, false);
                var t = go.AddComponent<TextMeshPro>();
                t.fontSize = 5f; t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold;
                t.textWrappingMode = TextWrappingModes.NoWrap; t.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
                t.sortingOrder = 50;
                go.SetActive(false);
                _nums[i] = t; _numBirth[i] = -10f;
            }
        }

        /// <summary>Max new floating numbers per rendered frame: each one rebuilds a TMP mesh, and late waves
        /// produce dozens of hits per frame. Crits and hero damage always show.</summary>
        const int MaxNumbersPerFrame = 3;
        int _numFrame = -1, _numsThisFrame;

        void ShowNumber(SimEntity victim, float applied, bool crit)
        {
            if (_nums == null) return;
            if (_numFrame != Time.frameCount) { _numFrame = Time.frameCount; _numsThisFrame = 0; }
            if (_numsThisFrame >= MaxNumbersPerFrame && !crit && victim.Team != Team.Heroes) return;
            _numsThisFrame++;
            int i = _numNext; _numNext = (_numNext + 1) % PoolSize;
            var t = _nums[i]; if (t == null) return;
            int v = Mathf.Clamp(Mathf.RoundToInt(applied), 0, 999);
            t.text = _numStrings[v];
            t.color = crit ? new Color(1f, 0.85f, 0.2f) : victim.Team == Team.Heroes ? new Color(1f, 0.3f, 0.35f) : Color.white;
            t.fontSize = crit ? 7f : 5f;
            _numStart[i] = victim.transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 1.6f * Mathf.Max(0.5f, victim.VisualScale), 0f);
            _numBirth[i] = Time.time;
            t.transform.position = _numStart[i];
            t.gameObject.SetActive(true);
        }

        void UpdateNumbers(float now)
        {
            if (_nums == null) return;
            var rot = _rig != null ? _rig.transform.rotation : Quaternion.identity;
            for (int i = 0; i < PoolSize; i++)
            {
                var t = _nums[i];
                if (t == null || !t.gameObject.activeSelf) continue;
                float k = (now - _numBirth[i]) / NumLife;
                if (k >= 1f) { t.gameObject.SetActive(false); continue; }
                t.transform.position = _numStart[i] + Vector3.up * (k * 1.2f);
                t.transform.rotation = rot;
                var c = t.color; c.a = 1f - k * k; t.color = c;
            }
        }

        // ------------------------------------------------------------------ greybox club
        static float HeightOf(string id)
        {
            if (id.StartsWith("wall_bottom")) return 0.4f;       // near wall kept low so it never hides the floor from the camera
            if (id.StartsWith("wall")) return 3f;
            if (id.StartsWith("pillar")) return 4f;
            if (id.StartsWith("dj")) return 1.2f;
            if (id.StartsWith("bar_counter")) return 1.1f;
            if (id.StartsWith("bar")) return 1.1f;
            if (id.StartsWith("sofa") || id.StartsWith("armchair")) return 0.8f;
            if (id.StartsWith("speaker")) return 1.6f;
            if (id.StartsWith("stool")) return 0.6f;
            if (id.StartsWith("corner")) return 2f;
            return 1f;
        }

        static Color ColorOf(string id)
        {
            if (id.StartsWith("wall")) return new Color(0.22f, 0.2f, 0.27f);
            if (id.StartsWith("pillar")) return new Color(0.3f, 0.28f, 0.34f);
            if (id.StartsWith("dj")) return new Color(0.35f, 0.1f, 0.18f);
            if (id.StartsWith("bar")) return new Color(0.4f, 0.25f, 0.15f);
            if (id.StartsWith("sofa") || id.StartsWith("armchair")) return new Color(0.45f, 0.15f, 0.2f);
            return new Color(0.28f, 0.26f, 0.3f);
        }

        void BuildClub()
        {
            var cfg = _arena.Config.Arena;
            _club = new GameObject("Club").transform; _club.SetParent(transform, false);
            // floor
            Block("Floor", new Vector2(cfg.width * 0.5f, cfg.height * 0.5f), new Vector2(cfg.width, cfg.height), -0.1f, 0.1f, new Color(0.1f, 0.09f, 0.13f), false);
            foreach (var b in cfg.boxes)
            {
                float h = HeightOf(b.id);
                Block(b.id, new Vector2(b.x + b.w * 0.5f, b.y + b.h * 0.5f), new Vector2(b.w, b.h), 0f, h, ColorOf(b.id), false);
            }
            // exits: green emissive quads on the floor at the vampire spawn points
            foreach (var p in cfg.exits)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Exit"; Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(_club, false);
                q.transform.position = _arena.ToWorld(p, 0.03f);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = new Vector3(2.2f, 1.4f, 1f);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = ArtMaterials.Get(new Color(0.15f, 1f, 0.4f), true);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void Block(string name, Vector2 centreSim, Vector2 sizeSim, float y0, float height, Color col, bool emissive)
        {
            float s = _arena.WorldScale;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name; Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(_club, false);
            c.transform.position = _arena.ToWorld(centreSim, y0 + height * 0.5f);
            c.transform.localScale = new Vector3(sizeSim.x * s, height, sizeSim.y * s);
            c.GetComponent<Renderer>().sharedMaterial = ArtMaterials.Get(col, emissive);
        }
    }
}
