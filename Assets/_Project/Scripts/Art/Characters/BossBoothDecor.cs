using AfterHour.Boss;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// The decorative Bvici behind the DJ booth: visible while <c>BossDirector.Decor</c> is Dj / Leaving / Stone, dancing and
    /// clapping to the beat; grey stone after the final defeat; hidden while the boss fights or sleeps in his coffin.
    /// Read-only listener of the boss director; rebuilds the model after the stone state ends (materials were swapped).
    /// </summary>
    public sealed class BossBoothDecor : MonoBehaviour
    {
        Arena _arena; CharacterLibrary _lib; CharacterEventHub _hub;
        BossDirector _dir;
        CharacterModel _model; CharacterAnimator _anim;
        bool _stone;

        public void Attach(Arena arena, CharacterLibrary lib, CharacterEventHub hub)
        {
            _arena = arena; _lib = lib; _hub = hub;
            transform.position = arena.ToWorld(arena.Config.Boss.home, 0f);
        }

        void Update()
        {
            if (_arena == null) return;
            if (_dir == null) { _dir = _arena.Get<BossDirector>(); if (_dir == null) return; }
            var d = _dir.Decor;
            bool show = d == BossDecor.Dj || d == BossDecor.Leaving || d == BossDecor.Stone;
            bool stone = d == BossDecor.Stone;
            if (!show) { if (_model != null) Clear(); return; }
            if (_model != null && _stone && !stone) Clear();          // new run: fresh coloured model
            if (_model == null) Build();
            if (_model == null) return;
            if (stone && !_stone) { _stone = true; _anim.SetStone(true); }
        }

        void Build()
        {
            _model = CharacterModels.Build(_lib, CharacterModels.Boss, false);
            if (_model == null) return;
            _model.Root.transform.SetParent(transform, false);
            _anim = _model.Root.AddComponent<CharacterAnimator>();
            _anim.Setup(_model, null, _arena, _hub, CharacterAnimator.Kind.Decor);
            _stone = false;
        }

        void Clear()
        {
            if (_model != null) Destroy(_model.Root);
            _model = null; _anim = null; _stone = false;
        }
    }
}
