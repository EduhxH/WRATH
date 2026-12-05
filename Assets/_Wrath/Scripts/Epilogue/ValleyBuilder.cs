using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Epilogue
{
    /// <summary>
    /// O vale do epílogo (referências 3-4), gerado em código quando a cena abre (mesma seed = mesmo vale):
    /// colinas verdes dos dois lados, trilha de terra com cerca rústica de madeira, riacho limpo com pedras de musgo
    /// (e um caminho de pedras para atravessar), árvores frondosas, samambaias, grama e flores, e o sol dourado baixo
    /// no fim do vale, que se abre e desce na direção dele.
    ///
    /// O vale segue uma curva suave (ValleyCenter); a trilha e o riacho correm lado a lado dentro dele. A malha do chão
    /// é uma grade que acompanha essa curva: fina (0,8 m) perto da trilha e do riacho, larga (até ~6 m) nas colinas.
    /// Tudo é mesclado por trecho (um draw call por material por trecho), com colisão no chão, nas pedras, nos troncos
    /// e na cerca, e paredes invisíveis nas cristas.
    ///
    /// Fora do Play, o menu de contexto "Construir prévia" monta o vale sem salvar nada na cena (para o level design).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class ValleyBuilder : MonoBehaviour
    {
        public static ValleyBuilder Instance { get; private set; }

        [Tooltip("Mesma seed = mesmo vale.")]
        public int seed = 1987;
        [Tooltip("Constrói sozinho no Awake (em jogo).")]
        public bool buildOnAwake = true;

        [Header("Tamanho (m)")]
        public float zStart = -50f;
        public float zEnd = 520f;
        [Tooltip("Meia largura do chão a partir do centro do vale (as colinas sobem até a crista da borda).")]
        public float halfWidth = 130f;
        [Tooltip("Paredes invisíveis a esta distância do centro do vale.")]
        public float wallDistance = 66f;
        [Tooltip("Onde o jogador acorda (z ao longo do vale), entre a trilha e o riacho.")]
        public float wakeZ = 6f;
        [Tooltip("Trechos do chão (malha + colisão) ao longo do vale.")]
        public int chunks = 4;

        [Header("Densidade")]
        public int treeCount = 150;
        public int fernCount = 900;
        public int grassCount = 6000;
        public int flowerPatches = 34;
        [Range(0f, 2f)] public float stoneDensity = 1f;

        [Header("Sol, céu e névoa")]
        [Tooltip("Direção PARA o sol. O céu (ValleySky), a luz e o lens flare usam a mesma.")]
        public Vector3 sunDirection = new Vector3(-0.55f, 0.16f, 0.83f);
        public Color sunColor = new Color(1f, 0.76f, 0.5f);
        public float sunIntensity = 2f;
        [Tooltip("Luz do céu nas faces de cima (os shaders do vale leem _ValleyAmbSky).")]
        public Color ambientSky = new Color(0.46f, 0.47f, 0.62f);
        [Tooltip("Luz rebatida do chão nas faces de baixo (_ValleyAmbGround).")]
        public Color ambientGround = new Color(0.34f, 0.27f, 0.17f);
        public Color fogColor = new Color(0.94f, 0.72f, 0.5f);
        public float fogStart = 50f;
        public float fogEnd = 680f;
        [Tooltip("Brilho dourado do lado do sol no ambiente SH (0 = só o céu em cima e o chão embaixo).")]
        public float ambientSunGlow = 0.22f;

        [Header("Raios de sol (PS2)")]
        [Tooltip("Cartões aditivos saindo das copas na direção da luz do sol baixo.")]
        public bool sunShafts = true;
        public int shaftCount = 36;
        [Tooltip("Só árvores até esta distância do centro do vale (onde se anda).")]
        public float shaftMaxDistance = 32f;

        [Header("Brisa")]
        public Vector2 windDirection = new Vector2(0.55f, 0.84f);
        [Tooltip("Quanto as pontas das folhas andam (m). O EpilogueAmbience faz as rajadas em cima disso.")]
        public float windStrength = 0.12f;
        public float windFrequency = 1.3f;

        // ---------------- resultado ----------------
        public bool Built { get; private set; }
        public Vector3 WakePoint { get; private set; }
        /// <summary>Para onde a trilha segue a partir do ponto de acordar (o fim do vale, o sol).</summary>
        public Vector3 WakeForward { get; private set; } = Vector3.forward;
        public Vector3 SunDirection => sunDirection.sqrMagnitude > 1e-6f ? sunDirection.normalized : Vector3.forward;
        public Light Sun { get; private set; }
        /// <summary>Pontos no meio do riacho, na superfície, a cada 4 m (o som da água segue o mais perto).</summary>
        public readonly List<Vector3> StreamPoints = new List<Vector3>();
        /// <summary>Topos das copas (os pássaros cantam daí).</summary>
        public readonly List<Vector3> TreeTops = new List<Vector3>();
        /// <summary>Copas como esferas (xyz centro, w raio): o lens flare some atrás delas.</summary>
        public readonly List<Vector4> Canopies = new List<Vector4>();

        public const float StreamStartZ = -12f;
        const float RowStep = 1f;
        const float FoliageCellSize = 40f;

        struct TreeSpec
        {
            public Vector3 basePos, crown, lean;
            public float height, radius, crownR, crownV;
            public int seed;
            public bool hero;
        }

        struct StoneSpot
        {
            public float x, z, r;
        }

        readonly List<TreeSpec> trees = new List<TreeSpec>();
        readonly List<StoneSpot> streamStones = new List<StoneSpot>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Vector2 o1, o2, o3, o4, o5;
        bool noiseReady;
        Transform root;

        // =====================================================================
        // Ciclo
        // =====================================================================

        void Awake()
        {
            Instance = this;
            if (buildOnAwake && Application.isPlaying && !Built) Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [ContextMenu("Construir prévia (não salva na cena)")]
        void BuildPreview() => Build();

        [ContextMenu("Limpar prévia")]
        void ClearPreview() => Clear();

        /// <summary>Monta o vale inteiro (apaga o anterior). Também aplica a luz, o céu, a névoa e a brisa.</summary>
        public void Build()
        {
            float t0 = Time.realtimeSinceStartup;
            Clear();
            InitNoise();
            var go = new GameObject("Generated");
            root = go.transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            ComputeWakePoint();
            PlaceTrees();
            BuildTerrain(Group("Terrain"));
            BuildTrees(Group("Trees"));
            if (sunShafts) BuildShafts(Group("SunShafts"));
            BuildStones(Group("Stones"));
            BuildStream(Group("Stream"));
            BuildFence(Group("Fence"));
            BuildFoliage(Group("Foliage"));
            BuildFarHills(Group("FarHills"));
            BuildWalls(Group("Walls"));
            ApplyLighting();

            if (!Application.isPlaying) MarkDontSave(root);
            Built = true;
            Debug.Log($"[ValleyBuilder] vale pronto em {(Time.realtimeSinceStartup - t0) * 1000f:0} ms: {trees.Count} árvores, {meshes.Count} malhas.");
        }

        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name != "Generated") continue;
                c.name = "Generated (old)";
                if (Application.isPlaying) Destroy(c.gameObject);
                else DestroyImmediate(c.gameObject);
            }
            foreach (var m in meshes)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            meshes.Clear();
            trees.Clear();
            streamStones.Clear();
            StreamPoints.Clear();
            TreeTops.Clear();
            Canopies.Clear();
            Built = false;
        }

        Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        /// <summary>Prévia no editor: fica na cena aberta (some ao fechá-la), mas nunca é salva.</summary>
        void MarkDontSave(Transform t)
        {
            const HideFlags Flags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            t.gameObject.hideFlags = Flags;
            for (int i = 0; i < t.childCount; i++) MarkDontSave(t.GetChild(i));
            if (t == root) foreach (var m in meshes) if (m != null) m.hideFlags = Flags;
        }

        // =====================================================================
        // Forma do vale
        // =====================================================================

        /// <summary>Centro do vale (x) em cada z: uma curva suave e larga.</summary>
        public static float ValleyCenter(float z) => 12f * Mathf.Sin(z / 70f) + 6f * Mathf.Sin(z / 31f + 1.3f);

        /// <summary>Meio da trilha de terra (à esquerda do centro).</summary>
        public static float PathX(float z) => ValleyCenter(z) - 4.5f + 1.5f * Mathf.Sin(z / 17f + 0.4f);

        /// <summary>Meio do riacho (à direita do centro).</summary>
        public static float StreamX(float z) => ValleyCenter(z) + 5.5f + 2.2f * Mathf.Sin(z / 23f + 2.1f);

        /// <summary>A cerca corre do lado da colina da trilha.</summary>
        public static float FenceX(float z) => PathX(z) - 1.85f;

        /// <summary>Chão liso do fundo do vale ao longo de z (a água segue ele): desce de leve até o sol, sobe atrás de quem acorda.</summary>
        public static float Floor(float z) =>
            -0.004f * z + 0.5f * Mathf.Sin(z / 53f + 0.7f) - 7f * Smooth(370f, 520f, z) + 18f * Smooth(-4f, -40f, z);

        /// <summary>Altura da superfície do riacho.</summary>
        public static float WaterLevel(float z) => Floor(z) - 0.45f;

        /// <summary>Altura do chão (o leito do riacho incluso).</summary>
        public float GroundHeight(float x, float z)
        {
            if (!noiseReady) InitNoise();
            float c = ValleyCenter(z);
            float d = Mathf.Abs(x - c);
            float ds = Mathf.Abs(x - StreamX(z));
            float dp = Mathf.Abs(x - PathX(z));
            float floor = Floor(z);
            float n1 = Fbm(x * 0.035f, z * 0.035f, 3, o1);
            float n2 = Fbm(x * 0.011f, z * 0.011f, 3, o2);
            float n3 = Fbm(x * 0.09f, z * 0.09f, 2, o3);
            float far = Smooth(370f, 520f, z);
            float back = Smooth(-4f, -40f, z);

            // ondulação do fundo, mais calma perto do riacho e na trilha
            float att = Smooth(3.4f, 9f, ds) * Mathf.Lerp(0.35f, 1f, Smooth(1.2f, 4f, dp));
            float h = floor + (n1 - 0.5f) * 3.2f * att;
            h += Smooth(16f, 78f, d) * (20f + 18f * n2) * (1f - 0.6f * far);   // colinas dos dois lados
            h += Smooth(100f, 130f, d) * 22f;                                   // crista na borda (esconde o fim da malha)
            h += (n3 - 0.5f) * 2.2f * Smooth(10f, 40f, d);                     // calombos nas encostas
            h += back * 12f * (n2 - 0.35f) * Smooth(4f, 12f, ds);              // morro de trás, irregular
            h -= 0.07f * (1f - Smooth(0.9f, 1.6f, dp));                        // trilha gasta

            // leito do riacho
            float sE = Smooth(-17f, -9f, z);
            if (sE > 0f && ds < 3.6f)
            {
                float w = floor - 0.45f;
                float s = Mathf.Clamp01(ds / 2.2f);
                float channel = w - 0.62f * (1f - s * s);
                float carved = Mathf.Lerp(channel, h, Smooth(2.2f, 3.6f, ds));
                h = Mathf.Lerp(h, carved, sE);
            }
            return h;
        }

        public Vector3 OnGround(float x, float z) => new Vector3(x, GroundHeight(x, z), z);

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        void InitNoise()
        {
            var r = new System.Random(seed);
            Vector2 Off() => new Vector2((float)r.NextDouble() * 900f + 50f, (float)r.NextDouble() * 900f + 50f);
            o1 = Off();
            o2 = Off();
            o3 = Off();
            o4 = Off();
            o5 = Off();
            noiseReady = true;
        }

        static float Fbm(float x, float z, int octaves, Vector2 off)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x + off.x + i * 13.7f, z + off.y - i * 7.3f);
                norm += amp;
                amp *= 0.5f;
                x *= 2.07f;
                z *= 2.07f;
            }
            return sum / norm;
        }

        static float R01(System.Random r) => (float)r.NextDouble();
        static float Range(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        static Vector3 RandomDir(System.Random r)
        {
            float y = Range(r, -1f, 1f);
            float a = Range(r, 0f, Mathf.PI * 2f);
            float s = Mathf.Sqrt(1f - y * y);
            return new Vector3(s * Mathf.Cos(a), y, s * Mathf.Sin(a));
        }

        static float Flat(float x, float z, Vector3 p)
        {
            float dx = x - p.x, dz = z - p.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        int PropChunk(float z) => Mathf.Clamp(Mathf.FloorToInt((z - zStart) / ((zEnd - zStart) / Mathf.Max(1, chunks))), 0, Mathf.Max(1, chunks) - 1);
        int FoliageCell(float z) => Mathf.Max(0, Mathf.FloorToInt((z - zStart) / FoliageCellSize));

        static MeshBatch Batch(Dictionary<int, MeshBatch> map, int key)
        {
            if (!map.TryGetValue(key, out var b)) map[key] = b = new MeshBatch();
            return b;
        }

        // =====================================================================
        // Ponto de acordar
        // =====================================================================

        /// <summary>Calcula só o ponto de acordar (o construtor da cena usa para pôr o Spawn_Start sem gerar o vale).</summary>
        public void ComputeWakePoint()
        {
            if (!noiseReady) InitNoise();
            float z = wakeZ;
            float x = Mathf.Lerp(PathX(z), StreamX(z), 0.5f);   // na grama entre a trilha e o riacho
            WakePoint = OnGround(x, z);
            WakeForward = new Vector3(PathX(z + 4f) - PathX(z - 4f), 0f, 8f).normalized;
        }

        // =====================================================================
        // Chão
        // =====================================================================

        void BuildTerrain(Transform parent)
        {
            // colunas (distância ao centro do vale): 0,8 m perto da trilha e do riacho, abrindo nas colinas
            var side = new List<float>();
            float u = 0f;
            while (u < halfWidth - 0.01f)
            {
                float step = u < 12f ? 0.8f : 0.8f + (u - 12f) * 0.045f;
                u = Mathf.Min(halfWidth, u + step);
                side.Add(u);
            }
            int half = side.Count;
            int nu = half * 2 + 1;
            var cols = new float[nu];
            for (int i = 0; i < half; i++)
            {
                cols[half - 1 - i] = -side[i];
                cols[half + 1 + i] = side[i];
            }
            cols[half] = 0f;

            int nz = Mathf.CeilToInt((zEnd - zStart) / RowStep) + 1;
            var P = new Vector3[nu * nz];
            var C = new Color[nu * nz];
            for (int j = 0; j < nz; j++)
            {
                float z = zStart + j * RowStep;
                float c = ValleyCenter(z), px = PathX(z), sx = StreamX(z);
                for (int i = 0; i < nu; i++)
                {
                    float x = c + cols[i];
                    P[j * nu + i] = new Vector3(x, GroundHeight(x, z), z);
                    C[j * nu + i] = GroundColor(x, z, c, px, sx);
                }
            }
            ShadeUnderTrees(P, C, nu, nz);

            int n = Mathf.Max(1, chunks);
            int chunkRows = Mathf.CeilToInt((nz - 1) / (float)n);
            for (int ch = 0; ch < n; ch++)
            {
                int j0 = ch * chunkRows, j1 = Mathf.Min(nz - 1, j0 + chunkRows);
                if (j1 <= j0) break;
                var b = new MeshBatch();
                for (int j = j0; j <= j1; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        // normal pela grade inteira: sem costura entre os trechos
                        Vector3 tu = P[j * nu + Mathf.Min(i + 1, nu - 1)] - P[j * nu + Mathf.Max(i - 1, 0)];
                        Vector3 tz = P[Mathf.Min(j + 1, nz - 1) * nu + i] - P[Mathf.Max(j - 1, 0) * nu + i];
                        b.Vertex(P[j * nu + i], Vector3.Cross(tz, tu).normalized, C[j * nu + i], Vector2.zero);
                    }
                for (int j = 0; j < j1 - j0; j++)
                    for (int i = 0; i < nu - 1; i++)
                    {
                        int a = j * nu + i, right = a + 1, up = a + nu, diag = up + 1;
                        b.Tri(a, up, diag);
                        b.Tri(a, diag, right);
                    }
                var mesh = b.ToMesh("Valley_Terrain_" + ch);
                var go = MakeRenderer(parent, "Terrain_" + ch, mesh, ValleyKit.Mat(ValleyKit.Terrain), ShadowCastingMode.On);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        /// <summary>Cor de vértice do chão: r = terra (trilha, barro da margem, falhas nas colinas), g = margem úmida, a = oclusão.</summary>
        Color GroundColor(float x, float z, float c, float px, float sx)
        {
            float dp = Mathf.Abs(x - px), ds = Mathf.Abs(x - sx), d = Mathf.Abs(x - c);
            float edge = (Mathf.PerlinNoise(x * 0.55f + o5.x, z * 0.55f + o5.y) - 0.5f) * 0.9f;
            float sE = Smooth(-17f, -9f, z);
            float dirt = 1f - Smooth(0.75f, 1.7f, dp + edge);
            dirt = Mathf.Max(dirt, 0.4f * (1f - Smooth(2.1f, 3f, ds + edge * 0.5f)) * sE);
            float bare = Smooth(0.66f, 0.76f, Mathf.PerlinNoise(x * 0.05f + o4.y, z * 0.05f + o4.x)) * Smooth(20f, 40f, d);
            dirt = Mathf.Max(dirt, 0.55f * bare);
            float wet = (1f - Smooth(2.3f, 4.8f, ds + edge)) * sE;
            float ao = 1f - 0.32f * (1f - Smooth(0.4f, 2.3f, ds)) * sE;
            return new Color(dirt, wet, 0f, ao);
        }

        /// <summary>Escurece o chão debaixo das copas (oclusão na cor de vértice).</summary>
        void ShadeUnderTrees(Vector3[] P, Color[] C, int nu, int nz)
        {
            foreach (var t in trees)
            {
                float reach = t.crownR * 1.15f;
                int j0 = Mathf.Max(0, Mathf.FloorToInt((t.basePos.z - reach - zStart) / RowStep));
                int j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((t.basePos.z + reach - zStart) / RowStep));
                for (int j = j0; j <= j1; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int k = j * nu + i;
                        float dx = P[k].x - t.basePos.x;
                        if (dx > reach || dx < -reach) continue;
                        float dist = Flat(P[k].x, P[k].z, t.basePos);
                        if (dist > reach) continue;
                        C[k].a *= Mathf.Lerp(0.62f, 1f, Smooth(t.radius * 1.5f, reach, dist));
                    }
            }
        }

        // =====================================================================
        // Árvores
        // =====================================================================

        void PlaceTrees()
        {
            trees.Clear();
            var r = new System.Random(seed * 7 + 1);
            // a árvore grande atrás da cabeça de quem acorda: a copa emoldura o céu na primeira imagem
            AddTree(new Vector3(WakePoint.x + 1.2f, 0f, WakePoint.z - 5.8f), 12.5f, 0.55f, 5.4f, r, true);
            int tries = 0;
            while (trees.Count < treeCount && tries < treeCount * 80)
            {
                tries++;
                float z = Mathf.Lerp(zStart + 6f, zEnd - 16f, R01(r));
                float sideSign = R01(r) < 0.5f ? -1f : 1f;
                float uAbs = R01(r) < 0.75f ? Mathf.Lerp(5f, 40f, Mathf.Pow(R01(r), 0.85f)) : Mathf.Lerp(40f, wallDistance - 4f, R01(r));
                float x = ValleyCenter(z) + sideSign * uAbs;
                // bosques: o ruído junta as árvores em grupos e deixa clareiras
                float dens = Mathf.PerlinNoise(x * 0.022f + o4.x, z * 0.022f + o4.y);
                if (R01(r) > Smooth(0.32f, 0.62f, dens) + 0.06f) continue;
                if (Mathf.Abs(x - PathX(z)) < 3.4f || Mathf.Abs(x - StreamX(z)) < 4.4f) continue;
                if (Mathf.Abs(x - FenceX(z)) < 1.4f) continue;
                if (Flat(x, z, WakePoint) < 9f) continue;
                if (TooClose(x, z, 6.5f)) continue;
                float h = Mathf.Lerp(6.5f, 10f, R01(r));
                float crown = Mathf.Clamp(h * 0.4f + (R01(r) - 0.5f) * 0.9f, 2.5f, 4.4f);
                AddTree(new Vector3(x, 0f, z), h, Mathf.Lerp(0.22f, 0.36f, R01(r)) * h / 8f, crown, r, false);
            }
        }

        bool TooClose(float x, float z, float minDist)
        {
            foreach (var t in trees)
                if (Flat(x, z, t.basePos) < minDist) return true;
            return false;
        }

        void AddTree(Vector3 p, float height, float trunkR, float crownR, System.Random r, bool hero)
        {
            p.y = GroundHeight(p.x, p.z);
            float leanAngle = hero ? 3f : Mathf.Lerp(0f, 7f, R01(r));
            Vector3 lean = Quaternion.Euler(0f, R01(r) * 360f, 0f) * Vector3.forward * Mathf.Tan(leanAngle * Mathf.Deg2Rad);
            float cy = height * 0.72f;
            trees.Add(new TreeSpec
            {
                basePos = p,
                height = height,
                radius = trunkR,
                crownR = crownR,
                crownV = crownR * 0.8f,
                crown = p + Vector3.up * cy + lean * cy,
                lean = lean,
                seed = r.Next(),
                hero = hero,
            });
        }

        void BuildTrees(Transform parent)
        {
            var bark = new Dictionary<int, MeshBatch>();
            var leaves = new Dictionary<int, MeshBatch>();
            var colliders = new GameObject("TrunkColliders").transform;
            colliders.SetParent(parent, false);
            foreach (var t in trees)
            {
                var r = new System.Random(t.seed);
                BuildTrunk(Batch(bark, PropChunk(t.basePos.z)), t, r);
                BuildCrown(Batch(leaves, FoliageCell(t.basePos.z)), t, r);

                var go = new GameObject("Trunk");
                go.transform.SetParent(colliders, false);
                go.transform.SetPositionAndRotation(t.basePos, Quaternion.FromToRotation(Vector3.up, (Vector3.up + t.lean).normalized));
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = t.radius * 1.15f;
                cap.height = t.height * 0.62f;
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);

                Canopies.Add(new Vector4(t.crown.x, t.crown.y, t.crown.z, t.crownR * 0.92f));
                TreeTops.Add(t.crown + Vector3.up * t.crownV * 0.75f);
            }
            Flush(bark, parent, "Bark", ValleyKit.Bark, ShadowCastingMode.On, false);
            Flush(leaves, parent, "Leaves", ValleyKit.Leaves, ShadowCastingMode.On, false);
        }

        void BuildTrunk(MeshBatch b, TreeSpec t, System.Random r)
        {
            const int Rings = 7;
            var centers = new List<Vector3>(Rings + 1);
            var radii = new List<float>(Rings + 1);
            var ao = new List<float>(Rings + 1);
            float top = t.height * 0.86f;
            float crownBottom = t.crown.y - t.crownV - t.basePos.y;
            Vector3 wobble = new Vector3(Range(r, -1f, 1f), 0f, Range(r, -1f, 1f)) * 0.25f;
            for (int k = 0; k <= Rings; k++)
            {
                float f = (float)k / Rings;
                float y = Mathf.Lerp(-0.4f, top, f);
                centers.Add(t.basePos + Vector3.up * y + t.lean * Mathf.Max(0f, y) + wobble * Mathf.Sin(f * Mathf.PI));
                float rad = t.radius * Mathf.Lerp(1f, 0.38f, f);
                if (k == 0) rad *= 1.5f;          // raízes alargando a base
                else if (k == 1) rad *= 1.18f;
                radii.Add(rad);
                ao.Add(Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((y + 0.2f) / 1.8f)) * Mathf.Lerp(1f, 0.7f, Smooth(crownBottom, top, y)));
            }
            Color tint = Color.Lerp(new Color(0.86f, 0.8f, 0.74f), new Color(1f, 0.95f, 0.88f), R01(r));
            Tube(b, centers, radii, ao, 7, tint, false, false);

            // galhos: saem do tronco e somem dentro da copa
            int branches = t.hero ? 6 : r.Next(2, 5);
            for (int i = 0; i < branches; i++)
            {
                int k = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(0.5f, 0.78f, R01(r)) * Rings), 1, Rings - 1);
                Vector3 s = centers[k];
                Vector3 dir = Quaternion.Euler(-Mathf.Lerp(25f, 55f, R01(r)), R01(r) * 360f, 0f) * Vector3.forward;
                Vector3 e = s + dir * t.crownR * Mathf.Lerp(0.55f, 0.85f, R01(r));
                Vector3 m = Vector3.Lerp(s, e, 0.5f) + Vector3.up * 0.25f;
                float br = radii[k] * 0.42f;
                Tube(b, new List<Vector3> { s, m, e }, new List<float> { br, br * 0.65f, br * 0.25f },
                    new List<float> { 0.8f, 0.75f, 0.7f }, 5, tint, false, true);
            }
        }

        /// <summary>Copa: tufos de 3 cartões cruzados espalhados num elipsoide, com normal esférica (sombreia como uma bola de folhas).</summary>
        void BuildCrown(MeshBatch b, TreeSpec t, System.Random r)
        {
            int clumps = t.hero ? 20 : r.Next(8, 13);
            for (int i = 0; i < clumps; i++)
            {
                Vector3 d = RandomDir(r);
                d.y = d.y * 0.75f + 0.2f;
                d.Normalize();
                float dist = Mathf.Lerp(0.3f, 0.78f, R01(r));
                Vector3 cc = t.crown + new Vector3(d.x * t.crownR, d.y * t.crownV, d.z * t.crownR) * dist;
                float size = t.crownR * Mathf.Lerp(0.62f, 0.85f, R01(r));
                Quaternion q = Quaternion.Euler(R01(r) * 360f, R01(r) * 360f, R01(r) * 360f);
                float tint = R01(r);
                for (int k = 0; k < 3; k++)
                {
                    Vector3 ax = q * (k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward) * size;
                    Vector3 ay = q * (k == 0 ? Vector3.up : k == 1 ? Vector3.forward : Vector3.right) * size;
                    int v0 = CrownVertex(b, t, cc - ax - ay, new Vector2(0f, 0f), tint);
                    int v1 = CrownVertex(b, t, cc + ax - ay, new Vector2(1f, 0f), tint);
                    int v2 = CrownVertex(b, t, cc + ax + ay, new Vector2(1f, 1f), tint);
                    int v3 = CrownVertex(b, t, cc - ax + ay, new Vector2(0f, 1f), tint);
                    b.Quad(v0, v3, v2, v1);   // dupla face no shader (Cull Off)
                }
            }
        }

        static int CrownVertex(MeshBatch b, TreeSpec t, Vector3 p, Vector2 uv, float tint)
        {
            Vector3 rel = p - t.crown;
            Vector3 n = new Vector3(rel.x / t.crownR, rel.y / t.crownV, rel.z / t.crownR);
            n = n.sqrMagnitude > 1e-4f ? n.normalized : Vector3.up;
            float sway = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01((p.y - (t.crown.y - t.crownV)) / (2f * t.crownV)));
            float ao = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(n.y * 0.5f + 0.5f)) * Mathf.Lerp(0.78f, 1f, Mathf.Clamp01(rel.magnitude / t.crownR));
            return b.Vertex(p, n, new Color(sway, tint, 0f, ao), uv);
        }

        /// <summary>
        /// Tubo afinando por uma linha de centros (tronco, galho, mourão, travessa). Cor: rgb = tom, a = oclusão por anel.
        /// O sentido dos triângulos é conferido no primeiro anel: as faces apontam sempre para fora.
        /// </summary>
        static void Tube(MeshBatch b, List<Vector3> centers, List<float> radii, List<float> ao, int sides, Color tint, bool capStart, bool capEnd)
        {
            int rings = centers.Count;
            if (rings < 2) return;
            int start = b.Count;
            Vector3 prevP1 = Vector3.zero;
            for (int k = 0; k < rings; k++)
            {
                Vector3 axis = (k < rings - 1 ? centers[k + 1] - centers[k] : centers[k] - centers[k - 1]).normalized;
                Vector3 p1 = k == 0 ? Vector3.zero : Vector3.ProjectOnPlane(prevP1, axis);   // transporte paralelo: sem torcer
                p1 = p1.sqrMagnitude > 1e-6f ? p1.normalized : Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 p2 = Vector3.Cross(axis, p1);
                prevP1 = p1;
                var col = new Color(tint.r, tint.g, tint.b, ao[k]);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vector3 n = p1 * Mathf.Cos(a) + p2 * Mathf.Sin(a);
                    b.Vertex(centers[k] + n * radii[k], n, col, Vector2.zero);
                }
            }
            Vector3 A = b.Positions[start], B = b.Positions[start + 1], C = b.Positions[start + sides], D = b.Positions[start + sides + 1];
            bool flip = Vector3.Dot(Vector3.Cross(C - A, D - A), A - centers[0]) < 0f;
            for (int k = 0; k < rings - 1; k++)
                for (int s = 0; s < sides; s++)
                {
                    int i0 = start + k * sides + s, i1 = start + k * sides + (s + 1) % sides;
                    int i2 = i0 + sides, i3 = i1 + sides;
                    if (!flip) { b.Tri(i0, i2, i3); b.Tri(i0, i3, i1); }
                    else { b.Tri(i0, i3, i2); b.Tri(i0, i1, i3); }
                }
            if (capEnd) Cap(b, start + (rings - 1) * sides, sides, centers[rings - 1], (centers[rings - 1] - centers[rings - 2]).normalized, tint, ao[rings - 1]);
            if (capStart) Cap(b, start, sides, centers[0], (centers[0] - centers[1]).normalized, tint, ao[0]);
        }

        /// <summary>Tampa um anel com um leque virado para 'outward'.</summary>
        static void Cap(MeshBatch b, int ring, int sides, Vector3 center, Vector3 outward, Color tint, float ao)
        {
            var col = new Color(tint.r, tint.g, tint.b, ao);
            int c = b.Vertex(center, outward, col, Vector2.zero);
            var verts = new int[sides];
            for (int s = 0; s < sides; s++) verts[s] = b.Vertex(b.Positions[ring + s], outward, col, Vector2.zero);
            bool flip = Vector3.Dot(Vector3.Cross(b.Positions[verts[0]] - center, b.Positions[verts[1]] - center), outward) < 0f;
            for (int s = 0; s < sides; s++)
            {
                int i0 = verts[s], i1 = verts[(s + 1) % sides];
                if (!flip) b.Tri(c, i0, i1); else b.Tri(c, i1, i0);
            }
        }

        // =====================================================================
        // Pedras
        // =====================================================================

        static List<Vector3> ico1, ico2;
        static List<int> icoTris1, icoTris2;

        static void EnsureIcospheres()
        {
            if (ico1 != null) return;
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            Subdivide(v, ref f);
            ico1 = new List<Vector3>(v);
            icoTris1 = Outward(ico1, f);
            Subdivide(v, ref f);
            ico2 = v;
            icoTris2 = Outward(ico2, f);
        }

        static void Subdivide(List<Vector3> v, ref List<int> f)
        {
            var cache = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (cache.TryGetValue(key, out int m)) return m;
                v.Add(((v[a] + v[b]) * 0.5f).normalized);
                cache[key] = v.Count - 1;
                return v.Count - 1;
            }
            var nf = new List<int>(f.Count * 4);
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                nf.Add(a); nf.Add(ab); nf.Add(ca);
                nf.Add(b); nf.Add(bc); nf.Add(ab);
                nf.Add(c); nf.Add(ca); nf.Add(bc);
                nf.Add(ab); nf.Add(bc); nf.Add(ca);
            }
            f = nf;
        }

        /// <summary>Garante que cada triângulo aponta para fora (horário visto de fora, como o Unity quer).</summary>
        static List<int> Outward(List<Vector3> v, List<int> f)
        {
            var o = new List<int>(f);
            for (int i = 0; i < o.Count; i += 3)
            {
                Vector3 a = v[o[i]], b = v[o[i + 1]], c = v[o[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
                {
                    int tmp = o[i + 1];
                    o[i + 1] = o[i + 2];
                    o[i + 2] = tmp;
                }
            }
            return o;
        }

        static void Stone(MeshBatch b, Vector3 center, Vector3 scale, System.Random r, Color tint, bool fine)
        {
            EnsureIcospheres();
            var verts = fine ? ico2 : ico1;
            var tris = fine ? icoTris2 : icoTris1;
            Quaternion q = Quaternion.Euler(Range(r, -10f, 10f), R01(r) * 360f, Range(r, -10f, 10f));
            float s1 = R01(r) * 50f, s2 = R01(r) * 50f;
            var local = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 d = verts[i];
                float k = 0.78f + 0.4f * Mathf.PerlinNoise(d.x * 1.6f + s1, d.z * 1.6f + d.y * 0.9f + s2);
                if (d.y < 0f) k *= 1f + d.y * 0.15f;
                local[i] = Vector3.Scale(d * k, scale);
            }
            var nrm = new Vector3[local.Length];
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], bb = tris[i + 1], c = tris[i + 2];
                Vector3 fn = Vector3.Cross(local[bb] - local[a], local[c] - local[a]);
                nrm[a] += fn;
                nrm[bb] += fn;
                nrm[c] += fn;
            }
            int start = b.Count;
            for (int i = 0; i < local.Length; i++)
            {
                float ao = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((verts[i].y + 0.45f) / 1.1f));
                b.Vertex(center + q * local[i], q * nrm[i].normalized, new Color(tint.r, tint.g, tint.b, ao), Vector2.zero);
            }
            for (int i = 0; i < tris.Count; i += 3) b.Tri(start + tris[i], start + tris[i + 1], start + tris[i + 2]);
        }

        static Color StoneTint(System.Random r)
        {
            float k = R01(r);
            if (k < 0.45f) return Color.Lerp(new Color(0.88f, 0.88f, 0.86f), new Color(0.96f, 0.95f, 0.92f), R01(r));
            if (k < 0.8f) return Color.Lerp(new Color(0.8f, 0.87f, 0.75f), new Color(0.9f, 0.93f, 0.84f), R01(r));
            return Color.Lerp(new Color(0.94f, 0.88f, 0.8f), new Color(1f, 0.94f, 0.86f), R01(r));
        }

        void BuildStones(Transform parent)
        {
            var r = new System.Random(seed * 13 + 5);
            var map = new Dictionary<int, MeshBatch>();
            streamStones.Clear();
            int Count(int n) => Mathf.RoundToInt(n * stoneDensity);

            // nascente: pedras grandes de onde o riacho brota
            float zs = StreamStartZ - 1f;
            Vector3 spring = new Vector3(StreamX(zs), 0f, zs);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-150f, 150f, i / 6f) * Mathf.Deg2Rad;
                float rad = Range(r, 1.1f, 2f);
                float dist = Range(r, 2.4f, 3.6f);
                float x = spring.x + Mathf.Sin(a) * dist, z = spring.z - Mathf.Cos(a) * dist;
                Vector3 p = OnGround(x, z) - Vector3.up * rad * 0.35f;
                Stone(Batch(map, PropChunk(z)), p, new Vector3(rad * 1.1f, rad * 0.8f, rad), r, StoneTint(r), true);
            }

            // dentro do riacho (a água espuma em volta)
            for (int i = 0; i < Count(42); i++)
            {
                float z = Range(r, -6f, zEnd - 20f);
                float x = StreamX(z) + Range(r, -1.9f, 1.9f);
                float rad = Range(r, 0.25f, 0.6f);
                Vector3 p = new Vector3(x, WaterLevel(z) - 0.1f, z);
                Stone(Batch(map, PropChunk(z)), p, new Vector3(rad * 1.15f, rad * 0.55f, rad), r, StoneTint(r), false);
                streamStones.Add(new StoneSpot { x = x, z = z, r = rad });
            }

            // caminhos de pedra para atravessar: um logo à frente de quem acorda, outro no meio do vale
            foreach (float zc in new[] { WakePoint.z + 11f, 228f })
            {
                for (int k = 0; k < 5; k++)
                {
                    float z = zc + Range(r, -0.3f, 0.3f);
                    float x = StreamX(z) + Mathf.Lerp(-2.3f, 2.3f, k / 4f) + Range(r, -0.15f, 0.15f);
                    float rad = Range(r, 0.42f, 0.5f);
                    float sy = rad * 0.42f;
                    Vector3 p = new Vector3(x, WaterLevel(z) + 0.12f - sy, z);
                    Stone(Batch(map, PropChunk(z)), p, new Vector3(rad * 1.1f, sy, rad), r, StoneTint(r), false);
                    streamStones.Add(new StoneSpot { x = x, z = z, r = rad });
                }
            }

            // margens
            for (int i = 0; i < Count(55); i++)
            {
                float z = Range(r, -8f, zEnd - 12f);
                float x = StreamX(z) + (R01(r) < 0.5f ? -1f : 1f) * Range(r, 2.3f, 4.5f);
                if (Flat(x, z, WakePoint) < 2.5f) continue;
                float rad = Range(r, 0.22f, 0.75f);
                Vector3 p = OnGround(x, z) - Vector3.up * rad * 0.35f;
                Stone(Batch(map, PropChunk(z)), p, new Vector3(rad, rad * 0.65f, rad * 0.9f), r, StoneTint(r), rad > 0.6f);
            }

            // beira da trilha
            for (int i = 0; i < Count(22); i++)
            {
                float z = Range(r, -10f, zEnd - 30f);
                float x = PathX(z) + (R01(r) < 0.6f ? 1f : -1f) * Range(r, 1.5f, 3.3f);
                if (Mathf.Abs(x - FenceX(z)) < 0.5f || Flat(x, z, WakePoint) < 2.5f) continue;
                float rad = Range(r, 0.15f, 0.4f);
                Vector3 p = OnGround(x, z) - Vector3.up * rad * 0.3f;
                Stone(Batch(map, PropChunk(z)), p, new Vector3(rad, rad * 0.6f, rad * 0.85f), r, StoneTint(r), false);
            }

            // pedregulhos nas encostas
            for (int i = 0; i < Count(24); i++)
            {
                float z = Range(r, zStart + 10f, zEnd - 20f);
                float x = ValleyCenter(z) + (R01(r) < 0.5f ? -1f : 1f) * Range(r, 14f, wallDistance);
                if (TooClose(x, z, 3f)) continue;
                float rad = Range(r, 0.9f, 2.6f);
                Vector3 p = OnGround(x, z) - Vector3.up * rad * 0.45f;
                Stone(Batch(map, PropChunk(z)), p, new Vector3(rad * 1.2f, rad * 0.75f, rad), r, StoneTint(r), true);
            }

            Flush(map, parent, "Stones", ValleyKit.Stone, ShadowCastingMode.On, true);
        }

        // =====================================================================
        // Riacho
        // =====================================================================

        void BuildStream(Transform parent)
        {
            StreamPoints.Clear();
            var map = new Dictionary<int, MeshBatch>();
            const int Across = 6;
            const float HalfWidth = 2.55f;
            var prevPos = new Vector3[Across + 1];
            var prevCol = new Color[Across + 1];
            var curPos = new Vector3[Across + 1];
            var curCol = new Color[Across + 1];
            float len = 0f, prevLen = 0f;
            bool havePrev = false;
            Vector3 prevCenter = Vector3.zero;
            for (float z = StreamStartZ; z <= zEnd + 0.01f; z += 1f)
            {
                float cx = StreamX(z);
                float w = WaterLevel(z);
                Vector3 center = new Vector3(cx, w, z);
                if (havePrev) len += Vector3.Distance(center, prevCenter);
                Vector3 tangent = new Vector3(StreamX(z + 0.5f) - StreamX(z - 0.5f), 0f, 1f).normalized;
                Vector3 side = new Vector3(tangent.z, 0f, -tangent.x);
                float steep = Mathf.Clamp01(Mathf.Abs(WaterLevel(z + 1f) - WaterLevel(z - 1f)) * 4f);
                for (int k = 0; k <= Across; k++)
                {
                    float v = (float)k / Across;
                    Vector3 p = center + side * Mathf.Lerp(-HalfWidth, HalfWidth, v);
                    float depth = Mathf.Clamp01((w - GroundHeight(p.x, p.z)) / 0.62f);
                    float foam = steep;
                    foreach (var s in streamStones)
                    {
                        float dz = p.z - s.z;
                        if (dz > 2f || dz < -2f) continue;
                        float d = Flat(p.x, p.z, new Vector3(s.x, 0f, s.z));
                        float reach = s.r + 0.6f;
                        if (d < reach) foam += (1f - d / reach) * 0.9f;
                    }
                    curPos[k] = p;
                    curCol[k] = new Color(0f, Mathf.Clamp01(foam), 0f, depth);
                }
                if (havePrev)
                {
                    var b = Batch(map, PropChunk(z - 0.5f));
                    int baseIdx = b.Count;
                    for (int k = 0; k <= Across; k++)
                        b.Vertex(prevPos[k], Vector3.up, prevCol[k], new Vector2(prevLen, (float)k / Across));
                    for (int k = 0; k <= Across; k++)
                        b.Vertex(curPos[k], Vector3.up, curCol[k], new Vector2(len, (float)k / Across));
                    for (int k = 0; k < Across; k++)
                    {
                        int a = baseIdx + k, right = a + 1, up = baseIdx + Across + 1 + k, diag = up + 1;
                        b.Tri(a, up, diag);
                        b.Tri(a, diag, right);
                    }
                }
                if (Mathf.Repeat(z - StreamStartZ, 4f) < 0.5f) StreamPoints.Add(center + Vector3.up * 0.1f);
                System.Array.Copy(curPos, prevPos, curPos.Length);
                System.Array.Copy(curCol, prevCol, curCol.Length);
                prevCenter = center;
                prevLen = len;
                havePrev = true;
            }
            Flush(map, parent, "Water", ValleyKit.Water, ShadowCastingMode.Off, false);
        }

        // =====================================================================
        // Cerca rústica
        // =====================================================================

        void BuildFence(Transform parent)
        {
            var r = new System.Random(seed * 17 + 3);
            var map = new Dictionary<int, MeshBatch>();
            var colliders = new GameObject("FenceColliders").transform;
            colliders.SetParent(parent, false);

            var posts = new List<Vector3>();
            float z = -16f;
            while (z < zEnd - 45f)
            {
                posts.Add(OnGround(FenceX(z), z));
                float slope = FenceX(z + 0.5f) - FenceX(z - 0.5f);
                z += Range(r, 2.45f, 2.75f) / Mathf.Sqrt(1f + slope * slope);
            }
            if (posts.Count < 2) return;

            // cerca velha: travessas faltando aqui e ali, às vezes um buraco maior
            var section = new bool[posts.Count - 1];
            int gap = 0;
            for (int i = 0; i < section.Length; i++)
            {
                if (gap > 0) { gap--; continue; }
                float roll = R01(r);
                if (roll < 0.025f) gap = r.Next(2, 6);
                else section[i] = roll > 0.07f;
            }

            var tops = new Vector3[posts.Count];
            var has = new bool[posts.Count];
            for (int i = 0; i < posts.Count; i++)
            {
                bool used = (i > 0 && section[i - 1]) || (i < section.Length && section[i]);
                if (!used && R01(r) > 0.35f) continue;
                has[i] = true;
                float h = Range(r, 1.08f, 1.24f);
                Vector3 tilt = new Vector3(Range(r, -1f, 1f), 0f, Range(r, -1f, 1f)) * 0.06f;
                Vector3 p = posts[i];
                tops[i] = p + Vector3.up * h + tilt * h;
                float rad = Range(r, 0.075f, 0.095f);
                Color tint = Color.Lerp(new Color(0.82f, 0.76f, 0.7f), new Color(1f, 0.94f, 0.86f), R01(r));
                Tube(Batch(map, PropChunk(p.z)),
                    new List<Vector3> { p - Vector3.up * 0.35f, p + Vector3.up * h * 0.5f + tilt * h * 0.5f, tops[i] },
                    new List<float> { rad * 1.05f, rad, rad * 0.9f },
                    new List<float> { 0.55f, 0.85f, 1f }, 6, tint, false, true);
            }

            for (int i = 0; i < section.Length; i++)
            {
                if (!section[i] || !has[i] || !has[i + 1]) continue;
                Vector3 a = posts[i], b = posts[i + 1];
                Vector3 dir = b - a;
                dir.y = 0f;
                float span = dir.magnitude;
                if (span < 0.5f) continue;
                dir /= span;
                foreach (float hgt in new[] { 0.48f, 0.93f })
                {
                    if (R01(r) < 0.07f) continue;   // travessa que caiu e sumiu
                    Vector3 s = a + Vector3.up * hgt - dir * 0.1f;
                    Vector3 e = b + Vector3.up * hgt + dir * 0.1f;
                    if (R01(r) < 0.03f) e = b + Vector3.up * 0.08f - dir * 0.3f + Vector3.Cross(Vector3.up, dir) * 0.25f;   // quebrada, no chão
                    Vector3 m = Vector3.Lerp(s, e, 0.5f) - Vector3.up * 0.03f;
                    Color tint = Color.Lerp(new Color(0.8f, 0.74f, 0.68f), new Color(0.98f, 0.92f, 0.84f), R01(r));
                    Tube(Batch(map, PropChunk(m.z)), new List<Vector3> { s, m, e }, new List<float> { 0.05f, 0.055f, 0.05f },
                        new List<float> { 0.85f, 0.95f, 0.85f }, 5, tint, true, true);
                }
                var go = new GameObject("FenceSection");
                go.transform.SetParent(colliders, false);
                go.transform.SetPositionAndRotation((a + b) * 0.5f + Vector3.up * 0.6f, Quaternion.LookRotation(dir));
                go.AddComponent<BoxCollider>().size = new Vector3(0.22f, 1.25f, span + 0.15f);
            }
            Flush(map, parent, "Wood", ValleyKit.Wood, ShadowCastingMode.On, false);
        }

        // =====================================================================
        // Samambaias, grama e flores
        // =====================================================================

        bool FoliageAllowed(float x, float z, float pathClear, float streamClear, float wakeClear)
        {
            if (Mathf.Abs(x - PathX(z)) < pathClear) return false;
            if (z > StreamStartZ - 4f && Mathf.Abs(x - StreamX(z)) < streamClear) return false;
            if (Mathf.Abs(x - ValleyCenter(z)) > wallDistance + 6f) return false;
            if (z < zStart + 3f || z > zEnd - 3f) return false;
            return Flat(x, z, WakePoint) >= wakeClear;
        }

        void BuildFoliage(Transform parent)
        {
            var r = new System.Random(seed * 23 + 9);
            var grass = new Dictionary<int, MeshBatch>();
            var ferns = new Dictionary<int, MeshBatch>();
            var flowers = new Dictionary<int, MeshBatch>();

            // samambaias: no pé das árvores, nas margens e junto da cerca
            for (int i = 0; i < fernCount; i++)
            {
                float x, z, roll = R01(r);
                if (roll < 0.55f && trees.Count > 0)
                {
                    var t = trees[r.Next(trees.Count)];
                    float a = R01(r) * Mathf.PI * 2f;
                    float d = Mathf.Lerp(0.7f, t.crownR * 0.95f, Mathf.Sqrt(R01(r)));
                    x = t.basePos.x + Mathf.Cos(a) * d;
                    z = t.basePos.z + Mathf.Sin(a) * d;
                }
                else if (roll < 0.85f)
                {
                    z = Range(r, StreamStartZ, zEnd - 10f);
                    x = StreamX(z) + (R01(r) < 0.5f ? -1f : 1f) * Range(r, 2.7f, 5.8f);
                }
                else
                {
                    z = Range(r, -14f, zEnd - 50f);
                    x = FenceX(z) - Range(r, 0.15f, 1.6f);
                }
                if (!FoliageAllowed(x, z, 1.3f, 2.6f, 1.6f)) continue;
                Fern(Batch(ferns, FoliageCell(z)), OnGround(x, z), Range(r, 0.75f, 1.35f), r);
            }

            // grama: mais densa na beira da trilha e do riacho
            for (int i = 0; i < grassCount; i++)
            {
                float z = Range(r, zStart + 4f, zEnd - 4f);
                float roll = R01(r), x;
                if (roll < 0.25f) x = PathX(z) + (R01(r) < 0.5f ? -1f : 1f) * Range(r, 1.1f, 3.2f);
                else if (roll < 0.4f) x = StreamX(z) + (R01(r) < 0.5f ? -1f : 1f) * Range(r, 2.5f, 4.2f);
                else if (roll < 0.9f) x = ValleyCenter(z) + Range(r, -28f, 28f);
                else x = ValleyCenter(z) + (R01(r) < 0.5f ? -1f : 1f) * Range(r, 28f, wallDistance);
                if (!FoliageAllowed(x, z, 1f, 2.45f, 1.3f)) continue;
                float h = Range(r, 0.35f, 0.65f);
                Tuft(Batch(grass, FoliageCell(z)), OnGround(x, z), h * Range(r, 1.1f, 1.5f), h, R01(r) * 180f, R01(r), 3, r);
            }

            // flores do campo em canteiros
            for (int pch = 0; pch < flowerPatches; pch++)
            {
                float cz = Range(r, -10f, zEnd - 30f);
                float cx = ValleyCenter(cz) + Range(r, -26f, 26f);
                float rad = Range(r, 2.5f, 5.5f);
                int n = r.Next(14, 30);
                for (int k = 0; k < n; k++)
                {
                    float a = R01(r) * Mathf.PI * 2f, d = rad * Mathf.Sqrt(R01(r));
                    float x = cx + Mathf.Cos(a) * d, z = cz + Mathf.Sin(a) * d;
                    if (!FoliageAllowed(x, z, 1.2f, 2.6f, 1.3f)) continue;
                    float h = Range(r, 0.38f, 0.55f);
                    Tuft(Batch(flowers, FoliageCell(z)), OnGround(x, z), h * 1.1f, h, R01(r) * 180f, R01(r), 2, r);
                }
            }

            Flush(grass, parent, "Grass", ValleyKit.Grass, ShadowCastingMode.Off, false);
            Flush(ferns, parent, "Ferns", ValleyKit.Fern, ShadowCastingMode.Off, false);
            Flush(flowers, parent, "Flowers", ValleyKit.Flowers, ShadowCastingMode.Off, false);
        }

        /// <summary>Samambaia: folhas (tiras de 4 segmentos) saindo do centro, subindo e caindo na ponta.</summary>
        static void Fern(MeshBatch b, Vector3 p, float scale, System.Random r)
        {
            int fronds = r.Next(6, 10);
            float yaw0 = R01(r) * 360f;
            float tint = R01(r);
            const int Rows = 4;
            for (int f = 0; f < fronds; f++)
            {
                Vector3 dir = Quaternion.Euler(0f, yaw0 + f * 360f / fronds + Range(r, -14f, 14f), 0f) * Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float len = scale * Range(r, 0.7f, 1.15f);
                float w = len * 0.38f;
                float elev = Range(r, 50f, 70f), droop = Range(r, 60f, 85f);
                Vector3 cur = p + dir * 0.04f - Vector3.up * 0.03f;
                int prevL = -1, prevR = -1;
                for (int k = 0; k <= Rows; k++)
                {
                    float t = (float)k / Rows;
                    float ang = (elev - droop * t * t) * Mathf.Deg2Rad;
                    Vector3 seg = dir * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang);
                    Vector3 n = Vector3.Cross(seg, side).normalized;
                    float halfW = w * 0.5f * (k == 0 ? 0.5f : 1f);
                    var col = new Color(Mathf.Pow(t, 1.2f), tint, 0f, Mathf.Lerp(0.55f, 1f, t));
                    int l = b.Vertex(cur - side * halfW, n, col, new Vector2(0f, t));
                    int rr = b.Vertex(cur + side * halfW, n, col, new Vector2(1f, t));
                    if (k > 0)
                    {
                        b.Tri(prevL, l, rr);
                        b.Tri(prevL, rr, prevR);
                    }
                    prevL = l;
                    prevR = rr;
                    cur += seg * (len / Rows);
                }
            }
        }

        /// <summary>Tufo de cartões cruzados (grama ou flores), normal para cima, base presa e ponta balançando.</summary>
        static void Tuft(MeshBatch b, Vector3 p, float w, float h, float yaw, float tint, int quads, System.Random r)
        {
            Vector3 lean = new Vector3(Range(r, -1f, 1f), 0f, Range(r, -1f, 1f)) * h * 0.18f;
            var cb = new Color(0f, tint, 0f, 0.7f);
            var ct = new Color(1f, tint, 0f, 1f);
            for (int k = 0; k < quads; k++)
            {
                Vector3 d = Quaternion.Euler(0f, yaw + k * 180f / quads, 0f) * Vector3.right * (w * 0.5f);
                int i0 = b.Vertex(p - d - Vector3.up * 0.05f, Vector3.up, cb, new Vector2(0f, 0f));
                int i1 = b.Vertex(p + d - Vector3.up * 0.05f, Vector3.up, cb, new Vector2(1f, 0f));
                int i2 = b.Vertex(p + d + Vector3.up * h + lean, Vector3.up, ct, new Vector2(1f, 1f));
                int i3 = b.Vertex(p - d + Vector3.up * h + lean, Vector3.up, ct, new Vector2(0f, 1f));
                b.Quad(i0, i3, i2, i1);
            }
        }

        // =====================================================================
        // Colinas distantes e paredes
        // =====================================================================

        /// <summary>Anéis de morros além da crista: altos dos lados e atrás, baixos na boca do vale (o sol se põe sobre eles).</summary>
        void BuildFarHills(Transform parent)
        {
            var b = new MeshBatch();
            const int Seg = 120;
            float[] scale = { 1f, 1.32f, 1.75f, 2.3f };
            float[] sideBase = { 18f, 45f, 70f, 25f }, sideAmp = { 12f, 35f, 50f, 0f };
            float[] mouthBase = { -9f, -14f, 4f, -10f }, mouthAmp = { 2f, 8f, 22f, 0f };
            float cz = (zStart + zEnd) * 0.5f;
            float a = halfWidth + 30f, bz = (zEnd - zStart) * 0.5f;
            for (int k = 0; k < scale.Length; k++)
                for (int s = 0; s < Seg; s++)
                {
                    float th = s * Mathf.PI * 2f / Seg;
                    float x = Mathf.Sin(th) * a * scale[k];
                    float z = cz + Mathf.Cos(th) * bz * scale[k];
                    float mouth = Smooth(0.2f, 0.95f, Mathf.Cos(th));
                    float n = Fbm(x * 0.006f, z * 0.006f, 3, o5);
                    float h = Mathf.Lerp(sideBase[k] + sideAmp[k] * n, mouthBase[k] + mouthAmp[k] * n, mouth);
                    b.Vertex(new Vector3(x, h, z), Vector3.up, new Color(0f, 0.25f, 0f, 0.9f), Vector2.zero);
                }
            for (int k = 0; k < scale.Length - 1; k++)
                for (int s = 0; s < Seg; s++)
                {
                    int i0 = k * Seg + s, i1 = k * Seg + (s + 1) % Seg;
                    int o0 = i0 + Seg, o1 = i1 + Seg;
                    b.Tri(i0, o0, o1);
                    b.Tri(i0, o1, i1);
                }
            var mesh = b.ToMesh("Valley_FarHills");
            mesh.RecalculateNormals();
            MakeRenderer(parent, "FarHills", mesh, ValleyKit.Mat(ValleyKit.Terrain), ShadowCastingMode.Off);
        }

        void BuildWalls(Transform parent)
        {
            const float Seg = 20f;
            for (float z = zStart; z < zEnd; z += Seg)
            {
                float c0 = ValleyCenter(z), c1 = ValleyCenter(z + Seg);
                Vector3 dir = new Vector3(c1 - c0, 0f, Seg);
                Quaternion q = Quaternion.LookRotation(dir);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 center = new Vector3((c0 + c1) * 0.5f, 60f, z + Seg * 0.5f) + q * Vector3.right * (s * (wallDistance + 2f));
                    Box(parent, "Wall", center, q, new Vector3(4f, 400f, dir.magnitude + 2f));
                }
            }
            float zb = zStart + 7f, zf = zEnd - 9f;
            Box(parent, "WallBack", new Vector3(ValleyCenter(zb), 60f, zb - 2f), Quaternion.identity, new Vector3(halfWidth * 2.4f, 400f, 4f));
            Box(parent, "WallFront", new Vector3(ValleyCenter(zf), 60f, zf + 2f), Quaternion.identity, new Vector3(halfWidth * 2.4f, 400f, 4f));
        }

        /// <summary>Parede invisível. Fica na camada Ignore Raycast: segura o jogador, mas não tapa o sol do lens flare.</summary>
        static void Box(Transform parent, string name, Vector3 center, Quaternion rot, Vector3 size)
        {
            var go = new GameObject(name);
            int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRaycast >= 0) go.layer = ignoreRaycast;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rot);
            go.AddComponent<BoxCollider>().size = size;
        }

        // =====================================================================
        // Luz, céu, névoa e brisa
        // =====================================================================

        /// <summary>Sol direcional, céu dourado, ambiente, névoa e o vento dos shaders. O construtor da cena também chama (salva na cena).</summary>
        public void ApplyLighting()
        {
            Vector3 sd = SunDirection;
            Light sun = Sun;
            if (sun == null)
            {
                var existing = transform.Find("Sun");
                if (existing != null) sun = existing.GetComponent<Light>();
            }
            if (sun == null && RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional) sun = RenderSettings.sun;
            if (sun == null)
            {
                var go = new GameObject("Sun");
                go.transform.SetParent(transform, false);
                sun = go.AddComponent<Light>();
            }
            sun.type = LightType.Directional;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.LookRotation(-sd);
            Sun = sun;
            RenderSettings.sun = sun;

            var sky = ValleyKit.Mat(ValleyKit.Sky);
            if (sky != null)
            {
                sky.SetVector("_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f));
                RenderSettings.skybox = sky;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientSky, fogColor, 0.5f);
            RenderSettings.ambientGroundColor = ambientGround;

            // névoa dourada; com RetroRenderSettings na cena, a opção de névoa das Configurações continua valendo
            var retro = FindAnyObjectByType<RetroRenderSettings>();
            if (retro != null) retro.SetFog(fogColor, fogStart, fogEnd);
            else
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
            }

            Shader.SetGlobalVector("_ValleyAmbSky", ambientSky);
            Shader.SetGlobalVector("_ValleyAmbGround", ambientGround);
            UploadAmbientSH(sd);
            SetWind(windStrength);
        }

        static readonly string[] SHA = { "_ValleySHAr", "_ValleySHAg", "_ValleySHAb" };
        static readonly string[] SHB = { "_ValleySHBr", "_ValleySHBg", "_ValleySHBb" };

        /// <summary>
        /// Ambiente em harmônicos esféricos de ordem 2 (L0+L1+L2) no lugar do degradê de hemisfério. O
        /// SphericalHarmonicsL2 do Unity avalia como a soma de sh[c, k] × {1, y, z, x, xy, yz, 3z²−1, xz, x²−y²}:
        /// o céu em cima e o chão embaixo continuam exatos (L0 = a média, L1 em y = metade da diferença) e o lado do sol
        /// ganha um brilho dourado (AddDirectionalLight: lóbulo de cosseno, pico = cor × intensidade na direção do sol).
        /// Sobe os 7 vetores como _ValleySHAr.._ValleySHC, no mesmo formato de unity_SHAr..unity_SHC (o mesmo empacotamento
        /// de SHCoefficients do core do SRP); o ValleyAmbient(n) do ValleyCommon.hlsl avalia com a conta do ShadeSH9.
        /// </summary>
        void UploadAmbientSH(Vector3 sunDir)
        {
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight((ambientSky + ambientGround) * 0.5f);
            Color half = (ambientSky - ambientGround) * 0.5f;
            for (int c = 0; c < 3; c++) sh[c, 1] += half[c];
            if (ambientSunGlow > 0f) sh.AddDirectionalLight(sunDir, sunColor, ambientSunGlow);
            for (int c = 0; c < 3; c++)
            {
                Shader.SetGlobalVector(SHA[c], new Vector4(sh[c, 3], sh[c, 1], sh[c, 2], sh[c, 0] - sh[c, 6]));
                Shader.SetGlobalVector(SHB[c], new Vector4(sh[c, 4], sh[c, 5], sh[c, 6] * 3f, sh[c, 7]));
            }
            Shader.SetGlobalVector("_ValleySHC", new Vector4(sh[0, 8], sh[1, 8], sh[2, 8], 1f));
        }

        // =====================================================================
        // Raios de sol
        // =====================================================================

        /// <summary>
        /// Raios de sol entre as árvores (o truque da era PS2): cartões aditivos (WRATH/ValleyShaft) que nascem dentro
        /// das copas perto de onde se anda e seguem a luz do sol baixo (−SunDirection). Uma malha só; o shader vira cada
        /// raio para a câmera em volta do eixo dele. Posição = linha central, normal = direção, uv = (ao longo, através,
        /// largura, semente).
        /// </summary>
        void BuildShafts(Transform parent)
        {
            var mat = ValleyKit.Mat(ValleyKit.Shafts);
            if (mat == null || shaftCount <= 0) return;
            var r = new System.Random(seed * 13 + 5);
            Vector3 light = -SunDirection;
            var candidates = new List<TreeSpec>();
            foreach (var t in trees)
                if (Mathf.Abs(t.basePos.x - ValleyCenter(t.basePos.z)) < shaftMaxDistance && t.basePos.z < zEnd - 60f) candidates.Add(t);
            if (candidates.Count == 0) return;

            const int Segments = 4;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector4>();
            var tri = new List<int>();
            var bounds = new Bounds(candidates[0].crown, Vector3.zero);
            float maxWidth = 0f;
            for (int i = 0; i < shaftCount; i++)
            {
                var t = candidates[r.Next(candidates.Count)];
                // começa dentro da copa, do lado do sol, um pouco para os lados
                Vector3 side = Vector3.Cross(Vector3.up, light).normalized;
                Vector3 start = t.crown - light * (t.crownR * 0.45f) + side * ((R01(r) - 0.5f) * t.crownR * 1.2f)
                                + Vector3.up * ((R01(r) - 0.5f) * t.crownV * 0.8f);
                Vector3 dir = (light + new Vector3((R01(r) - 0.5f) * 0.08f, (R01(r) - 0.5f) * 0.04f, (R01(r) - 0.5f) * 0.08f)).normalized;
                float length = Mathf.Lerp(14f, 30f, R01(r));
                float width = Mathf.Lerp(1f, 2.6f, R01(r));
                float s = R01(r);
                maxWidth = Mathf.Max(maxWidth, width);
                int b = v.Count;
                for (int k = 0; k <= Segments; k++)
                {
                    float u = (float)k / Segments;
                    Vector3 p = start + dir * (length * u);
                    for (int e = -1; e <= 1; e += 2)
                    {
                        v.Add(p);
                        n.Add(dir);
                        uv.Add(new Vector4(u, e, width, s));
                    }
                    bounds.Encapsulate(p);
                }
                for (int k = 0; k < Segments; k++)
                {
                    int a0 = b + k * 2;
                    tri.Add(a0); tri.Add(a0 + 2); tri.Add(a0 + 1);
                    tri.Add(a0 + 1); tri.Add(a0 + 2); tri.Add(a0 + 3);
                }
            }
            var mesh = new Mesh { name = "Valley_SunShafts" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            bounds.Expand(maxWidth + 1f);
            mesh.bounds = bounds;   // o shader alarga os cartões: os limites já contam a largura
            var go = MakeRenderer(parent, "SunShafts", mesh, mat, ShadowCastingMode.Off);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        /// <summary>Vento dos shaders do vale (o EpilogueAmbience sobe e desce a força nas rajadas).</summary>
        public void SetWind(float strength)
        {
            Vector2 d = windDirection.sqrMagnitude > 1e-6f ? windDirection.normalized : Vector2.up;
            Shader.SetGlobalVector("_ValleyWind", new Vector4(d.x, d.y, strength, windFrequency));
        }

        // =====================================================================
        // Malhas
        // =====================================================================

        void Flush(Dictionary<int, MeshBatch> map, Transform parent, string name, string material, ShadowCastingMode shadows, bool collider)
        {
            var keys = new List<int>(map.Keys);
            keys.Sort();
            foreach (int key in keys)
            {
                var b = map[key];
                if (b.IsEmpty) continue;
                var mesh = b.ToMesh("Valley_" + name + "_" + key);
                var go = MakeRenderer(parent, name + "_" + key, mesh, ValleyKit.Mat(material), shadows);
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        GameObject MakeRenderer(Transform parent, string name, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows;
            mr.receiveShadows = true;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshes.Add(mesh);
            return go;
        }
    }
}
