using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AfterHour.Art.Neon
{
    /// <summary>
    /// Builds a toon-shaded, recoloured model of a role from the <see cref="CharacterLibrary"/>: replaces the
    /// imported materials by cached AfterHour/Toon materials (palette per role: heroes cyan rim, vampires pale skin +
    /// emissive red eyes + role colour, elites brighter with a gold outline), normalises the height and attaches the
    /// procedural accessories (sunglasses, glowsticks, bottle, headphones, cape, guns). Presentation only.
    /// Neon theme: copy of this file as it was in the overnight build (commit 027b323), selected by
    /// <see cref="AfterHour.Core.ThemePrefs"/>. Only the vampires changed since (user request): long sleeves + trousers in the
    /// role colours (<see cref="VampireClothing.Cover"/>) and a cloak with a neon lining; everything else is the overnight look.
    /// </summary>
    public static class CharacterModels
    {
        public const string Player = "player", Partner = "partner", Raver = "raver", RaverGlow = "raver_glow",
            RaverThrower = "raver_thrower", RaverTank = "raver_tank", Boss = "boss";
        static bool IsVampire(string role) => role == Raver || role == RaverGlow || role == RaverThrower || role == RaverTank || role == Boss;
        public static readonly string[] AllRoles = { Player, Partner, Raver, RaverGlow, RaverThrower, RaverTank, Boss };

        struct Look { public Color Color; public Color Emission; public bool Emissive; public bool Map; }

        static readonly Color VampSkin = new Color(0.92f, 0.84f, 0.95f);
        static readonly Color HeroSkin = new Color(0.98f, 0.78f, 0.63f);
        static readonly Color EyeRed = new Color(5f, 0.12f, 0.15f);       // HDR emission (linear)
        static readonly Color Gold = new Color(1f, 0.78f, 0.15f);
        static readonly Color HeroRim = new Color(0.3f, 0.9f, 1.2f);
        static readonly Color VampRim = new Color(1.2f, 0.3f, 0.95f);
        static readonly Color BossRim = new Color(0.9f, 0.35f, 1.4f);

        /// <summary>Visual-only "chunky" upscale (Brawl-Stars-like readability from the fixed camera). Collision is unchanged.</summary>
        public const float ChunkyScale = 1.45f;

        public static float HeightOf(string role) => ChunkyScale * BaseHeightOf(role);

        static float BaseHeightOf(string role)
        {
            switch (role)
            {
                case Boss: return 2.2f;
                case RaverTank: return 1.6f;
                case RaverGlow: return 1.5f;
                case Player: case Partner: return 1.6f;
                default: return 1.55f;
            }
        }

        // ------------------------------------------------------------------ build
        public static CharacterModel Build(CharacterLibrary lib, string role, bool elite)
        {
            // the tank is a humanoid bouncer (thrower body, widened) so it can wear clothes + a cloak like every vampire
            var prefab = lib != null ? lib.Get(role == RaverTank ? RaverThrower : role) : null;
            if (prefab == null) return null;
            var root = new GameObject("Visual");
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            var model = Object.Instantiate(prefab, pivot);
            model.name = role;
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null) { animator.runtimeAnimatorController = null; animator.enabled = false; }
            var anim = model.GetComponentInChildren<Animation>(true);
            if (anim != null) { anim.playAutomatically = false; anim.animatePhysics = false; anim.cullingType = AnimationCullingType.BasedOnRenderers; }

            var cm = new CharacterModel { Root = root, Pivot = pivot, Anim = anim, Role = role, Elite = elite };
            if (IsVampire(role)) VampireClothing.Cover(model.transform);   // long sleeves + trousers
            ApplyMaterials(model, role, elite);
            Normalise(model.transform, cm, HeightOf(role));
            if (role == RaverTank)
            {
                var ls = model.transform.localScale; var lp = model.transform.localPosition;
                model.transform.localScale = new Vector3(ls.x * 1.4f, ls.y, ls.z * 1.4f);
                model.transform.localPosition = new Vector3(lp.x * 1.4f, lp.y, lp.z * 1.4f);
            }
            AddAccessories(model.transform, cm, role, elite);
            cm.Renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < cm.Renderers.Length; i++)
            {
                cm.Renderers[i].shadowCastingMode = ShadowCastingMode.On;
                cm.Renderers[i].receiveShadows = true;
                if (cm.Renderers[i] is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
            }
            return cm;
        }

        /// <summary>Scales the model to the target height and stands it on y = 0, centred on x/z (measured in bind pose).</summary>
        static void Normalise(Transform model, CharacterModel cm, float targetHeight)
        {
            var rs = model.GetComponentsInChildren<Renderer>(true);
            bool any = false; Bounds b = default;
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;   // bounds valid before the first frame
                var rb = rs[i].bounds;
                if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
            }
            float h = any ? Mathf.Max(0.01f, b.size.y) : 1.8f;
            float k = targetHeight / h;
            model.localScale = Vector3.one * k;
            if (any) model.localPosition = new Vector3(-b.center.x * k, -b.min.y * k, -b.center.z * k);
            cm.Height = targetHeight;
        }

        // ------------------------------------------------------------------ materials
        static void ApplyMaterials(GameObject model, string role, bool elite)
        {
            bool hero = role == Player || role == Partner;
            var style = ToonStyle.Default;
            style.Rim = role == Boss ? BossRim : hero ? HeroRim : VampRim;
            style.RimStrength = hero ? 0.6f : 0.7f;
            style.Outline = hero ? new Color(0.02f, 0.04f, 0.12f) : new Color(0.1f, 0.0f, 0.13f);
            style.OutlineWidth = role == Boss ? 3.2f : 2.4f;
            if (elite)
            {
                style.Outline = Gold; style.OutlineWidth = 3.0f; style.Rim = new Color(1.5f, 1.1f, 0.35f); style.RimStrength = 0.95f;
            }
            var rs = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                var src = rs[i].sharedMaterials;
                var dst = new Material[src.Length];
                for (int m = 0; m < src.Length; m++)
                {
                    string n = CleanName(src[m] != null ? src[m].name : "");
                    var look = Resolve(role, n, src[m]);
                    if (elite && !look.Emissive) look.Color = Color.Lerp(look.Color * 1.22f, Color.white, 0.12f);
                    var st = style;
                    st.Emission = look.Emission;
                    st.Map = look.Map ? MainTexture(src[m]) : null;
                    if (look.Emissive) { st.OutlineWidth = 0f; }
                    look.Color.a = 1f;
                    dst[m] = ToonMaterials.Get(look.Color, st, look.Emissive ? ToonKind.Emissive : ToonKind.Char);
                }
                rs[i].sharedMaterials = dst;
            }
        }

        static string CleanName(string n)
        {
            int p = n.IndexOf(" (Instance)");
            if (p >= 0) n = n.Substring(0, p);
            return n.Trim();
        }

        static Texture MainTexture(Material m)
        {
            if (m == null) return null;
            if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null) return m.GetTexture("baseColorTexture");
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return m.GetTexture("_BaseMap");
            return m.mainTexture;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
        static Look L(Color c) => new Look { Color = c };
        static Look E(Color c, Color emission) => new Look { Color = c, Emission = emission, Emissive = true };

        static Look Resolve(string role, string m, Material src)
        {
            // common
            switch (m)
            {
                case "Eyebrows": return L(role == Boss || role == Partner || role == Player ? C(0.08f, 0.06f, 0.06f) : C(0.12f, 0.06f, 0.18f));
            }
            bool hero = role == Player || role == Partner;
            if (m == VampireClothing.SleeveName) return L(SleeveColor(role));
            if (m == VampireClothing.LegName) return L(TrouserColor(role));
            switch (role)
            {
                case Player:
                    switch (m)
                    {
                        case "Suit": return L(C(0.1f, 0.09f, 0.15f));
                        case "Black": return L(C(0.04f, 0.04f, 0.07f));
                        case "White": return L(C(0.96f, 0.96f, 1f));
                        case "Tie": return L(C(1f, 0.1f, 0.55f));
                        case "Skin": return L(HeroSkin);
                        case "Hair": return L(C(0.1f, 0.07f, 0.1f));
                        case "Eye": return L(C(0.02f, 0.02f, 0.03f));
                    }
                    break;
                case Partner:
                    switch (m)
                    {
                        case "Swat": return L(C(0.1f, 0.5f, 0.95f));
                        case "Swat_Black": return L(C(0.07f, 0.09f, 0.16f));
                        case "Skin": return L(C(0.9f, 0.66f, 0.5f));
                        case "Visor": return E(C(0.1f, 0.95f, 1f), new Color(0.2f, 2.2f, 2.6f));
                    }
                    break;
                case Raver:
                    switch (m)
                    {
                        case "Purple": return L(C(0.62f, 0.2f, 1f));
                        case "LightBlue": return L(C(0.2f, 0.17f, 0.45f));
                        case "White": return L(C(0.95f, 0.95f, 1f));
                        case "Skin": return L(VampSkin);
                        case "Hair": return L(C(0.14f, 0.05f, 0.24f));
                        case "Eye": return E(C(1f, 0.1f, 0.1f), EyeRed);
                    }
                    break;
                case RaverGlow:
                    switch (m)
                    {
                        case "Black": return L(C(0.08f, 0.08f, 0.13f));
                        case "LightBlue": return L(C(0.08f, 0.3f, 0.35f));
                        case "White": return L(C(0.25f, 1f, 0.45f));
                        case "Red": return L(C(0.4f, 1f, 0.5f));
                        case "Red_Dark": return L(C(0.12f, 0.75f, 0.3f));
                        case "Earrings": return L(Gold);
                        case "Skin": return L(VampSkin);
                        case "Eye": return E(C(1f, 0.1f, 0.1f), EyeRed);
                    }
                    break;
                case RaverThrower:
                    switch (m)
                    {
                        case "Green": return L(C(1f, 0.48f, 0.06f));
                        case "LightGreen": return L(C(1f, 0.72f, 0.2f));
                        case "Brown": return L(C(0.5f, 0.26f, 0.1f));
                        case "Brown2": return L(C(0.32f, 0.17f, 0.08f));
                        case "Gold": return L(C(1f, 0.85f, 0.25f));
                        case "Black": return L(C(0.07f, 0.06f, 0.08f));
                        case "Grey": return L(C(0.35f, 0.33f, 0.4f));
                        case "Skin": return L(VampSkin);
                        case "Hair": return L(C(0.25f, 0.1f, 0.05f));
                        case "Eye": return E(C(1f, 0.1f, 0.1f), EyeRed);
                    }
                    break;
                case RaverTank:        // big red bouncer (thrower body), neon red jacket
                    switch (m)
                    {
                        case "Green": return L(C(1f, 0.22f, 0.28f));
                        case "LightGreen": return L(C(1f, 0.45f, 0.45f));
                        case "Brown": return L(C(0.18f, 0.05f, 0.08f));
                        case "Brown2": return L(C(0.12f, 0.04f, 0.06f));
                        case "Gold": return L(Gold);
                        case "Black": return L(C(0.07f, 0.06f, 0.08f));
                        case "Grey": return L(C(0.35f, 0.33f, 0.4f));
                        case "Skin": return L(VampSkin);
                        case "Hair": return L(C(0.3f, 0.05f, 0.08f));
                        case "Eye": return E(C(1f, 0.1f, 0.1f), EyeRed);
                    }
                    break;
                case Boss:
                    switch (m)
                    {
                        case "Shirt": return L(C(0.3f, 0.07f, 0.5f));
                        case "Pants": return L(C(0.15f, 0.05f, 0.27f));
                        case "Eyes": return E(C(1f, 0.1f, 0.1f), EyeRed);
                        case "Skin": return L(C(0.84f, 0.78f, 0.95f));
                        case "Hair": return L(C(0.93f, 0.93f, 1f));
                        case "Details": return L(Gold);
                        case "TieTexture": return L(C(1f, 0.12f, 0.7f));
                    }
                    break;
            }
            // unknown material of a known role: generic skin/eye handling, else keep the original colour
            if (m == "Skin") return L(hero ? HeroSkin : VampSkin);
            if (m == "Eye") return hero ? L(C(0.02f, 0.02f, 0.03f)) : E(C(1f, 0.1f, 0.1f), EyeRed);
            Color c = new Color(0.6f, 0.6f, 0.65f);
            if (src != null)
            {
                if (src.HasProperty("baseColorFactor")) c = src.GetColor("baseColorFactor");
                else if (src.HasProperty("_BaseColor")) c = src.GetColor("_BaseColor");
            }
            return L(c);
        }

        /// <summary>Sleeves / torso cover: the top colour of the role (kept colourful).</summary>
        static Color SleeveColor(string role)
        {
            switch (role)
            {
                case RaverGlow: return C(0.14f, 0.62f, 0.3f);
                case RaverThrower: return C(1f, 0.48f, 0.06f);
                case RaverTank: return C(1f, 0.22f, 0.28f);
                case Boss: return C(0.3f, 0.07f, 0.5f);
                default: return C(0.5f, 0.16f, 0.85f);
            }
        }

        /// <summary>Trouser legs: the dark trouser colour of the role.</summary>
        static Color TrouserColor(string role)
        {
            switch (role)
            {
                case RaverGlow: return C(0.08f, 0.3f, 0.35f);
                case RaverThrower: return C(0.32f, 0.17f, 0.08f);
                case RaverTank: return C(0.18f, 0.05f, 0.08f);
                case Boss: return C(0.15f, 0.05f, 0.27f);
                default: return C(0.2f, 0.17f, 0.45f);
            }
        }

        /// <summary>Neon colour of the cloak lining per role (purple raver, green glowstick, orange thrower, red tank, magenta boss).</summary>
        static Color LiningColor(string role)
        {
            switch (role)
            {
                case RaverGlow: return C(0.25f, 1f, 0.45f);
                case RaverThrower: return C(1f, 0.48f, 0.06f);
                case RaverTank: return C(1f, 0.15f, 0.2f);
                case Boss: return C(0.8f, 0.15f, 1f);
                default: return C(0.62f, 0.2f, 1f);
            }
        }

        // ------------------------------------------------------------------ accessories
        static Mesh _cube, _cylinder, _sphere;

        static Mesh PrimMesh(PrimitiveType t)
        {
            ref Mesh slot = ref (t == PrimitiveType.Cube ? ref _cube : ref (t == PrimitiveType.Cylinder ? ref _cylinder : ref _sphere));
            if (slot != null) return slot;
            var g = GameObject.CreatePrimitive(t);
            slot = g.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(g); else Object.DestroyImmediate(g);
            return slot;
        }

        /// <summary>Creates a primitive part with a world-space pose and parents it to a bone (keeping the pose).</summary>
        static Transform Part(PrimitiveType t, string name, Transform bone, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = PrimMesh(t);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.transform.SetParent(bone, true);
            return go.transform;
        }

        static Transform Bone(Transform root, string name)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name || all[i].name.StartsWith(name + "_")) return all[i];
            return null;
        }

        static void AddAccessories(Transform model, CharacterModel cm, string role, bool elite)
        {
            float H = cm.Height;
            var head = Bone(model, "Head");
            var headEnd = Bone(model, "Head_end");
            float L = head != null && headEnd != null ? Vector3.Distance(head.position, headEnd.position) : H * 0.18f;
            Vector3 headC = head != null ? (headEnd != null ? Vector3.Lerp(head.position, headEnd.position, 0.5f) : head.position + Vector3.up * L * 0.5f) : Vector3.up * H * 0.9f;
            Vector3 fwd = Vector3.forward, right = Vector3.right, up = Vector3.up;
            var dark = ToonMaterials.Get(new Color(0.02f, 0.02f, 0.04f), new ToonStyle { Rim = new Color(0.5f, 1f, 1.4f), RimStrength = 1.1f, Outline = Color.black, OutlineWidth = 1.5f, Emission = Color.black, Bands = -1f });

            if (head != null && (role == Player || role == RaverTank))
            {
                var lens = role == RaverTank ? ToonMaterials.Get(new Color(0.03f, 0.0f, 0.02f), new ToonStyle { Rim = new Color(1.6f, 0.2f, 0.3f), RimStrength = 1.2f, Outline = Color.black, OutlineWidth = 1.5f, Emission = new Color(0.4f, 0f, 0.05f), Bands = -1f }) : dark;
                Vector3 eye = headC + up * L * 0.07f + fwd * L * 0.33f;
                Part(PrimitiveType.Cube, "LensL", head, eye - right * L * 0.2f, Quaternion.identity, new Vector3(0.3f, 0.19f, 0.07f) * L, lens);
                Part(PrimitiveType.Cube, "LensR", head, eye + right * L * 0.2f, Quaternion.identity, new Vector3(0.3f, 0.19f, 0.07f) * L, lens);
                Part(PrimitiveType.Cube, "Bridge", head, eye + up * L * 0.04f, Quaternion.identity, new Vector3(0.5f, 0.05f, 0.06f) * L, lens);
            }

            switch (role)
            {
                case Player:
                case Partner:
                    AddGun(model, cm, role == Partner);
                    break;
                case RaverGlow:
                    AddGlowstick(Bone(model, "Wrist.L"), H, new Color(0.3f, 1f, 0.35f), new Color(0.4f, 3f, 0.6f));
                    AddGlowstick(Bone(model, "Wrist.R"), H, new Color(1f, 0.25f, 0.9f), new Color(3f, 0.4f, 2.6f));
                    break;
                case RaverThrower:
                    AddBottle(Bone(model, "Wrist.R"), H);
                    break;
                case Boss:
                    if (head != null) AddHeadphones(head, headC, L);
                    break;
            }
            if (IsVampire(role)) AddNeonCloak(model, cm, role, H, elite);
        }

        /// <summary>Centre of the hand in bind pose (between the wrist and the middle finger root).</summary>
        static Vector3 HandCentre(Transform wrist)
        {
            if (wrist == null) return Vector3.zero;
            string side = wrist.name.EndsWith(".L") ? ".L" : ".R";
            var finger = Bone(wrist, "Middle1" + side) ?? Bone(wrist, "MiddleHand" + side);
            return finger != null ? Vector3.Lerp(wrist.position, finger.position, 0.55f) : wrist.position;
        }

        static void AddGlowstick(Transform wrist, float H, Color col, Color emission)
        {
            if (wrist == null) return;
            var mat = ToonMaterials.Get(col, new ToonStyle { Rim = Color.white, RimStrength = 0.5f, Outline = Color.black, OutlineWidth = 0f, Emission = emission, Bands = -1f }, ToonKind.Emissive);
            float len = H * 0.2f, r = H * 0.013f;
            // stick through the fist, pointing forward and a little up
            var rot = Quaternion.FromToRotation(Vector3.up, (Vector3.forward + Vector3.up * 0.45f).normalized);
            Part(PrimitiveType.Cylinder, "Glowstick", wrist, HandCentre(wrist) + rot * Vector3.up * len * 0.15f, rot, new Vector3(r * 2f, len * 0.5f, r * 2f), mat);
        }

        static void AddBottle(Transform wrist, float H)
        {
            if (wrist == null) return;
            var glass = ToonMaterials.Get(new Color(0.15f, 0.75f, 0.3f), new ToonStyle { Rim = new Color(0.6f, 2f, 0.8f), RimStrength = 1f, Outline = new Color(0.02f, 0.1f, 0.03f), OutlineWidth = 1.4f, Emission = new Color(0.05f, 0.45f, 0.15f), Bands = -1f }, ToonKind.Emissive);
            var cap = ToonMaterials.Get(new Color(0.9f, 0.9f, 0.3f), ToonKind.Prop);
            float s = H / 1.55f;
            Vector3 p = HandCentre(wrist);
            var rot = Quaternion.FromToRotation(Vector3.up, (Vector3.forward + Vector3.up * 0.9f).normalized);
            Vector3 ax = rot * Vector3.up;
            Part(PrimitiveType.Cylinder, "BottleBody", wrist, p + ax * 0.0f * s, rot, new Vector3(0.085f, 0.09f, 0.085f) * s, glass);
            Part(PrimitiveType.Cylinder, "BottleNeck", wrist, p + ax * 0.12f * s, rot, new Vector3(0.04f, 0.07f, 0.04f) * s, glass);
            Part(PrimitiveType.Cylinder, "BottleCap", wrist, p + ax * 0.195f * s, rot, new Vector3(0.045f, 0.012f, 0.045f) * s, cap);
        }

        static void AddGun(Transform model, CharacterModel cm, bool rifle)
        {
            var wrist = Bone(model, "Wrist.R");
            if (wrist == null) return;
            float s = cm.Height / 1.6f;
            var body = ToonMaterials.Get(new Color(0.06f, 0.06f, 0.09f), new ToonStyle { Rim = HeroRim, RimStrength = 0.8f, Outline = Color.black, OutlineWidth = 1.5f, Emission = Color.black, Bands = -1f }, ToonKind.Prop);
            var glow = ToonMaterials.Get(new Color(0.1f, 0.9f, 1f), new ToonStyle { Rim = Color.white, RimStrength = 0.4f, Outline = Color.black, OutlineWidth = 0f, Emission = new Color(0.2f, 2.5f, 3f), Bands = -1f }, ToonKind.Emissive);
            float len = rifle ? 0.36f : 0.22f;
            Vector3 p = HandCentre(wrist) + Vector3.forward * (len * 0.3f) * s;
            Part(PrimitiveType.Cube, "Gun", wrist, p, Quaternion.identity, new Vector3(0.05f, 0.075f, len) * s, body);
            Part(PrimitiveType.Cube, "GunGlow", wrist, p + Vector3.up * 0.04f * s, Quaternion.identity, new Vector3(0.02f, 0.015f, len * 0.7f) * s, glow);
        }

        static void AddHeadphones(Transform head, Vector3 c, float L)
        {
            var mat = ToonMaterials.Get(new Color(0.08f, 0.04f, 0.12f), new ToonStyle { Rim = new Color(1.4f, 0.3f, 1.4f), RimStrength = 1f, Outline = Color.black, OutlineWidth = 1.8f, Emission = Color.black, Bands = -1f }, ToonKind.Prop);
            var glow = ToonMaterials.Get(new Color(1f, 0.2f, 0.8f), new ToonStyle { Rim = Color.white, RimStrength = 0.3f, Outline = Color.black, OutlineWidth = 0f, Emission = new Color(3f, 0.3f, 2.2f), Bands = -1f }, ToonKind.Emissive);
            var side = Quaternion.Euler(0f, 0f, 90f);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(PrimitiveType.Cylinder, "CupMat", head, c + Vector3.right * s * L * 0.38f, side, new Vector3(0.42f, 0.1f, 0.42f) * L, mat);
                Part(PrimitiveType.Cylinder, "CupGlow", head, c + Vector3.right * s * L * 0.46f, side, new Vector3(0.26f, 0.03f, 0.26f) * L, glow);
            }
            // band: arc of small boxes over the top of the head
            const int seg = 9;
            for (int i = 0; i < seg; i++)
            {
                float a = Mathf.Lerp(-80f, 80f, i / (seg - 1f)) * Mathf.Deg2Rad;
                Vector3 pos = c + new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * L * 0.43f;
                Part(PrimitiveType.Cube, "Band", head, pos, Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg), new Vector3(0.14f, 0.07f, 0.1f) * L, mat);
            }
        }

        /// <summary>Cloak + collar (shared mesh): near-black outside, lining in the role's neon colour, gold outline for elites.</summary>
        static void AddNeonCloak(Transform model, CharacterModel cm, string role, float H, bool elite)
        {
            Color lc = LiningColor(role);
            var outer = ToonMaterials.Get(C(0.05f, 0.03f, 0.09f), new ToonStyle { Rim = lc * 1.5f, RimStrength = 1f, Outline = elite ? Gold : new Color(0.05f, 0f, 0.08f), OutlineWidth = elite ? 3f : 2.6f, Emission = Color.black, Bands = -1f }, ToonKind.Char);
            var lining = ToonMaterials.Get(lc, new ToonStyle { Rim = lc * 1.5f, RimStrength = 0.8f, Outline = Color.black, OutlineWidth = 0f, Emission = lc * 0.25f, Bands = -1f }, ToonKind.Char);
            float capeLen = role == RaverGlow ? 0.34f : role == RaverTank ? 0.55f : role == Boss ? 0.52f : 0.5f;
            float capeW = role == RaverTank ? 0.36f : role == Boss ? 0.34f : role == RaverGlow ? 0.26f : 0.32f;
            VampireClothing.AddCloak(model, cm, H, capeLen, capeW, outer, lining);
        }

        // ------------------------------------------------------------------ hit materials
        /// <summary>Grey stone material set (boss statue). Allocates once per call; use rarely.</summary>
        public static void MakeStone(Renderer[] rs)
        {
            var mat = ToonMaterials.Get(new Color(0.55f, 0.55f, 0.6f), new ToonStyle { Rim = new Color(0.8f, 0.8f, 0.9f), RimStrength = 0.4f, Outline = new Color(0.1f, 0.1f, 0.12f), OutlineWidth = 2.4f, Emission = Color.black, Bands = -1f });
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                var arr = new Material[rs[i].sharedMaterials.Length];
                for (int k = 0; k < arr.Length; k++) arr[k] = mat;
                rs[i].sharedMaterials = arr;
            }
        }
    }
}
