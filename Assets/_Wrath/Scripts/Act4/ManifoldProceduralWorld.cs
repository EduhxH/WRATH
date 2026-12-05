using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act4
{
    /// <summary>
    /// A arena do Ato 4 em tinta e papel: uma espiral ascendente de lajes brancas de contorno preto em volta do
    /// Colosso (parado no centro do abismo), da base até a altura do braço direito, e o cenário distante.
    /// - 18 peças ao longo de um círculo de raio 22 m (θ começa em 95°, na frente, e diminui): partida, lajes, muros
    ///   baixos (vault), escadas, rampa, arco baixo (deslizar), checkpoints, o corredor suspenso fechado (Fase 2),
    ///   uma parede de pelo (aprender a agarrar com Shift) e o topo (onde a mão do Colosso pousa: Fase 3).
    ///   Entre as peças há vãos de 3 a 3,5 m (pulo correndo). NADA embaixo: cair é a morte (AbyssKillZone).
    /// - O corredor (CorridorRig): piso, teto, paredes com arcos cheios de grades verticais (onde se segura), portões
    ///   levadiços nas duas pontas e o encaixe no teto onde a mão agarra. O HoldToSurvive o levanta e vira.
    /// - Cenário distante instanciado (Graphics.RenderMeshInstanced): megaestruturas brancas estilo Manifold Garden
    ///   (pórticos, torres em degraus, escadarias recursivas, cruzes), de cabeça para baixo em cima (Up is Down),
    ///   sumindo na bruma luminosa; espirais de blocos brancos e pretos girando; pontos de tinta no ar.
    /// - No fim, BeginSuction puxa tudo em espiral para o buraco negro (o jogador por último).
    /// Ordem -70: os portões e o corredor se movem antes do carregamento do jogador (-60).
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class ManifoldProceduralWorld : MonoBehaviour
    {
        public static ManifoldProceduralWorld Instance { get; private set; }

        public const float Radius = 22f;
        public const float StartTheta = 95f;
        public const float SlabWidth = 7f;
        public const float SlabThickness = 1.2f;
        public const float CorridorInnerWidth = 4.6f;
        public const float CorridorInnerHeight = 4.2f;
        const float CorridorFloor = 0.4f;   // espessura do piso do corredor (degrau de entrada)
        const float CorridorRoof = 0.4f;

        public enum PieceKind { Start, Plain, Vault, Stairs, Slide, Check, Ramp, Corridor, FurWall, Top }

        struct PieceDef
        {
            public PieceKind kind;
            public float length, gap, rise;
            public PieceDef(PieceKind k, float l, float g, float r) { kind = k; length = l; gap = g; rise = r; }
        }

        // (tipo, comprimento no caminho, vão antes, subida em relação ao topo anterior) — conferido em spiral_design.py
        static readonly PieceDef[] Table =
        {
            new PieceDef(PieceKind.Start, 12f, 0f, 0f),
            new PieceDef(PieceKind.Plain, 7f, 3f, 0.9f),
            new PieceDef(PieceKind.Vault, 9f, 3f, 0.9f),
            new PieceDef(PieceKind.Stairs, 5f, 0f, 2f),
            new PieceDef(PieceKind.Plain, 7f, 3.5f, 1f),
            new PieceDef(PieceKind.Slide, 11f, 3f, 0.7f),
            new PieceDef(PieceKind.Check, 9f, 3.5f, 1f),       // C1
            new PieceDef(PieceKind.Ramp, 9f, 0f, 2.2f),
            new PieceDef(PieceKind.Stairs, 5f, 0f, 2f),
            new PieceDef(PieceKind.Check, 9f, 3f, 0.8f),       // C2 (antes do corredor)
            new PieceDef(PieceKind.Corridor, 16f, 0f, 0f),
            new PieceDef(PieceKind.Check, 8f, 0f, 0f),         // C3 (depois do corredor)
            new PieceDef(PieceKind.FurWall, 8f, 0f, 5f),
            new PieceDef(PieceKind.Vault, 9f, 3f, 1f),
            new PieceDef(PieceKind.Stairs, 6f, 0f, 2.4f),
            new PieceDef(PieceKind.Slide, 10f, 3f, 0.8f),
            new PieceDef(PieceKind.Stairs, 6f, 0f, 2.4f),
            new PieceDef(PieceKind.Top, 12f, 3f, 0.9f),        // C4 (a mão pousa aqui)
        };

        public class Piece
        {
            public int index;
            public PieceKind kind;
            public float length, gap, rise;
            /// <summary>Ângulos (graus) do começo, do fim e do centro (o caminho anda com θ diminuindo).</summary>
            public float thS, thE, thC;
            /// <summary>Altura do topo anterior (começo) e do topo desta peça.</summary>
            public float y0, y;
            public Transform root;
            public Vector3 forward, right;
            public float chord;
            public readonly List<Transform> blocks = new List<Transform>();
            public readonly List<Collider> colliders = new List<Collider>();
            public Vector3 Center => root.position;
        }

        /// <summary>O corredor suspenso fechado (Fase 2).</summary>
        public class CorridorRig
        {
            public Piece piece;
            /// <summary>Pivô no encaixe do teto (onde a mão agarra): o HoldToSurvive move e gira este transform.</summary>
            public Transform pivot;
            /// <summary>Corpo do corredor (piso no y 0 local, interior x ±2,3, y 0..4,2, z ±comprimento/2).</summary>
            public Transform body;
            public Transform gateIn, gateOut;
            public readonly List<Collider> colliders = new List<Collider>();
            public readonly List<Transform> blocks = new List<Transform>();
            public Vector3 restPosition;
            public Quaternion restRotation;
            public float halfLength;
            public float gate;          // 0 aberto … 1 fechado (animado)
            public bool gatesClosed;
            public const float GateRaise = 4.5f;

            /// <summary>Ponto (mundo) dentro do interior do corredor?</summary>
            public bool Inside(Vector3 world, float margin = 0f)
            {
                Vector3 l = body.InverseTransformPoint(world);
                return Mathf.Abs(l.x) <= CorridorInnerWidth * 0.5f + margin && l.y >= -0.5f - margin && l.y <= CorridorInnerHeight + margin
                       && Mathf.Abs(l.z) <= halfLength + margin;
            }

            public void SetColliders(bool on)
            {
                foreach (var c in colliders) if (c != null) c.enabled = on;
            }

            /// <summary>Volta à pose de repouso (sobre a laje).</summary>
            public void ResetPose()
            {
                pivot.SetPositionAndRotation(restPosition, restRotation);
                SetColliders(true);
            }
        }

        readonly List<Piece> pieces = new List<Piece>();
        readonly Dictionary<Collider, Piece> colliderPiece = new Dictionary<Collider, Piece>();
        public IReadOnlyList<Piece> Pieces => pieces;
        public CorridorRig Corridor { get; private set; }
        public Piece TopPiece => pieces.Count > 0 ? pieces[pieces.Count - 1] : null;
        public Piece FurWallPiece { get; private set; }
        /// <summary>Peças de checkpoint: C0 partida, C1, C2 (antes do corredor), C3 (depois), C4 topo.</summary>
        readonly List<Piece> checkpoints = new List<Piece>();
        readonly List<MeshRenderer> checkpointRings = new List<MeshRenderer>();
        public int CheckpointCount => checkpoints.Count;
        public float PathLength { get; private set; }
        bool built;
        float gateSeconds = 0.45f;
        Act4Tuning tuning;
        Transform piecesRoot;

        // cenário instanciado
        struct Spiral
        {
            public Vector3 center;
            public Quaternion rot;
            public float radius, rise, step, size, speed, phase;
            public int count;
        }
        readonly List<Spiral> spirals = new List<Spiral>();
        Matrix4x4[] farMatrices, farBase;
        Vector4[] farSuck;
        Matrix4x4[] whiteMatrices, inkMatrices;
        int whiteCount, inkCount;
        RenderParams farParams, whiteParams, inkParams;
        ParticleSystem motes;

        // sucção (fim)
        struct SuckEntry
        {
            public Transform t;
            public Vector3 start, startScale, spin;
            public Quaternion startRot;
            public float delay;
        }
        bool sucking;
        Vector3 holePos;
        float suckStart;
        readonly List<SuckEntry> suck = new List<SuckEntry>(2048);
        const float SuckDuration = 3.2f;
        public bool Sucking => sucking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // Geometria do caminho
        // =====================================================================

        static Vector3 OnCircle(float thDeg, float r, float y)
        {
            float a = thDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        /// <summary>Direção do caminho (θ diminuindo) no ângulo θ.</summary>
        public static Vector3 PathTangent(float thDeg)
        {
            float a = thDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
        }

        /// <summary>Direção para fora (do centro do Colosso para o ângulo θ).</summary>
        public static Vector3 Radial(float thDeg)
        {
            float a = thDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        public float ThetaToS(float th) => pieces.Count == 0 ? 0f : (pieces[0].thS - th) * Mathf.Deg2Rad * Radius;
        public float SToTheta(float s) => pieces.Count == 0 ? StartTheta : pieces[0].thS - s / Radius * Mathf.Rad2Deg;

        /// <summary>Altura da superfície no ângulo θ (graus, sem dar a volta). Nos vãos, a do lado mais perto.</summary>
        public float HeightAtTheta(float th)
        {
            if (pieces.Count == 0) return 0f;
            Piece best = pieces[0];
            float bestD = float.MaxValue;
            foreach (var p in pieces)
            {
                if (th <= p.thS && th >= p.thE) return SurfaceHeight(p, th);
                float d = Mathf.Min(Mathf.Abs(th - p.thS), Mathf.Abs(th - p.thE));
                if (d < bestD) { bestD = d; best = p; }
            }
            return SurfaceHeight(best, Mathf.Clamp(th, best.thE, best.thS));
        }

        static float SurfaceHeight(Piece p, float th)
        {
            float t = Mathf.InverseLerp(p.thS, p.thE, th);
            switch (p.kind)
            {
                case PieceKind.Ramp:
                    return Mathf.Lerp(p.y0, p.y, t);
                case PieceKind.Stairs:
                {
                    int n = StepCount(p);
                    int k = Mathf.Clamp(Mathf.FloorToInt(t * n), 0, n - 1);
                    return p.y0 + (k + 1) * (p.rise / n);
                }
                case PieceKind.Corridor:
                    return p.y + CorridorFloor;
                default:
                    return p.y;
            }
        }

        static int StepCount(Piece p) => Mathf.Max(1, Mathf.RoundToInt(p.rise / 0.4f));

        /// <summary>Ponto da linha central do caminho no comprimento s (altura = superfície), e a direção.</summary>
        public Vector3 PathPoint(float s, out Vector3 forward)
        {
            float th = SToTheta(s);
            forward = PathTangent(th);
            return OnCircle(th, Radius, HeightAtTheta(th));
        }

        /// <summary>
        /// Onde no caminho está o ponto p: devolve o ângulo θ "desenrolado" (a volta certa da espiral, pela altura)
        /// e a peça (ou a mais perto, num vão).
        /// </summary>
        public bool Locate(Vector3 p, out float theta, out Piece piece)
        {
            theta = StartTheta;
            piece = null;
            if (pieces.Count == 0) return false;
            float raw = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
            float best = float.MaxValue;
            for (int k = -2; k <= 1; k++)
            {
                float th = raw + 360f * k;
                if (th > pieces[0].thS + 25f || th < pieces[pieces.Count - 1].thE - 25f) continue;
                float h = HeightAtTheta(th);
                float score = Mathf.Abs(p.y - h);
                if (score < best)
                {
                    best = score;
                    theta = th;
                }
            }
            if (best == float.MaxValue) return false;
            float bd = float.MaxValue;
            foreach (var pc in pieces)
            {
                float d = theta <= pc.thS && theta >= pc.thE ? 0f : Mathf.Min(Mathf.Abs(theta - pc.thS), Mathf.Abs(theta - pc.thE));
                if (d < bd) { bd = d; piece = pc; }
            }
            return true;
        }

        public Piece PieceOf(Collider c) => c != null && colliderPiece.TryGetValue(c, out var p) ? p : null;

        /// <summary>O colisor é chão da espiral (ou do corredor)?</summary>
        public bool IsWorldCollider(Collider c) => c != null && colliderPiece.ContainsKey(c);

        /// <summary>Pose de respawn do checkpoint i (pés na laje, olhando para o caminho).</summary>
        public void CheckpointPose(int i, out Vector3 feet, out Quaternion facing)
        {
            i = Mathf.Clamp(i, 0, checkpoints.Count - 1);
            var p = checkpoints[i];
            float th = p.kind == PieceKind.Start ? Mathf.Lerp(p.thS, p.thE, 0.4f) : p.kind == PieceKind.Top ? Mathf.Lerp(p.thS, p.thE, 0.25f) : p.thC;
            feet = OnCircle(th, Radius, HeightAtTheta(th));
            facing = Quaternion.LookRotation(PathTangent(th), Vector3.up);
        }

        /// <summary>Índice do checkpoint desta peça (−1 se não for checkpoint).</summary>
        public int CheckpointIndex(Piece p) => p == null ? -1 : checkpoints.IndexOf(p);

        /// <summary>Acende a marca do checkpoint (anel branco no obelisco).</summary>
        public void MarkCheckpoint(int i)
        {
            if (i < 0 || i >= checkpointRings.Count || checkpointRings[i] == null) return;
            AbyssKit.SetColor(checkpointRings[i], AbyssKit.WhiteGlow);
        }

        // =====================================================================
        // Construção
        // =====================================================================

        /// <summary>Constrói a espiral, o corredor e o cenário. Chamado pelo Act4Director.</summary>
        public void Build(Act4Tuning t)
        {
            if (built) return;
            built = true;
            tuning = t ?? new Act4Tuning();
            var rng = new System.Random(tuning.seed);
            piecesRoot = new GameObject("Spiral").transform;
            piecesRoot.SetParent(transform, false);

            // ângulos e alturas
            float th = StartTheta, y = 0f, thEndPrev = 0f;
            for (int i = 0; i < Table.Length; i++)
            {
                var d = Table[i];
                var p = new Piece { index = i, kind = d.kind, length = d.length, gap = d.gap, rise = d.rise };
                float half = d.length * 0.5f / Radius * Mathf.Rad2Deg;
                if (i == 0)
                {
                    p.thC = th;
                    p.thS = th + half;
                }
                else
                {
                    p.thS = thEndPrev - d.gap / Radius * Mathf.Rad2Deg;
                    p.thC = p.thS - half;
                }
                p.thE = p.thC - half;
                p.y0 = y;
                y += d.rise;
                p.y = y;
                thEndPrev = p.thE;
                pieces.Add(p);
            }
            PathLength = ThetaToS(pieces[pieces.Count - 1].thE);

            for (int i = 0; i < pieces.Count; i++) BuildPiece(pieces[i], rng);
            BuildFarScenery(rng);
            BuildSpirals(rng);
            motes = AbyssKit.Dust(transform, "InkMotes", AbyssKit.InkDust, new Vector3(0f, 18f, 0f), new Vector3(120f, 80f, 120f), 46f,
                                  new Vector2(0.05f, 0.16f), new Vector2(8f, 14f), new Vector3(0f, -0.35f, 0f), 0f, 700);
            Physics.SyncTransforms();
        }

        Transform Blk(Piece p, Transform parent, Vector3 pos, Vector3 size, Quaternion rot, string mat, bool collider, string name = "Block")
        {
            var t = AbyssKit.Block(parent, pos, size, rot, mat, collider, true, name);
            p.blocks.Add(t);
            if (collider)
            {
                var c = t.GetComponent<Collider>();
                p.colliders.Add(c);
                colliderPiece[c] = p;
            }
            return t;
        }

        Transform Deco(Piece p, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, string mat, string name = "Deco", bool shadows = true)
        {
            var t = AbyssKit.Part(parent, mesh, pos, rot, scale, mat, shadows, name);
            p.blocks.Add(t);
            return t;
        }

        void BuildPiece(Piece p, System.Random rng)
        {
            float dTh = (p.thS - p.thE) * Mathf.Deg2Rad;
            Vector3 a = OnCircle(p.thS, Radius, 0f), b = OnCircle(p.thE, Radius, 0f);
            p.chord = Vector3.Distance(a, b);
            float sag = Radius * (1f - Mathf.Cos(dTh * 0.5f));
            p.forward = (b - a).normalized;
            p.right = Vector3.Cross(Vector3.up, p.forward);   // aponta para dentro (para o Colosso)
            Vector3 c = (a + b) * 0.5f + Radial(p.thC) * (sag * 0.5f);

            var go = new GameObject("Piece" + p.index + "_" + p.kind);
            p.root = go.transform;
            p.root.SetParent(piecesRoot, false);
            p.root.SetPositionAndRotation(new Vector3(c.x, p.y, c.z), Quaternion.LookRotation(p.forward, Vector3.up));
            Transform r = p.root;

            bool prevContiguous = p.index > 0 && p.gap <= 0.01f;
            bool nextContiguous = p.index + 1 < pieces.Count && pieces[p.index + 1].gap <= 0.01f;
            float len = p.chord + (prevContiguous ? 0.15f : 0f) + (nextContiguous ? 0.15f : 0f);
            float zShift = (nextContiguous ? 0.075f : 0f) - (prevContiguous ? 0.075f : 0f);
            float T = SlabThickness;
            // embaixo do corredor a laje tem a largura dele: sem beiral dos lados, ninguém contorna a Fase 2 por fora
            float W = p.kind == PieceKind.Corridor ? CorridorInnerWidth + 0.8f : SlabWidth;
            float hz = len * 0.5f;

            switch (p.kind)
            {
                case PieceKind.Stairs:
                {
                    int n = StepCount(p);
                    float tread = len / n, h = p.rise / n;
                    for (int k = 0; k < n; k++)
                    {
                        float top = p.y0 + (k + 1) * h - p.y;   // relativo à raiz (no topo final)
                        float bottom = p.y0 - T - p.y;
                        float z0 = -hz + zShift + k * tread;
                        Blk(p, r, new Vector3(0f, (top + bottom) * 0.5f, z0 + tread * 0.5f), new Vector3(W, top - bottom, tread + 0.02f), Quaternion.identity, AbyssKit.Pillar, true, "Step");
                    }
                    break;
                }
                case PieceKind.Ramp:
                {
                    float pitch = Mathf.Atan2(p.rise, len) * Mathf.Rad2Deg;
                    float slope = Mathf.Sqrt(len * len + p.rise * p.rise);
                    var rot = Quaternion.Euler(-pitch, 0f, 0f);
                    Vector3 topCenter = new Vector3(0f, (p.y0 + p.y) * 0.5f - p.y, zShift);
                    Blk(p, r, topCenter - rot * Vector3.up * (T * 0.5f), new Vector3(W, T, slope + 0.1f), rot, AbyssKit.Slab, true, "Ramp");
                    break;
                }
                case PieceKind.FurWall:
                {
                    // bloco do topo (y) até embaixo do começo; a face da frente (virada para quem chega) tem pelo
                    float bottom = p.y0 - T - p.y;
                    Blk(p, r, new Vector3(0f, bottom * 0.5f, zShift), new Vector3(W, -bottom, len), Quaternion.identity, AbyssKit.Cream, true, "FurWall");
                    var cs = p.blocks[p.blocks.Count - 1].gameObject.AddComponent<ClimbableSurface>();
                    cs.band = true;
                    cs.bandAxis = Vector3.back;
                    cs.bandHalfAngle = 40f;
                    ShellFur.Patch(r, "WallFur", new Vector3(0f, p.y0 - p.y + 0.05f, -hz + zShift - 0.02f), Quaternion.LookRotation(Vector3.back, Vector3.up),
                                   W - 0.8f, p.rise - 0.1f, 0.55f, 6.5f, 14);
                    // grades pretas nas bordas (lê como "agarre aqui")
                    Blk(p, r, new Vector3(-W * 0.5f + 0.2f, (p.y0 - p.y) * 0.5f, -hz + zShift - 0.1f), new Vector3(0.4f, p.rise, 0.3f), Quaternion.identity, AbyssKit.ShellDark, false, "WallEdge");
                    Blk(p, r, new Vector3(W * 0.5f - 0.2f, (p.y0 - p.y) * 0.5f, -hz + zShift - 0.1f), new Vector3(0.4f, p.rise, 0.3f), Quaternion.identity, AbyssKit.ShellDark, false, "WallEdge");
                    FurWallPiece = p;
                    break;
                }
                default:
                {
                    string mat = p.kind == PieceKind.Check || p.kind == PieceKind.Start || p.kind == PieceKind.Top ? AbyssKit.Cream : AbyssKit.Slab;
                    Blk(p, r, new Vector3(0f, -T * 0.5f, zShift), new Vector3(W, T, len), Quaternion.identity, mat, true, "Slab");
                    break;
                }
            }

            // peças especiais por cima da laje
            switch (p.kind)
            {
                case PieceKind.Vault:
                    Blk(p, r, new Vector3(0f, 0.5f, zShift), new Vector3(W, 1f, 0.6f), Quaternion.identity, AbyssKit.Marble, true, "VaultWall");
                    Deco(p, r, AbyssKit.Spike, new Vector3(-W * 0.5f + 0.3f, 1f, zShift), Quaternion.identity, new Vector3(0.6f, 1.4f, 0.6f), AbyssKit.InkBlack, "VaultSpike");
                    Deco(p, r, AbyssKit.Spike, new Vector3(W * 0.5f - 0.3f, 1f, zShift), Quaternion.identity, new Vector3(0.6f, 1.4f, 0.6f), AbyssKit.InkBlack, "VaultSpike");
                    break;
                case PieceKind.Slide:
                {
                    float zArch = -hz + zShift + len * 0.35f;
                    // parede sólida de 1,3 m até 4,5 m: só passa deslizando
                    Blk(p, r, new Vector3(0f, 2.9f, zArch), new Vector3(W + 1.6f, 3.2f, 1.2f), Quaternion.identity, AbyssKit.Shell, true, "SlideArch");
                    Blk(p, r, new Vector3(0f, 1.55f, zArch), new Vector3(W - 0.4f, 0.4f, 1.4f), Quaternion.identity, AbyssKit.ShellDark, false, "ArchBand");   // faixa preta: lê como arco (sem colisor)
                    for (int s = -1; s <= 1; s += 2)
                        Blk(p, r, new Vector3(s * (W * 0.5f + 0.5f), 0.75f, zArch), new Vector3(1f, 7.5f, 1.4f), Quaternion.identity, AbyssKit.Pillar, true, "ArchPier");
                    Deco(p, r, AbyssKit.Spike, new Vector3(0f, 4.5f, zArch), Quaternion.identity, new Vector3(1.4f, 3f, 1.4f), AbyssKit.InkBlack, "ArchSpire");
                    if (!nextContiguous)
                        Blk(p, r, new Vector3(0f, 0.25f, hz + zShift - 0.2f), new Vector3(W, 0.5f, 0.4f), Quaternion.identity, AbyssKit.Pillar, true, "Lip");
                    break;
                }
                case PieceKind.Start:
                    for (int s = -1; s <= 1; s += 2)
                        Blk(p, r, new Vector3(s * (W * 0.5f - 0.5f), 3f, hz + zShift - 0.6f), new Vector3(0.9f, 6f, 0.9f), Quaternion.identity, AbyssKit.Pillar, true, "GatePillar");
                    Blk(p, r, new Vector3(0f, 6.4f, hz + zShift - 0.6f), new Vector3(W, 0.8f, 1.1f), Quaternion.identity, AbyssKit.Shell, false, "GateLintel");
                    Deco(p, r, AbyssKit.Spike, new Vector3(0f, 6.8f, hz + zShift - 0.6f), Quaternion.identity, new Vector3(1.2f, 3.2f, 1.2f), AbyssKit.InkBlack, "GateSpire");
                    break;
            }

            if (p.kind == PieceKind.Start || p.kind == PieceKind.Check || p.kind == PieceKind.Top)
            {
                checkpoints.Add(p);
                // obelisco de tinta na borda de dentro com um anel que acende
                Vector3 ob = new Vector3(W * 0.5f - 0.7f, 0f, p.kind == PieceKind.Top ? -hz + 1.2f : 0f);   // no topo, longe da mão
                Deco(p, r, AbyssKit.Prism(4, 0.35f), ob, Quaternion.LookRotation(Vector3.up, Vector3.forward), new Vector3(1.1f, 1.1f, 4.2f), AbyssKit.InkBlack, "Obelisk");
                var ring = AbyssKit.GlowObject(r, "CheckRing", AbyssKit.Torus, ob + new Vector3(0f, 2.8f, 0f), Vector3.one * 1.6f, Color.black);
                p.blocks.Add(ring.transform);
                checkpointRings.Add(ring);
                Deco(p, r, AbyssKit.Ribbon, ob + new Vector3(0f, 4f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up), new Vector3(0.9f, 3.2f, 1f), AbyssKit.InkCloth, "Banner", false);
            }

            // pingentes de tinta embaixo das lajes (só enfeite: sem colisor, nada para pousar)
            if (p.kind != PieceKind.Corridor)
            {
                int n = 1 + rng.Next(2);
                for (int k = 0; k < n; k++)
                {
                    float z = Mathf.Lerp(-hz * 0.6f, hz * 0.6f, (float)rng.NextDouble());
                    float x = Mathf.Lerp(-W * 0.3f, W * 0.3f, (float)rng.NextDouble());
                    float bottom = (p.kind == PieceKind.Stairs || p.kind == PieceKind.FurWall || p.kind == PieceKind.Ramp ? p.y0 - p.y : 0f) - T;
                    Deco(p, r, AbyssKit.Spike, new Vector3(x, bottom + 0.05f, z + zShift), Quaternion.Euler(180f, (float)rng.NextDouble() * 90f, 0f),
                         new Vector3(1.8f, 5f + (float)rng.NextDouble() * 9f, 1.8f), rng.Next(3) == 0 ? AbyssKit.InkBlack : AbyssKit.InkWhite, "Stalactite");
                }
            }

            if (p.kind == PieceKind.Corridor) BuildCorridor(p, len, zShift);
        }

        void BuildCorridor(Piece p, float len, float zShift)
        {
            var rig = new CorridorRig { piece = p, halfLength = len * 0.5f - 0.3f };
            float wIn = CorridorInnerWidth, hIn = CorridorInnerHeight;
            float wallX = wIn * 0.5f + 0.2f;
            float roofTop = hIn + CorridorRoof;
            var pivot = new GameObject("CorridorPivot").transform;
            pivot.SetParent(p.root, false);
            pivot.localPosition = new Vector3(0f, CorridorFloor + roofTop, zShift);
            pivot.localRotation = Quaternion.identity;
            var body = new GameObject("CorridorBody").transform;
            body.SetParent(pivot, false);
            body.localPosition = new Vector3(0f, -roofTop, 0f);
            rig.pivot = pivot;
            rig.body = body;
            MovingSurface.Setup(pivot.gameObject, null, false, true);

            Transform C(Vector3 pos, Vector3 size, string mat, bool col, string name, Transform parent = null)
            {
                var t = AbyssKit.Block(parent ?? body, pos, size, Quaternion.identity, mat, col, true, name);
                rig.blocks.Add(t);
                p.blocks.Add(t);
                if (col)
                {
                    var cc = t.GetComponent<Collider>();
                    rig.colliders.Add(cc);
                    p.colliders.Add(cc);
                    colliderPiece[cc] = p;
                }
                return t;
            }

            float L = len - 0.2f;
            C(new Vector3(0f, -CorridorFloor * 0.5f, 0f), new Vector3(wIn + 0.8f, CorridorFloor, L), AbyssKit.Cream, true, "CorridorFloor");
            C(new Vector3(0f, hIn + CorridorRoof * 0.5f, 0f), new Vector3(wIn + 0.8f, CorridorRoof, L), AbyssKit.Shell, true, "CorridorRoof");
            // telhado gótico: cumeeira, pináculos nas pontas e o encaixe onde a mão agarra
            C(new Vector3(0f, roofTop + 0.35f, 0f), new Vector3(2.4f, 0.7f, L - 1f), AbyssKit.Marble, false, "Ridge");
            foreach (float zz in new[] { -L * 0.5f + 0.5f, L * 0.5f - 0.5f })
                for (int s = -1; s <= 1; s += 2)
                {
                    var sp = AbyssKit.Part(body, AbyssKit.Spike, new Vector3(s * (wallX), roofTop, zz), Quaternion.identity, new Vector3(0.8f, 2.6f, 0.8f), AbyssKit.InkBlack, true, "CorridorPinnacle");
                    rig.blocks.Add(sp);
                    p.blocks.Add(sp);
                }
            C(new Vector3(0f, roofTop + 0.9f, 0f), new Vector3(1.4f, 0.5f, 3.2f), AbyssKit.ShellDark, false, "GripSocket");
            var hook = AbyssKit.Part(body, AbyssKit.Torus, new Vector3(0f, roofTop + 1.4f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one * 2.2f, AbyssKit.InkBlack, true, "GripRing");
            rig.blocks.Add(hook);
            p.blocks.Add(hook);

            // paredes: pilares, faixas e arcos cheios de grades verticais (onde o jogador se segura)
            int bays = 4;
            float bay = L / bays;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * wallX;
                var wall = new GameObject("WallCollider").AddComponent<BoxCollider>();
                wall.transform.SetParent(body, false);
                wall.transform.localPosition = new Vector3(x, hIn * 0.5f, 0f);
                wall.size = new Vector3(0.4f, hIn, L);
                rig.colliders.Add(wall);
                p.colliders.Add(wall);
                colliderPiece[wall] = p;
                C(new Vector3(x, 0.3f, 0f), new Vector3(0.4f, 0.6f, L), AbyssKit.Cream, false, "Sill");
                C(new Vector3(x, hIn - 0.35f, 0f), new Vector3(0.4f, 0.7f, L), AbyssKit.Cream, false, "Lintel");
                for (int k = 0; k <= bays; k++)
                    C(new Vector3(x, hIn * 0.5f, -L * 0.5f + k * bay), new Vector3(0.5f, hIn, 0.8f), AbyssKit.Pillar, false, "CorridorPillar");
                for (int k = 0; k < bays; k++)
                {
                    float z0 = -L * 0.5f + k * bay + 0.4f, z1 = z0 + bay - 0.8f;
                    int nb = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / 0.6f));
                    for (int j = 1; j < nb; j++)
                        C(new Vector3(x, 0.6f + (hIn - 1.3f) * 0.5f, Mathf.Lerp(z0, z1, j / (float)nb)), new Vector3(0.12f, hIn - 1.3f, 0.12f), AbyssKit.ShellDark, false, "Bar");
                    // arco ogival em cima do vão
                    var ogive = AbyssKit.Part(body, AbyssKit.Spike, new Vector3(x, hIn - 0.7f, (z0 + z1) * 0.5f), Quaternion.Euler(180f, 0f, 0f), new Vector3(0.3f, 0.6f, z1 - z0), AbyssKit.InkBlack, false, "ArchTip");
                    rig.blocks.Add(ogive);
                    p.blocks.Add(ogive);
                }
            }

            // portões levadiços nas duas pontas (abertos: erguidos acima do teto)
            rig.gateIn = BuildGate(rig, p, body, -L * 0.5f + 0.25f);
            rig.gateOut = BuildGate(rig, p, body, L * 0.5f - 0.25f);
            rig.restPosition = pivot.position;
            rig.restRotation = pivot.rotation;
            Corridor = rig;
        }

        Transform BuildGate(CorridorRig rig, Piece p, Transform body, float z)
        {
            float wIn = CorridorInnerWidth, hIn = CorridorInnerHeight;
            var g = new GameObject("Portcullis").transform;
            g.SetParent(body, false);
            g.localPosition = new Vector3(0f, CorridorRig.GateRaise, z);
            int n = 8;
            for (int k = 0; k < n; k++)
            {
                float x = Mathf.Lerp(-wIn * 0.5f + 0.3f, wIn * 0.5f - 0.3f, k / (float)(n - 1));
                var bar = AbyssKit.Block(g, new Vector3(x, hIn * 0.5f, 0f), new Vector3(0.14f, hIn, 0.14f), Quaternion.identity, AbyssKit.ShellDark, false, true, "GateBar");
                rig.blocks.Add(bar);
                p.blocks.Add(bar);
                var tip = AbyssKit.Part(g, AbyssKit.Spike, new Vector3(x, 0f, 0f), Quaternion.Euler(180f, 0f, 0f), new Vector3(0.28f, 0.5f, 0.28f), AbyssKit.InkBlack, false, "GateTip");
                rig.blocks.Add(tip);
                p.blocks.Add(tip);
            }
            for (int k = 0; k < 3; k++)
            {
                var cross = AbyssKit.Block(g, new Vector3(0f, 0.8f + k * 1.3f, 0f), new Vector3(wIn, 0.14f, 0.16f), Quaternion.identity, AbyssKit.ShellDark, false, true, "GateCross");
                rig.blocks.Add(cross);
                p.blocks.Add(cross);
            }
            var col = g.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, hIn * 0.5f, 0f);
            col.size = new Vector3(wIn, hIn, 0.3f);
            rig.colliders.Add(col);
            p.colliders.Add(col);
            colliderPiece[col] = p;
            return g;
        }

        /// <summary>Fecha/abre os portões do corredor (animado em 'seconds'). instant: já no lugar.</summary>
        public void SetGates(bool closed, bool instant = false, float seconds = 0.45f)
        {
            if (Corridor == null) return;
            Corridor.gatesClosed = closed;
            gateSeconds = Mathf.Max(0.05f, seconds);
            if (instant)
            {
                Corridor.gate = closed ? 1f : 0f;
                ApplyGates();
            }
        }

        void ApplyGates()
        {
            var rig = Corridor;
            float y = Mathf.Lerp(CorridorRig.GateRaise, 0f, AbyssKit.EaseInOut(rig.gate));
            var a = rig.gateIn.localPosition;
            rig.gateIn.localPosition = new Vector3(a.x, y, a.z);
            var b = rig.gateOut.localPosition;
            rig.gateOut.localPosition = new Vector3(b.x, y, b.z);
        }

        // ---------------- cenário distante ----------------
        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        void BuildFarScenery(System.Random r)
        {
            var list = new List<Matrix4x4>(1500);
            const float period = 420f;
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                    for (int k = -2; k <= 2; k++)
                    {
                        if (i == 0 && j == 0 && k == 0) continue;
                        if (Mathf.Abs(i) + Mathf.Abs(k) == 0 && Mathf.Abs(j) == 1) continue;   // nada logo em cima/embaixo
                        if (r.NextDouble() < 0.2) continue;
                        Vector3 c = new Vector3(i * period, j * period * 0.75f, k * period)
                                  + new Vector3(Range(r, -60f, 60f), Range(r, -40f, 40f), Range(r, -60f, 60f));
                        // Up is Down: em cima, as megaestruturas estão de cabeça para baixo
                        Quaternion q = Quaternion.Euler(j > 0 ? 180f : 0f, 90f * r.Next(4), 0f);
                        AddMegastructure(list, c, q, Range(r, 80f, 160f), r.Next(6), r);
                    }
            farBase = list.ToArray();
            farMatrices = list.ToArray();
            farSuck = new Vector4[farBase.Length];
            farParams = new RenderParams(AbyssKit.Mat(AbyssKit.Far))
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 6000f),
                layer = gameObject.layer,
            };
        }

        static void AddMegastructure(List<Matrix4x4> list, Vector3 c, Quaternion q, float s, int variant, System.Random r)
        {
            void Box(Vector3 local, Vector3 size) => list.Add(Matrix4x4.TRS(c + q * local, q, size));
            float t = s * 0.1f;
            switch (variant)
            {
                case 0: // pórtico quadrado com um cubo no meio
                    Box(new Vector3(0f, s * 0.5f, 0f), new Vector3(s, t, t));
                    Box(new Vector3(0f, -s * 0.5f, 0f), new Vector3(s, t, t));
                    Box(new Vector3(s * 0.5f, 0f, 0f), new Vector3(t, s + t, t));
                    Box(new Vector3(-s * 0.5f, 0f, 0f), new Vector3(t, s + t, t));
                    Box(Vector3.zero, Vector3.one * s * 0.25f);
                    Box(new Vector3(0f, 0f, s * 0.3f), new Vector3(t, t, s * 0.6f));
                    break;
                case 1: // torre em degraus
                {
                    float y = -s * 0.5f, w = s * 0.45f;
                    int n = 3 + r.Next(3);
                    for (int i = 0; i < n; i++)
                    {
                        float h = s / n;
                        Box(new Vector3(0f, y + h * 0.5f, 0f), new Vector3(w, h, w));
                        y += h;
                        w *= 0.78f;
                    }
                    Box(new Vector3(0f, y + t * 0.5f, 0f), new Vector3(s * 0.4f, t, s * 0.4f));
                    break;
                }
                case 2: // escadaria flutuante
                {
                    int n = 7;
                    for (int i = 0; i < n; i++)
                        Box(new Vector3(0f, -s * 0.4f + i * s * 0.11f, -s * 0.4f + i * s * 0.12f), new Vector3(s * 0.5f, s * 0.11f, s * 0.12f));
                    Box(new Vector3(0f, s * 0.42f, s * 0.48f), new Vector3(s * 0.6f, t, s * 0.3f));
                    break;
                }
                case 3: // escadaria recursiva (Manifold Garden): lances que viram em volta de um poço, cada vez menores
                {
                    float y = -s * 0.5f, w = s * 0.18f;
                    Vector3 dir = Vector3.forward, side = Vector3.right;
                    Vector3 p = new Vector3(-s * 0.3f, y, -s * 0.3f);
                    for (int flight = 0; flight < 8; flight++)
                    {
                        int steps = 5;
                        float run = s * 0.6f * Mathf.Pow(0.86f, flight);
                        float rise = run * 0.45f;
                        for (int i = 0; i < steps; i++)
                        {
                            Vector3 sp = p + dir * (run * (i + 0.5f) / steps) + Vector3.up * (rise * (i + 0.5f) / steps);
                            list.Add(Matrix4x4.TRS(c + q * sp, q * Quaternion.LookRotation(dir), new Vector3(w, rise / steps * 1.6f, run / steps)));
                        }
                        p += dir * run + Vector3.up * rise;
                        list.Add(Matrix4x4.TRS(c + q * p, q, new Vector3(w * 1.6f, t * 0.5f, w * 1.6f)));   // patamar
                        var nd = side;
                        side = -dir;
                        dir = nd;
                    }
                    Box(new Vector3(0f, 0f, 0f), new Vector3(t * 0.6f, s * 1.3f, t * 0.6f));   // eixo do poço
                    break;
                }
                case 4: // torre gótica: corpo, contrafortes e flecha em degraus
                {
                    Box(new Vector3(0f, 0f, 0f), new Vector3(s * 0.3f, s, s * 0.3f));
                    for (int k = 0; k < 4; k++)
                    {
                        var qq = Quaternion.Euler(0f, k * 90f, 0f);
                        Vector3 size = k % 2 == 0 ? new Vector3(t * 0.7f, s * 0.6f, t * 1.4f) : new Vector3(t * 1.4f, s * 0.6f, t * 0.7f);
                        Box(qq * new Vector3(0f, -s * 0.2f, s * 0.22f), size);
                    }
                    float w = s * 0.22f, y = s * 0.5f;
                    for (int k = 0; k < 5; k++)
                    {
                        Box(new Vector3(0f, y + s * 0.05f, 0f), new Vector3(w, s * 0.1f, w));
                        y += s * 0.1f;
                        w *= 0.7f;
                    }
                    break;
                }
                default: // cruz de três vigas
                    Box(Vector3.zero, new Vector3(s, t * 1.2f, t * 1.2f));
                    Box(Vector3.zero, new Vector3(t * 1.2f, s, t * 1.2f));
                    Box(Vector3.zero, new Vector3(t * 1.2f, t * 1.2f, s));
                    Box(new Vector3(s * 0.5f, 0f, 0f), Vector3.one * t * 2.4f);
                    Box(new Vector3(0f, s * 0.5f, 0f), Vector3.one * t * 2.4f);
                    break;
            }
        }

        void BuildSpirals(System.Random r)
        {
            int total = 0;
            for (int i = 0; i < 7; i++)
            {
                bool near = i < 3;
                float ang = Range(r, 0f, 360f) * Mathf.Deg2Rad;
                var s = new Spiral
                {
                    center = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (near ? Range(r, 110f, 150f) : Range(r, 190f, 340f)) + Vector3.up * Range(r, -50f, 90f),
                    rot = Quaternion.Euler(Range(r, -35f, 35f), Range(r, 0f, 360f), Range(r, -35f, 35f)),
                    radius = near ? Range(r, 7f, 12f) : Range(r, 12f, 22f),
                    count = near ? 46 + r.Next(16) : 56 + r.Next(20),
                    size = near ? Range(r, 2.2f, 3.2f) : Range(r, 3.5f, 5.5f),
                    speed = Range(r, 4f, 9f) * (r.Next(2) == 0 ? -1f : 1f),
                    phase = Range(r, 0f, 360f),
                    step = Range(r, 14f, 22f),
                };
                s.rise = s.size * Range(r, 0.55f, 0.85f);
                spirals.Add(s);
                total += s.count;
            }
            whiteMatrices = new Matrix4x4[total];
            inkMatrices = new Matrix4x4[total];
            whiteParams = new RenderParams(AbyssKit.Mat(AbyssKit.White))
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 3000f),
                layer = gameObject.layer,
            };
            inkParams = whiteParams;
            inkParams.material = AbyssKit.Mat(AbyssKit.ShellDark);
        }

        // =====================================================================
        // Quadro
        // =====================================================================

        void Update()
        {
            if (!built) return;
            if (Corridor != null)
            {
                float target = Corridor.gatesClosed ? 1f : 0f;
                if (!Mathf.Approximately(Corridor.gate, target))
                {
                    Corridor.gate = Mathf.MoveTowards(Corridor.gate, target, Time.deltaTime / gateSeconds);
                    ApplyGates();
                }
            }
            if (sucking) UpdateSuction();
        }

        void LateUpdate()
        {
            if (!built) return;
            DrawInstanced();
        }

        // =====================================================================
        // Fim: sucção para o buraco negro
        // =====================================================================

        /// <summary>Tudo (lajes, corredor, cenário, espirais) perde a gravidade e é sugado em espiral para 'hole'.</summary>
        public void BeginSuction(Vector3 hole)
        {
            if (sucking) return;
            sucking = true;
            holePos = hole;
            suckStart = Time.time;
            var seen = new HashSet<Transform>();
            foreach (var p in pieces)
            {
                foreach (var c in p.colliders) if (c != null) c.enabled = false;
                foreach (var b in p.blocks) if (b != null && seen.Add(b)) AddSuck(b, 0f);
            }
            for (int i = 0; i < farBase.Length; i++)
            {
                float d = Vector3.Distance(farBase[i].GetColumn(3), hole);
                farSuck[i] = new Vector4(Mathf.Clamp(d / 260f, 0.5f, 5.5f) + Random.Range(0f, 0.8f), Random.Range(-1f, 1f), 0f, 0f);
            }
            if (motes != null)
            {
                var em = motes.emission;
                em.rateOverTime = 0f;
            }
        }

        /// <summary>Junta mais peças à sucção (as do corpo do Colosso), com atraso extra.</summary>
        public void AddSuction(IEnumerable<Transform> items, float extraDelay)
        {
            if (!sucking) return;
            foreach (var t in items) if (t != null) AddSuck(t, extraDelay);
        }

        void AddSuck(Transform b, float extraDelay)
        {
            if (!b.gameObject.activeInHierarchy) return;
            float d = Vector3.Distance(b.position, holePos);
            suck.Add(new SuckEntry
            {
                t = b,
                start = b.position,
                startRot = b.rotation,
                startScale = b.lossyScale,
                spin = Random.onUnitSphere * Random.Range(90f, 400f),
                delay = extraDelay + Mathf.Clamp(d / 45f, 0f, 3.2f) + Random.Range(0f, 0.6f),
            });
            b.SetParent(transform, true);
        }

        /// <summary>Posição na espiral: gira em volta do buraco (eixo Y) e encolhe o raio; k = 0..1.</summary>
        public static Vector3 SpiralPath(Vector3 start, Vector3 hole, float k, float turns)
        {
            Vector3 rel = start - hole;
            float e = k * k;
            Quaternion q = Quaternion.AngleAxis(e * turns * 360f, Vector3.up);
            return hole + q * rel * Mathf.Pow(1f - k, 1.6f);
        }

        void UpdateSuction()
        {
            float now = Time.time - suckStart;
            for (int i = suck.Count - 1; i >= 0; i--)
            {
                var s = suck[i];
                if (s.t == null) { suck.RemoveAt(i); continue; }
                float k = Mathf.Clamp01((now - s.delay) / SuckDuration);
                if (k <= 0f) continue;
                if (k >= 1f)
                {
                    s.t.gameObject.SetActive(false);
                    suck.RemoveAt(i);
                    continue;
                }
                s.t.position = SpiralPath(s.start, holePos, k, 1.4f);
                s.t.rotation = Quaternion.Euler(s.spin * (k * k * 1.5f)) * s.startRot;
                float sc = 1f - Mathf.Pow(k, 3f);
                Vector3 parent = s.t.parent != null ? s.t.parent.lossyScale : Vector3.one;
                s.t.localScale = new Vector3(s.startScale.x / parent.x, s.startScale.y / parent.y, s.startScale.z / parent.z) * Mathf.Max(0.001f, sc);
            }
        }

        // =====================================================================
        // Desenho instanciado
        // =====================================================================

        void DrawInstanced()
        {
            var cube = AbyssKit.Cube;
            float now = sucking ? Time.time - suckStart : 0f;
            if (farMatrices != null && farMatrices.Length > 0)
            {
                if (sucking)
                {
                    for (int i = 0; i < farBase.Length; i++)
                    {
                        float k = Mathf.Clamp01((now - farSuck[i].x) / (SuckDuration * 1.6f));
                        Matrix4x4 m = farBase[i];
                        Vector3 pos = m.GetColumn(3);
                        Vector3 scale = new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude);
                        Quaternion rot = m.rotation * Quaternion.Euler(0f, 0f, k * k * 200f * farSuck[i].y);
                        farMatrices[i] = Matrix4x4.TRS(SpiralPath(pos, holePos, k, 0.9f), rot, scale * Mathf.Max(0.001f, 1f - k * k * k));
                    }
                }
                for (int start = 0; start < farMatrices.Length; start += 1023)
                    Graphics.RenderMeshInstanced(farParams, cube, 0, farMatrices, Mathf.Min(1023, farMatrices.Length - start), start);
            }

            // espirais: blocos girando em hélice, alternando branco e tinta
            whiteCount = inkCount = 0;
            float t = Time.time;
            for (int si = 0; si < spirals.Count; si++)
            {
                var s = spirals[si];
                for (int i = 0; i < s.count; i++)
                {
                    float ang = s.phase + i * s.step + t * s.speed;
                    float h = (i - s.count * 0.5f) * s.rise;
                    Vector3 local = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * s.radius, h, Mathf.Sin(ang * Mathf.Deg2Rad) * s.radius);
                    Vector3 pos = s.center + s.rot * local;
                    Quaternion rot = s.rot * Quaternion.Euler(i * 7f, -ang, i * 3f);
                    Vector3 size = new Vector3(s.size, s.size * (i % 3 == 0 ? 0.6f : 1f), s.size * (i % 4 == 0 ? 1.8f : 1f));
                    if (sucking)
                    {
                        float k = Mathf.Clamp01((now - 0.3f - Vector3.Distance(pos, holePos) / 120f) / SuckDuration);
                        pos = SpiralPath(pos, holePos, k, 1.2f);
                        size *= Mathf.Max(0.001f, 1f - k * k * k);
                    }
                    var m = Matrix4x4.TRS(pos, rot, size);
                    if (((i / 3) + si) % 2 == 0) whiteMatrices[whiteCount++] = m;
                    else inkMatrices[inkCount++] = m;
                }
            }
            for (int start = 0; start < whiteCount; start += 1023)
                Graphics.RenderMeshInstanced(whiteParams, cube, 0, whiteMatrices, Mathf.Min(1023, whiteCount - start), start);
            for (int start = 0; start < inkCount; start += 1023)
                Graphics.RenderMeshInstanced(inkParams, cube, 0, inkMatrices, Mathf.Min(1023, inkCount - start), start);
        }
    }
}
