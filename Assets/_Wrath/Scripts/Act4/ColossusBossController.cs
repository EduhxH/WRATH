using System;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// O Serafim Colosso Escalável: máquina de estados do voo, do acesso e da luta.
    ///  Dormant → Transforming (o Anjo absorve centenas de blocos e vira o Colosso de ~50 m)
    ///  → Circling: voa em volta do arquipélago (raio 90 m) olhando para o jogador; de tempos em tempos ataca
    ///    (rajada da asa / chuva de blocos). A luz da espada refletida nos olhos dele (ReceiveGlare) o irrita →
    ///  → Provoked (ruge, encara) → Diving (mergulha ao lado da ilha do jogador) → Planted (a asa de baixo apoiada
    ///    na ilha vira rampa por plantTime, mais um pouco enquanto o jogador sobe) → Lifting →
    ///  → Roaming (com o jogador em cima: passeio largo, inclinação ≤ maxBank, tremores violentos de tempos em tempos;
    ///    no Sigilo III, quase constantes) → Stagger depois de cada Sigilo → ... → Dying (BlackHoleEndingSequence).
    /// Se o jogador cai, volta a Circling (a rede de segurança do mundo o pega).
    /// A barra de chefe usa um EnemyHealth "procurador" invulnerável longe de tudo (SetHealth = soma dos Sigilos).
    /// Ordem -70: move a raiz e anima o corpo antes do carregamento do jogador (-60).
    /// </summary>
    [DefaultExecutionOrder(-70)]
    [RequireComponent(typeof(ColossusBody))]
    public class ColossusBossController : MonoBehaviour
    {
        public enum State { Dormant, Transforming, Circling, Provoked, Diving, Planted, Lifting, Roaming, Stagger, Dying }

        public static ColossusBossController Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();

        public ColossusBody Body { get; private set; }
        public State Current { get; private set; } = State.Dormant;
        public int SigilIndex { get; private set; }
        public Sigil[] Sigils { get; private set; } = new Sigil[0];
        public Sigil CurrentSigil => SigilIndex >= 0 && SigilIndex < Sigils.Length ? Sigils[SigilIndex] : null;
        public float Glare01 => Mathf.Clamp01(glare / Mathf.Max(0.05f, tuning.glareToProvoke));
        public bool ShakeTelegraph => shakePhase == 1;
        public bool Shaking => shakePhase == 2;
        /// <summary>Voando com o jogador (ou acabando de levantar/atordoado): cair dele aciona o resgate da escalada.</summary>
        public bool InFlight => Current == State.Roaming || Current == State.Stagger || Current == State.Lifting;
        public bool PlayerAboard { get; private set; }
        public EnemyHealth Proxy { get; private set; }
        public Vector3 EyePosition => Body != null && Body.EyePoint != null ? Body.EyePoint.position : transform.position;
        /// <summary>O jogador pode provocar agora (está voando em volta, sem atacar).</summary>
        public bool CanBeProvoked => Current == State.Circling && attackPhase == 0;

        public event Action TransformationFinished;
        public event Action Provoked;
        public event Action PlantedRamp;
        public event Action<int> SigilBroken;
        public event Action AllSigilsBroken;
        public event Action ShakeStarted;

        ManifoldProceduralWorld world;
        ColossusClimbAndStamina climb;
        float stateTime, glare, lastGlareTime = -10f, lastFlapCycle, transformDuration = 8f;

        // voo
        Vector3 pos, vel;
        Quaternion rot = Quaternion.identity;
        float circleAngle, roamAngle;
        Vector3 center;

        // rampa
        Vector3 plantPoint, plantPos, fromPos;
        Quaternion plantRot, fromRot;
        float plantHold;
        float notAboardTime;

        // tremor
        int shakePhase;
        float shakeClock, nextShake, shakeLen;

        // ataques
        int attackPhase;
        float attackClock, nextAttack;
        bool attackIsGust;
        readonly List<VolleyBlock> volley = new List<VolleyBlock>();

        class VolleyBlock
        {
            public Transform block;
            public MeshRenderer marker;
            public Vector3 from, to, control;
            public float start, duration;
            public bool whistled;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            Body = GetComponent<ColossusBody>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Proxy != null) Destroy(Proxy.gameObject);
        }

        // =====================================================================
        // Preparação
        // =====================================================================

        /// <summary>Monta o corpo (escondido) e os Sigilos. center = centro do arquipélago.</summary>
        public void Init(Act4Tuning t, ManifoldProceduralWorld w, ColossusClimbAndStamina c, Vector3 worldCenter)
        {
            if (t != null) tuning = t;
            world = w;
            climb = c;
            center = worldCenter;
            Body.Build(tuning.seed + 17);
            Sigils = new Sigil[3];
            for (int i = 0; i < 3; i++)
            {
                Sigils[i] = Sigil.Create(Body.SigilAnchor(i), i, tuning.sigilHealth);
                Sigils[i].Shattered += OnSigilShattered;
                Sigils[i].Stabbed += OnSigilStabbed;
            }
            var proxyGo = new GameObject("[ColossusHealthProxy]");
            proxyGo.transform.position = new Vector3(0f, -5000f, 0f);
            Proxy = proxyGo.AddComponent<EnemyHealth>();
            Proxy.displayName = "THE COLOSSAL SERAPH";
            Proxy.isBoss = true;
            Proxy.destroyOnDeath = false;
            Proxy.ResetHealth(tuning.sigilHealth * 3f);
            Proxy.Invulnerable = true;
            pos = transform.position;
            rot = transform.rotation;
            // até a transformação o corpo não existe: nada visível, nada sólido, Sigilos desligados
            SetDormant(true);
            var audio = AbyssAudio.Instance;
            if (audio != null) audio.AttachHum(Body.CorePoint);
        }

        void SetDormant(bool dormant)
        {
            Body.SetBodyVisible(!dormant);
            Body.SetSolid(!dormant);
            Body.SetAngelVisible(!dormant);
            foreach (var s in Sigils) if (s != null) s.gameObject.SetActive(!dormant);
        }

        /// <summary>A transformação: o Anjo aparece no ponto 'corePos' e absorve os blocos por 'duration' segundos.</summary>
        public void BeginTransformation(Vector3 corePos, Vector3 faceTowards, float duration)
        {
            Vector3 f = faceTowards - corePos;
            f.y = 0f;
            rot = Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward, Vector3.up);
            pos = corePos - rot * new Vector3(0f, 17.8f, 0.6f);
            ApplyRoot();
            Physics.SyncTransforms();
            Body.SetAngelVisible(true);
            Body.Flap = 0.15f;
            Body.Assemble(duration, r => world != null ? world.SpiralPoint(r) : corePos + UnityEngine.Random.onUnitSphere * 90f);
            Current = State.Transforming;
            stateTime = 0f;
            transformDuration = Mathf.Max(0.5f, duration);
            if (Body.Angel != null) Body.Angel.SetHaloBoost(1f);
            AngelFX.Flash(corePos, 8f, AbyssKit.GoldGlow, 0.6f, 16f);
            AbyssAudio.At(AbyssSfx.Reveal, corePos, 1f, 0.7f, 300f);
        }

        /// <summary>Fim da transformação: o corpo vira chão, os enfeites acendem, os Sigilos existem.</summary>
        void FinishBody()
        {
            SetDormant(false);
            Physics.SyncTransforms();
        }

        /// <summary>Checkpoint: Colosso já formado, voando em volta, Sigilos anteriores já quebrados (sem efeitos).</summary>
        public void RestoreAtSigil(int index, Vector3 corePos)
        {
            index = Mathf.Clamp(index, 0, Sigils.Length);
            for (int i = 0; i < index; i++)
                if (Sigils[i] != null) Sigils[i].BreakSilently();
            if (index >= 1) Body.ParalyseWing();
            SigilIndex = index;
            Vector3 f = center - corePos;
            f.y = 0f;
            rot = Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward, Vector3.up);
            pos = corePos - rot * new Vector3(0f, 17.8f, 0.6f);
            vel = Vector3.zero;
            circleAngle = Mathf.Atan2(pos.z - center.z, pos.x - center.x);
            ApplyRoot();
            FinishBody();
            if (index >= 2) Body.OpenNiche(true);   // depois do FinishBody (ele religa os colisores do corpo)
            if (Body.Angel != null) Body.Angel.SetHaloBoost(0.2f);
            StartFight();
        }

        void StartFight()
        {
            Current = State.Circling;
            stateTime = 0f;
            Body.Flap = 1f;
            nextAttack = RandomRange(tuning.attackInterval) * 0.7f;
            attackClock = 0f;
            if (CurrentSigil != null) CurrentSigil.SetActive(true);
            UpdateProxy();
            GameEvents.RaiseBossStarted(Proxy);
            var audio = AbyssAudio.Instance;
            if (audio != null) audio.HumLevel = 1f;
        }

        static float RandomRange(Vector2 r) => UnityEngine.Random.Range(Mathf.Min(r.x, r.y), Mathf.Max(r.x, r.y));

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Current == State.Dormant) return;
            stateTime += dt;
            var player = WrathPlayer.Instance;
            Vector3 pp = player != null ? player.Center : center;
            PlayerAboard = climb != null && climb.OnColossus;

            switch (Current)
            {
                case State.Transforming: TickTransforming(dt); break;
                case State.Circling: TickCircling(dt, pp); break;
                case State.Provoked: TickProvoked(dt, pp); break;
                case State.Diving: TickDiving(dt); break;
                case State.Planted: TickPlanted(dt); break;
                case State.Lifting: TickLifting(dt); break;
                case State.Roaming: TickRoaming(dt); break;
                case State.Stagger: TickStagger(dt); break;
                case State.Dying: TickDying(dt); break;
            }

            TickShake(dt);
            TickVolley();
            ApplyRoot();

            // corpo
            glare = Time.time - lastGlareTime > 0.15f ? Mathf.Max(0f, glare - dt * 0.6f) : glare;
            Body.EyeGlow = 1f + Glare01 * 2.5f + (Current == State.Provoked ? 2f : 0f);
            Body.LookTarget = player != null ? player.EyePosition : (Vector3?)null;
            // cabeça parada com o jogador da gola para cima: as runas do lado dela não fogem da mão
            bool onHead = PlayerAboard && player != null && Body.Head.InverseTransformPoint(player.transform.position).y > -2.5f;
            Body.HeadLook = Mathf.MoveTowards(Body.HeadLook, onHead ? 0f : PlayerAboard ? 0.25f : 1f, dt);
            Body.Animate(dt, Time.time);
            FlapSound();
            if (climb != null)
            {
                climb.ShakeActive = shakePhase == 2;
                climb.ShakeWarning = shakePhase == 1;
                climb.RescueArmed = InFlight;
            }
            var audio = AbyssAudio.Instance;
            if (audio != null)
            {
                audio.RumbleLevel = shakePhase == 2 ? 1f : shakePhase == 1 ? 0.35f : 0f;
                audio.WindLevel = PlayerAboard ? 0.55f : 0.25f;
            }
        }

        void ApplyRoot()
        {
            Vector3 jitter = Vector3.zero;
            if (shakePhase == 2)
            {
                float t = Time.time * 11f;
                jitter = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(t, 5.1f) - 0.5f, Mathf.PerlinNoise(t, 9.7f) - 0.5f) * 0.8f;
            }
            transform.SetPositionAndRotation(pos + jitter, rot);
        }

        void FlapSound()
        {
            float cycle = Mathf.Floor(Body.FlapPhase / (Mathf.PI * 2f));
            if (cycle != lastFlapCycle)
            {
                lastFlapCycle = cycle;
                if (Body.Flap > 0.3f && Current != State.Transforming)
                    AbyssAudio.At(AbyssSfx.Flap, Body.CorePoint.position, 0.55f * Body.Flap, UnityEngine.Random.Range(0.85f, 1f), 260f);
            }
        }

        // ---------------- Transformação ----------------

        void TickTransforming(float dt)
        {
            float k = stateTime / transformDuration;
            if (world != null) world.SpiralAbsorb = Mathf.Clamp01(k * 1.2f);
            Body.Flap = Mathf.Lerp(0.15f, 1f, Mathf.Clamp01((k - 0.6f) / 0.4f));
            var cam = WrathPlayer.Instance != null ? WrathPlayer.Instance.Camera : null;
            if (cam != null && UnityEngine.Random.value < dt * 3f) cam.AddTrauma(0.05f + 0.1f * Mathf.Clamp01(k));
            // espera os blocos do corpo chegarem (com um teto, caso a montagem de alguma ilha ainda esteja rodando)
            bool settled = BlockAssembler.Get().ActiveJobs == 0 || stateTime >= transformDuration + 4f;
            if (stateTime >= transformDuration + 1.2f && settled)
            {
                AbyssAudio.Play2D(AbyssSfx.Roar, 1f, 0.85f);
                if (cam != null) cam.AddTrauma(0.6f);
                if (Body.Angel != null) Body.Angel.SetHaloBoost(0.2f);
                FinishBody();
                AngelFX.Flash(Body.CorePoint.position, 12f, AbyssKit.GoldGlow, 0.5f, 18f);
                circleAngle = Mathf.Atan2(pos.z - center.z, pos.x - center.x);
                StartFight();
                TransformationFinished?.Invoke();
            }
        }

        // ---------------- Voo em círculo ----------------

        void TickCircling(float dt, Vector3 playerPos)
        {
            float r = tuning.circleRadius;
            circleAngle += tuning.circleSpeed / Mathf.Max(10f, r) * dt;
            Vector3 radial = new Vector3(Mathf.Cos(circleAngle), 0f, Mathf.Sin(circleAngle));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            Vector3 target = center + radial * r + Vector3.up * (tuning.circleHeight + 5f * Mathf.Sin(Time.time * 0.35f));
            pos = Vector3.SmoothDamp(pos, target, ref vel, 2.2f, 30f, dt);
            Vector3 toPlayer = playerPos - pos;
            toPlayer.y = 0f;
            Vector3 face = Vector3.Slerp(tangent, toPlayer.normalized, 0.55f);
            Quaternion want = Quaternion.LookRotation(face, Vector3.up) * Quaternion.Euler(0f, 0f, 12f);
            rot = Quaternion.Slerp(rot, want, 1f - Mathf.Exp(-1.5f * dt));
            Body.Flap = Mathf.MoveTowards(Body.Flap, attackPhase == 1 && attackIsGust ? 1.6f : 1f, dt);
            Body.FlapRate = attackPhase == 1 && attackIsGust ? 1.3f : 0.55f;
            Body.Stagger = Mathf.MoveTowards(Body.Stagger, 0f, dt);
            TickAttacks(dt, playerPos);
            // pulou nele de uma ilha quando passou perto: leva o jogador junto
            if (PlayerAboard) BeginRoaming();
        }

        /// <summary>A luz da espada está nos olhos (chamado a cada quadro pelo SotCSwordController).</summary>
        public void ReceiveGlare(float dt)
        {
            if (!CanBeProvoked) return;
            if (Time.time - lastGlareTime > 0.4f) AbyssAudio.At(AbyssSfx.Glare, EyePosition, 0.9f, 1f, 260f);
            lastGlareTime = Time.time;
            glare += dt;
            if (glare >= tuning.glareToProvoke) Provoke();
        }

        void Provoke()
        {
            glare = 0f;
            Current = State.Provoked;
            stateTime = 0f;
            AbyssAudio.Play2D(AbyssSfx.Roar, 0.9f, 1f);
            var cam = WrathPlayer.Instance != null ? WrathPlayer.Instance.Camera : null;
            if (cam != null) cam.AddTrauma(0.35f);
            Provoked?.Invoke();
        }

        void TickProvoked(float dt, Vector3 playerPos)
        {
            // para e encara o jogador, depois mergulha
            vel = Vector3.Lerp(vel, Vector3.zero, 1f - Mathf.Exp(-2f * dt));
            pos += vel * dt;
            Vector3 toPlayer = playerPos - pos;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f) rot = Quaternion.Slerp(rot, Quaternion.LookRotation(toPlayer.normalized, Vector3.up), 1f - Mathf.Exp(-2.5f * dt));
            Body.Flap = 1.3f;
            if (stateTime < 1.4f) return;
            if (world == null || !world.GetPlantTarget(WrathPlayer.Instance != null ? WrathPlayer.Instance.transform.position : center, pos, out Vector3 point, out Vector3 inward, out _))
            {
                Current = State.Circling;
                return;
            }
            // pose da rampa: lado direito virado para a ilha, asa de baixo reta descendo ~24° até o ponto
            plantPoint = point + Vector3.down * 0.3f;
            Vector3 right = inward;
            Vector3 fwd = Vector3.Cross(right, Vector3.up).normalized;
            plantRot = Quaternion.LookRotation(fwd, Vector3.up);
            float len = ColossusBody.LowerWingLength;
            const float slope = 24f * Mathf.Deg2Rad;
            Vector3 wingRoot = plantPoint - right * (len * Mathf.Cos(slope)) + Vector3.up * (len * Mathf.Sin(slope));
            plantPos = wingRoot - plantRot * ColossusBody.LowerWingRootLocal(1);
            fromPos = pos;
            fromRot = rot;
            Body.PlantSide = 1;
            Body.PlantPoint = plantPoint;
            Current = State.Diving;
            stateTime = 0f;
            AbyssAudio.At(AbyssSfx.Gust, Body.CorePoint.position, 1f, 0.7f, 260f);
        }

        void TickDiving(float dt)
        {
            float k = Mathf.Clamp01(stateTime / Mathf.Max(0.2f, tuning.diveTime));
            float e = AbyssKit.EaseInOut(k);
            Vector3 mid = (fromPos + plantPos) * 0.5f + Vector3.up * 12f;
            Vector3 a = Vector3.Lerp(fromPos, mid, e);
            Vector3 b = Vector3.Lerp(mid, plantPos, e);
            pos = Vector3.Lerp(a, b, e);
            rot = Quaternion.Slerp(fromRot, plantRot, AbyssKit.EaseInOut(Mathf.Clamp01(k * 1.3f)));
            Body.Plant = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.5f) / 0.5f));
            Body.Flap = Mathf.Lerp(1.2f, 0.4f, k);
            vel = Vector3.zero;
            if (k < 1f) return;
            pos = plantPos;
            rot = plantRot;
            Body.Plant = 1f;
            Current = State.Planted;
            stateTime = 0f;
            plantHold = tuning.plantTime;
            AbyssAudio.At(AbyssSfx.Impact, plantPoint, 1f, 0.6f, 120f);
            AngelFX.RingBurst(plantPoint + Vector3.up * 0.2f, 1.5f, 30, AbyssKit.MoteColor, 2f, 6f, 0.3f, 0.7f);
            var cam = WrathPlayer.Instance != null ? WrathPlayer.Instance.Camera : null;
            if (cam != null) cam.AddTrauma(0.3f);
            PlantedRamp?.Invoke();
        }

        void TickPlanted(float dt)
        {
            pos = plantPos;
            rot = plantRot;
            Body.Plant = 1f;
            Body.Flap = 0.35f;
            // jogador subindo a rampa: espera (até plantExtendMax a mais). Já saiu da asa para o corpo: decola logo.
            float maxHold = tuning.plantTime + tuning.plantExtendMax;
            bool onWing = PlayerAboard && PlayerOnLowerWing();
            if (onWing) plantHold = Mathf.Clamp(stateTime + 1.2f, plantHold, maxHold);
            else if (PlayerAboard) plantHold = Mathf.Min(plantHold, Mathf.Max(stateTime + 1.5f, 2f));
            if (stateTime < plantHold) return;
            fromPos = pos;
            fromRot = rot;
            Current = State.Lifting;
            stateTime = 0f;
            AbyssAudio.At(AbyssSfx.Flap, Body.CorePoint.position, 1f, 0.8f, 260f);
        }

        bool PlayerOnLowerWing()
        {
            var p = WrathPlayer.Instance;
            if (p == null) return false;
            var wing = Body.LowerWing(1);
            Vector3 local = wing.InverseTransformPoint(p.transform.position);
            return local.x > 1.5f && local.x < ColossusBody.LowerWingLength + 1f && Mathf.Abs(local.z) < 3f;
        }

        void TickLifting(float dt)
        {
            float k = Mathf.Clamp01(stateTime / Mathf.Max(0.2f, tuning.liftTime));
            float e = AbyssKit.EaseInOut(k);
            Body.Plant = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2f));
            Body.Flap = Mathf.Lerp(0.6f, 1f, k);
            Vector3 up = fromPos + Vector3.up * 14f + (fromRot * Vector3.forward) * 10f;
            pos = Vector3.Lerp(fromPos, up, e);
            rot = Quaternion.Slerp(fromRot, Quaternion.LookRotation(fromRot * Vector3.forward, Vector3.up), e);
            vel = (up - fromPos) / Mathf.Max(0.2f, tuning.liftTime);
            if (k < 1f) return;
            Body.Plant = 0f;
            if (PlayerAboard) BeginRoaming();
            else
            {
                Current = State.Circling;
                stateTime = 0f;
                circleAngle = Mathf.Atan2(pos.z - center.z, pos.x - center.x);
            }
        }

        // ---------------- Passeio com o jogador em cima ----------------

        void BeginRoaming()
        {
            Current = State.Roaming;
            stateTime = 0f;
            Body.Plant = 0f;
            roamAngle = Mathf.Atan2(pos.z - center.z, pos.x - center.x);
            notAboardTime = 0f;
            ScheduleShake();
            attackPhase = 0;
        }

        void TickRoaming(float dt)
        {
            float r = tuning.roamRadius;
            float speed = tuning.roamSpeed * (shakePhase == 2 ? 0.5f : 1f);
            roamAngle += speed / Mathf.Max(10f, r) * dt;
            Vector3 radial = new Vector3(Mathf.Cos(roamAngle), 0f, Mathf.Sin(roamAngle));
            Vector3 target = center + radial * r + Vector3.up * (tuning.circleHeight - 6f + 6f * Mathf.Sin(roamAngle * 2f));
            Vector3 prev = pos;
            pos = Vector3.SmoothDamp(pos, target, ref vel, 2.5f, tuning.roamSpeed * 1.6f, dt);
            Vector3 v = (pos - prev) / dt;
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            if (flat.sqrMagnitude > 0.25f)
            {
                // inclinação suave para dentro da curva (≤ maxBank): o jogador consegue ficar em pé
                float turn = Vector3.SignedAngle(rot * Vector3.forward, flat, Vector3.up);
                float bank = Mathf.Clamp(-turn * 0.6f, -tuning.maxBank, tuning.maxBank);
                Quaternion want = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
                rot = Quaternion.Slerp(rot, want, 1f - Mathf.Exp(-0.8f * dt));
            }
            Body.Flap = Mathf.MoveTowards(Body.Flap, 0.8f, dt);
            Body.FlapRate = 0.5f;
            Body.Stagger = Mathf.MoveTowards(Body.Stagger, 0f, dt * 0.5f);

            if (shakePhase == 0)
            {
                shakeClock += dt;
                if (shakeClock >= nextShake) StartShake();
            }

            bool inFrame = climb != null && climb.InFrame && climb.Frame != null && climb.Frame.colossus;
            notAboardTime = PlayerAboard || inFrame ? 0f : notAboardTime + dt;
            if (notAboardTime > 1.5f)
            {
                Current = State.Circling;
                stateTime = 0f;
                circleAngle = Mathf.Atan2(pos.z - center.z, pos.x - center.x);
                StopShake();
            }
        }

        void ScheduleShake()
        {
            shakeClock = 0f;
            nextShake = RandomRange(SigilIndex >= 2 ? tuning.finalShakeInterval : tuning.roamShakeInterval);
        }

        void StartShake()
        {
            if (shakePhase != 0) return;
            shakePhase = 1;
            shakeClock = 0f;
            shakeLen = SigilIndex >= 2 ? tuning.finalShakeTime : tuning.shakeTime;
            AbyssAudio.At(AbyssSfx.Groan, Body.CorePoint.position, 1f, 1f, 200f);
            ShakeStarted?.Invoke();
        }

        void StopShake()
        {
            shakePhase = 0;
            ScheduleShake();
        }

        void TickShake(float dt)
        {
            if (shakePhase == 0) { Body.Shake = Mathf.MoveTowards(Body.Shake, 0f, dt * 3f); return; }
            shakeClock += dt;
            if (shakePhase == 1)
            {
                Body.Shake = 0.12f;
                if (shakeClock >= tuning.shakeTelegraph)
                {
                    shakePhase = 2;
                    shakeClock = 0f;
                    AbyssAudio.Play2D(AbyssSfx.Roar, 0.6f, 1.15f);
                }
            }
            else
            {
                Body.Shake = Mathf.Clamp01(Mathf.Min(shakeClock / 0.25f, (shakeLen - shakeClock) / 0.4f));
                if (shakeClock >= shakeLen) StopShake();
            }
        }

        // ---------------- Sigilos ----------------

        void OnSigilStabbed(Sigil s, float damage)
        {
            UpdateProxy();
            if (Current == State.Roaming && shakePhase == 0 && UnityEngine.Random.value < tuning.reactiveShakeChance)
            {
                shakeClock = 0f;
                nextShake = 0.35f;
            }
            AbyssAudio.Play2D(AbyssSfx.Groan, 0.5f, 1.3f);
        }

        void OnSigilShattered(Sigil s)
        {
            UpdateProxy();
            int index = s.Index;
            if (Current == State.Dying) return;
            if (index == 0) Body.ParalyseWing();
            else if (index == 1) Body.OpenNiche(false);
            StopShake();
            SigilIndex = index + 1;
            SigilBroken?.Invoke(index);
            if (SigilIndex >= Sigils.Length)
            {
                Current = State.Dying;
                stateTime = 0f;
                AllSigilsBroken?.Invoke();
                return;
            }
            Current = State.Stagger;
            stateTime = 0f;
            AbyssAudio.Play2D(AbyssSfx.Roar, 1f, 1.2f);
        }

        void TickStagger(float dt)
        {
            Body.Stagger = stateTime < tuning.staggerTime * 0.7f ? 1f : Mathf.MoveTowards(Body.Stagger, 0f, dt * 2f);
            Body.Flap = 0.35f;
            vel = Vector3.Lerp(vel, Vector3.down * 1.2f, 1f - Mathf.Exp(-1.5f * dt));
            pos += vel * dt;
            if (stateTime < tuning.staggerTime) return;
            if (CurrentSigil != null) CurrentSigil.SetActive(true);
            if (PlayerAboard) BeginRoaming();
            else
            {
                Current = State.Circling;
                stateTime = 0f;
                circleAngle = Mathf.Atan2(pos.z - center.z, pos.x - center.x);
            }
        }

        void TickDying(float dt)
        {
            Body.Stagger = 1f;
            Body.Flap = Mathf.MoveTowards(Body.Flap, 0.1f, dt * 0.5f);
            vel = Vector3.Lerp(vel, Vector3.zero, 1f - Mathf.Exp(-1f * dt));
            pos += vel * dt;
        }

        void UpdateProxy()
        {
            if (Proxy == null) return;
            float sum = 0f;
            foreach (var s in Sigils) if (s != null) sum += s.Health;
            Proxy.SetHealth(sum);
        }

        /// <summary>Para o voo e o tremor (o fim assume).</summary>
        public void Freeze()
        {
            Current = State.Dying;
            StopShake();
            vel = Vector3.zero;
            ClearVolley();
            if (climb != null) climb.ShakeActive = false;
        }

        // =====================================================================
        // Ataques (só com o jogador nas ilhas)
        // =====================================================================

        void TickAttacks(float dt, Vector3 playerPos)
        {
            attackClock += dt;
            if (attackPhase == 0)
            {
                if (attackClock < nextAttack || glare > 0.2f) return;
                attackPhase = 1;
                attackClock = 0f;
                attackIsGust = Vector3.Distance(Body.CorePoint.position, playerPos) < 85f && UnityEngine.Random.value < 0.5f;
                if (attackIsGust) AbyssAudio.At(AbyssSfx.Gust, Body.CorePoint.position, 0.8f, 0.6f, 260f);
                else LaunchVolley(playerPos);
                return;
            }
            if (attackIsGust && attackPhase == 1 && attackClock >= 1.1f)
            {
                attackPhase = 2;
                Gust(playerPos);
            }
            if (attackClock >= 3f)
            {
                attackPhase = 0;
                attackClock = 0f;
                nextAttack = RandomRange(tuning.attackInterval);
            }
        }

        void Gust(Vector3 playerPos)
        {
            AbyssAudio.Play2D(AbyssSfx.Gust, 1f, 1f);
            var player = WrathPlayer.Instance;
            if (player == null || PlayerAboard) return;
            Vector3 from = Body.CorePoint.position;
            Vector3 d = playerPos - from;
            if (d.magnitude > 95f) return;
            Vector3 push = new Vector3(d.x, 0f, d.z).normalized;
            player.Motor.AddImpulse(push * 11f + Vector3.up * 5f);
            player.Health.TakeDamage(new DamageInfo(tuning.gustDamage, playerPos, push, DamageType.Environment, gameObject, false, 0f, "colossus_gust"));
            AngelFX.Burst(playerPos, -push, 30, AbyssKit.MoteColor, 6f, 18f, 0.6f, 0.06f, 0.18f, 0.4f, 0.9f, 2f);
        }

        void LaunchVolley(Vector3 playerPos)
        {
            var player = WrathPlayer.Instance;
            if (player == null) return;
            Vector3 hv = player.Motor.Velocity;
            hv.y = 0f;
            int n = UnityEngine.Random.Range(6, 9);
            float ground = player.transform.position.y;
            for (int i = 0; i < n; i++)
            {
                float dur = UnityEngine.Random.Range(1.7f, 2.3f);
                Vector3 target = player.transform.position + hv * (dur * 0.4f);
                if (i > 0) target += new Vector3(UnityEngine.Random.Range(-7f, 7f), 0f, UnityEngine.Random.Range(-7f, 7f));
                target.y = ground;
                if (Physics.Raycast(target + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    target = hit.point;
                Vector3 from = Body.CorePoint.position + UnityEngine.Random.insideUnitSphere * 8f;
                var block = AbyssKit.Block(null, from, Vector3.one * UnityEngine.Random.Range(1.4f, 2.2f), UnityEngine.Random.rotation,
                    i % 2 == 0 ? AbyssKit.Red : AbyssKit.Teal, false, true, "VolleyBlock");
                var marker = AngelFX.MeshObject("VolleyMark", AngelFX.Annulus, WrathMaterials.HolyGlow);
                marker.transform.position = target + Vector3.up * 0.06f;
                marker.transform.localScale = Vector3.one * 2.6f;
                AngelFX.SetColor(marker, new Color(2.2f, 0.25f, 0.2f, 0.9f));
                volley.Add(new VolleyBlock
                {
                    block = block,
                    marker = marker,
                    from = from,
                    to = target,
                    control = (from + target) * 0.5f + Vector3.up * 30f,
                    start = Time.time + i * 0.12f,
                    duration = dur,
                });
            }
        }

        void TickVolley()
        {
            float now = Time.time;
            for (int i = volley.Count - 1; i >= 0; i--)
            {
                var v = volley[i];
                if (v.block == null) { volley.RemoveAt(i); continue; }
                float k = (now - v.start) / v.duration;
                if (v.marker != null)
                {
                    float pulse = 0.6f + 0.4f * Mathf.Sin(now * 14f);
                    AngelFX.SetColor(v.marker, new Color(2.2f, 0.25f, 0.2f, 0.9f) * pulse * Mathf.Clamp01(k * 3f));
                }
                if (k < 0f) continue;
                if (!v.whistled && k > 0.35f)
                {
                    v.whistled = true;
                    AbyssAudio.At(AbyssSfx.Whistle, v.to, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f), 70f);
                }
                if (k < 1f)
                {
                    Vector3 a = Vector3.Lerp(v.from, v.control, k);
                    Vector3 b = Vector3.Lerp(v.control, v.to, k);
                    v.block.position = Vector3.Lerp(a, b, k);
                    v.block.rotation *= Quaternion.Euler(240f * Time.deltaTime, 160f * Time.deltaTime, 0f);
                    continue;
                }
                // impacto
                AbyssAudio.At(AbyssSfx.Impact, v.to, 0.9f, UnityEngine.Random.Range(0.9f, 1.15f), 70f);
                AngelFX.Burst(v.to, Vector3.up, 24, AbyssKit.CyanGlow, 4f, 12f, 0.9f, 0.08f, 0.25f, 0.3f, 0.7f);
                var player = WrathPlayer.Instance;
                if (player != null && !player.Health.IsDead)
                {
                    Vector3 d = player.Center - v.to;
                    if (d.magnitude < 2.8f)
                        player.Health.TakeDamage(new DamageInfo(tuning.volleyDamage, v.to, d.normalized, DamageType.Projectile, gameObject, false, 8f, "colossus_volley"));
                }
                if (v.marker != null) Destroy(v.marker.gameObject);
                BlockAssembler.Get().Shrink(v.block, 0f, 0.35f, true);
                volley.RemoveAt(i);
            }
        }

        /// <summary>Some com os blocos da chuva no ar (fim, checkpoint).</summary>
        public void ClearVolley()
        {
            foreach (var v in volley)
            {
                if (v.block != null) Destroy(v.block.gameObject);
                if (v.marker != null) Destroy(v.marker.gameObject);
            }
            volley.Clear();
        }
    }
}
