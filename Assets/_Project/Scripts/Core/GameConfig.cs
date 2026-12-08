using System;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// All tunable numbers of the game, loaded from JSON files in Assets/_Project/Config/.
    /// Why JSON: one shared source for the game, the tests and (later) the ML training
    /// environment; tuning never needs a code change. Sections are filled in GameConfig.*.cs.
    /// </summary>
    [Serializable]
    public partial class GameConfig
    {
        public ArenaConfig Arena = new ArenaConfig();
    }

    /// <summary>Arena size, obstacles and exits in original web pixels.</summary>
    [Serializable]
    public class ArenaConfig
    {
        public float width = 1600, height = 1200;
        public ObstacleBox[] boxes = new ObstacleBox[0];
        public ObstacleCircle[] circles = new ObstacleCircle[0];
        public Vector2[] exits = new Vector2[0];
        public Vector2 playerSpawn = new Vector2(800, 600);

        public ArenaGeometry BuildGeometry()
        {
            var g = new ArenaGeometry(new Rect(0, 0, width, height));
            g.Boxes.AddRange(boxes); g.Circles.AddRange(circles);
            return g;
        }
    }
}
