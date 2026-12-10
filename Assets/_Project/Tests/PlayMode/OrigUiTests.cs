using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// The HTML-style controls: the range slider (volume rows) snaps to steps of 5 and commits the value to its owner,
    /// the checkbox toggles, number formatting follows the original's fmtVal, and the cqw root scales the 1920x1080
    /// design space onto the game rect (replaces the old segmented-slider tests).
    /// </summary>
    public class OrigUiTests
    {
        GameObject _go;
        [TearDown] public void TearDown() { if (_go != null) Object.Destroy(_go); }

        Transform Canvas()
        {
            _go = new GameObject("Canvas", typeof(Canvas));
            _go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return _go.transform;
        }

        [Test]
        public void RangeSnapsToStepsAndNotifies()
        {
            int got = -1, calls = 0;
            var r = OK.Range(Canvas(), 26f, 100, v => { got = v; calls++; });
            Assert.AreEqual(100, r.Value);
            r.SetValue(37, true);
            Assert.AreEqual(35, r.Value); Assert.AreEqual(35, got); Assert.AreEqual(1, calls);
            r.SetValue(36, true);                     // snaps to the same step: no second notification
            Assert.AreEqual(1, calls);
            r.SetValue(500, false);
            Assert.AreEqual(100, r.Value); Assert.AreEqual(1, calls, "silent set does not notify");
        }

        [Test]
        public void CheckboxToggles()
        {
            bool v = true;
            var c = OK.Check(Canvas(), "x", v, b => v = b);
            c.Set(false, true);
            Assert.IsFalse(v); Assert.IsFalse(c.Value);
        }

        [Test]
        public void ValueFormatMatchesTheOriginal()
        {
            Assert.AreEqual("+1 %", OrigFmt.Val("crit", 1f));
            Assert.AreEqual("+10", OrigFmt.Val("maxHp", 10f));
            Assert.AreEqual("−1", OrigFmt.Val("meleeDmg", -1.04f));
            Assert.AreEqual("2.5", OrigFmt.Num(2.5f));
            Assert.IsTrue(OrigFmt.Good("dashCdPct", -25f));
            Assert.IsFalse(OrigFmt.Good("armor", -1f));
        }

        [Test]
        public void HoverRelayReportsEnterExitAndHide()
        {
            var b = OK.Button(Canvas(), "x", null, true);
            var log = new System.Collections.Generic.List<bool>();
            b.gameObject.AddComponent<HoverRelay>().Changed = on => log.Add(on);
            var relay = b.GetComponent<HoverRelay>();
            relay.OnPointerEnter(null); relay.OnPointerExit(null);
            CollectionAssert.AreEqual(new[] { true, false }, log);
            relay.OnPointerEnter(null); b.gameObject.SetActive(false);   // hidden while hovered: the hint must go away
            CollectionAssert.AreEqual(new[] { true, false, true, false }, log);
            relay.OnPointerExit(null);                                    // no duplicate exit
            Assert.AreEqual(4, log.Count);
        }

        [Test]
        public void CqwRootScalesTheDesignSpace()
        {
            var t = Canvas();
            var go = new GameObject("Game", typeof(RectTransform)); go.transform.SetParent(t, false);
            var root = go.AddComponent<CqwRoot>(); root.Canvas = t.GetComponent<Canvas>();
            root.Apply();
            var rt = (RectTransform)go.transform;
            Assert.AreEqual(Cqw.DesignWidth, rt.sizeDelta.x, 0.01f);
            Assert.AreEqual(root.GameRect.width / Cqw.DesignWidth, rt.localScale.x, 0.001f);
            Assert.AreEqual(19.2f, Cqw.U(1f), 0.001f);
        }
    }
}
