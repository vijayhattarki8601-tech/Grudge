"""GRUDGE - Voxel art generator (Mahabharata theme).

Builds every voxel model from code and writes:
  - Assets/Resources/Voxels/<Name>.json  (read by VoxelModel.cs at runtime)
  - Tools/VoxelGen/previews/<Name>.png   (quick isometric preview)

Run:  python3 voxelgen.py <unity_project_root>

Colour rule (from the palette doc): cool = player, warm = enemies,
violet/magenta = Nemesis only, dark and dull = environment.
Characters face +Z. Y is up. One voxel = one unit here; VoxelModel scales it.
"""
import json
import math
import os
import sys

# ---------------------------------------------------------------- palette
PALETTE = [
    "#9A6440",  # 0  skin
    "#7A4C30",  # 1  skin shade
    "#1E1A20",  # 2  hair
    "#2EC4F0",  # 3  player cyan
    "#E8F8FF",  # 4  player white (dhoti, bowstring)
    "#E0B84A",  # 5  gold
    "#6B4A2E",  # 6  wood
    "#4A3220",  # 7  wood dark
    "#AEB6C4",  # 8  steel
    "#6B7489",  # 9  steel dark
    "#FF6B4A",  # 10 coral (Chaser / swordsman)
    "#C04A34",  # 11 coral dark
    "#FF9F1C",  # 12 orange (Gunner / archer)
    "#C47410",  # 13 orange dark
    "#B04DFF",  # 14 violet (Nemesis only)
    "#7A2FC0",  # 15 violet dark
    "#FF2E97",  # 16 magenta scar (Nemesis only)
    "#2B2F3A",  # 17 ground
    "#343A47",  # 18 ground accent
    "#4A5263",  # 19 wall
    "#6B7489",  # 20 wall edge
    "#6B3A3A",  # 21 banner dull red
    "#23262E",  # 22 cloth dark
    "#B8743A",  # 23 torch flame (muted, environment)
    "#8FE3FF",  # 24 player light cyan
    "#101014",  # 25 eyes
    "#5C4A3A",  # 26 dull wood (environment)
    "#3E352E",  # 27 dull wood dark
    "#8C7356",  # 28 sandstone
    "#A38A69",  # 29 sandstone light
    "#6B573F",  # 30 sandstone dark
    "#4E4134",  # 31 sandstone shadow (niches)
    "#B49A76",  # 32 dome / coping
    "#5A6640",  # 33 dull olive (palm fronds, outside the walls only)
    "#434D30",  # 34 dull olive dark
    "#4A3826",  # 35 gate door wood
    "#FF3D5A",  # 36 enemy red (enemy arrows)
    "#8A1E2C",  # 37 enemy red dark
    "#3E6A4C",  # 38 fir green (Christmas trees, outside the walls only)
    "#2A4A36",  # 39 fir green dark
    "#DCE5EE",  # 40 snow (environment, slightly grey so it never reads as the player's white)
    "#7FA3C4",  # 41 muted ice-blue ornament (small, environment)
]
(SKIN, SKIN_D, HAIR, CYAN, WHITE, GOLD, WOOD, WOOD_D, STEEL, STEEL_D, CORAL, CORAL_D,
 ORANGE, ORANGE_D, VIOLET, VIOLET_D, MAGENTA, GROUND, GROUND_A, WALL, WALL_E, BANNER,
 CLOTH_D, FLAME, CYAN_L, EYE, DWOOD, DWOOD_D,
 SAND, SAND_L, SAND_D, SAND_DD, DOME, OLIVE, OLIVE_D, DOOR, RED, RED_D,
 FIR, FIR_D, SNOW, ICEBLUE) = range(42)


# ---------------------------------------------------------------- model
class Model:
    def __init__(self, name, voxel_size, height_hint):
        self.name = name
        self.voxel_size = voxel_size
        self.height_hint = height_hint
        self.parts = {}   # name -> dict(parent, pivot, vox{(x,y,z):c})
        self.order = []

    def part(self, name, parent="", pivot=(0, 0, 0)):
        if name not in self.parts:
            self.parts[name] = {"parent": parent, "pivot": pivot, "vox": {}}
            self.order.append(name)
        return self.parts[name]["vox"]

    def to_json(self):
        parts = []
        for n in self.order:
            p = self.parts[n]
            flat = []
            for (x, y, z), c in sorted(p["vox"].items()):
                flat += [x, y, z, c]
            parts.append({"name": n, "parent": p["parent"], "pivot": list(p["pivot"]), "voxels": flat})
        return {"name": self.name, "voxelSize": self.voxel_size, "palette": PALETTE, "parts": parts}

    def all_voxels(self):
        out = {}
        for n in self.order:
            out.update(self.parts[n]["vox"])
        return out


def box(v, x0, x1, y0, y1, z0, z1, c):
    for x in range(x0, x1):
        for y in range(y0, y1):
            for z in range(z0, z1):
                v[(x, y, z)] = c


def put(v, x, y, z, c):
    v[(x, y, z)] = c


def sphere(v, cx, cy, cz, r, c):
    ri = int(math.ceil(r))
    for x in range(-ri, ri + 1):
        for y in range(-ri, ri + 1):
            for z in range(-ri, ri + 1):
                if x * x + y * y + z * z <= r * r:
                    v[(cx + x, cy + y, cz + z)] = c


# ---------------------------------------------------------------- humanoid
def humanoid(name, voxel_size, body, cloth, cloth_d, trim, wide=0, head_extra=None):
    """A blocky warrior. 'wide' adds width for bigger bodies (Duryodhana)."""
    m = Model(name, voxel_size, 19 + (3 if wide else 0))
    w = 3 + wide          # half width of torso
    leg_h = 6 + (1 if wide else 0)
    torso_top = leg_h + 8
    head_top = torso_top + 4

    # Legs (pivot at the hip, so they can swing)
    for side, x0 in (("legL", -w), ("legR", 1)):
        lv = m.part(side, "", (x0 + (w - 1) / 2.0 if side == "legL" else 1 + (w - 1) / 2.0, leg_h, 0))
        box(lv, x0, x0 + w - 1, 1, leg_h, -1, 1, SKIN)
        box(lv, x0, x0 + w - 1, leg_h - 3, leg_h, -1, 1, cloth_d)   # lower garment
        box(lv, x0, x0 + w - 1, 0, 1, -1, 2, CLOTH_D)                # feet
    # Torso (pivot at waist)
    tv = m.part("torso", "", (0, leg_h, 0))
    box(tv, -w, w, leg_h, leg_h + 2, -2, 2, body["hips"])            # dhoti / hips
    box(tv, -w, w, leg_h + 2, torso_top, -2, 2, body["chest"])       # chest
    box(tv, -w, w, leg_h + 2, leg_h + 3, -2, 2, trim)                # belt
    box(tv, -w - 1, w + 1, torso_top - 1, torso_top, -2, 2, trim)    # shoulder line
    box(tv, -1, 1, torso_top - 3, torso_top - 1, 2, 3, trim)          # chest ornament
    # Head (pivot at neck)
    hv = m.part("head", "torso", (0, torso_top, 0))
    box(hv, -2, 2, torso_top, head_top, -2, 2, SKIN)
    box(hv, -2, 2, head_top - 1, head_top, -2, 2, HAIR)              # hair top
    box(hv, -2, 2, torso_top + 1, head_top, -2, -1, HAIR)            # hair back
    put(hv, -1, torso_top + 2, 1, EYE)
    put(hv, 1, torso_top + 2, 1, EYE)
    box(hv, -1, 1, torso_top, torso_top + 1, 1, 2, SKIN_D)            # beard shadow
    if head_extra:
        head_extra(hv, head_top)
    # Arms: upper arm (pivot at the shoulder) and forearm (pivot at the elbow), so arms can bend
    sh_y = torso_top - 1
    el_y = leg_h + 4
    for side, sx, x0 in (("L", -1, -w - 2), ("R", 1, w)):
        up = m.part("arm" + side, "torso", (sx * (w + 1), sh_y, 0))
        box(up, x0, x0 + 2, el_y, sh_y + 1, -1, 1, SKIN)
        box(up, x0, x0 + 2, sh_y - 1, sh_y + 1, -1, 1, cloth)          # shoulder guard
        fo = m.part("fore" + side, "arm" + side, (sx * (w + 1), el_y, 0))
        box(fo, x0, x0 + 2, leg_h + 1, el_y, -1, 1, SKIN)
        box(fo, x0, x0 + 2, leg_h + 3, leg_h + 4, -1, 1, trim)          # armband
        box(fo, x0, x0 + 2, leg_h + 1, leg_h + 2, -1, 1, SKIN_D)        # hand
    m.meta = {"w": w, "leg_h": leg_h, "torso_top": torso_top, "head_top": head_top, "sh_y": sh_y, "el_y": el_y}
    return m


def add_bow(m, part, x, grip_y, wood, tip, string):
    """The bow is its own part (child of the arm, pivot at the grip) so it can turn
    across the body when the archer aims. At rest it hangs vertical, curved forward."""
    v = m.part("bow", part, (x + 0.5, grip_y + 0.5, 1.5))
    for dy in range(-8, 9):
        y = grip_y + dy
        a = abs(dy)
        z = 3 if a <= 2 else 2 if a <= 6 else 1
        put(v, x, y, z, tip if a >= 7 else wood)
    for dy in range(-7, 8):
        put(v, x, grip_y + dy, 0 if abs(dy) < 7 else 1, string)


def add_quiver(m, wood, fletch):
    v = m.part("torso")
    t = m.meta["torso_top"]
    box(v, 0, 2, t - 6, t, -3, -2, wood)
    for x in (0, 1):
        for y in (t, t + 1):
            put(v, x, y, -3, fletch)


def crown(color, spikes=True, tall=1):
    def f(hv, head_top):
        box(hv, -2, 2, head_top, head_top + 1, -2, 2, color)
        if spikes:
            for x in (-2, 0, 1):
                for h in range(tall):
                    put(hv, x if x != 1 else 1, head_top + 1 + h, 1, color)
            put(hv, 0, head_top + 1 + tall, 1, color)
    return f


def helmet(color, crest):
    def f(hv, head_top):
        box(hv, -3, 3, head_top - 1, head_top + 1, -3, 3, color)
        box(hv, -1, 1, head_top + 1, head_top + 3, -2, 2, crest)
    return f


# ---------------------------------------------------------------- characters
def arjuna():
    m = humanoid("Arjuna", 0.095, {"hips": WHITE, "chest": CYAN}, CYAN, WHITE, GOLD,
                 head_extra=crown(GOLD, tall=2))
    add_bow(m, "foreL", -m.meta["w"] - 3, m.meta["leg_h"] + 2, WOOD, GOLD, WHITE)
    add_quiver(m, WOOD, CYAN)
    return m


def kaurava_archer():
    m = humanoid("KauravaArcher", 0.095, {"hips": ORANGE_D, "chest": ORANGE}, ORANGE_D, ORANGE_D, STEEL_D,
                 head_extra=helmet(ORANGE_D, ORANGE))
    add_bow(m, "foreL", -m.meta["w"] - 3, m.meta["leg_h"] + 2, WOOD_D, STEEL_D, STEEL)
    add_quiver(m, WOOD_D, ORANGE)
    return m


def kaurava_swordsman():
    m = humanoid("KauravaSwordsman", 0.095, {"hips": CORAL_D, "chest": CORAL}, CORAL_D, CORAL_D, STEEL,
                 head_extra=helmet(STEEL_D, CORAL))
    w, lh = m.meta["w"], m.meta["leg_h"]
    # Sword: held forward in the right hand
    sv = m.part("foreR")
    put(sv, w + 1, lh + 1, 1, GOLD)
    put(sv, w, lh + 1, 2, GOLD)
    put(sv, w + 2, lh + 1, 2, GOLD)
    for z in range(2, 9):
        put(sv, w + 1, lh + 1, z, STEEL)
    put(sv, w + 1, lh + 1, 9, STEEL_D)
    # Round shield on the left arm
    shv = m.part("foreL")
    for y in range(-3, 4):
        for z in range(-3, 4):
            if y * y + z * z <= 10:
                put(shv, -w - 3, lh + 5 + y, z, CORAL_D if y * y + z * z > 5 else STEEL)
    return m


def duryodhana():
    def head(hv, head_top):
        crown(GOLD, tall=3)(hv, head_top)
        put(hv, -2, head_top - 3, 2, MAGENTA)   # scar across the face
        put(hv, -1, head_top - 2, 2, MAGENTA)
    m = humanoid("Duryodhana", 0.13, {"hips": VIOLET_D, "chest": VIOLET}, VIOLET_D, VIOLET_D, GOLD,
                 wide=1, head_extra=head)
    w, lh, tt = m.meta["w"], m.meta["leg_h"], m.meta["torso_top"]
    tv = m.part("torso")
    # Scar stripes across the chest (one per rank shown later; base model has one)
    for i in range(5):
        put(tv, -2 + i, lh + 4 + i, 2, MAGENTA)
    # Big gold shoulder plates
    box(m.part("armL"), -w - 3, -w, tt - 2, tt + 1, -2, 2, GOLD)
    box(m.part("armR"), w, w + 3, tt - 2, tt + 1, -2, 2, GOLD)
    # Gada (mace): shaft forward from the right hand, heavy gold head
    av = m.part("foreR")
    for z in range(1, 8):
        put(av, w + 1, lh + 1, z, WOOD_D)
    sphere(av, w + 1, lh + 1, 10, 2.6, GOLD)
    put(av, w + 1, lh + 1, 13, VIOLET)
    return m


# ---------------------------------------------------------------- props
def chariot_wheel():
    m = Model("ChariotWheel", 0.1, 14)
    v = m.part("wheel")
    r = 7
    for x in range(-r - 1, r + 2):
        for y in range(-r - 1, r + 2):
            d = math.sqrt(x * x + y * y)
            if r - 1.2 <= d <= r + 0.4:
                v[(x, y + r + 1, 0)] = DWOOD
                v[(x, y + r + 1, 1)] = DWOOD_D
            elif d <= 1.5:
                v[(x, y + r + 1, 0)] = DWOOD_D
                v[(x, y + r + 1, 1)] = DWOOD_D
    for a in range(8):
        ang = a * math.pi / 4
        for t in range(2, r):
            v[(round(math.cos(ang) * t), round(math.sin(ang) * t) + r + 1, 0)] = DWOOD
    return m


def broken_chariot():
    m = Model("BrokenChariot", 0.1, 12)
    v = m.part("body")
    box(v, -6, 7, 3, 5, -5, 6, DWOOD)          # floor, tilted by dropping one side
    box(v, -6, -5, 5, 11, -5, 6, DWOOD_D)      # side wall
    box(v, -6, 7, 5, 9, 5, 6, DWOOD_D)         # front wall
    box(v, -6, 7, 9, 10, 5, 6, BANNER)         # faded trim
    for z in range(6, 16):                     # yoke pole on the ground
        put(v, 0, 1 + (z < 9), z, DWOOD_D)
    w = chariot_wheel().parts["wheel"]["vox"]   # one wheel still on, one fallen
    for (x, y, z), c in w.items():
        v[(7 + z, y - 2, x)] = c
    for (x, y, z), c in w.items():
        if y > 1:
            v[(x - 12, z, y - 8)] = c          # lying flat beside it
    return m


def banner():
    m = Model("Banner", 0.1, 30)
    v = m.part("banner")
    box(v, 0, 1, 0, 30, 0, 1, DWOOD_D)          # pole
    box(v, -1, 2, 0, 1, -1, 2, DWOOD_D)         # base
    for y in range(14, 28):                     # cloth, waving
        for x in range(1, 9):
            z = round(math.sin((x + y * 0.3) * 0.8) * 0.8)
            c = WALL_E if y in (14, 27) else BANNER
            v[(x, y, z)] = c
    put(v, 0, 30, 0, WALL_E)
    return m


def torch():
    m = Model("Torch", 0.1, 16)
    v = m.part("torch")
    box(v, 0, 1, 0, 12, 0, 1, DWOOD_D)
    box(v, -1, 2, 12, 14, -1, 2, STEEL_D)
    box(v, -1, 2, 14, 15, -1, 2, FLAME)
    put(v, 0, 15, 0, FLAME)
    put(v, 0, 16, 0, FLAME)
    return m


def arrows_in_ground():
    m = Model("ArrowsInGround", 0.08, 8)
    v = m.part("arrows")
    for (x, z, lean) in ((0, 0, 1), (3, 2, -1), (-2, 3, 0), (1, -3, 1), (-3, -1, -1)):
        for t in range(0, 8):
            put(v, x + (t // 4) * lean, t, z, DWOOD if t < 6 else WALL_E)
    return m


def rubble():
    m = Model("Rubble", 0.12, 5)
    v = m.part("rubble")
    for (x, z, s) in ((0, 0, 2), (3, 1, 1), (-2, 2, 1), (1, -3, 1), (-3, -2, 2)):
        box(v, x, x + s + 1, 0, s + 1, z, z + s + 1, WALL if (x + z) % 2 else WALL_E)
    return m


def temple_wall():
    m = Model("TempleWall", 0.125, 14)
    v = m.part("wall")
    box(v, 0, 24, 0, 10, 0, 3, WALL)
    box(v, 0, 24, 10, 11, -1, 4, WALL_E)
    for x in range(0, 24, 4):                   # crenellations
        box(v, x, x + 2, 11, 13, 0, 3, WALL)
    for x in range(2, 24, 6):                   # carved panels
        box(v, x, x + 3, 3, 8, 3, 4, WALL_E)
    return m


def arrow(name, shaft, tip, fletch):
    m = Model(name, 0.06, 1)
    v = m.part("arrow")
    for z in range(-6, 6):
        put(v, 0, 0, z, shaft)
    put(v, 0, 0, 6, tip)
    put(v, 0, 0, 7, tip)
    for z in (-6, -5):
        put(v, -1, 0, z, fletch)
        put(v, 1, 0, z, fletch)
        put(v, 0, 1, z, fletch)
    return m


# ---------------------------------------------------------------- desert courtyard (voxel = 0.25 m)
# Wall pieces are centred on X and Z, stand on Y = 0, and their +Z face is the side that faces the arena.
def courtyard_wall(name="CourtyardWall", h=8):
    m = Model(name, 0.25, h)
    v = m.part("wall")
    box(v, -8, 8, 0, h, -2, 2, SAND)
    box(v, -8, 8, 0, 1, -2, 3, SAND_D)                       # plinth on the arena side
    box(v, -8, 8, h - 1, h, -2, 3, DOME)                     # coping
    if h >= 6:
        for x0 in (-6, 2):                                   # two carved niches on the arena face
            box(v, x0, x0 + 4, 2, h - 2, 2, 3, SAND_L)
            box(v, x0 + 1, x0 + 3, 2, h - 3, 2, 3, SAND_DD)
            put(v, x0 + 1, h - 3, 2, SAND_L)                 # pointed arch top
            put(v, x0 + 2, h - 3, 2, SAND_L)
    for x in range(-8, 8, 4):                                # rounded merlons
        box(v, x + 1, x + 3, h, h + 1, -1, 1, SAND_L)
        box(v, x + 1, x + 3, h + 1, h + 2, -1, 1, DOME) if h >= 6 else None
    for x in range(-8, 8, 2):                                # weathering speckle
        put(v, x, 1 + (x * 7) % (h - 2), -2, SAND_D)
    return m


def corner_tower():
    m = Model("CornerTower", 0.25, 16)
    v = m.part("tower")
    box(v, -3, 3, 0, 10, -3, 3, SAND)
    box(v, -4, 4, 0, 1, -4, 4, SAND_D)
    box(v, -4, 4, 9, 10, -4, 4, DOME)                         # balcony ledge
    for (x, z) in ((-3, -3), (2, -3), (-3, 2), (2, 2)):       # chhatri pillars
        box(v, x, x + 1, 10, 13, z, z + 1, SAND_L)
    box(v, -3, 3, 13, 14, -3, 3, DOME)
    sphere(v, 0, 14, 0, 2.6, DOME)                            # dome
    for x in range(-3, 4):
        for z in range(-3, 4):
            v.pop((x, 13, z), None) if False else None
    box(v, 0, 1, 17, 19, 0, 1, GOLD)                          # finial
    for x0 in (-2, 0):                                        # slit windows
        box(v, x0 + 1, x0 + 2, 4, 7, 3, 4, SAND_DD)
    return m


def gateway():
    m = Model("Gateway", 0.25, 18)
    v = m.part("gate")
    box(v, -16, 16, 0, 8, -2, 2, SAND)                        # wall body (8 m wide)
    box(v, -16, 16, 7, 8, -2, 3, DOME)
    for x0 in (-7, 4):                                        # pillars
        box(v, x0, x0 + 3, 0, 14, -3, 4, SAND_L)
        box(v, x0, x0 + 3, 14, 15, -3, 4, DOME)
        sphere(v, x0 + 1, 16, 0, 1.6, DOME)
    box(v, -4, 4, 0, 9, -1, 3, SAND_DD)                       # arch opening
    for x in range(-4, 4):                                    # pointed arch
        top = 9 + (3 - abs(x + 0.5)) // 1
        box(v, x, x + 1, 9, int(9 + max(0, 3 - abs(x + 0.5))), -1, 3, SAND_DD)
    box(v, -4, 4, 0, 8, -1, 0, DOOR)                          # closed wooden doors
    for y in (2, 5):
        box(v, -4, 4, y, y + 1, -1, 0, DWOOD_D)
    box(v, -5, 5, 12, 13, -2, 3, DOME)                        # lintel
    box(v, -1, 1, 13, 15, 0, 2, GOLD)                         # small emblem
    for x in range(-16, 16, 4):
        if -7 <= x < 7:
            continue
        box(v, x + 1, x + 3, 8, 9, -1, 1, SAND_L)
    return m


def pillar():
    m = Model("CourtyardPillar", 0.25, 14)
    v = m.part("pillar")
    box(v, -2, 2, 0, 1, -2, 2, SAND_D)
    box(v, -1, 1, 1, 11, -1, 1, SAND_L)
    for y in (3, 7):
        box(v, -2, 2, y, y + 1, -2, 2, SAND)
    box(v, -2, 2, 11, 12, -2, 2, DOME)
    return m


def palm():
    m = Model("Palm", 0.2, 22)
    v = m.part("palm")
    for y in range(0, 18):
        x = int(round((y / 18.0) ** 2 * 3))
        box(v, x, x + 2, y, y + 1, 0, 2, DWOOD if y % 3 else DWOOD_D)
    cx, cy = 4, 18
    for a in range(6):
        ang = a * math.pi / 3
        for t in range(1, 8):
            fx = cx + round(math.cos(ang) * t)
            fz = 1 + round(math.sin(ang) * t)
            fy = cy - (t * t) // 12
            put(v, fx, fy, fz, OLIVE if t < 6 else OLIVE_D)
    box(v, cx - 1, cx + 2, cy - 1, cy + 1, 0, 3, OLIVE_D)
    return m


def christmas_tree():
    """Layered voxel fir for the Christmas theme. Snow on the tier edges, a few small gold and
    ice-blue ornaments (no red, no violet: warm = enemies, violet = Nemesis), gold star on top."""
    m = Model("ChristmasTree", 0.2, 26)
    v = m.part("tree")
    box(v, -1, 2, 0, 4, -1, 2, DWOOD_D)
    tiers = [(3, 5.6, 1.8, 6), (8, 4.6, 1.4, 6), (13, 3.6, 1.0, 6), (18, 2.6, 0.5, 5)]
    for t, (y0, r0, r1, h) in enumerate(tiers):
        for i in range(h):
            y = y0 + i
            r = r0 - (r0 - r1) * i / (h - 1)
            ri = int(math.ceil(r))
            for x in range(-ri, ri + 1):
                for z in range(-ri, ri + 1):
                    d = math.sqrt(x * x + z * z)
                    if d > r:
                        continue
                    c = FIR_D if i == 0 or (x * 7 + z * 13 + y * 5) % 7 == 0 else FIR
                    # A light dusting of snow on the outer edge of each tier's lowest layer
                    if i == 0 and d > r - 1.0 and (x * 3 + z * 5) % 3 != 0:
                        c = SNOW
                    put(v, x, y, z, c)
        # Ornaments: single voxels on the surface, alternating gold and ice blue
        if t < 3:
            i = 2
            y = y0 + i
            r = r0 - (r0 - r1) * i / (h - 1)
            n = 5 - t
            for k in range(n):
                ang = k * 2 * math.pi / n + t * 0.7
                x, z = int(round(math.cos(ang) * (r - 0.3))), int(round(math.sin(ang) * (r - 0.3)))
                if (x, y, z) in v:
                    put(v, x, y, z, GOLD if (k + t) % 2 == 0 else ICEBLUE)
    box(v, 0, 1, 23, 24, 0, 1, FIR)
    # Star
    box(v, 0, 1, 24, 27, 0, 1, GOLD)
    put(v, -1, 25, 0, GOLD); put(v, 1, 25, 0, GOLD)
    put(v, 0, 25, -1, GOLD); put(v, 0, 25, 1, GOLD)
    return m


MODELS = [
    arjuna, kaurava_archer, kaurava_swordsman, duryodhana,
    chariot_wheel, broken_chariot, banner, torch, arrows_in_ground, rubble, temple_wall,
    lambda: arrow("ArrowPlayer", CYAN_L, WHITE, CYAN),
    lambda: arrow("ArrowEnemy", ORANGE_D, CORAL, CORAL),
    lambda: arrow("ArrowNemesis", VIOLET_D, MAGENTA, VIOLET),
    lambda: arrow("ArrowRed", RED_D, STEEL, RED),
    courtyard_wall, lambda: courtyard_wall("CourtyardWallLow", 5), corner_tower, gateway, pillar, palm,
    christmas_tree,
]


# ---------------------------------------------------------------- preview (isometric, painter's algorithm)
def render_preview(m, path, scale=None):
    from PIL import Image, ImageDraw
    vox = m.all_voxels()
    if not vox:
        return
    xs = [k[0] for k in vox]; ys = [k[1] for k in vox]; zs = [k[2] for k in vox]
    span = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)) + 1
    s = scale or max(4, int(300 / span))
    W, H = int(span * s * 2.2) + 40, int(span * s * 2.2) + 40
    img = Image.new("RGB", (W, H), (21, 24, 33))
    d = ImageDraw.Draw(img)
    cx, cy = W / 2, H * 0.55

    # Camera sits in front (+Z) and to the right (+X), looking down: we see the top, +X and +Z faces.
    def proj(x, y, z):
        return (cx + (x - z) * s * 0.87, cy - y * s + (x + z) * s * 0.5)

    def shade(h, f):
        r, g, b = int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16)
        return (int(r * f), int(g * f), int(b * f))

    occ = set(vox)
    for (x, y, z), c in sorted(vox.items(), key=lambda kv: (kv[0][0] + kv[0][2], kv[0][1])):
        col = PALETTE[c]
        if (x, y + 1, z) not in occ:
            d.polygon([proj(x, y + 1, z), proj(x + 1, y + 1, z), proj(x + 1, y + 1, z + 1), proj(x, y + 1, z + 1)], fill=shade(col, 1.0))
        if (x + 1, y, z) not in occ:
            d.polygon([proj(x + 1, y, z), proj(x + 1, y, z + 1), proj(x + 1, y + 1, z + 1), proj(x + 1, y + 1, z)], fill=shade(col, 0.72))
        if (x, y, z + 1) not in occ:
            d.polygon([proj(x, y, z + 1), proj(x + 1, y, z + 1), proj(x + 1, y + 1, z + 1), proj(x, y + 1, z + 1)], fill=shade(col, 0.86))
    img.save(path)


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    out_json = os.path.join(root, "Assets", "Resources", "Voxels")
    out_png = os.path.join(root, "Tools", "VoxelGen", "previews")
    os.makedirs(out_json, exist_ok=True)
    os.makedirs(out_png, exist_ok=True)
    for make in MODELS:
        m = make()
        with open(os.path.join(out_json, m.name + ".json"), "w") as f:
            json.dump(m.to_json(), f, separators=(",", ":"))
        try:
            render_preview(m, os.path.join(out_png, m.name + ".png"))
        except ImportError:
            pass
        print(m.name, len(m.all_voxels()), "voxels")


if __name__ == "__main__":
    main()
