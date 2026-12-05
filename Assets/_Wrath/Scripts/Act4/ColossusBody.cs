using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act4
{
    /// <summary>
    /// O corpo do Serafim Colosso em tinta e papel: uma catedral viva, monumental, parada no centro do abismo.
    /// - Embaixo, uma catedral gótica INVERTIDA pendurada no vazio: nave octogonal, agulhas e pináculos apontando para
    ///   o fundo, vitrais negros e mantos de tinta rasgados ondulando.
    /// - Cintura e juntas de anéis concêntricos flutuantes (giram devagar).
    /// - Tronco: armadura de mármore branco partido sobre um núcleo de tinta, rosácea no peito, torres, arcobotantes
    ///   nas costas e nervuras arquitetônicas expostas nos flancos.
    /// - Cabeça: máscara de estátua (não um bloco), capuz de tinta, coroa de monólitos negros irregulares e pontiagudos,
    ///   auréola dupla de linhas negras finas girando devagar atrás.
    /// - 6 asas (3 pares): lâminas brancas afiadas sobrepostas + penas de tinta líquida que ondulam (shader).
    /// - Braços com IK de dois ossos (o controlador dá pulso, rotação da mão e polo do cotovelo). Mão colossal com
    ///   dedos longos, afiados e articulados (garras de tinta) que fecham em volta de estruturas.
    /// - Braço DIREITO: placas brancas lisas (não agarráveis) e, no dorso do antebraço, um caminho contínuo de pelo de
    ///   tinta arrepiada (ShellFur, conchas e aletas) = a única parte escalável (ClimbableSurface com faixa).
    /// - Pó de giz e gotas de tinta caindo sem parar.
    ///
    /// Espaço da raiz (pelve): frente +Z, direita +X; lado 0 = esquerdo (x −), 1 = direito (x +).
    /// A pose (respiração, tremor, debater, olhar, asas, braços, dedos) é aplicada por Animate, chamado pelo
    /// ColossusBossController depois de escrever os alvos.
    /// </summary>
    public class ColossusBody : MonoBehaviour
    {
        public const float UpperArmLength = 20f;
        public const float ForearmLength = 20f;
        /// <summary>Raio do colisor do antebraço direito (a superfície do pelo).</summary>
        public const float ForearmRadius = 2.55f;
        public static readonly Vector3 ChestRoot = new Vector3(0f, 6f, 0f);
        public static readonly Vector3 HeadRoot = new Vector3(0f, 35f, 0f);
        /// <summary>Ombro direito no espaço da raiz (o esquerdo tem x negativo).</summary>
        public static readonly Vector3 ShoulderRoot = new Vector3(13f, 31f, 0f);
        /// <summary>Testa (onde a espada entra), no espaço da raiz em repouso.</summary>
        public static readonly Vector3 ForeheadRoot = new Vector3(0f, 45.6f, 4.3f);
        /// <summary>Centro da palma no espaço da mão (+Z dedos, +Y dorso).</summary>
        public static readonly Vector3 PalmLocal = new Vector3(0f, -0.9f, 3f);
        public const float HandHalfThickness = 0.9f;
        const float MaskScale = 10f;
        static readonly Vector3 MaskCenterHead = new Vector3(0f, 7f, 1.9f);

        struct WingDef
        {
            public Vector3 root;
            public float elev, yaw, length;
            public int blades, feathers;
        }

        // asas: raiz (lado direito; o esquerdo espelha x), elevação e desvio (graus a partir de −Z para fora)
        static readonly WingDef[] WingDefs =
        {
            new WingDef { root = new Vector3(5f, 28f, -6f), elev = 58f, yaw = 40f, length = 34f, blades = 8, feathers = 10 },
            new WingDef { root = new Vector3(5f, 23f, -6.5f), elev = 22f, yaw = 56f, length = 28f, blades = 7, feathers = 9 },
            new WingDef { root = new Vector3(4.5f, 18f, -6f), elev = -2f, yaw = 40f, length = 23f, blades = 6, feathers = 7 },
        };

        public struct ArmGoal
        {
            public Vector3 wrist;
            public Quaternion hand;
            public Vector3 pole;
            /// <summary>0 = dedos esticados, 1 = punho fechado.</summary>
            public float curl;
        }

        // ---------------- ossos ----------------
        public Transform Pelvis { get; private set; }
        public Transform Chest { get; private set; }
        public Transform Head { get; private set; }
        public MovingSurface RootSurface { get; private set; }
        readonly Transform[] upper = new Transform[2], fore = new Transform[2], hand = new Transform[2];
        readonly Transform[,] phalanx = new Transform[2, 15];        // 5 dedos × 3 falanges (polegar: 2)
        readonly Quaternion[,] phalanxRest = new Quaternion[2, 15];
        readonly Transform[,] wingIn = new Transform[3, 2], wingOut = new Transform[3, 2];
        readonly Quaternion[,] wingOpen = new Quaternion[3, 2], wingFold = new Quaternion[3, 2];
        readonly Vector3[] lastForeUp = { Vector3.up, Vector3.up };

        public Transform UpperArm(int side) => upper[Mathf.Clamp(side, 0, 1)];
        public Transform Forearm(int side) => fore[Mathf.Clamp(side, 0, 1)];
        public Transform Hand(int side) => hand[Mathf.Clamp(side, 0, 1)];

        // ---------------- pontos e superfícies ----------------
        /// <summary>Ponto na testa (forward = para fora da testa). Filho da cabeça.</summary>
        public Transform Forehead { get; private set; }
        /// <summary>Entre os olhos (foco da câmera).</summary>
        public Transform EyePoint { get; private set; }
        /// <summary>Centro do peito (o buraco negro nasce aqui).</summary>
        public Transform CorePoint { get; private set; }
        public CapsuleCollider FurCollider { get; private set; }
        public ClimbableSurface FurSurface { get; private set; }
        public ShellFur Fur { get; private set; }
        readonly List<Collider> armColliders = new List<Collider>();

        readonly List<Transform> parts = new List<Transform>(600);
        readonly List<Renderer> headRenderers = new List<Renderer>(64);
        readonly List<ParticleSystem> dust = new List<ParticleSystem>();
        readonly MeshRenderer[] eyes = new MeshRenderer[2];
        struct Spinner { public Transform t; public Quaternion rest; public Vector3 axis; public float speed; }
        readonly List<Spinner> spinners = new List<Spinner>();
        public IReadOnlyList<Transform> Parts => parts;

        // ---------------- controle da pose ----------------
        public readonly ArmGoal[] Goal = new ArmGoal[2];
        /// <summary>0 = adormecido (cabeça baixa, asas fechadas, olhos apagados) … 1 = desperto.</summary>
        public float Awake { get; set; }
        /// <summary>0..1: tremor violento do corpo inteiro.</summary>
        public float Shake { get; set; }
        /// <summary>0..1: a cabeça se debate (a espada cravada).</summary>
        public float Thrash { get; set; }
        /// <summary>0..1: o tronco inclina para a frente (olhando o braço erguido).</summary>
        public float Lean { get; set; }
        public Vector3? LookTarget { get; set; }
        /// <summary>Peso do olhar (0 = cabeça reta).</summary>
        public float HeadLook { get; set; } = 1f;
        public float EyeGlow { get; set; } = 1f;
        /// <summary>Amplitude do ondular das asas.</summary>
        public float WingFlap { get; set; } = 1f;

        float time, awakeSmooth;
        Quaternion headLocal = Quaternion.identity;
        bool built;
        System.Random rng;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        MaterialPropertyBlock mpb;
        float flash;

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Sgn(int side) => side == 0 ? -1f : 1f;

        // =====================================================================
        // Montagem
        // =====================================================================

        /// <summary>Cria ossos e peças (na pose de repouso). A raiz já deve estar no lugar (pelve).</summary>
        public void Build(int seed)
        {
            if (built) return;
            built = true;
            rng = new System.Random(seed);
            mpb = new MaterialPropertyBlock();
            RootSurface = MovingSurface.Setup(gameObject, null, true);
            RootSurface.airborneFollow = 0f;

            Pelvis = NewBone("Pelvis", transform, Vector3.zero);
            Chest = NewBone("Chest", Pelvis, ChestRoot);
            Head = NewBone("Head", Chest, HeadRoot - ChestRoot);

            BuildRobe();
            BuildWaist();
            BuildTorso();
            BuildHead();
            for (int s = 0; s < 2; s++) BuildArm(s);
            for (int p = 0; p < 3; p++)
                for (int s = 0; s < 2; s++) BuildWing(p, s);
            BuildMantles();
            BuildDust();

            for (int s = 0; s < 2; s++) Goal[s] = RestGoal(s);
            SetArmColliders(false);
            Animate(0f);
        }

        static Transform NewBone(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        /// <summary>Peça qualquer (malha + material) no espaço local do osso.</summary>
        Transform P(Transform bone, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, string mat, string name = "Part", bool shadows = true)
        {
            var t = AbyssKit.Part(bone, mesh, pos, rot, scale, mat, shadows, name);
            parts.Add(t);
            return t;
        }

        /// <summary>Bloco (cubo do WRATH/AbyssBlock) no espaço local do osso, sem colisor.</summary>
        Transform B(Transform bone, Vector3 pos, Vector3 size, Quaternion rot, string mat, string name = "Block")
        {
            var t = AbyssKit.Block(bone, pos, size, rot, mat, false, true, name);
            parts.Add(t);
            return t;
        }

        /// <summary>Prisma de 'a' até 'b' (local do osso).</summary>
        Transform L(Transform bone, Vector3 a, Vector3 b, float r0, float r1, int sides, string mat, Vector3? up = null, string name = "Limb")
        {
            var t = AbyssKit.Limb(bone, a, b, r0, r1, sides, mat, up, name);
            parts.Add(t);
            return t;
        }

        /// <summary>Anel flutuante (eixo 'axis' local), girando devagar.</summary>
        Transform Ring(Transform bone, Vector3 pos, Vector3 axis, float diameter, float speed, string mat = AbyssKit.InkWhite, bool thin = false)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            var t = P(bone, thin ? AbyssKit.ThinTorus : AbyssKit.Torus, pos, rot, Vector3.one * diameter, mat, "Ring", !thin);
            spinners.Add(new Spinner { t = t, rest = rot, axis = Vector3.up, speed = speed });
            return t;
        }

        /// <summary>Espinho/agulha de 'basePos' na direção 'dir' (local do osso).</summary>
        Transform Spire(Transform bone, Vector3 basePos, Vector3 dir, float length, float baseRadius, string mat, string name = "Spire")
        {
            var rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            return P(bone, AbyssKit.Spike, basePos, rot, new Vector3(baseRadius * 2f, length, baseRadius * 2f), mat, name);
        }

        // ---------------- catedral invertida (pelve) ----------------
        void BuildRobe()
        {
            // nave octogonal afunilando para baixo (y +2 → −58)
            var down = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            P(Pelvis, AbyssKit.Prism(8, 0.42f), new Vector3(0f, 2f, 0f), down, new Vector3(22f, 22f, 60f), AbyssKit.InkWhite, "Nave");   // faces em yaw k×45°
            // agulha central (tinta) até o fundo do abismo
            Spire(Pelvis, new Vector3(0f, -57f, 0f), Vector3.down, 54f, 4.4f, AbyssKit.InkBlack, "NadirSpire");
            // vitrais negros (lancetas) em cada face da nave
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f;
                var q = Quaternion.Euler(0f, a, 0f);
                // a face se inclina para dentro ao descer (afunila): a lanceta acompanha
                float lean = Mathf.Atan2(11f * (1f - 0.42f), 60f) * Mathf.Rad2Deg;
                var rot = q * Quaternion.Euler(lean, 0f, 0f);
                for (int row = 0; row < 2; row++)
                {
                    float y = -10f - row * 20f;
                    float rFace = Mathf.Lerp(11f, 11f * 0.42f, (2f - y) / 60f) * 0.924f;
                    B(Pelvis, q * new Vector3(0f, 0f, rFace + 0.15f) + new Vector3(0f, y, 0f), new Vector3(1.8f - row * 0.5f, 13f - row * 4f, 0.6f), rot, AbyssKit.ShellDark, "Lancet");
                }
            }
            // agulhas e pináculos apontando para baixo em volta da nave
            for (int k = 0; k < 8; k++)
            {
                float a = (k * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float len = R(26f, 44f);
                Spire(Pelvis, radial * 9.6f + new Vector3(0f, -4f, 0f), Vector3.down + radial * 0.08f, len, R(2.4f, 3.1f), AbyssKit.InkWhite, "Spire");
                // anel de tinta em volta da agulha (gargalo)
                B(Pelvis, radial * 9.6f + new Vector3(0f, -5f, 0f), new Vector3(4.4f, 1.1f, 4.4f), Quaternion.LookRotation(radial), AbyssKit.Marble, "SpireCollar");
                Spire(Pelvis, radial * 11.4f + new Vector3(0f, 1f, 0f), Vector3.down + radial * 0.3f, R(10f, 15f), 1.2f, AbyssKit.InkWhite, "Pinnacle");
            }
        }

        // ---------------- cintura ----------------
        void BuildWaist()
        {
            for (int k = 0; k < 8; k++)
            {
                var q = Quaternion.Euler(0f, k * 45f, 0f);
                B(Pelvis, q * new Vector3(0f, 2.2f, 8.9f), new Vector3(7.6f, 4.4f, 2.2f), q * Quaternion.Euler(R(-4f, 4f), 0f, R(-3f, 3f)), AbyssKit.Marble, "Belt");
            }
            B(Pelvis, new Vector3(0f, 3f, 0f), new Vector3(15f, 6f, 15f), Quaternion.Euler(0f, 45f, 0f), AbyssKit.ShellDark, "WaistCore");
            Ring(Pelvis, new Vector3(0f, 2.5f, 0f), new Vector3(0.12f, 1f, 0.05f), 25f, 9f);
            Ring(Pelvis, new Vector3(0f, 2.5f, 0f), new Vector3(-0.2f, 1f, 0.15f), 28.5f, -6f, AbyssKit.InkBlack);
            Ring(Pelvis, new Vector3(0f, 2.5f, 0f), new Vector3(0.05f, 1f, -0.25f), 31f, 4f, AbyssKit.InkBlack, true);
        }

        // ---------------- tronco (catedral) ----------------
        void BuildTorso()
        {
            Transform c = Chest;   // y local 0..24 (raiz 6..30)
            CorePoint = NewBone("CorePoint", c, new Vector3(0f, 12f, 0f));
            B(c, new Vector3(0f, 12f, 0f), new Vector3(16f, 23f, 10.5f), Quaternion.identity, AbyssKit.ShellDark, "Core");

            // fachada: rosácea, arco ogival, torres, lancetas
            Vector3 rose = new Vector3(0f, 15.5f, 5.6f);
            var faceFwd = Quaternion.Euler(90f, 0f, 0f);                         // eixo do anel (Y) → +Z
            P(c, AbyssKit.Prism(24, 1f), rose + new Vector3(0f, 0f, -0.2f), Quaternion.identity, new Vector3(7.6f, 7.6f, 0.8f), AbyssKit.InkBlack, "RoseGlass");
            var rim = P(c, AbyssKit.Torus, rose + new Vector3(0f, 0f, 0.7f), faceFwd, Vector3.one * 8.6f, AbyssKit.InkWhite, "RoseRim");
            P(c, AbyssKit.Torus, rose + new Vector3(0f, 0f, 0.75f), faceFwd, Vector3.one * 3.2f, AbyssKit.InkWhite, "RoseHub");
            for (int k = 0; k < 12; k++)
            {
                var q = Quaternion.Euler(0f, 0f, k * 30f);
                B(c, rose + new Vector3(0f, 0f, 0.7f) + q * new Vector3(0f, 2.55f, 0f), new Vector3(0.32f, 2.2f, 0.45f), q, AbyssKit.Pillar, "RoseSpoke");
            }
            // marcas de pedra em volta da rosácea
            for (int k = 0; k < 16; k++)
            {
                var q = Quaternion.Euler(0f, 0f, k * 22.5f + 11.25f);
                B(c, rose + new Vector3(0f, 0f, 0.35f) + q * new Vector3(0f, 4.95f, 0f), new Vector3(1.8f, 1.2f, 1.2f), q, AbyssKit.Marble, "Voussoir");
            }
            // pináculo em ponta por cima da rosácea (o arco ogival da fachada)
            Spire(c, rose + new Vector3(0f, 5.4f, 0.3f), Vector3.up, 4.5f, 1.4f, AbyssKit.InkWhite, "Gable");
            // torres da fachada (peitorais) com pináculos
            for (int s = 0; s < 2; s++)
            {
                float x = Sgn(s);
                B(c, new Vector3(7.4f * x, 12.5f, 4.4f), new Vector3(4.2f, 17f, 3.4f), Quaternion.Euler(0f, -6f * x, 0f), AbyssKit.Shell, "Tower");
                B(c, new Vector3(7.4f * x, 21.6f, 4.4f), new Vector3(3.2f, 1.2f, 2.6f), Quaternion.Euler(0f, -6f * x, 0f), AbyssKit.Marble, "TowerCap");
                Spire(c, new Vector3(7.4f * x, 22.2f, 4.4f), Vector3.up, 6.5f, 1.3f, AbyssKit.InkWhite, "TowerSpire");
                for (int w = 0; w < 2; w++)
                    B(c, new Vector3(7.4f * x + (w == 0 ? -0.8f : 0.8f), 13.5f, 6.15f), new Vector3(0.7f, 6.5f, 0.3f), Quaternion.identity, AbyssKit.ShellDark, "TowerSlit");
            }
            // lancetas embaixo da rosácea + placas de mármore partido no ventre
            for (int k = -1; k <= 1; k++)
                B(c, new Vector3(k * 2.3f, 6.6f, 5.6f), new Vector3(1.1f, 5.6f, 0.5f), Quaternion.identity, AbyssKit.ShellDark, "Lancet");
            for (int row = 0; row < 3; row++)
                for (int s = 0; s < 2; s++)
                {
                    float x = Sgn(s);
                    B(c, new Vector3(3.3f * x, 2.2f + row * 2.9f, 5.35f), new Vector3(3.5f, 2.6f, 0.9f), Quaternion.Euler(R(-4f, 4f), -8f * x, R(-3f, 3f)), AbyssKit.Marble, "Plate");
                }

            // nervuras arquitetônicas expostas nos flancos (arcos em volta do núcleo)
            for (int s = 0; s < 2; s++)
            {
                float x = Sgn(s);
                for (int k = 0; k < 4; k++)
                {
                    float y = 7f + k * 4.2f;
                    Vector3 prev = Vector3.zero;
                    for (int j = 0; j <= 6; j++)
                    {
                        float phi = Mathf.Lerp(40f, 158f, j / 6f) * Mathf.Deg2Rad;   // a partir de +Z para fora
                        Vector3 p = new Vector3(x * 9.4f * Mathf.Sin(phi), y - 1.6f * Mathf.Sin(phi), 6.6f * Mathf.Cos(phi));
                        if (j > 0) L(c, prev, p, 0.62f, 0.56f, 6, AbyssKit.InkWhite, Vector3.up, "Rib");
                        prev = p;
                    }
                }
                // placas brancas lisas entre as nervuras
                for (int k = 0; k < 3; k++)
                    B(c, new Vector3(x * 8.1f, 9f + k * 4.2f, -1f), new Vector3(0.8f, 2.8f, 7f), Quaternion.Euler(0f, 0f, -4f * x), AbyssKit.Shell, "FlankPlate");
                // arcobotantes nas costas: das costas até pilares com pináculos
                for (int k = 0; k < 3; k++)
                {
                    float y = 6f + k * 6f;
                    Vector3 pier = new Vector3(x * 10.8f, y - 3.5f, -9.8f);
                    L(c, new Vector3(x * 5f, y + 2f, -5.2f), pier + new Vector3(0f, 1.8f, 0f), 0.55f, 0.45f, 4, AbyssKit.InkWhite, Vector3.up, "FlyingButtress");
                    B(c, pier, new Vector3(1.7f, 5f, 1.7f), Quaternion.identity, AbyssKit.Pillar, "Pier");
                    Spire(c, pier + new Vector3(0f, 2.5f, 0f), Vector3.up, 4.5f, 0.85f, AbyssKit.InkWhite, "PierSpire");
                }
            }
            // costas: espinha de placas e gola
            for (int k = 0; k < 6; k++)
                B(c, new Vector3(0f, 3f + k * 3.6f, -5.6f), new Vector3(3.4f - k * 0.2f, 2.6f, 1.4f), Quaternion.Euler(-8f, 0f, 0f), AbyssKit.Marble, "Dorsal");
            P(c, AbyssKit.Prism(8, 0.75f), new Vector3(0f, 23f, 0f), Quaternion.LookRotation(Vector3.up, Vector3.back), new Vector3(13f, 11f, 4.5f), AbyssKit.InkWhite, "Gorget");
            L(c, new Vector3(0f, 25f, -0.4f), new Vector3(0f, 31f, -0.2f), 3.1f, 2.7f, 8, AbyssKit.InkWhite, Vector3.forward, "Neck");
            Ring(c, new Vector3(0f, 28f, -0.3f), new Vector3(0.1f, 1f, 0.12f), 9.5f, 14f, AbyssKit.InkBlack);
            Ring(c, new Vector3(0f, 28.2f, -0.3f), new Vector3(-0.15f, 1f, -0.05f), 11.5f, -9f, AbyssKit.InkWhite, true);

            // ombros: ombreiras em camadas, pináculos e anéis
            for (int s = 0; s < 2; s++)
            {
                float x = Sgn(s);
                Vector3 sh = new Vector3(ShoulderRoot.x * x, ShoulderRoot.y, ShoulderRoot.z) - ChestRoot;
                for (int k = 0; k < 3; k++)
                    B(c, sh + new Vector3(0.6f * x * k, 3.6f - k * 1.5f, 0f), new Vector3(8.4f - k * 1.6f, 1.6f, 8.4f - k * 1.2f), Quaternion.Euler(0f, 0f, -14f * x - k * 8f * x), k == 1 ? AbyssKit.Marble : AbyssKit.Shell, "Pauldron");
                Spire(c, sh + new Vector3(0.8f * x, 4.6f, -1.6f), new Vector3(0.25f * x, 1f, -0.1f), 7f, 1.1f, AbyssKit.InkBlack, "ShoulderSpike");
                Spire(c, sh + new Vector3(-1.8f * x, 4.4f, 1.4f), new Vector3(0.1f * x, 1f, 0.2f), 4.5f, 0.8f, AbyssKit.InkBlack, "ShoulderSpike");
                B(c, sh + new Vector3(-3.2f * x, -1f, 0f), new Vector3(5f, 6f, 6.6f), Quaternion.identity, AbyssKit.ShellDark, "ShoulderCore");
            }
        }

        // ---------------- cabeça ----------------
        void BuildHead()
        {
            Transform h = Head;   // local = raiz − (0, 35, 0)
            int before = parts.Count;
            P(h, AbyssKit.Mask, MaskCenterHead, Quaternion.identity, Vector3.one * MaskScale, AbyssKit.InkWhite, "Mask");
            B(h, MaskCenterHead + new Vector3(0f, 0.3f, -3.3f), new Vector3(9.6f, 11.6f, 6.6f), Quaternion.identity, AbyssKit.ShellDark, "Hood");
            // capuz em lâminas de tinta em volta da máscara
            for (int k = 0; k < 9; k++)
            {
                float a = Mathf.Lerp(-115f, 115f, k / 8f) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                Vector3 basePos = MaskCenterHead + new Vector3(d.x * 4.7f, d.y * 5.6f, -1.2f);
                var rot = Quaternion.LookRotation((d + Vector3.back * 0.35f).normalized, Vector3.forward);
                P(h, AbyssKit.Blade, basePos, rot, Vector3.one * R(5f, 7f), AbyssKit.InkBlack, "Cowl");
            }
            // olhos: buraco de tinta + íris de luz branca
            for (int s = 0; s < 2; s++)
            {
                Vector3 eyeMask = s == 0 ? AbyssKit.MaskEyeL : AbyssKit.MaskEyeR;
                Vector3 e = MaskCenterHead + eyeMask * MaskScale;
                P(h, AbyssKit.Prism(16, 1f), e + new Vector3(0f, 0f, -0.25f), Quaternion.identity, new Vector3(1.9f, 1.2f, 0.4f), AbyssKit.InkBlack, "EyeHole");
                eyes[s] = AbyssKit.GlowObject(h, "Eye", AbyssKit.Prism(12, 1f), e + new Vector3(0f, 0f, 0.05f), new Vector3(0.75f, 0.75f, 0.22f), AbyssKit.WhiteGlow);
                parts.Add(eyes[s].transform);
            }
            EyePoint = NewBone("EyePoint", h, MaskCenterHead + new Vector3(0f, 1f, 2.6f));
            Forehead = NewBone("Forehead", h, ForeheadRoot - HeadRoot);
            Forehead.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.25f, 1f), Vector3.up);

            // coroa: monólitos negros irregulares e pontiagudos
            int n = 11;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)(n - 1);
                float a = Mathf.Lerp(-80f, 80f, t) * Mathf.Deg2Rad;
                float center = 1f - Mathf.Abs(t - 0.5f) * 2f;
                Vector3 basePos = new Vector3(Mathf.Sin(a) * 4.6f, 12.4f + center * 0.6f, Mathf.Cos(a) * 1.4f - 1.4f);
                Vector3 dir = new Vector3(Mathf.Sin(a) * 0.55f + R(-0.12f, 0.12f), 1f, R(-0.25f, 0.05f));
                float len = Mathf.Lerp(4f, 12.5f, center * center) * R(0.75f, 1.15f);
                if (k % 3 == 1)
                    L(h, basePos, basePos + dir.normalized * len, R(0.8f, 1.1f), 0.08f, 4, AbyssKit.InkBlack, Vector3.forward, "CrownShard");
                else
                    Spire(h, basePos, dir, len, R(0.9f, 1.4f), AbyssKit.InkBlack, "CrownMonolith");
            }
            B(h, new Vector3(0f, 12.6f, -1.4f), new Vector3(10f, 1.4f, 4.6f), Quaternion.identity, AbyssKit.ShellDark, "CrownBand");

            // auréola dupla de linhas negras finas (gira devagar atrás da cabeça)
            Vector3 hc = new Vector3(0f, 10f, -6f);   // atrás do capuz (que vai até z −4,7)
            var haloA = NewBone("HaloA", h, hc);
            var haloB = NewBone("HaloB", h, hc + new Vector3(0f, 0f, -0.6f));
            var face = Quaternion.Euler(90f, 0f, 0f);
            P(haloA, AbyssKit.ThinTorus, Vector3.zero, face, Vector3.one * 24f, AbyssKit.InkBlack, "HaloRing", false);
            P(haloA, AbyssKit.ThinTorus, Vector3.zero, face, Vector3.one * 21.6f, AbyssKit.InkBlack, "HaloRing", false);
            for (int k = 0; k < 6; k++)   // hexagrama: dois triângulos inscritos
            {
                float a0 = (k * 120f + (k >= 3 ? 60f : 0f)) * Mathf.Deg2Rad;
                float a1 = a0 + 120f * Mathf.Deg2Rad;
                Vector3 p0 = new Vector3(Mathf.Sin(a0), Mathf.Cos(a0), 0f) * 10.6f;
                Vector3 p1 = new Vector3(Mathf.Sin(a1), Mathf.Cos(a1), 0f) * 10.6f;
                var mid = (p0 + p1) * 0.5f;
                var rot = Quaternion.LookRotation(Vector3.forward, (p1 - p0).normalized);
                parts.Add(AbyssKit.Block(haloA, mid, new Vector3(0.22f, (p1 - p0).magnitude, 0.22f), rot, AbyssKit.ShellDark, false, false, "HaloLine"));
            }
            P(haloB, AbyssKit.ThinTorus, Vector3.zero, face, Vector3.one * 30f, AbyssKit.InkBlack, "HaloRing", false);
            for (int k = 0; k < 24; k++)
            {
                var q = Quaternion.Euler(0f, 0f, k * 15f);
                float len = k % 2 == 0 ? 3.2f : 1.6f;
                parts.Add(AbyssKit.Block(haloB, q * new Vector3(0f, 15f - len * 0.5f, 0f), new Vector3(0.2f, len, 0.2f), q, AbyssKit.ShellDark, false, false, "HaloSpoke"));
            }
            for (int k = 0; k < 4; k++)   // quadrado girado entre os anéis
            {
                var q = Quaternion.Euler(0f, 0f, k * 90f + 45f);
                parts.Add(AbyssKit.Block(haloB, q * new Vector3(0f, 9.4f, 0f), new Vector3(18.8f, 0.2f, 0.2f), q, AbyssKit.ShellDark, false, false, "HaloSquare"));
            }
            spinners.Add(new Spinner { t = haloA, rest = Quaternion.identity, axis = Vector3.forward, speed = 5f });
            spinners.Add(new Spinner { t = haloB, rest = Quaternion.identity, axis = Vector3.forward, speed = -3.2f });

            for (int i = before; i < parts.Count; i++)
                if (parts[i] != null && parts[i].TryGetComponent(out Renderer r)) headRenderers.Add(r);
        }

        // ---------------- braços ----------------
        void BuildArm(int side)
        {
            float x = Sgn(side);
            bool climbArm = side == 1;
            Vector3 sh = new Vector3(ShoulderRoot.x * x, ShoulderRoot.y, ShoulderRoot.z) - ChestRoot;
            upper[side] = NewBone("UpperArm" + side, Chest, sh);
            fore[side] = NewBone("Forearm" + side, upper[side], new Vector3(0f, 0f, UpperArmLength));
            hand[side] = NewBone("Hand" + side, fore[side], new Vector3(0f, 0f, ForearmLength));
            Transform u = upper[side], f = fore[side], h = hand[side];

            // braço: +Z ao longo do osso, +Y = dorso
            L(u, new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, UpperArmLength), 3.1f, 2.7f, 8, AbyssKit.InkWhite, Vector3.up, "UpperArmCore");
            for (int k = 0; k < 3; k++)
            {
                float z = 3.5f + k * 6f;
                B(u, new Vector3(0f, 2.75f, z), new Vector3(4.6f, 0.9f, 5.2f), Quaternion.Euler(-3f, 0f, 0f), AbyssKit.Shell, "ArmPlate");
                B(u, new Vector3(2.75f * x, 0.4f, z + 1f), new Vector3(0.9f, 3.8f, 4.4f), Quaternion.identity, AbyssKit.Shell, "ArmPlate");
            }
            Ring(u, new Vector3(0f, 0f, 0.5f), Vector3.forward, 9.4f, 11f);
            Ring(u, new Vector3(0f, 0f, 0.5f), Vector3.forward + Vector3.up * 0.15f, 11.2f, -7f, AbyssKit.InkBlack);
            Ring(u, new Vector3(0f, 0f, UpperArmLength), Vector3.forward, 7.8f, -13f);
            Ring(u, new Vector3(0f, 0f, UpperArmLength), Vector3.forward + Vector3.right * 0.2f, 9.6f, 8f, AbyssKit.InkBlack, true);

            // antebraço
            if (climbArm)
            {
                L(f, new Vector3(0f, 0f, -0.6f), new Vector3(0f, 0f, ForearmLength + 0.3f), 2.5f, 2.3f, 16, AbyssKit.InkWhite, Vector3.up, "ForearmCore");
                // placas lisas brancas nos lados e embaixo (NÃO agarráveis): o pelo fica no dorso
                for (int k = 0; k < 3; k++)
                {
                    float z = 3.6f + k * 6.4f;
                    for (int j = -1; j <= 1; j++)
                    {
                        float a = (180f + j * 62f) * Mathf.Deg2Rad;
                        Vector3 nrm = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                        B(f, nrm * 2.55f + new Vector3(0f, 0f, z), new Vector3(2.4f, 0.55f, 5.6f), Quaternion.LookRotation(Vector3.forward, nrm), AbyssKit.Shell, "ForearmPlate");
                    }
                }
                Fur = ShellFur.Band(f, "Fur", 2.38f, 0.6f, ForearmLength - 0.4f, 60f, Vector3.up, 0.62f, 6.5f, 16);
                // o caminho contínuo de pelo começa no dorso da mão
                ShellFur.Band(h, "HandFur", 1.0f, -0.4f, 2.4f, 70f, Vector3.up, 0.5f, 6.5f, 12);
                // colisores (ligados só a partir da oferta do braço)
                var cap = f.gameObject.AddComponent<CapsuleCollider>();
                cap.direction = 2;
                cap.radius = ForearmRadius;
                cap.height = ForearmLength + ForearmRadius * 2f - 1f;
                cap.center = new Vector3(0f, 0f, ForearmLength * 0.5f);
                FurCollider = cap;
                FurSurface = f.gameObject.AddComponent<ClimbableSurface>();
                FurSurface.band = true;
                FurSurface.bandAxis = Vector3.up;
                FurSurface.bandHalfAngle = 62f;
                armColliders.Add(cap);
                var ms = MovingSurface.Setup(f.gameObject, RootSurface, true);
                ms.airborneFollow = 0.25f;
                var ucap = u.gameObject.AddComponent<CapsuleCollider>();
                ucap.direction = 2;
                ucap.radius = 2.9f;
                ucap.height = UpperArmLength + 4f;
                ucap.center = new Vector3(0f, 0f, UpperArmLength * 0.5f);
                armColliders.Add(ucap);
                MovingSurface.Setup(u.gameObject, RootSurface, true).airborneFollow = 0.25f;
            }
            else
            {
                L(f, new Vector3(0f, 0f, -0.6f), new Vector3(0f, 0f, ForearmLength + 0.3f), 2.6f, 2.25f, 8, AbyssKit.InkWhite, Vector3.up, "ForearmCore");
                for (int k = 0; k < 3; k++)
                {
                    float z = 3.6f + k * 6.4f;
                    for (int j = 0; j < 4; j++)
                    {
                        float a = (j * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 nrm = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                        B(f, nrm * 2.5f + new Vector3(0f, 0f, z), new Vector3(2.6f, 0.55f, 5.6f), Quaternion.LookRotation(Vector3.forward, nrm), j == 0 ? AbyssKit.Marble : AbyssKit.Shell, "ForearmPlate");
                    }
                }
            }
            Ring(f, new Vector3(0f, 0f, ForearmLength - 0.3f), Vector3.forward, 6.8f, 15f, AbyssKit.InkBlack);
            Ring(f, new Vector3(0f, 0f, ForearmLength - 0.3f), Vector3.forward + Vector3.up * 0.2f, 8.4f, -10f, AbyssKit.InkWhite, true);

            // mão: +Z dedos, +Y dorso, palma −Y
            B(h, new Vector3(0f, 0f, 2.9f), new Vector3(6.2f, 1.8f, 5.4f), Quaternion.identity, AbyssKit.Shell, "Palm");
            if (!climbArm) B(h, new Vector3(0f, 1.05f, 3.1f), new Vector3(5.2f, 0.45f, 4.2f), Quaternion.Euler(-4f, 0f, 0f), AbyssKit.Marble, "HandBack");
            if (climbArm)
            {
                var box = h.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0f, 2.9f);
                box.size = new Vector3(6.2f, 1.8f, 5.4f);
                armColliders.Add(box);
                MovingSurface.Setup(h.gameObject, RootSurface, true).airborneFollow = 0.25f;
            }
            // dedos: 4 longos + polegar, 3 falanges com garra de tinta na ponta
            float[] fx = { -2.3f, -0.78f, 0.78f, 2.3f };
            float[] fl = { 0.92f, 1.05f, 1f, 0.82f };
            float[] seg = { 2.6f, 2.1f, 1.7f };
            for (int k = 0; k < 4; k++)
            {
                Transform parent = h;
                Vector3 pos = new Vector3(fx[k], -0.1f, 5.5f);
                float spread = (k - 1.5f) * 3.5f;
                for (int j = 0; j < 3; j++)
                {
                    var b = NewBone("Finger" + k + "_" + j, parent, pos);
                    var rest = j == 0 ? Quaternion.Euler(0f, spread, 0f) : Quaternion.identity;
                    b.localRotation = rest;
                    phalanx[side, k * 3 + j] = b;
                    phalanxRest[side, k * 3 + j] = rest;
                    float len = seg[j] * fl[k];
                    float r0 = 0.62f - j * 0.08f;
                    L(b, Vector3.zero, new Vector3(0f, 0f, len + 0.2f), r0, r0 - 0.07f, 6, AbyssKit.InkWhite, Vector3.up, "Phalanx");
                    if (j < 2) Ring(b, new Vector3(0f, 0f, len), Vector3.forward, r0 * 2.6f, 25f, AbyssKit.InkBlack, true);
                    if (j == 2) P(b, AbyssKit.Spike, new Vector3(0f, 0f, len), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.95f, 1.9f, 0.95f), AbyssKit.InkBlack, "Claw");
                    parent = b;
                    pos = new Vector3(0f, 0f, len);
                }
            }
            {
                // polegar (lado de dentro: −X na mão direita com a palma para baixo)
                Transform parent = h;
                Vector3 pos = new Vector3(-3.1f * x, -0.3f, 1.6f);
                for (int j = 0; j < 2; j++)
                {
                    var b = NewBone("Thumb_" + j, parent, pos);
                    var rest = j == 0 ? Quaternion.Euler(0f, -48f * x, 0f) : Quaternion.identity;
                    b.localRotation = rest;
                    phalanx[side, 12 + j] = b;
                    phalanxRest[side, 12 + j] = rest;
                    float len = j == 0 ? 2.5f : 2.1f;
                    L(b, Vector3.zero, new Vector3(0f, 0f, len + 0.2f), 0.7f, 0.6f, 6, AbyssKit.InkWhite, Vector3.up, "Thumb");
                    if (j == 1) P(b, AbyssKit.Spike, new Vector3(0f, 0f, len), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1.8f, 1f), AbyssKit.InkBlack, "Claw");
                    parent = b;
                    pos = new Vector3(0f, 0f, len);
                }
            }
        }

        // ---------------- asas ----------------
        static Vector3 WingSpan(WingDef d, float x)
        {
            float el = d.elev * Mathf.Deg2Rad, yaw = d.yaw * Mathf.Deg2Rad;
            return new Vector3(x * Mathf.Cos(el) * Mathf.Sin(yaw), Mathf.Sin(el), -Mathf.Cos(el) * Mathf.Cos(yaw)).normalized;
        }

        void BuildWing(int pair, int side)
        {
            var d = WingDefs[pair];
            float x = Sgn(side);
            Vector3 u = WingSpan(d, x);
            Vector3 n = Vector3.forward - u * Vector3.Dot(Vector3.forward, u);   // plano da asa virado para a frente
            n.Normalize();
            Vector3 fall = (x * Vector3.Cross(u, Vector3.forward)).normalized;  // para onde as penas pendem
            Vector3 rootLocal = new Vector3(d.root.x * x, d.root.y, d.root.z) - ChestRoot;

            var root = NewBone("Wing" + pair + "_" + side, Chest, rootLocal);
            var open = Quaternion.LookRotation(u, n);
            Vector3 uf = (u * 0.35f + new Vector3(x * 0.25f, -0.55f, -0.7f)).normalized;
            Vector3 nf = Vector3.forward - uf * Vector3.Dot(Vector3.forward, uf);
            var fold = Quaternion.LookRotation(uf, nf.normalized);
            root.localRotation = open;
            wingIn[pair, side] = root;
            wingOpen[pair, side] = open;
            wingFold[pair, side] = fold;
            float split = d.length * 0.42f;
            var outer = NewBone("WingOut" + pair + "_" + side, root, new Vector3(0f, 0f, split));
            wingOut[pair, side] = outer;

            // espinha da asa (osso branco) e uma junta de anéis
            L(root, Vector3.zero, new Vector3(0f, 0f, split + 0.4f), 1.25f, 0.95f, 6, AbyssKit.InkWhite, Vector3.up, "WingBone");
            L(outer, Vector3.zero, new Vector3(0f, 0f, d.length - split), 0.95f, 0.25f, 6, AbyssKit.InkWhite, Vector3.up, "WingBone");
            Ring(root, new Vector3(0f, 0f, split), Vector3.forward, 3.6f, 18f, AbyssKit.InkBlack, true);
            Ring(root, Vector3.zero, Vector3.forward, 4.4f, -12f, AbyssKit.InkWhite);

            // direções no espaço local do osso da asa (em repouso aberto)
            var inv = Quaternion.Inverse(open);
            Vector3 fallL = inv * fall, spanL = Vector3.forward, nL = Vector3.up;
            // lâminas brancas afiadas sobrepostas (bordo de fuga), abrindo em leque para a ponta
            for (int k = 0; k < d.blades; k++)
            {
                float t = Mathf.Lerp(0.12f, 1f, k / (float)(d.blades - 1));
                float along = t * d.length;
                Transform bone = along < split ? root : outer;
                Vector3 pos = new Vector3(0f, 0.15f * (k % 2), along - (bone == outer ? split : 0f));
                Vector3 dir = Vector3.Lerp(fallL, spanL, Mathf.Lerp(0.08f, 0.82f, t)).normalized;
                float len = Mathf.Lerp(7f, 15f, Mathf.Sin(t * Mathf.PI * 0.85f + 0.2f)) * (pair == 2 ? 0.75f : pair == 1 ? 0.9f : 1f);
                P(bone, AbyssKit.Blade, pos, Quaternion.LookRotation(dir, nL), Vector3.one * len, AbyssKit.InkWhite, "Blade");
            }
            // penas de tinta líquida por baixo (ondulam no shader)
            for (int k = 0; k < d.feathers; k++)
            {
                float t = Mathf.Lerp(0.05f, 0.95f, k / (float)(d.feathers - 1));
                float along = t * d.length;
                Transform bone = along < split ? root : outer;
                Vector3 pos = new Vector3(0f, -0.35f, along - (bone == outer ? split : 0f));
                Vector3 dir = Vector3.Lerp(fallL, spanL, Mathf.Lerp(0.0f, 0.6f, t)).normalized;
                float len = Mathf.Lerp(6f, 11f, Mathf.Sin(t * Mathf.PI)) * (pair == 2 ? 0.7f : 1f) * R(0.85f, 1.1f);
                P(bone, AbyssKit.Blade, pos, Quaternion.LookRotation(dir, nL) * Quaternion.Euler(0f, 0f, R(-8f, 8f)), new Vector3(len * 1.3f, len, len), AbyssKit.InkFeather, "Feather", false);
            }
        }

        // ---------------- mantos ----------------
        void BuildMantles()
        {
            // capa rasgada das costas: cai para trás (10°) por fora do cinto e da nave
            float c10 = Mathf.Cos(10f * Mathf.Deg2Rad), s10 = Mathf.Sin(10f * Mathf.Deg2Rad);
            for (int k = 0; k < 4; k++)
            {
                float xx = Mathf.Lerp(-3.6f, 3.6f, k / 3f);
                var rot = Quaternion.LookRotation(new Vector3(xx * 0.02f, s10, -c10), new Vector3(0f, c10, s10));
                P(Chest, AbyssKit.Ribbon, new Vector3(xx, 23f, -6.8f), rot, new Vector3(R(2.6f, 3.4f), R(30f, 44f), 1f), AbyssKit.InkCloth, "Mantle", false);
            }
            // mantos da cintura em volta da catedral invertida
            for (int k = 0; k < 14; k++)
            {
                float a = (k / 14f * 360f + R(-8f, 8f)) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var rot = Quaternion.LookRotation(radial, Vector3.up);
                P(Pelvis, AbyssKit.Ribbon, radial * 11.7f + new Vector3(0f, 0.6f, 0f), rot, new Vector3(R(3f, 4.8f), R(22f, 40f), 1f), AbyssKit.InkCloth, "Mantle", false);
            }
        }

        // ---------------- pó de giz e tinta ----------------
        void BuildDust()
        {
            dust.Add(AbyssKit.Dust(Chest, "ChalkDust", AbyssKit.ChalkDust, new Vector3(0f, 12f, 1f), new Vector3(20f, 22f, 13f), 26f,
                                   new Vector2(0.15f, 0.45f), new Vector2(4f, 7f), new Vector3(0f, -1.3f, 0f), 0.12f));
            dust.Add(AbyssKit.Dust(Chest, "InkDrops", AbyssKit.InkDust, new Vector3(0f, 26f, -16f), new Vector3(52f, 34f, 18f), 30f,
                                   new Vector2(0.18f, 0.5f), new Vector2(4f, 7f), new Vector3(0f, -2.5f, 0f), 0.35f));
            dust.Add(AbyssKit.Dust(Pelvis, "RobeInk", AbyssKit.InkDust, new Vector3(0f, -36f, 0f), new Vector3(26f, 30f, 26f), 22f,
                                   new Vector2(0.2f, 0.55f), new Vector2(4f, 8f), new Vector3(0f, -3f, 0f), 0.4f));
            for (int s = 0; s < 2; s++)
                dust.Add(AbyssKit.Dust(fore[s], "ArmChalk", AbyssKit.ChalkDust, new Vector3(0f, -1f, ForearmLength * 0.5f), new Vector3(5f, 3f, 18f), 7f,
                                       new Vector2(0.12f, 0.32f), new Vector2(3f, 5f), new Vector3(0f, -1.2f, 0f), 0.12f));
        }

        // =====================================================================
        // Pose
        // =====================================================================

        /// <summary>Pose de descanso do braço (mãos penduradas dentro da borda interna da espiral), no mundo.</summary>
        public ArmGoal RestGoal(int side)
        {
            float x = Sgn(side);
            Transform r = transform;
            float sway = Mathf.Sin(time * 0.35f + side * 1.7f) * 0.8f;
            return new ArmGoal
            {
                wrist = r.TransformPoint(new Vector3(14.2f * x, -6f + sway, 6.5f)),
                hand = r.rotation * Quaternion.LookRotation(Vector3.down, Vector3.right * x),
                pole = r.TransformPoint(new Vector3(34f * x, 14f, -10f)),
                curl = 0.25f,
            };
        }

        /// <summary>Ombro no mundo (pivô do braço).</summary>
        public Vector3 ShoulderWorld(int side) => upper[Mathf.Clamp(side, 0, 1)].position;

        /// <summary>Centro da palma no mundo.</summary>
        public Vector3 PalmPoint(int side) => hand[Mathf.Clamp(side, 0, 1)].TransformPoint(PalmLocal);

        /// <summary>Pulso que coloca o centro da palma em 'palm' com a mão na rotação 'rot'.</summary>
        public static Vector3 WristForPalm(Vector3 palm, Quaternion rot) => palm - rot * PalmLocal;

        /// <summary>Segmento de impacto da mão (pulso → pontas dos dedos), no mundo.</summary>
        public void HandSegment(int side, out Vector3 a, out Vector3 b)
        {
            var h = hand[Mathf.Clamp(side, 0, 1)];
            a = h.TransformPoint(new Vector3(0f, 0f, 0.8f));
            b = h.TransformPoint(new Vector3(0f, 0f, 10.5f));
        }

        /// <summary>Progresso no pelo do antebraço direito: 0 no pulso … 1 no cotovelo.</summary>
        public float FurProgress(Vector3 worldPoint)
        {
            Vector3 l = fore[1].InverseTransformPoint(worldPoint);
            return Mathf.Clamp01(1f - l.z / ForearmLength);
        }

        /// <summary>Ponto da superfície do pelo no progresso p (0 pulso … 1 cotovelo), no mundo, e a normal (dorso).</summary>
        public Vector3 FurPoint(float p, out Vector3 normal)
        {
            var f = fore[1];
            normal = f.up;
            return f.TransformPoint(new Vector3(0f, ForearmRadius, ForearmLength * (1f - Mathf.Clamp01(p))));
        }

        public void SetArmColliders(bool on)
        {
            foreach (var c in armColliders) if (c != null) c.enabled = on;
        }

        /// <summary>Clarão branco na cabeça (golpe da espada).</summary>
        public void Flash(float amount) => flash = Mathf.Max(flash, amount);

        public void SetDust(bool on)
        {
            foreach (var ps in dust)
            {
                if (ps == null) continue;
                var em = ps.emission;
                em.enabled = on;
            }
        }

        /// <summary>Aplica a pose do quadro. dt = Time.deltaTime (0 = só montar a pose).</summary>
        public void Animate(float dt)
        {
            if (!built) return;
            time += dt;
            awakeSmooth = Mathf.MoveTowards(awakeSmooth, Mathf.Clamp01(Awake), dt * 0.7f);
            float aw = AbyssKit.EaseInOut(awakeSmooth);

            // pelve: respiração e tremor
            float sh = Mathf.Clamp01(Shake);
            Vector3 shakeOff = sh > 0f
                ? new Vector3(Mathf.PerlinNoise(time * 7f, 0.3f) - 0.5f, Mathf.PerlinNoise(time * 6f, 4.1f) - 0.5f, Mathf.PerlinNoise(time * 7.5f, 8.7f) - 0.5f) * (1.6f * sh)
                : Vector3.zero;
            Pelvis.localPosition = new Vector3(0f, Mathf.Sin(time * 0.5f) * 0.35f, 0f) + shakeOff;
            Pelvis.localRotation = Quaternion.Euler(
                (Mathf.PerlinNoise(time * 5f, 1.1f) - 0.5f) * 5f * sh,
                (Mathf.PerlinNoise(time * 4f, 2.2f) - 0.5f) * 4f * sh,
                (Mathf.PerlinNoise(time * 5.5f, 3.3f) - 0.5f) * 6f * sh);

            // tronco: adormecido curvado, inclinação, debater
            float th = Mathf.Clamp01(Thrash);
            float bow = (1f - aw) * 14f + Mathf.Clamp01(Lean) * 11f;
            Chest.localRotation = Quaternion.Euler(bow + Mathf.Sin(time * 0.5f) * 0.8f + (Mathf.PerlinNoise(time * 3f, 5f) - 0.5f) * 10f * th,
                                                   (Mathf.PerlinNoise(time * 2.6f, 6f) - 0.5f) * 12f * th,
                                                   (Mathf.PerlinNoise(time * 3.1f, 7f) - 0.5f) * 9f * th);

            // cabeça: olhar (limitado) + cabeça baixa quando dorme + debater
            Quaternion want = Quaternion.Euler((1f - aw) * 28f, 0f, 0f);
            if (LookTarget.HasValue && HeadLook > 0.001f)
            {
                Vector3 dir = Chest.InverseTransformDirection(LookTarget.Value - Head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -55f, 55f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg, -35f, 40f);
                want = Quaternion.Slerp(want, Quaternion.Euler(pitch, yaw, 0f), Mathf.Clamp01(HeadLook) * aw);
            }
            headLocal = dt > 0f ? Quaternion.Slerp(headLocal, want, 1f - Mathf.Exp(-3.2f * dt)) : want;
            Quaternion thrashRot = Quaternion.Euler((Mathf.PerlinNoise(time * 6f, 11f) - 0.5f) * 34f * th,
                                                    (Mathf.PerlinNoise(time * 5.2f, 12f) - 0.5f) * 40f * th,
                                                    (Mathf.PerlinNoise(time * 6.4f, 13f) - 0.5f) * 30f * th);
            Head.localRotation = headLocal * thrashRot;

            // olhos
            Color eye = AbyssKit.WhiteGlow * Mathf.Clamp(EyeGlow, 0f, 3f) * aw;
            for (int s = 0; s < 2; s++) AbyssKit.SetColor(eyes[s], eye);

            // anéis e auréolas girando
            for (int i = 0; i < spinners.Count; i++)
            {
                var sp = spinners[i];
                if (sp.t != null) sp.t.localRotation = sp.rest * Quaternion.AngleAxis(time * sp.speed, sp.axis);
            }

            // asas: abrir ao despertar + ondular
            float flap = Mathf.Clamp01(WingFlap) * (0.4f + 0.6f * aw);
            for (int p = 0; p < 3; p++)
                for (int s = 0; s < 2; s++)
                {
                    float ph = time * 0.55f + p * 0.9f + s * 0.25f;
                    float a = Mathf.Sin(ph) * 6f * flap + sh * Mathf.Sin(time * 13f + p) * 5f;
                    wingIn[p, s].localRotation = Quaternion.Slerp(wingFold[p, s], wingOpen[p, s], aw) * Quaternion.Euler(a, 0f, 0f);
                    wingOut[p, s].localRotation = Quaternion.Euler(Mathf.Sin(ph - 0.7f) * 8f * flap, 0f, 0f);
                }

            // braços
            for (int s = 0; s < 2; s++)
            {
                SolveArm(s, Goal[s]);
                CurlFingers(s, Goal[s].curl);
            }

            // clarão
            if (flash > 0f || dt == 0f)
            {
                flash = Mathf.MoveTowards(flash, 0f, dt * 3.5f);
                for (int i = 0; i < headRenderers.Count; i++)
                {
                    var r = headRenderers[i];
                    if (r == null) continue;
                    if (flash <= 0.001f) { r.SetPropertyBlock(null); continue; }
                    r.GetPropertyBlock(mpb);
                    mpb.SetFloat(FlashId, flash);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        /// <summary>IK de dois ossos: ombro fixo, pulso no alvo (se alcança), cotovelo para o lado do polo.</summary>
        void SolveArm(int side, ArmGoal g)
        {
            Transform u = upper[side], f = fore[side], h = hand[side];
            Vector3 S = u.position;
            Vector3 toW = g.wrist - S;
            float a = UpperArmLength, b = ForearmLength;
            float d = Mathf.Clamp(toW.magnitude, 2f, a + b - 0.05f);
            Vector3 dir = toW.sqrMagnitude > 1e-6f ? toW.normalized : Vector3.down;
            Vector3 bend = g.pole - S;
            bend -= dir * Vector3.Dot(bend, dir);
            if (bend.sqrMagnitude < 1e-4f) bend = Vector3.Cross(dir, Vector3.right);
            bend.Normalize();
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 E = S + dir * (a * cosA) + bend * (a * sinA);
            Vector3 W = S + dir * d;
            Vector3 upperDir = (E - S).normalized;
            Vector3 foreDir = (W - E).normalized;

            Quaternion handRot = g.hand.normalized;
            Vector3 handUp = handRot * Vector3.up;
            Vector3 foreUp = handUp - foreDir * Vector3.Dot(handUp, foreDir);
            if (foreUp.sqrMagnitude < 0.03f) foreUp = lastForeUp[side] - foreDir * Vector3.Dot(lastForeUp[side], foreDir);
            if (foreUp.sqrMagnitude < 1e-4f) foreUp = Vector3.Cross(foreDir, Vector3.right);
            foreUp.Normalize();
            lastForeUp[side] = foreUp;
            Vector3 upperUp = foreUp - upperDir * Vector3.Dot(foreUp, upperDir);
            if (upperUp.sqrMagnitude < 0.03f) upperUp = bend;
            u.rotation = Quaternion.LookRotation(upperDir, upperUp.normalized);
            f.rotation = Quaternion.LookRotation(foreDir, foreUp);
            h.rotation = handRot;
        }

        void CurlFingers(int side, float curl)
        {
            curl = Mathf.Clamp(curl, -0.15f, 1f);
            for (int k = 0; k < 4; k++)
                for (int j = 0; j < 3; j++)
                {
                    var b = phalanx[side, k * 3 + j];
                    if (b == null) continue;
                    float ang = curl * (j == 0 ? 55f : j == 1 ? 80f : 70f) + Mathf.Sin(time * 1.3f + k + j) * 2f;
                    b.localRotation = phalanxRest[side, k * 3 + j] * Quaternion.Euler(ang, 0f, 0f);
                }
            for (int j = 0; j < 2; j++)
            {
                var b = phalanx[side, 12 + j];
                if (b == null) continue;
                b.localRotation = phalanxRest[side, 12 + j] * Quaternion.Euler(curl * 45f, curl * 25f * Sgn(side), 0f);
            }
        }

        // =====================================================================
        // Fim
        // =====================================================================

        /// <summary>
        /// Solta todas as peças do esqueleto (mantendo a pose no mundo) sob 'newParent': o buraco negro as engole.
        /// Desliga colisores, pelo e pó.
        /// </summary>
        public List<Transform> DetachParts(Transform newParent)
        {
            SetArmColliders(false);
            SetDust(false);
            var list = new List<Transform>(parts.Count + 4);
            foreach (var t in parts)
            {
                if (t == null) continue;
                t.SetParent(newParent, true);
                list.Add(t);
            }
            foreach (var fur in GetComponentsInChildren<ShellFur>(true))
            {
                fur.transform.SetParent(newParent, true);
                list.Add(fur.transform);
            }
            parts.Clear();
            spinners.Clear();
            headRenderers.Clear();
            return list;
        }
    }
}
