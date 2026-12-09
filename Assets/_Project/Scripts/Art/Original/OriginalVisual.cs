using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Base of every entity visual of the Original presentation: a "Visual" object under the simulated entity whose
    /// PImages / PGraphics are positioned every presentation frame from the entity's interpolated position (canvas px =
    /// sim px, Phaser depth rules). Ticked by <see cref="OriginalCharacters"/> (not by Unity), bound/unbound so the
    /// factory can pool it. Presentation only: reads the entity, never changes it.
    /// </summary>
    public abstract class OriginalVisual : MonoBehaviour
    {
        public SimEntity E { get; private set; }
        public OriginalCharacters Ch { get; private set; }
        public OriginalFx Fx { get; private set; }
        public Arena A { get; private set; }
        /// <summary>Interpolated entity position in canvas px (y down) and its height lift in px.</summary>
        protected Vector2 Pos; protected float Lift;
        /// <summary>True once the entity is gone but the visual keeps animating (<see cref="Finished"/> ends it).</summary>
        public bool Orphan;
        protected bool Finished;
        public bool IsFinished => Finished;
        /// <summary>Pool key (visuals of one key are interchangeable).</summary>
        public string PoolKey;
        protected float BornAt;

        public void Setup(OriginalCharacters ch, SimEntity e)
        {
            Ch = ch; Fx = ch.Fx; A = ch.Stage.Arena; PoolKey = e.VisualKey;
            Rebind(e);
        }

        /// <summary>(Re)attaches the visual to an entity (new or pooled).</summary>
        public void Rebind(SimEntity e)
        {
            E = e; Orphan = false; Finished = false; BornAt = Fx.Now;
            gameObject.SetActive(true);
            UpdatePos();
            OnBind();
        }

        protected abstract void OnBind();
        protected virtual void OnUnbind() { }
        public abstract void Tick(float dt);
        /// <summary>The entity is about to be destroyed. Return true to keep animating (orphan).</summary>
        public virtual bool OnEntityRemoved() => false;

        public void Unbind() { OnUnbind(); E = null; }

        protected void UpdatePos()
        {
            if (E == null) return;
            Pos = A.ToSim(E.transform.position);
            Lift = E.VisualHeight / Mathf.Max(0.0001f, A.WorldScale);
        }

        protected PImage Image(string key, float ox = 0.5f, float oy = 0.5f, PBlend blend = PBlend.Normal, string name = null)
        {
            var im = PImage.Create(transform, A, key, 0, 0, ox, oy, 0, name);
            im.Blend = blend; return im;
        }

        /// <summary>Phaser yoyo triangle: 0..1..0 with the given half period.</summary>
        public static float Tri(float t, float half)
        {
            float k = (t / half) % 2f; return k > 1f ? 2f - k : k;
        }

        protected static float SpriteScale(SimEntity e, float baseScale) => baseScale <= 0f ? 1f : e.VisualScale / baseScale;
    }
}
