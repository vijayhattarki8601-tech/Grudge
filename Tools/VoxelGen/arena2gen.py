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
from voxelgen import (Model, box, put, sphere, humanoid, VIOLET, VIOLET_D, MAGENTA, RED, RED_D,
                      ORANGE, ORANGE_D, STEEL, STEEL_D, HAIR, WOOD_D, SKIN)

# Colours only Arena 2 uses. They are added AFTER the shared palette, so the older models keep their numbers.
FIRST = len(g.PALETTE)
g.PALETTE.extend([
    "#56645C",  # ruin stone
    "#69786D",  # ruin stone light
    "#3D4943",  # ruin stone dark
    "#283029",  # ruin shadow
    "#4F6B3C",  # moss
    "#3A5230",  # moss dark
    "#FFC53D",  # amber (jewels, sparks)
    "#B5801A",  # amber dark
    "#3A1A5C",  # boss cloak (Nemesis only)
    "#4E8A3A",  # leaf (on the enemies' belts)
    "#2F5F2A",  # leaf dark
    "#FFE9B8",  # bone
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
def clay_pot(v, cx, cy, cz):
    """A round clay pot with a dark neck and a lit fuse."""
    sphere(v, cx, cy, cz, 2.3, ORANGE)
    box(v, cx - 1, cx + 2, cy + 2, cy + 3, cz - 1, cz + 2, HAIR)     # neck
    put(v, cx, cy + 3, cz, HAIR)
    put(v, cx, cy + 4, cz, AMBER)


def jungle_bomber():
    """A big man in a turban with a sack of bombs on his back and one in his right hand."""
    def head(hv, t):
        box(hv, -3, 3, t - 1, t + 1, -3, 3, ORANGE)                 # turban, wrapped in two rows
        box(hv, -3, 3, t, t + 1, -3, 3, ORANGE_D)
        box(hv, -2, 2, t + 1, t + 2, -2, 2, ORANGE)
        box(hv, -1, 1, t, t + 2, 3, 4, AMBER)                       # jewel
        box(hv, -2, 2, t - 4, t - 2, 2, 3, HAIR)                    # big moustache and beard
        put(hv, -3, t - 3, 2, HAIR)
        put(hv, 2, t - 3, 2, HAIR)
    m = humanoid("JungleBomber", 0.095, {"hips": ORANGE_D, "chest": ORANGE}, ORANGE_D, ORANGE_D, AMBER_D,
                 wide=1, head_extra=head)
    w, lh, tt = m.meta["w"], m.meta["leg_h"], m.meta["torso_top"]
    tv = m.part("torso")
    box(tv, -w + 1, w - 1, lh + 1, lh + 5, 2, 3, ORANGE)            # belly
    box(tv, -w, w, lh + 2, lh + 3, -2, 3, LEAF_D)                   # green sash
    for i in range(6):                                              # strap of the sack across the chest
        put(tv, -w + 1 + i, lh + 2 + i, 3 if i < 3 else 2, WOOD_D)
    box(tv, -3, 3, lh + 2, tt, -5, -2, WOOD_D)                      # sack, with two bombs looking out
    box(tv, -2, 2, lh + 1, lh + 2, -5, -2, WOOD_D)
    for x in (-2, 1):
        sphere(tv, x, tt, -4, 1.5, ORANGE)
        put(tv, x, tt + 2, -4, AMBER)
    b = m.part("bomb", "foreR", (w + 1, lh + 1.5, 0))
    clay_pot(b, w + 1, lh - 1, 0)
    return m


def jungle_roller():
    """A small acrobat in red with a round shield on his back. He has knees, so he can tuck into a ball."""
    def head(hv, t):
        box(hv, -2, 2, t - 1, t + 1, -2, 2, RED)                    # head wrap with a dark crest
        box(hv, -2, 2, t - 1, t, -2, 2, RED_D)
        box(hv, -1, 1, t + 1, t + 2, -2, 1, HAIR)
        box(hv, -1, 1, t - 1, t + 1, -4, -2, HAIR)                  # knot at the back
    m = humanoid("JungleRoller", 0.095, {"hips": RED_D, "chest": RED}, RED, RED_D, RED_D, head_extra=head)
    w, lh, tt = m.meta["w"], m.meta["leg_h"], m.meta["torso_top"]
    split_knees(m, 3, RED)
    tv = m.part("torso")
    for x in range(-4, 4):                                          # shield: round, red, with a dark rim
        for y in range(-4, 4):
            d = math.hypot(x + 0.5, y + 0.5)
            if d < 4.3:
                put(tv, x, lh + 4 + y, -3, HAIR if d > 3.8 else RED_D)
            if d < 3.6:
                put(tv, x, lh + 4 + y, -4, AMBER if d < 1 else RED)
    for x in (-2, 0, 2):                                            # bone necklace, leaves on the belt
        put(tv, x if x < 2 else 1, tt - 2, 2, TOOTH)
    for x in (-3, -1, 0, 2):
        box(tv, x, x + 1, lh - 1, lh + 2, 2, 3, LEAF_D if x % 2 else LEAF)
    return m


def clay_bomb():
    m = Model("ClayBomb", 0.1, 5)
    clay_pot(m.part("bomb"), 0, 0, 0)
    return m


def fire_puddle():
    """Burning oil: a flat splat, 1 m radius and one voxel thick. FirePuddle.cs scales it."""
    m = Model("FirePuddle", 0.1, 1)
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
def split_knees(m, y, pad):
    """Cuts the legs at the knee (voxel row y), so the body can crouch and tuck into a ball."""
    for side in ("L", "R"):
        leg = m.parts["leg" + side]
        shin = m.part("shin" + side, "leg" + side, (leg["pivot"][0], y, 0))
        xs = [k[0] for k in leg["vox"]]
        for k in [k for k in leg["vox"] if k[1] < y]:
            shin[k] = leg["vox"].pop(k)
        box(shin, min(xs), max(xs) + 1, y - 1, y + 1, 1, 2, pad)


def test_boss_1():
    """A big hooded man with horns, a round shield on his back, and cheeks that fill up before he spits a bomb.
    TestBoss1.cs scales the cheeks and the bomb between his lips; at rest they are hidden inside the head."""
    m = humanoid("TestBoss1", 0.13, {"hips": CLOAK, "chest": VIOLET_D}, VIOLET, CLOAK, MAGENTA, wide=1)
    w, lh, tt = m.meta["w"], m.meta["leg_h"], m.meta["torso_top"]
    split_knees(m, 3, VIOLET)

    hv = m.part("head")                                   # a bigger head than the others: the mouth is his weapon
    hv.clear()
    box(hv, -3, 3, tt, tt + 6, -3, 3, SKIN)
    box(hv, -4, 4, tt + 5, tt + 7, -4, 3, CLOAK)          # hood
    box(hv, -4, 4, tt, tt + 5, -4, -3, CLOAK)
    for x in (-4, 3):
        box(hv, x, x + 1, tt + 2, tt + 5, -4, 0, CLOAK)
    box(hv, -3, 3, tt + 5, tt + 6, 3, 4, VIOLET_D)        # rim of the hood
    for x in (-2, 1):                                     # glowing eyes
        put(hv, x, tt + 3, 2, MAGENTA)
        put(hv, x, tt + 4, 2, HAIR)
    box(hv, -2, 2, tt, tt + 2, 1, 3, HAIR)                # open mouth
    for s, x in ((-1, -4), (1, 3)):                       # swept horns
        put(hv, x, tt + 7, -1, STEEL)
        put(hv, x + s, tt + 8, -1, STEEL)
        put(hv, x + 2 * s, tt + 9, -1, MAGENTA)
    jv = m.part("jaw", "head", (0, tt + 1, 0))
    box(jv, -2, 2, tt - 1, tt, 0, 4, HAIR)                # beard
    for x in (-2, 1):
        put(jv, x, tt, 3, TOOTH)
    for side, x in (("L", -3), ("R", 3)):
        cv = m.part("cheek" + side, "head", (x, tt + 1.5, 1.5))
        for dx in range(-2, 2):
            for y in range(-1, 4):
                for z in range(-1, 4):
                    if (dx + 0.5) ** 2 + (y - 1) ** 2 + (z - 1) ** 2 <= 5:
                        put(cv, x + dx, tt + y, z, MAGENTA)
    boss_ball_voxels(m.part("lipBall", "head", (0.5, tt + 1.5, 4.5)), 0, tt + 1, 4, 2.3)

    tv = m.part("torso")                                  # round shield, bigger than the Roller's
    for x in range(-6, 6):
        for y in range(-6, 6):
            d = math.hypot(x + 0.5, y + 0.5)
            if d < 6:
                put(tv, x, lh + 4 + y, -3, CLOAK if d > 5 else VIOLET)
            if d < 4.6:
                put(tv, x, lh + 4 + y, -4, MAGENTA if d < 1.6 or 3 < d < 3.9 else VIOLET_D)
    for side, x in (("armL", -w - 3), ("armR", w)):       # heavy shoulders
        box(m.part(side), x, x + 3, tt - 2, tt + 1, -2, 2, VIOLET)
    return m


def boss_ball_voxels(v, cx, cy, cz, r):
    n = int(math.ceil(r))
    for x in range(-n, n + 1):
        for y in range(-n, n + 1):
            for z in range(-n, n + 1):
                if x * x + y * y + z * z <= r * r:
                    band = abs(x) + abs(y) + abs(z) >= r * 1.62 and (x + y + z) % 2 == 0
                    put(v, cx + x, cy + y, cz + z, MAGENTA if band else VIOLET)


def boss_ball():
    """The round bomb Test Boss 1 spits."""
    m = Model("BossBall", 0.1, 7)
    boss_ball_voxels(m.part("ball"), 0, 0, 0, 3.3)
    return m


MODELS = [ruin_wall, lambda: ruin_wall("RuinWallB", 8, 6), lambda: ruin_wall("RuinWallLow", 5, 3), ruin_tower,
          jungle_tree, lambda: jungle_tree("JungleTreeB", 8), river_rock, lily_pads, reeds, jungle_bomber, jungle_roller,
          clay_bomb, fire_puddle, test_boss_1, boss_ball]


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
