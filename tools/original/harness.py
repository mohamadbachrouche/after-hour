"""Shared helpers for the original-game tools: serve Phaser locally, seed Math.random, optional fake clock, Cascadia font.

Why the Phaser route: the HTML loads Phaser from cdnjs; we answer that request from tools/original/vendor/phaser.min.js
so runs are offline and version-exact. No HTTP server is started; the page is loaded via file://.
Why --font cascadia: the original author's Windows machine renders `ui-monospace, "Cascadia Mono", Consolas, monospace`
as Cascadia Mono, but headless Chromium on macOS/Linux falls back to another monospace. We inject @font-face rules that
make `ui-monospace`, `Cascadia Mono` and `monospace` resolve to the bundled TTFs (Regular + Bold), so text metrics match.
"""
import base64
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HTML = ROOT / "reference" / "After_Hour.html"
PHASER = Path(__file__).resolve().parent / "vendor" / "phaser.min.js"
FONT_DIR = ROOT / "Assets" / "_Project" / "Art" / "Original" / "Fonts"
OUT = ROOT / "Assets" / "_Project" / "Art" / "Original"

SEED_JS = """
(() => {
  let a = %d >>> 0;
  Math.random = function () {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
})();
"""


def seed_script(seed):
    return SEED_JS % int(seed)


def font_css():
    """@font-face override mapping the original font stack to the bundled Cascadia Mono."""
    reg = base64.b64encode((FONT_DIR / "CascadiaMono-Regular.ttf").read_bytes()).decode()
    bold = base64.b64encode((FONT_DIR / "CascadiaMono-Bold.ttf").read_bytes()).decode()
    css = ""
    for fam in ("ui-monospace", "Cascadia Mono", "monospace", "Consolas"):
        for w, b in ((400, reg), (700, bold)):
            css += '@font-face{font-family:"%s";font-weight:%d;src:url(data:font/ttf;base64,%s) format("truetype");}\n' % (fam, w, b)
    return css


def install_font(page):
    """Adds the override CSS once the document exists (also re-adds on navigation)."""
    css = font_css()
    page.add_init_script("""
      (() => { const css = %r; const add = () => { const s = document.createElement('style'); s.id = 'cascadia-override'; s.textContent = css; (document.head || document.documentElement).appendChild(s); };
        if (document.head) add(); else document.addEventListener('DOMContentLoaded', add); })();
    """ % css)


def route_phaser(page):
    data = PHASER.read_bytes()
    page.route("**/phaser.min.js", lambda r: r.fulfill(body=data, content_type="application/javascript"))
    # block everything else that is remote (none expected)
    page.route("**/*", lambda r: r.continue_() if r.request.url.startswith(("file:", "data:", "blob:")) else (r.abort() if "phaser.min.js" not in r.request.url else r.fallback()))


def open_game(page, seed, font=None, wait_ready=True):
    page.add_init_script(seed_script(seed))
    if font:
        install_font(page)
    route_phaser(page)
    page.goto("file://" + str(HTML))
    if wait_ready:
        wait_club(page)


def wait_club(page, timeout_ms=15000, fake_clock=True):
    """Wait until window.CLUB exists and create() finished (state === 'ready').
    With a fake clock, page-side polling (rAF/timers) is frozen, so poll from Python and advance the clock in steps."""
    import time
    t0 = time.time()
    while time.time() - t0 < timeout_ms / 1000:
        if page.evaluate("!!(window.CLUB && window.CLUB.state === 'ready')"):
            return
        if fake_clock:
            page.clock.run_for(100)
        time.sleep(0.05)
    raise TimeoutError("CLUB never became ready")
