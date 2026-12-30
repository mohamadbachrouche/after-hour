# Renders docs/REPORT.md to docs/REPORT.html and docs/REPORT.pdf (headless Chrome).
# Run: uv run --with markdown python tools/report/render_report.py
import markdown, os, pathlib, subprocess, sys
browsers = ("/Applications/Google Chrome.app/Contents/MacOS/Google Chrome", "/opt/pw-browsers/chromium")   # Mac, cloud container
chrome = next((c for c in browsers if pathlib.Path(c).exists()), None)
if chrome is None: sys.exit("No Chrome found, nothing written. Looked for: " + ", ".join(browsers))
no_sandbox = ["--no-sandbox"] if os.geteuid() == 0 else []   # Chrome refuses to start with its sandbox as root (cloud container only)
root = pathlib.Path(__file__).resolve().parents[2]
md = (root / "docs/REPORT.md").read_text(encoding="utf-8")
body = markdown.markdown(md, extensions=["tables", "fenced_code"])
css = """
@page { size: A4; margin: 14mm 13mm; }
body { font-family: -apple-system, Helvetica, Arial, sans-serif; font-size: 10.5pt; line-height: 1.45; color: #1d1b24; }
h1 { color: #4b2fa0; border-bottom: 3px solid #e6359b; padding-bottom: 4px; font-size: 22pt; }
h2 { color: #4b2fa0; margin-top: 22px; border-bottom: 1px solid #ddd; page-break-after: avoid; }
h3 { color: #a0287a; page-break-after: avoid; }
table { border-collapse: collapse; width: 100%; margin: 8px 0; font-size: 9.5pt; page-break-inside: auto; }
th, td { border: 1px solid #d8d2ea; padding: 4px 6px; vertical-align: top; }
th { background: #efe9ff; }
img { max-width: 100%; border-radius: 6px; margin: 4px 0; page-break-inside: avoid; }
td img { max-width: 100%; }
em { color: #555; }
code { background: #f3f0fa; padding: 1px 4px; border-radius: 3px; font-size: 9pt; }
pre { background: #f3f0fa; padding: 8px; border-radius: 6px; white-space: pre-wrap; }
hr { border: none; border-top: 1px solid #ddd; }
"""
html = f"<!doctype html><html><head><meta charset='utf-8'><title>After Hour – Report</title><style>{css}</style></head><body>{body}</body></html>"
out_html = root / "docs/REPORT.html"
out_html.write_text(html, encoding="utf-8")
pdf = root / "docs/REPORT.pdf"
subprocess.run([chrome, "--headless=new", "--disable-gpu", *no_sandbox, "--no-pdf-header-footer", f"--print-to-pdf={pdf}", out_html.as_uri()], check=True, capture_output=True)
print("wrote", pdf, pdf.stat().st_size // 1024, "KB")
