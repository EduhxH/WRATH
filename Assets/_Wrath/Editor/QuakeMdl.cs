using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Leitor do formato .mdl do Quake 1, sem nenhuma dependência do Unity (dá para testar fora do editor).
    /// Também gera os dados de malha já no espaço do Unity: x direita, y cima, z frente (Quake: x frente, y esquerda, z cima).
    /// Usado pelo QuakeMdlImporter.
    /// </summary>
    public sealed class QuakeMdl
    {
        public const int IdentIDPO = 0x4F504449;   // "IDPO"

        public enum Winding { Quake, Flip, AutoByVolume }

        public struct ClipRange
        {
            public string Name;
            public int Start;
            public int Length;
        }

        public sealed class MeshData
        {
            public int VertexCount;
            public int FrameCount;
            public int[] SourceVertex;   // vértice do MDL que originou cada vértice do Unity
            public float[] Positions;    // FrameCount * VertexCount * 3
            public float[] Normals;      // FrameCount * VertexCount * 3
            public float[] UVs;          // VertexCount * 2 (v = 0 embaixo, como a skin gravada pelo SkinToRgba)
            public int[] Indices;
            public readonly float[] BoundsMin = new float[3];
            public readonly float[] BoundsMax = new float[3];
            public bool Flipped;
        }

        public readonly float[] Scale = new float[3];
        public readonly float[] Translate = new float[3];
        public int SkinWidth, SkinHeight, NumVerts, NumTris;
        public byte[] Skin;                 // primeira skin: índices da paleta, linha 0 = topo
        public bool[] OnSeam;
        public int[] S, T;
        public bool[] FacesFront;
        public int[] Triangles;             // 3 índices por triângulo
        public readonly List<string> FrameNames = new List<string>();
        public readonly List<byte[]> FrameVerts = new List<byte[]>();   // 4 bytes por vértice: x, y, z, índice da normal
        public long BytesConsumed;

        // =====================================================================
        // Leitura
        // =====================================================================

        public static QuakeMdl Parse(byte[] data)
        {
            if (data == null || data.Length < 84) throw new InvalidDataException("Arquivo pequeno demais para ser um MDL.");
            var m = new QuakeMdl();
            using (var r = new BinaryReader(new MemoryStream(data, false)))
            {
                if (r.ReadInt32() != IdentIDPO) throw new InvalidDataException("Não é um MDL do Quake 1 (assinatura IDPO ausente).");
                int version = r.ReadInt32();
                if (version != 6) throw new InvalidDataException("Versão de MDL não suportada: " + version);
                for (int i = 0; i < 3; i++) m.Scale[i] = r.ReadSingle();
                for (int i = 0; i < 3; i++) m.Translate[i] = r.ReadSingle();
                r.ReadSingle();                                   // raio
                r.ReadSingle(); r.ReadSingle(); r.ReadSingle();   // posição dos olhos
                int numSkins = r.ReadInt32();
                m.SkinWidth = r.ReadInt32();
                m.SkinHeight = r.ReadInt32();
                m.NumVerts = r.ReadInt32();
                m.NumTris = r.ReadInt32();
                int numFrames = r.ReadInt32();
                r.ReadInt32();   // synctype
                r.ReadInt32();   // flags
                r.ReadSingle();  // size

                if (m.SkinWidth <= 0 || m.SkinHeight <= 0 || (long)m.SkinWidth * m.SkinHeight > 4096 * 4096)
                    throw new InvalidDataException("Tamanho de skin inválido: " + m.SkinWidth + "x" + m.SkinHeight);
                if (m.NumVerts <= 0 || m.NumVerts > 65536 || m.NumTris <= 0 || m.NumTris > 262144 || numFrames <= 0 || numFrames > 16384 || numSkins < 0 || numSkins > 1024)
                    throw new InvalidDataException("Cabeçalho inválido (vértices/triângulos/frames/skins).");

                // skins (guarda a primeira)
                int skinSize = m.SkinWidth * m.SkinHeight;
                for (int s = 0; s < numSkins; s++)
                {
                    int group = r.ReadInt32();
                    int count = 1;
                    if (group != 0)
                    {
                        count = r.ReadInt32();
                        if (count <= 0 || count > 1024) throw new InvalidDataException("Grupo de skins inválido.");
                        Need(r.ReadBytes(count * 4), count * 4);   // tempos
                    }
                    for (int k = 0; k < count; k++)
                    {
                        var px = Need(r.ReadBytes(skinSize), skinSize);
                        if (m.Skin == null) m.Skin = px;
                    }
                }

                // coordenadas de textura
                m.OnSeam = new bool[m.NumVerts];
                m.S = new int[m.NumVerts];
                m.T = new int[m.NumVerts];
                for (int i = 0; i < m.NumVerts; i++)
                {
                    m.OnSeam[i] = r.ReadInt32() != 0;
                    m.S[i] = r.ReadInt32();
                    m.T[i] = r.ReadInt32();
                }

                // triângulos
                m.FacesFront = new bool[m.NumTris];
                m.Triangles = new int[m.NumTris * 3];
                for (int t = 0; t < m.NumTris; t++)
                {
                    m.FacesFront[t] = r.ReadInt32() != 0;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = r.ReadInt32();
                        if (v < 0 || v >= m.NumVerts) throw new InvalidDataException("Triângulo aponta para vértice inexistente: " + v);
                        m.Triangles[t * 3 + k] = v;
                    }
                }

                // frames (grupos são achatados em frames simples)
                for (int f = 0; f < numFrames; f++)
                {
                    int type = r.ReadInt32();
                    if (type == 0) m.ReadSimpleFrame(r);
                    else
                    {
                        int count = r.ReadInt32();
                        if (count <= 0 || count > 16384) throw new InvalidDataException("Grupo de frames inválido.");
                        Need(r.ReadBytes(8), 8);             // bbox do grupo
                        Need(r.ReadBytes(count * 4), count * 4);   // tempos
                        for (int k = 0; k < count; k++) m.ReadSimpleFrame(r);
                    }
                }
                m.BytesConsumed = r.BaseStream.Position;
            }
            return m;
        }

        void ReadSimpleFrame(BinaryReader r)
        {
            Need(r.ReadBytes(8), 8);   // bboxmin + bboxmax
            var nameBytes = Need(r.ReadBytes(16), 16);
            int len = Array.IndexOf(nameBytes, (byte)0);
            if (len < 0) len = 16;
            FrameNames.Add(Encoding.ASCII.GetString(nameBytes, 0, len));
            FrameVerts.Add(Need(r.ReadBytes(NumVerts * 4), NumVerts * 4));
        }

        static byte[] Need(byte[] bytes, int expected)
        {
            if (bytes.Length != expected) throw new EndOfStreamException("MDL truncado.");
            return bytes;
        }

        // =====================================================================
        // Malha no espaço do Unity
        // =====================================================================

        /// <summary>
        /// Duplica os vértices da costura (seam), converte eixos/escala e calcula normais suaves por frame.
        /// Ordem dos vértices: o Quake desenha em sentido horário (glCullFace(GL_FRONT)); a troca de eixos espelha o
        /// espaço, o que já resulta na ordem horária do Unity. Por isso o padrão é não inverter (Winding.Quake).
        /// </summary>
        public MeshData BuildMesh(float unitScale, Winding winding)
        {
            var map = new Dictionary<int, int>();
            var remap = new List<int>();
            var uvs = new List<float>();
            var indices = new int[NumTris * 3];
            for (int t = 0; t < NumTris; t++)
            {
                for (int k = 0; k < 3; k++)
                {
                    int v = Triangles[t * 3 + k];
                    bool back = !FacesFront[t] && OnSeam[v];
                    int key = v * 2 + (back ? 1 : 0);
                    if (!map.TryGetValue(key, out int ui))
                    {
                        ui = remap.Count;
                        map[key] = ui;
                        remap.Add(v);
                        float s = S[v] + (back ? SkinWidth * 0.5f : 0f);
                        uvs.Add((s + 0.5f) / SkinWidth);
                        uvs.Add(1f - (T[v] + 0.5f) / SkinHeight);
                    }
                    indices[t * 3 + k] = ui;
                }
            }

            int vc = remap.Count;
            int fc = FrameVerts.Count;
            var mdlPos = new float[fc * NumVerts * 3];
            for (int f = 0; f < fc; f++)
            {
                var b = FrameVerts[f];
                for (int v = 0; v < NumVerts; v++)
                {
                    float qx = Scale[0] * b[v * 4] + Translate[0];
                    float qy = Scale[1] * b[v * 4 + 1] + Translate[1];
                    float qz = Scale[2] * b[v * 4 + 2] + Translate[2];
                    int o = (f * NumVerts + v) * 3;
                    mdlPos[o] = -qy * unitScale;
                    mdlPos[o + 1] = qz * unitScale;
                    mdlPos[o + 2] = qx * unitScale;
                }
            }

            var tris = (int[])Triangles.Clone();
            bool flip = winding == Winding.Flip;
            if (winding == Winding.AutoByVolume) flip = SignedVolume(mdlPos, 0, tris) < 0.0;
            if (flip)
            {
                for (int t = 0; t < NumTris; t++)
                {
                    int i1 = t * 3 + 1, i2 = t * 3 + 2;
                    (indices[i1], indices[i2]) = (indices[i2], indices[i1]);
                    (tris[i1], tris[i2]) = (tris[i2], tris[i1]);
                }
            }

            var data = new MeshData
            {
                VertexCount = vc,
                FrameCount = fc,
                SourceVertex = remap.ToArray(),
                Positions = new float[fc * vc * 3],
                Normals = new float[fc * vc * 3],
                UVs = uvs.ToArray(),
                Indices = indices,
                Flipped = flip,
            };
            for (int i = 0; i < 3; i++) { data.BoundsMin[i] = float.MaxValue; data.BoundsMax[i] = float.MinValue; }

            var accum = new float[NumVerts * 3];
            for (int f = 0; f < fc; f++)
            {
                Array.Clear(accum, 0, accum.Length);
                int fo = f * NumVerts * 3;
                for (int t = 0; t < NumTris; t++)
                {
                    int a = tris[t * 3], b = tris[t * 3 + 1], c = tris[t * 3 + 2];
                    float ax = mdlPos[fo + a * 3], ay = mdlPos[fo + a * 3 + 1], az = mdlPos[fo + a * 3 + 2];
                    float e1x = mdlPos[fo + b * 3] - ax, e1y = mdlPos[fo + b * 3 + 1] - ay, e1z = mdlPos[fo + b * 3 + 2] - az;
                    float e2x = mdlPos[fo + c * 3] - ax, e2y = mdlPos[fo + c * 3 + 1] - ay, e2z = mdlPos[fo + c * 3 + 2] - az;
                    float nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
                    foreach (int v in new[] { a, b, c })
                    {
                        accum[v * 3] += nx; accum[v * 3 + 1] += ny; accum[v * 3 + 2] += nz;
                    }
                }
                for (int u = 0; u < vc; u++)
                {
                    int v = remap[u];
                    int src = fo + v * 3, dst = (f * vc + u) * 3;
                    for (int i = 0; i < 3; i++)
                    {
                        float p = mdlPos[src + i];
                        data.Positions[dst + i] = p;
                        if (p < data.BoundsMin[i]) data.BoundsMin[i] = p;
                        if (p > data.BoundsMax[i]) data.BoundsMax[i] = p;
                    }
                    float nx = accum[v * 3], ny = accum[v * 3 + 1], nz = accum[v * 3 + 2];
                    float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (len > 1e-12f) { nx /= len; ny /= len; nz /= len; }
                    else { nx = 0f; ny = 1f; nz = 0f; }
                    data.Normals[dst] = nx; data.Normals[dst + 1] = ny; data.Normals[dst + 2] = nz;
                }
            }
            return data;
        }

        /// <summary>Volume com sinal (x6) de um frame: positivo = faces da frente apontando para fora no Unity.</summary>
        public static double SignedVolume(float[] positions, int firstFloat, int[] tris)
        {
            double vol = 0;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = firstFloat + tris[t] * 3, b = firstFloat + tris[t + 1] * 3, c = firstFloat + tris[t + 2] * 3;
                double cx = (double)positions[b + 1] * positions[c + 2] - (double)positions[b + 2] * positions[c + 1];
                double cy = (double)positions[b + 2] * positions[c] - (double)positions[b] * positions[c + 2];
                double cz = (double)positions[b] * positions[c + 1] - (double)positions[b + 1] * positions[c];
                vol += positions[a] * cx + positions[a + 1] * cy + positions[a + 2] * cz;
            }
            return vol;
        }

        // =====================================================================
        // Clips e textura
        // =====================================================================

        /// <summary>Agrupa frames pelo nome sem os dígitos finais: shot1..shot6 => "shot".</summary>
        public static List<ClipRange> GroupClips(IList<string> frameNames)
        {
            var clips = new List<ClipRange>();
            var used = new Dictionary<string, int>();
            int i = 0;
            while (i < frameNames.Count)
            {
                string b = BaseName(frameNames[i]);
                int start = i;
                while (i < frameNames.Count && BaseName(frameNames[i]) == b) i++;
                string clipName = b;
                if (used.TryGetValue(b, out int n)) { used[b] = n + 1; clipName = b + "_" + (n + 1); }
                else used[b] = 1;
                clips.Add(new ClipRange { Name = clipName, Start = start, Length = i - start });
            }
            return clips;
        }

        public static string BaseName(string frameName)
        {
            int end = frameName.Length;
            while (end > 0 && char.IsDigit(frameName[end - 1])) end--;
            return (end > 0 ? frameName.Substring(0, end) : frameName).ToLowerInvariant();
        }

        /// <summary>
        /// Converte a skin para RGBA32 com a linha 0 embaixo (convenção do Unity). Sem paleta (null) sai em tons de cinza.
        /// Índices 224-254 da paleta do Quake são "fullbright" (brilham no escuro) e vão para a máscara de emissão.
        /// </summary>
        public static byte[] SkinToRgba(byte[] skin, int width, int height, byte[] palette, out byte[] fullbright, out bool hasFullbright)
        {
            bool hasPalette = palette != null && palette.Length >= 768;
            var rgba = new byte[width * height * 4];
            fullbright = new byte[width * height * 4];
            hasFullbright = false;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    byte idx = skin[y * width + x];
                    byte r = hasPalette ? palette[idx * 3] : idx;
                    byte g = hasPalette ? palette[idx * 3 + 1] : idx;
                    byte b = hasPalette ? palette[idx * 3 + 2] : idx;
                    int o = ((height - 1 - y) * width + x) * 4;
                    rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
                    bool fb = hasPalette && idx >= 224 && idx < 255;
                    fullbright[o] = fb ? r : (byte)0;
                    fullbright[o + 1] = fb ? g : (byte)0;
                    fullbright[o + 2] = fb ? b : (byte)0;
                    fullbright[o + 3] = 255;
                    hasFullbright |= fb;
                }
            }
            return rgba;
        }
    }
}
