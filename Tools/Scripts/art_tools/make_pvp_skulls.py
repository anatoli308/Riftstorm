"""Erzeugt die zwei Totenkopf-Marker des PvP-HUD (Assets/Art/interface/pvp_skull*.png).

Aufruf: .venv\\Scripts\\python.exe Tools\\Scripts\\art_tools\\make_pvp_skulls.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

SIZE = 32
SCALE = 8
OUT_DIR = Path(__file__).resolve().parents[3] / "Assets" / "Art" / "interface"


def draw_skull(bone, shade, outline):
    """Zeichnet den Schaedel in SCALE-facher Groesse und verkleinert ihn geglaettet."""
    big = SIZE * SCALE
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)

    def box(x0, y0, x1, y1):
        return [x0 * SCALE, y0 * SCALE, x1 * SCALE, y1 * SCALE]

    line = SCALE * 2
    draw.ellipse(box(4, 2, 28, 23), fill=bone, outline=outline, width=line)
    draw.rounded_rectangle(box(9, 17, 23, 29), radius=2 * SCALE, fill=bone, outline=outline, width=line)
    draw.rectangle(box(10, 16, 22, 22), fill=bone)
    draw.ellipse(box(7, 9, 15, 18), fill=outline)
    draw.ellipse(box(17, 9, 25, 18), fill=outline)
    draw.polygon([(16 * SCALE, 17 * SCALE), (14 * SCALE, 21 * SCALE), (18 * SCALE, 21 * SCALE)], fill=outline)
    for x in (13, 16, 19):
        draw.line([(x * SCALE, 23 * SCALE), (x * SCALE, 28 * SCALE)], fill=outline, width=SCALE)
    draw.arc(box(6, 4, 26, 21), start=200, end=300, fill=shade, width=SCALE)
    return image.resize((SIZE, SIZE), Image.LANCZOS)


def with_glow(skull, color):
    """Legt einen weichen Schein in der gegebenen Farbe hinter den Schaedel."""
    alpha = skull.getchannel("A").filter(ImageFilter.GaussianBlur(2.2)).point(lambda value: min(255, value * 2))
    glow = Image.new("RGBA", skull.size, color + (0,))
    glow.putalpha(alpha)
    return Image.alpha_composite(glow, skull)


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    normal = draw_skull((232, 226, 208, 255), (255, 255, 255, 255), (24, 20, 18, 255))
    normal.save(OUT_DIR / "pvp_skull.png")
    hardcore = draw_skull((226, 44, 36, 255), (255, 150, 130, 255), (40, 0, 0, 255))
    with_glow(hardcore, (255, 32, 32)).save(OUT_DIR / "pvp_skull_hardcore.png")
    print("written", OUT_DIR / "pvp_skull.png", OUT_DIR / "pvp_skull_hardcore.png")


if __name__ == "__main__":
    main()
