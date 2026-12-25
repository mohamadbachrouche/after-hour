using System.IO;
using NUnit.Framework;
using UnityEngine;
using AfterHour.ML;

namespace AfterHour.Tests
{
    /// <summary>
    /// PolicyNet (our own network runner used by the game) gives the same answers as the ML-Agents .onnx model it was
    /// exported from. The expected values are written by tools/ml/export_policy.py together with the weights.
    /// </summary>
    public class PolicyNetTests
    {
        [System.Serializable] sealed class Case { public float[] obs, continuous; public bool mayPress; public int button; }
        [System.Serializable] sealed class Cases { public Case[] cases; }

        [TestCase(AgentRole.Vampire)]
        [TestCase(AgentRole.Partner)]
        public void SameAnswersAsTheTrainedModel(AgentRole role)
        {
            var net = PolicyNet.Load(role);
            Assert.IsNotNull(net, "the game has a trained " + role);
            Assert.AreEqual(MLContract.ObservationSize(role), net.Inputs);
            Assert.AreEqual(MLContract.ContinuousSize(role), net.Continuous);
            var data = JsonUtility.FromJson<Cases>(File.ReadAllText($"Assets/_Project/Tests/EditMode/Data/PolicyNet_{MLContract.BehaviorName(role)}.json"));
            Assert.Greater(data.cases.Length, 10);
            var c = new float[net.Continuous];
            foreach (var t in data.cases)
            {
                net.Decide(t.obs, c, out int button, t.mayPress);
                Assert.AreEqual(t.button, button);
                for (int i = 0; i < c.Length; i++) Assert.AreEqual(t.continuous[i], c[i], 2e-3f);
            }
        }
    }
}
