using System;
using System.IO;
using UnityEngine;

namespace AfterHour.ML
{
    /// <summary>
    /// A trained network, run with plain C#: input normalisation, hidden layers with the swish activation, one head for the
    /// continuous actions and one for the button. Same maths as the ML-Agents model it was exported from
    /// (tools/ml/export_policy.py; PolicyNetTests compares both). Why not the Inference Engine: it fails in the browser build,
    /// and for a network this small plain loops are faster and need no extra package in the game.
    /// </summary>
    public sealed class PolicyNet
    {
        const int Magic = 0x31544E41;   // "ANT1"
        const float NormClip = 5f;
        public const float ActionClip = 3f;   // ML-Agents: inputs clipped to +-5, outputs to +-3 and divided by 3

        public readonly int Inputs, Continuous, Buttons;
        readonly float[] _mean, _invStd;
        readonly float[][] _w, _b;      // hidden layers, then continuous head, then button head (row major: out x in)
        readonly float[][] _x;          // activations per layer (scratch; one net is used by one thread)
        readonly int _hidden;

        public PolicyNet(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            if (r.ReadInt32() != Magic) throw new InvalidDataException("not a policy file (tools/ml/export_policy.py)");
            Inputs = r.ReadInt32(); int width = r.ReadInt32(); _hidden = r.ReadInt32(); Continuous = r.ReadInt32(); Buttons = r.ReadInt32();
            _mean = Floats(r, Inputs); _invStd = Floats(r, Inputs);
            _w = new float[_hidden + 2][]; _b = new float[_hidden + 2][]; _x = new float[_hidden + 1][];
            _x[0] = new float[Inputs];
            for (int l = 0; l < _hidden + 2; l++)
            {
                int nIn = l == 0 ? Inputs : width, nOut = l < _hidden ? width : l == _hidden ? Continuous : Buttons;
                _w[l] = Floats(r, nIn * nOut); _b[l] = Floats(r, nOut);
                if (l < _hidden) _x[l + 1] = new float[nOut];
            }
        }

        /// <summary>
        /// Loads Resources/ML/&lt;behaviour name&gt;.bytes, or null when the role has no trained network. A file of that name in
        /// <paramref name="folder"/> goes first (evaluating a training checkpoint without a new build).
        /// </summary>
        public static PolicyNet Load(AgentRole role, string folder = null)
        {
            return Load(MLContract.BehaviorName(role), MLContract.ObservationSize(role), folder);
        }

        /// <summary>Same for a network that is not an ML-Agents role: file name without ending and its number of inputs.</summary>
        public static PolicyNet Load(string name, int inputs, string folder = null)
        {
            string file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, name + ".bytes");
            byte[] data = file != null && File.Exists(file) ? File.ReadAllBytes(file) : Resources.Load<TextAsset>("ML/" + name)?.bytes;
            if (data == null) return null;
            var net = new PolicyNet(data);
            if (net.Inputs == inputs) return net;
            Debug.LogError($"[AfterHour] The network {name} expects {net.Inputs} inputs, the game has {inputs}: retrain or re-export it.");
            return null;
        }

        static float[] Floats(BinaryReader r, int n) { var v = new float[n]; for (int i = 0; i < n; i++) v[i] = r.ReadSingle(); return v; }

        /// <summary>
        /// Best action for one observation: continuous values in -1..1 and the best button. Button 1 can be ruled out
        /// (<paramref name="mayPress"/> false), like the action mask in training.
        /// </summary>
        public void Decide(float[] obs, float[] continuous, out int button, bool mayPress = true)
        {
            var x = _x[0];
            for (int i = 0; i < Inputs; i++) x[i] = Mathf.Clamp((obs[i] - _mean[i]) * _invStd[i], -NormClip, NormClip);
            for (int l = 0; l < _hidden; l++)
            {
                Layer(_w[l], _b[l], _x[l], _x[l + 1]);
                var h = _x[l + 1];
                for (int i = 0; i < h.Length; i++) h[i] = h[i] / (1f + Mathf.Exp(-h[i]));   // swish
            }
            var last = _x[_hidden];
            for (int o = 0; o < Continuous; o++)
                continuous[o] = Mathf.Clamp(Dot(_w[_hidden], o * last.Length, last) + _b[_hidden][o], -ActionClip, ActionClip) / ActionClip;
            button = 0; float best = float.NegativeInfinity;
            for (int o = 0; o < Buttons; o++)
            {
                if (o > 0 && !mayPress) break;
                float v = Dot(_w[_hidden + 1], o * last.Length, last) + _b[_hidden + 1][o];
                if (v > best) { best = v; button = o; }
            }
        }

        static void Layer(float[] w, float[] b, float[] x, float[] y)
        {
            for (int o = 0; o < y.Length; o++) y[o] = Dot(w, o * x.Length, x) + b[o];
        }

        static float Dot(float[] w, int at, float[] x)
        {
            float a = 0f, b = 0f, c = 0f, d = 0f; int i = 0, n = x.Length;
            for (; i + 3 < n; i += 4) { a += w[at + i] * x[i]; b += w[at + i + 1] * x[i + 1]; c += w[at + i + 2] * x[i + 2]; d += w[at + i + 3] * x[i + 3]; }
            for (; i < n; i++) a += w[at + i] * x[i];
            return a + b + c + d;
        }
    }
}
