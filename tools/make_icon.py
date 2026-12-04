"""Generates Assets/curfew.ico (multi-size). Run: py -3 tools/make_icon.py"""
import math
import os
from PIL import Image, ImageDraw

BG = (30, 30, 28, 255)
TRACK = (62, 61, 57, 255)
ACCENT = (255, 122, 61, 255)
HAND = (237, 235, 230, 255)


def render(size: int) -> Image.Image:
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    pad = round(S * 0.04)
    d.rounded_rectangle((pad, pad, S - pad, S - pad), radius=round(S * 0.22), fill=BG)

    c = S / 2
    R = S * 0.27
    w = S * 0.09
    box = (c - R, c - R, c + R, c + R)
    d.ellipse(box, outline=TRACK, width=round(w))
    d.arc(box, start=-90, end=180, fill=ACCENT, width=round(w))

    # round caps for the accent arc
    def cap(angle_deg):
        a = math.radians(angle_deg)
        r_mid = R - w / 2
        x, y = c + r_mid * math.cos(a), c + r_mid * math.sin(a)
        d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=ACCENT)

    cap(-90)
    cap(180)

    # clock hand pointing at 12
    hw = S * 0.075
    top = c - R * 0.58
    d.rounded_rectangle((c - hw / 2, top, c + hw / 2, c + hw / 2), radius=hw / 2, fill=HAND)
    return img.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(here, "..", "Assets", "curfew.ico")
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    big = render(256)
    big.save(out, format="ICO", sizes=[(s, s) for s in sizes],
             append_images=[render(s) for s in sizes[:-1]])
    render(512).save(os.path.join(here, "..", "Assets", "curfew.png"))
    print("wrote", os.path.normpath(out))
