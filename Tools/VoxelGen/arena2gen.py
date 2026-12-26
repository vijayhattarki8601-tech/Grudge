"""GRUDGE - Art for Arena 2 ("Test Arena"): mossy stone ruins, two enemies and Test Boss 1.

Uses the building blocks in voxelgen.py and writes:
  - Assets/Resources/Voxels/<Name>.json          (models, read by VoxelModel.cs)
  - Assets/Resources/Arenas/T_RuinsFloor.png     (30 x 20 m floor, 16 px per metre)
  - Assets/Resources/Arenas/T_RuinsOuter.png     (tiles, for the ground outside the walls)
  - Tools/VoxelGen/previews/<Name>.png

Run:  python3 arena2gen.py <unity_project_root>

Same colour rule as voxelgen.py: warm = enemies, violet/magenta = Nemesis only, dark and dull = environment.
"""
import json
import math
import os
import random
import sys

import voxelgen as g
from voxelgen import (Model, box, put, sphere, humanoid, add_bow, VIOLET, VIOLET_D, MAGENTA, RED, RED_D,
                      ORANGE, ORANGE_D, STEEL, STEEL_D, DWOOD_D, HAIR, FLAME)

# Colours only Arena 2 uses. They are added AFTER the shared palette, so the older models keep their numbers.
FIRST = len(g.PALETTE)
g.PALETTE.extend([
    "#56645C",  # ruin stone
    "#69786D",  # ruin stone light
    "#3D4943",  # ruin stone dark
    "#283029",  # ruin shadow
    "#4F6B3C",  # moss
    "#3A5230",  # moss dark
    "#FFC53D",  # amber (teeth, eyes, sparks)
    "#B5801A",  # amber dark
    "#3A1A5C",  # boss cloak (Nemesis only)
    "#4E8A3A",  # leaf (Bomber)
    "#2F5F2A",  # leaf dark
    "#FFE9B8",  # tooth
])
STONE, STONE_L, STONE_D, SHADOW, MOSS, MOSS_D, AMBER, AMBER_D, CLOAK, LEAF, LEAF_D, TOOTH = range(FIRST, FIRST + 12)


def mossy(v, seed, share=0.35):
    """Moss on some of the upward faces, with a few strands hanging down the arena side."""
    r = random.Random(seed)
    for (x, y, z) in sorted(v):
        if (x, y + 1, z) not in v and v[(x, y, z)] in (STONE, STONE_L, STONE_D) and r.random() < share:
            v[(x, y, z)] = MOSS if r.random() < 0.6 else MOSS_D
            if r.random() < 0.35:
                for d in range(1, r.randint(2, 4)):
                    if (x, y - d, z) in v and (x, y - d, z + 1) not in v:
                        v[(x, y - d, z)] = MOSS_D


# ---------------------------------------------------------------- environment (voxel = 0.25 m, +Z faces the arena)
def ruin_wall(name="RuinWall", h=8, seed=1):
    m = Model(name, 0.25, h)
    v = m.part("wall")
    r = random.Random(seed)
    for x in range(-8, 8, 2):                       # broken top: every 2-voxel column has its own height
        top = h - (r.choice((0, 0, 1, 2, 3)) if h >= 6 else r.choice((0, 0, 1)))
        box(v, x, x + 2, 0, top, -2, 2, STONE)
    for (x, y, z) in list(v):                       # block courses
        if y % 3 == 2:
            v[(x, y, z)] = STONE_D
        elif ((x + (y // 3) * 2) % 5) == 0:
            v[(x, y, z)] = STONE_L
    box(v, -8, 8, 0, 1, -2, 3, STONE_D)
    mossy(v, seed)
    return m


def ruin_tower():
    m = Model("RuinTower", 0.25, 14)
    v = m.part("tower")
    r = random.Random(4)
    for x in range(-4, 4):
        for z in range(-4, 4):
            top = 9 + r.choice((0, 1, 2)) + (3 if x < -1 and z > 0 else 0)
            box(v, x, x + 1, 0, top, z, z + 1, STONE)
    for (x, y, z) in list(v):
        if y % 4 == 3:
            v[(x, y, z)] = STONE_D
        elif (x * 3 + y * 5 + z * 7) % 11 == 0:
            v[(x, y, z)] = STONE_L
    box(v, -5, 5, 0, 2, -5, 5, STONE_D)
    box(v, -1, 1, 4, 7, 3, 4, SHADOW)
    mossy(v, 4, 0.5)
    return m


def ruin_gate():
    """Two carved stone posts and a cracked lintel, 8 m wide like the desert gateway."""
    m = Model("RuinGate", 0.25, 18)
    v = m.part("gate")
    box(v, -16, 16, 0, 7, -2, 2, STONE)
    for x0 in (-8, 4):
        box(v, x0, x0 + 4, 0, 13, -3, 4, STONE_L)
        for y in (3, 7, 11):
            box(v, x0, x0 + 4, y, y + 1, -3, 4, STONE_D)
    box(v, -4, 4, 0, 11, -1, 3, SHADOW)
    box(v, -9, 9, 13, 15, -3, 4, STONE)
    box(v, -2, 0, 14, 15, -3, 4, SHADOW)             # the crack in the lintel
    box(v, 3, 9, 15, 16, -2, 3, STONE_D)
    for x0 in (-13, 11):                             # square window holes
        box(v, x0, x0 + 2, 3, 5, 1, 2, SHADOW)
    mossy(v, 9, 0.45)
    return m


def ruin_pillar():
    m = Model("RuinPillar", 0.25, 12)
    v = m.part("pillar")
    box(v, -2, 2, 0, 1, -2, 2, STONE_D)
    box(v, -1, 1, 1, 9, -1, 1, STONE_L)
    box(v, -1, 0, 9, 11, -1, 1, STONE)
    box(v, -2, 2, 5, 6, -2, 2, STONE)
    mossy(v, 12, 0.5)
    return m


def jungle_tree():
    m = Model("JungleTree", 0.25, 22)
    v = m.part("tree")
    box(v, -1, 1, 0, 11, -1, 1, DWOOD_D)
    for (x, z) in ((-2, 0), (1, -1), (0, 1), (-1, -2)):
        box(v, x, x + 1, 0, 2, z, z + 1, DWOOD_D)
    r = random.Random(21)
    for (cx, cy, cz, rad) in ((0, 13, 0, 5.2), (-4, 11, 1, 3.4), (4, 12, -1, 3.6), (0, 17, 1, 3.2)):
        n = int(math.ceil(rad))
        for x in range(-n, n + 1):
            for y in range(-n, n + 1):
                for z in range(-n, n + 1):
                    if x * x + (y * 1.5) ** 2 + z * z <= rad * rad and r.random() > 0.06:
                        put(v, cx + x, cy + y, cz + z, MOSS if r.random() < 0.62 and y >= 0 else MOSS_D)
    return m


def ruin_brazier():
    m = Model("RuinBrazier", 0.2, 7)
    v = m.part("brazier")
    box(v, -1, 1, 0, 3, -1, 1, STONE_D)
    box(v, -2, 2, 3, 5, -2, 2, STONE)
    box(v, -1, 1, 5, 6, -1, 1, FLAME)
    put(v, 0, 6, 0, FLAME)
    return m


# ---------------------------------------------------------------- enemies (warm colours)
def bomber_plant():
    """A rooted, wide-mouthed plant. The head leans back on its stem and the jaw opens to spit a bomb."""
    m = Model("BomberPlant", 0.1, 16)
    v = m.part("base")
    for a in range(6):                                    # ring of leaves on the ground
        ang = a * math.pi / 3 + 0.3
        for t in range(1, 7):
            x, z = round(math.cos(ang) * t), round(math.sin(ang) * t)
            y = 1 if 2 <= t <= 4 else 0
            box(v, x, x + 2, y, y + 1, z, z + 2, LEAF if t < 5 else LEAF_D)
    sphere(v, 0, 0, 0, 2.3, LEAF_D)
    for k in [k for k in v if k[1] < 0]:
        del v[k]
    st = m.part("stem", "base", (0.5, 1, 0.5))
    box(st, 0, 2, 1, 6, 0, 2, LEAF_D)
    hv, jv = m.part("head", "stem", (0.5, 6, 0.5)), m.part("jaw", "head", (0.5, 9, -2))
    cy, r = 10, 5.3
    for x in range(-6, 7):
        for y in range(-5, 6):
            for z in range(-6, 7):
                d = math.sqrt(x * x + (y * 1.12) ** 2 + z * z)
                if d > r:
                    continue
                front = z >= -1
                if front and -2 <= y <= 0:                # the open mouth: dark inside
                    if d < r - 1.6:
                        put(hv if y >= -1 else jv, x, cy + y, z, HAIR)
                    continue
                c = ORANGE_D if abs(x) in (2, 5) else ORANGE    # pumpkin ribs
                put(jv if front and y < 0 else hv, x, cy + y, z, c)
    for x in (-4, -2, 0, 2, 4):                           # teeth: top row, and a bottom row in the gaps
        put(hv, x, cy, 3 if abs(x) == 4 else 4, TOOTH)
    for x in (-3, -1, 1, 3):
        put(jv, x, cy - 2, 4, TOOTH)
    for s in (-1, 1):                                     # slanted angry eyes
        for i, y in ((1, 2), (2, 2), (2, 3), (3, 3)):
            put(hv, s * i, cy + y, 4, HAIR)
            hv.pop((s * i, cy + y, 5), None)
    box(hv, 0, 1, cy + 5, cy + 7, 0, 1, LEAF_D)
    box(hv, 1, 3, cy + 6, cy + 7, 0, 1, LEAF)
    return m


def shell_colour(x, y, z):
    """Red shell with a dark centre line and spots, shared by the beetle and its ball."""
    if x == 0 or (x * x + (z % 5 - 2) ** 2 <= 5 and abs(x) in (2, 3) and z % 5 in (1, 2)):
        return HAIR
    return RED if (x + y + z) % 5 else RED_D


def roller_beetle():
    m = Model("RollerBeetle", 0.1, 8)
    v = m.part("body", "", (0.5, 2, 0.5))
    for x in range(-5, 6):
        for y in range(0, 7):
            for z in range(-6, 5):
                if (x / 5.2) ** 2 + (y / 6.2) ** 2 + ((z + 1) / 5.6) ** 2 <= 1:
                    put(v, x, y + 2, z, HAIR if y == 0 else shell_colour(x, y, z))
    h = m.part("head", "body", (0.5, 3, 4))
    box(h, -2, 3, 2, 5, 4, 7, HAIR)
    put(h, -2, 4, 7, AMBER)
    put(h, 2, 4, 7, AMBER)
    for x, s in ((-2, -1), (2, 1)):                       # horns
        put(h, x, 5, 6, STEEL_D)
        put(h, x + s, 6, 7, STEEL_D)
    for side, s, x0 in (("legL", -1, -5), ("legR", 1, 5)):
        lv = m.part(side, "body", (x0 + 0.5, 3, 0))
        for z in (-4, -1, 2):
            put(lv, x0, 2, z, HAIR)
            put(lv, x0 + s, 1, z, HAIR)
            put(lv, x0 + s, 0, z, HAIR)
    return m


def roller_ball():
    m = Model("RollerBall", 0.1, 11)
    v = m.part("ball", "", (0.5, 5.5, 0.5))
    for x in range(-5, 6):
        for y in range(-5, 6):
            for z in range(-5, 6):
                if x * x + y * y + z * z <= 5.4 ** 2:
                    c = HAIR if x == 0 or (y * y + z * z < 9) else (RED if (y // 3 + z // 3) % 2 else RED_D)
                    put(v, x, y + 5, z, c)
    return m


def spore_bomb():
    m = Model("SporeBomb", 0.1, 5)
    v = m.part("bomb")
    sphere(v, 0, 0, 0, 2.3, ORANGE)
    for p in ((2, 0, 0), (-2, 0, 0), (0, 2, 0), (0, -2, 0), (0, 0, 2), (0, 0, -2)):
        put(v, *p, AMBER)
    return m


def spore_puddle():
    """A flat splat, 1 m radius and one voxel thick. SporePuddle scales it."""
    m = Model("SporePuddle", 0.1, 1)
    v = m.part("puddle")
    for x in range(-11, 12):
        for z in range(-11, 12):
            a = math.atan2(z, x)
            edge = 9.2 + 0.9 * math.sin(a * 5) + 0.6 * math.sin(a * 3 + 1)
            d = math.hypot(x, z)
            if d <= edge:
                bubble = (x * 7 + z * 11) % 23 == 0
                put(v, x, 0, z, AMBER if bubble else ORANGE_D if d > edge - 1.6 else ORANGE)
    return m


# ---------------------------------------------------------------- Test Boss 1 (violet, Nemesis only)
def test_boss_1():
    """A tall hooded archer: horns, cloak and a huge bow, so it can't be mistaken for the mace boss."""
    def head(hv, t):
        box(hv, -3, 3, t - 3, t + 1, -3, -1, CLOAK)       # hood
        box(hv, -3, 3, t, t + 1, -3, 2, CLOAK)
        box(hv, -3, -2, t - 3, t + 1, -3, 1, CLOAK)
        box(hv, 2, 3, t - 3, t + 1, -3, 1, CLOAK)
        for s, x in ((-1, -3), (1, 2)):                   # swept horns
            put(hv, x, t + 1, 0, STEEL)
            put(hv, x + s, t + 2, 0, STEEL)
            put(hv, x + s, t + 3, 0, STEEL)
            put(hv, x + 2 * s, t + 4, 0, MAGENTA)
        put(hv, -1, t - 2, 2, MAGENTA)                    # glowing eyes
        put(hv, 1, t - 2, 2, MAGENTA)
    m = humanoid("TestBoss1", 0.13, {"hips": CLOAK, "chest": VIOLET_D}, VIOLET, CLOAK, MAGENTA, wide=1, head_extra=head)
    w, lh, tt = m.meta["w"], m.meta["leg_h"], m.meta["torso_top"]
    tv = m.part("torso")
    for y in range(2, tt):                                # cloak, wider toward the ground
        half = w + (1 if y < lh else 0)
        box(tv, -half, half, y, y + 1, -4, -3, CLOAK if y % 4 else VIOLET_D)
    box(tv, -w, w, tt - 1, tt, -3, -2, CLOAK)
    add_bow(m, "foreL", -w - 3, lh + 2, VIOLET, MAGENTA, STEEL)
    b = m.part("bow")
    for dy in (-10, -9, 9, 10):                           # longer limbs than a normal bow
        put(b, -w - 3, lh + 2 + dy, 0 if abs(dy) == 10 else 1, MAGENTA)
    return m


MODELS = [ruin_wall, lambda: ruin_wall("RuinWallB", 8, 7), lambda: ruin_wall("RuinWallLow", 5, 3), ruin_tower, ruin_gate,
          ruin_pillar, jungle_tree, ruin_brazier, bomber_plant, roller_beetle, roller_ball,
          spore_bomb, spore_puddle, test_boss_1]


# ---------------------------------------------------------------- textures
def hexc(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def jitter(c, r, a=3):
    return tuple(max(0, min(255, v + r.randint(-a, a))) for v in c)


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def floor_texture(path, W=480, H=320, seed=11):
    """Big uneven slabs with moss in the joints and a worn stone ring in the middle."""
    from PIL import Image
    r = random.Random(seed)
    slabs = [hexc(c) for c in ("#46524C", "#414C47", "#4B5851", "#3E4944", "#48554B")]
    grout, moss, moss_d = hexc("#2C352F"), hexc("#43583A"), hexc("#374A31")
    img = Image.new("RGB", (W, H))
    px = img.load()
    y0 = 0
    while y0 < H:
        h = r.choice((24, 32, 40))
        x0 = -r.randrange(0, 40)
        while x0 < W:
            w = r.choice((32, 48, 64))
            col = r.choice(slabs)
            for y in range(y0, min(H, y0 + h)):
                for x in range(max(0, x0), min(W, x0 + w)):
                    px[x, y] = grout if y == y0 or x == x0 else jitter(col, r)
            x0 += w
        y0 += h
    cx, cy = W / 2, H / 2                      # muted ring, so danger zones stay the brightest circles
    for y in range(H):
        for x in range(W):
            d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            a = math.atan2(y + 0.5 - cy, x + 0.5 - cx)
            if 52 <= d < 55 or 30 <= d < 32:
                px[x, y] = grout
            elif 32 <= d < 52:
                px[x, y] = grout if abs(math.sin(a * 6)) < 0.05 else jitter(hexc("#55635A"), r)
    patches = [(r.randrange(W), r.randrange(H), r.randint(12, 34)) for _ in range(16)]
    for y in range(H):
        for x in range(W):
            t = max(0.0, 1.0 - min(x, y, W - 1 - x, H - 1 - y) / 26.0)
            for (dx, dy, rad) in patches:
                t = max(t, (1.0 - math.hypot(x - dx, y - dy) / rad) * 0.85)
            if px[x, y] == grout:
                t += 0.25
            t *= 0.55 + 0.45 * r.random()
            if t > 0.32:
                px[x, y] = jitter(mix(px[x, y], moss if r.random() < 0.6 else moss_d, min(1.0, (t - 0.2) * 1.8)), r)
    img.save(path)


def outer_texture(path, S=64, seed=5):
    from PIL import Image
    r = random.Random(seed)
    img = Image.new("RGB", (S, S))
    px = img.load()
    cols = [hexc(c) for c in ("#2F3D2A", "#2F3D2A", "#34442E", "#293625")]
    for y in range(S):
        for x in range(S):
            px[x, y] = jitter(cols[r.randrange(4)], r)
    img.save(path)


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    out_json = os.path.join(root, "Assets", "Resources", "Voxels")
    out_tex = os.path.join(root, "Assets", "Resources", "Arenas")
    out_png = os.path.join(root, "Tools", "VoxelGen", "previews")
    for d in (out_json, out_tex, out_png):
        os.makedirs(d, exist_ok=True)
    for make in MODELS:
        m = make()
        with open(os.path.join(out_json, m.name + ".json"), "w") as f:
            json.dump(m.to_json(), f, separators=(",", ":"))
        g.render_preview(m, os.path.join(out_png, m.name + ".png"))
        print(m.name, len(m.all_voxels()), "voxels")
    floor_texture(os.path.join(out_tex, "T_RuinsFloor.png"))
    outer_texture(os.path.join(out_tex, "T_RuinsOuter.png"))


if __name__ == "__main__":
    main()
