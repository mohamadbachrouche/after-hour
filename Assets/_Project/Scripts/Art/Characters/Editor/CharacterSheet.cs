using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AfterHour.Art.Editor
{
    /// <summary>
    /// Dev tool: renders every character role (normal row + elite row) in a chosen animation pose from the game camera angle
    /// into a PNG, so look and accessories can be checked without running the game.
    /// Batch: <c>-executeMethod AfterHour.Art.Editor.CharacterSheet.Render -sheetOut file.png [-sheetClip Run] [-sheetTime 0.3] [-sheetYaw 180]</c>
    /// (needs a graphics device: run without -nographics).
    /// </summary>
    public static class CharacterSheet
    {
        static string Arg(string name, string def)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        [MenuItem("Tools/AfterHour/Render Character Sheet")]
        public static void Render()
        {
            string outPath = Arg("-sheetOut", "Logs/character_sheet.png");
            string clip = Arg("-sheetClip", "Idle");
            float time = float.Parse(Arg("-sheetTime", "0.3"), System.Globalization.CultureInfo.InvariantCulture);
            float yaw = float.Parse(Arg("-sheetYaw", "180"), System.Globalization.CultureInfo.InvariantCulture);
            float pitch = float.Parse(Arg("-sheetPitch", "35"), System.Globalization.CultureInfo.InvariantCulture);
            var lib = CharacterLibrary.Load();
            if (lib == null) { Debug.LogError("CharacterLibrary missing"); return; }

            var root = new GameObject("SheetRoot");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform);
            floor.transform.position = new Vector3(0, -0.05f, 0); floor.transform.localScale = new Vector3(30, 0.1f, 12);
            floor.GetComponent<Renderer>().sharedMaterial = ArtMaterials.Get(new Color(0.12f, 0.1f, 0.16f));

            var lg = new GameObject("Light");
            lg.transform.SetParent(root.transform);
            var light = lg.AddComponent<Light>();
            light.type = LightType.Directional; light.shadows = LightShadows.Soft; light.intensity = 1.1f;
            light.color = new Color(1f, 0.92f, 1f);
            lg.transform.rotation = Quaternion.Euler(50f, 25f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.3f, 0.5f);

            string[] roles = CharacterModels.AllRoles;
            float step = 2.1f;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < roles.Length; i++)
                {
                    bool elite = row == 1;
                    if (elite && roles[i] == CharacterModels.Boss) continue;
                    var cm = CharacterModels.Build(lib, roles[i], elite);
                    if (cm == null) { Debug.LogError("build failed " + roles[i]); continue; }
                    cm.Root.transform.SetParent(root.transform);
                    cm.Root.transform.position = new Vector3((i - (roles.Length - 1) * 0.5f) * step, 0f, row == 0 ? 0f : -3.2f);
                    cm.Root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    float s = roles[i] == CharacterModels.RaverTank ? 1.35f : roles[i] == CharacterModels.RaverGlow ? 0.9f : 1f;
                    cm.Pivot.localScale = Vector3.one * s;
                    if (cm.Anim != null)
                        foreach (AnimationState st in cm.Anim)
                            if (st.name.EndsWith("|" + clip) || st.name.EndsWith("|Man_" + clip) || st.name == clip)
                            {
                                st.clip.SampleAnimation(cm.Anim.gameObject, Mathf.Min(time, st.length));
                                break;
                            }
                }

            var cg = new GameObject("Cam");
            cg.transform.SetParent(root.transform);
            var cam = cg.AddComponent<Camera>();
            cam.fieldOfView = 30f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.02f, 0.05f);
            var centre = new Vector3(0f, 0.8f, -1.6f);
            cg.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            cg.transform.position = centre - cg.transform.forward * float.Parse(Arg("-sheetDist", "21"), System.Globalization.CultureInfo.InvariantCulture);
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 100f;

            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Debug.Log("[AfterHour] character sheet written: " + Path.GetFullPath(outPath));
            UnityEngine.Object.DestroyImmediate(root);
            rt.Release();
        }
    }
}
