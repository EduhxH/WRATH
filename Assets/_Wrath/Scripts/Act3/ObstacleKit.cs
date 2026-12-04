using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act3
{
    /// <summary>
    /// Monta os obstáculos do caminho grego, low-poly e facetados como o resto do jogo:
    /// colunas da beira que tombam (quebrada = 1 faixa, inteira = 2), coluna que sobe do chão, bloco de laje que sobe
    /// (pular) e o buraco (a laje cai; aqui só a rachadura, a névoa e a caixa de queda).
    /// Perigo tem a cor do anjo: veios vermelhos (materiais Corrupt*) e névoa vermelha subindo de onde algo vai sair.
    /// Para trocar por modelos da equipe: troque a malha do filho "Mesh" mantendo hitCenter/hitSize.
    /// </summary>
    public static class ObstacleKit
    {
        public const float RisingColumnHeight = 2.8f;
        public const float SlabHeight = 1.0f;

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Meshes.Clear();

        static Mesh Cached(string key, System.Func<MeshBuilder, Mesh> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build(new MeshBuilder());
            Meshes[key] = m;
            return m;
        }

        public static SummonedObstacle Build(ObstacleKind kind, ChaseTuning t, Transform parent, int variant)
        {
            var root = new GameObject("Obstacle_" + kind);
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var o = root.AddComponent<SummonedObstacle>();
            o.kind = kind;
            Material crackMat = TempleKit.Mat(TempleKit.Crack);
            float R = TempleKit.ColumnRadius;

            if (kind == ObstacleKind.Hole)
            {
                // a laje do módulo é que cai; aqui só a rachadura por cima dela, a névoa e a "caixa" da boca do buraco
                float w = t.laneWidth, d = TempleKit.SegmentLength;
                o.hitCenter = new Vector3(0f, -3.15f, 0f);
                o.hitSize = new Vector3(w, 5.7f, d);
                o.emergeTime = 0.2f;
                o.crack = Decal(root.transform, "Crack", TempleKit.FlatQuad("Act3_CrackHole_" + w.ToString("0.0"), crackMat, w * 0.95f, d * 0.95f), crackMat, new Vector3(0f, 0.012f, 0f));
                o.crack.enabled = false;
                o.haze = Haze(root.transform, w - 0.2f, d - 0.2f, -0.8f, 2.2f);
                return o;
            }

            // corpo: pivô (colunas) ou corpo que sobe, com a malha num filho
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var meshGo = new GameObject("Mesh");
            meshGo.transform.SetParent(body.transform, false);
            var mf = meshGo.AddComponent<MeshFilter>();
            var mr = meshGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            var col = body.AddComponent<BoxCollider>();

            switch (kind)
            {
                case ObstacleKind.BrokenColumn:
                case ObstacleKind.Column:
                {
                    bool broken = kind == ObstacleKind.BrokenColumn;
                    float H = broken ? TempleKit.BrokenHeight : TempleKit.ColumnHeight;
                    o.length = H;
                    // pivô na aresta de dentro da base: gira −90° em Z e a coluna deita ao longo de +X local
                    body.transform.localPosition = new Vector3(R, 0f, 0f);
                    meshGo.transform.localPosition = new Vector3(-R, 0f, 0f);
                    mf.sharedMesh = FallingColumnMesh(broken, variant % 3);
                    mr.sharedMaterials = new[] { TempleKit.Mat(TempleKit.CorruptMarble), TempleKit.Mat(TempleKit.CorruptColumn) };   // ordem das submalhas: plinto/capitel, fuste
                    col.center = new Vector3(-R, H * 0.5f, 0f);
                    col.size = new Vector3(2f * R + 0.1f, H, 2f * R + 0.1f);
                    // deitada: x [R, R + H], y [0, 1,1], z ±0,55 (o capitel e o plinto são um pouco mais largos)
                    o.hitCenter = new Vector3(R + H * 0.5f, 0.55f, 0f);
                    o.hitSize = new Vector3(H, broken ? 1.05f : 1.15f, 1.1f);
                    o.vaultTop = broken ? 1.05f : 1.18f;
                    o.emergeTime = 0.82f;
                    o.crack = Decal(root.transform, "Crack", TempleKit.FlatQuad("Act3_CrackBase", crackMat, 1.5f, 1.5f), crackMat, new Vector3(0f, 0.014f, 0f));
                    var lineMat = TempleKit.Mat(TempleKit.Line);
                    o.line = Decal(root.transform, "FallLine", FallLineMesh(H), lineMat, Vector3.zero);
                    break;
                }
                case ObstacleKind.RisingColumn:
                {
                    mf.sharedMesh = RisingColumnMesh(variant % 2);
                    mr.sharedMaterials = new[] { TempleKit.Mat(TempleKit.CorruptColumn), TempleKit.Mat(TempleKit.CorruptMarble) };   // sem plinto: fuste primeiro, depois o anel
                    o.hitCenter = new Vector3(0f, RisingColumnHeight * 0.5f + 0.05f, 0f);
                    o.hitSize = new Vector3(1.4f, RisingColumnHeight + 0.1f, 1.4f);
                    o.hiddenOffset = new Vector3(0f, -RisingColumnHeight - 0.4f, 0f);
                    o.emergeTime = 0.45f;
                    o.crack = Decal(root.transform, "Crack", TempleKit.FlatQuad("Act3_CrackRise", crackMat, 2.4f, 2.4f), crackMat, new Vector3(0f, 0.012f, 0f));
                    o.haze = Haze(root.transform, 1.8f, 1.8f, 0f, 3.2f);
                    col.center = o.hitCenter;
                    col.size = o.hitSize;
                    break;
                }
                default:   // RisingSlab
                {
                    float w = t.laneWidth - 0.1f, d = 2f;
                    mf.sharedMesh = SlabBlockMesh(w, d);
                    mr.sharedMaterials = new[] { TempleKit.Mat(TempleKit.Slab), TempleKit.Mat(TempleKit.Stone) };
                    o.hitCenter = new Vector3(0f, SlabHeight * 0.5f, 0f);
                    o.hitSize = new Vector3(w, SlabHeight, d);
                    o.hiddenOffset = new Vector3(0f, -SlabHeight - 0.06f, 0f);
                    o.vaultTop = SlabHeight;
                    o.emergeTime = 0.4f;
                    o.crack = Decal(root.transform, "Crack", TempleKit.FlatQuad("Act3_CrackSlab", crackMat, w + 0.3f, d + 0.6f), crackMat, new Vector3(0f, 0.012f, 0f));
                    o.haze = Haze(root.transform, w - 0.1f, d + 0.2f, 0f, 2.4f);
                    col.center = o.hitCenter;
                    col.size = o.hitSize;
                    break;
                }
            }

            col.enabled = false;
            var rb = body.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            o.body = body.transform;
            o.solid = col;
            o.bodyRenderers = new Renderer[] { mr };
            body.SetActive(false);
            if (o.crack != null) o.crack.enabled = false;
            if (o.line != null) o.line.enabled = false;
            return o;
        }

        /// <summary>Névoa vermelha (aditiva) em volta de onde o obstáculo vai sair; desligada até o aviso.</summary>
        static MeshRenderer Haze(Transform parent, float w, float d, float y0, float y1)
        {
            var mat = TempleKit.Mat(TempleKit.Haze);
            var r = Decal(parent, "Haze", HazeMesh(w, d, y0, y1, mat), mat, Vector3.zero);
            r.enabled = false;
            return r;
        }

        static MeshRenderer Decal(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // =====================================================================
        // Malhas
        // =====================================================================

        /// <summary>A coluna da beira: plinto, fuste com caneluras e capitel (inteira) ou topo partido (quebrada).</summary>
        static Mesh FallingColumnMesh(bool broken, int v) => Cached("Obs_FallCol_" + (broken ? "B" : "F") + v, b =>
        {
            float H = broken ? TempleKit.BrokenHeight : TempleKit.ColumnHeight;
            TempleKit.AddColumn(b, Vector3.zero, Quaternion.identity, H, TempleKit.ColumnRadius, broken, 300 + v * 17);
            return b.Build("Obs_FallCol");
        });

        /// <summary>Coluna que sobe do chão (sem plinto: ela atravessa a laje), topo partido.</summary>
        static Mesh RisingColumnMesh(int v) => Cached("Obs_RiseCol_" + v, b =>
        {
            TempleKit.AddColumn(b, new Vector3(0f, -0.4f, 0f), Quaternion.identity, RisingColumnHeight + 0.4f, 0.62f, true, 700 + v * 29, false);
            // anel de mármore no pé (a laje rachada em volta)
            b.Prism(TempleKit.Mat(TempleKit.Marble), new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.12f, 0f), 0.82f, 0.7f, 12, 1f, null, false, true);
            return b.Build("Obs_RiseCol");
        });

        /// <summary>Bloco de laje que sobe (topo de laje com juntas, laterais de cantaria).</summary>
        static Mesh SlabBlockMesh(float w, float d) => Cached("Obs_Slab_" + w.ToString("0.00"), b =>
        {
            Material top = TempleKit.Mat(TempleKit.Slab), side = TempleKit.Mat(TempleKit.Stone);
            float x = w * 0.5f, z = d * 0.5f, h = SlabHeight;
            b.Quad(top, new Vector3(-x, h, -z), new Vector3(-x, h, z), new Vector3(x, h, z), new Vector3(x, h, -z),
                   new Vector2(0.1f, 0.1f), new Vector2(0.1f, 0.1f + d / 6f), new Vector2(0.1f + w / 6f, 0.1f + d / 6f), new Vector2(0.1f + w / 6f, 0.1f));
            b.Box(side, new Vector3(0f, h * 0.5f - 0.03f, 0f), new Vector3(w, h - 0.06f, d), 2f, false);
            return b.Build("Obs_Slab");
        });

        /// <summary>
        /// Quatro cartões verticais em volta de um retângulo w × d, de y0 a y1. v = 1 embaixo (a textura de raio é forte
        /// em v = 1): a luz sobe do chão e some para cima. Cull off no material: um quad por lado basta.
        /// </summary>
        static Mesh HazeMesh(float w, float d, float y0, float y1, Material m) =>
            Cached("Obs_Haze_" + w.ToString("0.00") + "x" + d.ToString("0.00") + "_" + y0.ToString("0.0") + "_" + y1.ToString("0.0"), b =>
        {
            float x = w * 0.5f, z = d * 0.5f;
            Vector2 bl = new Vector2(0f, 1f), tl = new Vector2(0f, 0f), tr = new Vector2(1f, 0f), br = new Vector2(1f, 1f);
            b.Quad(m, new Vector3(-x, y0, -z), new Vector3(-x, y1, -z), new Vector3(x, y1, -z), new Vector3(x, y0, -z), bl, tl, tr, br);   // frente
            b.Quad(m, new Vector3(x, y0, z), new Vector3(x, y1, z), new Vector3(-x, y1, z), new Vector3(-x, y0, z), bl, tl, tr, br);       // fundo
            b.Quad(m, new Vector3(-x, y0, z), new Vector3(-x, y1, z), new Vector3(-x, y1, -z), new Vector3(-x, y0, -z), bl, tl, tr, br);   // esquerda
            b.Quad(m, new Vector3(x, y0, -z), new Vector3(x, y1, -z), new Vector3(x, y1, z), new Vector3(x, y0, z), bl, tl, tr, br);       // direita
            return b.Build("Obs_Haze");
        });

        /// <summary>Faixa no chão de x = R até R + H (onde a coluna vai deitar), virada para cima, v na largura.</summary>
        static Mesh FallLineMesh(float H) => Cached("Obs_FallLine_" + H.ToString("0.0"), b =>
        {
            float x0 = TempleKit.ColumnRadius, x1 = x0 + H, w = 0.6f, y = 0.022f;
            b.QuadUnit(TempleKit.Mat(TempleKit.Line), new Vector3(x0, y, -w), new Vector3(x0, y, w), new Vector3(x1, y, w), new Vector3(x1, y, -w));
            return b.Build("Obs_FallLine");
        });
    }
}
