using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Act3
{
    /// <summary>
    /// Gera o caminho sem tela de carregamento: módulos de 24 m saem de pools por estilo e nascem desmontados
    /// (spawnAhead à frente). A "frente de montagem" anda assembleStart à frente do jogador: as pedras sobem da fenda
    /// e encaixam dentro da névoa, nunca na cara dele. Atrás do anjo o caminho desmorona (CollapseZ), e os módulos
    /// voltam ao pool quando ficam keepBehind atrás do jogador E do anjo.
    /// Os obstáculos também vêm de pools (por tipo). O roteiro e os sorteios usam a seed: o checkpoint recria o mesmo caminho.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class ChunkSpawner : MonoBehaviour
    {
        public ChaseTuning Tuning { get; private set; }
        public int Seed { get; private set; }
        /// <summary>Módulos antes deste índice não recebem obstáculos (o ponto de partida ou o selo do checkpoint).</summary>
        public int FirstObstacleIndex { get; private set; }
        public int LastIndex => ChunkPatterns.ExitIndex;
        public float ChunkLength => Tuning != null ? Tuning.chunkLength : 24f;
        /// <summary>z da porta do templo no mundo (807,5 m com os valores padrão).</summary>
        public float DoorZ => LastIndex * ChunkLength + TempleKit.TempleDoorLocalZ;
        public PathChunk TempleChunk { get; private set; }
        public IReadOnlyList<PathChunk> Active => active;
        /// <summary>Até onde (z no mundo) o caminho já foi chamado para se montar.</summary>
        public float AssemblyFront { get; private set; }
        /// <summary>Tudo que termina antes deste z cai na fenda (o diretor segue o anjo). −∞ = nada desmorona.</summary>
        public float CollapseZ { get; set; } = float.NegativeInfinity;

        public event Action<PathChunk> ChunkPlaced;

        readonly Dictionary<int, PathChunk> templates = new Dictionary<int, PathChunk>();
        readonly Dictionary<int, Stack<PathChunk>> chunkPool = new Dictionary<int, Stack<PathChunk>>();
        readonly Dictionary<ObstacleKind, Stack<SummonedObstacle>> obstaclePool = new Dictionary<ObstacleKind, Stack<SummonedObstacle>>();
        readonly Dictionary<HazardKind, Stack<ChaseHazard>> hazardPool = new Dictionary<HazardKind, Stack<ChaseHazard>>();
        readonly List<PathChunk> active = new List<PathChunk>();
        readonly List<ObstacleSpec> specs = new List<ObstacleSpec>();
        Transform poolRoot, liveRoot;
        ObstacleTelegraphSystem telegraph;
        int nextIndex;
        int obstacleSerial;
        bool introMode;
        float introCenter, introRadius;
        float collapseFxTimer, collapseSoundTimer, lastCollapseZ = float.NegativeInfinity;

        /// <summary>Quantos módulos existem atrás do ponto de partida (o caminho já existe atrás, de onde o anjo vem).</summary>
        const int ChunksBehind = 5;

        static int Key(ChunkStyle style, int variant) => (int)style * 16 + variant;

        /// <summary>Prepara os pools (constrói todos os templates de uma vez) e coloca os primeiros módulos, desmontados.</summary>
        public void Init(ChaseTuning tuning, int seed, int startIndex, ObstacleTelegraphSystem telegraphSystem)
        {
            Tuning = tuning;
            Seed = seed;
            telegraph = telegraphSystem;
            FirstObstacleIndex = startIndex;
            SummonedObstacle.CorridorHalfWidth = tuning.halfWidth;
            if (poolRoot == null)
            {
                poolRoot = new GameObject("[Act3 Pool]").transform;
                poolRoot.SetParent(transform, false);
                liveRoot = new GameObject("[Act3 Path]").transform;
                liveRoot.SetParent(transform, false);
            }
            Prewarm();
            nextIndex = startIndex - ChunksBehind;
            AssemblyFront = float.NegativeInfinity;
            CollapseZ = float.NegativeInfinity;
            Tick(startIndex * ChunkLength, startIndex * ChunkLength);
        }

        /// <summary>Monta todos os templates agora (na tela preta do começo), para não travar no meio da corrida.</summary>
        void Prewarm()
        {
            Template(ChunkStyle.Entry, 0);
            Template(ChunkStyle.Seal, 0);
            Template(ChunkStyle.Temple, 0);
            for (int v = 0; v < ChunkPatterns.PathVariants; v++) Template(ChunkStyle.Path, v);
            for (int v = 0; v < ChunkPatterns.ApproachVariants; v++) Template(ChunkStyle.Approach, v);
        }

        // =====================================================================
        // Montagem
        // =====================================================================

        /// <summary>Queda de entrada: a montagem cresce a partir do ponto de pouso, para os dois lados.</summary>
        public void BeginIntroAssembly(float centerZ)
        {
            introMode = true;
            introCenter = centerZ;
            introRadius = 0f;
        }

        public void SetIntroRadius(float r) => introRadius = Mathf.Max(introRadius, r);

        public void EndIntroAssembly()
        {
            if (!introMode) return;
            introMode = false;
            // atrás do pouso: monta o que faltou de uma vez (o anjo vem de lá)
            foreach (var c in active) c.Tick(introCenter - 400f, introCenter + introRadius, CollapseZ, 0f);
            AssemblyFront = Mathf.Max(AssemblyFront, introCenter + introRadius);
        }

        /// <summary>Recomeço no checkpoint: o caminho perto já aparece montado; a frente continua dali.</summary>
        public void SnapAround(float z, float behind, float ahead)
        {
            foreach (var c in active) c.SnapAssembled(z - behind, z + ahead);
            AssemblyFront = Mathf.Max(AssemblyFront, z + ahead);
        }

        /// <summary>Monta à frente, desmorona atrás do anjo e recicla. Chamado pelo diretor todo frame.</summary>
        public void Tick(float playerZ, float angelZ)
        {
            if (Tuning == null) return;
            float L = ChunkLength;
            while (nextIndex <= LastIndex && nextIndex * L < playerZ + Tuning.spawnAhead) SpawnNext();

            float zMin, zMax;
            if (introMode)
            {
                zMin = introCenter - introRadius;
                zMax = introCenter + introRadius;
            }
            else
            {
                if (!float.IsNegativeInfinity(AssemblyFront)) AssemblyFront = Mathf.Max(AssemblyFront, playerZ + Tuning.assembleStart);
                zMin = float.NegativeInfinity;
                zMax = AssemblyFront;
            }
            float dt = Time.deltaTime;
            for (int i = 0; i < active.Count; i++)
                if (active[i] != null) active[i].Tick(zMin, zMax, CollapseZ, dt);

            CollapseFx(dt);

            float behind = Mathf.Min(playerZ, angelZ) - Tuning.keepBehind;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var c = active[i];
                if (c == null) { active.RemoveAt(i); continue; }
                if (c.EndZ < behind && c != TempleChunk) Recycle(c, i);
            }
        }

        /// <summary>Começa a montar de verdade (fim da apresentação, sem queda de entrada).</summary>
        public void StartAssembly(float playerZ) => AssemblyFront = Mathf.Max(AssemblyFront, playerZ + Tuning.assembleStart);

        /// <summary>Poeira e ronco na linha do desmoronamento.</summary>
        void CollapseFx(float dt)
        {
            if (float.IsNegativeInfinity(CollapseZ) || dt <= 0f) return;
            bool moving = CollapseZ > lastCollapseZ + 0.001f;
            lastCollapseZ = CollapseZ;
            if (!moving) return;
            collapseFxTimer -= dt;
            if (collapseFxTimer <= 0f)
            {
                collapseFxTimer = 0.09f;
                Vector3 p = new Vector3(UnityEngine.Random.Range(-4.6f, 4.6f), -0.2f, CollapseZ - UnityEngine.Random.Range(0f, 2f));
                ChaseFx.Dust(p, Vector3.up, 2, TempleKit.DustColor, 1.6f, 0.8f, 0.9f);
                if (UnityEngine.Random.value < 0.35f) ChaseFx.Shards(p, Vector3.up, 1, 2.5f, TempleKit.ShardColor, 0.14f);
            }
            collapseSoundTimer -= dt;
            if (collapseSoundTimer <= 0f)
            {
                collapseSoundTimer = UnityEngine.Random.Range(0.9f, 1.4f);
                ChaseAudio.At(ChaseSfx.Rumble, new Vector3(0f, -1f, CollapseZ), 0.55f, UnityEngine.Random.Range(0.55f, 0.7f));
            }
        }

        public PathChunk ChunkAt(float z)
        {
            foreach (var c in active)
                if (c != null && z >= c.StartZ && z < c.EndZ) return c;
            return null;
        }

        /// <summary>A laje da faixa está inteira (sem buraco) em z? Usado para devolver o jogador ao caminho.</summary>
        public bool LaneSolidAt(int lane, float z)
        {
            var c = ChunkAt(z);
            if (c == null) return true;
            int seg = Mathf.FloorToInt((z - c.StartZ) / TempleKit.SegmentLength);
            var t = c.LaneTile(lane, seg);
            return t == null || t.IsSolid;
        }

        /// <summary>Quebra os obstáculos que o anjo atravessa.</summary>
        public void ShatterAround(Vector3 pos, float radius)
        {
            foreach (var c in active)
            {
                if (c == null || c.EndZ < pos.z - radius - 6f || c.StartZ > pos.z + radius + 6f) continue;
                foreach (var o in c.obstacles)
                {
                    if (o == null || !o.IsLive || o.IsHole) continue;
                    // só x/z: o anjo voa a ~2,6 m e tem que quebrar também as colunas deitadas e os blocos baixos
                    Bounds b = o.WorldBounds;
                    if (Mathf.Abs(pos.z - b.center.z) < b.extents.z + radius
                        && Mathf.Abs(pos.x - b.center.x) < b.extents.x + radius * 1.5f)
                        o.Shatter(pos, false);
                }
            }
        }

        // =====================================================================
        // Módulos
        // =====================================================================

        void SpawnNext()
        {
            int index = nextIndex++;
            var style = ChunkPatterns.StyleFor(index, Seed, out int variant);
            var chunk = TakeChunk(style, variant);
            chunk.transform.SetParent(liveRoot, false);
            chunk.Place(index, new Vector3(0f, 0f, index * ChunkLength), ChunkPatterns.BeatAt(index));
            active.Add(chunk);
            if (style == ChunkStyle.Temple) TempleChunk = chunk;
            if (index >= FirstObstacleIndex)
            {
                PlaceObstacles(chunk);
                PlaceHazard(chunk);
            }
            ChunkPlaced?.Invoke(chunk);
        }

        PathChunk Template(ChunkStyle style, int variant)
        {
            int key = Key(style, variant);
            if (templates.TryGetValue(key, out var template) && template != null) return template;
            template = TempleKit.BuildChunk(style, variant, Tuning);
            template.name = "Template_" + style + "_" + variant;
            template.transform.SetParent(poolRoot, false);
            templates[key] = template;
            return template;
        }

        PathChunk TakeChunk(ChunkStyle style, int variant)
        {
            int key = Key(style, variant);
            if (chunkPool.TryGetValue(key, out var stack) && stack.Count > 0) return stack.Pop();
            var clone = Instantiate(Template(style, variant), poolRoot);
            clone.gameObject.SetActive(false);
            return clone;
        }

        void Recycle(PathChunk chunk, int activeIndex)
        {
            foreach (var o in chunk.obstacles)
            {
                if (o == null) continue;
                if (telegraph != null) telegraph.Unregister(o);
                o.Recycle();
                o.transform.SetParent(poolRoot, false);
                Pool(o.kind).Push(o);
            }
            chunk.obstacles.Clear();
            foreach (var h in chunk.hazards)
            {
                if (h == null) continue;
                h.Recycle();
                h.transform.SetParent(poolRoot, false);
                if (!hazardPool.TryGetValue(h.kind, out var hs)) hazardPool[h.kind] = hs = new Stack<ChaseHazard>();
                hs.Push(h);
            }
            chunk.hazards.Clear();
            chunk.gameObject.SetActive(false);
            chunk.transform.SetParent(poolRoot, false);
            int key = Key(chunk.style, chunk.variant);
            if (!chunkPool.TryGetValue(key, out var stack)) chunkPool[key] = stack = new Stack<PathChunk>();
            stack.Push(chunk);
            active.RemoveAt(activeIndex);
        }

        // =====================================================================
        // Obstáculos
        // =====================================================================

        /// <summary>O perigo novo do módulo (ChunkPatterns.HazardAt), se houver.</summary>
        void PlaceHazard(PathChunk chunk)
        {
            if (!ChunkPatterns.HazardAt(chunk.Index, Seed, out var spec)) return;
            ChaseHazard h = null;
            if (hazardPool.TryGetValue(spec.kind, out var s) && s.Count > 0) h = s.Pop();
            if (h == null) h = HazardKit.Build(spec.kind, poolRoot);
            h.Place(chunk, new Vector3(0f, 0f, spec.z), ChunkPatterns.TierOf(chunk.Beat), spec.param);
            chunk.hazards.Add(h);
        }

        Stack<SummonedObstacle> Pool(ObstacleKind kind)
        {
            if (!obstaclePool.TryGetValue(kind, out var s)) obstaclePool[kind] = s = new Stack<SummonedObstacle>();
            return s;
        }

        SummonedObstacle TakeObstacle(ObstacleKind kind)
        {
            var s = Pool(kind);
            if (s.Count > 0) return s.Pop();
            return ObstacleKit.Build(kind, Tuning, poolRoot, obstacleSerial++);
        }

        void PlaceObstacles(PathChunk chunk)
        {
            specs.Clear();
            ChunkPatterns.Build(chunk.Index, Seed, specs);
            if (specs.Count == 0) return;
            int tier = ChunkPatterns.TierOf(chunk.Beat);
            foreach (var s in specs)
            {
                var o = TakeObstacle(s.kind);
                Vector3 pos;
                Quaternion rot = Quaternion.identity;
                PathTile tile = null;
                switch (s.kind)
                {
                    case ObstacleKind.BrokenColumn:
                    case ObstacleKind.Column:
                        // a base fica na beira; +X local aponta para dentro do caminho
                        pos = new Vector3(s.side * TempleKit.ColumnX, 0f, s.z);
                        if (s.side > 0) rot = Quaternion.Euler(0f, 180f, 0f);
                        break;
                    case ObstacleKind.Hole:
                        pos = new Vector3(Tuning.LaneX(s.lane), 0f, s.segment * TempleKit.SegmentLength + TempleKit.SegmentLength * 0.5f);
                        tile = chunk.LaneTile(s.lane, s.segment);
                        break;
                    default:
                        pos = new Vector3(Tuning.LaneX(s.lane), 0f, s.z);
                        break;
                }
                o.Place(chunk, pos, rot, tier, tile);
                chunk.obstacles.Add(o);
                if (telegraph != null) telegraph.Register(o);
            }
        }
    }
}
