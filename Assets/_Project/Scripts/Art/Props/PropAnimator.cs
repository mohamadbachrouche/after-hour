using AfterHour.Boss;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Props
{
    /// <summary>
    /// Drives the small-object visuals every frame (spin, bob, orientation along travel, glow pulse) from
    /// read-only entity data. No allocations: it only sets transforms and a light. The visual dies with the
    /// entity, so pooling is not needed beyond the shared meshes and materials.
    /// </summary>
    public sealed class PropAnimator : MonoBehaviour
    {
        public enum Mode { Coin, Tracer, Wave, Disc, Bottle, Shard, Chest }

        public Mode Kind;
        public SimEntity Entity;
        public Transform Pivot;       // main moving part
        public Transform Spin;        // secondary spin part (disc)
        public Transform Aux;         // chest "!" / shard glint
        public Transform Aux2;        // chest glow ring
        public Light GlowLight;
        public float BaseY, Phase, Amp = 1f;

        DiscProjectile _disc;
        Vector3 _last;
        Vector3 _dir = Vector3.forward;
        float _age;

        void Start()
        {
            _disc = Entity as DiscProjectile;
            _last = transform.position;
            Phase = Mathf.Abs(transform.position.x * 1.7f + transform.position.z * 2.3f) % 6.28f;
            if (Entity != null && Entity.Velocity.sqrMagnitude > 0.01f) _dir = WorldDir();
        }

        Vector3 WorldDir()
        {
            var d = new Vector3(Entity.Velocity.x, 0f, -Entity.Velocity.y);
            return d.sqrMagnitude > 1e-4f ? d.normalized : _dir;
        }

        void UpdateDir()
        {
            var p = transform.position;
            var d = p - _last; d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) _dir = d.normalized;
            else if (Entity != null && Entity.Velocity.sqrMagnitude > 0.01f) _dir = WorldDir();
            _last = p;
        }

        void LateUpdate()
        {
            _age += Time.deltaTime;
            float t = _age + Phase;
            switch (Kind)
            {
                case Mode.Coin:
                    Pivot.localRotation = Quaternion.Euler(0f, t * 200f, 0f);
                    Pivot.localPosition = new Vector3(0f, BaseY + Mathf.Sin(t * 3.2f) * 0.07f, 0f);
                    break;
                case Mode.Tracer:
                    UpdateDir();
                    Pivot.rotation = Quaternion.LookRotation(_dir, Vector3.up);
                    break;
                case Mode.Wave:
                    {
                        UpdateDir();
                        Pivot.rotation = Quaternion.LookRotation(_dir, Vector3.up);
                        float pulse = 1f + 0.06f * Mathf.Sin(_age * 30f);
                        Pivot.localScale = new Vector3(Amp * pulse, 1f, Amp * pulse);
                        break;
                    }
                case Mode.Disc:
                    Spin.localRotation = Quaternion.Euler(0f, _disc != null ? _disc.SpinDegrees : _age * 900f, 0f);
                    break;
                case Mode.Bottle:
                    {
                        UpdateDir();
                        var look = Quaternion.LookRotation(_dir, Vector3.up);
                        Pivot.rotation = look * Quaternion.Euler(_age * 540f, 0f, 0f);
                        break;
                    }
                case Mode.Shard:
                    {
                        float g = Mathf.Max(0f, Mathf.Sin(t * 2.6f));
                        float s = 0.05f + 0.22f * g * g * g;
                        Aux.localScale = new Vector3(s, s, s);
                        Aux.localRotation = Quaternion.Euler(0f, t * 90f, 45f);
                        break;
                    }
                case Mode.Chest:
                    {
                        float b = Mathf.Sin(t * 2.4f);
                        Aux.localPosition = new Vector3(0f, 1.6f + b * 0.12f, 0f);
                        Aux.localRotation = Quaternion.Euler(0f, t * 60f, 0f);
                        float p = 0.5f + 0.5f * Mathf.Sin(t * 3f);
                        float rs = 1.9f + p * 0.35f;
                        Aux2.localScale = new Vector3(rs, 0.02f, rs);
                        Pivot.localPosition = new Vector3(0f, 0.62f + Mathf.Max(0f, Mathf.Sin(t * 2f)) * 0.05f, 0f);
                        if (GlowLight != null) GlowLight.intensity = 1.2f + p * 1.6f;
                        break;
                    }
            }
        }
    }
}
