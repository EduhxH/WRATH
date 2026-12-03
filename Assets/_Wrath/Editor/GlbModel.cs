using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Leitor de glTF 2.0 binário (.glb) sem dependência do Unity (dá para testar fora do editor).
    /// Cobre o que os modelos estáticos do jogo usam: hierarquia de nós, malhas de triângulos, materiais PBR
    /// (cor base, metal/rugosidade, emissão, alpha, unlit), texturas PNG/JPG embutidas e samplers.
    /// Não lê skins, animações, morph targets nem compressão (Draco, meshopt, KTX2).
    /// BuildMesh e GetUnityTrs já devolvem tudo no espaço do Unity: o glTF é destro e o Unity é canhoto,
    /// então o eixo X é espelhado (e a ordem dos vértices dos triângulos é invertida para a frente continuar na frente).
    /// </summary>
    public sealed class GlbModel
    {
        public sealed class Node
        {
            public string Name;
            public int Mesh = -1;
            public int[] Children = new int[0];
            public float[] Translation = { 0f, 0f, 0f };
            public float[] Rotation = { 0f, 0f, 0f, 1f };   // x, y, z, w
            public float[] Scale = { 1f, 1f, 1f };
            public float[] Matrix;                          // 16 valores, coluna a coluna (se presente, substitui T/R/S)

            public bool IsIdentity =>
                Matrix == null && Translation[0] == 0f && Translation[1] == 0f && Translation[2] == 0f &&
                Rotation[0] == 0f && Rotation[1] == 0f && Rotation[2] == 0f && Rotation[3] == 1f &&
                Scale[0] == 1f && Scale[1] == 1f && Scale[2] == 1f;
        }

        public sealed class Primitive
        {
            public int Mode = 4;   // 4 = triângulos
            public int Material = -1;
            public int Position = -1, Normal = -1, TexCoord0 = -1, Color0 = -1, Indices = -1;
        }

        public sealed class MeshDef
        {
            public string Name;
            public readonly List<Primitive> Primitives = new List<Primitive>();
        }

        public sealed class MaterialDef
        {
            public string Name;
            public float[] BaseColor = { 1f, 1f, 1f, 1f };   // linear
            public int BaseColorTexture = -1;
            public float Metallic = 1f, Roughness = 1f;
            public float[] Emissive = { 0f, 0f, 0f };        // linear (já multiplicado por KHR_materials_emissive_strength)
            public int EmissiveTexture = -1;
            public string AlphaMode = "OPAQUE";             // OPAQUE, MASK ou BLEND
            public float AlphaCutoff = 0.5f;
            public bool DoubleSided;
            public bool Unlit;                              // KHR_materials_unlit
        }

        public sealed class TextureDef
        {
            public int Source = -1;
            public int Sampler = -1;
        }

        public sealed class SamplerDef
        {
            public const int Nearest = 9728, Linear = 9729, Repeat = 10497, ClampToEdge = 33071, MirroredRepeat = 33648;
            public int MagFilter = -1, MinFilter = -1;
            public int WrapS = Repeat, WrapT = Repeat;
        }

        public sealed class ImageDef
        {
            public string Name;
            public string MimeType;
            public byte[] Bytes;
        }

        /// <summary>Malha pronta para o Unity: X espelhado, v = 1 - v, triângulos com a ordem trocada.</summary>
        public sealed class UnityMeshData
        {
            public int VertexCount;
            public float[] Positions;    // xyz
            public float[] Normals;      // xyz, null se nenhuma primitiva tiver normais
            public bool NormalsIncomplete;
            public float[] UV0;          // uv, null se ausente
            public float[] Colors;       // rgba, null se ausente
            public readonly List<int[]> SubMeshes = new List<int[]>();
            public readonly List<int> SubMeshMaterials = new List<int>();
            public readonly float[] BoundsMin = new float[3];
            public readonly float[] BoundsMax = new float[3];
        }

        sealed class AccessorDef
        {
            public int BufferView = -1, ByteOffset, ComponentType, Count, Components;
            public bool Normalized;
            public Dictionary<string, object> Sparse;
        }

        sealed class BufferViewDef
        {
            public int Buffer, ByteOffset, ByteLength, ByteStride;
        }

        static readonly HashSet<string> SupportedRequiredExtensions = new HashSet<string>
        {
            "KHR_materials_unlit", "KHR_materials_emissive_strength", "KHR_texture_transform",
        };

        public string Generator = "";
        public readonly List<Node> Nodes = new List<Node>();
        public readonly List<MeshDef> Meshes = new List<MeshDef>();
        public readonly List<MaterialDef> Materials = new List<MaterialDef>();
        public readonly List<TextureDef> Textures = new List<TextureDef>();
        public readonly List<SamplerDef> Samplers = new List<SamplerDef>();
        public readonly List<ImageDef> Images = new List<ImageDef>();
        public int[] SceneRoots = new int[0];
        public readonly List<string> Warnings = new List<string>();

        readonly List<AccessorDef> accessors = new List<AccessorDef>();
        readonly List<BufferViewDef> bufferViews = new List<BufferViewDef>();
        readonly List<byte[]> buffers = new List<byte[]>();

        GlbModel() { }

        // =====================================================================
        // Leitura do arquivo
        // =====================================================================

        public static GlbModel Parse(byte[] data)
        {
            if (data == null || data.Length < 20) throw new InvalidDataException("arquivo curto demais para ser um .glb");
            if (U32(data, 0) != 0x46546C67u) throw new InvalidDataException("não é um .glb (falta a assinatura 'glTF'). Exporte como glTF Binary (.glb)");
            uint version = U32(data, 4);
            if (version != 2u) throw new InvalidDataException("glTF versão " + version + "; só a 2.0 é suportada");
            long total = U32(data, 8);
            if (total > data.Length) throw new InvalidDataException("arquivo truncado (o cabeçalho diz " + total + " bytes, há " + data.Length + ")");

            string jsonText = null;
            byte[] bin = null;
            long pos = 12;
            while (pos + 8 <= total)
            {
                long len = U32(data, (int)pos);
                uint type = U32(data, (int)pos + 4);
                pos += 8;
                if (pos + len > total) throw new InvalidDataException("bloco do .glb truncado");
                if (type == 0x4E4F534Au && jsonText == null) jsonText = Encoding.UTF8.GetString(data, (int)pos, (int)len);
                else if (type == 0x004E4942u && bin == null)
                {
                    bin = new byte[len];
                    Buffer.BlockCopy(data, (int)pos, bin, 0, (int)len);
                }
                pos += len;
            }
            if (jsonText == null) throw new InvalidDataException("o .glb não tem o bloco JSON");

            var root = MiniJson.Parse(jsonText) as Dictionary<string, object>;
            if (root == null) throw new InvalidDataException("o JSON do .glb não é um objeto");
            var model = new GlbModel();
            model.Load(root, bin);
            return model;
        }

        void Load(Dictionary<string, object> root, byte[] bin)
        {
            var asset = Obj(root, "asset");
            Generator = Str(asset, "generator", "");
            string ver = Str(asset, "version", "2.0");
            if (!ver.StartsWith("2", StringComparison.Ordinal)) throw new InvalidDataException("glTF versão " + ver + "; só a 2.0 é suportada");

            foreach (var e in Arr(root, "extensionsRequired"))
            {
                string ext = e as string;
                if (ext != null && !SupportedRequiredExtensions.Contains(ext))
                    throw new InvalidDataException("o arquivo exige a extensão " + ext + ", que este importador não lê. " +
                                                   "No Blender, exporte sem compressão (Draco/meshopt) e com texturas PNG ou JPG");
            }

            // ---- buffers ----
            var bufs = Arr(root, "buffers");
            for (int i = 0; i < bufs.Count; i++)
            {
                var b = bufs[i] as Dictionary<string, object>;
                string uri = Str(b, "uri", null);
                byte[] bytes;
                if (uri == null)
                {
                    if (i != 0 || bin == null) throw new InvalidDataException("buffer " + i + " sem dados (falta o bloco binário do .glb)");
                    bytes = bin;
                }
                else if (uri.StartsWith("data:", StringComparison.Ordinal)) bytes = DecodeDataUri(uri);
                else throw new InvalidDataException("buffer " + i + " aponta para o arquivo externo '" + uri + "'. Exporte como .glb (tudo num arquivo só)");
                int declared = Int(b, "byteLength", bytes.Length);
                if (declared > bytes.Length) throw new InvalidDataException("buffer " + i + " menor que o declarado");
                buffers.Add(bytes);
            }

            foreach (var o in Arr(root, "bufferViews"))
            {
                var d = o as Dictionary<string, object>;
                var bv = new BufferViewDef
                {
                    Buffer = Int(d, "buffer", -1),
                    ByteOffset = Int(d, "byteOffset", 0),
                    ByteLength = Int(d, "byteLength", 0),
                    ByteStride = Int(d, "byteStride", 0),
                };
                if (bv.Buffer < 0 || bv.Buffer >= buffers.Count || bv.ByteOffset < 0 || bv.ByteLength < 0 ||
                    (long)bv.ByteOffset + bv.ByteLength > buffers[bv.Buffer].Length)
                    throw new InvalidDataException("bufferView " + bufferViews.Count + " fora do buffer");
                bufferViews.Add(bv);
            }

            foreach (var o in Arr(root, "accessors"))
            {
                var d = o as Dictionary<string, object>;
                accessors.Add(new AccessorDef
                {
                    BufferView = Int(d, "bufferView", -1),
                    ByteOffset = Int(d, "byteOffset", 0),
                    ComponentType = Int(d, "componentType", 0),
                    Count = Int(d, "count", 0),
                    Components = ComponentsOf(Str(d, "type", "SCALAR")),
                    Normalized = Bool(d, "normalized", false),
                    Sparse = Obj(d, "sparse"),
                });
            }

            // ---- imagens, samplers, texturas ----
            foreach (var o in Arr(root, "images"))
            {
                var d = o as Dictionary<string, object>;
                var img = new ImageDef { Name = Str(d, "name", null), MimeType = Str(d, "mimeType", "") };
                int view = Int(d, "bufferView", -1);
                string uri = Str(d, "uri", null);
                if (view >= 0)
                {
                    if (view >= bufferViews.Count) throw new InvalidDataException("imagem " + Images.Count + " aponta para um bufferView inexistente");
                    var bv = bufferViews[view];
                    img.Bytes = new byte[bv.ByteLength];
                    Buffer.BlockCopy(buffers[bv.Buffer], bv.ByteOffset, img.Bytes, 0, bv.ByteLength);
                }
                else if (uri != null && uri.StartsWith("data:", StringComparison.Ordinal)) img.Bytes = DecodeDataUri(uri);
                else Warnings.Add("imagem " + Images.Count + " é um arquivo externo ('" + uri + "') e foi ignorada. Exporte como .glb");
                Images.Add(img);
            }

            foreach (var o in Arr(root, "samplers"))
            {
                var d = o as Dictionary<string, object>;
                Samplers.Add(new SamplerDef
                {
                    MagFilter = Int(d, "magFilter", -1),
                    MinFilter = Int(d, "minFilter", -1),
                    WrapS = Int(d, "wrapS", SamplerDef.Repeat),
                    WrapT = Int(d, "wrapT", SamplerDef.Repeat),
                });
            }

            foreach (var o in Arr(root, "textures"))
            {
                var d = o as Dictionary<string, object>;
                Textures.Add(new TextureDef { Source = Int(d, "source", -1), Sampler = Int(d, "sampler", -1) });
            }

            // ---- materiais ----
            foreach (var o in Arr(root, "materials"))
            {
                var d = o as Dictionary<string, object>;
                var m = new MaterialDef
                {
                    Name = Str(d, "name", null),
                    AlphaMode = Str(d, "alphaMode", "OPAQUE"),
                    AlphaCutoff = Float(d, "alphaCutoff", 0.5f),
                    DoubleSided = Bool(d, "doubleSided", false),
                    Emissive = Floats(d, "emissiveFactor", 3, new[] { 0f, 0f, 0f }),
                };
                var pbr = Obj(d, "pbrMetallicRoughness");
                if (pbr != null)
                {
                    m.BaseColor = Floats(pbr, "baseColorFactor", 4, new[] { 1f, 1f, 1f, 1f });
                    m.Metallic = Float(pbr, "metallicFactor", 1f);
                    m.Roughness = Float(pbr, "roughnessFactor", 1f);
                    m.BaseColorTexture = TextureRef(pbr, "baseColorTexture", m.Name);
                }
                m.EmissiveTexture = TextureRef(d, "emissiveTexture", m.Name);
                var ext = Obj(d, "extensions");
                if (ext != null)
                {
                    m.Unlit = ext.ContainsKey("KHR_materials_unlit");
                    var strength = Obj(ext, "KHR_materials_emissive_strength");
                    if (strength != null)
                    {
                        float s = Float(strength, "emissiveStrength", 1f);
                        for (int k = 0; k < 3; k++) m.Emissive[k] *= s;
                    }
                }
                Materials.Add(m);
            }

            // ---- malhas ----
            foreach (var o in Arr(root, "meshes"))
            {
                var d = o as Dictionary<string, object>;
                var mesh = new MeshDef { Name = Str(d, "name", null) };
                foreach (var po in Arr(d, "primitives"))
                {
                    var pd = po as Dictionary<string, object>;
                    var attr = Obj(pd, "attributes");
                    var p = new Primitive
                    {
                        Mode = Int(pd, "mode", 4),
                        Material = Int(pd, "material", -1),
                        Indices = Int(pd, "indices", -1),
                        Position = Int(attr, "POSITION", -1),
                        Normal = Int(attr, "NORMAL", -1),
                        TexCoord0 = Int(attr, "TEXCOORD_0", -1),
                        Color0 = Int(attr, "COLOR_0", -1),
                    };
                    if (p.Material >= Materials.Count) p.Material = -1;
                    if (Arr(pd, "targets").Count > 0) Warnings.Add("malha '" + mesh.Name + "': morph targets ignorados");
                    mesh.Primitives.Add(p);
                }
                Meshes.Add(mesh);
            }

            // ---- nós ----
            foreach (var o in Arr(root, "nodes"))
            {
                var d = o as Dictionary<string, object>;
                var n = new Node
                {
                    Name = Str(d, "name", null),
                    Mesh = Int(d, "mesh", -1),
                    Translation = Floats(d, "translation", 3, new[] { 0f, 0f, 0f }),
                    Rotation = Floats(d, "rotation", 4, new[] { 0f, 0f, 0f, 1f }),
                    Scale = Floats(d, "scale", 3, new[] { 1f, 1f, 1f }),
                };
                if (d != null && d.ContainsKey("matrix")) n.Matrix = Floats(d, "matrix", 16, null);
                var kids = Arr(d, "children");
                n.Children = new int[kids.Count];
                for (int k = 0; k < kids.Count; k++) n.Children[k] = kids[k] is double x ? (int)x : -1;
                if (n.Mesh >= Meshes.Count) n.Mesh = -1;
                if (d != null && d.ContainsKey("skin")) Warnings.Add("nó '" + n.Name + "': skin (esqueleto) ignorado. Para personagens animados, exporte .fbx");
                Nodes.Add(n);
            }
            foreach (var n in Nodes)
                for (int k = 0; k < n.Children.Length; k++)
                    if (n.Children[k] < 0 || n.Children[k] >= Nodes.Count) throw new InvalidDataException("nó '" + n.Name + "' tem um filho inexistente");

            if (Arr(root, "animations").Count > 0) Warnings.Add("animações ignoradas (este importador só lê modelos estáticos)");

            // ---- cena ----
            var scenes = Arr(root, "scenes");
            int sceneIndex = Int(root, "scene", 0);
            if (scenes.Count > 0)
            {
                if (sceneIndex < 0 || sceneIndex >= scenes.Count) sceneIndex = 0;
                var list = Arr(scenes[sceneIndex] as Dictionary<string, object>, "nodes");
                var roots = new List<int>();
                foreach (var x in list)
                    if (x is double dx && dx >= 0 && dx < Nodes.Count) roots.Add((int)dx);
                SceneRoots = roots.ToArray();
            }
            else
            {
                var isChild = new bool[Nodes.Count];
                foreach (var n in Nodes) foreach (int c in n.Children) isChild[c] = true;
                var roots = new List<int>();
                for (int i = 0; i < Nodes.Count; i++) if (!isChild[i]) roots.Add(i);
                SceneRoots = roots.ToArray();
            }
        }

        int TextureRef(Dictionary<string, object> d, string key, string materialName)
        {
            var t = Obj(d, key);
            if (t == null) return -1;
            int index = Int(t, "index", -1);
            if (index < 0 || index >= Textures.Count) return -1;
            if (Int(t, "texCoord", 0) != 0) Warnings.Add("material '" + materialName + "': " + key + " usa TEXCOORD_" + Int(t, "texCoord", 0) + " (só TEXCOORD_0 é lido)");
            return index;
        }

        // =====================================================================
        // Malhas no espaço do Unity
        // =====================================================================

        public UnityMeshData BuildMesh(int meshIndex)
        {
            var def = Meshes[meshIndex];
            var parts = new List<(Primitive p, float[] pos, float[] nor, float[] uv, float[] col, int colComps, int[] tris)>();
            int total = 0;
            foreach (var p in def.Primitives)
            {
                if (p.Mode < 4 || p.Mode > 6)
                {
                    Warnings.Add("malha '" + def.Name + "': primitiva de pontos/linhas ignorada");
                    continue;
                }
                if (p.Position < 0)
                {
                    Warnings.Add("malha '" + def.Name + "': primitiva sem POSITION ignorada");
                    continue;
                }
                float[] pos = ReadAccessor(p.Position, out int pc);
                if (pc != 3) throw new InvalidDataException("malha '" + def.Name + "': POSITION precisa ser VEC3");
                int n = pos.Length / 3;
                float[] nor = Optional(p.Normal, 3, n, "NORMAL", def.Name);
                float[] uv = Optional(p.TexCoord0, 2, n, "TEXCOORD_0", def.Name);
                int cc = 0;
                float[] col = null;
                if (p.Color0 >= 0)
                {
                    col = ReadAccessor(p.Color0, out cc);
                    if ((cc != 3 && cc != 4) || col.Length / cc != n) { col = null; Warnings.Add("malha '" + def.Name + "': COLOR_0 inválido ignorado"); }
                }
                int[] idx;
                if (p.Indices >= 0) idx = ReadIndices(p.Indices);
                else
                {
                    idx = new int[n];
                    for (int i = 0; i < n; i++) idx[i] = i;
                }
                foreach (int i in idx)
                    if (i < 0 || i >= n) throw new InvalidDataException("malha '" + def.Name + "': índice de vértice fora do intervalo");
                parts.Add((p, pos, nor, uv, col, cc, ToTriangleList(idx, p.Mode)));
                total += n;
            }

            var d = new UnityMeshData { VertexCount = total, Positions = new float[total * 3] };
            bool anyNormals = false, anyUv = false, anyColor = false;
            foreach (var part in parts)
            {
                anyNormals |= part.nor != null;
                anyUv |= part.uv != null;
                anyColor |= part.col != null;
            }
            if (anyNormals) d.Normals = new float[total * 3];
            if (anyUv) d.UV0 = new float[total * 2];
            if (anyColor) d.Colors = new float[total * 4];

            for (int k = 0; k < 3; k++) { d.BoundsMin[k] = float.MaxValue; d.BoundsMax[k] = float.MinValue; }
            int baseVertex = 0;
            foreach (var part in parts)
            {
                int n = part.pos.Length / 3;
                for (int i = 0; i < n; i++)
                {
                    int o = (baseVertex + i) * 3;
                    d.Positions[o] = -part.pos[i * 3];
                    d.Positions[o + 1] = part.pos[i * 3 + 1];
                    d.Positions[o + 2] = part.pos[i * 3 + 2];
                    for (int k = 0; k < 3; k++)
                    {
                        d.BoundsMin[k] = Math.Min(d.BoundsMin[k], d.Positions[o + k]);
                        d.BoundsMax[k] = Math.Max(d.BoundsMax[k], d.Positions[o + k]);
                    }
                    if (d.Normals != null)
                    {
                        if (part.nor != null)
                        {
                            d.Normals[o] = -part.nor[i * 3];
                            d.Normals[o + 1] = part.nor[i * 3 + 1];
                            d.Normals[o + 2] = part.nor[i * 3 + 2];
                        }
                        else d.NormalsIncomplete = true;
                    }
                    if (d.UV0 != null && part.uv != null)
                    {
                        d.UV0[(baseVertex + i) * 2] = part.uv[i * 2];
                        d.UV0[(baseVertex + i) * 2 + 1] = 1f - part.uv[i * 2 + 1];   // glTF: origem em cima; Unity: embaixo
                    }
                    if (d.Colors != null)
                    {
                        int c = (baseVertex + i) * 4;
                        if (part.col != null)
                        {
                            for (int k = 0; k < part.colComps; k++) d.Colors[c + k] = part.col[i * part.colComps + k];
                            if (part.colComps == 3) d.Colors[c + 3] = 1f;
                        }
                        else for (int k = 0; k < 4; k++) d.Colors[c + k] = 1f;
                    }
                }

                var tris = new int[part.tris.Length];
                for (int t = 0; t + 2 < part.tris.Length; t += 3)
                {
                    // espelhar X inverte o sentido dos triângulos: troca o 2º e o 3º vértice
                    tris[t] = baseVertex + part.tris[t];
                    tris[t + 1] = baseVertex + part.tris[t + 2];
                    tris[t + 2] = baseVertex + part.tris[t + 1];
                }
                d.SubMeshes.Add(tris);
                d.SubMeshMaterials.Add(part.p.Material);
                baseVertex += n;
            }
            if (total == 0)
                for (int k = 0; k < 3; k++) { d.BoundsMin[k] = 0f; d.BoundsMax[k] = 0f; }
            return d;
        }

        float[] Optional(int accessor, int comps, int vertexCount, string label, string meshName)
        {
            if (accessor < 0) return null;
            float[] v = ReadAccessor(accessor, out int c);
            if (c != comps || v.Length / c != vertexCount)
            {
                Warnings.Add("malha '" + meshName + "': " + label + " inválido ignorado");
                return null;
            }
            return v;
        }

        static int[] ToTriangleList(int[] idx, int mode)
        {
            if (mode == 4)
            {
                if (idx.Length % 3 == 0) return idx;
                var cut = new int[idx.Length - idx.Length % 3];
                Array.Copy(idx, cut, cut.Length);
                return cut;
            }
            var list = new List<int>();
            for (int i = 2; i < idx.Length; i++)
            {
                if (mode == 5)   // strip: alterna a ordem para manter a frente
                {
                    if ((i & 1) == 0) { list.Add(idx[i - 2]); list.Add(idx[i - 1]); list.Add(idx[i]); }
                    else { list.Add(idx[i - 1]); list.Add(idx[i - 2]); list.Add(idx[i]); }
                }
                else { list.Add(idx[0]); list.Add(idx[i - 1]); list.Add(idx[i]); }   // fan
            }
            return list.ToArray();
        }

        /// <summary>Transform local do nó no espaço do Unity (posição, rotação x/y/z/w e escala).</summary>
        public void GetUnityTrs(int nodeIndex, out float[] t, out float[] r, out float[] s)
        {
            var n = Nodes[nodeIndex];
            float[] T = n.Translation, R = n.Rotation, S = n.Scale;
            if (n.Matrix != null && n.Matrix.Length == 16) Decompose(n.Matrix, out T, out R, out S);
            t = new[] { -T[0], T[1], T[2] };
            r = new[] { R[0], -R[1], -R[2], R[3] };   // rotação espelhada em X
            s = new[] { S[0], S[1], S[2] };
        }

        static void Decompose(float[] m, out float[] t, out float[] q, out float[] s)
        {
            t = new[] { m[12], m[13], m[14] };
            float sx = Len(m[0], m[1], m[2]), sy = Len(m[4], m[5], m[6]), sz = Len(m[8], m[9], m[10]);
            float det = m[0] * (m[5] * m[10] - m[9] * m[6]) - m[4] * (m[1] * m[10] - m[9] * m[2]) + m[8] * (m[1] * m[6] - m[5] * m[2]);
            if (det < 0f) sx = -sx;
            s = new[] { sx, sy, sz };
            if (sx == 0f || sy == 0f || sz == 0f) { q = new[] { 0f, 0f, 0f, 1f }; return; }
            float r00 = m[0] / sx, r10 = m[1] / sx, r20 = m[2] / sx;
            float r01 = m[4] / sy, r11 = m[5] / sy, r21 = m[6] / sy;
            float r02 = m[8] / sz, r12 = m[9] / sz, r22 = m[10] / sz;
            float trace = r00 + r11 + r22;
            float x, y, z, w;
            if (trace > 0f)
            {
                float k = (float)Math.Sqrt(trace + 1f) * 2f;
                w = 0.25f * k; x = (r21 - r12) / k; y = (r02 - r20) / k; z = (r10 - r01) / k;
            }
            else if (r00 > r11 && r00 > r22)
            {
                float k = (float)Math.Sqrt(1f + r00 - r11 - r22) * 2f;
                w = (r21 - r12) / k; x = 0.25f * k; y = (r01 + r10) / k; z = (r02 + r20) / k;
            }
            else if (r11 > r22)
            {
                float k = (float)Math.Sqrt(1f + r11 - r00 - r22) * 2f;
                w = (r02 - r20) / k; x = (r01 + r10) / k; y = 0.25f * k; z = (r12 + r21) / k;
            }
            else
            {
                float k = (float)Math.Sqrt(1f + r22 - r00 - r11) * 2f;
                w = (r10 - r01) / k; x = (r02 + r20) / k; y = (r12 + r21) / k; z = 0.25f * k;
            }
            q = new[] { x, y, z, w };
        }

        static float Len(float x, float y, float z) => (float)Math.Sqrt(x * x + y * y + z * z);

        // =====================================================================
        // Accessors
        // =====================================================================

        /// <summary>Lê um accessor como floats (inteiros normalizados viram 0..1 ou -1..1).</summary>
        public float[] ReadAccessor(int index, out int components)
        {
            if (index < 0 || index >= accessors.Count) throw new InvalidDataException("accessor " + index + " inexistente");
            var a = accessors[index];
            components = a.Components;
            if (a.Components <= 0) throw new InvalidDataException("accessor " + index + " com tipo desconhecido");
            int size = ComponentSize(a.ComponentType);
            if (size == 0) throw new InvalidDataException("accessor " + index + " com componentType " + a.ComponentType + " desconhecido");
            if (a.Count < 0 || (long)a.Count * a.Components > 64L * 1024 * 1024) throw new InvalidDataException("accessor " + index + " com tamanho inválido");
            var result = new float[(long)a.Count * a.Components];
            if (a.BufferView >= 0) ReadInto(result, a.BufferView, a.ByteOffset, a.Count, a.Components, a.ComponentType, a.Normalized, index);

            if (a.Sparse != null)
            {
                int n = Int(a.Sparse, "count", 0);
                if (n < 0 || n > a.Count) throw new InvalidDataException("accessor " + index + " com dados esparsos inválidos");
                var si = Obj(a.Sparse, "indices");
                var sv = Obj(a.Sparse, "values");
                var where = new float[n];
                ReadInto(where, Int(si, "bufferView", -1), Int(si, "byteOffset", 0), n, 1, Int(si, "componentType", 5125), false, index);
                var values = new float[(long)n * a.Components];
                ReadInto(values, Int(sv, "bufferView", -1), Int(sv, "byteOffset", 0), n, a.Components, a.ComponentType, a.Normalized, index);
                for (int i = 0; i < n; i++)
                {
                    int e = (int)where[i];
                    if (e < 0 || e >= a.Count) throw new InvalidDataException("accessor " + index + ": índice esparso fora do intervalo");
                    Array.Copy(values, i * a.Components, result, e * a.Components, a.Components);
                }
            }
            return result;
        }

        int[] ReadIndices(int index)
        {
            if (index < 0 || index >= accessors.Count) throw new InvalidDataException("accessor de índices " + index + " inexistente");
            var a = accessors[index];
            if (a.Components != 1 || (a.ComponentType != 5121 && a.ComponentType != 5123 && a.ComponentType != 5125))
                throw new InvalidDataException("accessor de índices " + index + " com formato inválido");
            var raw = ReadAccessor(index, out _);   // float é exato até 16 milhões de vértices
            var r = new int[raw.Length];
            for (int i = 0; i < raw.Length; i++) r[i] = (int)raw[i];
            return r;
        }

        void ReadInto(float[] dst, int viewIndex, int byteOffset, int count, int comps, int type, bool normalized, int accessorIndex)
        {
            if (viewIndex < 0 || viewIndex >= bufferViews.Count) throw new InvalidDataException("accessor " + accessorIndex + ": bufferView inexistente");
            var bv = bufferViews[viewIndex];
            var buf = buffers[bv.Buffer];
            int size = ComponentSize(type);
            if (size == 0) throw new InvalidDataException("accessor " + accessorIndex + ": componentType " + type + " desconhecido");
            int elem = size * comps;
            int stride = bv.ByteStride > 0 ? bv.ByteStride : elem;
            long start = (long)bv.ByteOffset + byteOffset;
            if (count > 0 && start + (long)(count - 1) * stride + elem > (long)bv.ByteOffset + bv.ByteLength)
                throw new InvalidDataException("accessor " + accessorIndex + " passa do fim do bufferView");
            for (int i = 0; i < count; i++)
            {
                int o = (int)(start + (long)i * stride);
                for (int c = 0; c < comps; c++) dst[i * comps + c] = Component(buf, o + c * size, type, normalized);
            }
        }

        static float Component(byte[] b, int o, int type, bool normalized)
        {
            switch (type)
            {
                case 5126: return BitConverter.ToSingle(b, o);
                case 5121: return normalized ? b[o] / 255f : b[o];
                case 5120: { sbyte v = (sbyte)b[o]; return normalized ? Math.Max(v / 127f, -1f) : v; }
                case 5123: { int v = b[o] | (b[o + 1] << 8); return normalized ? v / 65535f : v; }
                case 5122: { short v = (short)(b[o] | (b[o + 1] << 8)); return normalized ? Math.Max(v / 32767f, -1f) : v; }
                case 5125: return U32(b, o);
                default: return 0f;
            }
        }

        static int ComponentSize(int type)
        {
            switch (type)
            {
                case 5120: case 5121: return 1;
                case 5122: case 5123: return 2;
                case 5125: case 5126: return 4;
                default: return 0;
            }
        }

        static int ComponentsOf(string type)
        {
            switch (type)
            {
                case "SCALAR": return 1;
                case "VEC2": return 2;
                case "VEC3": return 3;
                case "VEC4": return 4;
                case "MAT2": return 4;
                case "MAT3": return 9;
                case "MAT4": return 16;
                default: return 0;
            }
        }

        static uint U32(byte[] b, int o) => (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));

        static byte[] DecodeDataUri(string uri)
        {
            int comma = uri.IndexOf(',');
            if (comma < 0 || uri.IndexOf(";base64", 0, comma, StringComparison.Ordinal) < 0)
                throw new InvalidDataException("data URI sem base64 não é suportada");
            try { return Convert.FromBase64String(uri.Substring(comma + 1)); }
            catch (FormatException) { throw new InvalidDataException("data URI com base64 inválido"); }
        }

        // =====================================================================
        // Acesso ao JSON
        // =====================================================================

        static readonly List<object> Empty = new List<object>();

        static Dictionary<string, object> Obj(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;

        static List<object> Arr(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out var v) && v is List<object> l ? l : Empty;

        static string Str(Dictionary<string, object> d, string key, string def) =>
            d != null && d.TryGetValue(key, out var v) && v is string s ? s : def;

        static int Int(Dictionary<string, object> d, string key, int def) =>
            d != null && d.TryGetValue(key, out var v) && v is double x ? (int)x : def;

        static float Float(Dictionary<string, object> d, string key, float def) =>
            d != null && d.TryGetValue(key, out var v) && v is double x ? (float)x : def;

        static bool Bool(Dictionary<string, object> d, string key, bool def) =>
            d != null && d.TryGetValue(key, out var v) && v is bool b ? b : def;

        static float[] Floats(Dictionary<string, object> d, string key, int count, float[] def)
        {
            if (d == null || !d.TryGetValue(key, out var v) || !(v is List<object> l) || l.Count < count) return def;
            var r = new float[count];
            for (int i = 0; i < count; i++) r[i] = l[i] is double x ? (float)x : 0f;
            return r;
        }
    }

    /// <summary>Parser JSON mínimo: objetos viram Dictionary, listas viram List, números viram double.</summary>
    static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i);
            Skip(s, ref i);
            while (i < s.Length && s[i] == '\0') i++;   // alguns exportadores completam o bloco com zeros
            if (i < s.Length) throw Error(i, "texto sobrando depois do JSON");
            return v;
        }

        static InvalidDataException Error(int i, string msg) => new InvalidDataException("JSON do .glb inválido (posição " + i + "): " + msg);

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw Error(i, "fim inesperado");
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (Word(s, ref i, "true")) return true;
            if (Word(s, ref i, "false")) return false;
            if (Word(s, ref i, "null")) return null;
            return ParseNumber(s, ref i);
        }

        static bool Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            Skip(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                Skip(s, ref i);
                if (i >= s.Length || s[i] != '"') throw Error(i, "esperava o nome de um campo");
                string key = ParseString(s, ref i);
                Skip(s, ref i);
                if (i >= s.Length || s[i] != ':') throw Error(i, "esperava ':'");
                i++;
                d[key] = Value(s, ref i);
                Skip(s, ref i);
                if (i >= s.Length) throw Error(i, "objeto sem '}'");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw Error(i, "esperava ',' ou '}'");
            }
        }

        static List<object> ParseArray(string s, ref int i)
        {
            var l = new List<object>();
            i++;
            Skip(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(Value(s, ref i));
                Skip(s, ref i);
                if (i >= s.Length) throw Error(i, "lista sem ']'");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return l; }
                throw Error(i, "esperava ',' ou ']'");
            }
        }

        static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (true)
            {
                if (i >= s.Length) throw Error(i, "texto sem aspas de fechamento");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw Error(i, "escape incompleto");
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                            throw Error(i, "\\u inválido");
                        sb.Append((char)code);
                        i += 4;
                        break;
                    default: throw Error(i, "escape desconhecido \\" + e);
                }
            }
        }

        static double ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == start) throw Error(i, "caractere inesperado '" + s[i] + "'");
            if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                throw Error(start, "número inválido");
            return d;
        }
    }
}
