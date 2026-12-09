using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// Shared vampire dressing for both club styles. (1) <see cref="Cover"/>: the imported humanoids model bare arms,
    /// legs and chest with the same "Skin" material as face and hands, so recolouring alone cannot give them long
    /// sleeves and trousers. Cover splits the Skin submesh by the dominant bone of each triangle (head/neck/hands stay
    /// skin, torso/shoulder/arm triangles become submesh "VampSleeve", hip/leg/foot triangles "VampLegs") and the role
    /// palette then colours those two slots as clothing. The split mesh is built once per source mesh and cached, so
    /// spawning (and the model pool prewarm) costs nothing extra. (2) <see cref="AddCloak"/>: one procedural scalloped
    /// cape plus a flared collar, shared by Bunker (black / blood red) and Neon (dark / role neon lining).
    /// Presentation only.
    /// </summary>
    public static class VampireClothing
    {
        /// <summary>Material names given to the two new slots; the per-style palette resolves them to cloth colours.</summary>
        public const string SleeveName = "VampSleeve", LegName = "VampLegs";

        enum Cat { Skin, Top, Legs }

        static readonly Dictionary<Mesh, Mesh> SplitCache = new Dictionary<Mesh, Mesh>();   // source -> split copy (null = nothing to split)
        static Material _sleeveMat, _legMat;
        static bool _warned;

        static string CleanName(string n)
        {
            int p = n.IndexOf(" (Instance)");
            if (p >= 0) n = n.Substring(0, p);
            return n.Trim();
        }

        static readonly string[] SkinBones = { "Head", "Neck", "Wrist", "Index", "Middle", "Ring", "Pinky", "Thumb", "Palm", "Fingers" };
        static readonly string[] LegBones = { "UpperLeg", "LowerLeg", "Leg", "Foot", "PT", "Toe", "PoleTarget" };

        static Cat CategoryOfBone(string n)
        {
            if (string.IsNullOrEmpty(n)) return Cat.Top;
            for (int i = 0; i < SkinBones.Length; i++) if (n.StartsWith(SkinBones[i])) return Cat.Skin;
            for (int i = 0; i < LegBones.Length; i++) if (n.StartsWith(LegBones[i])) return Cat.Legs;
            return Cat.Top;   // Chest, Torso, Abdomen, Hips, Shoulder, UpperArm, LowerArm, Arm, Body, Root ...
        }

        /// <summary>
        /// Splits the Skin submesh of every skinned renderer under <paramref name="model"/> into skin / sleeve / trouser
        /// parts. Call before the toon materials are applied (it finds Skin by the imported material name).
        /// </summary>
        public static void Cover(Transform model)
        {
            var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int r = 0; r < smrs.Length; r++)
            {
                var smr = smrs[r];
                var mats = smr.sharedMaterials;
                var src = smr.sharedMesh;
                if (src == null) continue;
                int skinIdx = -1;
                for (int m = 0; m < mats.Length; m++)
                    if (mats[m] != null && CleanName(mats[m].name) == "Skin") { skinIdx = m; break; }
                if (skinIdx < 0) continue;
                if (!src.isReadable)
                {
                    if (!_warned) { _warned = true; Debug.LogWarning("[AfterHour] VampireClothing: mesh '" + src.name + "' is not readable, vampires keep bare limbs."); }
                    continue;
                }
                if (!SplitCache.TryGetValue(src, out var split)) { split = Split(src, smr, skinIdx); SplitCache[src] = split; }
                if (split == null) continue;
                if (_sleeveMat == null) { _sleeveMat = new Material(mats[skinIdx]) { name = SleeveName }; _legMat = new Material(mats[skinIdx]) { name = LegName }; }
                var nm = new Material[mats.Length + 2];
                for (int m = 0; m < mats.Length; m++) nm[m] = mats[m];
                nm[mats.Length] = _sleeveMat; nm[mats.Length + 1] = _legMat;
                smr.sharedMesh = split;
                smr.sharedMaterials = nm;
            }
        }

        static Mesh Split(Mesh src, SkinnedMeshRenderer smr, int skinIdx)
        {
            var bones = smr.bones;
            var bw = src.boneWeights;
            if (bones == null || bones.Length == 0 || bw == null || bw.Length != src.vertexCount) return null;
            var cat = new Cat[bones.Length];
            for (int i = 0; i < bones.Length; i++) cat[i] = CategoryOfBone(bones[i] != null ? bones[i].name : null);
            var vc = new Cat[bw.Length];
            for (int v = 0; v < bw.Length; v++)
            {
                float s = 0, t = 0, l = 0;
                Acc(cat, bw[v].boneIndex0, bw[v].weight0, ref s, ref t, ref l);
                Acc(cat, bw[v].boneIndex1, bw[v].weight1, ref s, ref t, ref l);
                Acc(cat, bw[v].boneIndex2, bw[v].weight2, ref s, ref t, ref l);
                Acc(cat, bw[v].boneIndex3, bw[v].weight3, ref s, ref t, ref l);
                vc[v] = s >= t && s >= l ? Cat.Skin : (t >= l ? Cat.Top : Cat.Legs);
            }
            var tris = src.GetTriangles(skinIdx);
            var keep = new List<int>(); var top = new List<int>(); var leg = new List<int>();
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ns = 0, nt = 0, nl = 0;
                Count(vc[a], ref ns, ref nt, ref nl); Count(vc[b], ref ns, ref nt, ref nl); Count(vc[c], ref ns, ref nt, ref nl);
                var dst = ns >= 2 ? keep : (nt >= nl ? top : leg);
                dst.Add(a); dst.Add(b); dst.Add(c);
            }
            if (top.Count == 0 && leg.Count == 0) return null;
            var copy = Object.Instantiate(src);
            copy.name = src.name + "_Clothed";
            int n = src.subMeshCount;
            copy.subMeshCount = n + 2;
            copy.SetTriangles(keep, skinIdx, false);
            copy.SetTriangles(top, n, false);
            copy.SetTriangles(leg, n + 1, false);
            copy.bounds = src.bounds;
            return copy;
        }

        static void Acc(Cat[] cat, int idx, float w, ref float s, ref float t, ref float l)
        {
            if (w <= 0f || idx < 0 || idx >= cat.Length) return;
            switch (cat[idx]) { case Cat.Skin: s += w; break; case Cat.Top: t += w; break; default: l += w; break; }
        }

        static void Count(Cat c, ref int s, ref int t, ref int l)
        {
            switch (c) { case Cat.Skin: s++; break; case Cat.Top: t++; break; default: l++; break; }
        }

        // ------------------------------------------------------------------ cloak
        static Mesh _cube, _capeMesh;

        static Transform FindBone(Transform root, string name)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name || all[i].name.StartsWith(name + "_")) return all[i];
            return null;
        }

        static Mesh CubeMesh()
        {
            if (_cube != null) return _cube;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = g.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(g); else Object.DestroyImmediate(g);
            return _cube;
        }

        static void CollarPanel(string name, Transform bone, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.transform.SetParent(bone, true);
        }

        /// <summary>
        /// Hangs the cape from the chest (behind the back; models face +z) and flares a collar behind the neck. Sizes are
        /// fractions of the character height <paramref name="H"/>. Sets <c>cm.Cape</c>. The pose is read in bind pose, so
        /// call it after height normalisation.
        /// </summary>
        public static void AddCloak(Transform model, CharacterModel cm, float H, float capeLen, float capeW, Material outer, Material lining, bool collar = true)
        {
            var chest = FindBone(model, "Chest") ?? FindBone(model, "Torso") ?? FindBone(model, "Spine") ?? FindBone(model, "Body");
            if (chest == null) return;
            var neck = FindBone(model, "Neck") ?? FindBone(model, "Head") ?? chest;
            Vector3 up = Vector3.up, right = Vector3.right;
            Vector3 top = chest.position + Vector3.back * H * 0.08f + up * H * 0.035f;
            var capeGo = new GameObject("Cape");
            capeGo.AddComponent<MeshFilter>().sharedMesh = CapeMesh();
            capeGo.AddComponent<MeshRenderer>().sharedMaterials = new[] { outer, lining };
            capeGo.transform.SetPositionAndRotation(top, Quaternion.Euler(14f, 0f, 0f));   // +x tilt: the hem flares out behind the legs
            capeGo.transform.localScale = new Vector3(capeW, capeLen, capeW) * H;
            capeGo.transform.SetParent(chest, true);
            cm.Cape = capeGo.transform;
            if (!collar || neck == null) return;
            Vector3 nb = neck.position + Vector3.back * H * 0.045f;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var rot = Quaternion.Euler(20f, sd * 28f, sd * -22f);
                Vector3 p = nb + right * sd * H * 0.055f + up * H * 0.03f;
                CollarPanel("Collar", neck, p, rot, new Vector3(0.08f, 0.09f, 0.012f) * H, outer);
                CollarPanel("CollarLining", neck, p + rot * Vector3.forward * 0.008f * H, rot, new Vector3(0.07f, 0.08f, 0.006f) * H, lining);
            }
        }

        /// <summary>
        /// Unit cape (hangs from the origin down to y = -1, bottom width 1): narrow at the shoulders, flaring and wrapping
        /// around the back (-z), with a pointed scalloped hem. Two submeshes: 0 = outside (faces -z), 1 = lining.
        /// Built once and shared by every vampire of both styles.
        /// </summary>
        public static Mesh CapeMesh()
        {
            if (_capeMesh != null) return _capeMesh;
            const int nx = 8, ny = 6;
            const float topW = 0.5f, bulge = 0.22f, flare = 0.18f, hem = 0.12f, liningGap = 0.01f;
            int row = nx + 1, n = row * (ny + 1);
            var v = new Vector3[n * 2];
            for (int j = 0; j <= ny; j++)
            {
                float t = j / (float)ny;
                float w = Mathf.Lerp(topW, 1f, Mathf.Sqrt(t));
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx * 2f - 1f;                       // -1..1 across
                    float y = -t;
                    if (j == ny && (i % 2) == 0) y -= hem;                   // points of the hem
                    float z = -bulge * (1f - u * u) * (0.45f + 0.55f * t) - flare * t * t;
                    v[j * row + i] = new Vector3(u * w * 0.5f, y, z);
                    v[n + j * row + i] = new Vector3(u * w * 0.5f, y, z + liningGap);
                }
            }
            var outerTris = new int[nx * ny * 6];
            var innerTris = new int[nx * ny * 6];
            int o = 0;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                    outerTris[o] = a; outerTris[o + 1] = b; outerTris[o + 2] = c;
                    outerTris[o + 3] = b; outerTris[o + 4] = d; outerTris[o + 5] = c;
                    innerTris[o] = n + a; innerTris[o + 1] = n + c; innerTris[o + 2] = n + b;
                    innerTris[o + 3] = n + b; innerTris[o + 4] = n + c; innerTris[o + 5] = n + d;
                    o += 6;
                }
            var m = new Mesh { name = "VampireCape", vertices = v, subMeshCount = 2 };
            m.SetTriangles(outerTris, 0);
            m.SetTriangles(innerTris, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            _capeMesh = m;
            return m;
        }
    }
}
