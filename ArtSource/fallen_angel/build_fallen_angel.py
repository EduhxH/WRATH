#!/usr/bin/env python3
"""
Gera o modelo low poly do anjo caído (boss do Círculo I) e grava
Assets/_Wrath/Resources/Models/fallen_angel.glb.

    python3 ArtSource/fallen_angel/build_fallen_angel.py

Só precisa de Python 3 + numpy. O .glb é lido pelo importador do projeto (Editor/GlbImporter.cs) e carregado
em runtime pelo AngelVisual (Resources/Models/fallen_angel), do mesmo jeito que a espada.

Estilo: low poly facetado (cada triângulo tem a sua normal, sem suavização), cores sólidas, visual PS1,
mas detalhado: dedos, lâminas de armadura, rebites, corrente, dobras e forro carmesim nos panos, ~2x as penas.
Referência: anjo encapuzado de armadura branca com detalhes dourados, asas enormes (cobertura dourada,
penas brancas), manto rasgado e espada flamejante.

Coordenadas: o script trabalha no espaço do Unity (X direita, Y cima, Z frente, metros, pés em y=0) e converte
para glTF na exportação (espelha X e inverte o sentido dos triângulos). A origem do modelo fica 2 m acima dos
pés (= pivô do boss), por isso os pés ficam em y=-2.

Nós (o AngelVisual procura por estes nomes; todos sem rotação, só translação):
    FallenAngel
      Pelvis                 pernas, saia, cinto, escarcelas, corrente
        Tabard               tabardo da frente (balança)
        Spine                tronco, gola, ombreiras (inclina/gira o corpo)
          Cape               capa longa das costas (balança com o movimento)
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
    ("Angel_Lining",      (0.16, 0.015, 0.02), 0.00, 0.95, (0.030, 0.002, 0.003), 1.0),
    ("Angel_Silver",      (0.78, 0.78, 0.82), 0.90, 0.25, (0.040, 0.040, 0.045), 1.0),
    ("Angel_Leather",     (0.12, 0.065, 0.035), 0.00, 0.75, (0.0, 0.0, 0.0), 1.0),
]
MAT_INDEX = {m[0]: i for i, m in enumerate(MATERIALS)}
CLOTH, ARMOR, GOLD, VOID, GLOW, FWHITE, FGOLD, BLADE, FIRE, GRIP, LINING, SILVER, LEATHER = (m[0] for m in MATERIALS)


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


def loft(node, mat, rings, cap0=True, cap1=True, skip=(), inward=False):
    """Liga anéis consecutivos (mesmo número de pontos, ou um ponto só = ponta). inward = faces para dentro (forros)."""
    rings = [np.atleast_2d(np.asarray(r, dtype=np.float64)) for r in rings]
    cents = [r.mean(axis=0) for r in rings]

    def face(a, b, d, c):
        if inward:
            node.tri(mat, a, b, d, out=c - (np.asarray(a) + np.asarray(b) + np.asarray(d)) / 3.0)
        else:
            node.tri(mat, a, b, d, center=c)

    for j in range(len(rings) - 1):
        A, B = rings[j], rings[j + 1]
        c = (cents[j] + cents[j + 1]) * 0.5
        if len(B) == 1:
            for i in range(len(A)):
                if (j, i) in skip:
                    continue
                face(A[i], A[(i + 1) % len(A)], B[0], c)
        elif len(A) == 1:
            for i in range(len(B)):
                face(A[0], B[i], B[(i + 1) % len(B)], c)
        else:
            n = len(A)
            for i in range(n):
                if (j, i) in skip:
                    continue
                i2 = (i + 1) % n
                face(A[i], A[i2], B[i2], c)
                face(A[i], B[i2], B[i], c)
    sign = -1.0 if inward else 1.0
    if cap0 and len(rings[0]) > 2:
        fan(node, mat, rings[0], out=(cents[0] - cents[1]) * sign)
    if cap1 and len(rings[-1]) > 2:
        fan(node, mat, rings[-1], out=(cents[-1] - cents[-2]) * sign)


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


def shell(node, mat, grid, thickness, outward, wrap=False, inner_mat=None):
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
            node.tri(inner_mat or mat, inner[r, c], inner[r, c2], inner[r + 1, c2], out=-o)
            node.tri(inner_mat or mat, inner[r, c], inner[r + 1, c2], inner[r + 1, c], out=-o)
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


def bipyramid(node, mat, center, axis, radius, half_len, sides):
    """Gema / rebite / pomo: bipirâmide facetada ao longo de axis."""
    center = np.asarray(center, dtype=np.float64)
    ax = norm(np.asarray(axis, dtype=np.float64))
    loft(node, mat, [np.array([center - ax * half_len]), ring_axis(center, ax, radius, sides), np.array([center + ax * half_len])])


def torus(node, mat, center, normal, R, r, segs=6, sides=4, ref=None):
    """Elo / anel pequeno."""
    _, u, w = basis(normal, ref)
    rings = []
    for i in range(segs + 1):
        a = 2 * math.pi * i / segs
        p = center + (u * math.cos(a) + w * math.sin(a)) * R
        tangent = -u * math.sin(a) + w * math.cos(a)
        rings.append(ring_axis(p, tangent, r, sides, ref=normal))
    loft(node, mat, rings, cap0=False, cap1=False)


def chain(node, mat, p0, p1, n, sag, side):
    """Corrente pendurada entre dois pontos (elos alternando de plano)."""
    p0, p1, side = (np.asarray(x, dtype=np.float64) for x in (p0, p1, side))
    pts = [p0 + (p1 - p0) * (i / (n - 1)) + v(0, -1, 0) * sag * 4 * (i / (n - 1)) * (1 - i / (n - 1)) for i in range(n)]
    for i, p in enumerate(pts):
        t = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]
        t = norm(t)
        nrm = norm(np.cross(t, side)) if i % 2 == 0 else norm(side)
        torus(node, mat, p, nrm, 0.026, 0.007, 6, 4, ref=t)


# ---------------------------------------------------------------------------------------------------------------
# O anjo (versão detalhada)
# ---------------------------------------------------------------------------------------------------------------

RNG = np.random.default_rng(1337)


def build():
    root = Node("FallenAngel", v(0, FEET_TO_PIVOT, 0))
    pelvis = Node("Pelvis", v(0, 1.95, 0), root)
    spine = Node("Spine", v(0, 1.95, 0), pelvis)
    head = Node("Head", v(0, 2.86, 0), spine)
    halo = Node("Halo", v(0, 3.47, -0.36), head)
    shard = Node("HaloShard", halo.pivot + v(math.cos(math.radians(340)) * 0.46, math.sin(math.radians(340)) * 0.46, 0), halo)
    tabard = Node("Tabard", v(0, 1.94, 0.32), pelvis)
    cape = Node("Cape", v(0, 2.72, -0.34), spine)

    build_legs(pelvis)
    build_robe(pelvis, tabard)
    build_torso(spine, cape)
    build_head(head)
    build_halo(halo, shard)
    for side in (1, -1):
        build_arm(spine, side)
        build_wing(spine, side)
    return root


def arc_points(cx, y, cz, rx, rz, a0, a1, n, scale=1.0):
    """Pontos num arco horizontal (ângulo 0 = frente +Z, crescendo para +X)."""
    return [v(cx + math.sin(math.radians(a0 + (a1 - a0) * i / (n - 1))) * rx * scale, y,
              cz + math.cos(math.radians(a0 + (a1 - a0) * i / (n - 1))) * rz * scale) for i in range(n)]


def build_legs(pelvis):
    for s in (1, -1):
        x = 0.21 * s
        prof = [(1.72, 0.170, 0.00, 1.00), (1.45, 0.160, 0.01, 1.03), (1.15, 0.138, 0.02, 1.06), (0.98, 0.126, 0.03, 1.10),
                (0.80, 0.135, 0.01, 1.10), (0.62, 0.130, 0.00, 1.10), (0.42, 0.105, 0.00, 1.10), (0.27, 0.095, 0.00, 1.10),
                (0.20, 0.112, 0.00, 1.10)]
        loft(pelvis, ARMOR, [ring_xz(x * xs, y, cz, r, r, 8, 22.5) for (y, r, cz, xs) in prof])
        kx = x * 1.1

        # coxote (placa curva na frente da coxa) com friso dourado embaixo
        rows = [(1.64, 0.172, 1.02, 0.01), (1.40, 0.165, 1.04, 0.015), (1.18, 0.145, 1.06, 0.02)]
        grid = [[v(x * xs + math.sin(math.radians(a)) * (r + 0.018), y, cz + math.cos(math.radians(a)) * (r + 0.018))
                 for a in (-75, -38, 0, 38, 75)] for (y, r, xs, cz) in rows]
        shell(pelvis, ARMOR, grid, 0.022, lambda p, cx=x: v(p[0] - cx * 1.04, 0, p[2]))
        tube(pelvis, GOLD, grid[-1], [0.012] * 5, 4)

        # joelheira pontuda com abas
        solid(pelvis, GOLD, [v(kx, 1.12, 0.14), v(kx + 0.115, 0.99, 0.135), v(kx, 0.85, 0.155), v(kx - 0.115, 0.99, 0.135)], v(0, 0, 1), 0.13)
        for w in (1, -1):
            solid(pelvis, ARMOR, [v(kx + w * 0.10, 1.05, 0.09), v(kx + w * 0.19, 0.99, 0.02), v(kx + w * 0.10, 0.92, 0.09)], v(w, 0, 0.6), 0.03)

        # caneleira na frente da canela + nervura dourada
        rows = [(0.90, 0.13, 0.03), (0.66, 0.138, 0.01), (0.36, 0.105, 0.0)]
        grid = [[v(kx + math.sin(math.radians(a)) * (r + 0.016), y, cz + math.cos(math.radians(a)) * (r + 0.016)) for a in (-80, -40, 0, 40, 80)]
                for (y, r, cz) in rows]
        shell(pelvis, ARMOR, grid, 0.02, lambda p, cx=kx: v(p[0] - cx, 0, p[2]))
        tube(pelvis, GOLD, [row[2] + v(0, 0, 0.01) for row in grid], [0.011, 0.012, 0.01], 4)
        loft(pelvis, GOLD, [ring_xz(kx, 0.31, 0.0, 0.108, 0.108, 8, 22.5), ring_xz(kx, 0.37, 0.0, 0.114, 0.114, 8, 22.5)])

        # bota em lâminas sobrepostas, bico pontudo e espora
        for k, (z0, z1, h0, h1) in enumerate([(-0.12, 0.08, 0.23, 0.17), (0.04, 0.22, 0.16, 0.11), (0.18, 0.34, 0.10, 0.06)]):
            w0, w1 = 0.105 - k * 0.012, 0.095 - k * 0.015
            loft(pelvis, ARMOR if k != 1 else ARMOR, [
                np.array([v(kx - w0, 0.0, z0), v(kx - w0 * 0.9, h0, z0), v(kx + w0 * 0.9, h0, z0), v(kx + w0, 0.0, z0)]),
                np.array([v(kx - w1, 0.0, z1), v(kx - w1 * 0.85, h1, z1), v(kx + w1 * 0.85, h1, z1), v(kx + w1, 0.0, z1)])])
            tube(pelvis, GOLD, [v(kx - w1 * 0.85, h1 + 0.004, z1), v(kx + w1 * 0.85, h1 + 0.004, z1)], [0.009, 0.009], 4)
        loft(pelvis, ARMOR, [np.array([v(kx - 0.07, 0.0, 0.33), v(kx - 0.05, 0.065, 0.33), v(kx + 0.05, 0.065, 0.33), v(kx + 0.07, 0.0, 0.33)]),
                             np.array([v(kx, 0.02, 0.48)])])
        solid(pelvis, GOLD, [v(kx - 0.03, 0.10, -0.12), v(kx, 0.12, -0.24), v(kx + 0.03, 0.10, -0.12)], v(0, 1, 0), 0.03)


def build_robe(pelvis, tabard):
    # saia longa aberta na frente, com pregas, rasgos fundos e forro carmesim
    rows = [(2.00, 0.37, 0.32), (1.78, 0.45, 0.39), (1.50, 0.52, 0.45), (1.10, 0.61, 0.54), (0.62, 0.70, 0.62), (0.10, 0.79, 0.71)]
    cols = 17
    a0, a1 = 50.0, 310.0
    hem = [RNG.uniform(-0.06, 0.24) + (0.38 if c % 4 == 1 else 0.0) for c in range(cols)]
    grid = []
    for r, (y, rx, rz) in enumerate(rows):
        row = []
        for c in range(cols):
            a = math.radians(a0 + (a1 - a0) * c / (cols - 1))
            fold = 1.0 + (0.04 if c % 2 else -0.025) * (r / (len(rows) - 1))
            yy = y + (hem[c] if r == len(rows) - 1 else 0.0)
            row.append(v(math.sin(a) * rx * fold, yy, math.cos(a) * rz * fold - 0.03))
        grid.append(row)
    shell(pelvis, CLOTH, grid, 0.03, lambda p: v(p[0], 0, p[2] + 0.03), inner_mat=LINING)
    # faixa dourada acima dos rasgos
    def skirt_r(y):
        for (ya, rxa, rza), (yb, rxb, rzb) in zip(rows, rows[1:]):
            if yb <= y <= ya:
                t = (ya - y) / (ya - yb)
                return rxa + (rxb - rxa) * t, rza + (rzb - rza) * t
        return rows[-1][1], rows[-1][2]
    band = []
    for y in (0.86, 0.80):
        rx, rz = skirt_r(y)
        band.append([v(p[0], y, p[2]) for p in arc_points(0, y, -0.03, rx, rz, a0, a1, cols, 1.06)])
    shell(pelvis, GOLD, band, 0.014, lambda p: v(p[0], 0, p[2] + 0.03))

    # escarcelas (placas do quadril) em 3 lâminas de cada lado
    for s in (1, -1):
        for k, (yt, yb, r0, r1) in enumerate([(1.94, 1.72, 0.43, 0.50), (1.79, 1.57, 0.48, 0.55), (1.64, 1.42, 0.53, 0.60)]):
            g = []
            for (y, r) in ((yt, r0), (yb, r1)):
                g.append([v(math.sin(math.radians(s * a)) * r, y, math.cos(math.radians(s * a)) * r * 0.88 - 0.03) for a in (24, 40, 56, 72)])
            shell(pelvis, ARMOR, g, 0.02, lambda p: v(p[0], 0, p[2] + 0.03))
            tube(pelvis, GOLD, g[1], [0.011] * 4, 4)

    # cinto de couro com rebites e bordas douradas, fivela alada
    loft(pelvis, LEATHER, [ring_xz(0, 1.88, -0.01, 0.392, 0.342, 12, 15), ring_xz(0, 2.04, -0.01, 0.392, 0.342, 12, 15)])
    for y0, y1 in ((1.875, 1.895), (2.025, 2.045)):
        loft(pelvis, GOLD, [ring_xz(0, y0, -0.01, 0.40, 0.35, 12, 15), ring_xz(0, y1, -0.01, 0.40, 0.35, 12, 15)])
    for i in range(12):
        if i in (0, 11, 1):
            continue
        a = math.radians(15 + i * 30)
        p = v(math.sin(a) * 0.40, 1.96, math.cos(a) * 0.35 - 0.01)
        bipyramid(pelvis, SILVER, p, v(math.sin(a), 0, math.cos(a)), 0.018, 0.018, 4)
    solid(pelvis, GOLD, [v(0, 2.08, 0.355), v(0.09, 1.96, 0.355), v(0, 1.84, 0.355), v(-0.09, 1.96, 0.355)], v(0, 0, 1), 0.08)
    bipyramid(pelvis, GLOW, v(0, 1.96, 0.40), v(0, 0, 1), 0.03, 0.025, 4)
    for s in (1, -1):
        feather(pelvis, v(0.06 * s, 1.98, 0.37), v(s, 0.35, 0), v(0, 0, 1), 0.16, 0.07, GOLD, GOLD, thickness=0.025)

    # corrente pendurada no quadril esquerdo
    p0 = v(-0.36, 1.90, 0.17)
    p1 = v(-0.38, 1.90, -0.18)
    chain(pelvis, SILVER, p0, p1, 9, 0.32, v(-1, 0, 0))

    # tabardo na frente (nó próprio: balança), dobras, bordas douradas, emblema do sol alado
    tgrid = []
    ys = [1.94, 1.72, 1.50, 1.28, 1.05, 0.82, 0.60, 0.42]
    for r, y in enumerate(ys):
        t = r / (len(ys) - 1)
        half = 0.17 + 0.02 * math.sin(math.pi * t) - 0.03 * t
        z = 0.30 + 0.06 * math.sin(math.pi * min(1.0, (1.94 - y) / 1.4))
        tgrid.append([v(-half + 2 * half * c / 4, y, z + (0.012 if c % 2 else -0.004)) for c in range(5)])
    tgrid.append([v(-0.07, 0.30, 0.30), v(-0.035, 0.24, 0.305), v(0, 0.16, 0.31), v(0.035, 0.24, 0.305), v(0.07, 0.30, 0.30)])
    shell(tabard, CLOTH, tgrid, 0.025, lambda p: v(0, 0, 1), inner_mat=LINING)
    for c in (0, 4):
        tube(tabard, GOLD, [row[c] + v(0, 0, 0.012) for row in tgrid[:-1]], [0.012] * (len(tgrid) - 1), 4)
    tube(tabard, GOLD, [p + v(0, 0, 0.012) for p in tgrid[-2]], [0.012] * 5, 4)
    ec = v(0, 1.40, 0.38)
    oct8 = [ec + v(math.cos(math.radians(22.5 + k * 45)) * 0.07, math.sin(math.radians(22.5 + k * 45)) * 0.07, 0) for k in range(8)]
    solid(tabard, GOLD, oct8, v(0, 0, 1), 0.03)
    for k in range(8):
        a = math.radians(k * 45)
        d = v(math.cos(a), math.sin(a), 0)
        side = v(-d[1], d[0], 0)
        base = ec + d * 0.075
        solid(tabard, GOLD, [base - side * 0.022, base + side * 0.022, base + d * (0.09 if k % 2 == 0 else 0.055)], v(0, 0, 1), 0.016)
    bipyramid(tabard, GLOW, ec + v(0, 0, 0.02), v(0, 0, 1), 0.03, 0.025, 6)
    bipyramid(tabard, GOLD, v(0, 0.12, 0.31), v(0, 1, 0), 0.025, 0.045, 4)


def build_torso(spine, cape):
    def chest(y, rx, rz, keel, pec, scale=1.0):
        pts = []
        for i in range(12):
            a = math.radians(i * 30)
            r = 1.0 + (pec if i in (1, 11) else 0.0)
            p = v(math.sin(a) * rx * r * scale, y, math.cos(a) * rz * r * scale)
            if i == 0:
                p = p + v(0, 0, keel * scale)
            pts.append(p)
        return np.array(pts)

    prof = [(1.93, 0.34, 0.27, 0.02, 0.0), (2.06, 0.36, 0.285, 0.035, 0.0), (2.20, 0.39, 0.30, 0.05, 0.02), (2.36, 0.45, 0.33, 0.07, 0.06),
            (2.50, 0.48, 0.34, 0.07, 0.06), (2.62, 0.48, 0.32, 0.05, 0.03), (2.76, 0.36, 0.25, 0.02, 0.0)]
    loft(spine, ARMOR, [chest(*p) for p in prof])
    # lâminas da barriga com bordas douradas
    for (y0, y1) in ((1.96, 2.06), (2.05, 2.15), (2.14, 2.24)):
        a = chest(y0, 0.355, 0.282, 0.03, 0.0, 1.04)
        b = chest(y1, 0.37, 0.29, 0.04, 0.01, 1.04)
        loft(spine, ARMOR, [a, b], cap0=False, cap1=False)
        loft(spine, GOLD, [chest(y0 - 0.004, 0.355, 0.282, 0.03, 0.0, 1.05), chest(y0 + 0.014, 0.356, 0.283, 0.031, 0.0, 1.05)], cap0=False, cap1=False)
    loft(spine, GOLD, [chest(2.57, 0.479, 0.322, 0.052, 0.04, 1.03), chest(2.63, 0.476, 0.318, 0.048, 0.03, 1.03)])
    # filigrana em V no peito, sol em volta da gema e nervura nas costas
    for s in (1, -1):
        tube(spine, GOLD, [v(0.30 * s, 2.66, 0.22), v(0.22 * s, 2.52, 0.33), v(0.12 * s, 2.40, 0.40), v(0.05 * s, 2.30, 0.405)], [0.011, 0.011, 0.01, 0.008], 4)
        tube(spine, GOLD, [v(0.38 * s, 2.50, 0.22), v(0.30 * s, 2.36, 0.31), v(0.20 * s, 2.24, 0.33)], [0.009, 0.009, 0.007], 4)
    gc = v(0, 2.43, 0.425)
    for k in range(10):
        a = math.radians(k * 36 + 18)
        d = v(math.cos(a), math.sin(a), 0)
        side = v(-d[1], d[0], 0)
        base = gc + d * 0.055
        solid(spine, GOLD, [base - side * 0.018, base + side * 0.018, base + d * (0.08 if k % 2 == 0 else 0.05)], v(0, 0, 1), 0.018)
    solid(spine, GOLD, [v(0, 2.52, 0.41), v(0.06, 2.43, 0.405), v(0, 2.34, 0.41), v(-0.06, 2.43, 0.405)], v(0, 0, 1), 0.05)
    bipyramid(spine, GLOW, gc + v(0, 0, 0.012), v(0, 0, 1), 0.045, 0.04, 6)
    tube(spine, GOLD, [v(0, 2.70, -0.27), v(0, 2.40, -0.33), v(0, 2.10, -0.30), v(0, 1.98, -0.27)], [0.014, 0.016, 0.014, 0.012], 4)
    # gorjal em 3 lâminas
    for k, (y0, y1, r0, r1) in enumerate([(2.73, 2.80, 0.19, 0.175), (2.79, 2.86, 0.165, 0.15), (2.85, 2.93, 0.14, 0.12)]):
        loft(spine, ARMOR, [ring_xz(0, y0, -0.025, r0, r0 * 0.95, 10, 18), ring_xz(0, y1, -0.025, r1, r1 * 0.95, 10, 18)])
    loft(spine, GOLD, [ring_xz(0, 2.925, -0.025, 0.124, 0.118, 10, 18), ring_xz(0, 2.94, -0.025, 0.118, 0.112, 10, 18)])

    # gola/manto curto com dobras, barra rasgada e forro
    mantle = []
    for r, (y, rx, rz, cz) in enumerate([(2.98, 0.20, 0.20, -0.03), (2.86, 0.41, 0.32, -0.04), (2.73, 0.55, 0.39, -0.05), (2.60, 0.66, 0.45, -0.055)]):
        row = []
        for c in range(20):
            a = math.radians(9 + c * 18)
            fold = 1.0 + (0.03 if c % 2 else -0.015) * (r / 3)
            yy = y - (RNG.uniform(0.03, 0.12) if r == 3 and c % 2 else 0.0)
            row.append(v(math.sin(a) * rx * fold, yy, cz + math.cos(a) * rz * fold))
        mantle.append(row)
    shell(spine, CLOTH, mantle, 0.03, lambda p: v(p[0], 0.35, p[2] + 0.04), wrap=True, inner_mat=LINING)

    # capa longa (nó próprio: balança com o movimento), dobras, barra em farrapos, forro carmesim
    cgrid = []
    ys = [2.72, 2.45, 2.15, 1.85, 1.55, 1.25, 0.95, 0.65, 0.40]
    cols = 11
    for r, y in enumerate(ys):
        t = r / (len(ys) - 1)
        half = 0.40 + 0.38 * t
        row = []
        for c in range(cols):
            u = c / (cols - 1)
            x = -half + 2 * half * u
            z = -0.34 - 0.16 * t - 0.06 * (1 - (2 * u - 1) ** 2) - math.sin(u * math.pi * 4.0) * 0.045 * t
            yy = y - ((RNG.uniform(0.05, 0.42) if c % 2 else RNG.uniform(0.0, 0.1)) if r == len(ys) - 1 else 0.0)
            row.append(v(x, yy, z))
        cgrid.append(row)
    shell(cape, CLOTH, cgrid, 0.03, lambda p: v(0, 0.1, -1), inner_mat=LINING)
    for s in (1, -1):
        bipyramid(spine, GOLD, v(0.39 * s, 2.72, -0.30), v(0, 0, -1), 0.05, 0.035, 6)
        bipyramid(spine, GLOW, v(0.39 * s, 2.72, -0.34), v(0, 0, -1), 0.02, 0.02, 4)

    # ombreiras em 4 lâminas com rebites e lâminas-pena
    for s in (1, -1):
        c = v(0.60 * s, 2.70, -0.02)
        axis = norm(v(s, 0.75, 0))
        loft(spine, ARMOR, [ring_axis(c + axis * 0.15, axis, 0.08, 9), ring_axis(c + axis * 0.08, axis, 0.25, 9),
                            ring_axis(c - axis * 0.03, axis, 0.33, 9), ring_axis(c - axis * 0.15, axis, 0.355, 9)])
        loft(spine, GOLD, [ring_axis(c - axis * 0.14, axis, 0.366, 9), ring_axis(c - axis * 0.20, axis, 0.375, 9),
                           ring_axis(c - axis * 0.21, axis, 0.30, 9)], cap1=False)
        for k in range(3):
            off = 0.20 + k * 0.1
            sh = v(0.05 * s, -0.05, 0) * (k + 1)
            loft(spine, ARMOR, [ring_axis(c - axis * off + sh, axis, 0.31 + 0.01 * k, 9),
                                ring_axis(c - axis * (off + 0.1) + sh + v(0.02 * s, -0.02, 0), axis, 0.33 + 0.01 * k, 9)], cap0=False)
            loft(spine, GOLD, [ring_axis(c - axis * (off + 0.1) + sh + v(0.02 * s, -0.02, 0), axis, 0.335 + 0.01 * k, 9),
                               ring_axis(c - axis * (off + 0.13) + sh + v(0.025 * s, -0.025, 0), axis, 0.34 + 0.01 * k, 9),
                               ring_axis(c - axis * (off + 0.135) + sh + v(0.025 * s, -0.025, 0), axis, 0.28 + 0.01 * k, 9)], cap1=False)
        _, u, w = basis(axis)
        for k in range(6):
            a = math.radians(k * 60 + 20)
            p = c + axis * 0.02 + (u * math.cos(a) + w * math.sin(a)) * 0.27
            bipyramid(spine, SILVER, p, axis, 0.022, 0.02, 4)
        for k, (ln, off) in enumerate([(0.46, 0.00), (0.38, -0.09), (0.30, -0.17), (0.22, -0.24)]):
            base = c + axis * 0.02 + v(0.08 * s, -0.02, -0.12 + off)
            d = norm(v(0.55 * s, 0.75, -0.35 - k * 0.1))
            feather(spine, base, d, v(0, 0.3, 1), ln, 0.13, GOLD, GOLD, thickness=0.04)


def build_head(head):
    # capuz pontudo com dobras, aba na testa, abertura no rosto e forro carmesim por dentro
    N = 16
    specs = [(2.84, 0.23, 0.25, -0.02, 0.0), (2.96, 0.268, 0.295, -0.03, 0.0), (3.07, 0.283, 0.31, -0.045, 0.0),
             (3.19, 0.29, 0.316, -0.055, 0.0), (3.31, 0.27, 0.30, -0.07, 0.02), (3.43, 0.21, 0.245, -0.09, 0.05),
             (3.53, 0.14, 0.18, -0.10, 0.06)]
    rings = []
    for j, (y, rx, rz, cz, brow) in enumerate(specs):
        pts = []
        for i in range(N):
            a = math.radians(11.25 + i * 22.5)
            fold = 1.0 + ((0.025 if i % 2 else -0.012) if 0 < j < len(specs) - 1 else 0.0)
            p = v(math.sin(a) * rx * fold, y, cz + math.cos(a) * rz * fold)
            if i in (15, 0):
                p = p + v(0, 0, brow)
            pts.append(p)
        rings.append(np.array(pts))
    rings.append(np.array([v(0, 3.71, -0.09)]))
    skip = {(j, i) for j in (1, 2, 3) for i in (14, 15, 0, 1)}
    loft(head, CLOTH, rings, cap0=False, skip=skip)
    inner = [np.array([v(p[0] * 0.93, p[1], (p[2] - sp[3]) * 0.93 + sp[3]) for p in r]) for r, sp in zip(rings[:-1], specs)]
    inner.append(np.array([v(0, 3.66, -0.09)]))
    loft(head, LINING, inner, cap0=False, skip=skip, inward=True)
    # borda da abertura (une o capuz ao forro)
    for j in (1, 4):
        pts = [rings[j][i] for i in (13, 14, 15, 0, 1, 2)]
        tube(head, CLOTH, pts, [0.018] * len(pts), 4)
    # tiara dourada com gema na testa
    loft(head, GOLD, [ring_xz(0, 3.355, -0.078, 0.262, 0.293, N, 11.25, push={15: (0, 0, 0.022), 0: (0, 0, 0.022)}),
                      ring_xz(0, 3.395, -0.08, 0.25, 0.283, N, 11.25, push={15: (0, 0, 0.026), 0: (0, 0, 0.026)})], cap0=False, cap1=False)
    bipyramid(head, GLOW, v(0, 3.385, 0.245), v(0, 0, 1), 0.03, 0.03, 4)
    for s in (1, -1):
        feather(head, v(0.035 * s, 3.39, 0.235), v(s, 0.55, -0.15), v(0, 0, 1), 0.12, 0.05, GOLD, GOLD, thickness=0.02)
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
    R, r = 0.46, 0.04

    def arc(node, a0, a1, segs, radius, tube_r, sides, mat):
        rings = []
        for i in range(segs + 1):
            a = math.radians(a0 + (a1 - a0) * i / segs)
            p = c + v(math.cos(a) * radius, math.sin(a) * radius, 0)
            tangent = v(-math.sin(a), math.cos(a), 0)
            rings.append(ring_axis(p, tangent, tube_r, sides, phase_deg=30, ref=v(0, 0, 1)))
        loft(node, mat, rings)

    arc(halo, -10.0, 318.0, 24, R, r, 6, GLOW)
    arc(shard, 323.0, 355.0, 3, R, r, 6, GLOW)
    arc(halo, 0.0, 360.0, 28, 0.385, 0.012, 4, GLOW)
    for k in range(24):
        deg = k * 15 + 7.5
        if 318 < deg < 355:
            continue
        a = math.radians(deg)
        d = v(math.cos(a), math.sin(a), 0)
        side = v(-d[1], d[0], 0)
        base = c + d * 0.505 - v(0, 0, 0.02)
        ln = 0.22 if k % 2 == 0 else 0.12
        solid(halo, GOLD, [base - side * 0.03, base + side * 0.03, base + d * ln], v(0, 0, 1), 0.022)
    for deg in (45, 135, 225):
        a = math.radians(deg)
        d = v(math.cos(a), math.sin(a), 0)
        side = v(-d[1], d[0], 0)
        base = c + d * 0.5 - v(0, 0, 0.03)
        solid(halo, GOLD, [base - side * 0.045, base + side * 0.045, base + d * 0.36], v(0, 0, 1), 0.03)


def build_arm(spine, s):
    tag = "R" if s > 0 else "L"
    shoulder = Node("Shoulder_" + tag, v(0.56 * s, 2.62, -0.02), spine)
    elbow = Node("Elbow_" + tag, v(0.62 * s, 2.03, -0.02), shoulder)
    hand = Node("Hand" + tag, v(0.64 * s, 1.47, 0.0), elbow)

    tube(shoulder, ARMOR, [v(0.56 * s, 2.70, -0.02), v(0.585 * s, 2.50, -0.02), v(0.60 * s, 2.30, -0.02), v(0.62 * s, 2.04, -0.02)],
         [0.14, 0.13, 0.122, 0.105], 8, ref=v(0, 0, 1))
    # braçal (placa do lado de fora do braço) com friso
    g = []
    for (y, r) in ((2.48, 0.148), (2.30, 0.140), (2.14, 0.125)):
        g.append([v(0.595 * s + math.sin(math.radians(s * a)) * (r + 0.016), y, -0.02 + math.cos(math.radians(s * a)) * (r + 0.016)) for a in (20, 55, 90, 125, 160)])
    shell(shoulder, ARMOR, g, 0.02, lambda p, cx=0.6 * s: v(p[0] - cx, 0, p[2] + 0.02))
    tube(shoulder, GOLD, g[-1], [0.011] * 5, 4)
    # manga rasgada pendurada atrás do braço, com forro
    sleeve = []
    for r, (y, x0, x1, z) in enumerate([(2.62, 0.46, 0.74, -0.14), (2.35, 0.50, 0.80, -0.19), (2.05, 0.53, 0.86, -0.24),
                                        (1.75, 0.55, 0.90, -0.28), (1.42, 0.56, 0.93, -0.31), (1.08, 0.57, 0.95, -0.33)]):
        row = []
        for c in range(5):
            t = c / 4.0
            yy = y - ((RNG.uniform(0.08, 0.3) if c % 2 else RNG.uniform(0, 0.06)) if r == 5 else 0.0)
            row.append(v((x0 + (x1 - x0) * t) * s, yy, z - 0.05 * math.sin(t * math.pi) - (0.02 if c % 2 else 0)))
        sleeve.append(row)
    shell(shoulder, CLOTH, sleeve, 0.03, lambda p: v(0.5 * np.sign(p[0]), 0, -1), inner_mat=LINING)

    # cotoveleira pontuda com aba
    solid(elbow, GOLD, [v(0.62 * s + 0.1, 2.03, -0.11), v(0.62 * s, 2.14, -0.11), v(0.62 * s - 0.1, 2.03, -0.11), v(0.62 * s, 1.92, -0.11)], v(0, 0, -1), 0.15)
    solid(elbow, ARMOR, [v(0.62 * s + 0.12 * s, 2.08, -0.05), v(0.62 * s + 0.2 * s, 2.03, -0.02), v(0.62 * s + 0.12 * s, 1.97, -0.05)], v(s, 0, -0.3), 0.03)
    # antebraço com faixas douradas e punho alargado
    tube(elbow, ARMOR, [v(0.62 * s, 2.03, -0.02), v(0.63 * s, 1.85, -0.015), v(0.635 * s, 1.68, -0.01), v(0.64 * s, 1.56, 0.0)],
         [0.105, 0.112, 0.12, 0.10], 8, ref=v(0, 0, 1))
    for y0, y1 in ((1.90, 1.87), (1.78, 1.75)):
        tube(elbow, GOLD, [v(0.63 * s, y0, -0.015), v(0.632 * s, y1, -0.012)], [0.12, 0.122], 8, ref=v(0, 0, 1))
    tube(elbow, ARMOR, [v(0.636 * s, 1.70, -0.01), v(0.638 * s, 1.62, -0.005), v(0.64 * s, 1.58, 0.0)], [0.13, 0.145, 0.14], 8, ref=v(0, 0, 1))
    tube(elbow, GOLD, [v(0.638 * s, 1.62, -0.005), v(0.639 * s, 1.60, -0.003)], [0.148, 0.148], 8, ref=v(0, 0, 1))

    # mão: palma, placa dos nós dos dedos, dedos e polegar
    hx = 0.64 * s
    tube(hand, ARMOR, [v(hx, 1.57, 0.0), v(hx, 1.50, 0.005), v(hx, 1.45, 0.0)], [0.085, 0.095, 0.08], 8, ref=v(0, 0, 1))
    solid(hand, GOLD, [v(hx + 0.07 * s, 1.52, -0.05), v(hx + 0.075 * s, 1.52, 0.05), v(hx + 0.07 * s, 1.44, 0.05), v(hx + 0.065 * s, 1.44, -0.05)],
          v(s, 0, 0), 0.03)
    if s > 0:
        # punho fechado em volta do cabo (o cabo passa pela mão ao longo de +Z)
        gc = v(hx, 1.46, 0.0)
        for k in range(4):
            z = -0.06 + 0.04 * k
            pts = [gc + v(math.cos(math.radians(a)) * 0.062, math.sin(math.radians(a)) * 0.062, z) for a in (170, 215, 260, 305, 350)]
            tube(hand, ARMOR, pts, [0.024, 0.024, 0.023, 0.022, 0.02], 5, ref=v(0, 0, 1))
        tube(hand, ARMOR, [gc + v(-0.06, 0.04, 0.05), gc + v(-0.02, 0.07, 0.08), gc + v(0.03, 0.06, 0.09)], [0.026, 0.024, 0.02], 5, ref=v(0, 1, 0))
    else:
        # mão aberta e relaxada
        for k in range(4):
            z = -0.045 + 0.03 * k
            pts = [v(hx, 1.44, z), v(hx + 0.01, 1.37, z + 0.005), v(hx + 0.03, 1.31, z + 0.015)]
            tube(hand, ARMOR, pts, [0.02, 0.018, 0.015], 5, ref=v(0, 0, 1))
        tube(hand, ARMOR, [v(hx + 0.03, 1.47, 0.05), v(hx + 0.05, 1.41, 0.085), v(hx + 0.06, 1.37, 0.1)], [0.022, 0.019, 0.016], 5, ref=v(0, 1, 0))

    if s > 0:
        build_sword(hand)


def build_sword(hand):
    sword = Node("Sword", hand.pivot.copy(), hand)
    Node("SwordBase", hand.pivot + v(0, 0, 0.30), sword)
    Node("SwordTip", hand.pivot + v(0, 0, 2.44), sword)
    o = hand.pivot
    # pomo facetado com gema
    bipyramid(sword, GOLD, o + v(0, 0, -0.31), v(0, 0, 1), 0.065, 0.075, 8)
    bipyramid(sword, GLOW, o + v(0, 0, -0.39), v(0, 0, 1), 0.024, 0.03, 4)
    # cabo enrolado (couro + anéis dourados)
    zs = [-0.25 + k * 0.065 for k in range(8)]
    for k in range(7):
        tube(sword, LEATHER, [o + v(0, 0, zs[k] + 0.006), o + v(0, 0, zs[k + 1] - 0.006)], [0.043, 0.043], 6, ref=v(1, 0, 0))
        tube(sword, GOLD, [o + v(0, 0, zs[k + 1] - 0.007), o + v(0, 0, zs[k + 1] + 0.007)], [0.047, 0.047], 6, ref=v(1, 0, 0))
    # guarda alada (3 penas de cada lado) com gema
    loft(sword, GOLD, [ring_axis(o + v(0, 0, 0.18), v(0, 0, 1), 0.07, 8, 0.05), ring_axis(o + v(0, 0, 0.29), v(0, 0, 1), 0.07, 8, 0.05)])
    for s in (1, -1):
        for k, (ln, ang) in enumerate([(0.44, 18.0), (0.36, 38.0), (0.28, 58.0)]):
            d = norm(v(s * math.cos(math.radians(ang)), 0, math.sin(math.radians(ang))))
            feather(sword, o + v(0.05 * s, 0, 0.24), d, v(0, 1, 0), ln, 0.1, GOLD, GOLD, thickness=0.05)
    for y in (0.055, -0.055):
        bipyramid(sword, GLOW, o + v(0, y, 0.235), v(0, 1 if y > 0 else -1, 0), 0.03, 0.02, 4)
    loft(sword, GOLD, [ring_axis(o + v(0, 0, 0.29), v(0, 0, 1), 0.13, 6, 0.04), ring_axis(o + v(0, 0, 0.34), v(0, 0, 1), 0.12, 6, 0.035)])

    # lâmina flamejante: seção chanfrada (6 pontos), bordas onduladas, filete dourado no meio
    rings = []
    n = 18
    zs = [0.33 + k * (2.25 - 0.33) / (n - 1) for k in range(n)]
    hws = []
    for k, z in enumerate(zs):
        t = k / (n - 1)
        hw = 0.115 - 0.035 * t + (0.026 if k % 2 else -0.012) * (1 - 0.4 * t)
        th = 0.03 - 0.012 * t
        hws.append(hw)
        rings.append(np.array([o + v(-hw, 0, z), o + v(-hw * 0.38, th, z), o + v(hw * 0.38, th, z),
                               o + v(hw, 0, z), o + v(hw * 0.38, -th, z), o + v(-hw * 0.38, -th, z)]))
    rings.append(np.array([o + v(0, 0, 2.44)]))
    loft(sword, BLADE, rings)
    for sgn in (1, -1):
        pts = [o + v(0, sgn * (0.031 - 0.012 * (k / (n - 1)) + 0.002), zs[k]) for k in range(1, 13)]
        tube(sword, GOLD, pts, [0.007] * len(pts), 4, ref=v(1, 0, 0))

    # línguas de fogo low poly nas bordas (algumas bifurcadas) e na ponta
    for s in (1, -1):
        for k in range(1, n - 1, 2):
            z = zs[k]
            t = k / (n - 1)
            hw = hws[k]
            ln = 0.16 + RNG.uniform(0.0, 0.14) - 0.06 * t
            tip = o + v((hw + ln) * s, 0, z + 0.2 + RNG.uniform(0, 0.08))
            solid(sword, FIRE, [o + v(hw * s * 0.85, 0, z - 0.08), tip, o + v(hw * s * 0.85, 0, z + 0.06)], v(0, 1, 0), 0.016)
            if k % 4 == 1:
                tip2 = o + v((hw + ln * 0.6) * s, 0, z + 0.3)
                solid(sword, FIRE, [o + v(hw * s * 0.9, 0, z), tip2, o + v(hw * s * 0.9, 0, z + 0.1)], v(0, 1, 0), 0.014)
    solid(sword, FIRE, [o + v(-0.05, 0, 2.28), o + v(-0.01, 0, 2.72), o + v(0.05, 0, 2.28)], v(0, 1, 0), 0.016)
    solid(sword, FIRE, [o + v(-0.03, 0, 2.36), o + v(0.06, 0, 2.6), o + v(0.04, 0, 2.34)], v(0, 1, 0), 0.014)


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

    # osso / bordo de ataque (dourado) e garra no punho
    tube(wing, GOLD, [R0, (R0 + E) * 0.5 + v(0, 0.03, 0), E, (E + W) * 0.5 + v(0, 0.03, 0), W], [0.11, 0.105, 0.095, 0.085, 0.075], 6, ref=v(0, 0, 1))
    tube(tip, GOLD, [W, W + v(0.18, 0.16, -0.03), W + v(0.30, 0.24, -0.05)], [0.075, 0.05, 0.02], 6, ref=v(0, 0, 1))

    # escapulares (pequenas penas douradas na raiz)
    for i in range(5):
        t = 0.02 + 0.03 * i
        d = norm(v(0.1 + 0.1 * i, -1.0, -0.3))
        feather(wing, path(t) + nw * 0.06, d, nw, 0.34 - 0.02 * i, 0.15, FGOLD, FGOLD, thickness=0.03)

    # secundárias: penas longas penduradas (base dourada, ponta branca), e terciárias brancas na frente
    n_sec = 12
    for i in range(n_sec):
        t = 0.03 + 0.92 * i / (n_sec - 1)
        base = path(t) - nw * 0.035
        d = norm(v(0.16 + 0.55 * t, -1.0, -0.12))
        ln = 1.45 + 0.6 * math.sin(math.pi * (0.2 + 0.8 * t))
        feather(wing, base, d, nw, ln, 0.25, FGOLD, FWHITE, split=0.3, bend=0.05)
    for i in range(10):
        t = 0.08 + 0.84 * i / 9
        base = path(t) - nw * 0.012
        d = norm(v(0.2 + 0.5 * t, -1.0, -0.1))
        feather(wing, base, d, nw, 0.85 + 0.25 * math.sin(math.pi * t), 0.22, FWHITE, FWHITE, thickness=0.028, bend=0.04)

    # coberteiras douradas em 4 fileiras (escamas)
    for row, (off, ln, w, cnt) in enumerate([(0.0, 0.62, 0.22, 12), (0.22, 0.54, 0.21, 11), (0.42, 0.46, 0.2, 10), (0.60, 0.40, 0.19, 9)]):
        for i in range(cnt):
            t = 0.05 + 0.9 * i / (cnt - 1)
            d = norm(v(0.30 + 0.45 * t, -1.0, -0.08))
            base = path(t) + nw * (0.03 + 0.022 * row) + d * off
            feather(wing, base, d, nw, ln, w, FGOLD, FGOLD, thickness=0.035)

    # primárias: leque de 14 lâminas a partir do punho (ficam no nó WingTip, que dobra)
    xp = norm(v(1.0, 0.0, -0.22))
    yp = v(0, 1, 0)
    n_pri = 14
    for i in range(n_pri):
        ang = math.radians(-32 + i * 8.3)
        d = norm(xp * math.cos(ang) + yp * math.sin(ang))
        ln = 1.3 + 0.75 * math.sin(math.pi * (i + 1) / (n_pri + 1))
        base = W + xp * 0.022 * i + yp * 0.016 * i - nw * 0.02
        feather(tip, base, d, nw, ln, 0.21, FGOLD, FWHITE, split=0.28, bend=0.05)
    for i in range(8):
        ang = math.radians(-24 + i * 13.0)
        d = norm(xp * math.cos(ang) + yp * math.sin(ang))
        feather(tip, W + nw * 0.04 + d * 0.05, d, nw, 0.6, 0.18, FGOLD, FGOLD, thickness=0.035)
    # álula
    for i in range(3):
        d = norm(xp * 0.5 + yp * (0.9 + 0.15 * i))
        feather(tip, W + v(0.1, 0.12, 0) + nw * 0.05, d, nw, 0.32 - 0.05 * i, 0.12, FGOLD, FWHITE, split=0.45, thickness=0.03)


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
