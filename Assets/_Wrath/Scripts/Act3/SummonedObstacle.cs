using System;
using UnityEngine;

namespace Wrath.Act3
{
    /// <summary>
    /// BrokenColumn/Column: coluna da beira do caminho que tomba atravessada (a quebrada cobre 1 faixa, a inteira 2).
    /// RisingColumn: coluna que sobe do chão numa faixa (só desviando). RisingSlab: o chão sobe 1 m (pular ou vault).
    /// Hole: a laje da faixa cai e abre um buraco (pular ou desviar).
    /// </summary>
    public enum ObstacleKind { BrokenColumn, Column, RisingColumn, RisingSlab, Hole }

    public enum ObstacleState { Dormant, Standing, Telegraph, Emerging, Active, Broken, Collapsed }

    /// <summary>
    /// Obstáculo invocado pelo anjo. As colunas da beira se montam com o caminho e ficam de pé (Standing); o resto fica
    /// escondido (Dormant). Avisa de longe na cor do anjo (Telegraph: rachadura vermelha, veios acesos e a faixa onde a
    /// coluna vai cair; névoa vermelha subindo do chão onde algo vai sair ou abrir), acontece (Emerging: tomba, sobe ou
    /// abre) e fica pronto bem antes do jogador chegar (Active), com os veios ainda acesos.
    /// Quebra quando o jogador bate ou o anjo passa (Broken) e cai na fenda com o caminho (Collapsed).
    /// A colisão com o jogador é analítica (caixa × cápsula, tudo alinhado ao caminho): raspar de lado não conta.
    /// Buraco: cair abaixo de −0,3 m dentro dele conta como tropeço e a pedra do fundo devolve o jogador para cima.
    /// </summary>
    public class SummonedObstacle : MonoBehaviour
    {
        public ObstacleKind kind;
        [Tooltip("Colunas: o pivô da queda (gira em Z). Subindo: o corpo. Buraco: nenhum.")]
        public Transform body;
        public BoxCollider solid;
        public Renderer[] bodyRenderers;
        public MeshRenderer crack;
        [Tooltip("Faixa no chão onde a coluna vai cair.")]
        public MeshRenderer line;
        [Tooltip("Névoa vermelha subindo do chão: avisa de longe (buraco: fica acesa depois de abrir).")]
        public MeshRenderer haze;
        [Tooltip("Corpo escondido (dentro do chão) para os que sobem.")]
        public Vector3 hiddenOffset;
        [Tooltip("Caixa de colisão no espaço do objeto, já pronta (coluna deitada, corpo para fora, buraco aberto).")]
        public Vector3 hitCenter, hitSize;
        [Tooltip("Topo para o vault (espaço do objeto). 0 = não dá vault.")]
        public float vaultTop;
        [Tooltip("Comprimento da coluna (m).")]
        public float length;
        public float emergeTime = 0.4f;
        public Color shardColor = TempleKit.ShardColor;

        /// <summary>Metade da largura do caminho (as caixas são cortadas nas paredes invisíveis).</summary>
        public static float CorridorHalfWidth = 3.6f;
        public static event Action<SummonedObstacle> Emerged;
        public static event Action<SummonedObstacle> Shattered;

        static MaterialPropertyBlock mpb;
        static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        // perigo = vermelho-brasa (a cor do anjo); dourado fica só para o que é sagrado (montagem do caminho, selos, templo)
        static readonly Color CrackHot = TempleKit.CorruptGlow;
        static readonly Color CrackCold = new Color(0.16f, 0.14f, 0.12f, 1f);
        static readonly Color LineColor = new Color(2.2f, 0.45f, 0.2f, 0.75f);
        static readonly Color HazeColor = new Color(2.2f, 0.5f, 0.22f, 1f);

        const float FallTime = 0.6f;
        const float WobbleMax = 3.2f;
        /// <summary>Brilho que fica nos veios enquanto o obstáculo está no caminho (lê de longe no escuro).</summary>
        const float LiveGlow = 0.45f;

        public ObstacleState State { get; private set; } = ObstacleState.Dormant;
        public PathChunk Chunk { get; private set; }
        public int Tier { get; private set; }
        public float TelegraphTime { get; private set; } = 1f;
        public float EmergeTime => emergeTime;
        public bool WasHit { get; private set; }
        public bool Vaulted { get; private set; }
        public Collider Solid => solid;
        public bool IsVaultable => vaultTop > 0f;
        public bool IsHole => kind == ObstacleKind.Hole;
        public bool FallsOver => kind == ObstacleKind.BrokenColumn || kind == ObstacleKind.Column;
        /// <summary>Pronto e perigoso (a coluna já no chão, o corpo saindo, o buraco aberto).</summary>
        public bool IsLive => State == ObstacleState.Active || (State == ObstacleState.Emerging && (!FallsOver || landed));
        /// <summary>A coluna ainda não subiu da fenda.</summary>
        public bool NeedsAssembly => FallsOver && State == ObstacleState.Dormant;

        /// <summary>Topo (y no mundo) para o vault.</summary>
        public float VaultTopY => transform.position.y + vaultTop;
        /// <summary>Onde o anjo aponta: o capitel da coluna, ou a rachadura no chão.</summary>
        public Vector3 SurfacePoint => FallsOver ? transform.TransformPoint(new Vector3(0f, length, 0f)) : (crack != null ? crack.transform.position : transform.position);
        public Vector3 SurfaceNormal => FallsOver ? transform.right : Vector3.up;
        public Vector3 Center => EmergedBounds.center;

        /// <summary>Caixa no mundo agora (cortada nas paredes).</summary>
        public Bounds WorldBounds => BoundsAt(!FallsOver && !IsHole && body != null ? body.localPosition : Vector3.zero);
        /// <summary>Caixa no mundo pronta (para calcular quando avisar e para o vault).</summary>
        public Bounds EmergedBounds => BoundsAt(Vector3.zero);
        public float NearZ => EmergedBounds.min.z;
        public float FarZ => EmergedBounds.max.z;

        PathTile holeTile;
        float timer, dustTimer, glow, hazeLevel;
        float assembleT = -1f;
        Vector3 assembleFrom;
        Quaternion assembleRot;
        Vector3 fallVel, spinAxis;
        float spin;
        bool landed;
        float minGapRatio = float.MaxValue;
        bool passResolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Emerged = null;
            Shattered = null;
            mpb = null;
            CorridorHalfWidth = 3.6f;
        }

        Bounds BoundsAt(Vector3 bodyOffset)
        {
            Vector3 c = hitCenter + bodyOffset, e = hitSize * 0.5f;
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = transform.TransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            min.x = Mathf.Max(min.x, -CorridorHalfWidth);
            max.x = Mathf.Min(max.x, CorridorHalfWidth);
            var b = new Bounds();
            b.SetMinMax(min, Vector3.Max(min, max));
            return b;
        }

        // =====================================================================
        // Ciclo de vida
        // =====================================================================

        /// <summary>Coloca no módulo. Buraco: 'tile' é a laje que vai cair.</summary>
        public void Place(PathChunk chunk, Vector3 localPos, Quaternion localRot, int tier, PathTile tile)
        {
            Chunk = chunk;
            Tier = tier;
            holeTile = tile;
            transform.SetParent(chunk.transform, false);
            transform.localPosition = localPos;
            transform.localRotation = localRot;
            ResetState();
            gameObject.SetActive(true);
        }

        /// <summary>A frente de montagem chegou: a coluna sobe da fenda girando e fica de pé na beira.</summary>
        public void Assemble()
        {
            if (!NeedsAssembly) return;
            State = ObstacleState.Standing;
            assembleT = 0f;
            var rng = new System.Random(Hash());
            assembleFrom = new Vector3(-2f - (float)rng.NextDouble() * 3f, -24f - (float)rng.NextDouble() * 8f, -3f - (float)rng.NextDouble() * 4f);
            assembleRot = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 90f, ((float)rng.NextDouble() - 0.5f) * 60f, ((float)rng.NextDouble() - 0.5f) * 90f);
            if (body != null)
            {
                body.gameObject.SetActive(true);
                body.localPosition = PivotHome + assembleFrom;
                body.localRotation = assembleRot;
            }
            SetGlow(0.6f);
        }

        Vector3 PivotHome => new Vector3(TempleKit.ColumnRadius, 0f, 0f);

        void FinishAssembly()
        {
            assembleT = -1f;
            if (body != null)
            {
                body.localPosition = PivotHome;
                body.localRotation = Quaternion.identity;
            }
            SetGlow(0f);
        }

        public void BeginTelegraph(float duration)
        {
            if (State == ObstacleState.Dormant && FallsOver) { Assemble(); FinishAssembly(); }
            if (State != ObstacleState.Dormant && State != ObstacleState.Standing) return;
            if (assembleT >= 0f) FinishAssembly();
            State = ObstacleState.Telegraph;
            TelegraphTime = Mathf.Max(0.05f, duration);
            timer = 0f;
            dustTimer = 0f;
            if (crack != null) crack.enabled = true;
            if (line != null) line.enabled = true;
            SetCrack(0.98f, CrackHot * 0.6f);
            if (holeTile != null) holeTile.Pulse(TelegraphTime + 0.3f, true);
            SetHaze(0.15f);
            ChaseFx.Dust(SurfacePoint, FallsOver ? Vector3.down : Vector3.up, 6, TempleKit.DustColor, 1.4f, 0.7f, 0.5f);
        }

        public void Emerge()
        {
            if (State == ObstacleState.Dormant && FallsOver) { Assemble(); FinishAssembly(); }
            if (State != ObstacleState.Dormant && State != ObstacleState.Standing && State != ObstacleState.Telegraph) return;
            if (assembleT >= 0f) FinishAssembly();
            State = ObstacleState.Emerging;
            timer = 0f;
            landed = false;
            glow = 1f;
            SetCrack(0.03f, CrackHot);
            if (crack != null) crack.enabled = !IsHole;

            Vector3 p = SurfacePoint;
            switch (kind)
            {
                case ObstacleKind.BrokenColumn:
                case ObstacleKind.Column:
                    // tomba: a colisão só liga quando ela bate no chão
                    ChaseFx.Dust(transform.position + Vector3.up * 0.3f, Vector3.up, 8, TempleKit.DustColor, 2f, 0.8f, 0.7f);
                    ChaseAudio.At(ChaseSfx.Rumble, p, 0.8f, UnityEngine.Random.Range(0.7f, 0.85f));
                    break;
                case ObstacleKind.Hole:
                    if (holeTile != null) holeTile.Drop(true);
                    if (line != null) line.enabled = false;
                    SetHaze(0.7f);   // a boca do buraco fica acesa de vermelho até o jogador passar
                    Bounds hb = EmergedBounds;
                    Vector3 top = new Vector3(hb.center.x, 0f, hb.center.z);
                    ChaseFx.Dust(top, Vector3.up, 16, TempleKit.DustColor, 3f, 0.9f, 0.9f);
                    ChaseFx.Shards(top, Vector3.up, 12, 5f, shardColor, 0.16f, new Vector3(1.1f, 0f, 1.8f));
                    ChaseAudio.At(ChaseSfx.StoneBurst, top, 1f, UnityEngine.Random.Range(0.7f, 0.85f));
                    State = ObstacleState.Active;
                    landed = true;
                    Emerged?.Invoke(this);
                    break;
                default:
                    if (body != null)
                    {
                        body.gameObject.SetActive(true);
                        body.localPosition = hiddenOffset;
                    }
                    if (solid != null) solid.enabled = true;
                    SetGlow(glow);
                    ChaseFx.Shards(p, Vector3.up, 10, 6f, shardColor, 0.16f);
                    ChaseFx.Dust(p, Vector3.up, 14, TempleKit.DustColor, 3.2f, 0.9f, 0.8f);
                    ChaseAudio.At(ChaseSfx.StoneBurst, p, 1f, UnityEngine.Random.Range(0.85f, 1.1f));
                    Emerged?.Invoke(this);
                    break;
            }
        }

        /// <summary>A coluna bateu no chão: poeira ao longo dela, estilhaços, pancada.</summary>
        void Land()
        {
            landed = true;
            if (solid != null) solid.enabled = true;
            if (line != null) line.enabled = false;
            Bounds b = EmergedBounds;
            Vector3 c = new Vector3(b.center.x, 0.2f, b.center.z);
            ChaseFx.Dust(c, Vector3.up, 26, TempleKit.DustColor, 3.4f, 1f, 1f);
            ChaseFx.Shards(c, Vector3.up, 14, 6f, shardColor, 0.15f, new Vector3(b.extents.x, 0.1f, 0.5f));
            ChaseAudio.At(ChaseSfx.Thud, c, 1f, UnityEngine.Random.Range(0.55f, 0.7f));
            ChaseAudio.At(ChaseSfx.StoneBurst, c, 0.7f, UnityEngine.Random.Range(0.6f, 0.75f));
            glow = 0.7f;
            SetGlow(glow);
            Emerged?.Invoke(this);
        }

        /// <summary>Quebra (o jogador bateu ou o anjo passou por cima). Buraco não quebra: só marca.</summary>
        public void Shatter(Vector3 from, bool byPlayer)
        {
            if (State == ObstacleState.Dormant || State == ObstacleState.Broken || State == ObstacleState.Collapsed) return;
            if (IsHole) { if (byPlayer) WasHit = true; return; }
            if (byPlayer) WasHit = true;
            bool wasOut = State == ObstacleState.Active || State == ObstacleState.Emerging;
            if (!wasOut) return;   // em pé ou avisando: o anjo não derruba antes da hora
            State = ObstacleState.Broken;
            timer = 0f;
            if (line != null) line.enabled = false;
            if (solid != null) solid.enabled = false;
            RestoreCollision();
            SetCrack(0.03f, CrackHot * 0.5f);
            SetHaze(0f);

            Bounds b = WorldBounds;
            Vector3 dir = b.center - from;
            dir.y = Mathf.Max(0.2f, dir.y);
            int n = kind == ObstacleKind.Column ? 26 : 18;
            ChaseFx.Shards(b.center, dir.normalized, n, byPlayer ? 6f : 9f, shardColor, 0.2f, b.extents * 0.8f);
            ChaseFx.Dust(b.center, Vector3.up, 12, TempleKit.DustColor, 2.5f, 1f, 0.9f);
            ChaseAudio.At(ChaseSfx.Shatter, b.center, 1f, UnityEngine.Random.Range(0.8f, 1.05f));
            if (body != null) body.gameObject.SetActive(false);
            Shattered?.Invoke(this);
        }

        /// <summary>O caminho desmoronou embaixo: cai na fenda girando.</summary>
        public void Collapse()
        {
            if (State == ObstacleState.Collapsed) return;
            bool visible = body != null && body.gameObject.activeSelf && State != ObstacleState.Broken && State != ObstacleState.Dormant;
            State = ObstacleState.Collapsed;
            timer = 0f;
            assembleT = -1f;
            if (solid != null) solid.enabled = false;
            RestoreCollision();
            if (crack != null) crack.enabled = false;
            if (line != null) line.enabled = false;
            SetHaze(0f);
            if (!visible)
            {
                if (body != null) body.gameObject.SetActive(false);
                return;
            }
            var rng = new System.Random(Hash() * 7 + 3);
            fallVel = new Vector3(((float)rng.NextDouble() - 0.5f) * 2f, -1f, ((float)rng.NextDouble() - 0.5f) * 2f);
            spinAxis = new Vector3((float)rng.NextDouble() - 0.5f, 0.2f, (float)rng.NextDouble() - 0.5f).normalized;
            spin = 50f + (float)rng.NextDouble() * 90f;
        }

        /// <summary>O jogador fez vault por cima: não conta colisão nem near miss.</summary>
        public void MarkVaulted() => Vaulted = true;

        /// <summary>Semente estável por posição e tipo (a mesma peça cai igual toda vez).</summary>
        int Hash() => Mathf.RoundToInt(transform.position.z * 10f) * 73 + Mathf.RoundToInt(transform.position.x * 10f) * 31 + (int)kind * 7919;

        /// <summary>Volta para o pool (o módulo foi reciclado).</summary>
        public void Recycle()
        {
            RestoreCollision();
            ResetState();
            Chunk = null;
            holeTile = null;
            gameObject.SetActive(false);
        }

        void ResetState()
        {
            State = ObstacleState.Dormant;
            WasHit = false;
            Vaulted = false;
            passResolved = false;
            landed = false;
            minGapRatio = float.MaxValue;
            timer = 0f;
            glow = 0f;
            assembleT = -1f;
            if (body != null)
            {
                body.localPosition = FallsOver ? PivotHome : hiddenOffset;
                body.localRotation = Quaternion.identity;
                body.gameObject.SetActive(false);
            }
            if (solid != null) solid.enabled = false;
            if (crack != null) crack.enabled = false;
            if (line != null) line.enabled = false;
            SetHaze(0f);
            SetGlow(0f);
        }

        void RestoreCollision()
        {
            var runner = ChaseRunner.Instance;
            if (runner != null && solid != null) runner.ForgetObstacle(this);
        }

        // =====================================================================
        // Update
        // =====================================================================

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (assembleT >= 0f) TickAssembly(dt);
            switch (State)
            {
                case ObstacleState.Telegraph: TickTelegraph(dt); break;
                case ObstacleState.Emerging: TickEmerge(dt); TickHaze(dt); if (!FallsOver || landed) CheckPlayer(); break;
                case ObstacleState.Active: TickGlow(dt); TickHaze(dt); CheckPlayer(); break;
                case ObstacleState.Broken: TickBroken(dt); break;
                case ObstacleState.Collapsed: TickCollapse(dt); break;
            }
        }

        void TickAssembly(float dt)
        {
            assembleT += dt;
            const float dur = 1.6f;
            float k = Mathf.Clamp01(assembleT / dur);
            if (body != null)
            {
                float u = k - 1f;
                float e = 1f + 1.9f * u * u * u + 0.9f * u * u;   // ease-out-back suave
                body.localPosition = PivotHome + assembleFrom * (1f - e);
                body.localRotation = Quaternion.Slerp(assembleRot, Quaternion.identity, 1f - Mathf.Pow(1f - k, 3f));
            }
            SetGlow(0.6f * (1f - Mathf.Clamp01((assembleT - dur) / 1.2f)));   // acesa no voo, apaga depois de encaixar
            if (assembleT >= dur + 1.2f) FinishAssembly();
            else if (k >= 1f && body != null)
            {
                body.localPosition = PivotHome;
                body.localRotation = Quaternion.identity;
            }
        }

        void TickTelegraph(float dt)
        {
            timer += dt;
            float t = Mathf.Clamp01(timer / TelegraphTime);
            // a rachadura cresce rápido no começo e pulsa cada vez mais rápido
            float grow = 1f - (1f - t) * (1f - t);
            float pulse = 0.6f + 0.4f * Mathf.Sin(timer * Mathf.Lerp(7f, 22f, t));
            SetCrack(Mathf.Lerp(0.98f, 0.03f, grow), CrackHot * Mathf.Lerp(0.5f, 1.1f, t) * pulse);
            if (line != null) SetColor(line, LineColor * Mathf.Lerp(0.25f, 1f, t) * (0.7f + 0.3f * Mathf.Sin(timer * 16f)));

            if (FallsOver && body != null)
            {
                // a coluna balança cada vez mais na direção do caminho e os veios acendem em vermelho
                float a = WobbleMax * t * t + Mathf.Sin(timer * 15f) * 0.7f * t;
                body.localRotation = Quaternion.Euler(Mathf.Sin(timer * 11f) * 0.4f * t, 0f, -Mathf.Max(0f, a));
                SetGlow(Mathf.Lerp(0.2f, 1f, t) * pulse);
            }
            // névoa vermelha subindo de onde algo vai sair (ou abrir): cresce e pulsa cada vez mais rápido
            SetHaze(Mathf.Lerp(0.15f, 0.6f, t) * (0.75f + 0.25f * Mathf.Sin(timer * Mathf.Lerp(5f, 14f, t))));
            if (IsHole && holeTile != null) holeTile.Shake(t);

            dustTimer -= dt;
            if (dustTimer <= 0f)
            {
                dustTimer = Mathf.Lerp(0.16f, 0.06f, t);
                if (FallsOver)
                {
                    Vector3 top = SurfacePoint + UnityEngine.Random.insideUnitSphere * 0.4f;
                    ChaseFx.Dust(top, Vector3.down, 2, TempleKit.DustColor, 0.8f, 0.5f, 0.45f);
                    if (UnityEngine.Random.value < 0.4f) ChaseFx.Shards(top, Vector3.down, 1, 0.6f, shardColor, 0.07f);
                }
                else
                {
                    Bounds b = EmergedBounds;
                    Vector3 p = new Vector3(UnityEngine.Random.Range(b.min.x, b.max.x), 0.05f, UnityEngine.Random.Range(b.min.z, b.max.z));
                    ChaseFx.Dust(p, Vector3.up, 2, TempleKit.DustColor, 1.2f, 0.6f, 0.45f);
                }
            }
            if (timer >= TelegraphTime) Emerge();
        }

        void TickEmerge(float dt)
        {
            timer += dt;
            if (FallsOver)
            {
                float theta;
                if (timer < FallTime)
                {
                    float k = timer / FallTime;
                    theta = Mathf.Lerp(WobbleMax, 90f, k * k);   // cai acelerando
                }
                else
                {
                    if (!landed) Land();
                    float b = Mathf.Clamp01((timer - FallTime) / Mathf.Max(0.01f, emergeTime - FallTime));
                    theta = 90f - 5f * Mathf.Sin(Mathf.PI * b) * (1f - b);   // quica
                }
                if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, -theta);
                if (landed) TickGlow(dt);
                if (timer >= emergeTime)
                {
                    if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    State = ObstacleState.Active;
                }
                return;
            }

            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, emergeTime));
            if (body != null) body.localPosition = Vector3.LerpUnclamped(hiddenOffset, Vector3.zero, EaseOutBack(t));
            TickGlow(dt);
            if (t >= 1f)
            {
                if (body != null) body.localPosition = Vector3.zero;
                State = ObstacleState.Active;
            }
        }

        /// <summary>O pico do impacto apaga devagar até o brilho vivo (o obstáculo continua marcado até ser passado).</summary>
        void TickGlow(float dt)
        {
            if (glow <= 0f) return;
            glow = Mathf.Max(0f, glow - dt * 0.8f);
            SetGlow(Mathf.Max(LiveGlow, glow * glow));
        }

        /// <summary>Depois de sair: no buraco a névoa assenta e respira; nos que sobem ela some.</summary>
        void TickHaze(float dt)
        {
            if (haze == null || !haze.enabled) return;
            if (IsHole)
            {
                float target = 0.42f + 0.06f * Mathf.Sin(Time.time * 2.6f + transform.position.z);
                SetHaze(Mathf.MoveTowards(hazeLevel, target, dt * 0.4f));
            }
            else SetHaze(Mathf.MoveTowards(hazeLevel, 0f, dt * 1.1f));
        }

        void TickBroken(float dt)
        {
            if (timer > 1.6f) return;
            timer += dt;
            float t = Mathf.Clamp01(timer / 1.5f);
            SetCrack(0.03f, Color.Lerp(CrackHot * 0.5f, CrackCold, t));
        }

        void TickCollapse(float dt)
        {
            if (body == null || !body.gameObject.activeSelf) return;
            timer += dt;
            fallVel += Vector3.down * 22f * dt;
            transform.localPosition += fallVel * dt;
            transform.localRotation = Quaternion.AngleAxis(spin * dt, spinAxis) * transform.localRotation;
            if (timer > 2.6f) body.gameObject.SetActive(false);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        // =====================================================================
        // Jogador: colisão e near miss
        // =====================================================================

        void CheckPlayer()
        {
            var runner = ChaseRunner.Instance;
            if (runner == null || runner.Caught) return;
            if (IsHole) { CheckHole(runner); return; }
            if (WasHit || Vaulted || runner.Vaulting == this) return;

            Bounds b = WorldBounds;
            Vector3 feet = runner.FeetPosition;
            float r = runner.Radius, h = runner.Height;
            float pz = feet.z;
            if (pz + r < b.min.z - 1.5f) return;   // ainda longe

            if (pz - r > b.max.z + 0.3f)
            {
                // passou: decide o near miss uma vez
                if (!passResolved)
                {
                    passResolved = true;
                    if (minGapRatio < 1f) runner.OnNearMiss(this);
                }
                return;
            }

            bool yOverlap = feet.y < b.max.y - 0.02f && feet.y + h > b.min.y + 0.02f;
            bool xOverlap = feet.x + r > b.min.x + 0.15f && feet.x - r < b.max.x - 0.15f;   // raspar de lado não conta
            bool zOverlap = pz + r > b.min.z - 0.12f && pz - r < b.max.z + 0.12f;          // a cápsula para na pele da caixa
            if (xOverlap && yOverlap && zOverlap)
            {
                WasHit = true;
                Vector3 point = new Vector3(Mathf.Clamp(feet.x, b.min.x, b.max.x), Mathf.Clamp(feet.y + h * 0.5f, b.min.y, b.max.y), b.min.z);
                runner.HitObstacle(this, point);
                return;
            }

            if (pz + r > b.min.z - 0.3f)
            {
                float near = runner.Tuning != null ? runner.Tuning.nearMissDistance : 0.55f;
                if (yOverlap)
                {
                    float gx = Mathf.Max(b.min.x - (feet.x + r), (feet.x - r) - b.max.x);
                    minGapRatio = Mathf.Min(minGapRatio, Mathf.Max(0f, gx) / near);
                }
                else if (xOverlap)
                {
                    float gy = Mathf.Max(b.min.y - (feet.y + h), feet.y - b.max.y);
                    minGapRatio = Mathf.Min(minGapRatio, Mathf.Max(0f, gy) / 0.15f);
                }
            }
        }

        /// <summary>Buraco: o centro da cápsula dentro da boca e os pés abaixo de −0,3 m.</summary>
        void CheckHole(ChaseRunner runner)
        {
            Bounds b = EmergedBounds;
            Vector3 feet = runner.FeetPosition;
            if (feet.y > b.max.y || feet.y < b.min.y) return;
            if (feet.x < b.min.x || feet.x > b.max.x || feet.z < b.min.z - 0.3f || feet.z > b.max.z + 0.3f) return;
            if (!WasHit)
            {
                WasHit = true;
                runner.HitObstacle(this, new Vector3(feet.x, 0f, feet.z));
            }
            else runner.RescueFromHole();
        }

        // =====================================================================
        // Cor por renderer (sem criar material)
        // =====================================================================

        void SetCrack(float cutoff, Color color)
        {
            if (crack == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetFloat(CutoffId, cutoff);
            mpb.SetColor(BaseColorId, color);
            crack.SetPropertyBlock(mpb);
        }

        static void SetColor(Renderer r, Color c)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(BaseColorId, c);
            r.SetPropertyBlock(mpb);
        }

        /// <summary>Veios vermelhos (mapa de emissão dos materiais Corrupt*; na laje que sobe, as juntas).</summary>
        void SetGlow(float amount)
        {
            if (bodyRenderers == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var r in bodyRenderers)
            {
                if (r == null) continue;
                if (amount <= 0.001f) { r.SetPropertyBlock(null); continue; }
                mpb.Clear();
                mpb.SetColor(EmissionId, TempleKit.CorruptGlow * (0.45f * amount));
                r.SetPropertyBlock(mpb);
            }
        }

        void SetHaze(float a)
        {
            if (haze == null) return;
            hazeLevel = Mathf.Max(0f, a);
            bool on = hazeLevel > 0.005f;
            if (haze.enabled != on) haze.enabled = on;
            if (on) SetColor(haze, new Color(HazeColor.r, HazeColor.g, HazeColor.b, hazeLevel));
        }
    }
}
