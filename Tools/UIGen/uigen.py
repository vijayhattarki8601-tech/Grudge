"""GRUDGE - builds the main screen's icons and ornaments as PNGs.

Writes into Assets/Resources/UI/Main/ (MainScreen.cs loads them with Resources.Load).
Most icons are drawn WHITE so the game can tint them; the coin and portrait keep their colours.
The Devanagari word बैर is shaped here (Pillow + libraqm) so Unity doesn't need Indic text shaping.

Needs: pip install cairosvg pillow   (Pillow built with libraqm for बैर)
Fonts: Assets/Resources/UI/Fonts/ holds the Latin subsets Unity uses; बैर needs the full
       Yatra One, pass it with --yatra (download from github.com/google/fonts, ofl/yatraone).

Run from the repo root:  python Tools/UIGen/uigen.py --yatra path/to/YatraOne-Regular.ttf
"""
import argparse
import io
import math
import os

import cairosvg
from PIL import Image, ImageDraw, ImageFont, features

OUT = os.path.join("Assets", "Resources", "UI", "Main")


def svg_png(name, svg, w, h):
    data = cairosvg.svg2png(bytestring=svg.encode("utf-8"), output_width=w, output_height=h)
    Image.open(io.BytesIO(data)).save(os.path.join(OUT, name + ".png"))


def stroke_icon(paths, sw=2):
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="#FFFFFF" '
            'stroke-width="%s" stroke-linecap="round" stroke-linejoin="round">%s</svg>' % (sw, paths))


ICONS = {
    # Gada (mace): head + handle
    "icon_gada": '<circle cx="16" cy="8" r="4"/><path d="M13 11L4 20"/>',
    # Gada with sparks, the big centre icon
    "icon_gada_big": '<circle cx="16" cy="8" r="4"/><path d="M13 11L4 20"/><path d="M16 2v2M22 8h-2M20.2 3.8l-1.4 1.4"/>',
    # Bow and arrow (stolen tricks)
    "icon_tricks": '<path d="M5 3c8 3 8 15 0 18"/><path d="M5 3v18"/><path d="M3 12h16l-3-3M19 12l-3 3"/>',
    # Scroll (dossier)
    "icon_dossier": '<path d="M6 4h11a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H8"/><path d="M6 4a2 2 0 0 0-2 2v2h4"/>'
                    '<path d="M8 20a2 2 0 0 1-2-2V6"/><path d="M10 9h6M10 13h6"/>',
    "icon_lock": '<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>',
    "icon_settings": '<circle cx="12" cy="12" r="3"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9l2.1 2.1'
                     'M17 17l2.1 2.1M4.9 19.1L7 17M17 7l2.1-2.1"/>',
    "icon_eye": '<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
    # Bag (inventory) and bar chart (fight stats), for the simple main screen
    "icon_bag": '<path d="M6 8h12l1 12H5z"/><path d="M9 8V6a3 3 0 0 1 6 0v2"/>',
    "icon_stats": '<path d="M4 20V10M10 20V4M16 20v-7M22 20H2"/>',
    "icon_close": '<path d="M6 6l12 12M18 6L6 18"/>',
    "icon_chevron": '<path d="M9 6l6 6-6 6"/>',
}


def build_icons():
    for name, paths in ICONS.items():
        sw = 1.6 if name == "icon_gada_big" else 2
        svg_png(name, stroke_icon(paths, sw), 128, 128)

    coin = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><circle cx="12" cy="12" r="10" fill="#E0B040"/>'
            '<circle cx="12" cy="12" r="6.5" fill="none" stroke="#8A6420" stroke-width="1.6"/>'
            '<path d="M12 8v8M9 10.5h6" stroke="#8A6420" stroke-width="1.6"/></svg>')
    svg_png("icon_coin", coin, 128, 128)

    # Arjuna portrait (blue-skinned archer with crown and bow), on transparent
    portrait = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="-30 -72 60 82">'
                '<rect x="-12" y="-36" width="24" height="30" rx="3" fill="#2EC4F0"/>'
                '<rect x="-10" y="-56" width="20" height="20" rx="3" fill="#7A4A30"/>'
                '<path d="M-11 -56 L-11 -64 L-5 -60 L0 -67 L5 -60 L11 -64 L11 -56 Z" fill="#E0B040"/>'
                '<rect x="-10" y="-6" width="8" height="14" fill="#E8F8FF"/>'
                '<rect x="2" y="-6" width="8" height="14" fill="#E8F8FF"/>'
                '<path d="M-20 -50 Q-30 -26 -20 -2" stroke="#8FE3FF" stroke-width="3" fill="none"/></svg>')
    svg_png("portrait_arjuna", portrait, 120, 164)


def build_mandala():
    parts = ['<g fill="none" stroke="#FFFFFF" stroke-width="1.5"><circle r="190"/><circle r="150"/><circle r="100"/><circle r="40"/>']
    for count, cy, rx, ry in [(16, -170, 14, 26), (12, -125, 12, 24), (8, -70, 12, 28)]:
        for i in range(count):
            parts.append('<ellipse cx="0" cy="%d" rx="%d" ry="%d" transform="rotate(%.2f 0 0)"/>' % (cy, rx, ry, 360.0 * i / count))
    parts.append("</g>")
    svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="-200 -200 400 400">%s</svg>' % "".join(parts)
    svg_png("mandala", svg, 1024, 1024)


def build_toran():
    # One tile of the marigold garland: a string with two hanging flowers (brass, then saffron).
    # 40 x 28 units, drawn at 4x. MainScreen tiles it across the screen (wrap mode Repeat).
    svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 28">'
           '<path d="M0 3 L40 3" stroke="#6B5A3A" stroke-width="1.5"/>'
           '<circle cx="10" cy="6" r="5" fill="#B8893E"/><path d="M10 14 l-3 8 l6 0 z" fill="#4F6B3A"/>'
           '<circle cx="30" cy="10" r="5" fill="#C77A2A"/><path d="M30 18 l-3 8 l6 0 z" fill="#4F6B3A"/>'
           '</svg>')
    svg_png("toran_tile", svg, 160, 112)


def build_arch():
    # Temple arch over the Fight button (white, tinted brass in game). 346 x 40 view box.
    svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="-2 -2 350 44">'
           '<path d="M0 40 L0 30 Q20 30 28 18 Q40 22 50 12 Q66 16 78 6 Q100 10 120 2 Q150 6 173 0 '
           'Q196 6 226 2 Q246 10 268 6 Q280 16 296 12 Q306 22 318 18 Q326 30 346 30 L346 40" '
           'fill="none" stroke="#FFFFFF" stroke-width="3"/></svg>')
    svg_png("arch", svg, 1050, 132)


def build_bair(yatra_path):
    if not features.check("raqm"):
        raise SystemExit("Pillow needs libraqm to shape Devanagari (बैर).")
    font = ImageFont.truetype(yatra_path, 160, layout_engine=ImageFont.Layout.RAQM)
    text = "बैर"
    box = font.getbbox(text, language="hi")
    pad = 12
    w, h = box[2] - box[0] + pad * 2, box[3] - box[1] + pad * 2
    img = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    ImageDraw.Draw(img).text((pad - box[0], pad - box[1]), text, font=font, fill=(255, 255, 255, 255), language="hi")
    img.save(os.path.join(OUT, "title_bair.png"))
    print("title_bair.png", w, "x", h)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--yatra", required=True, help="Full YatraOne-Regular.ttf (with Devanagari)")
    a = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    build_icons()
    build_mandala()
    build_toran()
    build_arch()
    build_bair(a.yatra)
    print("UI art written to", OUT)
