using System;
using System.IO;
using UnityEngine;

namespace AfterHour.ML
{
    /// <summary>
    /// Writes "what the network saw, what the scripted brain would do" samples for imitation (tools/ml/clone.py): one
    /// binary file per arena and role, each sample = observations, continuous and discrete teacher actions as float32.
    /// The teacher is asked in every decision, also while a trained model is driving, so the network can learn from the
    /// situations it gets itself into (DAgger). Why not ML-Agents demonstrations: its behaviour cloning ignores that the
    /// trainer divides continuous outputs by 3, so cloned agents moved at a third of the speed.
    /// </summary>
    public sealed class TeacherLog : IDisposable
    {
        readonly BinaryWriter _w;

        public TeacherLog(string dir, AgentRole role, int seed)
        {
            Directory.CreateDirectory(dir);
            var name = $"{MLContract.BehaviorName(role)}_{seed}_{DateTime.Now:HHmmssfff}.bin";
            _w = new BinaryWriter(new BufferedStream(new FileStream(Path.Combine(dir, name), FileMode.CreateNew), 1 << 20));
            Application.quitting += Dispose;
        }

        public void Write(float[] obs, int obsCount, float[] cont, int contCount, int[] disc, int discCount)
        {
            for (int i = 0; i < obsCount; i++) _w.Write(obs[i]);
            for (int i = 0; i < contCount; i++) _w.Write(cont[i]);
            for (int i = 0; i < discCount; i++) _w.Write((float)disc[i]);
        }

        public void Dispose() { Application.quitting -= Dispose; _w.Dispose(); }
    }
}
