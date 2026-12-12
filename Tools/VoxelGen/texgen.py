"""GRUDGE - Pixel-art textures for the desert courtyard (16 px per metre, point-filtered in Unity).
Writes Assets/Art/Courtyard/T_CourtyardFloor.png (30 x 20 m, one piece, no tiling)
and T_SandOuter.png (tiles, for the dunes outside the walls).
Run:  python3 texgen.py <unity_project_root>"""
import math, os, random, sys
from PIL import Image

def hexc(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))
STONES = [hexc(c) for c in ("#7A6650", "#736048", "#806B53", "#6F5C47", "#776350")]
GROUT = hexc("#4E4134")
SAND = hexc("#8E7A5C")
CRACK = hexc("#5A4A3A")
INLAY_A = hexc("#6B4A3A")   # muted red stone
INLAY_B = hexc("#8A765C")   # pale stone
INLAY_C = hexc("#5E4F3E")   # dark ring

def jitter(c, r, a=4):
    return tuple(max(0, min(255, v + r.randint(-a, a))) for v in c)

def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))

def floor(path, W=480, H=320, tile=32, seed=7):
    r = random.Random(seed)
    img = Image.new("RGB", (W, H))
    px = img.load()
    rows = H // (tile // 2) + 1
    tile_col = {}
    for y in range(H):
        row = y // tile                            # square flagstones, offset every other row
        off = (tile // 2) if row % 2 else 0
        for x in range(W):
            col = (x + off) // tile
            key = (row, col)
            if key not in tile_col:
                tile_col[key] = r.choice(STONES)
            c = jitter(tile_col[key], r, 3)
            if y % tile == 0 or (x + off) % tile == 0:
                c = GROUT
            px[x, y] = c
    # cracks
    for _ in range(60):
        x, y = r.randrange(W), r.randrange(H)
        for _ in range(r.randint(4, 10)):
            if 0 <= x < W and 0 <= y < H and px[x, y] != GROUT:
                px[x, y] = CRACK
            x += r.choice((-1, 0, 1)); y += r.choice((-1, 0, 1))
    # central inlay (rangoli-style), kept muted so danger zones stay the brightest circles
    cx, cy = W / 2, H / 2
    for y in range(H):
        for x in range(W):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            d = math.hypot(dx, dy)
            a = math.atan2(dy, dx)
            petal = 40 + 10 * math.cos(8 * a)
            if 58 <= d < 61 or 26 <= d < 28:
                px[x, y] = INLAY_C
            elif d < petal and d >= 28:
                px[x, y] = jitter(INLAY_A if int(d) % 6 < 5 else INLAY_C, r, 2)
            elif d < 26:
                px[x, y] = jitter(INLAY_B if (int(abs(dx)) + int(abs(dy))) % 8 < 6 else INLAY_A, r, 2)
    # sand blown in along the walls and in a few drifts
    drifts = [(r.randrange(W), r.randrange(H), r.randint(10, 26)) for _ in range(9)]
    for y in range(H):
        for x in range(W):
            edge = min(x, y, W - 1 - x, H - 1 - y)
            t = max(0.0, 1.0 - edge / 22.0)
            for (dx, dy, rad) in drifts:
                dd = math.hypot(x - dx, y - dy)
                t = max(t, max(0.0, 1.0 - dd / rad) * 0.8)
            t *= 0.6 + 0.4 * r.random()
            if t > 0.35:
                px[x, y] = jitter(mix(px[x, y], SAND, min(1.0, (t - 0.35) * 1.8)), r, 3)
    img.save(path)

def sand(path, S=64, seed=3):
    r = random.Random(seed)
    img = Image.new("RGB", (S, S))
    px = img.load()
    base = hexc("#6A5A45"); ripple = hexc("#5C4E3C"); light = hexc("#76654D")
    for y in range(S):
        for x in range(S):
            w = math.sin((x * 0.35 + math.sin(y * 0.2) * 2.0) * 1.0 + y * 0.05)
            c = ripple if w > 0.85 else light if w < -0.9 else base
            px[x, y] = jitter(c, r, 3)
    img.save(path)

if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    out = os.path.join(root, "Assets", "Art", "Courtyard")
    os.makedirs(out, exist_ok=True)
    floor(os.path.join(out, "T_CourtyardFloor.png"))
    sand(os.path.join(out, "T_SandOuter.png"))
    print("textures written to", out)
