#!/usr/bin/env python3
"""
Goblin servants of the First Fallen (Act 2 servants trial): gothic, faceted low poly, solid colours, in the same
style as the angel (ArtSource/fallen_angel). Writes Assets/_Wrath/Resources/Models/goblin_warrior.glb,
goblin_thurifer.glb, goblin_ossuary.glb, one preview sheet per model and a true-scale lineup with the player
and the angel into ArtSource/goblins/previews/.

    python3 ArtSource/goblins/build_goblins.py

Needs numpy + Pillow (lowpoly_kit.py, next to this file). Unity space: X right, Y up, Z forward (models face +Z),
metres, feet at y = 0. The game code (Scripts/Enemies/Goblins/GoblinRig.cs) animates the nodes by name.

Look (v2). The user's references were cartoon green goblins; WRATH wants them gothic. They are the angel's chained
servants: ash-grey corpse skin, darker hands and feet, blackened iron, the angel's crimson and gold (its colours),
glowing gold eyes and a gold brand on the chest.

  goblin_warrior   ~1.25 m, hunched, long arms, bent knees. Dark eye sockets with gold eyes, hooked nose, a grin of
                   jagged teeth and one tusk, long torn ears with iron rings, a crown of iron thorns. An iron collar
                   with a broken chain (the angel's slaves), a crimson tabard with a tattered hem and the angel's gold
                   sigil, a bone skull on the rope belt, iron pauldron, spiked bracers, clawed hands and feet.
                   Two weapons on the right arm, the code shows one: Spear (winged spear with a crimson pennant,
                   the Lancer) or Cleaver (jagged, saw-backed, rust and a gold rune, the Acolyte).
  goblin_thurifer  ~1.6 m with the mitre, the mage. Hunched old priest: a real bishop's mitre (two peaks, gold
                   orphrey and cross, lappets), a crimson cope with gold border and a gold morse, a long white beard
                   with gold rings, huge drooping torn ears, bell sleeves, long claws. Right hand: a crozier with a
                   glowing gem in the crook. Left hand: a gold censer on three chains (the blessing smoke).
  goblin_ossuary   ~3.1 m, raised from the warriors' corpses. Hunched mass with a back hump and a ridge of
                   vertebrae, an open ribcage on the belly with the angel's light inside, glowing seams held by iron
                   staples, three dead goblin heads and two small dead arms growing out of it. Left arm: fused from
                   several goblin arms, extra clawed hands. Right arm: an iron manacle with a broken chain. Head: open
                   jaw with teeth and tusks, torn ears, crown of thorns, a cracked gold halo. The warriors' weapons
                   are stuck in it (Stuck_1..3): its weak points once the thurifer is dead.

Nodes (all without rotation, the code rotates them):
  warrior:   Root > Pelvis > (Leg_L, Leg_R), Spine > (Head > Eyes, Arm_L, Arm_R > (Spear, Cleaver))
  thurifer:  Root > Pelvis (robe to the floor, feet, no Leg nodes), Spine > (Head > (Eyes, Mitre),
             Arm_L > Censer, Arm_R > (Palm, Crozier))
  ossuary:   Root > Pelvis > (Leg_L, Leg_R), Spine > (Head > (Eyes, Halo), Arm_L, Arm_R, Stuck_1..3)
"""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from lowpoly_kit import (Materials, Node, blob, tube, cone, box, torus, chain_links, spikes, loft, ring_xz,
                         extrude, lathe, sheet, teeth, export_glb, preview, load_glb, lineup)

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Wrath", "Resources", "Models"))
PREV = os.path.join(HERE, "previews")

MATS = Materials([
    ("G_Skin",      (0.14, 0.135, 0.13),  dict(roughness=0.9, emissive=(0.025, 0.024, 0.023))),
    ("G_SkinShade", (0.07, 0.065, 0.062), dict(roughness=0.92, emissive=(0.012, 0.011, 0.011))),
    ("G_SkinDark",  (0.03, 0.02, 0.02),   dict(roughness=0.95)),
    ("G_Flesh",     (0.2, 0.03, 0.03),    dict(roughness=0.8, emissive=(0.03, 0.003, 0.003))),
    ("G_Iron",      (0.05, 0.05, 0.06),   dict(metallic=0.7, roughness=0.4, emissive=(0.01, 0.01, 0.012))),
    ("G_Rust",      (0.22, 0.08, 0.03),   dict(metallic=0.3, roughness=0.8)),
    ("G_Cloth",     (0.13, 0.012, 0.02),  dict(roughness=0.95, emissive=(0.02, 0.002, 0.003))),
    ("G_ClothDark", (0.045, 0.006, 0.01), dict(roughness=0.95)),
    ("G_Rag",       (0.2, 0.17, 0.12),    dict(roughness=0.95, emissive=(0.015, 0.012, 0.008))),
    ("G_Bone",      (0.72, 0.66, 0.52),   dict(roughness=0.7, emissive=(0.05, 0.045, 0.035))),
    ("G_Wood",      (0.1, 0.05, 0.025),   dict(roughness=0.85)),
    ("G_Gold",      (0.78, 0.46, 0.09),   dict(metallic=0.85, roughness=0.32, emissive=(0.26, 0.14, 0.02))),
    ("G_Hair",      (0.75, 0.72, 0.66),   dict(roughness=0.9, emissive=(0.06, 0.055, 0.05))),
    ("G_Glow",      (1.0, 0.72, 0.25),    dict(roughness=1.0, emissive=(1.0, 0.7, 0.25), strength=6.0)),
    ("G_Incense",   (1.0, 0.86, 0.55),    dict(roughness=1.0, emissive=(1.0, 0.85, 0.5), strength=3.0)),
])
SIDES = ((1, "R"), (-1, "L"))


def V(*p): return np.array(p, dtype=float)


def frame(origin, facing, scale=1.0):
    """Local frame: T(x, y, z) = origin + scale * (x right, y up, z forward along `facing`)."""
    f = V(*facing); f /= np.linalg.norm(f)
    r = np.cross(V(0, 1, 0), f); r = r / np.linalg.norm(r) if np.linalg.norm(r) > 1e-6 else V(1, 0, 0)
    u = np.cross(f, r); o = V(*origin)
    T = lambda x, y, z: o + scale * (r * x + u * y + f * z)
    T.s = scale
    return T


def plate_normal(pts, facing):
    P = np.asarray(pts, float); n = np.cross(P[1] - P[0], P[-1] - P[0])
    return n if np.dot(n, facing) >= 0 else -n


def axis(T, x, y, z):
    """A direction in the frame (no origin, no scale)."""
    return (T(x, y, z) - T(0, 0, 0)) / T.s


# ------------------------------------------------------------------------------------------------ shared parts
def torn_ear(node, T, s, big=False, ring=True):
    """Long pointed ear with a notch torn out of the lower edge (and an iron ring). T = head frame."""
    if big:   # wide, drooping (the thurifer, the ossuary)
        pts = [(0.115, 0.07, -0.01), (0.25, 0.05, -0.06), (0.52, -0.08, -0.13), (0.43, -0.1, -0.1), (0.4, -0.075, -0.09),
               (0.36, -0.11, -0.08), (0.24, -0.12, -0.05), (0.115, -0.05, -0.01)]
    else:     # long, pointed, slightly up
        pts = [(0.115, 0.075, -0.01), (0.25, 0.09, -0.05), (0.47, 0.12, -0.1), (0.38, 0.07, -0.08), (0.355, 0.085, -0.07),
               (0.33, 0.055, -0.065), (0.22, 0.015, -0.04), (0.115, -0.04, -0.01)]
    outer = [T(s * x, y, z) for x, y, z in pts]
    face = axis(T, 0, 0.3, 1)
    extrude(node, "G_Skin", outer, plate_normal(outer, face), 0.026 * T.s)
    inner = [T(s * (0.12 + (x - 0.115) * 0.78), y * 0.78 - 0.005, z + 0.018) for x, y, z in pts[:3] + pts[-2:]]
    extrude(node, "G_SkinDark", inner, plate_normal(inner, face), 0.008 * T.s)
    if ring:
        torus(node, "G_Iron", T(s * 0.3, -0.04 if big else 0.04, -0.06), plate_normal(outer, axis(T, 0, 0, 1)),
              0.024 * T.s, 0.006 * T.s, segs=6, sides=3)


def goblin_face(head, eyes, T, dead=False, open_jaw=False, old=False):
    """Face in a head frame T (centre of the head, facing forward). eyes: node for the glowing eyes (None = dead)."""
    k = T.s
    blob(head, "G_Skin", T(0, 0, 0), 0.135 * k, 0.13 * k, 0.13 * k, n=8)
    blob(head, "G_Skin", T(0, -0.105 if open_jaw else -0.085, 0.05), 0.09 * k, 0.045 * k, 0.075 * k, n=6, k=2)    # jaw
    box(head, "G_Skin", T(0, 0.04, 0.112), (0.19 * k, 0.035 * k, 0.045 * k))                                      # brow
    for s in (1, -1):
        blob(head, "G_SkinDark", T(s * 0.052, 0.012, 0.104), 0.038 * k, 0.026 * k, 0.02 * k, n=5, k=1)
        if eyes is not None:
            blob(eyes, "G_Glow", T(s * 0.052, 0.012, 0.117), 0.022 * k, 0.014 * k, 0.012 * k, n=4, k=1)
    nose = 0.24 if old else 0.21
    cone(head, "G_Skin", T(0, 0.005, 0.12), T(0, -0.045, nose), 0.028 * k, 4)                                     # hooked nose
    cone(head, "G_Skin", T(0, -0.04, nose - 0.006), T(0, -0.068, nose - 0.022), 0.015 * k, 3)
    my = -0.1 if open_jaw else -0.09
    low = 0.045 if open_jaw else 0.022
    mouth = [T(-0.075, my + 0.012, 0.118), T(-0.03, my - 0.003, 0.132), T(0, my - 0.006, 0.134), T(0.03, my - 0.003, 0.132),
             T(0.075, my + 0.012, 0.118), T(0.04, my - low, 0.126), T(0, my - low - 0.008, 0.13), T(-0.04, my - low, 0.126)]
    extrude(head, "G_Flesh" if open_jaw else "G_SkinDark", mouth, axis(T, 0, 0, 1), 0.01 * k)
    teeth(head, "G_Bone", T(-0.055, my + 0.002, 0.136), T(0.055, my + 0.002, 0.136), 6, 0.022 * k, down=axis(T, 0, -1, 0), r=0.007 * k)
    if open_jaw:
        teeth(head, "G_Bone", T(-0.045, my - 0.05, 0.13), T(0.045, my - 0.05, 0.13), 5, 0.02 * k, down=axis(T, 0, 1, 0), r=0.007 * k)
        for s in (1, -1):
            cone(head, "G_Bone", T(s * 0.06, my - 0.04, 0.12), T(s * 0.075, my + 0.05, 0.15), 0.014 * k, 3)
    elif not dead:
        cone(head, "G_Bone", T(0.045, my - 0.02, 0.125), T(0.055, my + 0.03, 0.14), 0.01 * k, 3)                  # one tusk


def thorn_crown(head, T):
    c = T(0, 0.1, -0.01); up = axis(T, 0, 1, 0.15)
    torus(head, "G_Iron", c, up, 0.125 * T.s, 0.012 * T.s, segs=8, sides=3)
    spikes(head, "G_Iron", c, up, 0.125 * T.s, 7, 0.06 * T.s, r=0.012 * T.s)


def claw_hand(node, c, s, down=(0, -1, 0.35), size=1.0, mat="G_SkinShade", claw="G_Bone"):
    c = V(*c); d = V(*down); d /= np.linalg.norm(d)
    blob(node, mat, c, 0.042 * size, 0.05 * size, 0.045 * size, n=5, k=2)
    for dx in (-0.025, 0.0, 0.025):
        base = c + V(s * dx * size, -0.035 * size, 0.02 * size)
        cone(node, claw, base, base + d * 0.06 * size, 0.01 * size, 3)


def claw_foot(node, c, s, size=1.0):
    c = V(*c)
    blob(node, "G_SkinShade", c, 0.06 * size, 0.04 * size, 0.1 * size, n=5, k=2)
    for dx in (-0.035, 0.0, 0.035):
        base = c + V(s * dx * size, -0.015 * size, 0.085 * size)
        cone(node, "G_Bone", base, base + V(0, -0.02, 0.05) * size, 0.012 * size, 3)


def angel_sigil(node, c, facing, R=0.03):
    """The angel's mark: a gold halo with two small wings."""
    c = V(*c); f = V(*facing) / np.linalg.norm(facing)
    torus(node, "G_Gold", c, f, R, R * 0.2, segs=8, sides=3)
    for s in (1, -1):
        wing = [c + V(s * R * 1.1, R * 0.3, 0), c + V(s * R * 2.6, R * 1.0, 0), c + V(s * R * 2.2, -R * 0.1, 0), c + V(s * R * 1.1, -R * 0.5, 0)]
        extrude(node, "G_Gold", wing, f, 0.006)


# ------------------------------------------------------------------------------------------------ warrior
def build_warrior():
    root = Node("GoblinWarrior", (0, 0, 0))
    pelvis = Node("Pelvis", (0, 0.55, 0), root)
    blob(pelvis, "G_Skin", (0, 0.57, 0), 0.14, 0.09, 0.1, n=6, k=2)
    front = [(-0.13, 0.64, 0.11), (0.13, 0.64, 0.11), (0.12, 0.44, 0.135), (0.09, 0.37, 0.145), (0.06, 0.41, 0.14), (0.035, 0.3, 0.155),
             (0.0, 0.35, 0.15), (-0.03, 0.27, 0.16), (-0.06, 0.37, 0.145), (-0.1, 0.32, 0.15), (-0.12, 0.44, 0.135)]
    extrude(pelvis, "G_Cloth", front, (0, 0.15, 1), 0.014)
    angel_sigil(pelvis, (0, 0.535, 0.147), (0, 0.15, 1), 0.028)
    back = [(-0.13, 0.64, -0.11), (0.13, 0.64, -0.11), (0.11, 0.4, -0.13), (0.05, 0.34, -0.135), (0.0, 0.38, -0.13), (-0.06, 0.31, -0.14), (-0.12, 0.42, -0.13)]
    extrude(pelvis, "G_Cloth", back, (0, 0, -1), 0.014)
    torus(pelvis, "G_Rag", (0, 0.635, 0.005), (0, 1, 0.1), 0.145, 0.018, segs=8, sides=3)
    blob(pelvis, "G_Bone", (0.11, 0.6, 0.135), 0.03, 0.032, 0.028, n=5, k=2)                                     # skull trinket
    for dx in (0.1, 0.12):
        blob(pelvis, "G_SkinDark", (dx, 0.605, 0.16), 0.008, 0.008, 0.006, n=4, k=1)
    for s, side in SIDES:
        leg = Node("Leg_" + side, (s * 0.11, 0.55, 0), pelvis)
        tube(leg, "G_Skin", [(s * 0.11, 0.55, 0), (s * 0.15, 0.32, 0.1)], [0.068, 0.055], 6)
        tube(leg, "G_Skin", [(s * 0.15, 0.32, 0.1), (s * 0.135, 0.1, -0.01)], [0.05, 0.04], 5)
        blob(leg, "G_SkinShade", (s * 0.152, 0.322, 0.13), 0.042, 0.042, 0.03, n=5, k=2)
        tube(leg, "G_Rag", [(s * 0.148, 0.26, 0.075), (s * 0.135, 0.08, -0.01)], [0.056, 0.05], 5)
        claw_foot(leg, (s * 0.135, 0.045, 0.04), s)
    spine = Node("Spine", (0, 0.62, 0), pelvis)
    loft(spine, "G_Skin", [ring_xz((0, 0.6, 0), 0.13, 0.095, 8), ring_xz((0, 0.73, 0.03), 0.155, 0.105, 8, push={4: (0, 0, -0.03)}),
                           ring_xz((0, 0.85, 0.08), 0.185, 0.12, 8, push={4: (0, 0.02, -0.06), 3: (0, 0.01, -0.03), 5: (0, 0.01, -0.03)}),
                           ring_xz((0, 0.93, 0.13), 0.19, 0.105, 8, push={4: (0, 0, -0.05)}), ring_xz((0, 0.98, 0.17), 0.075, 0.065, 8)])
    extrude(spine, "G_Glow", [(0, 0.835, 0.178), (0.028, 0.8, 0.172), (0, 0.765, 0.165), (-0.028, 0.8, 0.172)], (0, 0.3, 1), 0.01)   # brand
    torus(spine, "G_Iron", (0, 0.955, 0.165), (0, 1, 0.45), 0.09, 0.02, segs=8, sides=3)                         # slave collar
    chain_links(spine, "G_Iron", (0.0, 0.925, 0.245), (0.03, 0.77, 0.24), 3, 0.022, 0.006)                        # broken chain
    blob(spine, "G_Iron", (-0.2, 0.96, 0.1), 0.1, 0.055, 0.1, n=6, k=2)                                          # pauldron
    spikes(spine, "G_Iron", (-0.2, 0.995, 0.1), (0, 1, 0), 0.07, 3, 0.05)
    tube(spine, "G_Rag", [(-0.17, 0.95, -0.02), (0.12, 0.64, -0.1)], [0.018, 0.018], 4)                          # strap (back)
    # torn crimson half-cape on the back (the angel's colour), ragged hem
    cape_angles = np.linspace(112, 248, 9)
    hem = (0.0, 0.07, -0.02, 0.05, -0.04, 0.08, 0.0, 0.05, -0.02)
    rows = [[(np.sin(np.radians(a)) * 0.2, 0.965, 0.1 + np.cos(np.radians(a)) * 0.145) for a in cape_angles],
            [(np.sin(np.radians(a)) * 0.215, 0.78, 0.0 + np.cos(np.radians(a)) * 0.175) for a in cape_angles],
            [(np.sin(np.radians(a)) * 0.205, 0.52 + hem[i], -0.02 + np.cos(np.radians(a)) * 0.18) for i, a in enumerate(cape_angles)]]
    sheet(spine, "G_Cloth", rows, "G_ClothDark")
    head = Node("Head", (0, 0.97, 0.17), spine)
    eyes = Node("Eyes", (0, 1.095, 0.36), head)
    T = frame((0, 1.08, 0.24), (0, 0, 1))
    goblin_face(head, eyes, T)
    for s, _ in SIDES: torn_ear(head, T, s)
    thorn_crown(head, T)
    rarm = None
    for s, side in SIDES:
        arm = Node("Arm_" + side, (s * 0.2, 0.93, 0.12), spine)
        tube(arm, "G_Skin", [(s * 0.2, 0.93, 0.12), (s * 0.29, 0.72, 0.16)], [0.05, 0.042], 5)
        tube(arm, "G_Skin", [(s * 0.29, 0.72, 0.16), (s * 0.31, 0.5, 0.21)], [0.042, 0.035], 5)
        blob(arm, "G_SkinShade", (s * 0.292, 0.72, 0.16), 0.045, 0.04, 0.04, n=5, k=1)
        tube(arm, "G_Iron", [(s * 0.296, 0.68, 0.17), (s * 0.308, 0.54, 0.205)], [0.052, 0.048], 5)
        for y in (0.66, 0.6):
            cone(arm, "G_Iron", (s * 0.335, y, 0.18), (s * 0.39, y + 0.02, 0.17), 0.012, 3)
        claw_hand(arm, (s * 0.312, 0.45, 0.22), s)
        if s == 1: rarm = arm
    hand = (0.312, 0.45, 0.22); x, z = hand[0], hand[2]
    spear = Node("Spear", hand, rarm)
    tube(spear, "G_Wood", [(x, 0.08, z), (x, 1.6, z)], [0.017, 0.017], 4)
    torus(spear, "G_Iron", (x, 1.585, z), (0, 1, 0), 0.024, 0.008, segs=6, sides=3)
    extrude(spear, "G_Iron", [(x, 1.6, z), (x, 1.67, z + 0.04), (x, 1.86, z), (x, 1.67, z - 0.04)], (1, 0, 0), 0.02)     # leaf blade
    for s in (1, -1):
        extrude(spear, "G_Iron", [(x, 1.585, z + s * 0.01), (x, 1.56, z + s * 0.075), (x, 1.54, z + s * 0.015)], (1, 0, 0), 0.012)   # wings
    pennant = [(x + 0.003, 1.52, z - 0.01), (x + 0.003, 1.5, z - 0.24), (x + 0.003, 1.45, z - 0.18), (x + 0.003, 1.39, z - 0.235), (x + 0.003, 1.4, z - 0.01)]
    extrude(spear, "G_Cloth", pennant, (1, 0, 0), 0.008)
    angel_sigil(spear, (x + 0.009, 1.455, z - 0.1), (1, 0, 0), 0.018)
    tube(spear, "G_Rag", [(x, 0.42, z), (x, 0.5, z)], [0.022, 0.022], 4)
    cleaver = Node("Cleaver", hand, rarm)
    tube(cleaver, "G_Wood", [(x, 0.4, z), (x, 0.6, z)], [0.02, 0.02], 4)
    blob(cleaver, "G_Iron", (x, 0.39, z), 0.026, 0.02, 0.026, n=4, k=1)
    box(cleaver, "G_Iron", (x, 0.605, z), (0.03, 0.024, 0.11))
    blade = [(x, 0.61, z - 0.015), (x, 0.75, z - 0.03), (x, 0.78, z - 0.015), (x, 0.83, z - 0.03), (x, 0.88, z - 0.015), (x, 0.95, z - 0.03),
             (x, 1.06, z - 0.02), (x, 1.12, z + 0.08), (x, 1.03, z + 0.11), (x, 0.9, z + 0.09), (x, 0.75, z + 0.06), (x, 0.61, z + 0.03)]
    extrude(cleaver, "G_Iron", blade, (1, 0, 0), 0.016)
    extrude(cleaver, "G_Rust", [(x + 0.01, 0.95, z + 0.085), (x + 0.01, 1.04, z + 0.1), (x + 0.01, 1.0, z + 0.06), (x + 0.01, 0.9, z + 0.07)], (1, 0, 0), 0.004)
    extrude(cleaver, "G_Gold", [(x + 0.01, 0.8, z + 0.0), (x + 0.01, 0.83, z + 0.015), (x + 0.01, 0.86, z + 0.0), (x + 0.01, 0.83, z - 0.008)], (1, 0, 0), 0.004)
    return root


# ------------------------------------------------------------------------------------------------ thurifer
def build_thurifer():
    root = Node("GoblinThurifer", (0, 0, 0))
    pelvis = Node("Pelvis", (0, 0.55, 0), root)
    loft(pelvis, "G_Cloth", [ring_xz((0, 0.64, 0.03), 0.17, 0.13, 10), ring_xz((0, 0.42, 0.02), 0.23, 0.18, 10),
                             ring_xz((0, 0.2, 0.0), 0.28, 0.22, 10), ring_xz((0, 0.05, -0.01), 0.32, 0.26, 10)], cap0=False)
    loft(pelvis, "G_Gold", [ring_xz((0, 0.11, -0.005), 0.306, 0.246, 10), ring_xz((0, 0.05, -0.01), 0.325, 0.265, 10)], cap0=False, cap1=False)
    for s in (1, -1):
        strip = [(s * 0.035, 0.62, 0.165), (s * 0.075, 0.62, 0.16), (s * 0.1, 0.1, 0.26), (s * 0.055, 0.1, 0.27)]
        extrude(pelvis, "G_Gold", strip, (0, 0.2, 1), 0.01)
        claw_foot(pelvis, (s * 0.1, 0.035, 0.22), s, 0.9)
    spine = Node("Spine", (0, 0.62, 0), pelvis)
    loft(spine, "G_Cloth", [ring_xz((0, 0.6, 0.02), 0.15, 0.11, 8), ring_xz((0, 0.74, 0.04), 0.17, 0.115, 8, push={4: (0, 0, -0.03)}),
                            ring_xz((0, 0.86, 0.08), 0.195, 0.125, 8, push={4: (0, 0.02, -0.06)}),
                            ring_xz((0, 0.94, 0.13), 0.19, 0.11, 8, push={4: (0, 0, -0.05)}), ring_xz((0, 0.99, 0.17), 0.08, 0.07, 8)])
    # cope: crimson cape from the shoulders to the floor, gold border, dark lining
    rows = [(0.97, 0.22, 0.15, 0.12), (0.76, 0.28, 0.21, 0.03), (0.45, 0.33, 0.27, -0.04), (0.12, 0.37, 0.31, -0.08)]
    angles = np.linspace(65, 295, 10)
    def ring_pts(y, rx, rz, zc, angs, grow=1.0):
        return [(np.sin(np.radians(a)) * rx * grow, y, zc + np.cos(np.radians(a)) * rz * grow) for a in angs]
    sheet(spine, "G_Cloth", [ring_pts(*r, angles) for r in rows], "G_ClothDark")
    for a0, a1 in ((angles[0], angles[0] + 8), (angles[-1] - 8, angles[-1])):
        sheet(spine, "G_Gold", [ring_pts(*r, (a0, a1), 1.01) for r in rows])
    sheet(spine, "G_Gold", [ring_pts(0.18, 0.365, 0.305, -0.075, angles, 1.01), ring_pts(0.12, 0.372, 0.312, -0.08, angles, 1.01)])
    blob(spine, "G_Gold", (0, 0.9, 0.2), 0.05, 0.05, 0.02, n=8, k=1)                                            # morse
    blob(spine, "G_Glow", (0, 0.9, 0.218), 0.018, 0.018, 0.01, n=4, k=1)
    for s in (1, -1):                                                                                          # stole
        extrude(spine, "G_Gold", [(s * 0.03, 0.86, 0.2), (s * 0.07, 0.86, 0.195), (s * 0.075, 0.62, 0.14), (s * 0.04, 0.62, 0.145)], (0, 0.3, 1), 0.01)
    head = Node("Head", (0, 0.98, 0.17), spine)
    eyes = Node("Eyes", (0, 1.105, 0.37), head)
    T = frame((0, 1.09, 0.245), (0, 0, 1))
    goblin_face(head, eyes, T, old=True)
    for s, _ in SIDES: torn_ear(head, T, s, big=True)
    loft(head, "G_Hair", [ring_xz((0, 1.0, 0.31), 0.085, 0.045, 6), ring_xz((0, 0.9, 0.33), 0.1, 0.05, 6), ring_xz((0, 0.78, 0.335), 0.08, 0.042, 6),
                          ring_xz((0, 0.68, 0.33), 0.05, 0.03, 6), (0, 0.58, 0.32)])
    for y, r in ((0.86, 0.1), (0.73, 0.068)):
        torus(head, "G_Gold", (0, y, 0.335), (0, 1, 0.1), r, 0.012, segs=8, sides=3)
    for s in (1, -1):                                                                                          # moustache, wild hair
        extrude(head, "G_Hair", [(s * 0.015, 1.03, 0.375), (s * 0.06, 1.035, 0.36), (s * 0.13, 0.96, 0.33), (s * 0.05, 1.01, 0.365)], (0, 0.2, 1), 0.012)
        extrude(head, "G_Hair", [(s * 0.1, 1.14, 0.17), (s * 0.19, 0.92, 0.1), (s * 0.13, 0.95, 0.12), (s * 0.08, 1.05, 0.15)], (s, 0, -0.4), 0.02)
    mitre = Node("Mitre", (0, 1.18, 0.23), head)
    fr = [(-0.12, 1.17, 0.29), (0.12, 1.17, 0.29), (0.13, 1.33, 0.27), (0.0, 1.53, 0.22), (-0.13, 1.33, 0.27)]
    bk = [(-0.12, 1.17, 0.15), (0.12, 1.17, 0.15), (0.12, 1.32, 0.15), (0.0, 1.49, 0.17), (-0.12, 1.32, 0.15)]
    extrude(mitre, "G_Cloth", fr, (0, 0.25, 1), 0.02, side_mat="G_Gold")
    extrude(mitre, "G_Cloth", bk, (0, 0.1, -1), 0.02, side_mat="G_Gold")
    for s in (1, -1):
        sheet(mitre, "G_Cloth", [[(s * 0.12, 1.17, 0.29), (s * 0.12, 1.17, 0.15)], [(s * 0.13, 1.33, 0.27), (s * 0.12, 1.32, 0.15)]], "G_ClothDark")
    torus(mitre, "G_Gold", (0, 1.18, 0.22), (0, 1, 0), 0.13, 0.016, segs=8, sides=3)
    extrude(mitre, "G_Gold", [(-0.018, 1.19, 0.302), (0.018, 1.19, 0.302), (0.018, 1.44, 0.257), (-0.018, 1.44, 0.257)], (0, 0.25, 1), 0.006)
    extrude(mitre, "G_Gold", [(-0.11, 1.205, 0.302), (0.11, 1.205, 0.302), (0.11, 1.235, 0.296), (-0.11, 1.235, 0.296)], (0, 0.25, 1), 0.006)
    cross = [(-0.012, 1.37, 0.27), (0.012, 1.37, 0.27), (0.012, 1.4, 0.264), (0.04, 1.4, 0.264), (0.04, 1.42, 0.26), (0.012, 1.42, 0.26),
             (0.012, 1.46, 0.252), (-0.012, 1.46, 0.252), (-0.012, 1.42, 0.26), (-0.04, 1.42, 0.26), (-0.04, 1.4, 0.264), (-0.012, 1.4, 0.264)]
    extrude(mitre, "G_Gold", [(px, py, pz + 0.012) for px, py, pz in cross], (0, 0.25, 1), 0.008)
    for s in (1, -1):                                                                                          # lappets
        sheet(mitre, "G_Cloth", [[(s * 0.04, 1.17, 0.145), (s * 0.085, 1.17, 0.145)], [(s * 0.06, 1.02, 0.09), (s * 0.105, 1.02, 0.09)],
                                 [(s * 0.08, 0.86, 0.04), (s * 0.125, 0.86, 0.04)]], "G_ClothDark")
        sheet(mitre, "G_Gold", [[(s * 0.08, 0.875, 0.045), (s * 0.125, 0.875, 0.045)], [(s * 0.082, 0.84, 0.035), (s * 0.128, 0.84, 0.035)]])
    left = right = None
    for s, side in SIDES:
        arm = Node("Arm_" + side, (s * 0.2, 0.93, 0.12), spine)
        tube(arm, "G_SkinShade", [(s * 0.2, 0.93, 0.12), (s * 0.29, 0.72, 0.16), (s * 0.31, 0.5, 0.21)], [0.04, 0.034, 0.03], 5)
        loft(arm, "G_Cloth", [ring_xz((s * 0.205, 0.95, 0.12), 0.07, 0.07, 6), ring_xz((s * 0.27, 0.76, 0.16), 0.085, 0.085, 6),
                              ring_xz((s * 0.305, 0.58, 0.21), 0.115, 0.115, 6)], cap1=False)
        torus(arm, "G_Gold", (s * 0.305, 0.58, 0.21), (0, 1, 0), 0.115, 0.013, segs=6, sides=3)
        claw_hand(arm, (s * 0.312, 0.45, 0.22), s, size=0.95)
        if s == 1: right = arm
        else: left = arm
    hx, hz = -0.312, 0.22
    censer = Node("Censer", (hx, 0.45, hz), left)
    torus(censer, "G_Gold", (hx, 0.44, hz + 0.01), (0, 1, 0), 0.025, 0.006, segs=6, sides=3)
    for dx, dz in ((0.035, 0.02), (-0.035, 0.02), (0.0, -0.035)):
        chain_links(censer, "G_Gold", (hx, 0.43, hz + 0.01), (hx + dx, 0.24, hz + 0.02 + dz), 4, 0.012, 0.004)
    lathe(censer, "G_Gold", (hx, 0.05, hz + 0.02), [(0.0, 0.0), (0.03, 0.01), (0.06, 0.05), (0.062, 0.09)], sides=8)
    torus(censer, "G_Incense", (hx, 0.1, hz + 0.02), (0, 1, 0), 0.06, 0.014, segs=8, sides=3)
    lathe(censer, "G_Gold", (hx, 0.11, hz + 0.02), [(0.058, 0.0), (0.052, 0.035), (0.03, 0.07), (0.012, 0.1), (0.0, 0.12)], sides=8)
    extrude(censer, "G_Gold", [(hx - 0.008, 0.23, hz + 0.02), (hx + 0.008, 0.23, hz + 0.02), (hx + 0.008, 0.27, hz + 0.02), (hx - 0.008, 0.27, hz + 0.02)], (0, 0, 1), 0.008)
    extrude(censer, "G_Gold", [(hx - 0.022, 0.252, hz + 0.02), (hx + 0.022, 0.252, hz + 0.02), (hx + 0.022, 0.262, hz + 0.02), (hx - 0.022, 0.262, hz + 0.02)], (0, 0, 1), 0.008)
    px, pz = 0.312, 0.22
    palm = Node("Palm", (px, 0.47, pz + 0.02), right)
    blob(palm, "G_Glow", (px, 0.47, pz + 0.045), 0.03, 0.03, 0.018, n=4, k=1)
    crozier = Node("Crozier", (px, 0.45, pz), right)
    tube(crozier, "G_Wood", [(px, 0.0, pz), (px, 1.52, pz)], [0.016, 0.016], 4)
    for y in (0.62, 1.1, 1.52):
        blob(crozier, "G_Gold", (px, y, pz), 0.03, 0.026, 0.03, n=6, k=1)
    torus(crozier, "G_Gold", (px, 1.63, pz + 0.055), (1, 0, 0), 0.075, 0.016, segs=10, sides=4, a0=-100, a1=190)
    cone(crozier, "G_Gold", (px, 1.585, pz + 0.12), (px, 1.56, pz + 0.085), 0.016, 3)
    blob(crozier, "G_Glow", (px, 1.63, pz + 0.055), 0.026, 0.026, 0.026, n=5, k=2)
    return root


# ------------------------------------------------------------------------------------------------ ossuary
def build_ossuary():
    root = Node("GoblinOssuary", (0, 0, 0))
    pelvis = Node("Pelvis", (0, 1.2, 0), root)
    blob(pelvis, "G_Skin", (0, 1.25, 0), 0.5, 0.28, 0.38, n=8, k=2)
    extrude(pelvis, "G_Cloth", [(-0.42, 1.3, 0.37), (0.42, 1.3, 0.37), (0.36, 0.95, 0.42), (0.25, 0.8, 0.43), (0.18, 0.9, 0.43), (0.08, 0.7, 0.44),
                                (0.0, 0.82, 0.44), (-0.1, 0.66, 0.45), (-0.18, 0.84, 0.44), (-0.3, 0.75, 0.43), (-0.4, 0.98, 0.41)], (0, 0.1, 1), 0.035)
    extrude(pelvis, "G_Cloth", [(-0.42, 1.3, -0.37), (0.42, 1.3, -0.37), (0.34, 0.85, -0.42), (0.15, 0.75, -0.43), (0.0, 0.9, -0.42),
                                (-0.2, 0.7, -0.43), (-0.38, 0.92, -0.41)], (0, 0, -1), 0.035)
    torus(pelvis, "G_Iron", (0, 1.4, 0.02), (0, 1, 0.1), 0.5, 0.03, segs=10, sides=3)
    chain_links(pelvis, "G_Iron", (0.3, 1.37, 0.36), (0.36, 0.95, 0.42), 4, 0.05, 0.014)
    for s, side in SIDES:
        leg = Node("Leg_" + side, (s * 0.38, 1.2, 0), pelvis)
        tube(leg, "G_Skin", [(s * 0.38, 1.2, 0), (s * 0.48, 0.68, 0.2)], [0.24, 0.19], 7)
        tube(leg, "G_Skin", [(s * 0.48, 0.68, 0.2), (s * 0.44, 0.14, -0.02)], [0.18, 0.15], 6)
        blob(leg, "G_SkinShade", (s * 0.485, 0.69, 0.32), 0.14, 0.13, 0.1, n=6, k=2)
        tube(leg, "G_Rag", [(s * 0.475, 0.55, 0.15), (s * 0.44, 0.14, -0.02)], [0.19, 0.17], 6)
        claw_foot(leg, (s * 0.44, 0.09, 0.08), s, 2.6)
    spine = Node("Spine", (0, 1.35, 0), pelvis)
    loft(spine, "G_Skin", [ring_xz((0, 1.35, 0), 0.5, 0.36, 10),
                           ring_xz((0, 1.75, 0.06), 0.74, 0.52, 10, push={5: (0, 0.05, -0.1)}),
                           ring_xz((0, 2.15, 0.18), 0.92, 0.62, 10, push={5: (0, 0.12, -0.22), 4: (0, 0.08, -0.12), 6: (0, 0.08, -0.12), 2: (0.06, 0.05, 0)}),
                           ring_xz((0, 2.45, 0.36), 0.62, 0.48, 10, push={5: (0, 0.1, -0.15)}),
                           ring_xz((0, 2.55, 0.5), 0.28, 0.24, 10)])
    for (c, r), mat in zip((((-0.55, 2.15, 0.45), 0.27), ((0.62, 1.75, 0.35), 0.24), ((-0.38, 1.6, -0.36), 0.26), ((0.56, 2.32, -0.32), 0.3),
                            ((-0.78, 1.95, -0.1), 0.23), ((0.35, 2.5, 0.25), 0.2), ((-0.2, 2.35, -0.55), 0.22)),
                           ("G_Skin", "G_SkinShade", "G_Skin", "G_SkinShade", "G_Skin", "G_SkinShade", "G_Skin")):
        blob(spine, mat, c, r, r * 0.85, r * 0.9, n=6, k=2, phase=17 * c[0])
    # open ribcage on the belly, the angel's light inside
    extrude(spine, "G_Flesh", [(0.0, 2.08, 0.71), (0.2, 2.02, 0.7), (0.28, 1.84, 0.66), (0.22, 1.62, 0.6), (0.0, 1.56, 0.58),
                               (-0.22, 1.62, 0.6), (-0.28, 1.84, 0.66), (-0.2, 2.02, 0.7)], (0, -0.12, 1), 0.06)
    blob(spine, "G_Incense", (0.0, 1.83, 0.69), 0.13, 0.11, 0.05, n=6, k=2)
    for y, w, zc in ((1.66, 0.25, 0.6), (1.78, 0.29, 0.64), (1.9, 0.3, 0.67), (2.02, 0.26, 0.7)):
        pts = [(np.sin(np.radians(a)) * w, y + abs(a) / 900.0, zc + 0.06 - (abs(a) / 70.0) ** 2 * 0.12) for a in (-75, -40, 0, 40, 75)]
        tube(spine, "G_Bone", pts, [0.03, 0.033, 0.03, 0.033, 0.03], 4)
    tube(spine, "G_Bone", [(0.0, 2.08, 0.73), (0.0, 1.6, 0.64)], [0.035, 0.03], 4)                                  # sternum
    for p, d in (((0, 1.62, -0.48), (0, 0.2, -1)), ((0, 1.85, -0.58), (0, 0.3, -1)), ((0, 2.08, -0.66), (0, 0.5, -1)),   # vertebrae
                 ((0, 2.3, -0.62), (0, 0.8, -1)), ((0, 2.5, -0.45), (0, 1, -0.6)), ((0, 2.62, -0.25), (0, 1, -0.2))):
        p = V(*p); d = V(*d) / np.linalg.norm(d)
        cone(spine, "G_Bone", p, p + d * 0.22, 0.055, 4)
    for pts in ([(-0.32, 1.5, 0.45), (-0.38, 1.78, 0.58), (-0.42, 2.05, 0.66), (-0.3, 2.32, 0.7)],                     # seams + staples
                [(0.36, 1.52, 0.43), (0.44, 1.95, 0.55), (0.4, 2.28, 0.66)],
                [(0.2, 1.5, -0.4), (0.38, 1.9, -0.5), (0.25, 2.3, -0.5)]):
        tube(spine, "G_Glow", pts, [0.022] * len(pts), 3)
        for a, b in zip(pts, pts[1:]):
            box(spine, "G_Iron", (V(*a) + V(*b)) / 2, (0.13, 0.025, 0.025), rot_y=0.4)
    # the dead it was made from: three goblin heads, two small arms, a leg out of the hump
    for c, facing, sc in (((-0.66, 2.42, 0.1), (-0.5, 0.25, 1), 0.85), ((0.5, 2.02, -0.6), (0.3, 0.1, -1), 0.85), ((0.66, 1.55, 0.42), (0.7, -0.1, 1), 0.75)):
        T = frame(c, facing, sc)
        goblin_face(spine, None, T, dead=True, open_jaw=True)
        torn_ear(spine, T, 1, big=True, ring=False)
    for pts, hand in (([(0.82, 1.75, 0.08), (0.95, 1.45, 0.15), (0.93, 1.2, 0.22)], (0.93, 1.15, 0.23)),
                      ([(-0.45, 1.75, -0.5), (-0.6, 1.5, -0.62), (-0.62, 1.25, -0.6)], (-0.62, 1.2, -0.6))):
        tube(spine, "G_Skin", pts, [0.05, 0.045, 0.04], 5)
        claw_hand(spine, hand, 1 if hand[0] > 0 else -1)
    tube(spine, "G_Skin", [(-0.3, 2.15, -0.6), (-0.45, 2.45, -0.88)], [0.06, 0.05], 5)
    claw_foot(spine, (-0.47, 2.5, -0.93), -1)
    extrude(spine, "G_Cloth", [(-0.75, 2.42, 0.12), (-0.45, 2.5, 0.3), (-0.5, 2.0, 0.5), (-0.6, 2.12, 0.42), (-0.7, 1.95, 0.38), (-0.8, 2.1, 0.2)], (-0.6, 0.3, 1), 0.03)
    torus(spine, "G_Iron", (0.0, 1.98, 0.1), (0.18, 1, 0.12), 0.86, 0.03, segs=12, sides=3)
    # head: a goblin skull-face with an open jaw
    head = Node("Head", (0, 2.5, 0.65), spine)
    eyes = Node("Eyes", (0, 2.63, 1.04), head)
    T = frame((0, 2.62, 0.84), (0, -0.1, 1), 1.85)
    goblin_face(head, eyes, T, open_jaw=True)
    for s, _ in SIDES: torn_ear(head, T, s, big=True)
    thorn_crown(head, T)
    halo = Node("Halo", (0, 3.05, 0.72), head)
    torus(halo, "G_Gold", (0, 3.05, 0.72), (0, 1, 0.25), 0.34, 0.028, segs=10, sides=4, a0=25, a1=300)
    extrude(halo, "G_Gold", [(0.27, 3.12, 0.62), (0.34, 3.18, 0.6), (0.31, 3.07, 0.64)], (0, 0.2, 1), 0.03)
    # arms: left fused from several goblin arms, right in an iron manacle with a broken chain
    larm = Node("Arm_L", (-0.92, 2.3, 0.2), spine)
    tube(larm, "G_Skin", [(-0.92, 2.3, 0.2), (-1.15, 1.75, 0.38), (-1.1, 1.15, 0.55)], [0.3, 0.25, 0.21], 7)
    for pts, hand in (([(-0.82, 2.18, 0.42), (-0.98, 1.7, 0.6), (-0.98, 1.32, 0.74)], (-0.98, 1.27, 0.77)),
                      ([(-1.05, 2.12, -0.02), (-1.32, 1.62, 0.12), (-1.3, 1.22, 0.28)], (-1.3, 1.17, 0.3))):
        tube(larm, "G_SkinShade", pts, [0.1, 0.08, 0.065], 5)
        claw_hand(larm, hand, -1, size=1.4)
    blob(larm, "G_Skin", (-1.08, 1.0, 0.6), 0.29, 0.27, 0.29, n=7, k=2)
    for dx in (-0.12, 0.0, 0.12):
        cone(larm, "G_Bone", (-1.08 + dx, 0.95, 0.83), (-1.08 + dx * 1.2, 0.84, 0.98), 0.035, 3)
    rarm = Node("Arm_R", (0.92, 2.3, 0.2), spine)
    tube(rarm, "G_Skin", [(0.92, 2.3, 0.2), (1.12, 1.75, 0.36), (1.08, 1.15, 0.52)], [0.28, 0.23, 0.2], 7)
    blob(rarm, "G_SkinShade", (1.13, 1.76, 0.37), 0.22, 0.2, 0.2, n=6, k=2)
    torus(rarm, "G_Iron", (1.09, 1.3, 0.49), (-0.04, 1, 0.27), 0.25, 0.055, segs=8, sides=4)
    chain_links(rarm, "G_Iron", (1.2, 1.25, 0.62), (1.24, 0.62, 0.68), 5, 0.05, 0.014)
    blob(rarm, "G_Skin", (1.06, 1.0, 0.57), 0.26, 0.24, 0.26, n=7, k=2)
    for dx in (-0.1, 0.0, 0.1):
        cone(rarm, "G_Bone", (1.06 + dx, 0.95, 0.78), (1.06 + dx * 1.2, 0.85, 0.92), 0.032, 3)
    # the warriors' weapons stuck in it: weak points
    stuck = Node("Stuck_1", (-0.3, 2.25, -0.5), spine)                                                  # spear in the hump
    tube(stuck, "G_Wood", [(-0.22, 2.12, -0.32), (-0.58, 2.9, -1.2)], [0.025, 0.025], 4)
    extrude(stuck, "G_Cloth", [(-0.5, 2.75, -1.05), (-0.62, 2.62, -1.25), (-0.56, 2.56, -1.12), (-0.6, 2.47, -1.2), (-0.47, 2.6, -1.0)], (1, 0, 0.3), 0.01)
    torus(stuck, "G_Glow", (-0.3, 2.25, -0.5), (-0.36, 0.78, -0.88), 0.08, 0.02, segs=6, sides=3)
    stuck = Node("Stuck_2", (0.6, 2.55, 0.15), spine)                                                   # cleaver in the shoulder
    tube(stuck, "G_Wood", [(0.62, 2.62, 0.15), (0.78, 2.98, 0.1)], [0.025, 0.025], 4)
    extrude(stuck, "G_Iron", [(0.52, 2.42, 0.15), (0.6, 2.42, 0.15), (0.62, 2.48, 0.15), (0.66, 2.46, 0.15), (0.72, 2.66, 0.15), (0.57, 2.72, 0.15)], (0, 0, 1), 0.025)
    torus(stuck, "G_Glow", (0.6, 2.55, 0.15), (0.4, 0.9, -0.1), 0.09, 0.02, segs=6, sides=3)
    stuck = Node("Stuck_3", (-0.78, 1.75, 0.2), spine)                                                  # spear through the side
    tube(stuck, "G_Wood", [(-0.4, 1.76, 0.3), (-1.45, 1.6, 0.0)], [0.025, 0.025], 4)
    extrude(stuck, "G_Iron", [(-1.45, 1.6, 0.0), (-1.55, 1.62, -0.03), (-1.72, 1.57, -0.06), (-1.55, 1.56, -0.03)], (0, 1, 0.2), 0.02)
    torus(stuck, "G_Glow", (-0.78, 1.75, 0.2), (-1, -0.15, -0.28), 0.08, 0.02, segs=6, sides=3)
    return root


def main():
    os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
    built = []
    for name, build in (("goblin_warrior", build_warrior), ("goblin_thurifer", build_thurifer), ("goblin_ossuary", build_ossuary)):
        root = build()
        tris = export_glb(root, os.path.join(OUT, name + ".glb"), MATS, generator="WRATH build_goblins.py")
        built.append(root)
        if name == "goblin_warrior":   # the game shows one weapon: one sheet per variant
            arm = root.find("Arm_R")
            for show, hide, label in (("Spear", "Cleaver", "lancer"), ("Cleaver", "Spear", "acolyte")):
                hidden = root.find(hide); arm.children.remove(hidden)
                preview(root, MATS, os.path.join(PREV, f"{name}_{label}.png"), label=f"{name} ({label})  {tris} tris")
                arm.children.append(hidden)
        else:
            preview(root, MATS, os.path.join(PREV, name + ".png"), label=f"{name}  {tris} tris")
        print(f"{name}.glb  {tris} tris")
    # true scale next to the player (1.9 m) and the angel, for the art direction
    pm = Materials([("P", (0.25, 0.3, 0.45))]); player = Node("player", (0, 0, 0))
    tube(player, "P", [(0, 0.1, 0), (0, 1.0, 0), (0, 1.65, 0)], [0.25, 0.3, 0.2], 6); blob(player, "P", (0, 1.75, 0), 0.13, 0.15, 0.13)
    warrior = built[0]; arm = warrior.find("Arm_R"); cleaver = warrior.find("Cleaver"); arm.children.remove(cleaver)
    items = [(player, pm, "player 1.9 m"), (warrior, MATS, "lancer"), (built[1], MATS, "thurifer"), (built[2], MATS, "ossuary")]
    angel = os.path.join(OUT, "fallen_angel.glb")
    if os.path.exists(angel):
        r, m = load_glb(angel); items.append((r, m, "the first fallen"))
    lineup(items, os.path.join(PREV, "lineup.png"), label="true scale")
    arm.children.append(cleaver)


if __name__ == "__main__":
    main()
