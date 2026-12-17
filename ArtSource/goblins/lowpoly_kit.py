"""lowpoly_kit: build faceted low-poly (PS1-style) models in Python and export them as .glb.

No Blender needed: numpy + Pillow only. Built for WRATH (Unity 6, its own Editor/GlbImporter.cs) but the .glb is
plain glTF 2.0 and opens anywhere (Blender, three.js, gltf viewers).

Coordinates: Unity space. X right, Y up, Z forward (the model looks toward +Z), metres, feet on y = 0.
The exporter mirrors X and flips the winding for glTF; Unity's importer undoes both.

Building blocks
    m = Materials([("Skin", (0.3, 0.29, 0.28)), ("Glow", (1, .72, .25), dict(emissive=(1, .72, .25), strength=6))])
    root = Node("Goblin", (0, 0, 0))
    spine = Node("Spine", (0, 0.62, 0), root)        # pivot = the joint the game code rotates
    blob(spine, "Skin", (0, 0.8, 0), 0.18, 0.2, 0.12) # geometry is written in MODEL coordinates
    export_glb(root, "goblin.glb", m)
    preview(root, m, "goblin_preview.png")           # 4 views, flat shaded, PS1-ish
    compare("ref.jpg", "goblin_preview.png", "compare.png")

Shapes: blob (ellipsoid), tube (limb through points), loft (rings -> surface), box, solid (flat plate/blade/ear),
cone, torus (ring/halo), chain, spikes. Node(mirror=True) mirrors everything added to it in X (left side).
Helpers for reference photos: palette(path, k) dominant colours, proportions(path) height/width of the subject.
"""
import json, math, os, struct
import numpy as np
from PIL import Image, ImageDraw

# ----------------------------------------------------------------------------------------------- materials
class Materials:
    """List of (name, base_rgb_linear, options). options: metallic, roughness, emissive (linear rgb), strength."""
    def __init__(self, items):
        self.items = []
        for it in items:
            name, base = it[0], it[1]
            opt = dict(metallic=0.0, roughness=0.85, emissive=(0, 0, 0), strength=1.0)
            if len(it) > 2: opt.update(it[2])
            self.items.append((name, tuple(base), opt))
        self.index = {n: i for i, (n, _, _) in enumerate(self.items)}

    def base(self, name): return self.items[self.index[name]][1]
    def emissive(self, name):
        o = self.items[self.index[name]][2]
        return tuple(min(1.0, e * o["strength"] * 0.35) for e in o["emissive"])

# ----------------------------------------------------------------------------------------------- nodes
def v(x, y, z): return np.array([x, y, z], dtype=np.float64)

def _n(a):
    l = np.linalg.norm(a)
    return a / l if l > 1e-12 else a

class Node:
    """A transform the game can animate. pivot = joint position in model coordinates."""
    def __init__(self, name, pivot, parent=None, mirror=False):
        self.name, self.pivot, self.parent = name, np.asarray(pivot, float), parent
        self.children, self.tris, self.mirror = [], {}, mirror
        if parent is not None: parent.children.append(self)

    def tri(self, mat, a, b, c, center=None, out=None):
        a, b, c = (np.asarray(p, float).copy() for p in (a, b, c))
        if self.mirror:
            for p in (a, b, c): p[0] = -p[0]
            if center is not None: center = np.asarray(center, float) * (-1, 1, 1)
            if out is not None: out = np.asarray(out, float) * (-1, 1, 1)
        n = np.cross(b - a, c - a)
        if np.linalg.norm(n) < 1e-12: return
        hint = (a + b + c) / 3 - center if center is not None else np.asarray(out, float)
        if np.dot(n, hint) < 0: b, c = c, b
        self.tris.setdefault(mat, []).append((a, b, c))

    def all(self):
        yield self
        for ch in self.children: yield from ch.all()

    def find(self, name):
        return next((n for n in self.all() if n.name == name), None)

def tri_count(root): return sum(len(t) for n in root.all() for t in n.tris.values())

# ----------------------------------------------------------------------------------------------- shapes
def ring_xz(c, rx, rz, n, phase=0.0, push=None):
    """Horizontal ring around point c. Angle 0 = +Z (front), grows toward +X. push: {i: (dx,dy,dz)}."""
    pts = []
    for i in range(n):
        a = math.radians(phase + i * 360.0 / n)
        p = v(c[0] + math.sin(a) * rx, c[1], c[2] + math.cos(a) * rz)
        if push and i in push: p = p + np.asarray(push[i], float)
        pts.append(p)
    return np.array(pts)

def ring_axis(c, axis, r1, n, r2=None, phase=0.0):
    axis = _n(np.asarray(axis, float))
    ref = v(0, 0, 1) if abs(axis[2]) < 0.9 else v(1, 0, 0)
    u = _n(np.cross(axis, ref)); w = _n(np.cross(axis, u)); r2 = r1 if r2 is None else r2
    c = np.asarray(c, float)
    return np.array([c + u * math.cos(math.radians(phase + i * 360 / n)) * r1
                     + w * math.sin(math.radians(phase + i * 360 / n)) * r2 for i in range(n)])

def _fan(node, mat, ring, out):
    c = ring.mean(0)
    for i in range(len(ring)): node.tri(mat, c, ring[i], ring[(i + 1) % len(ring)], out=out)

def loft(node, mat, rings, cap0=True, cap1=True):
    """Connect rings (same point count, or a single point = tip) into a closed surface."""
    rings = [np.atleast_2d(np.asarray(r, float)) for r in rings]
    cents = [r.mean(0) for r in rings]
    for j in range(len(rings) - 1):
        A, B = rings[j], rings[j + 1]; c = (cents[j] + cents[j + 1]) / 2
        if len(B) == 1:
            for i in range(len(A)): node.tri(mat, A[i], A[(i + 1) % len(A)], B[0], center=c)
        elif len(A) == 1:
            for i in range(len(B)): node.tri(mat, A[0], B[i], B[(i + 1) % len(B)], center=c)
        else:
            for i in range(len(A)):
                i2 = (i + 1) % len(A)
                node.tri(mat, A[i], A[i2], B[i2], center=c); node.tri(mat, A[i], B[i2], B[i], center=c)
    if cap0 and len(rings[0]) > 2: _fan(node, mat, rings[0], cents[0] - cents[1])
    if cap1 and len(rings[-1]) > 2: _fan(node, mat, rings[-1], cents[-1] - cents[-2])

def blob(node, mat, c, rx, ry, rz, n=6, k=3, phase=0.0, push=None):
    """Low-poly ellipsoid: n sides, k rings between the poles. push(ring_i, point_i) -> offset, for lumps."""
    c = np.asarray(c, float); rings = [c + (0, ry, 0)]
    for i in range(1, k + 1):
        phi = math.pi * i / (k + 1); s = math.sin(phi)
        r = ring_xz(c + (0, ry * math.cos(phi), 0), rx * s, rz * s, n, phase + (i % 2) * 180 / n)
        if push: r = np.array([p + np.asarray(push(i, j), float) for j, p in enumerate(r)])
        rings.append(r)
    rings.append(c - (0, ry, 0)); loft(node, mat, rings)

def tube(node, mat, points, radii, sides=5, cap0=True, cap1=True, phase=0.0):
    """Limb through points with a radius per point (arms, legs, poles, tails)."""
    pts = [np.asarray(p, float) for p in points]; rings = []
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        rings.append(ring_axis(p, d, radii[i], sides, phase=phase))
    loft(node, mat, rings, cap0, cap1)

def cone(node, mat, base, tip, r, sides=5): loft(node, mat, [ring_axis(base, np.asarray(tip) - base, r, sides), tip])

def box(node, mat, c, size, rot_y=0.0):
    c = np.asarray(c, float); sx, sy, sz = (s / 2 for s in size)
    ca, sa = math.cos(rot_y), math.sin(rot_y)
    def R(x, z): return (x * ca + z * sa, -x * sa + z * ca)
    rings = []
    for y in (-sy, sy):
        rings.append([c + (R(x, z)[0], y, R(x, z)[1]) for x, z in ((-sx, -sz), (sx, -sz), (sx, sz), (-sx, sz))])
    loft(node, mat, rings)

def solid(node, mat, outline, normal, thickness):
    """Flat convex plate from an outline (ears, blades, cloth flaps, armour plates)."""
    o = np.asarray(outline, float); c = o.mean(0); nn = _n(np.asarray(normal, float)) * thickness / 2
    for i in range(len(o)):
        a, b = o[i], o[(i + 1) % len(o)]
        node.tri(mat, c + nn, a, b, center=c); node.tri(mat, c - nn, a, b, center=c)

def torus(node, mat, c, normal, R, r, segs=8, sides=4, a0=0.0, a1=360.0):
    """Ring (halo, earring, belt). a0..a1 = arc in degrees (leave a gap for a cracked halo)."""
    normal = _n(np.asarray(normal, float)); ref = v(0, 0, 1) if abs(normal[2]) < 0.9 else v(1, 0, 0)
    u = _n(np.cross(normal, ref)); w = _n(np.cross(normal, u)); c = np.asarray(c, float)
    full = abs(a1 - a0) >= 359.9; count = segs if full else segs + 1
    pts = [c + (u * math.cos(math.radians(a0 + (a1 - a0) * i / segs)) + w * math.sin(math.radians(a0 + (a1 - a0) * i / segs))) * R
           for i in range(count)]
    if full: pts.append(pts[0])
    tube(node, mat, pts, [r] * len(pts), sides, cap0=not full, cap1=not full)

def chain(node, mat, p0, p1, links=5, r=0.012):
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    for i in range(links):
        a = p0 + (p1 - p0) * (i / links); b = p0 + (p1 - p0) * ((i + 1) / links)
        tube(node, mat, [a, b], [r, r], 3)

def spikes(node, mat, c, axis, ring_r, n, length, r=0.012):
    """n spikes pointing outward from a ring (crown of thorns, spiked bracers)."""
    axis = _n(np.asarray(axis, float)); pts = ring_axis(c, axis, ring_r, n)
    for p in pts: cone(node, mat, p, p + _n(p - np.asarray(c, float)) * length, r, 3)

# ----------------------------------------------------------------------------------------------- export
def export_glb(root, path, mats, generator="lowpoly_kit"):
    """Writes a .glb: one glTF node per Node (translation = pivot offset), one primitive per material."""
    bin_, views, accs, meshes, nodes = bytearray(), [], [], [], []
    def view(data, target):
        while len(bin_) % 4: bin_.append(0)
        views.append({"buffer": 0, "byteOffset": len(bin_), "byteLength": len(data), "target": target})
        bin_.extend(data); return len(views) - 1
    def acc(arr, comp, typ, target, mm=False):
        a = {"bufferView": view(arr.tobytes(), target), "componentType": comp, "count": int(arr.shape[0]), "type": typ}
        if mm: a["min"] = [float(x) for x in arr.min(0)]; a["max"] = [float(x) for x in arr.max(0)]
        accs.append(a); return len(accs) - 1
    alln = list(root.all()); idx = {id(n): i for i, n in enumerate(alln)}
    for n in alln:
        e = {"name": n.name}
        t = n.pivot - (n.parent.pivot if n.parent is not None else np.zeros(3))
        if np.linalg.norm(t) > 1e-9: e["translation"] = [float(-t[0]), float(t[1]), float(t[2])]
        if n.children: e["children"] = [idx[id(c)] for c in n.children]
        if n.tris:
            prims = []
            for mat in sorted(n.tris, key=lambda m: mats.index[m]):
                tris = n.tris[mat]
                pos = np.zeros((len(tris) * 3, 3), np.float32); nor = np.zeros_like(pos)
                for k, (a, b, c) in enumerate(tris):
                    fn = _n(np.cross(b - a, c - a))
                    for j, p in enumerate((a, c, b)):
                        lp = p - n.pivot; pos[k * 3 + j] = (-lp[0], lp[1], lp[2]); nor[k * 3 + j] = (-fn[0], fn[1], fn[2])
                ii = np.arange(len(pos), dtype=np.uint16 if len(pos) < 65535 else np.uint32)
                prims.append({"attributes": {"POSITION": acc(pos, 5126, "VEC3", 34962, True),
                                             "NORMAL": acc(nor, 5126, "VEC3", 34962)},
                              "indices": acc(ii, 5123 if ii.dtype == np.uint16 else 5125, "SCALAR", 34963),
                              "material": mats.index[mat], "mode": 4})
            meshes.append({"name": n.name + "_Mesh", "primitives": prims}); e["mesh"] = len(meshes) - 1
        nodes.append(e)
    materials = []
    for name, base, o in mats.items:
        m = {"name": name, "pbrMetallicRoughness": {"baseColorFactor": [*base, 1.0],
                                                    "metallicFactor": o["metallic"], "roughnessFactor": o["roughness"]}}
        if max(o["emissive"]) > 0:
            m["emissiveFactor"] = list(o["emissive"])
            if o["strength"] != 1.0: m["extensions"] = {"KHR_materials_emissive_strength": {"emissiveStrength": o["strength"]}}
        materials.append(m)
    g = {"asset": {"version": "2.0", "generator": generator}, "extensionsUsed": ["KHR_materials_emissive_strength"],
         "scene": 0, "scenes": [{"name": root.name, "nodes": [0]}], "nodes": nodes, "meshes": meshes,
         "materials": materials, "accessors": accs, "bufferViews": views, "buffers": [{"byteLength": 0}]}
    while len(bin_) % 4: bin_.append(0)
    g["buffers"][0]["byteLength"] = len(bin_)
    js = json.dumps(g, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(bin_)))
        f.write(struct.pack("<II", len(js), 0x4E4F534A)); f.write(js)
        f.write(struct.pack("<II", len(bin_), 0x004E4942)); f.write(bin_)
    return tri_count(root)

# ----------------------------------------------------------------------------------------------- preview
def _srgb(c): return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.clip(c, 0, None), 1 / 2.4) - 0.055)

def render(root, mats, yaw_deg=30, pitch_deg=10, size=360, bg=(34, 16, 20), extra=()):
    """Flat-shaded painter's render of the model (orthographic). Returns a PIL image. extra = more roots."""
    tris = []
    for r in (root, *extra):
        for n in r.all():
            for mat, ts in n.tris.items():
                for t in ts: tris.append((mat, *t))
    if not tris: return Image.new("RGB", (size, size), bg)
    ya, pa = math.radians(yaw_deg), math.radians(pitch_deg)
    Ry = np.array([[math.cos(ya), 0, math.sin(ya)], [0, 1, 0], [-math.sin(ya), 0, math.cos(ya)]])
    Rx = np.array([[1, 0, 0], [0, math.cos(pa), -math.sin(pa)], [0, math.sin(pa), math.cos(pa)]])
    R = Rx @ Ry
    P = np.array([[t[1], t[2], t[3]] for t in tris]) @ R.T          # (T, 3, 3)
    lo, hi = P.reshape(-1, 3).min(0), P.reshape(-1, 3).max(0)
    scale = 0.86 * size / max(hi[0] - lo[0], hi[1] - lo[1], 1e-6); mid = (lo + hi) / 2
    L = _n(v(-0.4, 0.7, 0.6))
    img = Image.new("RGB", (size, size), bg); d = ImageDraw.Draw(img)
    order = np.argsort(P[:, :, 2].mean(1))                           # +Z = toward the viewer: draw far (small z) first
    for k in order:
        a, b, c = P[k]; nrm = _n(np.cross(b - a, c - a))
        if nrm[2] <= 0: continue                                     # back face
        mat = tris[k][0]
        col = np.asarray(mats.base(mat)) * (0.35 + 0.75 * max(0.0, float(nrm @ L))) + np.asarray(mats.emissive(mat))
        rgb = tuple(int(x) for x in np.clip(_srgb(np.clip(col, 0, 1)) * 255, 0, 255))
        pts = [((p[0] - mid[0]) * scale + size / 2, size / 2 - (p[1] - mid[1]) * scale) for p in (a, b, c)]
        d.polygon(pts, fill=rgb)
    return img

def preview(root, mats, out, views=((0, 8), (35, 10), (90, 5), (180, 10)), size=360, label=None):
    """Sheet with several views: front, 3/4, side, back. Returns the path."""
    ims = [render(root, mats, y, p, size) for y, p in views]
    sheet = Image.new("RGB", (size * len(ims), size + (24 if label else 0)), (20, 10, 12))
    for i, im in enumerate(ims): sheet.paste(im, (i * size, 24 if label else 0))
    if label: ImageDraw.Draw(sheet).text((8, 6), label, fill=(230, 210, 180))
    sheet.save(out); return out

def compare(ref_path, preview_path, out, height=420):
    """Reference photo on the left, preview sheet on the right, same height: check silhouette and proportions."""
    a = Image.open(ref_path).convert("RGB"); b = Image.open(preview_path).convert("RGB")
    a = a.resize((int(a.width * height / a.height), height)); b = b.resize((int(b.width * height / b.height), height))
    s = Image.new("RGB", (a.width + b.width + 8, height), (0, 0, 0)); s.paste(a, (0, 0)); s.paste(b, (a.width + 8, 0))
    s.save(out); return out

# ----------------------------------------------------------------------------------------------- reference helpers
def palette(path, k=8):
    """Dominant colours of a reference (ignores near-white/near-uniform background). Returns [(hex, share)]."""
    im = Image.open(path).convert("RGB"); im.thumbnail((200, 200))
    px = np.asarray(im).reshape(-1, 3)
    bg = np.median(np.concatenate([np.asarray(im)[0], np.asarray(im)[-1]]), 0)
    px = px[np.abs(px.astype(int) - bg).sum(1) > 40]
    if len(px) == 0: return []
    q = Image.fromarray(px.reshape(-1, 1, 3).astype(np.uint8)).quantize(k, method=Image.Quantize.MEDIANCUT)
    pal = q.getpalette()[:k * 3]; counts = np.bincount(np.asarray(q).ravel(), minlength=k)
    out = [('#%02x%02x%02x' % tuple(pal[i * 3:i * 3 + 3]), counts[i] / counts.sum()) for i in np.argsort(-counts)]
    return [(h, round(float(s), 3)) for h, s in out if s > 0]

def proportions(path):
    """Bounding box of the subject (pixels that differ from the corner background): (height/width, box)."""
    a = np.asarray(Image.open(path).convert("RGB")).astype(int)
    bg = np.median(np.stack([a[0, 0], a[0, -1], a[-1, 0], a[-1, -1]]), 0)
    mask = np.abs(a - bg).sum(2) > 60
    ys, xs = np.nonzero(mask)
    if len(xs) == 0: return None, None
    box_ = (int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max()))
    return round((box_[3] - box_[1]) / max(1, box_[2] - box_[0]), 2), box_

# ----------------------------------------------------------------------------------------------- existing models
def load_glb(path):
    """Read a .glb (any glTF with node TRS, indexed or not) into (root Node, Materials) for preview/lineup.
    Geometry ends up in model coordinates (Unity space, X mirrored back)."""
    data = open(path, "rb").read()
    jl = struct.unpack("<I", data[12:16])[0]; g = json.loads(data[20:20 + jl])
    bin_ = data[20 + jl + 8:]
    def arr(ai):
        a = g["accessors"][ai]; bv = g["bufferViews"][a["bufferView"]]
        comp = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}[a["componentType"]]
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(bin_, comp, a["count"] * n, off).reshape(a["count"], n) if n > 1 else \
               np.frombuffer(bin_, comp, a["count"], off)
    items = []
    for i, m in enumerate(g.get("materials", [])):
        pbr = m.get("pbrMetallicRoughness", {}); base = pbr.get("baseColorFactor", [0.6, 0.6, 0.6, 1])[:3]
        strength = m.get("extensions", {}).get("KHR_materials_emissive_strength", {}).get("emissiveStrength", 1.0)
        items.append((f"m{i}_{m.get('name', '')}", tuple(base), dict(emissive=tuple(m.get("emissiveFactor", (0, 0, 0))), strength=strength)))
    if not items: items = [("m0_default", (0.6, 0.6, 0.6))]
    mats = Materials(items); names = [it[0] for it in items]
    root = Node(os.path.basename(path), (0, 0, 0))
    def quat(q):
        x, y, z, w = q
        return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    def walk(ni, M):
        nd = g["nodes"][ni]; L = np.eye(4)
        if "matrix" in nd: L = np.array(nd["matrix"]).reshape(4, 4).T
        else:
            L[:3, :3] = quat(nd.get("rotation", (0, 0, 0, 1))) @ np.diag(nd.get("scale", (1, 1, 1)))
            L[:3, 3] = nd.get("translation", (0, 0, 0))
        W = M @ L
        if "mesh" in nd:
            for p in g["meshes"][nd["mesh"]]["primitives"]:
                P = arr(p["attributes"]["POSITION"]).astype(float)
                P = (W[:3, :3] @ P.T).T + W[:3, 3]; P[:, 0] *= -1          # glTF -> Unity: mirror X back
                idx = arr(p["indices"]).astype(int) if "indices" in p else np.arange(len(P))
                mat = names[p.get("material", 0)] if p.get("material", 0) < len(names) else names[0]
                for k in range(0, len(idx) - 2, 3):
                    a, b, c = P[idx[k]], P[idx[k + 2]], P[idx[k + 1]]        # undo the winding flip too
                    root.tris.setdefault(mat, []).append((a, b, c))
        for ch in nd.get("children", []): walk(ch, W)
    for ni in g["scenes"][g.get("scene", 0)]["nodes"]: walk(ni, np.eye(4))
    return root, mats

def lineup(items, out, yaw_deg=20, pitch_deg=6, height=520, bg=(34, 16, 20), label=None):
    """Several models side by side at TRUE scale (same metres per pixel). items: [(root, mats, name), ...]."""
    ya, pa = math.radians(yaw_deg), math.radians(pitch_deg)
    Ry = np.array([[math.cos(ya), 0, math.sin(ya)], [0, 1, 0], [-math.sin(ya), 0, math.cos(ya)]])
    Rx = np.array([[1, 0, 0], [0, math.cos(pa), -math.sin(pa)], [0, math.sin(pa), math.cos(pa)]])
    R = Rx @ Ry; L = _n(v(-0.4, 0.7, 0.6))
    prepared, x, tallest = [], 0.0, 0.0
    for root, mats, name in items:
        tris = [(mats, mat, np.array(t)) for n in root.all() for mat, ts in n.tris.items() for t in ts]
        P = np.array([t[2] for t in tris]) @ R.T
        lo, hi = P.reshape(-1, 3).min(0), P.reshape(-1, 3).max(0)
        P[:, :, 0] += x - lo[0]; prepared.append((tris, P, name, x, hi[0] - lo[0], lo[1]))
        x += (hi[0] - lo[0]) + 0.4; tallest = max(tallest, hi[1] - lo[1])
    scale = 0.85 * (height - 40) / max(tallest, 1e-6); W = int(x * scale) + 20
    img = Image.new("RGB", (W, height + (24 if label else 0)), bg); d = ImageDraw.Draw(img); top = 24 if label else 0
    ground = height - 30
    for tris, P, name, x0, w, ylo in prepared:
        order = np.argsort(P[:, :, 2].mean(1))
        for k in order:
            a, b, c = P[k]; nrm = _n(np.cross(b - a, c - a))
            if nrm[2] <= 0: continue
            mats, mat = tris[k][0], tris[k][1]
            col = np.asarray(mats.base(mat)) * (0.35 + 0.75 * max(0.0, float(nrm @ L))) + np.asarray(mats.emissive(mat))
            rgb = tuple(int(q) for q in np.clip(_srgb(np.clip(col, 0, 1)) * 255, 0, 255))
            d.polygon([(10 + p[0] * scale, top + ground - (p[1] - ylo) * scale) for p in (a, b, c)], fill=rgb)
        d.text((10 + x0 * scale, top + ground + 8), name, fill=(230, 210, 180))
    if label: d.text((8, 6), label, fill=(230, 210, 180))
    img.save(out); return out

# ----------------------------------------------------------------------------------------------- v2 shapes
def _triangulate(p2):
    """Ear clipping for a simple polygon (concave is fine). Returns index triples."""
    n = len(p2); idx = list(range(n))
    area = sum(p2[i][0] * p2[(i + 1) % n][1] - p2[(i + 1) % n][0] * p2[i][1] for i in range(n))
    if area < 0: idx.reverse()
    def cross(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    def inside(p, a, b, c):
        return cross(a, b, p) >= -1e-12 and cross(b, c, p) >= -1e-12 and cross(c, a, p) >= -1e-12
    out, guard = [], 0
    while len(idx) > 3 and guard < 10000:
        guard += 1; found = False
        for i in range(len(idx)):
            a, b, c = idx[i - 1], idx[i], idx[(i + 1) % len(idx)]
            if cross(p2[a], p2[b], p2[c]) <= 1e-12: continue
            if any(inside(p2[j], p2[a], p2[b], p2[c]) for j in idx if j not in (a, b, c)): continue
            out.append((a, b, c)); idx.pop(i); found = True; break
        if not found: break
    for i in range(1, len(idx) - 1): out.append((idx[0], idx[i], idx[i + 1]))
    return out

def extrude(node, mat, outline, normal, depth, side_mat=None):
    """Plate from a 3D outline (roughly planar, CONCAVE allowed): torn ears, tattered cloth, jagged blades,
    mitres, pennants. normal = which way the front faces; depth = thickness."""
    P = np.asarray(outline, float); c = P.mean(0); nrm = _n(np.asarray(normal, float))
    ref = v(0, 1, 0) if abs(nrm[1]) < 0.9 else v(1, 0, 0)
    u = _n(np.cross(ref, nrm)); w = np.cross(nrm, u)
    p2 = [(float((p - c) @ u), float((p - c) @ w)) for p in P]
    F, B = P + nrm * depth / 2, P - nrm * depth / 2
    for a, b, cc in _triangulate(p2):
        node.tri(mat, F[a], F[b], F[cc], out=nrm); node.tri(mat, B[a], B[b], B[cc], out=-nrm)
    area = sum(p2[i][0] * p2[(i + 1) % len(p2)][1] - p2[(i + 1) % len(p2)][0] * p2[i][1] for i in range(len(p2)))
    sgn = 1.0 if area > 0 else -1.0
    for i in range(len(P)):
        j = (i + 1) % len(P); o = np.cross(P[j] - P[i], nrm) * sgn
        node.tri(side_mat or mat, F[i], F[j], B[j], out=o); node.tri(side_mat or mat, F[i], B[j], B[i], out=o)

def lathe(node, mat, base, profile, sides=8, phase=0.0, rz_scale=1.0):
    """Turned shape around a vertical axis at `base`: profile = [(radius, height), ...] bottom to top, r=0 = point."""
    base = np.asarray(base, float); rings = []
    for r, y in profile:
        rings.append(base + (0, y, 0) if r <= 1e-6 else ring_xz(base + (0, y, 0), r, r * rz_scale, sides, phase))
    loft(node, mat, rings, cap0=profile[0][0] > 1e-6, cap1=profile[-1][0] > 1e-6)

def sheet(node, mat, grid, back_mat=None):
    """Double-sided cloth from a grid of 3D points (rows x cols): capes, banners, lappets, rags."""
    G = np.asarray(grid, float)
    for r in range(G.shape[0] - 1):
        for c in range(G.shape[1] - 1):
            a, b, d, e = G[r, c], G[r, c + 1], G[r + 1, c + 1], G[r + 1, c]
            nrm = np.cross(b - a, e - a)
            if np.linalg.norm(nrm) < 1e-12: nrm = np.cross(d - b, e - b)
            for m, o in ((mat, nrm), (back_mat or mat, -nrm)):
                node.tri(m, a, b, d, out=o); node.tri(m, a, d, e, out=o)

def chain_links(node, mat, p0, p1, n=4, R=0.025, r=0.007):
    """A real chain: n links from p0 to p1, alternating 90 degrees."""
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float); d = _n(p1 - p0)
    ref = v(0, 0, 1) if abs(d[2]) < 0.9 else v(1, 0, 0)
    a1 = _n(np.cross(d, ref)); a2 = np.cross(d, a1)
    for i in range(n):
        cpos = p0 + (p1 - p0) * ((i + 0.5) / n)
        torus(node, mat, cpos, a1 if i % 2 == 0 else a2, R, r, segs=6, sides=3)

def teeth(node, mat, p0, p1, n, length, down=(0, -1, 0), r=0.008):
    """A row of small cone teeth from p0 to p1, pointing `down` (use (0,1,0) for a lower jaw)."""
    p0, p1, dn = np.asarray(p0, float), np.asarray(p1, float), _n(np.asarray(down, float))
    for i in range(n):
        p = p0 + (p1 - p0) * (i / max(1, n - 1))
        cone(node, mat, p, p + dn * length * (0.75 + 0.5 * ((i * 7) % 3) / 2), r, 3)
