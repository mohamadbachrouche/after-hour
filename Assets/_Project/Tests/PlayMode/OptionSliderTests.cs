using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// The segmented OptionSlider: dragging the knob to a stop commits that index to the owner and the knob snaps
    /// onto the stop; clicking jumps; the same control stays usable with 10 options (compact mode).
    /// </summary>
    public class OptionSliderTests
    {
        GameObject _go;

        [TearDown] public void TearDown() { if (_go != null) Object.Destroy(_go); }

        OptionSlider Make(string[] labels, ref int value, System.Action<int> onSet, out int[] holder)
        {
            _go = new GameObject("Canvas", typeof(Canvas));
            _go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            holder = new[] { value };
            var h = holder;
            return UiKit.OptionSlider(_go.transform, "S", 600, 60, labels, () => h[0], i => { h[0] = i; onSet?.Invoke(i); });
        }

        static void Settle(OptionSlider s) { for (int i = 0; i < 200; i++) s.Step(0.016f); }

        [Test]
        public void DragToStopCommitsAndSnaps()
        {
            int v = 0, calls = 0, got = -1;
            var s = Make(new[] { "Warehouse", "Deep", "Industrial" }, ref v, i => { calls++; got = i; }, out var val);
            Assert.AreEqual(0, s.Index);
            Assert.AreEqual(s.StopX(0), s.KnobX, 0.01f);
            s.PointerDown(s.StopX(0));
            s.PointerDrag(s.StopX(2) - 14f);             // not exactly on the stop
            for (int i = 0; i < 10; i++) s.Step(0.016f);
            Assert.AreEqual(0, calls, "nothing is committed while dragging");
            Assert.Greater(s.KnobX, s.StopX(0));
            s.PointerUp(s.StopX(2) - 14f);
            Settle(s);
            Assert.AreEqual(1, calls); Assert.AreEqual(2, got); Assert.AreEqual(2, val[0]);
            Assert.AreEqual(s.StopX(2), s.KnobX, 0.01f, "knob snapped to the stop");
        }

        [Test]
        public void ClickJumpsAndMiddleStopWorks()
        {
            int v = 0, got = -1;
            var s = Make(new[] { "A", "B", "C" }, ref v, i => got = i, out _);
            s.PointerDown(s.StopX(1) + 5f); s.PointerUp(s.StopX(1) + 5f);
            Settle(s);
            Assert.AreEqual(1, got); Assert.AreEqual(s.StopX(1), s.KnobX, 0.01f);
        }

        [Test]
        public void RealPointerEventsDragTheKnob()
        {
            int v = 0, got = -1;
            var s = Make(new[] { "English", "Deutsch" }, ref v, i => got = i, out _);
            var rt = (RectTransform)s.transform;
            Vector2 Screen(float x) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(new Vector3(x, 0, 0)));
            var ev = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = Screen(s.StopX(0)) };
            s.OnPointerDown(ev);
            ev.position = Screen(s.StopX(1) - 8f); s.OnDrag(ev);
            s.OnPointerUp(ev);
            Settle(s);
            Assert.AreEqual(1, got); Assert.AreEqual(s.StopX(1), s.KnobX, 0.05f);
        }

        [Test]
        public void KeyboardStepsAndLabelsUpdate()
        {
            int v = 0, got = -1;
            var s = Make(new[] { "A", "B", "C" }, ref v, i => got = i, out _);
            s.Select(s.Index + 1); Assert.AreEqual(1, got);
            s.SetOptions(new[] { "X", "Y", "Z" });          // relabel without losing the value
            Assert.AreEqual(1, s.Index);
            s.SetOptions(new[] { "X", "Y" });               // fewer stops: index clamps
            Assert.AreEqual(2, s.Count);
        }

        [Test]
        public void TenOptionsFallBackToCompactAndStillSnap()
        {
            var names = new string[10]; for (int i = 0; i < 10; i++) names[i] = "Language " + i;
            int v = 0, got = -1;
            var s = Make(names, ref v, i => got = i, out _);
            Assert.IsTrue(s.Compact);
            s.PointerDown(s.StopX(0)); s.PointerDrag(s.StopX(7)); s.PointerUp(s.StopX(7) + 3f);
            Settle(s);
            Assert.AreEqual(7, got); Assert.AreEqual(s.StopX(7), s.KnobX, 0.01f);
        }
    }
}
