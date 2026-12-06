#!/usr/bin/env python3
"""
Goblin servants of the First Fallen (Act 2 servants trial): gothic, PS1-style low poly, faceted, solid colours.
Writes Assets/_Wrath/Resources/Models/goblin_warrior.glb, goblin_thurifer.glb, goblin_ossuary.glb
and a preview sheet per model into ArtSource/goblins/previews/.

    python3 ArtSource/goblins/build_goblins.py

Needs numpy + Pillow (lowpoly_kit.py, next to this file). Unity space: X right, Y up, Z forward (models face +Z),
metres, feet at y = 0. The game code (Scripts/Enemies/Goblins/GoblinRig.cs) animates the nodes by name.

Look (the user's references were cartoon green goblins; WRATH wants them gothic): ash-grey corpse skin, blackened
iron, dark crimson rags of a penitent order, bone, and the angel's gold glowing in their eyes and in the brand on
their chest: they are the First Fallen's servants.

  goblin_warrior   1.3 m. Bald, huge pointed ears with iron rings, a crown of iron thorns, one tusk, iron pauldron
                   and spiked bracers, crimson loincloth, rag-wrapped feet. Two weapons on the right arm, the code
                   shows one: Spear (Lancer) or Cleaver (Acolyte).
  goblin_thurifer  1.35 m, the mage. Even bigger drooping ears, a long white beard, a tall broken mitre with a gold
                   band, a crimson robe with gold trim and stole, bell sleeves. Left hand: a gold censer on a chain
                   (the blessing smoke). Right palm glows when he casts. He never attacks.
  goblin_ossuary   3.1 m, raised from the warriors' corpses. Hunched mass of fused bodies with glowing seams, two
                   dead goblin heads in its shoulder and back, a small dead arm hanging from its side, a small head
                   sunk forward with two tusks, giant fists with iron bracers, a cracked gold halo. The warriors'
                   weapons stick out of it (Stuck_1..3): its weak points once the thurifer is dead.

Nodes (all without rotation, the code rotates them):
  warrior:   Root > Pelvis > (Leg_L, Leg_R), Spine > (Head > Eyes, Arm_L, Arm_R > (Spear, Cleaver))
  thurifer:  Root > Pelvis (robe to the floor, feet, no Leg nodes), Spine > (Head > (Eyes, Mitre),
             Arm_L > Censer, Arm_R > Palm)
  ossuary:             Root > Pelvis > (Leg_L, Leg_R), Spine > (Head > Eyes, Halo), Arm_L, Arm_R, Stuck_1..3
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from lowpoly_kit import (Materials, Node, blob, tube, cone, box, solid, torus, chain, spikes, loft, ring_xz,
                         export_glb, preview, tri_count)

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Wrath", "Resources", "Models"))
PREV = os.path.join(HERE, "previews")

MATS = Materials([
    ("G_Skin",     (0.14, 0.135, 0.13),  dict(roughness=0.9, emissive=(0.025, 0.024, 0.023))),
    ("G_SkinDark", (0.045, 0.03, 0.03),  dict(roughness=0.95)),
    ("G_Iron",     (0.05, 0.05, 0.06),   dict(metallic=0.7, roughness=0.4, emissive=(0.01, 0.01, 0.012))),
    ("G_Rust",     (0.22, 0.08, 0.03),   dict(metallic=0.3, roughness=0.8)),
    ("G_Cloth",    (0.13, 0.012, 0.02),  dict(roughness=0.95, emissive=(0.02, 0.002, 0.003))),
    ("G_Rag",      (0.20, 0.17, 0.12),   dict(roughness=0.95, emissive=(0.015, 0.012, 0.008))),
    ("G_Bone",     (0.72, 0.66, 0.52),   dict(roughness=0.7, emissive=(0.05, 0.045, 0.035))),
    ("G_Wood",     (0.10, 0.05, 0.025),  dict(roughness=0.85)),
    ("G_Gold",     (0.78, 0.46, 0.09),   dict(metallic=0.85, roughness=0.32, emissive=(0.26, 0.14, 0.02))),
    ("G_Hair",     (0.75, 0.72, 0.66),   dict(roughness=0.9, emissive=(0.06, 0.055, 0.05))),
    ("G_Glow",     (1.0, 0.72, 0.25),    dict(roughness=1.0, emissive=(1.0, 0.7, 0.25), strength=6.0)),
    ("G_Incense",  (1.0, 0.86, 0.55),    dict(roughness=1.0, emissive=(1.0, 0.85, 0.5), strength=3.0)),
])
SIDES = ((1, "R"), (-1, "L"))


# ------------------------------------------------------------------------------------------- shared goblin parts
def goblin_head(spine, big_ears=False, beard=False):
    head = Node("Head", (0, 0.98, 0.05), spine)
    blob(head, "G_Skin", (0, 1.12, 0.04), 0.135, 0.145, 0.13, n=7)
    blob(head, "G_Skin", (0, 1.04, 0.09), 0.08, 0.05, 0.07, n=6, k=2)             # jaw
    box(head, "G_Skin", (0, 1.155, 0.145), (0.17, 0.03, 0.04))                     # heavy brow
    cone(head, "G_Skin", (0, 1.115, 0.15), (0, 1.065, 0.235), 0.026, 4)             # long hooked nose
    cone(head, "G_Bone", (0.04, 1.03, 0.14), (0.046, 1.075, 0.152), 0.011, 3)       # one tusk
    for s, _ in SIDES:
        if big_ears:   # wide, drooping (the thurifer)
            ear = [(s * 0.11, 1.2, 0.03), (s * 0.3, 1.17, -0.04), (s * 0.54, 1.03, -0.1), (s * 0.32, 0.99, -0.06), (s * 0.11, 1.04, -0.01)]
            inner = [(s * 0.15, 1.16, 0.045), (s * 0.3, 1.13, -0.02), (s * 0.46, 1.04, -0.07), (s * 0.3, 1.03, -0.035), (s * 0.15, 1.07, 0.02)]
        else:          # long, pointed, slightly up
            ear = [(s * 0.11, 1.2, 0.03), (s * 0.28, 1.21, -0.03), (s * 0.46, 1.24, -0.09), (s * 0.27, 1.11, -0.05), (s * 0.11, 1.05, -0.01)]
            inner = [(s * 0.15, 1.17, 0.045), (s * 0.27, 1.18, -0.01), (s * 0.39, 1.21, -0.06), (s * 0.26, 1.13, -0.025), (s * 0.15, 1.08, 0.02)]
        solid(head, "G_Skin", ear, (0, 0.25, 1), 0.03)
        solid(head, "G_SkinDark", [(x, y, z + 0.012) for x, y, z in inner], (0, 0.25, 1), 0.01)
        ring_at = (s * 0.3, 1.1, -0.06) if big_ears else (s * 0.3, 1.17, -0.045)
        torus(head, "G_Iron", ring_at, (0, 0, 1), 0.026, 0.006, segs=6, sides=3)
    eyes = Node("Eyes", (0, 1.13, 0.15), head)
    for s, _ in SIDES:
        blob(eyes, "G_Glow", (s * 0.046, 1.13, 0.152), 0.026, 0.018, 0.016, n=4, k=1)
    if beard:
        loft(head, "G_Hair", [ring_xz((0, 1.05, 0.1), 0.09, 0.05, 6), ring_xz((0, 0.9, 0.15), 0.11, 0.05, 6),
                               ring_xz((0, 0.76, 0.17), 0.08, 0.04, 6), (0, 0.6, 0.16)])
        for s, _ in SIDES:                                                          # wild hair behind the ears
            solid(head, "G_Hair", [(s * 0.09, 1.12, -0.05), (s * 0.2, 0.92, -0.09), (s * 0.06, 0.95, -0.1)], (s, 0, -0.3), 0.025)
    else:                                                                           # crown of iron thorns
        torus(head, "G_Iron", (0, 1.2, 0.035), (0, 1, 0), 0.118, 0.012, segs=8, sides=3)
        spikes(head, "G_Iron", (0, 1.2, 0.035), (0, 1, 0), 0.118, 7, 0.06)
    return head


def goblin_torso(pelvis, mat):
    spine = Node("Spine", (0, 0.62, 0), pelvis)
    loft(spine, mat, [ring_xz((0, 0.6, 0), 0.13, 0.09, 6), ring_xz((0, 0.76, 0.01), 0.16, 0.10, 6),
                      ring_xz((0, 0.9, 0.035), 0.2, 0.11, 6), ring_xz((0, 0.99, 0.05), 0.08, 0.07, 6)])
    return spine


def goblin_arm(spine, s, side, sleeve=False):
    arm = Node("Arm_" + side, (s * 0.21, 0.93, 0), spine)
    sh, el, wr = (s * 0.21, 0.93, 0), (s * 0.27, 0.73, 0.04), (s * 0.28, 0.56, 0.1)
    tube(arm, "G_Skin", [sh, el, wr], [0.05, 0.042, 0.036], 5)
    if sleeve:
        loft(arm, "G_Cloth", [ring_xz((s * 0.21, 0.95, 0), 0.07, 0.07, 6), ring_xz((s * 0.26, 0.75, 0.05), 0.08, 0.08, 6),
                              ring_xz((s * 0.29, 0.6, 0.1), 0.11, 0.11, 6)], cap1=False)
        torus(arm, "G_Gold", (s * 0.29, 0.6, 0.1), (0, 1, 0), 0.11, 0.012, segs=6, sides=3)
    else:
        tube(arm, "G_Iron", [(s * 0.272, 0.70, 0.05), (s * 0.28, 0.58, 0.095)], [0.054, 0.05], 5)    # bracer
        for y in (0.68, 0.62):
            cone(arm, "G_Iron", (s * 0.31, y, 0.07), (s * 0.37, y + 0.02, 0.06), 0.012, 3)
    blob(arm, "G_Skin", (s * 0.285, 0.52, 0.12), 0.04, 0.045, 0.045, n=5, k=2)                       # hand
    return arm


def goblin_legs(pelvis):
    for s, side in SIDES:
        leg = Node("Leg_" + side, (s * 0.11, 0.55, 0), pelvis)
        tube(leg, "G_Skin", [(s * 0.11, 0.55, 0), (s * 0.13, 0.30, 0.04), (s * 0.12, 0.08, 0)], [0.065, 0.05, 0.045], 5)
        tube(leg, "G_Rag", [(s * 0.125, 0.25, 0.03), (s * 0.12, 0.07, 0)], [0.068, 0.07], 5)
        blob(leg, "G_Rag", (s * 0.12, 0.045, 0.05), 0.065, 0.045, 0.1, n=5, k=2)


# ------------------------------------------------------------------------------------------- warrior
def build_warrior():
    root = Node("GoblinWarrior", (0, 0, 0))
    pelvis = Node("Pelvis", (0, 0.55, 0), root)
    blob(pelvis, "G_Skin", (0, 0.58, 0), 0.14, 0.09, 0.1, n=6, k=2)
    solid(pelvis, "G_Cloth", [(-0.12, 0.6, 0.1), (0.12, 0.6, 0.1), (0.07, 0.38, 0.115), (0.0, 0.29, 0.12), (-0.06, 0.4, 0.115)], (0, 0, 1), 0.02)
    solid(pelvis, "G_Cloth", [(-0.12, 0.6, -0.1), (0.12, 0.6, -0.1), (0.05, 0.36, -0.115), (-0.07, 0.33, -0.115)], (0, 0, -1), 0.02)
    torus(pelvis, "G_Rag", (0, 0.62, 0), (0, 1, 0), 0.145, 0.02, segs=8, sides=3)
    box(pelvis, "G_Iron", (0, 0.62, 0.15), (0.06, 0.05, 0.02))
    goblin_legs(pelvis)
    spine = goblin_torso(pelvis, "G_Skin")
    solid(spine, "G_Glow", [(0, 0.885, 0.14), (0.03, 0.84, 0.14), (0, 0.795, 0.14), (-0.03, 0.84, 0.14)], (0, 0, 1), 0.012)   # the angel's brand
    tube(spine, "G_Rag", [(-0.17, 0.93, 0.08), (0.13, 0.62, 0.115)], [0.022, 0.022], 4)                                          # strap
    tube(spine, "G_Rag", [(-0.17, 0.93, -0.08), (0.13, 0.62, -0.1)], [0.022, 0.022], 4)
    blob(spine, "G_Iron", (-0.21, 0.955, 0), 0.1, 0.055, 0.1, n=6, k=2)                                                          # pauldron
    spikes(spine, "G_Iron", (-0.21, 0.99, 0), (0, 1, 0), 0.07, 3, 0.05)
    goblin_head(spine)
    goblin_arm(spine, -1, "L")
    arm = goblin_arm(spine, 1, "R")
    hand = (0.285, 0.52, 0.12)
    spear = Node("Spear", hand, arm)
    tube(spear, "G_Wood", [(0.285, 0.15, 0.12), (0.285, 1.6, 0.12)], [0.018, 0.018], 4)
    cone(spear, "G_Iron", (0.285, 1.6, 0.12), (0.285, 1.84, 0.12), 0.042, 4)
    cone(spear, "G_Iron", (0.285, 1.6, 0.12), (0.285, 1.56, 0.12), 0.042, 4)
    tube(spear, "G_Cloth", [(0.285, 1.5, 0.12), (0.285, 1.56, 0.12)], [0.025, 0.025], 4)
    solid(spear, "G_Cloth", [(0.29, 1.52, 0.13), (0.34, 1.36, 0.14), (0.3, 1.34, 0.13)], (1, 0, 0), 0.01)
    cleaver = Node("Cleaver", hand, arm)
    tube(cleaver, "G_Wood", [(0.285, 0.46, 0.12), (0.285, 0.63, 0.12)], [0.021, 0.021], 4)
    box(cleaver, "G_Iron", (0.285, 0.635, 0.12), (0.03, 0.025, 0.09))
    solid(cleaver, "G_Iron", [(0.285, 0.64, 0.105), (0.285, 0.99, 0.09), (0.285, 1.09, 0.17), (0.285, 1.01, 0.195),
                              (0.285, 0.91, 0.17), (0.285, 0.87, 0.185), (0.285, 0.77, 0.165), (0.285, 0.64, 0.15)], (1, 0, 0), 0.016)
    solid(cleaver, "G_Rust", [(0.287, 0.9, 0.172), (0.287, 1.0, 0.193), (0.287, 1.06, 0.175), (0.287, 0.95, 0.165)], (1, 0, 0), 0.018)
    return root


# ------------------------------------------------------------------------------------------- thurifer (mage)
def build_thurifer():
    root = Node("GoblinThurifer", (0, 0, 0))
    pelvis = Node("Pelvis", (0, 0.55, 0), root)
    loft(pelvis, "G_Cloth", [ring_xz((0, 0.64, 0), 0.16, 0.12, 8), ring_xz((0, 0.4, 0), 0.22, 0.17, 8),
                             ring_xz((0, 0.2, 0), 0.27, 0.21, 8), ring_xz((0, 0.05, 0), 0.31, 0.25, 8)], cap0=False)
    loft(pelvis, "G_Gold", [ring_xz((0, 0.14, 0), 0.296, 0.236, 8), ring_xz((0, 0.09, 0), 0.31, 0.25, 8)], cap0=False, cap1=False)
    for s, _ in SIDES:
        blob(pelvis, "G_Rag", (s * 0.1, 0.035, 0.22), 0.06, 0.035, 0.09, n=5, k=2)           # feet under the hem
        solid(pelvis, "G_Gold", [(s * 0.04, 0.62, 0.135), (s * 0.08, 0.62, 0.135), (s * 0.1, 0.12, 0.25), (s * 0.06, 0.12, 0.25)], (0, 0.15, 1), 0.012)
    spine = goblin_torso(pelvis, "G_Cloth")
    torus(spine, "G_Gold", (0, 0.64, 0), (0, 1, 0), 0.16, 0.018, segs=8, sides=3)
    solid(spine, "G_Gold", [(-0.04, 0.95, 0.14), (0.04, 0.95, 0.14), (0.05, 0.64, 0.15), (-0.05, 0.64, 0.15)], (0, 0, 1), 0.01)
    solid(spine, "G_Glow", [(0, 0.87, 0.153), (0.025, 0.83, 0.153), (0, 0.79, 0.153), (-0.025, 0.83, 0.153)], (0, 0, 1), 0.01)
    head = goblin_head(spine, big_ears=True, beard=True)
    mitre = Node("Mitre", (0, 1.2, 0.03), head)
    loft(mitre, "G_Cloth", [ring_xz((0, 1.19, 0.03), 0.115, 0.105, 6), ring_xz((0, 1.38, 0.02), 0.1, 0.06, 6), (0.04, 1.52, 0.0)])
    torus(mitre, "G_Gold", (0, 1.21, 0.03), (0, 1, 0), 0.118, 0.016, segs=8, sides=3)
    box(mitre, "G_Gold", (0, 1.31, 0.125), (0.022, 0.12, 0.012))
    box(mitre, "G_Gold", (0, 1.335, 0.125), (0.08, 0.022, 0.012))
    left = goblin_arm(spine, -1, "L", sleeve=True)
    right = goblin_arm(spine, 1, "R", sleeve=True)
    censer = Node("Censer", (-0.285, 0.52, 0.12), left)
    chain(censer, "G_Gold", (-0.285, 0.5, 0.12), (-0.285, 0.3, 0.14), links=4, r=0.008)
    cone(censer, "G_Gold", (-0.285, 0.25, 0.14), (-0.285, 0.31, 0.14), 0.045, 6)
    blob(censer, "G_Gold", (-0.285, 0.2, 0.14), 0.06, 0.065, 0.06, n=6, k=2)
    torus(censer, "G_Incense", (-0.285, 0.21, 0.14), (0, 1, 0), 0.063, 0.014, segs=6, sides=3)
    palm = Node("Palm", (0.285, 0.5, 0.13), right)
    blob(palm, "G_Glow", (0.29, 0.5, 0.15), 0.032, 0.032, 0.02, n=4, k=1)
    return root


# ------------------------------------------------------------------------------------------- ossuary (big one)
def build_ossuary():
    root = Node("GoblinOssuary", (0, 0, 0))
    pelvis = Node("Pelvis", (0, 1.2, 0), root)
    blob(pelvis, "G_Skin", (0, 1.25, 0), 0.5, 0.28, 0.38, n=7, k=2)
    solid(pelvis, "G_Cloth", [(-0.4, 1.25, 0.36), (0.4, 1.25, 0.36), (0.25, 0.75, 0.4), (0.0, 0.62, 0.42), (-0.28, 0.78, 0.4)], (0, 0, 1), 0.04)
    solid(pelvis, "G_Cloth", [(-0.4, 1.25, -0.36), (0.4, 1.25, -0.36), (0.3, 0.8, -0.4), (-0.25, 0.72, -0.4)], (0, 0, -1), 0.04)
    torus(pelvis, "G_Iron", (0, 1.38, 0.02), (0, 1, 0.1), 0.5, 0.03, segs=10, sides=3)
    for s, side in SIDES:
        leg = Node("Leg_" + side, (s * 0.38, 1.2, 0), pelvis)
        tube(leg, "G_Skin", [(s * 0.38, 1.2, 0), (s * 0.45, 0.62, 0.12), (s * 0.42, 0.12, 0)], [0.22, 0.18, 0.16], 6)
        tube(leg, "G_Rag", [(s * 0.445, 0.5, 0.1), (s * 0.42, 0.12, 0)], [0.19, 0.18], 6)
        blob(leg, "G_Rag", (s * 0.42, 0.08, 0.12), 0.17, 0.09, 0.24, n=6, k=2)
    spine = Node("Spine", (0, 1.35, 0), pelvis)
    loft(spine, "G_Skin", [ring_xz((0, 1.35, 0), 0.5, 0.36, 8),
                           ring_xz((0, 1.8, 0.05), 0.78, 0.52, 8, push={2: (0.08, 0.05, 0), 5: (-0.06, 0, -0.05)}),
                           ring_xz((0, 2.25, 0.18), 0.95, 0.6, 8, push={1: (0, 0.1, 0.05), 6: (0, 0.12, 0)}),
                           ring_xz((0, 2.55, 0.32), 0.55, 0.42, 8), ring_xz((0, 2.62, 0.45), 0.25, 0.22, 8)])
    for pts in ([(-0.3, 1.5, 0.45), (-0.1, 1.8, 0.58), (-0.25, 2.1, 0.72), (0.0, 2.35, 0.78)],      # glowing seams
                [(0.35, 1.55, 0.42), (0.5, 1.95, 0.5), (0.42, 2.25, 0.7)],
                [(0.2, 1.5, -0.38), (0.35, 1.9, -0.47), (0.2, 2.3, -0.43)]):
        tube(spine, "G_Glow", pts, [0.022] * len(pts), 3)
    # lumps: the bodies it was stitched from push out of its skin
    for c, r in (((-0.55, 2.15, 0.45), 0.28), ((0.6, 1.75, 0.4), 0.25), ((-0.35, 1.6, -0.35), 0.27),
                 ((0.55, 2.35, -0.3), 0.3), ((0.1, 1.45, 0.38), 0.22), ((-0.75, 1.95, -0.1), 0.24)):
        blob(spine, "G_Skin", c, r, r * 0.85, r * 0.9, n=6, k=2, phase=17 * c[0])
    # fused corpses: two dead goblin heads and a small dead arm
    for c, facing in (((-0.6, 2.5, 0.0), (-0.3, 0.3, 1)), ((0.25, 2.0, -0.58), (0, 0, -1))):
        blob(spine, "G_Skin", c, 0.13, 0.14, 0.13, n=6, k=2)
        solid(spine, "G_Skin", [(c[0], c[1] + 0.06, c[2]), (c[0] - 0.32, c[1] + 0.02, c[2] - 0.05 * facing[2]), (c[0], c[1] - 0.04, c[2])], (0, 0.3, 1), 0.025)
        blob(spine, "G_SkinDark", (c[0] + 0.04 * facing[0], c[1] + 0.02, c[2] + 0.12 * facing[2]), 0.05, 0.02, 0.02, n=4, k=1)
    tube(spine, "G_Skin", [(0.85, 1.7, 0.1), (0.95, 1.4, 0.15), (0.92, 1.15, 0.2)], [0.05, 0.045, 0.04], 5)
    blob(spine, "G_Skin", (0.92, 1.1, 0.21), 0.04, 0.05, 0.045, n=5, k=2)
    # head, sunk forward
    head = Node("Head", (0, 2.5, 0.65), spine)
    blob(head, "G_Skin", (0, 2.56, 0.76), 0.25, 0.25, 0.23, n=7)
    blob(head, "G_Skin", (0, 2.42, 0.82), 0.15, 0.08, 0.12, n=6, k=2)
    box(head, "G_Skin", (0, 2.62, 0.9), (0.28, 0.05, 0.06))
    cone(head, "G_Skin", (0, 2.56, 0.9), (0, 2.5, 1.02), 0.04, 4)
    for s, _ in SIDES:
        cone(head, "G_Bone", (s * 0.08, 2.4, 0.9), (s * 0.1, 2.52, 0.93), 0.022, 3)
        solid(head, "G_Skin", [(s * 0.2, 2.68, 0.74), (s * 0.45, 2.66, 0.66), (s * 0.78, 2.56, 0.52), (s * 0.45, 2.5, 0.64), (s * 0.2, 2.48, 0.72)], (0, 0.25, 1), 0.045)
    torus(head, "G_Iron", (0, 2.72, 0.72), (0, 1, 0.1), 0.19, 0.018, segs=8, sides=3)
    spikes(head, "G_Iron", (0, 2.72, 0.72), (0, 1, 0.1), 0.19, 7, 0.09, r=0.016)
    eyes = Node("Eyes", (0, 2.58, 0.9), head)
    for s, _ in SIDES:
        blob(eyes, "G_Glow", (s * 0.075, 2.58, 0.9), 0.04, 0.026, 0.02, n=4, k=1)
    halo = Node("Halo", (0, 3.0, 0.62), head)
    torus(halo, "G_Gold", (0, 3.0, 0.62), (0, 1, 0.25), 0.34, 0.028, segs=9, sides=4, a0=25, a1=300)
    solid(halo, "G_Gold", [(0.27, 3.06, 0.55), (0.34, 3.12, 0.52), (0.31, 3.02, 0.57)], (0, 0.2, 1), 0.03)
    # giant arms
    for s, side in SIDES:
        arm = Node("Arm_" + side, (s * 0.92, 2.3, 0.15), spine)
        tube(arm, "G_Skin", [(s * 0.92, 2.3, 0.15), (s * 1.12, 1.75, 0.32), (s * 1.08, 1.15, 0.5)], [0.28, 0.23, 0.2], 6)
        tube(arm, "G_Iron", [(s * 1.11, 1.65, 0.36), (s * 1.08, 1.25, 0.48)], [0.25, 0.23], 6)
        blob(arm, "G_Skin", (s * 1.06, 1.0, 0.55), 0.26, 0.24, 0.26, n=6, k=2)
        for dx in (-0.1, 0.0, 0.1):
            cone(arm, "G_Iron", (s * 1.06 + dx, 1.05, 0.76), (s * 1.06 + dx, 1.06, 0.88), 0.03, 3)
    # the warriors' weapons stuck in it: weak points
    stuck = Node("Stuck_1", (-0.3, 2.25, -0.5), spine)                       # spear in the upper back
    tube(stuck, "G_Wood", [(-0.22, 2.12, -0.32), (-0.58, 2.9, -1.2)], [0.025, 0.025], 4)
    solid(stuck, "G_Cloth", [(-0.5, 2.75, -1.05), (-0.6, 2.55, -1.0), (-0.52, 2.6, -1.08)], (1, 0, 0.3), 0.01)
    torus(stuck, "G_Glow", (-0.3, 2.25, -0.5), (-0.36, 0.78, -0.88), 0.08, 0.02, segs=6, sides=3)
    stuck = Node("Stuck_2", (0.6, 2.55, 0.15), spine)                        # cleaver in the right shoulder
    tube(stuck, "G_Wood", [(0.62, 2.62, 0.15), (0.78, 2.98, 0.1)], [0.025, 0.025], 4)
    solid(stuck, "G_Iron", [(0.52, 2.42, 0.15), (0.68, 2.42, 0.15), (0.72, 2.66, 0.15), (0.57, 2.72, 0.15)], (0, 0, 1), 0.025)
    torus(stuck, "G_Glow", (0.6, 2.55, 0.15), (0.4, 0.9, -0.1), 0.09, 0.02, segs=6, sides=3)
    stuck = Node("Stuck_3", (-0.78, 1.75, 0.2), spine)                       # spear through the left side
    tube(stuck, "G_Wood", [(-0.4, 1.76, 0.3), (-1.45, 1.6, 0.0)], [0.025, 0.025], 4)
    cone(stuck, "G_Iron", (-1.45, 1.6, 0.0), (-1.68, 1.57, -0.06), 0.05, 4)
    torus(stuck, "G_Glow", (-0.78, 1.75, 0.2), (-1, -0.15, -0.28), 0.08, 0.02, segs=6, sides=3)
    return root


def main():
    os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
    for name, build in (("goblin_warrior", build_warrior), ("goblin_thurifer", build_thurifer), ("goblin_ossuary", build_ossuary)):
        root = build()
        tris = export_glb(root, os.path.join(OUT, name + ".glb"), MATS, generator="WRATH build_goblins.py")
        if name == "goblin_warrior":   # the game shows one weapon: one sheet per variant
            arm = root.find("Arm_R")
            for show, hide, label in (("Spear", "Cleaver", "lancer"), ("Cleaver", "Spear", "acolyte")):
                hidden = root.find(hide); arm.children.remove(hidden)
                preview(root, MATS, os.path.join(PREV, f"{name}_{label}.png"), label=f"{name} ({label})  {tris} tris")
                arm.children.append(hidden)
        else:
            preview(root, MATS, os.path.join(PREV, name + ".png"), label=f"{name}  {tris} tris")
        print(f"{name}.glb  {tris} tris")


if __name__ == "__main__":
    main()
