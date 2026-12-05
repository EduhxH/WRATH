using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// O mundo do Ato 4 (Imagens de referência 1-2): arquitetura branca de contorno escuro flutuando num céu pastel,
    /// que se MONTA sozinha em volta do jogador.
    /// - Ilhas em anéis (praça central, anel 1, anel 2, anel 3) alinhadas à grade, cada uma com um estilo
    ///   (colunata, portal, terraço, torre, bacia). Uma ilha se monta quando o jogador chega a assembleRadius:
    ///   onda de dominó a partir do ponto mais perto dele, cada bloco crescendo 0 → 1 com sobra e girando até encaixar,
    ///   com uma nota de sino (AbyssAudio.Chime).
    /// - Ponte do olhar: em pé na borda de uma ilha, olhando para o vazio por gazeTime, uma ponte se desdobra
    ///   (dominó) até a ilha mais próxima dentro de 15° do olhar, com escada quando há desnível; sem ilha à vista,
    ///   uma ponte livre termina numa plataforma nova.
    /// - Cair = plataforma abaixo: caindo no vazio (fora do Colosso), prevê a trajetória e monta uma ilha branca
    ///   embaixo (o colisor invisível existe no mesmo quadro; os blocos crescem em ~0,3 s). Depois de pousar, a
    ///   ilha sobe de volta à altura da luta, se aproxima da ilha mais perto e constrói uma ponte até ela.
    /// - Cenário distante instanciado (Graphics.RenderMeshInstanced): treliça de megaestruturas que se repete
    ///   (de cabeça para baixo em cima: Up is Down), espirais de blocos vermelho/petróleo com fissuras ciano,
    ///   ilhas invertidas acima e abaixo, e poeira de luz ciano.
    /// - No fim, BeginSuction puxa tudo em espiral para o buraco negro.
    /// Ordem -70: move as ilhas de resgate antes do carregamento do jogador (-60).
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class ManifoldProceduralWorld : MonoBehaviour
    {
        public static ManifoldProceduralWorld Instance { get; private set; }

        public enum IslandStyle { Plaza, Colonnade, Gate, Terrace, Tower, Basin, Catch, Landing }

        /// <summary>Uma ilha: o topo é um retângulo alinhado aos eixos com centro em root.position.</summary>
        public class Island
        {
            public int id;
            public Transform root;
            public Vector2 half;
            public int ring;
            public IslandStyle style;
            public int seed;
            public bool built, decorative, isCatch;
            public float readyTime;
            public BoxCollider floor;
            public MovingSurface surface;
            public readonly List<Transform> blocks = new List<Transform>();
            public readonly List<Collider> colliders = new List<Collider>();
            // ilha de resgate
            public float created, landedTime = -1f, moveStart = -1f;
            public Vector3 moveFrom, moveTo;
            public bool arrived, bridged;

            public Vector3 Center => root.position;
            public float Top => root.position.y;

            public bool Contains(Vector3 p, float margin = 0f)
            {
                Vector3 c = root.position;
                return Mathf.Abs(p.x - c.x) <= half.x + margin && Mathf.Abs(p.z - c.z) <= half.y + margin;
            }

            public Vector3 ClosestPoint(Vector3 p)
            {
                Vector3 c = root.position;
                return new Vector3(Mathf.Clamp(p.x, c.x - half.x, c.x + half.x), c.y, Mathf.Clamp(p.z, c.z - half.y, c.z + half.y));
            }

            /// <summary>Ponto da borda (na altura do topo) saindo de 'from' (dentro da ilha) na direção 'dir' (horizontal).</summary>
            public Vector3 EdgeExit(Vector3 from, Vector3 dir, out float distance)
            {
                Vector3 c = root.position;
                from = new Vector3(Mathf.Clamp(from.x, c.x - half.x, c.x + half.x), c.y, Mathf.Clamp(from.z, c.z - half.y, c.z + half.y));
                float tx = dir.x > 1e-4f ? (c.x + half.x - from.x) / dir.x : dir.x < -1e-4f ? (c.x - half.x - from.x) / dir.x : float.MaxValue;
                float tz = dir.z > 1e-4f ? (c.z + half.y - from.z) / dir.z : dir.z < -1e-4f ? (c.z - half.y - from.z) / dir.z : float.MaxValue;
                distance = Mathf.Max(0f, Mathf.Min(tx, tz));
                return from + new Vector3(dir.x, 0f, dir.z) * distance;
            }
        }

        class Bridge
        {
            public Transform root;
            public readonly List<Transform> blocks = new List<Transform>();
            public readonly List<Collider> colliders = new List<Collider>();
            public Island from, to, landing;
            public float created;
        }

        class Spiral
        {
            public Vector3 center;
            public Quaternion rot;
            public float radius, rise, step, size, speed, phase;
            public int count;
        }

        struct SuckEntry
        {
            public Transform t;
            public Vector3 start;
            public Vector3 startScale;
            public Quaternion startRot;
            public Vector3 spin;
            public float delay;
        }

        [Tooltip("Afinação (o Act4Director passa a dele em Init).")]
        public Act4Tuning tuning = new Act4Tuning();

        public IReadOnlyList<Island> Islands => islands;
        public Island Plaza => plaza;
        /// <summary>0..1: blocos das espirais que o Anjo já absorveu (somem das espirais).</summary>
        public float SpiralAbsorb { get; set; }
        /// <summary>Ilha em que o jogador está agora (null no ar / no Colosso).</summary>
        public Island PlayerIsland { get; private set; }
        /// <summary>Desliga a ponte do olhar e a rede (cutscenes, fim).</summary>
        public bool Frozen { get; set; }

        readonly List<Island> islands = new List<Island>();
        readonly List<Island> decor = new List<Island>();
        readonly List<Bridge> bridges = new List<Bridge>();
        readonly Dictionary<Collider, Island> colliderIsland = new Dictionary<Collider, Island>();
        readonly Dictionary<Collider, Bridge> colliderBridge = new Dictionary<Collider, Bridge>();
        readonly List<Spiral> spirals = new List<Spiral>();
        Island plaza;
        Transform islandsRoot, bridgesRoot, decorRoot;
        ParticleSystem motes;
        int nextId;
        bool generated;

        // ponte do olhar / rede
        float gazeTimer, lastBridgeTime = -99f, scanTimer;
        float lastSafeY;
        float fallTimer;
        Island pendingCatch;
        public float GazeProgress => tuning.gazeTime > 0f ? Mathf.Clamp01(gazeTimer / tuning.gazeTime) : 0f;
        public event System.Action<Vector3> BridgeBuilt;
        public event System.Action<Vector3> CatchSpawned;

        // cenário instanciado
        Matrix4x4[] farMatrices, farBase;
        Vector4[] farSuck;
        Matrix4x4[] redMatrices, tealMatrices;
        int redCount, tealCount;
        RenderParams farParams, redParams, tealParams;

        // sucção (fim)
        bool sucking;
        Vector3 holePos;
        float suckStart;
        readonly List<SuckEntry> suck = new List<SuckEntry>(2048);
        const float SuckDuration = 3.2f;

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
        // Geração
        // =====================================================================

        /// <summary>Gera o mapa (nada montado ainda, só a praça fica pronta para montar). Chamado pelo Act4Director.</summary>
        public void Init(Act4Tuning t)
        {
            if (t != null) tuning = t;
            if (generated) return;
            generated = true;
            BlockAssembler.Get();
            islandsRoot = Child("Islands");
            bridgesRoot = Child("Bridges");
            decorRoot = Child("Decor");
            var r = new System.Random(tuning.seed);
            LayoutIslands(r);
            BuildDecorIslands(r);
            BuildFarScenery(r);
            BuildSpirals(r);
            BuildMotes();
            lastSafeY = 0f;
        }

        Transform Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));
        static float Snap(float v, float step) => Mathf.Round(v / step) * step;

        void LayoutIslands(System.Random r)
        {
            float ps = tuning.plazaSize * 0.5f;
            plaza = AddIsland(Vector3.zero, new Vector2(ps, ps), 0, IslandStyle.Plaza, r.Next());

            var ring1 = new List<Island>();
            float a0 = Range(r, 0f, 360f);
            for (int i = 0; i < 5; i++)
            {
                float ang = a0 + i * 72f + Range(r, -12f, 12f);
                Vector3 c = Dir(ang) * Range(r, 30f, 45f);
                c.y = Snap(Range(r, -6f, 6f), 0.4f);
                var h = new Vector2(Snap(Range(r, 5f, 8f), 1f), Snap(Range(r, 5f, 8f), 1f));
                ring1.Add(AddIsland(Snap3(c), h, 1, RandomStyle(r), r.Next()));
            }
            var ring2 = new List<Island>();
            a0 += 36f;
            for (int i = 0; i < 6; i++)
            {
                float ang = a0 + i * 60f + Range(r, -10f, 10f);
                Vector3 c = Dir(ang) * Range(r, 60f, 80f);
                var h = new Vector2(Snap(Range(r, 4f, 7f), 1f), Snap(Range(r, 4f, 7f), 1f));
                c.y = NeighborHeight(ring1, c, h, r);
                ring2.Add(AddIsland(Snap3(c), h, 2, RandomStyle(r), r.Next()));
            }
            a0 += 25f;
            for (int i = 0; i < 7; i++)
            {
                float ang = a0 + i * (360f / 7f) + Range(r, -8f, 8f);
                Vector3 c = Dir(ang) * Range(r, 110f, 145f);
                var h = new Vector2(Snap(Range(r, 4f, 8f), 1f), Snap(Range(r, 4f, 8f), 1f));
                c.y = NeighborHeight(ring2, c, h, r);
                AddIsland(Snap3(c), h, 3, RandomStyle(r), r.Next());
            }
        }

        static Vector3 Snap3(Vector3 c) => new Vector3(Snap(c.x, 1f), Snap(c.y, 0.4f), Snap(c.z, 1f));

        /// <summary>Altura de uma ilha nova perto do anel anterior: desnível ≤ 45% do vão (a escada da ponte cabe).</summary>
        static float NeighborHeight(List<Island> prev, Vector3 c, Vector2 half, System.Random r)
        {
            Island best = null;
            float bestD = float.MaxValue;
            foreach (var isl in prev)
            {
                float d = (new Vector3(isl.Center.x, 0f, isl.Center.z) - new Vector3(c.x, 0f, c.z)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = isl; }
            }
            if (best == null) return 0f;
            float gap = Mathf.Max(6f, Mathf.Sqrt(bestD) - Mathf.Max(best.half.x, best.half.y) - Mathf.Max(half.x, half.y));
            return best.Center.y + Range(r, -0.42f, 0.42f) * gap;
        }

        static IslandStyle RandomStyle(System.Random r)
        {
            switch (r.Next(5))
            {
                case 0: return IslandStyle.Colonnade;
                case 1: return IslandStyle.Gate;
                case 2: return IslandStyle.Terrace;
                case 3: return IslandStyle.Tower;
                default: return IslandStyle.Basin;
            }
        }

        Island AddIsland(Vector3 topCenter, Vector2 half, int ring, IslandStyle style, int seed, bool decorative = false)
        {
            var go = new GameObject((decorative ? "Decor_" : "Island_") + nextId + "_" + style);
            go.transform.SetParent(decorative ? decorRoot : islandsRoot, false);
            go.transform.position = topCenter;
            var isl = new Island { id = nextId++, root = go.transform, half = half, ring = ring, style = style, seed = seed, decorative = decorative, created = Time.time };
            if (!decorative)
            {
                // o chão é UM colisor (os ladrilhos são só visuais): sem degraus entre blocos, existe desde já
                isl.floor = go.AddComponent<BoxCollider>();
                isl.floor.center = new Vector3(0f, -0.5f, 0f);
                isl.floor.size = new Vector3(half.x * 2f, 1f, half.y * 2f);
                isl.colliders.Add(isl.floor);
                colliderIsland[isl.floor] = isl;
                islands.Add(isl);
            }
            else decor.Add(isl);
            return isl;
        }

        // =====================================================================
        // Montagem de uma ilha
        // =====================================================================

        /// <summary>Monta a ilha em onda a partir de waveOrigin (mundo). speed: multiplicador do tempo (ilha de resgate = rápida).</summary>
        public void BuildIsland(Island isl, Vector3 waveOrigin, bool instant = false, float extraDelay = 0f)
        {
            if (isl == null || isl.built) return;
            isl.built = true;
            var r = new System.Random(isl.seed);
            Compose(isl, r);
            var asm = BlockAssembler.Get();
            bool fast = isl.isCatch;
            float maxEnd = 0f;
            for (int i = 0; i < isl.blocks.Count; i++)
            {
                var b = isl.blocks[i];
                if (instant) continue;
                float dist = Vector3.Distance(b.position, waveOrigin);
                float delay, duration;
                if (fast)
                {
                    delay = Mathf.Clamp01(dist / Mathf.Max(1f, tuning.catchSize * 0.6f)) * tuning.catchAssembleTime * 0.45f;
                    duration = tuning.catchAssembleTime * 0.55f;
                }
                else
                {
                    delay = extraDelay + dist * tuning.waveDelayPerMeter + (float)r.NextDouble() * 0.05f;
                    duration = tuning.blockAssembleTime * (b.localPosition.y > 0.05f ? 1.25f : 1f);
                    if (b.localPosition.y < -1.05f) delay += 0.18f;   // a parte de baixo vem depois
                }
                int note = b.localPosition.y < -1.05f ? -1 : (int)(dist / 2.6f) % AbyssSynth.ChimeNotes;
                Vector3 from = b.localPosition.y < -1.05f ? Vector3.down * 3f
                             : b.localPosition.y > 0.05f ? new Vector3((float)r.NextDouble() - 0.5f, 0.6f, (float)r.NextDouble() - 0.5f) * 3f
                             : Vector3.down * 2.2f;
                if (isl.decorative) note = -1;
                asm.Grow(b, delay, duration, from, note);
                maxEnd = Mathf.Max(maxEnd, delay + duration);
            }
            isl.readyTime = Time.time + maxEnd;
        }

        /// <summary>Cria os blocos da ilha na pose final (o montador anima depois).</summary>
        void Compose(Island isl, System.Random r)
        {
            bool col = !isl.decorative;
            bool shadows = !isl.decorative;
            float hx = isl.half.x, hz = isl.half.y;
            var root = isl.root;

            // ladrilhos do chão (só visuais: o colisor é o chão inteiro)
            float tile = isl.isCatch ? 3f : isl.style == IslandStyle.Landing ? 3f : 4f;
            int nx = Mathf.Max(1, Mathf.RoundToInt(hx * 2f / tile));
            int nz = Mathf.Max(1, Mathf.RoundToInt(hz * 2f / tile));
            float tx = hx * 2f / nx, tz = hz * 2f / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var p = new Vector3(-hx + tx * (i + 0.5f), -0.5f, -hz + tz * (j + 0.5f));
                    Add(isl, AbyssKit.Block(root, p, new Vector3(tx, 1f, tz), Quaternion.identity, AbyssKit.Slab, false, shadows, "Tile"));
                }

            // parte de baixo: zigurate invertido (a ilha "pendura" no vazio)
            float y = -1f, sx = hx, sz = hz;
            int layers = isl.isCatch ? 1 : isl.style == IslandStyle.Landing ? 1 : 2 + r.Next(2);
            for (int l = 0; l < layers; l++)
            {
                sx *= Range(r, 0.7f, 0.85f);
                sz *= Range(r, 0.7f, 0.85f);
                float h = Range(r, 1.4f, 3.2f);
                Add(isl, AbyssKit.Block(root, new Vector3(0f, y - h * 0.5f, 0f), new Vector3(sx * 2f, h, sz * 2f), Quaternion.identity,
                    l % 2 == 0 ? AbyssKit.White : AbyssKit.Cream, false, false, "Under"));
                y -= h;
            }
            // Up is Down: torre pendurada embaixo de algumas ilhas
            if (!isl.isCatch && isl.style != IslandStyle.Landing && r.NextDouble() < 0.45)
            {
                float len = Range(r, 6f, 16f);
                float w = Range(r, 1.4f, 2.6f);
                var p = new Vector3(Range(r, -sx, sx) * 0.5f, y - len * 0.5f, Range(r, -sz, sz) * 0.5f);
                Add(isl, AbyssKit.Block(root, p, new Vector3(w, len, w), Quaternion.identity, AbyssKit.Pillar, false, false, "Hanging"));
                Add(isl, AbyssKit.Block(root, p + Vector3.down * (len * 0.5f + 0.5f), new Vector3(w * 2f, 1f, w * 2f), Quaternion.identity, AbyssKit.Cream, false, false, "HangingCap"));
            }

            switch (isl.style)
            {
                case IslandStyle.Plaza: ComposePlaza(isl, col); break;
                case IslandStyle.Colonnade: ComposeColonnade(isl, r, col); break;
                case IslandStyle.Gate: ComposeGate(isl, r, col); break;
                case IslandStyle.Terrace: ComposeTerrace(isl, r, col); break;
                case IslandStyle.Tower: ComposeTower(isl, r, col); break;
                case IslandStyle.Basin: ComposeBasin(isl, col); break;
            }
        }

        Transform Add(Island isl, Transform b)
        {
            isl.blocks.Add(b);
            if (b.TryGetComponent(out Collider c))
            {
                isl.colliders.Add(c);
                colliderIsland[c] = isl;
            }
            return b;
        }

        Transform Struct(Island isl, Vector3 pos, Vector3 size, string mat, bool col, string name = "Struct")
            => Add(isl, AbyssKit.Block(isl.root, pos, size, Quaternion.identity, mat, col, true, name));

        void ComposePlaza(Island isl, bool col)
        {
            float hx = isl.half.x, hz = isl.half.y;
            for (int sxs = -1; sxs <= 1; sxs += 2)
                for (int szs = -1; szs <= 1; szs += 2)
                {
                    var c = new Vector3(sxs * (hx - 2f), 0f, szs * (hz - 2f));
                    Struct(isl, c + Vector3.up * 5f, new Vector3(3f, 10f, 3f), AbyssKit.White, col, "Tower");
                    Struct(isl, c + Vector3.up * 10.4f, new Vector3(3.8f, 0.8f, 3.8f), AbyssKit.Cream, col, "Cap");
                }
            // estrado central (onde o Anjo se transforma)
            Struct(isl, new Vector3(0f, 0.2f, 0f), new Vector3(8f, 0.4f, 8f), AbyssKit.Cream, col, "Dais");
            Struct(isl, new Vector3(0f, 0.6f, 0f), new Vector3(5f, 0.4f, 5f), AbyssKit.White, col, "Dais2");
            // portais nos lados ±Z
            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * (hz - 0.8f);
                Struct(isl, new Vector3(-3f, 3.5f, z), new Vector3(1.2f, 7f, 1.2f), AbyssKit.Pillar, col, "GatePillar");
                Struct(isl, new Vector3(3f, 3.5f, z), new Vector3(1.2f, 7f, 1.2f), AbyssKit.Pillar, col, "GatePillar");
                Struct(isl, new Vector3(0f, 7.5f, z), new Vector3(7.2f, 1f, 1.4f), AbyssKit.Cream, col, "Lintel");
            }
        }

        void ComposeColonnade(Island isl, System.Random r, bool col)
        {
            float hx = isl.half.x, hz = isl.half.y;
            bool alongZ = r.Next(2) == 0;
            float ph = Range(r, 4f, 7f);
            float halfLen = alongZ ? hz : hx;
            float side = alongZ ? hx : hz;
            int rows = r.Next(2) == 0 ? 1 : 2;
            for (int row = 0; row < rows; row++)
            {
                float off = (row == 0 ? 1f : -1f) * (side - 0.8f);
                int n = Mathf.Max(2, Mathf.RoundToInt(halfLen * 2f / 3.5f));
                for (int i = 0; i < n; i++)
                {
                    float a = -halfLen + 0.8f + (halfLen * 2f - 1.6f) * i / (n - 1);
                    var p = alongZ ? new Vector3(off, ph * 0.5f, a) : new Vector3(a, ph * 0.5f, off);
                    Struct(isl, p, new Vector3(1f, ph, 1f), AbyssKit.Pillar, col, "Column");
                }
                var beam = alongZ ? new Vector3(off, ph + 0.4f, 0f) : new Vector3(0f, ph + 0.4f, off);
                var size = alongZ ? new Vector3(1.4f, 0.8f, halfLen * 2f - 0.6f) : new Vector3(halfLen * 2f - 0.6f, 0.8f, 1.4f);
                Struct(isl, beam, size, AbyssKit.Cream, col, "Beam");
            }
        }

        void ComposeGate(Island isl, System.Random r, bool col)
        {
            float hx = isl.half.x, hz = isl.half.y;
            int edge = r.Next(4);
            float gw = Mathf.Min(3f, (edge < 2 ? hx : hz) - 1.5f);
            float h = Range(r, 7f, 10f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = edge switch
                {
                    0 => new Vector3(s * gw, h * 0.5f, hz - 1f),
                    1 => new Vector3(s * gw, h * 0.5f, -hz + 1f),
                    2 => new Vector3(hx - 1f, h * 0.5f, s * gw),
                    _ => new Vector3(-hx + 1f, h * 0.5f, s * gw),
                };
                Struct(isl, p, new Vector3(1.4f, h, 1.4f), AbyssKit.Pillar, col, "GatePillar");
            }
            Vector3 top = edge switch
            {
                0 => new Vector3(0f, h + 0.6f, hz - 1f),
                1 => new Vector3(0f, h + 0.6f, -hz + 1f),
                2 => new Vector3(hx - 1f, h + 0.6f, 0f),
                _ => new Vector3(-hx + 1f, h + 0.6f, 0f),
            };
            var lintel = edge < 2 ? new Vector3(gw * 2f + 1.6f, 1.2f, 1.6f) : new Vector3(1.6f, 1.2f, gw * 2f + 1.6f);
            Struct(isl, top, lintel, AbyssKit.Cream, col, "Lintel");
            Struct(isl, top + Vector3.up * 1.1f, new Vector3(2f, 1f, 2f), AbyssKit.White, col, "Crown");
        }

        void ComposeTerrace(Island isl, System.Random r, bool col)
        {
            float hx = isl.half.x, hz = isl.half.y;
            bool positive = r.Next(2) == 0;
            float s = positive ? 1f : -1f;
            float w = hx;   // metade da ilha
            Struct(isl, new Vector3(s * hx * 0.5f, 0.6f, 0f), new Vector3(w, 1.2f, hz * 2f), AbyssKit.White, col, "Terrace");
            // degraus de 0,4 m (o stepOffset do jogador é 0,45)
            for (int k = 0; k < 2; k++)
            {
                float top = 0.4f * (k + 1);
                float x = s * (-1.6f + 0.8f * k + 0.4f);
                Struct(isl, new Vector3(x, top * 0.5f, 0f), new Vector3(0.8f, top, hz * 1.2f), AbyssKit.Pillar, col, "Step");
            }
            Struct(isl, new Vector3(s * (hx - 1.5f), 1.2f + 1.5f, s * (hz - 1.5f)), new Vector3(1.6f, 3f, 1.6f), AbyssKit.Cream, col, "Plinth");
        }

        void ComposeTower(Island isl, System.Random r, bool col)
        {
            float hx = isl.half.x, hz = isl.half.y;
            float cx = (r.Next(2) == 0 ? 1f : -1f) * (hx - 2f);
            float cz = (r.Next(2) == 0 ? 1f : -1f) * (hz - 2f);
            float h1 = Range(r, 5f, 8f), h2 = Range(r, 4f, 6f);
            Struct(isl, new Vector3(cx, h1 * 0.5f, cz), new Vector3(3.2f, h1, 3.2f), AbyssKit.White, col, "Tower");
            Struct(isl, new Vector3(cx, h1 + h2 * 0.5f, cz), new Vector3(2.4f, h2, 2.4f), AbyssKit.Cream, col, "Tower2");
            Struct(isl, new Vector3(cx, h1 + h2 + 0.5f, cz), new Vector3(3.8f, 1f, 3.8f), AbyssKit.White, col, "Cap");
            // balanço para fora da ilha
            float dir = Mathf.Sign(cx);
            Struct(isl, new Vector3(cx + dir * 3.5f, h1 + h2 - 0.5f, cz), new Vector3(5f, 0.8f, 1.2f), AbyssKit.Pillar, col, "Cantilever");
        }

        void ComposeBasin(Island isl, bool col)
        {
            float hx = isl.half.x * 0.55f, hz = isl.half.y * 0.55f;
            const float h = 0.4f, t = 0.6f;
            Struct(isl, new Vector3(0f, h * 0.5f, hz), new Vector3(hx * 2f + t, h, t), AbyssKit.Cream, col, "Rim");
            Struct(isl, new Vector3(0f, h * 0.5f, -hz), new Vector3(hx * 2f + t, h, t), AbyssKit.Cream, col, "Rim");
            Struct(isl, new Vector3(hx, h * 0.5f, 0f), new Vector3(t, h, hz * 2f - t), AbyssKit.Cream, col, "Rim");
            Struct(isl, new Vector3(-hx, h * 0.5f, 0f), new Vector3(t, h, hz * 2f - t), AbyssKit.Cream, col, "Rim");
            Struct(isl, new Vector3(0f, 2.2f, 0f), new Vector3(1.4f, 1.4f, 1.4f), AbyssKit.White, false, "Floating");
        }

        void BuildDecorIslands(System.Random r)
        {
            // ilhas invertidas acima (Up is Down) e outras bem abaixo, sem colisão
            for (int i = 0; i < 9; i++)
            {
                bool above = i < 5;
                float ang = Range(r, 0f, 360f);
                Vector3 c = Dir(ang) * Range(r, 40f, 170f);
                c.y = above ? Range(r, 55f, 120f) : Range(r, -70f, -140f);
                var h = new Vector2(Snap(Range(r, 5f, 11f), 1f), Snap(Range(r, 5f, 11f), 1f));
                var isl = AddIsland(c, h, 9, RandomStyle(r), r.Next(), true);
                if (above) isl.root.rotation = Quaternion.Euler(180f, 0f, 0f);
                BuildIsland(isl, isl.Center, true);
            }
        }

        // =====================================================================
        // Cenário distante (instanciado)
        // =====================================================================

        void BuildFarScenery(System.Random r)
        {
            var list = new List<Matrix4x4>(1024);
            const float period = 420f;
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                    for (int k = -2; k <= 2; k++)
                    {
                        if (i == 0 && j == 0 && k == 0) continue;
                        if (r.NextDouble() < 0.22) continue;
                        Vector3 c = new Vector3(i * period, j * period * 0.75f, k * period)
                                  + new Vector3(Range(r, -60f, 60f), Range(r, -40f, 40f), Range(r, -60f, 60f));
                        // Up is Down: em cima, as megaestruturas estão de cabeça para baixo
                        Quaternion q = Quaternion.Euler(j > 0 ? 180f : 0f, 90f * r.Next(4), 0f);
                        AddMegastructure(list, c, q, Range(r, 70f, 150f), r.Next(4), r);
                    }
            farBase = list.ToArray();
            farMatrices = list.ToArray();
            farSuck = new Vector4[farBase.Length];
            var mat = AbyssKit.Mat(AbyssKit.Far);
            farParams = new RenderParams(mat)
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
            for (int i = 0; i < 8; i++)
            {
                bool near = i < 3;
                float ang = Range(r, 0f, 360f);
                var s = new Spiral
                {
                    center = Dir(ang) * (near ? Range(r, 95f, 140f) : Range(r, 180f, 340f)) + Vector3.up * Range(r, -50f, 80f),
                    rot = Quaternion.Euler(Range(r, -35f, 35f), Range(r, 0f, 360f), Range(r, -35f, 35f)),
                    radius = near ? Range(r, 7f, 12f) : Range(r, 12f, 22f),
                    count = near ? 46 + r.Next(16) : 56 + r.Next(20),
                    size = near ? Range(r, 2.2f, 3.2f) : Range(r, 3.5f, 5.5f),
                    speed = Range(r, 4f, 9f) * (r.Next(2) == 0 ? -1f : 1f),
                    phase = Range(r, 0f, 360f),
                };
                s.step = Range(r, 14f, 22f);
                s.rise = s.size * Range(r, 0.55f, 0.85f);
                spirals.Add(s);
                total += s.count;
            }
            redMatrices = new Matrix4x4[total];
            tealMatrices = new Matrix4x4[total];
            redParams = new RenderParams(AbyssKit.Mat(AbyssKit.Red))
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 3000f),
                layer = gameObject.layer,
            };
            tealParams = redParams;
            tealParams.material = AbyssKit.Mat(AbyssKit.Teal);
        }

        void BuildMotes()
        {
            var go = new GameObject("CyanMotes");
            go.transform.SetParent(transform, false);
            motes = go.AddComponent<ParticleSystem>();
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = motes.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
            main.startColor = AbyssKit.MoteColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var em = motes.emission;
            em.rateOverTime = 40f;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(80f, 40f, 80f);
            var vel = motes.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var col = motes.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AbyssKit.Mat(AbyssKit.Spark);
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            motes.Play();
        }

        // =====================================================================
        // Consultas
        // =====================================================================

        public Island IslandOf(Collider c) => c != null && colliderIsland.TryGetValue(c, out var isl) ? isl : null;

        /// <summary>A ilha mais próxima de p (distância horizontal até a borda). excludeCatch: ignora as de resgate.</summary>
        public Island Nearest(Vector3 p, bool excludeCatch, Island exclude = null)
        {
            Island best = null;
            float bestD = float.MaxValue;
            foreach (var isl in islands)
            {
                if (isl == exclude || (excludeCatch && isl.isCatch) || isl.root == null) continue;
                Vector3 q = isl.ClosestPoint(p);
                float d = new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude + (q.y - p.y) * (q.y - p.y) * 0.25f;
                if (d < bestD) { bestD = d; best = isl; }
            }
            return best;
        }

        /// <summary>
        /// Onde o Colosso apoia a asa: na ilha do jogador (ou a mais perto), 1,5 m para dentro da borda virada para ele.
        /// inward = direção (horizontal) da borda para o centro da ilha.
        /// </summary>
        public bool GetPlantTarget(Vector3 playerPos, Vector3 colossusPos, out Vector3 point, out Vector3 inward, out Island island)
        {
            island = PlayerIsland ?? Nearest(playerPos, false);
            point = playerPos;
            inward = Vector3.forward;
            if (island == null) return false;
            Vector3 c = island.Center;
            Vector3 toColossus = colossusPos - c;
            toColossus.y = 0f;
            if (toColossus.sqrMagnitude < 0.01f) toColossus = Vector3.forward;
            toColossus.Normalize();
            Vector3 edge = island.EdgeExit(c, toColossus, out _);
            inward = -toColossus;
            point = edge + inward * 1.5f;
            point.y = island.Top;
            return true;
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (!generated) return;
            float dt = Time.deltaTime;
            UpdateCatchIslands(dt);
            var player = WrathPlayer.Instance;
            if (player != null && !sucking)
            {
                UpdatePlayerIsland(player);
                scanTimer -= dt;
                if (scanTimer <= 0f)
                {
                    scanTimer = 0.25f;
                    AssembleNearby(player.transform.position);
                }
                if (!Frozen)
                {
                    UpdateGaze(player, dt);
                    UpdateSafetyNet(player, dt);
                }
                if (motes != null) motes.transform.position = player.transform.position;
            }
            if (sucking) UpdateSuction();
        }

        void LateUpdate()
        {
            if (!generated) return;
            DrawInstanced();
        }

        void UpdatePlayerIsland(WrathPlayer player)
        {
            PlayerIsland = null;
            if (!player.Motor.IsGrounded) return;
            Vector3 p = player.transform.position;
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                PlayerIsland = IslandOf(hit.collider);
        }

        void AssembleNearby(Vector3 p)
        {
            float r2 = tuning.assembleRadius * tuning.assembleRadius;
            foreach (var isl in islands)
            {
                if (isl.built || isl.isCatch) continue;
                Vector3 q = isl.ClosestPoint(p);
                if ((q - p).sqrMagnitude <= r2) BuildIsland(isl, q);
            }
        }

        // =====================================================================
        // Ponte do olhar
        // =====================================================================

        void UpdateGaze(WrathPlayer player, float dt)
        {
            var isl = PlayerIsland;
            bool looking = false;
            Vector3 dir = Vector3.zero, exit = Vector3.zero;
            if (isl != null && isl.built && Time.time > isl.readyTime && Time.time - lastBridgeTime > tuning.bridgeCooldown)
            {
                Vector3 aim = player.AimDirection;
                float pitchUp = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;
                dir = new Vector3(aim.x, 0f, aim.z);
                if (pitchUp > -25f && pitchUp < 20f && dir.sqrMagnitude > 0.01f)
                {
                    dir.Normalize();
                    exit = isl.EdgeExit(player.transform.position, dir, out float toEdge);
                    if (toEdge < 6f && !Physics.Raycast(player.EyePosition, aim, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        looking = true;
                }
            }
            gazeTimer = looking ? gazeTimer + dt : Mathf.Max(0f, gazeTimer - dt * 3f);
            if (looking && gazeTimer >= tuning.gazeTime)
            {
                gazeTimer = 0f;
                lastBridgeTime = Time.time;
                GazeBridge(isl, exit, dir);
            }
        }

        void GazeBridge(Island from, Vector3 exit, Vector3 dir)
        {
            // ilha dentro de 15° do olhar
            Island target = null;
            float best = float.MaxValue;
            foreach (var isl in islands)
            {
                if (isl == from || isl.root == null) continue;
                Vector3 to = isl.ClosestPoint(exit) - exit;
                Vector3 toC = isl.Center - exit;
                to.y = 0f;
                toC.y = 0f;
                float dist = to.magnitude;
                if (dist < 2f || dist > 95f) continue;
                float ang = Mathf.Min(Vector3.Angle(dir, toC), Vector3.Angle(dir, to));
                if (ang > 15f) continue;
                if (BridgeExists(from, isl)) continue;
                if (dist < best) { best = dist; target = isl; }
            }
            if (target != null && TryBridgeTo(from, target, exit)) return;
            FreeBridge(from, exit, dir);
        }

        bool BridgeExists(Island a, Island b)
        {
            foreach (var br in bridges)
                if ((br.from == a && br.to == b) || (br.from == b && br.to == a)) return true;
            return false;
        }

        bool TryBridgeTo(Island from, Island target, Vector3 exitHint)
        {
            Vector3 toTarget = target.Center - exitHint;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) return false;
            Vector3 d = toTarget.normalized;
            // saída na borda da origem e entrada na borda do alvo, alinhadas
            Vector3 start = from.EdgeExit(exitHint - d * 0.01f, d, out _);
            Vector3 entry = target.EdgeExit(target.Center, -d, out _);
            Vector3 flat = entry - start;
            flat.y = 0f;
            float len = flat.magnitude;
            if (len < 1.5f) return false;
            float slope = (target.Top - from.Top) / len;
            if (Mathf.Abs(slope) > 0.55f) return false;
            if (!target.built) BuildIsland(target, entry, false, len / tuning.bridgeSpeed);
            entry.y = target.Top;
            start.y = from.Top;
            var br = BuildBridge(start, entry, from, target);
            br.to = target;
            return true;
        }

        void FreeBridge(Island from, Vector3 exit, Vector3 dir)
        {
            float len = Random.Range(tuning.gazeMinLength, tuning.gazeMaxLength);
            Vector3 start = exit;
            start.y = from.Top;
            Vector3 end = start + dir * len;
            // a plataforma no fim: 6×6, alinhada à grade
            Vector3 c = end + dir * 3f;
            c = new Vector3(Snap(c.x, 1f), start.y, Snap(c.z, 1f));
            var landing = AddIsland(c, new Vector2(3f, 3f), from.ring, IslandStyle.Landing, Random.Range(0, int.MaxValue));
            end = landing.EdgeExit(landing.Center, -dir, out _);
            end.y = start.y;
            var br = BuildBridge(start, end, from, landing);
            br.landing = landing;
            br.to = landing;
            BuildIsland(landing, end, false, Vector3.Distance(start, end) / tuning.bridgeSpeed);
        }

        Bridge BuildBridge(Vector3 start, Vector3 end, Island from, Island to)
        {
            var br = new Bridge { from = from, to = to, created = Time.time };
            var go = new GameObject("Bridge_" + bridges.Count);
            go.transform.SetParent(bridgesRoot, false);
            Vector3 flat = end - start;
            flat.y = 0f;
            float len = flat.magnitude;
            Vector3 dir = flat / Mathf.Max(0.001f, len);
            go.transform.SetPositionAndRotation(start, Quaternion.LookRotation(dir, Vector3.up));
            br.root = go.transform;

            const float width = 3.2f, thick = 0.6f;
            float dy = end.y - start.y;
            bool stairs = Mathf.Abs(dy) > 0.3f;
            float seg = stairs ? 0.8f : 2f;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / seg));
            seg = len / n;
            float slope = dy / Mathf.Max(0.01f, len);
            var asm = BlockAssembler.Get();
            for (int i = 0; i < n; i++)
            {
                float z0 = i * seg;
                float top = stairs ? slope * seg * (i + (dy > 0f ? 1 : 0)) : 0f;
                float h = stairs ? thick + Mathf.Abs(slope) * seg : thick;
                var b = AbyssKit.Block(br.root, new Vector3(0f, top - h * 0.5f, z0 + seg * 0.5f), new Vector3(width, h, seg),
                    Quaternion.identity, stairs ? AbyssKit.Pillar : AbyssKit.Slab, false, true, stairs ? "Step" : "Span");
                br.blocks.Add(b);
                float delay = (z0 + seg * 0.5f) / Mathf.Max(1f, tuning.bridgeSpeed);
                asm.Unfold(b, delay, 0.32f, (i / (stairs ? 2 : 1)) % AbyssSynth.ChimeNotes);
                // quilha embaixo a cada 2 vãos (desenho de ponte, sem colisão)
                if (!stairs && i % 2 == 1)
                {
                    var k = AbyssKit.Block(br.root, new Vector3(0f, -thick - 0.35f, z0 + seg * 0.5f), new Vector3(1.2f, 0.7f, seg * 1.6f),
                        Quaternion.identity, AbyssKit.Cream, false, false, "Keel");
                    br.blocks.Add(k);
                    asm.Grow(k, delay + 0.2f, 0.3f, Vector3.down * 1.5f);
                }
            }
            // um colisor só: chão plano ou rampa lisa por baixo dos degraus
            var colGo = new GameObject("Walk");
            colGo.transform.SetParent(br.root, false);
            float pitch = Mathf.Atan2(dy, len) * Mathf.Rad2Deg;
            colGo.transform.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
            float slant = Mathf.Sqrt(len * len + dy * dy);
            colGo.transform.localPosition = new Vector3(0f, dy * 0.5f, len * 0.5f) + colGo.transform.localRotation * new Vector3(0f, -thick * 0.5f, 0f);
            var bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, thick, slant + 0.4f);
            br.colliders.Add(bc);
            colliderBridge[bc] = br;
            Physics.SyncTransforms();

            bridges.Add(br);
            AbyssAudio.At(AbyssSfx.Slide, start, 0.5f, 1.2f, 60f);
            BridgeBuilt?.Invoke(start);
            TrimBridges();
            return br;
        }

        void TrimBridges()
        {
            var player = WrathPlayer.Instance;
            Vector3 p = player != null ? player.transform.position : Vector3.zero;
            while (bridges.Count > tuning.maxBridges)
            {
                Bridge oldest = null;
                foreach (var br in bridges)
                {
                    if (PlayerNear(br, p)) continue;
                    if (oldest == null || br.created < oldest.created) oldest = br;
                }
                if (oldest == null) break;
                DismantleBridge(oldest);
            }
        }

        bool PlayerNear(Bridge br, Vector3 p)
        {
            if (br.root == null) return false;
            Vector3 local = br.root.InverseTransformPoint(p);
            return Mathf.Abs(local.x) < 4f && local.z > -2f && local.z < 200f && Mathf.Abs(local.y) < 30f
                   || (br.landing != null && br.landing.Contains(p, 2f));
        }

        void DismantleBridge(Bridge br)
        {
            bridges.Remove(br);
            foreach (var c in br.colliders)
            {
                if (c == null) continue;
                colliderBridge.Remove(c);
                c.enabled = false;
            }
            var asm = BlockAssembler.Get();
            float maxZ = 0f;
            foreach (var b in br.blocks) if (b != null) maxZ = Mathf.Max(maxZ, b.localPosition.z);
            foreach (var b in br.blocks)
                if (b != null) asm.Shrink(b, (maxZ - b.localPosition.z) / 40f, 0.3f, true);
            if (br.root != null) Destroy(br.root.gameObject, maxZ / 40f + 0.6f);
            if (br.landing != null) DismantleIsland(br.landing);
        }

        public void DismantleIsland(Island isl)
        {
            if (isl == null || isl.root == null || isl == plaza) return;
            islands.Remove(isl);
            if (pendingCatch == isl) pendingCatch = null;
            foreach (var c in isl.colliders)
            {
                if (c == null) continue;
                colliderIsland.Remove(c);
                c.enabled = false;
            }
            var asm = BlockAssembler.Get();
            foreach (var b in isl.blocks)
                if (b != null) asm.Shrink(b, Random.Range(0f, 0.3f), 0.3f, true);
            Destroy(isl.root.gameObject, 0.8f);
        }

        // =====================================================================
        // Rede de segurança: cair = plataforma abaixo
        // =====================================================================

        void UpdateSafetyNet(WrathPlayer player, float dt)
        {
            var motor = player.Motor;
            var climb = ColossusClimbAndStamina.Instance;
            bool held = climb != null && (climb.IsGripping || climb.InFrame);
            Vector3 p = player.transform.position;
            if (motor.IsGrounded || held || motor.ExternalControl || player.Health.IsDead)
            {
                lastSafeY = p.y;
                fallTimer = 0f;
                return;
            }
            if (motor.Velocity.y < -1f) fallTimer += dt;
            if (pendingCatch != null)
            {
                // a ilha de resgate anterior ainda espera o jogador
                if (pendingCatch.root != null && pendingCatch.Top < p.y + 1f) return;
                pendingCatch = null;
            }
            float drop = lastSafeY - p.y;
            if (drop < tuning.catchDrop && fallTimer < tuning.catchFallTime) return;
            if (motor.Velocity.y > -1f) return;
            SpawnCatch(player);
        }

        void SpawnCatch(WrathPlayer player)
        {
            var motor = player.Motor;
            Vector3 p = player.transform.position;
            Vector3 v = motor.Velocity;
            float v0 = Mathf.Max(0f, -v.y);
            float depth = Mathf.Max(tuning.catchMinDepth, v0 * tuning.catchVelocityLead);
            float g = motor.gravity;
            float t = (-v0 + Mathf.Sqrt(v0 * v0 + 2f * g * depth)) / g;
            Vector3 h = new Vector3(v.x, 0f, v.z);
            Vector3 landing = p + h * t + Vector3.down * depth;

            // já tem chão (ilha, Colosso) no caminho? então não precisa
            if (Physics.SphereCast(p + Vector3.up * 0.5f, 0.35f, Vector3.down, out _, depth + 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (Physics.SphereCast(new Vector3(landing.x, p.y, landing.z), 0.35f, Vector3.down, out _, depth + 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;

            Vector3 c = new Vector3(landing.x, landing.y, landing.z);
            var isl = AddIsland(c, new Vector2(tuning.catchSize * 0.5f, tuning.catchSize * 0.5f), -1, IslandStyle.Catch, Random.Range(0, int.MaxValue));
            isl.isCatch = true;
            isl.surface = MovingSurface.Setup(isl.root.gameObject, null, false, true);
            isl.surface.airborneFollow = 0.6f;
            Physics.SyncTransforms();
            BuildIsland(isl, c);
            pendingCatch = isl;
            lastSafeY = c.y;
            fallTimer = 0f;
            AbyssAudio.At(AbyssSfx.Clack, c, 0.9f, 0.8f, 80f);
            AbyssAudio.Chime(c, 0, 0.8f);
            CatchSpawned?.Invoke(c);
            TrimCatchIslands(isl);
        }

        void TrimCatchIslands(Island keep)
        {
            int count = 0;
            foreach (var isl in islands) if (isl.isCatch) count++;
            while (count > tuning.maxCatchIslands)
            {
                Island oldest = null;
                foreach (var isl in islands)
                    if (isl.isCatch && isl != keep && isl != PlayerIsland && (oldest == null || isl.created < oldest.created)) oldest = isl;
                if (oldest == null) break;
                // leva junto as pontes que saem dela
                for (int i = bridges.Count - 1; i >= 0; i--)
                    if (bridges[i].from == oldest || bridges[i].to == oldest) DismantleBridge(bridges[i]);
                DismantleIsland(oldest);
                count--;
            }
        }

        void UpdateCatchIslands(float dt)
        {
            for (int i = islands.Count - 1; i >= 0; i--)
            {
                var isl = islands[i];
                if (!isl.isCatch || isl.root == null || isl.arrived) continue;
                if (isl.landedTime < 0f)
                {
                    if (PlayerIsland == isl) isl.landedTime = Time.time;
                    else if (Time.time - isl.created > 6f && isl == pendingCatch) { pendingCatch = null; }
                    continue;
                }
                if (isl.moveStart < 0f)
                {
                    if (Time.time - isl.landedTime < 0.6f) continue;
                    if (pendingCatch == isl) pendingCatch = null;
                    isl.moveStart = Time.time;
                    isl.moveFrom = isl.Center;
                    isl.moveTo = ReturnSpot(isl);
                    if ((isl.moveTo - isl.moveFrom).sqrMagnitude < 4f) { FinishCatch(isl); continue; }
                    AbyssAudio.At(AbyssSfx.Slide, isl.Center, 0.8f, 0.7f, 60f);
                }
                float k = (Time.time - isl.moveStart) / Mathf.Max(0.1f, tuning.catchRiseTime);
                isl.root.position = Vector3.LerpUnclamped(isl.moveFrom, isl.moveTo, AbyssKit.EaseInOut(Mathf.Clamp01(k)));
                if (k >= 1f) FinishCatch(isl);
            }
        }

        /// <summary>Para onde a ilha de resgate leva o jogador: altura da luta, a ≤ 18 m da ilha mais perto.</summary>
        Vector3 ReturnSpot(Island isl)
        {
            Vector3 c = isl.Center;
            var near = Nearest(c, true, isl);
            float y = tuning.combatHeight;
            if (near == null) return new Vector3(c.x, y, c.z);
            y = Mathf.Clamp(y, near.Top - 6f, near.Top + 6f);
            Vector3 edge = near.ClosestPoint(c);
            Vector3 away = c - edge;
            away.y = 0f;
            float gap = away.magnitude;
            const float maxGap = 18f;
            Vector3 target = c;
            if (gap > maxGap + isl.half.x) target = edge + away / Mathf.Max(0.01f, gap) * (maxGap + isl.half.x);
            target.y = near.Top + Mathf.Clamp(y - near.Top, -5f, 5f);
            return new Vector3(Snap(target.x, 1f), Snap(target.y, 0.4f), Snap(target.z, 1f));
        }

        void FinishCatch(Island isl)
        {
            isl.arrived = true;
            if (isl.bridged) return;
            isl.bridged = true;
            var near = Nearest(isl.Center, true, isl);
            if (near == null) return;
            Vector3 d = near.Center - isl.Center;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            d.Normalize();
            Vector3 exit = isl.EdgeExit(isl.Center, d, out _);
            if (!TryBridgeTo(isl, near, exit)) FreeBridge(isl, exit, d);
        }

        // =====================================================================
        // Sucção (buraco negro)
        // =====================================================================

        /// <summary>Tudo perde a gravidade e espirala para dentro do buraco negro (os blocos perto primeiro).</summary>
        public void BeginSuction(Vector3 hole)
        {
            if (sucking) return;
            sucking = true;
            holePos = hole;
            suckStart = Time.time;
            Frozen = true;
            BlockAssembler.Get().FinishAll();
            void Collect(List<Transform> blocks)
            {
                foreach (var b in blocks)
                {
                    if (b == null || !b.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(b.position, hole);
                    suck.Add(new SuckEntry
                    {
                        t = b,
                        start = b.position,
                        startRot = b.rotation,
                        startScale = b.lossyScale,
                        spin = Random.onUnitSphere * Random.Range(90f, 400f),
                        delay = Mathf.Clamp(d / 70f, 0f, 3.5f) + Random.Range(0f, 0.6f),
                    });
                    b.SetParent(transform, true);
                }
            }
            foreach (var isl in islands)
            {
                foreach (var c in isl.colliders) if (c != null) c.enabled = false;
                Collect(isl.blocks);
            }
            foreach (var isl in decor) Collect(isl.blocks);
            foreach (var br in bridges)
            {
                foreach (var c in br.colliders) if (c != null) c.enabled = false;
                Collect(br.blocks);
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

        /// <summary>Posição na espiral: gira em volta do buraco (eixo Y) e encolhe o raio; k = 0..1.</summary>
        static Vector3 SpiralPath(Vector3 start, Vector3 hole, float k, float turns)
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

            // espirais: blocos girando em hélice, alternando vermelho e petróleo
            redCount = tealCount = 0;
            float t = Time.time;
            for (int si = 0; si < spirals.Count; si++)
            {
                var s = spirals[si];
                int visible = Mathf.RoundToInt(s.count * (1f - 0.45f * Mathf.Clamp01(SpiralAbsorb)));
                for (int i = 0; i < visible; i++)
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
                    if (((i / 3) + si) % 2 == 0) redMatrices[redCount++] = m;
                    else tealMatrices[tealCount++] = m;
                }
            }
            for (int start = 0; start < redCount; start += 1023)
                Graphics.RenderMeshInstanced(redParams, cube, 0, redMatrices, Mathf.Min(1023, redCount - start), start);
            for (int start = 0; start < tealCount; start += 1023)
                Graphics.RenderMeshInstanced(tealParams, cube, 0, tealMatrices, Mathf.Min(1023, tealCount - start), start);
        }

        /// <summary>Um ponto numa espiral (de onde os blocos voam para formar o Colosso).</summary>
        public Vector3 SpiralPoint(System.Random r)
        {
            if (spirals.Count == 0) return Vector3.up * 80f;
            var s = spirals[r.Next(Mathf.Min(3, spirals.Count))];
            int i = r.Next(s.count);
            float ang = s.phase + i * s.step + Time.time * s.speed;
            Vector3 local = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * s.radius, (i - s.count * 0.5f) * s.rise, Mathf.Sin(ang * Mathf.Deg2Rad) * s.radius);
            return s.center + s.rot * local;
        }

        /// <summary>Monta tudo na hora (checkpoint: o mundo já existia antes da morte).</summary>
        public void AssembleAllInstant(Vector3 around)
        {
            float r2 = tuning.assembleRadius * tuning.assembleRadius;
            foreach (var isl in islands)
                if (!isl.built && !isl.isCatch && (isl.ClosestPoint(around) - around).sqrMagnitude <= r2)
                    BuildIsland(isl, around, true);
            Physics.SyncTransforms();
        }
    }
}
