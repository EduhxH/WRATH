#!/usr/bin/env python3
"""
Gera o modelo low poly do anjo caído (boss do Círculo I) e grava
Assets/_Wrath/Resources/Models/fallen_angel.glb.

    python3 ArtSource/fallen_angel/build_fallen_angel.py

Só precisa de Python 3 + numpy. O .glb é lido pelo importador do projeto (Editor/GlbImporter.cs) e carregado
em runtime pelo AngelVisual (Resources/Models/fallen_angel), do mesmo jeito que a espada.

Estilo: low poly facetado (cada triângulo tem a sua normal, sem suavização), cores sólidas, visual PS1.
Referência: anjo encapuzado de armadura branca com detalhes dourados, asas enormes (cobertura dourada,
penas brancas), manto rasgado e espada flamejante.

Coordenadas: o script trabalha no espaço do Unity (X direita, Y cima, Z frente, metros, pés em y=0) e converte
para glTF na exportação (espelha X e inverte o sentido dos triângulos). A origem do modelo fica 2 m acima dos
pés (= pivô do boss), por isso os pés ficam em y=-2.

Nós (o AngelVisual procura por estes nomes; todos sem rotação, só translação):
    FallenAngel
      Pelvis                 pernas, saia, cinto, tabardo
        Spine                tronco, manto curto, ombreiras (inclina/gira o corpo)
          Head               capuz, rosto vazio, olhos
            Halo             auréola (no plano XY local; o código inclina e gira)
              HaloShard      pedaço que racha na fase 2
          Shoulder_L/R       braço
            Elbow_L/R        antebraço
              HandL/HandR    mão
                Sword        espada (só na mão direita; lâmina para +Z na pose de bind)
                  SwordBase, SwordTip
          Wing_L/R           asa (parte interna)
            WingTip_L/R      ponta da asa (penas primárias, dobra na pose)
"""
import json
import math
import os
import struct
import sys

import numpy as np

FEET_TO_PIVOT = 2.0          # pivô do boss fica 2 m acima dos pés
OUT_PATH = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                         "..", "..", "Assets", "_Wrath", "Resources", "Models", "fallen_angel.glb"))

# ---------------------------------------------------------------------------------------------------------------
# Materiais (cores lineares do glTF)
# ---------------------------------------------------------------------------------------------------------------

MATERIALS = [
    # nome, baseColor(lin), metallic, roughness, emissive(lin, <=1), emissiveStrength
    ("Angel_Cloth",       (0.80, 0.76, 0.68), 0.00, 0.92, (0.100, 0.092, 0.075), 1.0),
    ("Angel_Armor",       (0.86, 0.85, 0.81), 0.25, 0.45, (0.080, 0.076, 0.065), 1.0),
    ("Angel_Gold",        (0.78, 0.46, 0.09), 0.85, 0.32, (0.260, 0.140, 0.020), 1.0),
    ("Angel_Void",        (0.004, 0.003, 0.006), 0.00, 1.00, (0.0, 0.0, 0.0), 1.0),
    ("Angel_Glow",        (1.00, 0.72, 0.25), 0.00, 1.00, (1.000, 0.700, 0.250), 6.0),
    ("Angel_FeatherWhite", (0.86, 0.84, 0.79), 0.00, 0.85, (0.110, 0.102, 0.085), 1.0),
    ("Angel_FeatherGold", (0.80, 0.50, 0.11), 0.75, 0.38, (0.300, 0.160, 0.025), 1.0),
    ("Angel_Blade",       (0.92, 0.66, 0.24), 0.60, 0.28, (1.000, 0.460, 0.080), 1.6),
    ("Angel_Fire",        (1.00, 0.42, 0.05), 0.00, 1.00, (1.000, 0.420, 0.060), 5.0),
    ("Angel_Grip",        (0.06, 0.035, 0.02), 0.00, 0.80, (0.0, 0.0, 0.0), 1.0),
]
MAT_INDEX = {m[0]: i for i, m in enumerate(MATERIALS)}
CLOTH, ARMOR, GOLD, VOID, GLOW, FWHITE, FGOLD, BLADE, FIRE, GRIP = (m[0] for m in MATERIALS)


# ---------------------------------------------------------------------------------------------------------------
# Geometria
# ---------------------------------------------------------------------------------------------------------------

def v(x, y, z):
    return np.array([x, y, z], dtype=np.float64)


def norm(a):
    n = np.linalg.norm(a)
    return a / n if n > 1e-12 else a


def mirror_x(p):
    return np.array([-p[0], p[1], p[2]], dtype=np.float64)


class Node:
    """Nó do modelo. A geometria é escrita em coordenadas do modelo (pés em y=0) e vira local na exportação."""

    def __init__(self, name, pivot, parent=None):
        self.name = name
        self.pivot = np.asarray(pivot, dtype=np.float64)
        self.parent = parent
        self.children = []
        self.tris = {}            # material -> [(a, b, c)]
        self.mirror = False       # quando True, tudo que é adicionado é espelhado em X (asa/braço esquerdo)
        if parent is not None:
            parent.children.append(self)

    def tri(self, mat, a, b, c, center=None, out=None):
        a, b, c = (np.asarray(p, dtype=np.float64) for p in (a, b, c))
        if self.mirror:
            a, b, c = mirror_x(a), mirror_x(b), mirror_x(c)
            if center is not None:
                center = mirror_x(np.asarray(center, dtype=np.float64))
            if out is not None:
                out = mirror_x(np.asarray(out, dtype=np.float64))
        n = np.cross(b - a, c - a)
        if np.linalg.norm(n) < 1e-10:
            return
        hint = (a + b + c) / 3.0 - center if center is not None else np.asarray(out, dtype=np.float64)
        # no Unity a frente do triângulo é a que tem cross(b-a, c-a) apontando para quem olha
        if np.dot(n, hint) < 0:
            b, c = c, b
        self.tris.setdefault(mat, []).append((a, b, c))

    def triangle_count(self):
        return sum(len(t) for t in self.tris.values())


def fan(node, mat, ring, out):
    ring = np.asarray(ring, dtype=np.float64)
    c = ring.mean(axis=0)
    for i in range(len(ring)):
        node.tri(mat, c, ring[i], ring[(i + 1) % len(ring)], out=out)


def loft(node, mat, rings, cap0=True, cap1=True, skip=()):
    """Liga anéis consecutivos (mesmo número de pontos, ou um ponto só = ponta)."""
    rings = [np.atleast_2d(np.asarray(r, dtype=np.float64)) for r in rings]
    cents = [r.mean(axis=0) for r in rings]
    for j in range(len(rings) - 1):
        A, B = rings[j], rings[j + 1]
        c = (cents[j] + cents[j + 1]) * 0.5
        if len(B) == 1:
            for i in range(len(A)):
                node.tri(mat, A[i], A[(i + 1) % len(A)], B[0], center=c)
        elif len(A) == 1:
            for i in range(len(B)):
                node.tri(mat, A[0], B[i], B[(i + 1) % len(B)], center=c)
        else:
            n = len(A)
            for i in range(n):
                if (j, i) in skip:
                    continue
                i2 = (i + 1) % n
                node.tri(mat, A[i], A[i2], B[i2], center=c)
                node.tri(mat, A[i], B[i2], B[i], center=c)
    if cap0 and len(rings[0]) > 2:
        fan(node, mat, rings[0], out=cents[0] - cents[1])
    if cap1 and len(rings[-1]) > 2:
        fan(node, mat, rings[-1], out=cents[-1] - cents[-2])


def solid(node, mat, outline, normal, thickness):
    """Sólido convexo achatado: contorno + um ponto acima e um abaixo (penas, chamas, placas)."""
    outline = np.asarray(outline, dtype=np.float64)
    c = outline.mean(axis=0)
    nrm = norm(np.asarray(normal, dtype=np.float64))
    top, bot = c + nrm * thickness * 0.5, c - nrm * thickness * 0.5
    for i in range(len(outline)):
        a, b = outline[i], outline[(i + 1) % len(outline)]
        node.tri(mat, top, a, b, center=c)
        node.tri(mat, bot, a, b, center=c)


def ring_xz(cx, y, cz, rx, rz, n, phase_deg=0.0, push=None):
    """Anel horizontal; ângulo 0 = frente (+Z), crescendo para +X. push: {índice: (dx, dy, dz)}."""
    pts = []
    for i in range(n):
        a = math.radians(phase_deg + i * 360.0 / n)
        p = v(cx + math.sin(a) * rx, y, cz + math.cos(a) * rz)
        if push and i in push:
            p = p + np.asarray(push[i], dtype=np.float64)
        pts.append(p)
    return np.array(pts)


def basis(axis, ref=None):
    axis = norm(np.asarray(axis, dtype=np.float64))
    if ref is None:
        ref = v(0, 0, 1) if abs(axis[2]) < 0.9 else v(1, 0, 0)
    u = norm(np.cross(axis, ref))
    w = norm(np.cross(axis, u))
    return axis, u, w


def ring_axis(center, axis, r1, n, r2=None, phase_deg=0.0, ref=None):
    _, u, w = basis(axis, ref)
    r2 = r1 if r2 is None else r2
    center = np.asarray(center, dtype=np.float64)
    return np.array([center + u * math.cos(math.radians(phase_deg + i * 360.0 / n)) * r1
                     + w * math.sin(math.radians(phase_deg + i * 360.0 / n)) * r2 for i in range(n)])


def tube(node, mat, points, radii, sides, ref=None, cap0=True, cap1=True, phase_deg=0.0):
    """Tubo low poly passando por pontos (braços, ossos das asas, cabo)."""
    points = [np.asarray(p, dtype=np.float64) for p in points]
    rings = []
    for i, p in enumerate(points):
        if i == 0:
            d = points[1] - points[0]
        elif i == len(points) - 1:
            d = points[-1] - points[-2]
        else:
            d = points[i + 1] - points[i - 1]
        rings.append(ring_axis(p, d, radii[i], sides, phase_deg=phase_deg, ref=ref))
    loft(node, mat, rings, cap0, cap1)


def shell(node, mat, grid, thickness, outward, wrap=False):
    """Superfície de pano com espessura (grade linhas x colunas). outward(p) = para onde é o lado de fora."""
    grid = np.asarray(grid, dtype=np.float64)
    R, C = grid.shape[0], grid.shape[1]
    nrm = np.array([[norm(np.asarray(outward(grid[r, c]), dtype=np.float64)) for c in range(C)] for r in range(R)])
    inner = grid - nrm * thickness
    cols = range(C) if wrap else range(C - 1)
    for r in range(R - 1):
        for c in cols:
            c2 = (c + 1) % C
            o = nrm[r, c] + nrm[r + 1, c2]
            node.tri(mat, grid[r, c], grid[r, c2], grid[r + 1, c2], out=o)
            node.tri(mat, grid[r, c], grid[r + 1, c2], grid[r + 1, c], out=o)
            node.tri(mat, inner[r, c], inner[r, c2], inner[r + 1, c2], out=-o)
            node.tri(mat, inner[r, c], inner[r + 1, c2], inner[r + 1, c], out=-o)
    # bordas
    for r, rn in ((0, 1), (R - 1, R - 2)):
        for c in cols:
            c2 = (c + 1) % C
            o = (grid[r, c] - grid[rn, c]) + (grid[r, c2] - grid[rn, c2])
            node.tri(mat, grid[r, c], grid[r, c2], inner[r, c2], out=o)
            node.tri(mat, grid[r, c], inner[r, c2], inner[r, c], out=o)
    if not wrap:
        for c, cn in ((0, 1), (C - 1, C - 2)):
            for r in range(R - 1):
                o = (grid[r, c] - grid[r, cn]) + (grid[r + 1, c] - grid[r + 1, cn])
                node.tri(mat, grid[r, c], grid[r + 1, c], inner[r + 1, c], out=o)
                node.tri(mat, grid[r, c], inner[r + 1, c], inner[r, c], out=o)


def feather(node, base, direction, plane_normal, length, width, mat_base, mat_tip, split=0.36, thickness=0.03,
            bend=0.0):
    """Pena-lâmina: base dourada + ponta branca (dois sólidos convexos). bend curva a ponta para trás."""
    d = norm(np.asarray(direction, dtype=np.float64))
    pn = norm(np.asarray(plane_normal, dtype=np.float64))
    side = norm(np.cross(d, pn))
    pn = norm(np.cross(side, d))
    base = np.asarray(base, dtype=np.float64)

    def at(t, w):
        return base + d * (length * t) + side * (width * w * 0.5) - pn * (bend * t * t * length)

    seg_a = [at(0.0, -0.30), at(0.0, 0.30), at(split, 1.0), at(split, -1.0)]
    seg_b = [at(split, -1.0), at(split, 1.0), at(0.78, 0.78), at(1.0, 0.0), at(0.78, -0.78)]
    if mat_base == mat_tip:
        solid(node, mat_base, [at(0.0, -0.3), at(0.0, 0.3), at(split, 1.0), at(0.78, 0.78), at(1.0, 0.0),
                               at(0.78, -0.78), at(split, -1.0)], pn, thickness)
    else:
        solid(node, mat_base, seg_a, pn, thickness)
        solid(node, mat_tip, seg_b, pn, thickness)


# ---------------------------------------------------------------------------------------------------------------
# O anjo
# ---------------------------------------------------------------------------------------------------------------

def build():
    root = Node("FallenAngel", v(0, FEET_TO_PIVOT, 0))
    pelvis = Node("Pelvis", v(0, 1.95, 0), root)
    spine = Node("Spine", v(0, 1.95, 0), pelvis)
    head = Node("Head", v(0, 2.86, 0), spine)
    halo = Node("Halo", v(0, 3.47, -0.36), head)
    shard = Node("HaloShard", halo.pivot + v(math.cos(math.radians(340)) * 0.46, math.sin(math.radians(340)) * 0.46, 0), halo)

    build_legs(pelvis)
    build_robe(pelvis)
    build_torso(spine)
    build_head(head)
    build_halo(halo, shard)
    for side in (1, -1):
        build_arm(spine, side)
        build_wing(spine, side)
    return root


def build_legs(pelvis):
    for s in (1, -1):
        x = 0.21 * s
        rings = [
            ring_xz(x, 1.72, 0.00, 0.17, 0.17, 6, 30),
            ring_xz(x * 1.05, 1.32, 0.01, 0.15, 0.15, 6, 30),
            ring_xz(x * 1.1, 0.98, 0.03, 0.125, 0.125, 6, 30),
            ring_xz(x * 1.1, 0.70, 0.00, 0.135, 0.13, 6, 30),
            ring_xz(x * 1.1, 0.32, 0.00, 0.095, 0.095, 6, 30),
            ring_xz(x * 1.1, 0.20, 0.00, 0.11, 0.11, 6, 30),
        ]
        loft(pelvis, ARMOR, rings)
        kx = x * 1.1
        # joelheira pontuda
        solid(pelvis, GOLD, [v(kx, 1.10, 0.13), v(kx + 0.11, 0.99, 0.13), v(kx, 0.86, 0.15), v(kx - 0.11, 0.99, 0.13)],
              v(0, 0, 1), 0.12)
        # friso dourado na canela
        loft(pelvis, GOLD, [ring_xz(kx, 0.33, 0.0, 0.106, 0.106, 6, 30), ring_xz(kx, 0.40, 0.0, 0.112, 0.112, 6, 30)])
        # bota (sabaton) pontuda
        foot = [
            np.array([v(kx - 0.10, 0.00, -0.12), v(kx - 0.10, 0.22, -0.12), v(kx + 0.10, 0.22, -0.12), v(kx + 0.10, 0.00, -0.12)]),
            np.array([v(kx - 0.11, 0.00, 0.12), v(kx - 0.09, 0.15, 0.10), v(kx + 0.09, 0.15, 0.10), v(kx + 0.11, 0.00, 0.12)]),
            np.array([v(kx - 0.07, 0.00, 0.32), v(kx - 0.05, 0.07, 0.31), v(kx + 0.05, 0.07, 0.31), v(kx + 0.07, 0.00, 0.32)]),
            np.array([v(kx, 0.02, 0.46)]),
        ]
        loft(pelvis, ARMOR, foot)


def build_robe(pelvis):
    # saia longa aberta na frente (mostra as pernas e o tabardo), barra rasgada
    rows = [(1.99, 0.37, 0.32), (1.55, 0.50, 0.43), (0.95, 0.63, 0.56), (0.10, 0.78, 0.70)]
    cols = 12
    a0, a1 = 52.0, 308.0
    grid = []
    for r, (y, rx, rz) in enumerate(rows):
        row = []
        for c in range(cols):
            a = math.radians(a0 + (a1 - a0) * c / (cols - 1))
            yy = y
            if r == len(rows) - 1:
                yy = y + (0.20 if c % 2 else -0.06) + 0.05 * math.sin(c * 2.3)
            row.append(v(math.sin(a) * rx, yy, math.cos(a) * rz - 0.03))
        grid.append(row)
    shell(pelvis, CLOTH, grid, 0.035, lambda p: v(p[0], 0, p[2] + 0.03))

    # tabardo na frente, ponta embaixo
    tab = []
    for r, (y, half, z) in enumerate([(1.94, 0.17, 0.30), (1.55, 0.18, 0.36), (1.00, 0.17, 0.35), (0.45, 0.15, 0.31)]):
        tab.append([v(-half, y, z), v(0, y, z + 0.015), v(half, y, z)])
    tab.append([v(-0.08, 0.27, 0.30), v(0, 0.12, 0.31), v(0.08, 0.27, 0.30)])
    shell(pelvis, CLOTH, tab, 0.025, lambda p: v(0, 0, 1))
    stripe = [[v(-0.035, 1.86, z + 0.02), v(0.035, 1.86, z + 0.02)] for z in (0.33,)]
    stripe += [[v(-0.035, 1.50, 0.39), v(0.035, 1.50, 0.39)], [v(-0.03, 0.62, 0.345), v(0.03, 0.62, 0.345)]]
    shell(pelvis, GOLD, stripe, 0.014, lambda p: v(0, 0, 1))

    # cinto dourado + fivela
    loft(pelvis, GOLD, [ring_xz(0, 1.89, -0.01, 0.39, 0.34, 10, 18), ring_xz(0, 2.03, -0.01, 0.39, 0.34, 10, 18)])
    solid(pelvis, GOLD, [v(0, 2.06, 0.35), v(0.08, 1.96, 0.35), v(0, 1.86, 0.35), v(-0.08, 1.96, 0.35)], v(0, 0, 1), 0.08)


def build_torso(spine):
    def chest(y, rx, rz, keel, cz=0.0, scale=1.0):
        return ring_xz(0, y, cz, rx * scale, rz * scale, 8, 0, push={0: (0, 0, keel * scale)})

    loft(spine, ARMOR, [chest(1.93, 0.34, 0.27, 0.02), chest(2.12, 0.37, 0.29, 0.04), chest(2.38, 0.46, 0.34, 0.07),
                        chest(2.60, 0.48, 0.32, 0.05), chest(2.76, 0.36, 0.25, 0.02)])
    # frisos dourados
    loft(spine, GOLD, [chest(2.05, 0.355, 0.282, 0.032, scale=1.035), chest(2.10, 0.367, 0.288, 0.038, scale=1.035)])
    loft(spine, GOLD, [chest(2.57, 0.479, 0.322, 0.052, scale=1.03), chest(2.63, 0.476, 0.318, 0.048, scale=1.03)])
    # emblema no peito (sol/diamante)
    solid(spine, GOLD, [v(0, 2.56, 0.405), v(0.11, 2.42, 0.385), v(0, 2.26, 0.40), v(-0.11, 2.42, 0.385)], v(0, 0, 1), 0.07)
    solid(spine, GLOW, [v(0, 2.47, 0.44), v(0.035, 2.42, 0.44), v(0, 2.37, 0.44), v(-0.035, 2.42, 0.44)], v(0, 0, 1), 0.02)
    # gorjal
    loft(spine, ARMOR, [ring_xz(0, 2.74, -0.02, 0.17, 0.16, 6, 30), ring_xz(0, 2.92, -0.03, 0.12, 0.12, 6, 30)])

    # manto curto sobre os ombros (gola do capuz)
    mantle = []
    for y, rx, rz, cz, jag in [(2.98, 0.20, 0.20, -0.03, 0), (2.84, 0.43, 0.33, -0.04, 0), (2.62, 0.63, 0.42, -0.05, 1)]:
        row = []
        for c in range(12):
            a = math.radians(15 + c * 30)
            yy = y - (0.09 if jag and c % 2 else 0.0)
            row.append(v(math.sin(a) * rx, yy, cz + math.cos(a) * rz))
        mantle.append(row)
    shell(spine, CLOTH, mantle, 0.03, lambda p: v(p[0], 0.35, p[2] + 0.04), wrap=True)

    # capa curta nas costas, barra rasgada
    cape = []
    for r, (y, half, z) in enumerate([(2.70, 0.40, -0.30), (2.30, 0.48, -0.40), (1.95, 0.52, -0.44), (1.62, 0.54, -0.48)]):
        row = []
        for c in range(6):
            t = c / 5.0
            x = -half + 2 * half * t
            yy = y - (0.16 if (r == 3 and c % 2) else 0.0)
            row.append(v(x, yy, z - 0.05 * (1 - (2 * t - 1) ** 2)))
        cape.append(row)
    shell(spine, CLOTH, cape, 0.03, lambda p: v(0, 0, -1))

    # ombreiras em camadas + placas pontudas
    for s in (1, -1):
        c = v(0.60 * s, 2.70, -0.02)
        axis = norm(v(s, 0.75, 0))
        rings = [ring_axis(c + axis * 0.15, axis, 0.08, 7), ring_axis(c + axis * 0.08, axis, 0.25, 7),
                 ring_axis(c - axis * 0.03, axis, 0.33, 7), ring_axis(c - axis * 0.15, axis, 0.355, 7)]
        loft(spine, ARMOR, rings)
        loft(spine, GOLD, [ring_axis(c - axis * 0.14, axis, 0.366, 7), ring_axis(c - axis * 0.20, axis, 0.375, 7),
                           ring_axis(c - axis * 0.21, axis, 0.30, 7)], cap1=False)
        # segunda lâmina da ombreira
        loft(spine, ARMOR, [ring_axis(c - axis * 0.20 + v(0.05 * s, -0.05, 0), axis, 0.31, 7),
                            ring_axis(c - axis * 0.30 + v(0.07 * s, -0.07, 0), axis, 0.33, 7)], cap0=False)
        loft(spine, GOLD, [ring_axis(c - axis * 0.30 + v(0.07 * s, -0.07, 0), axis, 0.335, 7),
                           ring_axis(c - axis * 0.34 + v(0.08 * s, -0.08, 0), axis, 0.34, 7),
                           ring_axis(c - axis * 0.35 + v(0.08 * s, -0.08, 0), axis, 0.28, 7)], cap1=False)
        for k, (ln, off) in enumerate([(0.42, 0.00), (0.34, -0.10), (0.26, -0.19)]):
            base = c + axis * 0.02 + v(0.08 * s, -0.02, -0.12 + off)
            d = norm(v(0.55 * s, 0.75, -0.35 - k * 0.1))
            feather(spine, base, d, v(0, 0.3, 1), ln, 0.13, GOLD, GOLD, thickness=0.04)


def build_head(head):
    # capuz pontudo com abertura no rosto (colunas 10, 11, 0 entre os anéis 1-3)
    rings = [
        ring_xz(0, 2.84, -0.02, 0.23, 0.25, 12, 15),
        ring_xz(0, 3.00, -0.03, 0.27, 0.30, 12, 15),
        ring_xz(0, 3.17, -0.05, 0.285, 0.31, 12, 15),
        ring_xz(0, 3.33, -0.07, 0.25, 0.29, 12, 15, push={11: (0, 0, 0.02), 0: (0, 0, 0.02)}),
        ring_xz(0, 3.48, -0.10, 0.17, 0.21, 12, 15, push={11: (0, 0, 0.07), 0: (0, 0, 0.07)}),
        np.array([v(0, 3.68, -0.10)]),
    ]
    skip = {(j, i) for j in (1, 2) for i in (10, 11, 0)}
    loft(head, CLOTH, rings, cap0=False, skip=skip)
    # rosto: vazio escuro
    void = [ring_xz(0, 2.98, -0.05, 0.16, 0.18, 8, 22.5), ring_xz(0, 3.10, -0.05, 0.22, 0.23, 8, 22.5),
            ring_xz(0, 3.26, -0.06, 0.21, 0.22, 8, 22.5), np.array([v(0, 3.40, -0.07)])]
    loft(head, VOID, [np.array([v(0, 2.90, -0.05)])] + void)
    # olhos: duas fendas inclinadas (V de raiva)
    for s in (1, -1):
        cx = 0.075 * s
        outline = [v(cx - 0.055 * s, 3.135, 0.19), v(cx, 3.17, 0.195), v(cx + 0.06 * s, 3.19, 0.185), v(cx, 3.155, 0.198)]
        solid(head, GLOW, outline, v(0, 0, 1), 0.02)


def build_halo(halo, shard):
    c = halo.pivot
    R, r, n_side = 0.46, 0.036, 4

    def arc(node, a0, a1, segs):
        rings = []
        for i in range(segs + 1):
            a = math.radians(a0 + (a1 - a0) * i / segs)
            p = c + v(math.cos(a) * R, math.sin(a) * R, 0)
            tangent = v(-math.sin(a), math.cos(a), 0)
            rings.append(ring_axis(p, tangent, r, n_side, phase_deg=45, ref=v(0, 0, 1)))
        loft(node, GLOW, rings)

    arc(halo, -10.0, 318.0, 17)
    arc(shard, 323.0, 355.0, 2)
    # raios do sol (dourado) atrás do anel
    for k in range(12):
        a = math.radians(k * 30 + 15)
        if 318 < (k * 30 + 15) < 355:
            continue
        d = v(math.cos(a), math.sin(a), 0)
        side = v(-d[1], d[0], 0)
        base = c + d * 0.50 - v(0, 0, 0.02)
        ln = 0.16 if k % 2 else 0.24
        solid(halo, GOLD, [base - side * 0.035, base + side * 0.035, base + d * ln], v(0, 0, 1), 0.025)


def build_arm(spine, s):
    shoulder = Node("Shoulder_" + ("R" if s > 0 else "L"), v(0.56 * s, 2.62, -0.02), spine)
    elbow = Node("Elbow_" + ("R" if s > 0 else "L"), v(0.62 * s, 2.03, -0.02), shoulder)
    hand = Node("Hand" + ("R" if s > 0 else "L"), v(0.64 * s, 1.47, 0.0), elbow)

    tube(shoulder, ARMOR, [v(0.56 * s, 2.70, -0.02), v(0.60 * s, 2.36, -0.02), v(0.62 * s, 2.04, -0.02)],
         [0.14, 0.125, 0.105], 6, ref=v(0, 0, 1))
    # manga rasgada pendurada atrás do braço
    sleeve = []
    for r, (y, x0, x1, z) in enumerate([(2.62, 0.46, 0.74, -0.14), (2.15, 0.52, 0.84, -0.22),
                                        (1.65, 0.55, 0.90, -0.28), (1.20, 0.56, 0.93, -0.32)]):
        row = []
        for c in range(4):
            t = c / 3.0
            yy = y - (0.18 if (r == 3 and c % 2) else 0.0)
            row.append(v((x0 + (x1 - x0) * t) * s, yy, z - 0.04 * math.sin(t * math.pi)))
        sleeve.append(row)
    shell(shoulder, CLOTH, sleeve, 0.03, lambda p: v(0.5 * np.sign(p[0]), 0, -1))

    solid(elbow, GOLD, [v(0.62 * s + 0.1, 2.03, -0.11), v(0.62 * s, 2.13, -0.11), v(0.62 * s - 0.1, 2.03, -0.11),
                        v(0.62 * s, 1.93, -0.11)], v(0, 0, -1), 0.14)
    tube(elbow, ARMOR, [v(0.62 * s, 2.03, -0.02), v(0.635 * s, 1.68, -0.01), v(0.64 * s, 1.54, 0.0)],
         [0.105, 0.13, 0.09], 6, ref=v(0, 0, 1))
    tube(elbow, GOLD, [v(0.635 * s, 1.70, -0.01), v(0.637 * s, 1.62, -0.005)], [0.138, 0.128], 6, ref=v(0, 0, 1))
    tube(hand, ARMOR, [v(0.64 * s, 1.55, 0.0), v(0.64 * s, 1.47, 0.01), v(0.64 * s, 1.37, 0.0)],
         [0.085, 0.10, 0.075], 6, ref=v(0, 0, 1))

    if s > 0:
        build_sword(hand)


def build_sword(hand):
    sword = Node("Sword", hand.pivot.copy(), hand)
    Node("SwordBase", hand.pivot + v(0, 0, 0.30), sword)
    Node("SwordTip", hand.pivot + v(0, 0, 2.44), sword)
    o = hand.pivot
    # pomo, cabo, guarda alada
    solid(sword, GOLD, [o + v(0.06, 0, -0.31), o + v(0, 0.06, -0.31), o + v(-0.06, 0, -0.31), o + v(0, -0.06, -0.31)],
          v(0, 0, 1), 0.14)
    tube(sword, GRIP, [o + v(0, 0, -0.25), o + v(0, 0, 0.21)], [0.042, 0.04], 5, ref=v(1, 0, 0))
    for s in (1, -1):
        outline = [o + v(0, 0, 0.19), o + v(0.13 * s, 0, 0.16), o + v(0.42 * s, 0, 0.34), o + v(0.15 * s, 0, 0.27),
                   o + v(0, 0, 0.29)]
        solid(sword, GOLD, outline, v(0, 1, 0), 0.07)
    solid(sword, GLOW, [o + v(0, 0.04, 0.20), o + v(0.03, 0.04, 0.24), o + v(0, 0.04, 0.28), o + v(-0.03, 0.04, 0.24)],
          v(0, 1, 0), 0.02)

    # lâmina flamejante (bordas onduladas), seção em losango
    rings = []
    zs = [0.30 + k * 0.15 for k in range(14)]
    for k, z in enumerate(zs):
        t = k / (len(zs) - 1)
        hw = 0.115 - 0.035 * t + (0.026 if k % 2 else -0.012) * (1 - 0.4 * t)
        th = 0.028 - 0.01 * t
        rings.append(np.array([o + v(-hw, 0, z), o + v(0, th, z), o + v(hw, 0, z), o + v(0, -th, z)]))
    rings.append(np.array([o + v(0, 0, 2.44)]))
    loft(sword, BLADE, rings)

    # línguas de fogo low poly nas bordas
    rng = np.random.default_rng(7)
    for s in (1, -1):
        for k in range(1, 13, 2):
            z = zs[k]
            t = k / 13.0
            hw = 0.115 - 0.035 * t + 0.026 * (1 - 0.4 * t)
            ln = 0.18 + rng.uniform(0.0, 0.12) - 0.06 * t
            outline = [o + v(hw * s * 0.85, 0, z - 0.09), o + v((hw + ln) * s, 0, z + 0.22 + rng.uniform(0, 0.08)),
                       o + v(hw * s * 0.85, 0, z + 0.07)]
            solid(sword, FIRE, outline, v(0, 1, 0), 0.016)
    solid(sword, FIRE, [o + v(-0.04, 0, 2.3), o + v(0.0, 0, 2.66), o + v(0.04, 0, 2.3)], v(0, 1, 0), 0.016)


def build_wing(spine, s):
    tag = "R" if s > 0 else "L"
    wing = Node("Wing_" + tag, v(0.22 * s, 2.52, -0.30), spine)
    W = v(1.50, 3.58, -0.56)                   # punho da asa (lado direito)
    tip = Node("WingTip_" + tag, v(W[0] * s, W[1], W[2]), wing)
    wing.mirror = s < 0
    tip.mirror = s < 0

    R0, E = v(0.22, 2.52, -0.30), v(0.84, 3.02, -0.42)
    nw = norm(v(-0.22, 0.05, 1.0))            # normal do plano da asa (frente, varrida para trás)

    def path(t):
        if t < 0.5:
            return R0 + (E - R0) * (t / 0.5)
        return E + (W - E) * ((t - 0.5) / 0.5)

    # osso / bordo de ataque (dourado)
    tube(wing, GOLD, [R0, E, W], [0.11, 0.095, 0.075], 5, ref=v(0, 0, 1))
    tube(tip, GOLD, [W, W + v(0.30, 0.22, -0.05)], [0.075, 0.03], 5, ref=v(0, 0, 1))

    # secundárias: penas longas penduradas (base dourada, ponta branca)
    n_sec = 8
    for i in range(n_sec):
        t = 0.04 + 0.92 * i / (n_sec - 1)
        base = path(t) - nw * 0.03
        d = norm(v(0.16 + 0.55 * t, -1.0, -0.12))
        ln = 1.45 + 0.55 * math.sin(math.pi * (0.25 + 0.75 * t))
        feather(wing, base, d, nw, ln, 0.24, FGOLD, FWHITE, split=0.34, bend=0.05)

    # coberteiras douradas (2 fileiras, escamas)
    for row, (off, ln, w) in enumerate([(0.0, 0.62, 0.22), (0.26, 0.52, 0.21), (0.50, 0.40, 0.19)]):
        cnt = 9 - row
        for i in range(cnt):
            t = 0.06 + 0.9 * i / (cnt - 1)
            d = norm(v(0.30 + 0.45 * t, -1.0, -0.08))
            base = path(t) + nw * (0.03 + 0.03 * row) + d * off
            feather(wing, base, d, nw, ln, w, FGOLD, FGOLD, thickness=0.035)

    # primárias: leque de lâminas a partir do punho (ficam no nó WingTip, que dobra)
    xp = norm(v(1.0, 0.0, -0.22))
    yp = v(0, 1, 0)
    n_pri = 10
    for i in range(n_pri):
        ang = math.radians(-30 + i * 11.5)
        d = norm(xp * math.cos(ang) + yp * math.sin(ang))
        ln = 1.35 + 0.65 * math.sin(math.pi * (i + 1) / (n_pri + 1))
        base = W + xp * 0.03 * i + yp * 0.02 * i - nw * 0.02
        feather(tip, base, d, nw, ln, 0.22, FGOLD, FWHITE, split=0.30, bend=0.04)
    for i in range(6):
        ang = math.radians(-22 + i * 17.0)
        d = norm(xp * math.cos(ang) + yp * math.sin(ang))
        base = W + nw * 0.04
        feather(tip, base, d, nw, 0.62, 0.18, FGOLD, FGOLD, thickness=0.035)


# ---------------------------------------------------------------------------------------------------------------
# Exportação glTF binário
# ---------------------------------------------------------------------------------------------------------------

def iter_nodes(node):
    yield node
    for c in node.children:
        yield from iter_nodes(c)


def export_glb(root, path):
    bin_data = bytearray()
    buffer_views, accessors, meshes, nodes = [], [], [], []

    def add_view(data, target):
        while len(bin_data) % 4:
            bin_data.append(0)
        buffer_views.append({"buffer": 0, "byteOffset": len(bin_data), "byteLength": len(data), "target": target})
        bin_data.extend(data)
        return len(buffer_views) - 1

    def add_accessor(arr, comp_type, acc_type, target, with_minmax=False):
        view = add_view(arr.tobytes(), target)
        acc = {"bufferView": view, "componentType": comp_type, "count": int(arr.shape[0]), "type": acc_type}
        if with_minmax:
            acc["min"] = [float(x) for x in arr.min(axis=0)]
            acc["max"] = [float(x) for x in arr.max(axis=0)]
        accessors.append(acc)
        return len(accessors) - 1

    all_nodes = list(iter_nodes(root))
    index_of = {id(n): i for i, n in enumerate(all_nodes)}
    total_tris = 0
    for n in all_nodes:
        entry = {"name": n.name}
        parent_pivot = n.parent.pivot if n.parent is not None else v(0, FEET_TO_PIVOT, 0)
        t = n.pivot - parent_pivot
        if np.linalg.norm(t) > 1e-9:
            entry["translation"] = [float(-t[0]), float(t[1]), float(t[2])]     # Unity -> glTF: espelha X
        if n.children:
            entry["children"] = [index_of[id(c)] for c in n.children]
        if n.tris:
            prims = []
            for mat in sorted(n.tris.keys(), key=lambda m: MAT_INDEX[m]):
                tris = n.tris[mat]
                total_tris += len(tris)
                pos = np.zeros((len(tris) * 3, 3), dtype=np.float32)
                nor = np.zeros((len(tris) * 3, 3), dtype=np.float32)
                for k, (a, b, c) in enumerate(tris):
                    fn = norm(np.cross(b - a, c - a))
                    # glTF: X espelhado e ordem a, c, b (o importador desfaz as duas coisas)
                    for j, p in enumerate((a, c, b)):
                        lp = p - n.pivot
                        pos[k * 3 + j] = (-lp[0], lp[1], lp[2])
                        nor[k * 3 + j] = (-fn[0], fn[1], fn[2])
                count = len(pos)
                idx = np.arange(count, dtype=np.uint16 if count < 65535 else np.uint32)
                prims.append({
                    "attributes": {
                        "POSITION": add_accessor(pos, 5126, "VEC3", 34962, True),
                        "NORMAL": add_accessor(nor, 5126, "VEC3", 34962),
                    },
                    "indices": add_accessor(idx, 5123 if idx.dtype == np.uint16 else 5125, "SCALAR", 34963),
                    "material": MAT_INDEX[mat],
                    "mode": 4,
                })
            meshes.append({"name": n.name + "_Mesh", "primitives": prims})
            entry["mesh"] = len(meshes) - 1
        nodes.append(entry)

    materials = []
    for name, base, metal, rough, emis, strength in MATERIALS:
        m = {
            "name": name,
            "pbrMetallicRoughness": {"baseColorFactor": [base[0], base[1], base[2], 1.0],
                                     "metallicFactor": metal, "roughnessFactor": rough},
        }
        if max(emis) > 0:
            m["emissiveFactor"] = list(emis)
            if strength != 1.0:
                m["extensions"] = {"KHR_materials_emissive_strength": {"emissiveStrength": strength}}
        materials.append(m)

    gltf = {
        "asset": {"version": "2.0", "generator": "WRATH build_fallen_angel.py"},
        "extensionsUsed": ["KHR_materials_emissive_strength"],
        "scene": 0,
        "scenes": [{"name": "FallenAngel", "nodes": [0]}],
        "nodes": nodes,
        "meshes": meshes,
        "materials": materials,
        "accessors": accessors,
        "bufferViews": buffer_views,
        "buffers": [{"byteLength": len(bin_data)}],
    }
    while len(bin_data) % 4:
        bin_data.append(0)
    gltf["buffers"][0]["byteLength"] = len(bin_data)
    js = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
    while len(js) % 4:
        js += b" "
    total = 12 + 8 + len(js) + 8 + len(bin_data)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, total))
        f.write(struct.pack("<II", len(js), 0x4E4F534A))
        f.write(js)
        f.write(struct.pack("<II", len(bin_data), 0x004E4942))
        f.write(bin_data)
    return total_tris


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else OUT_PATH
    root = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    tris = export_glb(root, out)
    print("fallen_angel.glb: %d triângulos, %d nós -> %s" % (tris, len(list(iter_nodes(root))), out))


if __name__ == "__main__":
    main()
