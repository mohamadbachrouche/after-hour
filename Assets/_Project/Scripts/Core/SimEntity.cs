using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>Roster categories; also the tick order (lower first).</summary>
    public enum EntityKind { Player = 0, Partner = 1, Vampire = 2, Boss = 3, Projectile = 4, Hazard = 5, Pickup = 6, Prop = 7 }
    public enum Team { Neutral, Heroes, Vampires }

    /// <summary>
    /// Base class of every simulated object (player, partner, vampire, boss, projectile, pickup).
    /// The simulation works in 2D "web pixels" (same numbers as the original Phaser game);
    /// the transform is only a view of <see cref="Position"/> on the XZ plane.
    /// Why: gameplay code never depends on art or physics, and the arena controls the update order.
    /// </summary>
    public abstract class SimEntity : MonoBehaviour
    {
        /// <summary>Category for the roster's tick order and queries.</summary>
        public abstract EntityKind Kind { get; }
        public virtual Team Team => Team.Neutral;

        public Arena Arena { get; private set; }
        public Vector2 Position;
        public Vector2 Velocity;
        public float Radius = 10f;
        public Vector2 Facing = Vector2.right;
        public bool Removed { get; private set; }
        /// <summary>Height above the floor for the visual (world units).</summary>
        public float VisualHeight;

        // ---- art contract: the Art layer builds a "Visual" child from these (model by key, or a
        // coloured primitive fallback). Gameplay never reads the visual back.
        /// <summary>Art key, e.g. "player", "vampire.raver", "boss", "bullet", "mark".</summary>
        public virtual string VisualKey => GetType().Name;
        public virtual Color VisualColor => Color.white;
        /// <summary>Visual scale relative to the art's default size.</summary>
        public virtual float VisualScale => 1f;

        Vector2 _prevPos;

        public virtual void Init(Arena arena, Vector2 pos)
        {
            Arena = arena; Position = pos; _prevPos = pos; Removed = false;
            SyncTransform(1f);
        }

        /// <summary>One fixed simulation step. Called by the arena in a fixed order.</summary>
        public abstract void SimTick(float dt);

        /// <summary>Marks the entity for removal at the end of the tick.</summary>
        public void Remove() { Removed = true; }

        internal void BeginTick() { _prevPos = Position; }

        /// <summary>Interpolated view update (called from Update). Never changes simulation state.</summary>
        public void SyncTransform(float alpha)
        {
            if (Arena == null) return;
            var p = Vector2.LerpUnclamped(_prevPos, Position, alpha);
            transform.position = Arena.ToWorld(p, VisualHeight);
        }

        public float DistanceTo(SimEntity other) => Vector2.Distance(Position, other.Position);
        public float DistanceTo(Vector2 p) => Vector2.Distance(Position, p);
    }
}
