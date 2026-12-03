using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Wrath.EditorTools;

// Gera o cavaleiro do WRATH (design próprio) por código: malha low-poly em partes rígidas + textura pixel art 256x256,
// exporta .glb (glTF 2.0) e confere lendo de volta com o GlbModel (o mesmo código do importador do Unity).
// Tudo é montado no espaço do Unity: +X direita, +Y cima, +Z frente; o personagem olha para +Z, pés em y = 0.
struct V3
{
    public float X, Y, Z;
    public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
    public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
    public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);
    public float Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public V3 Cross(V3 b) => new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public float Len => MathF.Sqrt(Dot(this));
    public V3 Norm => Len > 1e-12f ? this * (1f / Len) : this;
    public static V3 Lerp(V3 a, V3 b, float t) => a + (b - a) * t;
}

struct Q   // quaternião na convenção do Unity
{
    public float X, Y, Z, W;
    public Q(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
    public static readonly Q I = new Q(0, 0, 0, 1);
    public bool IsI => X == 0 && Y == 0 && Z == 0 && W == 1;
    public static Q Axis(V3 axis, float deg) { var a = axis.Norm; float h = deg * MathF.PI / 360f, s = MathF.Sin(h); return new Q(a.X * s, a.Y * s, a.Z * s, MathF.Cos(h)); }
    public static Q operator *(Q a, Q b) => new Q(
        a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
        a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
    // rotação cujas colunas são x, y, z (ortonormais, z = x × y)
    public static Q Basis(V3 x, V3 y, V3 z)
    {
        float m00 = x.X, m10 = x.Y, m20 = x.Z, m01 = y.X, m11 = y.Y, m21 = y.Z, m02 = z.X, m12 = z.Y, m22 = z.Z, tr = m00 + m11 + m22;
        if (tr > 0) { float s = MathF.Sqrt(tr + 1) * 2; return new Q((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, s / 4); }
        if (m00 > m11 && m00 > m22) { float s = MathF.Sqrt(1 + m00 - m11 - m22) * 2; return new Q(s / 4, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
        if (m11 > m22) { float s = MathF.Sqrt(1 + m11 - m00 - m22) * 2; return new Q((m01 + m10) / s, s / 4, (m12 + m21) / s, (m02 - m20) / s); }
        { float s = MathF.Sqrt(1 + m22 - m00 - m11) * 2; return new Q((m02 + m20) / s, (m12 + m21) / s, s / 4, (m10 - m01) / s); }
    }
}

struct Xf
{
    public V3 X, Y, Z, T;
    public V3 Dir(V3 v) => X * v.X + Y * v.Y + Z * v.Z;
    public V3 Pt(V3 v) => Dir(v) + T;
    public static Xf Id => new Xf { X = new V3(1, 0, 0), Y = new V3(0, 1, 0), Z = new V3(0, 0, 1) };
    public static Xf operator *(Xf p, Xf c) => new Xf { X = p.Dir(c.X), Y = p.Dir(c.Y), Z = p.Dir(c.Z), T = p.Pt(c.T) };
    public static Xf Trs(V3 t, Q q, float sx = 1, float sy = 1, float sz = 1)
    {
        float x = q.X, y = q.Y, z = q.Z, w = q.W, n = MathF.Sqrt(x * x + y * y + z * z + w * w);
        x /= n; y /= n; z /= n; w /= n;
        return new Xf
        {
            X = new V3(1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w)) * sx,
            Y = new V3(2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w)) * sy,
            Z = new V3(2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y)) * sz,
            T = t,
        };
    }
    public static Xf Look(V3 fwd, V3 up) { var z = fwd.Norm; var x = up.Cross(z).Norm; return new Xf { X = x, Y = z.Cross(x), Z = z }; }
}

class Mesh
{
    public const int Armor = 0, Cloth = 1;
    public string Name;
    public readonly List<V3> P = new List<V3>(), N = new List<V3>();
    public readonly List<float> UV = new List<float>();
    public readonly List<int>[] Sub = { new List<int>(), new List<int>() };
    public Mesh(string name) { Name = name; }
    public int Tris => (Sub[0].Count + Sub[1].Count) / 3;

    int Vert(V3 p, V3 n, (float u, float v) t) { P.Add(p); N.Add(n); UV.Add(t.u); UV.Add(t.v); return P.Count - 1; }

    // triângulo virado para "hint" (frente no Unity = horário visto de fora; normal = (b-a)×(c-a))
    public void Tri(int mat, V3 a, V3 b, V3 c, (float, float) ta, (float, float) tb, (float, float) tc, V3 hint, V3? na = null, V3? nb = null, V3? nc = null)
    {
        var n = (b - a).Cross(c - a);
        if (n.Len < 1e-10f) return;
        if (hint.Dot(n) < 0) { (b, c) = (c, b); (tb, tc) = (tc, tb); (nb, nc) = (nc, nb); n = -n; }
        n = n.Norm;
        var s = Sub[mat];
        s.Add(Vert(a, na ?? n, ta)); s.Add(Vert(b, nb ?? n, tb)); s.Add(Vert(c, nc ?? n, tc));
    }

    public void Quad(int mat, V3 a, V3 b, V3 c, V3 d, (float, float) ta, (float, float) tb, (float, float) tc, (float, float) td, V3 hint, V3[] sn = null)
    {
        var n = (c - a).Cross(d - b);
        if (hint.Dot(n) < 0) { (b, d) = (d, b); (tb, td) = (td, tb); if (sn != null) sn = new[] { sn[0], sn[3], sn[2], sn[1] }; n = -n; }
        Tri(mat, a, b, c, ta, tb, tc, n, sn?[0], sn?[1], sn?[2]);
        Tri(mat, a, c, d, ta, tc, td, n, sn?[0], sn?[2], sn?[3]);
    }

    public static V3[] Ring(V3 c, V3 U, V3 V, float ru, float rv, int sides, float keel = 0, float phase = -90)
    {
        var p = new V3[sides];
        for (int k = 0; k < sides; k++)
        {
            float a = (phase + 360f * k / sides) * MathF.PI / 180f;
            p[k] = c + U * (ru * MathF.Cos(a)) + V * (rv * MathF.Sin(a));
        }
        if (keel != 0 && sides % 2 == 0) p[sides / 2] = p[sides / 2] + V * keel;   // quina na frente (+V)
        return p;
    }

    // Tubo entre anéis (o primeiro anel fica no topo da área de UV). smooth = normais médias das faces vizinhas.
    public void Loft(int mat, IList<V3[]> rings, IList<V3> cs, Rc r, bool smooth, bool capFirst = false, bool capLast = false,
                     Rc? capRc = null, V3? apexFirst = null, V3? apexLast = null)
    {
        int n = rings.Count, sides = rings[0].Length;
        var t = new float[n];
        float total = 0;
        for (int i = 1; i < n; i++) { total += (cs[i] - cs[i - 1]).Len; t[i] = total; }
        for (int i = 0; i < n; i++) t[i] = total > 0 ? t[i] / total : i / (float)(n - 1);
        V3[,] vn = null;
        if (smooth)
        {
            vn = new V3[n, sides];
            for (int i = 0; i + 1 < n; i++)
            {
                var axis = (cs[i] + cs[i + 1]) * 0.5f;
                for (int k = 0; k < sides; k++)
                {
                    int k1 = (k + 1) % sides;
                    V3 a = rings[i][k], b = rings[i][k1], c = rings[i + 1][k1], d = rings[i + 1][k];
                    var fn = (c - a).Cross(d - b).Norm;
                    if (fn.Dot((a + b + c + d) * 0.25f - axis) < 0) fn = -fn;
                    vn[i, k] += fn; vn[i, k1] += fn; vn[i + 1, k1] += fn; vn[i + 1, k] += fn;
                }
            }
        }
        for (int i = 0; i + 1 < n; i++)
        {
            var axis = (cs[i] + cs[i + 1]) * 0.5f;
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                V3 a = rings[i][k], b = rings[i][k1], c = rings[i + 1][k1], d = rings[i + 1][k];
                float s0 = k / (float)sides, s1 = (k + 1) / (float)sides;
                var sn = smooth ? new[] { vn[i, k].Norm, vn[i, k1].Norm, vn[i + 1, k1].Norm, vn[i + 1, k].Norm } : null;
                Quad(mat, a, b, c, d, r.At(s0, t[i]), r.At(s1, t[i]), r.At(s1, t[i + 1]), r.At(s0, t[i + 1]), (a + b + c + d) * 0.25f - axis, sn);
            }
        }
        if (capFirst) Cap(mat, rings[0], apexFirst ?? cs[0], cs[0] - cs[1], capRc ?? r);
        if (capLast) Cap(mat, rings[n - 1], apexLast ?? cs[n - 1], cs[n - 1] - cs[n - 2], capRc ?? r);
    }

    public void Cap(int mat, V3[] ring, V3 apex, V3 outward, Rc r)
    {
        int sides = ring.Length;
        for (int k = 0; k < sides; k++)
        {
            int k1 = (k + 1) % sides;
            float a0 = 2 * MathF.PI * k / sides, a1 = 2 * MathF.PI * k1 / sides;
            Tri(mat, apex, ring[k], ring[k1], r.At(0.5f, 0.5f),
                r.At(0.5f + 0.5f * MathF.Cos(a0), 0.5f + 0.5f * MathF.Sin(a0)), r.At(0.5f + 0.5f * MathF.Cos(a1), 0.5f + 0.5f * MathF.Sin(a1)), outward);
        }
    }

    // anéis verticais: cada linha = { y, rx, rz, quina, dz }; a primeira linha é a de cima
    public void VLoft(int mat, float[][] rows, int sides, Rc r, bool smooth, float cx = 0, bool capTop = false, bool capBottom = false,
                      Rc? capRc = null, float apexTopDy = 0, float apexBottomDy = 0)
    {
        var rings = new List<V3[]>(); var cs = new List<V3>();
        foreach (var w in rows)
        {
            var c = new V3(cx, w[0], w.Length > 4 ? w[4] : 0);
            cs.Add(c);
            rings.Add(Ring(c, new V3(1, 0, 0), new V3(0, 0, 1), w[1], w[2], sides, w.Length > 3 ? w[3] : 0));
        }
        Loft(mat, rings, cs, r, smooth, capTop, capBottom, capRc, cs[0] + new V3(0, apexTopDy, 0), cs[^1] + new V3(0, apexBottomDy, 0));
    }

    // front: textura só da face +Z (frente da caixa); as outras usam r
    public void Box(int mat, V3 c, V3 h, Rc r, Q? rot = null, Rc? front = null)
    {
        var x = Xf.Trs(c, rot ?? Q.I);
        V3 P(float sx, float sy, float sz) => x.Pt(new V3(sx * h.X, sy * h.Y, sz * h.Z));
        void F(V3 n, V3 a, V3 b, V3 cc, V3 d, Rc? rr = null) { var q = rr ?? r; Quad(mat, a, b, cc, d, q.At(0, 0), q.At(1, 0), q.At(1, 1), q.At(0, 1), x.Dir(n)); }
        F(new V3(1, 0, 0), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), P(1, -1, -1));
        F(new V3(-1, 0, 0), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), P(-1, -1, 1));
        F(new V3(0, 1, 0), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));
        F(new V3(0, -1, 0), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
        F(new V3(0, 0, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), P(1, -1, 1), front);
        F(new V3(0, 0, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), P(-1, -1, -1));
    }

    public void Ellipsoid(int mat, V3 c, V3 rad, int sides, int stacks, Rc r)
    {
        var rings = new List<V3[]>(); var cs = new List<V3>();
        for (int j = 1; j < stacks; j++)
        {
            float ph = MathF.PI * j / stacks, s = MathF.Sin(ph);
            var cc = c + new V3(0, MathF.Cos(ph) * rad.Y, 0);
            cs.Add(cc); rings.Add(Ring(cc, new V3(1, 0, 0), new V3(0, 0, 1), rad.X * s, rad.Z * s, sides));
        }
        Loft(mat, rings, cs, r, true, true, true, null, c + new V3(0, rad.Y, 0), c - new V3(0, rad.Y, 0));
    }

    public void Octa(int mat, V3 c, float rad, Rc r)
    {
        var ring = new[] { c + new V3(rad, 0, 0), c + new V3(0, 0, rad), c - new V3(rad, 0, 0), c - new V3(0, 0, rad) };
        Cap(mat, ring, c + new V3(0, rad, 0), new V3(0, 1, 0), r);
        Cap(mat, ring, c - new V3(0, rad, 0), new V3(0, -1, 0), r);
    }

    // grade (s, t em 0..1) para pano; rotUv = comprimento no eixo u da textura
    // from: se dado, cada quad fica virado para longe desse ponto (em vez de usar hint)
    public void Panel(int mat, Func<float, float, V3> pos, int cols, int rows, Rc r, bool rotUv, V3 hint, V3? from = null)
    {
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                float s0 = i / (float)cols, s1 = (i + 1) / (float)cols, t0 = j / (float)rows, t1 = (j + 1) / (float)rows;
                (float, float) U(float s, float t) => rotUv ? r.At(t, s) : r.At(s, t);
                V3 a = pos(s0, t0), b = pos(s1, t0), c = pos(s1, t1), d = pos(s0, t1);
                Quad(mat, a, b, c, d, U(s0, t0), U(s1, t0), U(s1, t1), U(s0, t1), from.HasValue ? (a + b + c + d) * 0.25f - from.Value : hint);
            }
    }
}

class Node
{
    public string Name; public V3 T; public Q R; public Mesh Mesh;
    public readonly List<Node> Kids = new List<Node>();
    public Node(string name, V3 t, Q? r = null) { Name = name; T = t; R = r ?? Q.I; }
    public Node Add(Node n) { Kids.Add(n); return n; }
    public Mesh M => Mesh ??= new Mesh(Name);
    public IEnumerable<Node> All() { yield return this; foreach (var k in Kids) foreach (var n in k.All()) yield return n; }
}

static class Glb
{
    // Unity → glTF: x espelhado, ordem do triângulo trocada, v invertido; rotação (x, -y, -z, w)
    public static byte[] Write(Node root, byte[] png, string generator)
    {
        var nodes = root.All().ToList();
        var bin = new MemoryStream();
        var views = new JsonArray(); var accs = new JsonArray(); var meshes = new JsonArray();
        int AddView(byte[] data, int target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var v = new JsonObject { ["buffer"] = 0, ["byteOffset"] = (int)bin.Length, ["byteLength"] = data.Length };
            if (target != 0) v["target"] = target;
            bin.Write(data, 0, data.Length);
            views.Add(v); return views.Count - 1;
        }
        int Acc(int view, int comp, int count, string type, float[] min = null, float[] max = null)
        {
            var a = new JsonObject { ["bufferView"] = view, ["componentType"] = comp, ["count"] = count, ["type"] = type };
            if (min != null) { a["min"] = new JsonArray(min.Select(f => (JsonNode)f).ToArray()); a["max"] = new JsonArray(max.Select(f => (JsonNode)f).ToArray()); }
            accs.Add(a); return accs.Count - 1;
        }
        static byte[] Bytes(float[] f) { var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length); return b; }

        var meshIndex = new Dictionary<Node, int>();
        foreach (var nd in nodes)
        {
            var m = nd.Mesh;
            if (m == null || m.Tris == 0) continue;
            var prims = new JsonArray();
            for (int mat = 0; mat < 2; mat++)
            {
                // cada primitiva leva só os próprios vértices (o importador duplica atributos compartilhados entre primitivas)
                var idx = m.Sub[mat];
                if (idx.Count == 0) continue;
                int vc = idx.Count;
                var pos = new float[vc * 3]; var nrm = new float[vc * 3]; var uv = new float[vc * 2];
                float[] mn = { float.MaxValue, float.MaxValue, float.MaxValue }, mx = { float.MinValue, float.MinValue, float.MinValue };
                for (int i = 0; i < vc; i++)
                {
                    int s = idx[i];
                    pos[i * 3] = -m.P[s].X; pos[i * 3 + 1] = m.P[s].Y; pos[i * 3 + 2] = m.P[s].Z;
                    nrm[i * 3] = -m.N[s].X; nrm[i * 3 + 1] = m.N[s].Y; nrm[i * 3 + 2] = m.N[s].Z;
                    uv[i * 2] = m.UV[s * 2]; uv[i * 2 + 1] = 1f - m.UV[s * 2 + 1];
                    for (int k = 0; k < 3; k++) { mn[k] = Math.Min(mn[k], pos[i * 3 + k]); mx[k] = Math.Max(mx[k], pos[i * 3 + k]); }
                }
                int pa = Acc(AddView(Bytes(pos), 34962), 5126, vc, "VEC3", mn, mx);
                int na = Acc(AddView(Bytes(nrm), 34962), 5126, vc, "VEC3");
                int ta = Acc(AddView(Bytes(uv), 34962), 5126, vc, "VEC2");
                bool big = vc > 65535;
                var ib = new byte[idx.Count * (big ? 4 : 2)];
                for (int t = 0; t < idx.Count; t += 3)
                {
                    int[] tri = { t, t + 2, t + 1 };
                    for (int k = 0; k < 3; k++)
                    {
                        if (big) BitConverter.GetBytes((uint)tri[k]).CopyTo(ib, (t + k) * 4);
                        else BitConverter.GetBytes((ushort)tri[k]).CopyTo(ib, (t + k) * 2);
                    }
                }
                int ia = Acc(AddView(ib, 34963), big ? 5125 : 5123, idx.Count, "SCALAR");
                prims.Add(new JsonObject
                {
                    ["attributes"] = new JsonObject { ["POSITION"] = pa, ["NORMAL"] = na, ["TEXCOORD_0"] = ta },
                    ["indices"] = ia, ["material"] = mat, ["mode"] = 4,
                });
            }
            meshes.Add(new JsonObject { ["name"] = m.Name, ["primitives"] = prims });
            meshIndex[nd] = meshes.Count - 1;
        }
        int imgView = AddView(png, 0);
        var jn = new JsonArray();
        foreach (var nd in nodes)
        {
            var o = new JsonObject { ["name"] = nd.Name };
            if (nd.T.X != 0 || nd.T.Y != 0 || nd.T.Z != 0) o["translation"] = new JsonArray(-nd.T.X, nd.T.Y, nd.T.Z);
            if (!nd.R.IsI) o["rotation"] = new JsonArray(nd.R.X, -nd.R.Y, -nd.R.Z, nd.R.W);
            if (meshIndex.TryGetValue(nd, out int mi)) o["mesh"] = mi;
            if (nd.Kids.Count > 0) o["children"] = new JsonArray(nd.Kids.Select(k => (JsonNode)nodes.IndexOf(k)).ToArray());
            jn.Add(o);
        }
        while (bin.Length % 4 != 0) bin.WriteByte(0);
        JsonObject Mat(string name, float metal, float rough, bool cloth)
        {
            var o = new JsonObject
            {
                ["name"] = name,
                ["pbrMetallicRoughness"] = new JsonObject { ["baseColorTexture"] = new JsonObject { ["index"] = 0 }, ["metallicFactor"] = metal, ["roughnessFactor"] = rough },
            };
            if (cloth) { o["alphaMode"] = "MASK"; o["alphaCutoff"] = 0.5f; o["doubleSided"] = true; }
            return o;
        }
        var doc = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = generator },
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
            ["nodes"] = jn, ["meshes"] = meshes, ["accessors"] = accs, ["bufferViews"] = views,
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = (int)bin.Length }),
            ["images"] = new JsonArray(new JsonObject { ["bufferView"] = imgView, ["mimeType"] = "image/png", ["name"] = "knight_atlas" }),
            ["samplers"] = new JsonArray(new JsonObject { ["magFilter"] = 9728, ["minFilter"] = 9728, ["wrapS"] = 33071, ["wrapT"] = 33071 }),
            ["textures"] = new JsonArray(new JsonObject { ["sampler"] = 0, ["source"] = 0 }),
            ["materials"] = new JsonArray(Mat("Knight_Armor", 0.35f, 0.55f, false), Mat("Knight_Cloth", 0f, 0.95f, true)),
        };
        var json = Encoding.UTF8.GetBytes(doc.ToJsonString());
        int jl = (json.Length + 3) & ~3;
        var binBytes = bin.ToArray();
        var outS = new MemoryStream();
        void U32(uint v) => outS.Write(BitConverter.GetBytes(v));
        U32(0x46546C67); U32(2); U32((uint)(12 + 8 + jl + 8 + binBytes.Length));
        U32((uint)jl); U32(0x4E4F534A); outS.Write(json); for (int i = json.Length; i < jl; i++) outS.WriteByte(0x20);
        U32((uint)binBytes.Length); U32(0x004E4942); outS.Write(binBytes);
        return outS.ToArray();
    }
}

class Part
{
    public V3[] P, N; public float[] UV; public int[] Idx;
    public byte[] Tex; public int TW, TH;
    public V3 Tint = new V3(1, 1, 1), Emis;
    public bool Cut, Two; public float CutAt = 0.5f;
}

class Img
{
    public int W, H; public byte[] Rgba; public float[] Zb;
    public Img(int w, int h) { W = w; H = h; Rgba = new byte[w * h * 4]; Zb = new float[w * h]; }
    public void Blit(Img s, int ox, int oy) { for (int y = 0; y < s.H; y++) Buffer.BlockCopy(s.Rgba, y * s.W * 4, Rgba, ((oy + y) * W + ox) * 4, s.W * 4); }
    public Img Half()
    {
        var o = new Img(W / 2, H / 2);
        for (int y = 0; y < o.H; y++)
            for (int x = 0; x < o.W; x++)
                for (int k = 0; k < 4; k++)
                {
                    int s = 0;
                    for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++) s += Rgba[((y * 2 + dy) * W + x * 2 + dx) * 4 + k];
                    o.Rgba[(y * o.W + x) * 4 + k] = (byte)(s / 4);
                }
        return o;
    }
}

static class View
{
    public class Cam { public V3 Pos; public Xf B; public float F; public int W, H; }
    public static Cam Look(V3 pos, V3 target, float vfov, int w, int h) =>
        new Cam { Pos = pos, B = Xf.Look(target - pos, new V3(0, 1, 0)), F = (h / 2f) / MathF.Tan(vfov * MathF.PI / 360f), W = w, H = h };

    static int Mod(int a, int m) => ((a % m) + m) % m;

    public static Img Render(List<Part> parts, Cam c, C top, C bottom)
    {
        var img = new Img(c.W, c.H);
        for (int y = 0; y < c.H; y++)
        {
            var g = C.L(top, bottom, y / (float)c.H);
            for (int x = 0; x < c.W; x++) { int i = (y * c.W + x) * 4; img.Rgba[i] = (byte)(g.R * 255); img.Rgba[i + 1] = (byte)(g.G * 255); img.Rgba[i + 2] = (byte)(g.B * 255); img.Rgba[i + 3] = 255; }
        }
        var L1 = new V3(-0.45f, 0.75f, 0.55f).Norm; var L2 = new V3(0.7f, 0.25f, -0.65f).Norm;
        foreach (var p in parts)
        {
            int n = p.P.Length;
            var sx = new float[n]; var sy = new float[n]; var iz = new float[n]; var ok = new bool[n];
            for (int v = 0; v < n; v++)
            {
                var d = p.P[v] - c.Pos;
                float x = d.Dot(c.B.X), y = d.Dot(c.B.Y), z = d.Dot(c.B.Z);
                ok[v] = z > 0.01f; if (!ok[v]) continue;
                sx[v] = c.W / 2f + x / z * c.F; sy[v] = y / z * c.F; iz[v] = 1f / z;
            }
            for (int t = 0; t + 2 < p.Idx.Length; t += 3)
            {
                int a = p.Idx[t], b = p.Idx[t + 1], d = p.Idx[t + 2];
                if (!ok[a] || !ok[b] || !ok[d]) continue;
                float area = (sx[b] - sx[a]) * (sy[d] - sy[a]) - (sy[b] - sy[a]) * (sx[d] - sx[a]);
                if (MathF.Abs(area) < 1e-9f) continue;
                bool front = area < 0f;
                if (!front && !p.Two) continue;
                int c0 = Math.Max(0, (int)MathF.Floor(Math.Min(sx[a], Math.Min(sx[b], sx[d])))), c1 = Math.Min(c.W - 1, (int)MathF.Ceiling(Math.Max(sx[a], Math.Max(sx[b], sx[d]))));
                float minY = Math.Min(sy[a], Math.Min(sy[b], sy[d])), maxY = Math.Max(sy[a], Math.Max(sy[b], sy[d]));
                int r0 = Math.Max(0, (int)MathF.Floor(c.H / 2f - maxY)), r1 = Math.Min(c.H - 1, (int)MathF.Ceiling(c.H / 2f - minY));
                for (int r = r0; r <= r1; r++)
                {
                    float Y = c.H / 2f - (r + 0.5f);
                    for (int col = c0; col <= c1; col++)
                    {
                        float X = col + 0.5f;
                        float w0 = ((sx[d] - sx[b]) * (Y - sy[b]) - (sy[d] - sy[b]) * (X - sx[b])) / area;
                        float w1 = ((sx[a] - sx[d]) * (Y - sy[d]) - (sy[a] - sy[d]) * (X - sx[d])) / area;
                        float w2 = 1f - w0 - w1;
                        if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                        float izp = w0 * iz[a] + w1 * iz[b] + w2 * iz[d];
                        int pi = r * c.W + col;
                        if (izp <= img.Zb[pi]) continue;
                        var col3 = p.Tint;
                        if (p.Tex != null && p.UV != null)
                        {
                            float u = (w0 * p.UV[a * 2] * iz[a] + w1 * p.UV[b * 2] * iz[b] + w2 * p.UV[d * 2] * iz[d]) / izp;
                            float vv = (w0 * p.UV[a * 2 + 1] * iz[a] + w1 * p.UV[b * 2 + 1] * iz[b] + w2 * p.UV[d * 2 + 1] * iz[d]) / izp;
                            int tx = Mod((int)MathF.Floor(u * p.TW), p.TW), ty = Mod((int)MathF.Floor((1f - vv) * p.TH), p.TH);
                            int s = (ty * p.TW + tx) * 4;
                            if (p.Cut && p.Tex[s + 3] < p.CutAt * 255f) continue;
                            col3 = new V3(p.Tex[s] / 255f * col3.X, p.Tex[s + 1] / 255f * col3.Y, p.Tex[s + 2] / 255f * col3.Z);
                        }
                        img.Zb[pi] = izp;
                        var nrm = (p.N[a] * w0 + p.N[b] * w1 + p.N[d] * w2).Norm;
                        if (!front) nrm = -nrm;
                        float lum = 0.3f + 0.72f * Math.Max(0f, nrm.Dot(L1)) + 0.28f * Math.Max(0f, nrm.Dot(L2));
                        var o = col3 * lum + p.Emis;
                        int dst = pi * 4;
                        img.Rgba[dst] = (byte)Math.Min(255f, o.X * 255f);
                        img.Rgba[dst + 1] = (byte)Math.Min(255f, o.Y * 255f);
                        img.Rgba[dst + 2] = (byte)Math.Min(255f, o.Z * 255f);
                    }
                }
            }
        }
        return img;
    }

    // Lê um .glb (pelo GlbModel, como o Unity) e devolve as partes no espaço do mundo; "named" recebe a matriz de cada nó.
    public static void Collect(GlbModel g, Xf world, List<Part> parts, Dictionary<string, Xf> named)
    {
        var texCache = new Dictionary<int, (byte[], int, int)>();
        static float Gm(float v) => MathF.Pow(Math.Clamp(v, 0f, 1f), 1f / 2.2f);
        void Walk(int ni, Xf parent)
        {
            g.GetUnityTrs(ni, out var t, out var r, out var s);
            var w = parent * Xf.Trs(new V3(t[0], t[1], t[2]), new Q(r[0], r[1], r[2], r[3]), s[0], s[1], s[2]);
            var node = g.Nodes[ni];
            if (node.Name != null) named[node.Name] = w;
            if (node.Mesh >= 0)
            {
                var md = g.BuildMesh(node.Mesh);
                var P = new V3[md.VertexCount]; var N = new V3[md.VertexCount];
                for (int i = 0; i < md.VertexCount; i++)
                {
                    P[i] = w.Pt(new V3(md.Positions[i * 3], md.Positions[i * 3 + 1], md.Positions[i * 3 + 2]));
                    N[i] = md.Normals != null ? w.Dir(new V3(md.Normals[i * 3], md.Normals[i * 3 + 1], md.Normals[i * 3 + 2])).Norm : new V3(0, 1, 0);
                }
                for (int sm = 0; sm < md.SubMeshes.Count; sm++)
                {
                    var part = new Part { P = P, N = N, UV = md.UV0, Idx = md.SubMeshes[sm] };
                    int mi = md.SubMeshMaterials[sm];
                    if (mi >= 0)
                    {
                        var mat = g.Materials[mi];
                        part.Tint = new V3(Gm(mat.BaseColor[0]), Gm(mat.BaseColor[1]), Gm(mat.BaseColor[2]));
                        part.Emis = new V3(Gm(mat.Emissive[0]), Gm(mat.Emissive[1]), Gm(mat.Emissive[2])) * 0.85f;
                        part.Cut = mat.AlphaMode == "MASK"; part.CutAt = mat.AlphaCutoff; part.Two = mat.DoubleSided;
                        if (mat.BaseColorTexture >= 0)
                        {
                            int src = g.Textures[mat.BaseColorTexture].Source;
                            if (!texCache.TryGetValue(src, out var tx)) { var px = Png.Decode(g.Images[src].Bytes, out int tw, out int th, out _); tx = (px, tw, th); texCache[src] = tx; }
                            (part.Tex, part.TW, part.TH) = tx;
                        }
                    }
                    parts.Add(part);
                }
            }
            foreach (int k in node.Children) Walk(k, w);
        }
        foreach (int root in g.SceneRoots) Walk(root, world);
    }
}

static class Program
{
    static V3 V(float x, float y, float z) => new V3(x, y, z);
    static float[] R(float y, float rx, float rz, float keel = 0, float dz = 0) => new[] { y, rx, rz, keel, dz };
    static float Smooth(float e0, float e1, float x) { float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f); return t * t * (3 - 2 * t); }
    const int A = Mesh.Armor, CL = Mesh.Cloth;

    // ---------------- corpo inteiro (partes rígidas com pivô nas juntas; pose montada com IK de dois ossos) ----------------
    // Pose: guarda diagonal com a espada nas duas mãos (direita junto da guarda, esquerda junto do pomo).
    static readonly V3 SwordAt = new V3(0.05f, 1.07f, 0.36f);         // ponto da pega da espada (mundo)
    static readonly V3 SwordDir = new V3(-0.5f, 0.75f, 0.45f).Norm;   // direção da lâmina (mundo)
    const float SwordGrip = -0.128f;                                  // y da pega no modelo da espada (ver LoadSword)

    static Q ToQ(Xf x) => Q.Basis(x.X, x.Y, x.Z);
    // orientação de um filho relativa ao pai: inversa(pai) * mundo
    static Xf Local(Xf p, Xf w)
    {
        V3 L(V3 v) => V(v.Dot(p.X), v.Dot(p.Y), v.Dot(p.Z));
        return new Xf { X = L(w.X), Y = L(w.Y), Z = L(w.Z) };
    }
    static V3 LocalPt(Xf p, V3 w) { var d = w - p.T; return V(d.Dot(p.X), d.Dot(p.Y), d.Dot(p.Z)); }
    // osso de "from" até "to": o filho fica em -Y; Z = "front" sem a componente ao longo do osso
    static Xf Bone(V3 from, V3 to, V3 front)
    {
        var y = (from - to).Norm; var z = (front - y * front.Dot(y)).Norm;
        return new Xf { X = y.Cross(z), Y = y, Z = z, T = from };
    }
    // IK de dois ossos: devolve a junta do meio (cotovelo/joelho), deslocada para o lado de "pole"
    static V3 Ik(string name, V3 s, V3 w, float l1, float l2, V3 pole, out V3 perp)
    {
        var d = w - s; var dir = d.Norm;
        if (d.Len > l1 + l2) Console.WriteLine($"  aviso: {name} não alcança ({d.Len:0.000} > {l1 + l2:0.000})");
        float len = Math.Clamp(d.Len, MathF.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-4f);
        perp = (pole - dir * pole.Dot(dir)).Norm;
        float ca = Math.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1f, 1f);
        return s + dir * (l1 * ca) + perp * (l1 * MathF.Sqrt(1 - ca * ca));
    }

    static Node BuildKnight()
    {
        var root = new Node("Knight", V(0, 0, 0));
        var hips = root.Add(new Node("Hips", V(0, 0.96f, 0)));
        BuildHips(hips.M);
        var torso = hips.Add(new Node("Torso", V(0, 0.08f, 0)));
        BuildTorso(torso.M);
        var head = torso.Add(new Node("Head", V(0, 0.48f, 0), Q.Axis(V(0, 1, 0), 12f) * Q.Axis(V(1, 0, 0), 8f)));
        BuildHead(head.M);
        var torsoW = Xf.Trs(V(0, 1.04f, 0), Q.I);
        var d = SwordDir; var e = (V(0, 0, 1) - d * d.Dot(V(0, 0, 1))).Norm;
        var swordW = new Xf { X = e, Y = d, Z = e.Cross(d), T = SwordAt };   // +Y lâmina, +X fio
        foreach (int sd in new[] { 1, -1 })
        {
            string S = sd > 0 ? "_R" : "_L";
            var pa = torso.Add(new Node("Pauldron" + S, V(0.235f * sd, 0.4f, 0), Q.Axis(V(0, 0, 1), -8f * sd)));
            BuildPauldron(pa.M, sd);
            // braço: punho fechado em volta da pega (eixo da pega = +Z da mão, dorso = +X * lado), pulso 10 cm acima do punho
            var fist = SwordAt + d * ((sd > 0 ? -0.06f : -0.17f) - SwordGrip);
            var shoulder = torsoW.Pt(V(0.25f * sd, 0.38f, 0));
            var toSh = shoulder - fist + V(0.12f * sd, -0.1f, 0); var hy = (toSh - d * toSh.Dot(d)).Norm;
            var handW = new Xf { X = hy.Cross(d), Y = hy, Z = d, T = fist + hy * 0.1f };
            var elbow = Ik("braço" + S, shoulder, handW.T, 0.29f, 0.262f, V(0.8f * sd, -0.5f, -0.35f), out var ep);
            var uaW = Bone(shoulder, elbow, -ep); var faW = Bone(elbow, handW.T, -ep);
            var ua = torso.Add(new Node("UpperArm" + S, V(0.25f * sd, 0.38f, 0), ToQ(Local(torsoW, uaW))));
            BuildUpperArm(ua.M);
            var fa = ua.Add(new Node("Forearm" + S, V(0, -0.29f, 0), ToQ(Local(uaW, faW))));
            BuildForearm(fa.M);
            var hand = fa.Add(new Node("Hand" + S, V(0, -0.262f, 0), ToQ(Local(faW, handW))));
            BuildHand(hand.M, sd);
            // encaixe da arma (+Y lâmina, +X fio): Grip_R = ponto da pega da espada; Grip_L = centro do punho esquerdo
            hand.Add(new Node("Grip" + S, sd > 0 ? LocalPt(handW, SwordAt) : V(0, -0.1f, 0), ToQ(Local(handW, swordW))));
            // perna: IK do quadril ao tornozelo, joelho para a frente, pé chato no chão
            var hip = V(0.105f * sd, 0.9f, 0);
            var ankle = sd > 0 ? V(0.17f, 0.11f, -0.07f) : V(-0.15f, 0.11f, 0.11f);
            var knee = Ik("perna" + S, hip, ankle, 0.42f, 0.4f, V(0.2f * sd, 0, 1), out var kp);
            var thW = Bone(hip, knee, kp); var shW = Bone(knee, ankle, kp);
            var footW = Xf.Trs(ankle, Q.Axis(V(0, 1, 0), sd > 0 ? 24f : -6f));
            var th = hips.Add(new Node("Thigh" + S, V(0.105f * sd, -0.06f, 0), ToQ(thW)));
            BuildThigh(th.M);
            var sn = th.Add(new Node("Shin" + S, V(0, -0.42f, 0), ToQ(Local(thW, shW))));
            BuildShin(sn.M);
            var ft = sn.Add(new Node("Foot" + S, V(0, -0.4f, 0), ToQ(Local(shW, footW))));
            BuildFoot(ft.M);
        }
        return root;
    }

    static void BuildHips(Mesh m)
    {
        m.VLoft(CL, new[] { R(0.06f, .178f, .136f), R(-0.1f, .212f, .168f), R(-0.37f, .248f, .205f) }, 12, Atlas.Skirt, true);   // saia de pano
        m.VLoft(A, new[] { R(0.1f, .184f, .142f), R(0.04f, .19f, .147f) }, 12, Atlas.Leather, false);                          // cinto
        m.VLoft(A, new[] { R(0.045f, .192f, .15f), R(-0.13f, .232f, .19f, .02f) }, 12, Atlas.Lames3, true);                    // faldas
        m.Box(A, V(0, 0.07f, 0.149f), V(0.03f, 0.026f, 0.008f), Atlas.Brass);                                                  // fivela
        foreach (int sd in new[] { 1, -1 })   // escarcelas
            m.Box(A, V(0.105f * sd, -0.205f, 0.175f), V(0.085f, 0.075f, 0.012f), Atlas.Lames, Q.Axis(V(0, 1, 0), 20f * sd) * Q.Axis(V(1, 0, 0), -10f));
        m.Box(A, V(0.1f, 0.012f, 0.165f), V(0.042f, 0.04f, 0.022f), Atlas.SatchelSide, Q.Axis(V(0, 1, 0), 16f));   // bolsinha do cinto
        m.Box(A, V(0.1f, 0.045f, 0.17f), V(0.045f, 0.013f, 0.025f), Atlas.Leather, Q.Axis(V(0, 1, 0), 16f));
    }

    static readonly float[][] TorsoRows = { R(0.46f, .13f, .1f), R(0.4f, .215f, .15f, .01f, .01f), R(0.3f, .235f, .172f, .032f, .02f),
                                            R(0.17f, .212f, .168f, .026f, .02f), R(0.05f, .186f, .145f, .01f, .008f), R(0.0f, .18f, .14f) };

    // ponto e normal da superfície do peitoral na altura y e volta u (0 costas, 0.25 direita, 0.5 frente), igual à malha
    static (V3 p, V3 n) TorsoSurf(float y, float u)
    {
        var w = TorsoRows; int i = 0;
        while (i < w.Length - 2 && y < w[i + 1][0]) i++;
        float f = MathF.Max(0f, (w[i][0] - y) / (w[i][0] - w[i + 1][0]));
        float L(int k) => w[i][k] + (w[i + 1][k] - w[i][k]) * f;
        float a = (-90f + 360f * u) * MathF.PI / 180f, uf = u - MathF.Floor(u);
        float keel = L(3) * MathF.Max(0f, 1f - MathF.Abs(uf - 0.5f) * 12f);
        var n = V(MathF.Cos(a) / L(1), 0, MathF.Sin(a) / L(2)).Norm;
        return (V(L(1) * MathF.Cos(a), y, L(4) + L(2) * MathF.Sin(a) + keel), n);
    }

    // tira (correia) ao longo de uma linha de pontos; u da textura = comprimento
    static void Ribbon(Mesh m, IList<V3> p, IList<V3> n, float w, Rc r)
    {
        var acc = new float[p.Count];
        for (int i = 1; i < p.Count; i++) acc[i] = acc[i - 1] + (p[i] - p[i - 1]).Len;
        V3 Side(int k) => n[k].Cross(p[Math.Min(k + 1, p.Count - 1)] - p[Math.Max(k - 1, 0)]).Norm * (w / 2);
        for (int i = 0; i + 1 < p.Count; i++)
        {
            float s0 = acc[i] / acc[^1], s1 = acc[i + 1] / acc[^1];
            m.Quad(A, p[i] + Side(i), p[i + 1] + Side(i + 1), p[i + 1] - Side(i + 1), p[i] - Side(i), r.At(s0, 0), r.At(s1, 0), r.At(s1, 1), r.At(s0, 1), n[i]);
        }
    }

    static void BuildTorso(Mesh m)
    {
        m.VLoft(A, TorsoRows, 12, Atlas.Breast, true, capTop: true, apexTopDy: 0.02f);
        m.VLoft(A, new[] { R(0.54f, .086f, .083f), R(0.49f, .12f, .11f), R(0.44f, .165f, .13f) }, 12, Atlas.PlateB, true);   // gorjal
        float tau = MathF.PI * 2f;   // gola de pele de carneiro em volta do pescoço
        FurRoll(m, s => V(0.172f * MathF.Sin(tau * s), 0.455f + 0.01f * MathF.Sin(tau * 3f * s), 0.136f * MathF.Cos(tau * s) - 0.008f), 22, 0.05f, true, 51);
        // correia diagonal (frente: ombro direito → quadril esquerdo; e pelas costas) até a bolsa de relíquias
        var bagC = V(-0.29f, -0.2f, 0.05f); var bagQ = Q.Axis(V(0, 1, 0), -60f); var bag = Xf.Trs(bagC, bagQ);
        foreach (int side in new[] { 1, -1 })
        {
            var p = new List<V3>(); var n = new List<V3>();
            for (int i = 0; i <= 10; i++)
            {
                float s = i / 10f, y = 0.45f - 0.43f * s, u = side > 0 ? 0.37f + 0.36f * s : 0.2f - 0.44f * s;
                var (sp, sn) = TorsoSurf(y, u);
                p.Add(sp + sn * 0.012f); n.Add(sn);
            }
            var end = bag.Pt(V(side > 0 ? 0.08f : -0.08f, 0.085f, 0));
            p.Add(V3.Lerp(p[^1], end, 0.5f) + V(-0.02f, 0, 0)); n.Add(n[^1]);
            p.Add(end); n.Add(n[^1]);
            Ribbon(m, p, n, 0.05f, Atlas.Strap);
        }
        m.Box(A, bagC, V(0.13f, 0.085f, 0.045f), Atlas.SatchelSide, bagQ, Atlas.Satchel);
    }

    // rolo de pele (lã) ao longo de um caminho: anéis com raio irregular, para parecer tufos
    static void FurRoll(Mesh m, Func<float, V3> path, int segs, float rad, bool closed, int seed)
    {
        var rings = new List<V3[]>(); var cs = new List<V3>(); var rnd = new Random(seed);
        for (int i = 0; i <= segs; i++)
        {
            if (closed && i == segs) { rings.Add(rings[0]); cs.Add(cs[0]); break; }
            float s = i / (float)segs;
            float s1 = closed ? (s + 0.01f) % 1f : MathF.Min(1f, s + 0.01f), s0 = closed ? (s + 0.99f) % 1f : MathF.Max(0f, s - 0.01f);
            var c = path(s); var t = (path(s1) - path(s0)).Norm;
            var u = V(0, 1, 0).Cross(t); u = u.Len < 0.3f ? V(1, 0, 0) : u.Norm; var v = t.Cross(u).Norm;
            var ring = Mesh.Ring(c, u, v, rad, rad, 7);
            for (int k = 0; k < ring.Length; k++) ring[k] = c + (ring[k] - c) * (0.7f + 0.6f * (float)rnd.NextDouble());
            rings.Add(ring); cs.Add(c);
        }
        m.Loft(CL, rings, cs, Atlas.Fur, true, !closed, !closed);
    }

    static void BuildPauldron(Mesh m, int sd)
    {
        float ox = 0.015f * sd;
        m.VLoft(A, new[] { R(0.12f, .045f, .05f), R(0.1f, .105f, .112f), R(0.05f, .142f, .145f), R(-0.02f, .15f, .152f), R(-0.07f, .144f, .146f) },
                10, Atlas.PlateA, true, ox, capTop: true, apexTopDy: 0.006f);
        m.VLoft(A, new[] { R(-0.065f, .136f, .138f), R(-0.12f, .13f, .13f), R(-0.13f, .118f, .12f) }, 10, Atlas.Lames, true, ox * 1.4f);
        // pele: rolo na borda de dentro (junto ao pescoço) e um tufo grande na frente
        FurRoll(m, s => V((-0.1f + 0.02f * MathF.Sin(MathF.PI * s)) * sd, 0.08f + 0.025f * MathF.Sin(MathF.PI * s), -0.11f + 0.22f * s), 6, 0.042f, false, 60 + sd);
        FurRoll(m, s => V((-0.06f + 0.07f * s) * sd, 0.065f + 0.01f * s, 0.14f), 3, 0.058f, false, 70 + sd);
    }

    static void BuildHead(Mesh m)
    {
        m.VLoft(A, new[] { R(0.06f, .075f, .078f), R(-0.04f, .1f, .1f) }, 8, Atlas.DarkSteel, true);   // pescoço
        m.VLoft(A, new[] { R(0.35f, .045f, .05f), R(0.33f, .09f, .1f), R(0.29f, .125f, .14f), R(0.23f, .142f, .157f),
                           R(0.15f, .142f, .157f), R(0.07f, .132f, .148f), R(0.0f, .138f, .152f) },
                12, Atlas.Skull, true, capTop: true, capRc: Atlas.HelmTop, apexTopDy: 0.008f);
        // viseira em bico com respiros (s: 0 = lado direito, 1 = esquerdo), presa por pinos de latão
        m.Panel(A, (s, t) =>
        {
            float y = 0.228f - 0.23f * t, phi = MathF.PI * s, bulge = MathF.Sin(MathF.PI * t);
            float beak = (0.05f + 0.085f * MathF.Sin(MathF.PI * MathF.Min(1f, t * 1.15f))) * MathF.Max(0f, 1f - MathF.Abs(s - 0.5f) * 2f);
            return V((0.152f + 0.006f * bulge) * MathF.Cos(phi), y, (0.165f + 0.005f * bulge) * MathF.Sin(phi) + beak);
        }, 8, 5, Atlas.VisorFront, false, V(0, 0, 1), V(0, 0.12f, 0));
        foreach (int sd in new[] { 1, -1 }) m.Octa(A, V(0.158f * sd, 0.205f, 0), 0.02f, Atlas.Brass);
    }

    static void BuildUpperArm(Mesh m) => m.VLoft(A, new[] { R(0.03f, .07f, .068f), R(-0.27f, .058f, .056f) }, 8, Atlas.PlateB, true);

    static void BuildForearm(Mesh m)
    {
        m.Ellipsoid(A, V(0, 0, -0.03f), V(0.066f, 0.066f, 0.05f), 8, 4, Atlas.PlateA);   // cotoveleira
        m.VLoft(A, new[] { R(-0.03f, .06f, .057f), R(-0.2f, .054f, .051f) }, 8, Atlas.Lames, true);
        m.VLoft(A, new[] { R(-0.165f, .066f, .063f), R(-0.215f, .071f, .068f), R(-0.262f, .08f, .077f) }, 8, Atlas.Leather, true);   // punho de couro
    }

    // mão fechada: eixo da pega = +Z, pulso na origem, punho em y = -0.1, dorso em +X * lado
    static void BuildHand(Mesh m, int sd)
    {
        m.VLoft(A, new[] { R(0.01f, .05f, .047f), R(-0.06f, .048f, .045f) }, 8, Atlas.Glove, true);
        m.Box(A, V(0, -0.1f, 0), V(0.046f, 0.05f, 0.05f), Atlas.Glove);
        m.Box(A, V(0.05f * sd, -0.09f, 0), V(0.008f, 0.045f, 0.044f), Atlas.Leather);   // placa do dorso
        for (int i = 0; i < 4; i++)   // dedos fechados em volta da pega
        {
            float z = 0.036f - i * 0.024f;
            m.Box(A, V(0.004f * sd, -0.152f, z), V(0.04f, 0.012f, 0.0105f), Atlas.Glove);
            m.Box(A, V(-0.049f * sd, -0.128f, z), V(0.01f, 0.026f, 0.0105f), Atlas.Glove);
        }
        m.Box(A, V(-0.036f * sd, -0.072f, 0.05f), V(0.014f, 0.03f, 0.014f), Atlas.Glove, Q.Axis(V(1, 0, 0), 20f));   // polegar
    }

    static void BuildThigh(Mesh m) => m.VLoft(A, new[] { R(0.04f, .106f, .1f), R(-0.2f, .095f, .09f, .012f), R(-0.4f, .078f, .075f) }, 8, Atlas.PlateB, true);

    static void BuildShin(Mesh m)
    {
        m.Ellipsoid(A, V(0, 0.01f, 0.058f), V(0.08f, 0.068f, 0.04f), 8, 4, Atlas.PlateA);   // joelheira
        m.VLoft(A, new[] { R(-0.03f, .075f, .077f), R(-0.17f, .074f, .08f, .016f), R(-0.36f, .057f, .061f), R(-0.4f, .06f, .064f) }, 8, Atlas.PlateA, true);
    }

    static void BuildFoot(Mesh m)
    {
        var rows = new[] { (-0.08f, .054f, -0.11f, -0.01f), (-0.02f, .06f, -0.11f, 0.035f), (0.07f, .062f, -0.11f, -0.028f), (0.15f, .058f, -0.11f, -0.058f), (0.24f, .03f, -0.11f, -0.092f) };
        var rings = new List<V3[]>(); var cs = new List<V3>();
        foreach (var (z, hw, yb, yt) in rows)
        {
            float ym = yb + (yt - yb) * 0.55f;
            rings.Add(new[] { V(-hw, yb, z), V(hw, yb, z), V(hw * 1.05f, ym, z), V(hw * 0.6f, yt, z), V(-hw * 0.6f, yt, z), V(-hw * 1.05f, ym, z) });
            cs.Add(V(0, (yb + yt) * 0.5f, z));
        }
        m.Loft(A, rings, cs, Atlas.Lames, false, true, true);
    }

    // ---------------- braço em primeira pessoa (origem = ponto de empunhadura da espada) ----------------
    // Eixos iguais aos do modelo da espada em pé: +Y lâmina, +X fio (para onde apontam os nós dos dedos), -Z dorso da mão.
    static Node BuildArmFP()
    {
        var root = new Node("KnightArm_FP", V(0, 0, 0));
        var m = root.Add(new Node("Gauntlet_R", V(0, 0, 0))).M;
        m.Box(A, V(0, -0.002f, 0), V(0.044f, 0.048f, 0.044f), Atlas.Glove);
        for (int i = 0; i < 4; i++)
        {
            float yc = 0.033f - i * 0.0225f;
            m.Box(A, V(0.052f, yc, 0.004f), V(0.01f, 0.0102f, 0.042f), Atlas.Glove);
            m.Box(A, V(0.012f, yc, 0.052f), V(0.035f, 0.0102f, 0.009f), Atlas.Glove);
        }
        m.Box(A, V(0.004f, -0.002f, -0.052f), V(0.038f, 0.046f, 0.009f), Atlas.Leather);   // placa do dorso
        m.Box(A, V(0.046f, -0.002f, -0.046f), V(0.01f, 0.048f, 0.01f), Atlas.Leather);
        m.Box(A, V(-0.01f, 0.054f, 0.03f), V(0.025f, 0.012f, 0.017f), Atlas.Glove, Q.Axis(V(0, 1, 0), 30f));   // polegar
        m.Box(A, V(0.02f, 0.057f, 0.046f), V(0.015f, 0.011f, 0.013f), Atlas.Glove, Q.Axis(V(0, 1, 0), 10f));
        var W = V(-0.04f, -0.006f, 0); var F = V(-0.94f, -0.34f, 0).Norm; var U = V(0, 0, 1); var Vv = F.Cross(U).Norm;
        void Tube(Rc r, params (float d, float ru, float rv)[] rs)
        {
            var rings = new List<V3[]>(); var cs = new List<V3>();
            foreach (var (d, ru, rv) in rs) { var c = W + F * d; cs.Add(c); rings.Add(Mesh.Ring(c, U, Vv, ru, rv, 8)); }
            m.Loft(A, rings, cs, r, true);
        }
        Tube(Atlas.Glove, (0f, .047f, .043f), (0.05f, .05f, .046f));
        Tube(Atlas.Leather, (0.04f, .064f, .06f), (0.09f, .07f, .066f), (0.13f, .064f, .06f));   // punho de couro largo
        Tube(Atlas.Lames, (0.12f, .056f, .052f), (0.31f, .059f, .055f));
        Tube(Atlas.PlateB, (0.3f, .06f, .056f), (0.45f, .064f, .06f));
        return root;
    }

    // ---------------- conferência e renders ----------------
    static int Check(string label, Node root, byte[] glb)
    {
        var g = GlbModel.Parse(glb);
        var withMesh = root.All().Where(n => n.Mesh != null && n.Mesh.Tris > 0).ToList();
        int bad = 0;
        for (int i = 0; i < withMesh.Count; i++)
        {
            var src = withMesh[i].Mesh; var md = g.BuildMesh(i);
            float maxP = 0, maxUv = 0;
            var want = src.Sub[0].Concat(src.Sub[1]).ToArray();   // vértice j do .glb = vértice want[j] da malha original
            if (md.VertexCount != want.Length) { bad++; Console.WriteLine($"  {src.Name}: vértices {md.VertexCount} != {want.Length}"); continue; }
            for (int v = 0; v < md.VertexCount; v++)
            {
                int s = want[v];
                maxP = Math.Max(maxP, (new V3(md.Positions[v * 3], md.Positions[v * 3 + 1], md.Positions[v * 3 + 2]) - src.P[s]).Len);
                maxUv = Math.Max(maxUv, Math.Max(MathF.Abs(md.UV0[v * 2] - src.UV[s * 2]), MathF.Abs(md.UV0[v * 2 + 1] - src.UV[s * 2 + 1])));
            }
            var flat = md.SubMeshes.SelectMany(x => x).ToArray();
            bool same = flat.SequenceEqual(Enumerable.Range(0, want.Length));
            if (maxP > 1e-5f || maxUv > 1e-5f || !same) { bad++; Console.WriteLine($"  {src.Name}: dif pos {maxP} uv {maxUv} índices iguais {same}"); }
        }
        Console.WriteLine($"{label}: {glb.Length / 1024} KB, {root.All().Sum(n => n.Mesh?.Tris ?? 0)} triângulos, {g.Nodes.Count} nós, avisos: {string.Join("; ", g.Warnings)}; {(bad == 0 ? "ida e volta OK" : bad + " malhas diferentes")}");
        return bad;
    }

    static (GlbModel g, float grip) LoadSword(string path)
    {
        var g = GlbModel.Parse(File.ReadAllBytes(path));
        var parts = new List<Part>(); var named = new Dictionary<string, Xf>();
        View.Collect(g, Xf.Id, parts, named);
        var pts = parts.SelectMany(p => p.P).Distinct().ToList();
        float bottom = pts.Min(p => p.Y), top = pts.Max(p => p.Y), mid = (bottom + top) / 2f, widest = pts.Max(p => MathF.Abs(p.X));
        var guardPts = pts.Where(p => MathF.Abs(p.X) >= 0.6f * widest && p.Y < mid).ToList();
        float guard = guardPts.Count > 0 ? guardPts.Average(p => p.Y) : bottom + (top - bottom) * 0.2f;
        float grip = named.TryGetValue("Grip", out var gx) ? gx.T.Y : (bottom + guard) / 2f;
        Console.WriteLine($"espada: base {bottom:0.000} guarda {guard:0.000} ponta {top:0.000} pega {grip:0.000} (comprimento {top - bottom:0.00} m)");
        return (g, grip);
    }

    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "out";
        string swordPath = args.Length > 1 ? args[1] : Path.Combine("..", "..", "Assets", "_Wrath", "Resources", "Models", "sword_of_eden.glb");
        Directory.CreateDirectory(outDir);

        Atlas.PaintAll();
        string atlasPath = Path.Combine(outDir, "knight_atlas.png");
        Png.Write(atlasPath, Atlas.S, Atlas.S, Atlas.Px);
        var png = File.ReadAllBytes(atlasPath);

        var knight = BuildKnight(); var arm = BuildArmFP();
        var kGlb = Glb.Write(knight, png, "WRATH knightgen"); var aGlb = Glb.Write(arm, png, "WRATH knightgen");
        File.WriteAllBytes(Path.Combine(outDir, "knight.glb"), kGlb);
        File.WriteAllBytes(Path.Combine(outDir, "knight_arm_fp.glb"), aGlb);
        int bad = Check("knight.glb", knight, kGlb) + Check("knight_arm_fp.glb", arm, aGlb);
        foreach (var n in knight.All().Where(n => n.Mesh != null)) Console.Write($"{n.Name}:{n.Mesh.Tris} ");
        Console.WriteLine();

        var (sword, grip) = LoadSword(swordPath);
        var kParts = new List<Part>(); var named = new Dictionary<string, Xf>();
        View.Collect(GlbModel.Parse(kGlb), Xf.Id, kParts, named);
        var swordAt = named["Grip_R"] * Xf.Trs(V(0, -grip, 0), Q.I);
        View.Collect(sword, swordAt, kParts, new Dictionary<string, Xf>());
        var ground = new Part
        {
            P = new[] { V(-20, 0, -20), V(20, 0, -20), V(20, 0, 20), V(-20, 0, 20) }, N = Enumerable.Repeat(V(0, 1, 0), 4).ToArray(),
            Idx = new[] { 0, 1, 2, 0, 2, 3 }, Tint = V(0.15f, 0.12f, 0.11f), Two = true,
        };
        kParts.Add(ground);

        C bgTop = C.H(0x2A2E36), bgBot = C.H(0x121316);
        var sheet = new Img(1280, 540);
        var views = new[] { (V(0, 1.05f, 3.3f), 0), (V(2.35f, 1.25f, 2.35f), 1), (V(3.3f, 1.05f, 0), 2), (V(0, 1.05f, -3.3f), 3) };
        foreach (var (pos, i) in views)
            sheet.Blit(View.Render(kParts, View.Look(pos, V(0, 0.93f, 0), 38f, 640, 1080), bgTop, bgBot).Half(), i * 320, 0);
        Png.Write(Path.Combine(outDir, "knight_turnaround.png"), sheet.W, sheet.H, sheet.Rgba);

        var detail = new Img(1080, 540);
        detail.Blit(View.Render(kParts, View.Look(V(-0.7f, 1.62f, 1.35f), V(0, 1.42f, 0.05f), 36f, 1080, 1080), bgTop, bgBot).Half(), 0, 0);
        var atlasBig = new Img(540, 540);
        for (int y = 0; y < 540; y++) for (int x = 0; x < 540; x++) { int i = (y * 540 + x) * 4; atlasBig.Rgba[i] = 18; atlasBig.Rgba[i + 1] = 19; atlasBig.Rgba[i + 2] = 22; atlasBig.Rgba[i + 3] = 255; }
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
            {
                int s = ((y / 2) * Atlas.S + x / 2) * 4, d = ((y + 14) * 540 + x + 14) * 4;
                float a = Atlas.Px[s + 3] / 255f;
                for (int k = 0; k < 3; k++) atlasBig.Rgba[d + k] = (byte)(Atlas.Px[s + k] * a + (((x / 8 + y / 8) & 1) == 0 ? 60 : 40) * (1 - a));
            }
        detail.Blit(atlasBig, 540, 0);
        Png.Write(Path.Combine(outDir, "knight_detail.png"), detail.W, detail.H, detail.Rgba);

        // primeira pessoa: pose de repouso da Espada do Éden (SwordOfEden.IdleDir / IdlePos / IdleEdgeFacingCamera)
        var idleDir = V(-0.25f, 0.8f, 0.55f).Norm; var idlePos = V(0.29f, -0.27f, 0.42f);   // no jogo: (0.32, -0.36, 0.42); subido para a manopla aparecer
        var edge = idleDir.Cross((-idlePos).Norm);
        edge = (edge - idleDir * edge.Dot(idleDir)).Norm;
        var hold = Xf.Trs(idlePos, Q.Basis(edge, idleDir, edge.Cross(idleDir)));
        var fpParts = new List<Part>();
        View.Collect(sword, hold * Xf.Trs(V(0, -grip, 0), Q.I), fpParts, new Dictionary<string, Xf>());
        View.Collect(GlbModel.Parse(aGlb), hold, fpParts, new Dictionary<string, Xf>());
        var fp = View.Render(fpParts, View.Look(V(0, 0, 0), V(0, 0, 1), 72.5f, 1920, 1080), C.H(0x3A1A14), C.H(0x140A08)).Half();
        Png.Write(Path.Combine(outDir, "knight_fp.png"), fp.W, fp.H, fp.Rgba);
        Console.WriteLine(bad == 0 ? "OK" : "PROBLEMAS: " + bad);
        return bad == 0 ? 0 : 1;
    }
}
