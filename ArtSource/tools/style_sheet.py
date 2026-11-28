"""
Composes the style frames into one comparison sheet for the art-direction decision.

  python ArtSource/tools/style_sheet.py
"""
import os
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DIR = os.path.join(ROOT, "ArtSource", "out", "StyleFrames")
STYLES = [("A", "Factory Fresh", "clean, saturated, toy-like"),
          ("B", "Scrapyard Grit", "weathered, rusty, mechanical"),
          ("C", "Neon League", "dark metal, glowing team colours")]

W, H, PAD, HEAD = 640, 360, 14, 64
sheet = Image.new("RGB", (PAD + 3 * (W + PAD), HEAD + 2 * (H + PAD) + 20), (22, 23, 27))
d = ImageDraw.Draw(sheet)
for i, (key, name, line) in enumerate(STYLES):
    x = PAD + i * (W + PAD)
    d.text((x, 14), f"{key}  {name}", fill=(240, 180, 40))
    d.text((x, 34), line, fill=(190, 192, 198))
    for j, shot in enumerate(("arena", "hero")):
        img = Image.open(os.path.join(DIR, f"style_{key}_{shot}.png")).convert("RGB").resize((W, H))
        sheet.paste(img, (x, HEAD + j * (H + PAD)))
d.text((PAD, sheet.height - 22), "Top row: gameplay camera. Bottom row: close-up. Same models, materials and lighting differ.", fill=(150, 152, 158))
out = os.path.join(DIR, "style_frames_sheet.png")
sheet.save(out)
print(out)
