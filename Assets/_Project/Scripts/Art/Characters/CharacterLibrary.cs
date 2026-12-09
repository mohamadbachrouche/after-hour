using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// ScriptableObject (Resources/CharacterLibrary) that references the imported character models by role key
    /// ("player", "partner", "raver", "raver_glow", "raver_thrower", "raver_tank", "boss"). Built by the editor menu
    /// Tools/AfterHour/Build Character Library so runtime code needs no AssetDatabase and builds include the models.
    /// </summary>
    public sealed class CharacterLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string Key;
            /// <summary>Imported GLB root (has the legacy Animation component with all clips).</summary>
            public GameObject Model;
        }

        public List<Entry> Entries = new List<Entry>();

        public GameObject Get(string key)
        {
            for (int i = 0; i < Entries.Count; i++) if (Entries[i].Key == key) return Entries[i].Model;
            return null;
        }

        static CharacterLibrary _cached;
        public static CharacterLibrary Load()
        {
            if (_cached == null) _cached = Resources.Load<CharacterLibrary>("CharacterLibrary");
            return _cached;
        }
    }
}
