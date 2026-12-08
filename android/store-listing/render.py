#!/usr/bin/env python3
"""스토어 스크린샷 틀 렌더. 사용법은 README.md 참고."""
import html, os, subprocess, sys, tempfile
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
CHROME = os.environ.get("CHROME", "/usr/bin/google-chrome")

def shot(html_path, out, w, h):
    subprocess.run([CHROME, "--headless", "--no-sandbox", "--hide-scrollbars",
                    "--force-device-scale-factor=1", f"--window-size={w},{h}",
                    f"--screenshot={out}", "file://" + html_path],
                   check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    im = Image.open(out).convert("RGB")  # 알파 제거
    if w == h: im = im.convert("RGBA")  # 아이콘은 32비트
    if im.size != (w, h):
        im = im.crop((0, 0, w, h))
    im.save(out, "PNG", optimize=True)

def render_frame(img, caption, out):
    tpl = open(os.path.join(HERE, "frame", "template.html"), encoding="utf-8").read()
    page = tpl.replace("__CAPTION__", html.escape(caption)).replace("__IMG__", "file://" + os.path.abspath(img))
    with tempfile.NamedTemporaryFile("w", suffix=".html", dir=os.path.join(HERE, "frame"), delete=False, encoding="utf-8") as f:
        f.write(page); tmp = f.name
    try:
        shot(tmp, out, 1080, 1920)
    finally:
        os.remove(tmp)

def main():
    if len(sys.argv) >= 2 and sys.argv[1] == "single" and len(sys.argv) == 5:
        render_frame(sys.argv[2], sys.argv[4], sys.argv[3]); return
    if len(sys.argv) == 3 and sys.argv[1] == "list":
        n = 0
        for line in open(sys.argv[2], encoding="utf-8"):
            line = line.rstrip("\n")
            if not line.strip() or line.startswith("#"): continue
            src, cap = line.split("\t", 1)
            n += 1
            name = os.path.splitext(os.path.basename(src))[0]
            out = os.path.join(HERE, "screenshots", f"{n:02d}-{name}.png")
            render_frame(src, cap, out); print(out)
        return
    if len(sys.argv) == 2 and sys.argv[1] == "graphics":
        shot(os.path.join(HERE, "feature.html"), os.path.join(HERE, "feature-graphic-1024x500.png"), 1024, 500)
        shot(os.path.join(HERE, "icon.html"), os.path.join(HERE, "icon-512.png"), 512, 512)
        return
    print(__doc__); sys.exit(1)

main()
