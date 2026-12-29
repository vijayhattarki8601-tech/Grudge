"""GRUDGE - Art for Arena 2 ("Jungle"): a mossy stone square with a river on two sides and trees on the
other two, two enemies and Test Boss 1.

Uses the building blocks in voxelgen.py and writes:
  - Assets/Resources/Voxels/<Name>.json          (models, read by VoxelModel.cs)
  - Assets/Resources/Arenas/T_RuinsFloor.png     (30 x 20 m floor)
  - Assets/Resources/Arenas/T_RuinsOuter.png     (grass tile, 8 x 8 m, for the ground far outside)
  - Assets/Resources/Arenas/T_JungleGround.png   (grass and river banks around the walls, 96 x 48 m)
  - Assets/Resources/Arenas/T_JungleWater.png    (flowing water tile, 4 m across x 16 m along the river)
All textures are 8 px per metre.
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
                      ORANGE, ORANGE_D, STEEL, STEEL_D, HAIR)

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
    "#7F9489",  # ruin stone, sunlit
    "#2F6136",  # tree leaves (outside the walls only)
    "#21472A",  # tree leaves dark
    "#447D40",  # tree leaves light
    "#66A04C",  # tree leaves, sunlit
    "#5A3826",  # tree trunk
    "#7A5230",  # reed head
    "#F3DDD8",  # lily flower
    "#B4DCDD",  # river foam
])
STONE, STONE_L, STONE_D, SHADOW, MOSS, MOSS_D, AMBER, AMBER_D, CLOAK, LEAF, LEAF_D, TOOTH, \
    STONE_H, TREE, TREE_D, TREE_L, TREE_H, TRUNK, REED, LILY, FOAM = range(FIRST, FIRST + 21)


def mossy(v, seed, share=0.35):
    """Moss on some of the upward faces, with a few strands hanging down the arena side."""
    r = random.Random(seed)
    for (x, y, z) in sorted(v):
        if (x, y + 1, z) not in v and v[(x, y, z)] in (STONE, STONE_L, STONE_D, STONE_H) and r.random() < share:
            v[(x, y, z)] = MOSS if r.random() < 0.6 else MOSS_D
            if r.random() < 0.35:
                for d in range(1, r.randint(2, 4)):
                    if (x, y - d, z) in v and (x, y - d, z + 1) not in v:
                        v[(x, y - d, z)] = MOSS_D


# ---------------------------------------------------------------- environment (voxel = 0.25 m, +Z faces the arena)
def ruin_wall(name="RuinWall", h=8, seed=1):
    """4 m of straight wall: dark bricks on the face, a cap of big lighter blocks on top."""
    m = Model(name, 0.25, h)
    v = m.part("wall")
    r = random.Random(seed)
    for y in range(h - 2):                          # brick face, every other course shifted
        for x in range(-8, 8):
            seam = y % 2 == 0 and (x + (y // 2) * 3) % 6 == 0
            c = STONE_D if y % 2 else STONE
            box(v, x, x + 1, y, y + 1, -2, 2, SHADOW if seam else c)
    x = -8
    for w in (5, 6, 5) if seed % 2 else (6, 5, 5):   # cap blocks, with a dark joint between them
        c = r.choice((STONE, STONE_L, STONE_L, STONE_H))
        box(v, x, x + w, h - 2, h, -2, 3, c)
        box(v, x, x + 1, h - 2, h, -2, 3, STONE_D)
        x += w
    box(v, -8, 8, 0, 1, -2, 3, STONE_D)
    for _ in range(3):                              # moss grows in patches
        cx, cz, rad = r.randrange(-8, 8), r.randrange(-2, 3), r.uniform(1.4, 2.8)
        for x in range(-8, 8):
            for z in range(-2, 3):
                if math.hypot(x - cx, z - cz) < rad and r.random() < 0.7:
                    v[(x, h - 1, z)] = r.choice((MOSS, MOSS, MOSS_D))
                    if z == 2 and r.random() < 0.5:
                        for d in range(1, r.randint(2, 4)):
                            if (x, h - 1 - d, z) in v:
                                v[(x, h - 1 - d, z)] = MOSS_D
    return m


def ruin_tower():
    """Square corner tower with a notched rim and a dark hollow top."""
    m = Model("RuinTower", 0.25, 12)
    v = m.part("tower")
    for y in range(10):
        box(v, -5, 5, y, y + 1, -5, 5, STONE_D if y % 3 == 2 else STONE)
    for (x, y, z) in list(v):
        if y % 3 != 2 and (x + z + (y // 3) * 2) % 5 == 0:
            v[(x, y, z)] = SHADOW
    box(v, -5, 5, 0, 1, -5, 5, STONE_D)
    box(v, -3, 3, 9, 10, -3, 3, SHADOW)
    box(v, -2, 2, 9, 10, -2, 2, STONE_D)
    for a in (-5, -1, 3):                           # rim stones
        for b in (-5, -1, 3):
            if a == b == -1:
                continue
            box(v, a, a + 2, 10, 11, b, b + 2, STONE_H if (a + b) % 3 else STONE_L)
    mossy(v, 4, 0.22)
    return m


def jungle_tree(name="JungleTree", seed=21):
    """A round, dense crown made of leaf clumps on a short trunk."""
    m = Model(name, 0.25, 18)
    v = m.part("tree")
    box(v, -1, 1, 0, 8, -1, 1, TRUNK)
    for (x, z) in ((-2, 0), (1, -1), (0, 1), (-1, -2)):
        put(v, x, 0, z, TRUNK)
    r = random.Random(seed)
    cy = 11
    blobs = [(0, cy, 0, 5.6)]
    for i in range(7):
        a = i * math.tau / 7 + r.random() * 0.5
        blobs.append((math.cos(a) * 3.6, cy + r.uniform(-1.5, 1.5), math.sin(a) * 3.6, r.uniform(3.1, 3.9)))
    crown = {(x, y, z) for x in range(-9, 10) for y in range(4, 19) for z in range(-9, 10)
             if any((x - a) ** 2 + ((y - b) * 1.15) ** 2 + (z - c) ** 2 <= q * q for a, b, c, q in blobs)}
    for (x, y, z) in crown:
        v[(x, y, z)] = TREE_D if y < cy - 1 else TREE
    skin = sorted(k for k in crown if (k[0], k[1] + 1, k[2]) not in crown and k[1] >= cy - 1)
    for (a, b, c) in r.sample(skin, min(16, len(skin))):     # clumps: light on top, dark between
        light = b > cy + 1 and r.random() < 0.75
        for (x, y, z) in skin:
            d = math.sqrt((x - a) ** 2 + (y - b) ** 2 + (z - c) ** 2)
            if d < 2.3:
                v[(x, y, z)] = TREE_H if light and d < 1.1 else TREE_L if light else TREE
            elif d < 3 and v[(x, y, z)] == TREE:
                v[(x, y, z)] = TREE_D
    return m


# ---------------------------------------------------------------- river props (y = 0 is the water)
def river_rock():
    m = Model("RiverRock", 0.125, 5)
    v = m.part("rock")
    r = random.Random(3)
    for x in range(-7, 8):
        for z in range(-6, 7):
            d = math.sqrt((x / 5.0) ** 2 + (z / 4.0) ** 2)
            if d <= 1:
                top = 1 + round(3 * math.sqrt(1 - d * d))
                for y in range(top):
                    put(v, x, y, z, STONE_H if y == top - 1 and x < 1 and z > -1 else STONE_L if y == top - 1 else STONE_D)
            elif d <= 1.38 and r.random() < 0.8:
                put(v, x, 0, z, FOAM)
    return m


def lily_pads():
    m = Model("LilyPads", 0.125, 3)
    v = m.part("pads")
    for (cx, cz, rad) in ((0, 0, 3.2), (7, -3, 2.6)):
        for x in range(-4, 5):
            for z in range(-4, 5):
                if math.hypot(x, z) <= rad and not (x > 0 and z == 0):
                    put(v, cx + x, 0, cz + z, TREE_H if z > 0 else TREE_L)
    for (x, z) in ((-1, 0), (0, 1), (-1, 1), (-2, 1), (-1, 2)):
        put(v, x, 1, z, LILY)
    put(v, -1, 2, 1, LILY)
    return m


def reeds():
    m = Model("Reeds", 0.1, 13)
    v = m.part("reeds")
    for (x, z, h) in ((0, 0, 11), (2, 1, 8), (-2, 1, 9), (4, -1, 10), (-3, -2, 7), (1, -2, 6)):
        box(v, x, x + 1, 0, h, z, z + 1, TREE_L)
        box(v, x, x + 1, 0, 2, z, z + 1, TREE_D)
        if h > 8:
            box(v, x, x + 1, h - 2, h + 1, z, z + 1, REED)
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


MODELS = [ruin_wall, lambda: ruin_wall("RuinWallB", 8, 6), lambda: ruin_wall("RuinWallLow", 5, 3), ruin_tower,
          jungle_tree, lambda: jungle_tree("JungleTreeB", 8), river_rock, lily_pads, reeds, bomber_plant, roller_beetle, roller_ball,
          spore_bomb, spore_puddle, test_boss_1]


# ---------------------------------------------------------------- textures
def hexc(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


PX = 8                                         # texture pixels per metre
GRASS = [hexc(c) for c in ("#29452C", "#325336", "#3A5E3B", "#476F43")]
SAND = [hexc(c) for c in ("#54472F", "#75633F", "#947F56")]
WATER = [hexc(c) for c in ("#17405C", "#1D5474", "#266C8E", "#3A8DAC", "#6CBCCB", "#B4DCDD")]


def floor_texture(path, W=240, H=160, seed=11):
    """Rows of big slabs, moss in the corners, and a stone ring with a carved diamond in the middle."""
    from PIL import Image
    r = random.Random(seed)
    slabs = [hexc(c) for c in ("#3D4D48", "#42544F", "#3F514A", "#475A53", "#4A6158")]
    grout, dark, ring = hexc("#2F3D3F"), hexc("#222D2F"), hexc("#566B63")
    moss = [hexc(c) for c in ("#3A5A35", "#3A5A35", "#4A6B3B")]
    img = Image.new("RGB", (W, H))
    px = img.load()
    for row, y0 in enumerate(range(0, H, 16)):
        x0 = -(row % 2) * 10
        while x0 < W:
            w = r.choice((16, 20, 20, 24))
            col = r.choice(slabs)
            for y in range(y0, min(H, y0 + 16)):
                for x in range(max(0, x0), min(W, x0 + w)):
                    if y == y0 + 15 or x == x0 + w - 1:
                        px[x, y] = grout
                    else:
                        px[x, y] = mix(col, (255, 255, 255), 0.07) if y == y0 or x == x0 else col
                        if r.random() < 0.02:
                            px[x, y] = mix(col, grout, 0.6)
            if r.random() < 0.22:                          # a crack
                x, y = x0 + r.randint(4, w - 5), y0 + 3
                for _ in range(8):
                    if 0 <= x < W and y < H:
                        px[x, y] = grout
                    x, y = x + r.choice((-1, 0, 1)), y + 1
            x0 += w
    cx, cy = W / 2, H / 2
    for y in range(H):
        for x in range(W):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            d = math.hypot(dx, dy)
            a = (math.atan2(dy, dx) + math.pi / 8) % (math.pi / 4)
            if abs(d - 33) < 1 or abs(d - 20) < 0.9:
                px[x, y] = dark
            elif 20 < d < 33:
                px[x, y] = dark if min(a, math.pi / 4 - a) * d < 0.6 else ring
            elif d < 20:
                k = abs(dx) + abs(dy)
                if abs(k - 13) < 1 or abs(k - 7) < 1 or k < 2:
                    px[x, y] = grout
    for y in range(H):
        for x in range(W):
            e = min(x, y, W - 1 - x, H - 1 - y)
            if r.random() < 0.75 * math.exp(-e / 2.6):
                px[x, y] = r.choice(moss)
    for _ in range(20):
        X, Y, w = r.randint(12, W - 12), r.randint(12, H - 12), r.uniform(2.5, 5)
        for _ in range(int(w * 12)):
            x, y = X + round(r.gauss(0, w)), Y + round(r.gauss(0, w * 0.6))
            if 0 <= x < W and 0 <= y < H:
                px[x, y] = r.choice(moss)
    img.save(path)


def grass(img, r, big):
    """Two greens in soft patches, tufts, and (on the big picture) a few pale flowers. Wraps at the edges."""
    W, H = img.size
    px = img.load()
    waves = [(r.randint(1, 14 if big else 3), r.choice((-1, 1)) * r.randint(1, 7 if big else 3), r.random() * 6.28) for _ in range(9)]
    for y in range(H):
        for x in range(W):
            n = sum(math.sin(6.2832 * (x * a / W + y * b / H) + c) for a, b, c in waves)
            px[x, y] = GRASS[2 if n > -0.4 else 1]
    for _ in range(W * H // 240):
        X, Y = r.randrange(W), r.randrange(H)
        for dx, dy, c in ((0, 0, 0), (-1, -1, 3), (1, -1, 3), (0, -1, 2), (1, 0, 0), (-1, 0, 0), (2, -2, 3)):
            px[(X + dx) % W, (Y + dy) % H] = GRASS[c]
    if big:
        for _ in range(W * H // 2600):
            px[r.randrange(W), r.randrange(H)] = hexc("#C9C79C")


def outer_texture(path, S=64, seed=5):
    from PIL import Image
    img = Image.new("RGB", (S, S))
    grass(img, random.Random(seed), False)
    img.save(path)


# The river: up the left side, round one bend, then along the top. ArenaStage.cs lays the moving water on
# the same path, so keep these numbers the same in both files.
RIVER_X, RIVER_Z, RIVER_BEND = -20.9, 15.8, 4.0


def river_coord(x, z):
    """(metres from the middle of the river, metres along it)"""
    cx, cz = RIVER_X + RIVER_BEND, RIVER_Z - RIVER_BEND
    if x < cx and z > cz:
        return math.hypot(x - cx, z - cz) - RIVER_BEND, math.atan2(z - cz, cx - x) * RIVER_BEND
    if z <= cz and x - RIVER_X < RIVER_Z - z:
        return RIVER_X - x, z - cz
    return z - RIVER_Z, x - cx + RIVER_BEND * math.pi / 2


def ground_texture(path, x0=-48, x1=48, z0=-16, z1=32, seed=7):
    from PIL import Image
    img = Image.new("RGB", ((x1 - x0) * PX, (z1 - z0) * PX))
    grass(img, random.Random(seed), True)
    px = img.load()
    for j in range(img.height):
        for i in range(img.width):
            d, s = river_coord(x0 + (i + 0.5) / PX, z1 - (j + 0.5) / PX)
            d, s = d * PX, s * PX
            k = 0 if d > 0 else 3
            e = 23 + 1.3 * math.sin(s * 0.11 + k) + 0.9 * math.sin(s * 0.27 + k * 2) - abs(d)
            if e < -6:
                continue
            px[i, j] = (GRASS[0] if e < -5 else SAND[2] if e < -2 else SAND[1] if e < -1 else SAND[0] if e < 0
                        else WATER[4] if e < 1 else WATER[3] if e < 3 else WATER[2])
    img.save(path)


def water_texture(path, W=32, H=128, seed=9):
    """The moving middle of the river. Its two edges are the same flat blue as the painted river beside it."""
    from PIL import Image
    r = random.Random(seed)
    img = Image.new("RGB", (W, H))
    px = img.load()
    for y in range(H):
        t = 6.2832 * y / H
        for x in range(W):
            e = 15.5 - abs(x + 0.5 - W / 2)
            side = 1 if x < W / 2 else 4
            deep = e > 10 + 1.3 * math.sin(3 * t + side) + math.sin(7 * t)
            px[x, y] = WATER[0] if deep else WATER[1] if e > 3.5 + math.sin(4 * t + side) else WATER[2]
    for _ in range(46):                                # streaks along the flow
        x, y, n = r.randint(2, W - 3), r.randrange(H), r.randint(5, 18)
        bright = r.random() < 0.3 and 6 < x < W - 6
        for k in range(n):
            c = WATER[5] if bright and n * 0.3 < k < n * 0.7 else WATER[4] if bright else WATER[3]
            px[x + round(0.7 * math.sin(k * 0.3)), (y + k) % H] = c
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
    ground_texture(os.path.join(out_tex, "T_JungleGround.png"))
    water_texture(os.path.join(out_tex, "T_JungleWater.png"))


if __name__ == "__main__":
    main()
