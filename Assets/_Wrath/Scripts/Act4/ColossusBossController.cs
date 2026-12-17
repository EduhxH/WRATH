using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// O Serafim Colosso: parado no centro do abismo, mata só derrubando o jogador (o AbyssKillZone faz o resto).
    ///  Dormant → Awakening: desperta depois do pouso (cabeça sobe, asas abrem, olhos acendem, pó de giz).
    ///  Hunting (Fase 1): com o jogador subindo a espiral, golpeia com a mão do lado dele:
    ///    • VARRIMENTO: a mão desce na frente do jogador e varre a laje rente ao chão vindo na direção dele (pule);
    ///    • GOLPE: uma sombra de tinta segue o jogador, trava, e a mão cai espalmada (saia da sombra).
    ///    Quem é atingido voa para fora da espiral. Sem golpes no setor de trás (os braços não alcançam), no corredor,
    ///    agarrado no muro de pelo, no topo e logo depois de um respawn.
    ///  GrabCorridor (Fase 2): a mão esquerda segue o encaixe do corredor (HoldToSurvive.WantsHand).
    ///  Offering (Fase 3): com o jogador no topo, deita a mão direita na laje (dedos para ele, dorso para cima) e liga
    ///    os colisores do braço. Agarrado ao pelo do antebraço, em inversionAt do caminho (ou inversionAfter segundos):
    ///  Inverting: aviso, gira o antebraço 180° (o pelo passa para baixo, o jogador fica pendurado) e chacoalha.
    ///  Raising: leva o braço (desvirando) até a frente do rosto. O jogador fica preso (checkpoint C5 vale daqui).
    ///  Inspecting: inclina e olha o jogador; o SwordImpaleQTE abre o QTE (Espaço em câmera lenta).
    ///  ShakeOff: errou o QTE → sacode o braço e o arremessa (respawn no braço erguido, QTE de novo).
    ///  Impaled (Fase 4): espada na testa, a cabeça se debate (trancos no SwordImpaleQTE) até a barra encher.
    ///  Dying: o Act4Director começa o buraco negro.
    /// Ordem -70: escreve os alvos e anima o corpo antes da escalada (-60) usar o braço.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class ColossusBossController : MonoBehaviour
    {
        public enum State { Dormant, Awakening, Hunting, GrabCorridor, Offering, Inverting, Raising, Inspecting, ShakeOff, Impaled, Dying }
        public enum AttackKind { None, Sweep, Slam }
        enum AttackPhase { None, Windup, Lock, Strike, Recover }

        /// <summary>Pelve do Colosso (fixo no centro do abismo, de frente para +Z).</summary>
        public static readonly Vector3 RootPosition = new Vector3(0f, 9f, 0f);
        /// <summary>Raio onde o centro da palma passa no varrimento (pulso mais para dentro, dedos para fora).</summary>
        const float SweepPalmRadius = 20.5f;
        /// <summary>Faixa de baixo da mão que derruba no varrimento (acima disso, um pulo passa).</summary>
        const float SweepHitBand = 0.75f;

        public static ColossusBossController Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();

        public State Current { get; private set; } = State.Dormant;
        public ColossusBody Body => body;
        public AttackKind Attack => attack;
        /// <summary>0..1 do aviso do golpe atual (o HUD desenha o "!!").</summary>
        public float Telegraph { get; private set; }
        /// <summary>Segundos até a borda da mão do varrimento chegar no jogador (−1 sem varrimento ou já passou): "JUMP!" a 0,47 s.</summary>
        public float SweepEta { get; private set; } = -1f;
        /// <summary>O golpe travou e o jogador está dentro da sombra: "MOVE!".</summary>
        public bool SlamDanger { get; private set; }
        /// <summary>No braço agora, com o Colosso prestes a girar ou girando: segure Shift.</summary>
        public bool ArmMustHold => Current == State.Inverting && OnArm;
        /// <summary>0..1 do aviso antes de girar o braço.</summary>
        public float InversionWarning01 => Current == State.Inverting && stateT < tuning.inversionWarning ? stateT / Mathf.Max(0.05f, tuning.inversionWarning) : 0f;
        /// <summary>O jogador está agarrado ao pelo do antebraço direito.</summary>
        public bool OnArm => climb != null && body != null && climb.IsGripping && climb.GripCollider == body.FurCollider;
        /// <summary>Progresso no pelo do antebraço (0 pulso … 1 cotovelo).</summary>
        public float ArmProgress => OnArm ? body.FurProgress(climb.GripPoint) : 0f;
        /// <summary>O braço já subiu com o jogador: o checkpoint C5 (agarrado ao braço erguido) vale.</summary>
        public bool ArmRaised { get; private set; }
        public Vector3 EyePosition => body != null && body.EyePoint != null ? body.EyePoint.position : transform.position + Vector3.up * 45f;

        public event Action Awakened, OfferStarted, InversionWarned, Inverted, RaiseStarted, InspectStarted, ShookOff, ImpaleStarted, Died;
        public event Action<AttackKind> AttackWarned;
        public event Action<AttackKind> PlayerHit;

        ColossusBody body;
        ManifoldProceduralWorld world;
        ColossusClimb climb;
        HoldToSurvive hold;
        SwordImpaleQTE qte;
        AbyssKillZone kill;
        ParkourVault vault;
        WrathPlayer player;
        float stateT;
        bool frozen;

        // golpes
        AttackKind attack;
        AttackPhase attackPhase;
        float attackT, nextAttackAt;
        int attackSide;
        bool lastWasSweep, hitDone;
        float sweepS0, sweepS1, sweepLimit;
        // onde o jogador está no caminho e o chão de onde ele está (ou de onde pulou): perto dele a mão raspa nesse chão
        float sweepPlayerS, sweepGroundY;
        Vector3 slamPoint;
        float slamFloor;
        Matrix4x4 prevHand;
        bool prevHandValid;
        Transform shadowRoot;
        MeshRenderer shadowDisc, shadowRing;

        // braço (fase 3)
        ColossusBody.ArmGoal fromGoal;
        Quaternion offerHand, invertedHand;
        Vector3 offerWrist, offerPole, rollAxis;
        float armGripTime;
        Vector3 armHoldLocal = new Vector3(0f, ColossusBody.ForearmRadius, 11f);
        bool collidersOn, offerSettled, wasOnArm, invertedSent, shakeOffSent;
        float struggleAt;

        static readonly Collider[] Overlap = new Collider[16];
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        // varrimento: perfil do topo das lajes ao longo do caminho (degraus, muretas), para a mão passar por cima
        const float ProfileStep = 0.5f;
        readonly float[] profile = new float[160];
        int profileCount;
        float profileS0;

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

        /// <summary>Monta o corpo no centro do abismo (adormecido) e liga as referências.</summary>
        public void Init(Act4Tuning t, ManifoldProceduralWorld w, ColossusClimb c, HoldToSurvive h, SwordImpaleQTE q, AbyssKillZone k, ParkourVault v)
        {
            if (t != null) tuning = t;
            world = w;
            climb = c;
            hold = h;
            qte = q;
            kill = k;
            vault = v;
            transform.SetPositionAndRotation(RootPosition, Quaternion.identity);
            body = gameObject.GetComponent<ColossusBody>();
            if (body == null) body = gameObject.AddComponent<ColossusBody>();
            body.Build(tuning.seed + 17);
            body.Awake = 0f;
            body.EyeGlow = 0f;
            body.SetDust(false);
            BuildShadow();
            if (qte != null)
            {
                qte.LeapMissed += OnLeapMissed;
                qte.Impaled += OnImpaled;
                qte.Completed += OnMashCompleted;
            }
        }

        void OnDisable()
        {
            if (shadowRoot != null) shadowRoot.gameObject.SetActive(false);
        }

        bool Bind()
        {
            if (player == null) player = WrathPlayer.Instance;
            return player != null && body != null && world != null;
        }

        // =====================================================================
        // Controle externo (diretor, respawn, fim)
        // =====================================================================

        /// <summary>Desperta (depois do pouso da entrada).</summary>
        public void Awaken()
        {
            if (Current != State.Dormant) return;
            Enter(State.Awakening);
            AbyssAudio.Play2D(AbyssSfx.Roar, 1f, 0.6f);
            AbyssAudio.Play2D(AbyssSfx.Groan, 0.7f, 0.5f);
            body.SetDust(true);
        }

        /// <summary>Já desperto, caçando (começar de um checkpoint).</summary>
        public void StartHunting()
        {
            body.Awake = 1f;
            body.EyeGlow = 1f;
            body.SetDust(true);
            Enter(State.Hunting);
            nextAttackAt = Time.time + 3f;
        }

        /// <summary>Começa já com a mão deitada no topo (checkpoint C4).</summary>
        public void StartOffering(bool instant)
        {
            StartHunting();
            BeginOffer(false);
            if (instant)
            {
                SetArm(1, offerWrist, offerHand, offerPole, 0.1f, 0f);
                body.Animate(0f);
                fromGoal = body.Goal[1];
                stateT = 2f;
            }
        }

        /// <summary>Começa com o braço já erguido na frente do rosto (checkpoint C5 / testes do QTE).</summary>
        public void StartRaised()
        {
            StartHunting();
            BeginOffer(false);
            ArmRaised = true;
            RaisedGoal(out Vector3 w, out Quaternion r, out Vector3 pole);
            SetArm(1, w, r, pole, 0.15f, 0f);
            body.Animate(0f);
            EnableArmColliders(true);
            Enter(State.Inspecting);
        }

        /// <summary>Para tudo (o buraco negro assume o corpo).</summary>
        public void Freeze()
        {
            frozen = true;
            CancelAttack();
            if (shadowRoot != null) shadowRoot.gameObject.SetActive(false);
        }

        /// <summary>
        /// Respawn no checkpoint C5: põe o jogador agarrado (preso) ao pelo do braço erguido, no ponto em que estava.
        /// false = o braço não está erguido (o AbyssKillZone usa a laje do topo).
        /// </summary>
        public bool TryRespawnOnArm()
        {
            if (!ArmRaised || climb == null || body == null) return false;
            if (Current == State.ShakeOff || Current == State.Raising) Enter(State.Inspecting);
            RaisedGoal(out Vector3 w, out Quaternion r, out Vector3 pole);
            SetArm(1, w, r, pole, 0.15f, 0f);
            body.Animate(0f);
            EnableArmColliders(true);
            Physics.SyncTransforms();
            var f = body.Forearm(1);
            Vector3 point = f.TransformPoint(armHoldLocal);
            climb.ForceGrip(body.FurCollider, point, f.up, true);
            return true;
        }

        /// <summary>O AbyssKillZone devolveu o jogador ao checkpoint 'index'.</summary>
        public void OnPlayerRespawned(int index)
        {
            CancelAttack();
            nextAttackAt = Time.time + tuning.respawnGrace + 1f;
            switch (Current)
            {
                case State.Inverting:
                case State.Raising:
                    // caiu do braço antes dele subir: a mão (desvirada) volta para a laje do topo
                    if (!ArmRaised) ReturnToOffer();
                    break;
                case State.Offering:
                    // a mão já está (ou está indo) para a laje: fica onde está, só zera o tempo agarrado
                    armGripTime = 0f;
                    if (climb != null) climb.Pinned = false;
                    break;
                case State.ShakeOff:
                case State.Inspecting:
                    Enter(State.Inspecting);
                    break;
            }
        }

        // =====================================================================
        // Quadro
        // =====================================================================

        void Update()
        {
            if (frozen || !Bind()) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            stateT += dt;

            body.LookTarget = player.EyePosition;
            body.HeadLook = 0.85f;
            body.Lean = Mathf.MoveTowards(body.Lean, Current == State.Inspecting || Current == State.Raising ? 0.7f : 0f, dt * 0.8f);
            body.Shake = Mathf.MoveTowards(body.Shake, ShakeFor(Current), dt * 2.5f);
            body.Thrash = Mathf.MoveTowards(body.Thrash, Current == State.Impaled ? 0.55f : 0f, dt * 2f);

            if (hold != null && hold.Running && Current == State.Hunting)
            {
                CancelAttack();
                Enter(State.GrabCorridor);
            }

            switch (Current)
            {
                case State.Dormant:
                    body.Awake = 0f;
                    body.EyeGlow = 0f;
                    RestArms(3f);
                    break;
                case State.Awakening:
                    body.Awake = 1f;
                    body.EyeGlow = Mathf.Lerp(0f, 1.4f, Mathf.Clamp01(stateT / 1.5f));
                    RestArms(3f);
                    if (stateT > 2.4f)
                    {
                        body.EyeGlow = 1f;
                        Enter(State.Hunting);
                        nextAttackAt = Time.time + 2.5f;
                        Awakened?.Invoke();
                    }
                    break;
                case State.Hunting:
                    TickHunting(dt);
                    break;
                case State.GrabCorridor:
                    TickCorridor(dt);
                    break;
                case State.Offering:
                    TickOffering(dt);
                    break;
                case State.Inverting:
                    TickInverting(dt);
                    break;
                case State.Raising:
                    TickRaising(dt);
                    break;
                case State.Inspecting:
                    TickInspecting(dt);
                    break;
                case State.ShakeOff:
                    TickShakeOff(dt);
                    break;
                case State.Impaled:
                    TickImpaled(dt);
                    break;
                case State.Dying:
                    RestArm(0, 2f);
                    break;
            }
            body.Animate(dt);
            if (attack != AttackKind.None) TrackHandForHits();
            wasOnArm = OnArm;
        }

        /// <summary>Soltou o pelo com o braço virado ou subindo: soltar = morrer.</summary>
        void CheckLetGo()
        {
            if (wasOnArm && !OnArm && kill != null) kill.ForceDeath(0.7f);
        }

        float ShakeFor(State s)
        {
            switch (s)
            {
                case State.Inverting: return stateT > tuning.inversionWarning + tuning.inversionRoll ? 0.25f : stateT < tuning.inversionWarning ? 0.12f : 0f;
                case State.ShakeOff: return 0.6f;
                case State.Impaled: return 0.22f;
                case State.Dying: return 0.8f;
                default: return 0f;
            }
        }

        void Enter(State s)
        {
            Current = s;
            stateT = 0f;
        }

        // =====================================================================
        // Braços: alvos suavizados
        // =====================================================================

        /// <summary>Leva o alvo do braço até a pose pedida. rate = rapidez (1/s); 0 = na hora.</summary>
        void SetArm(int side, Vector3 wrist, Quaternion hand, Vector3 pole, float curl, float rate)
        {
            var g = body.Goal[side];
            if (rate <= 0f)
            {
                g.wrist = wrist;
                g.hand = hand;
                g.pole = pole;
                g.curl = curl;
            }
            else
            {
                float k = 1f - Mathf.Exp(-rate * Time.deltaTime);
                g.wrist = Vector3.Lerp(g.wrist, wrist, k);
                g.hand = Quaternion.Slerp(g.hand, hand, k);
                g.pole = Vector3.Lerp(g.pole, pole, k);
                g.curl = Mathf.Lerp(g.curl, curl, k);
            }
            body.Goal[side] = g;
        }

        void RestArm(int side, float rate)
        {
            var r = body.RestGoal(side);
            SetArm(side, r.wrist, r.hand, r.pole, r.curl, rate);
        }

        void RestArms(float rate)
        {
            RestArm(0, rate);
            RestArm(1, rate);
        }

        Vector3 PoleUp(int side) => transform.TransformPoint(new Vector3(side == 0 ? -34f : 34f, 34f, -4f));

        static Vector3 OnCircle(float thDeg, float r, float y)
        {
            float a = thDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        // =====================================================================
        // Fase 1: caçando na espiral
        // =====================================================================

        void TickHunting(float dt)
        {
            // jogador no topo: hora de oferecer a mão
            if (attack == AttackKind.None && kill != null && kill.Checkpoint >= 4)
            {
                BeginOffer();
                return;
            }
            if (attack != AttackKind.None)
            {
                TickAttack(dt);
                return;
            }
            Telegraph = 0f;
            RestArms(2.5f);
            if (Time.time >= nextAttackAt && CanAttack(out float theta))
            {
                bool sweep = !lastWasSweep && SweepFits(theta);
                if (sweep) BeginSweep(theta);
                else BeginSlam();
            }
        }

        bool CanAttack(out float theta)
        {
            theta = 0f;
            if (!tuning.attacksEnabled) return false;
            if (kill != null && (kill.Respawning || kill.InGrace)) return false;
            if (hold != null && hold.Running) return false;
            if (climb != null && (climb.IsGripping || climb.IsMantling)) return false;
            var m = player.Motor;
            if (m == null || m.ExternalControl) return false;
            Vector3 p = player.transform.position;
            if (p.y < tuning.attackMinHeight) return false;
            if (!world.Locate(p, out theta, out var piece) || piece == null) return false;
            var kind = piece.kind;
            if (kind == ManifoldProceduralWorld.PieceKind.Corridor || kind == ManifoldProceduralWorld.PieceKind.Top || kind == ManifoldProceduralWorld.PieceKind.FurWall) return false;
            if (world.Corridor != null && world.Corridor.Inside(p, 1.5f)) return false;
            // setor de trás: os braços não alcançam
            float a = Mathf.Repeat(theta, 360f);
            return !(a > 235f && a < 305f);
        }

        /// <summary>O varrimento cabe aqui (sem o corredor, o muro de pelo ou o topo no caminho da mão)?</summary>
        bool SweepFits(float theta)
        {
            float s = world.ThetaToS(theta);
            float s0 = Mathf.Min(world.PathLength, s + tuning.sweepLength * 0.5f + 6f);
            float s1 = Mathf.Max(0f, s - tuning.sweepLength * 0.5f);
            foreach (var p in world.Pieces)
            {
                var k = p.kind;
                if (k != ManifoldProceduralWorld.PieceKind.Corridor && k != ManifoldProceduralWorld.PieceKind.FurWall &&
                    k != ManifoldProceduralWorld.PieceKind.Top) continue;
                float a = world.ThetaToS(p.thS), b = world.ThetaToS(p.thE);
                if (b >= s1 && a <= s0) return false;
            }
            return true;
        }

        /// <summary>
        /// Amostra o topo das lajes (raios de cima nos colisores da espiral) de sA a sB, a cada ProfileStep, em três
        /// raios da largura da laje. Topos acima de chão + 2,2 m (pilares, obeliscos) não contam: a mão os atravessa.
        /// </summary>
        void BuildProfile(float sA, float sB)
        {
            profileS0 = Mathf.Max(0f, Mathf.Min(sA, sB));
            float len = Mathf.Min(world.PathLength, Mathf.Max(sA, sB)) - profileS0;
            profileCount = Mathf.Clamp(Mathf.CeilToInt(len / ProfileStep) + 1, 2, profile.Length);
            for (int i = 0; i < profileCount; i++)
            {
                float th = world.SToTheta(profileS0 + i * ProfileStep);
                float floor = world.HeightAtTheta(th);
                float top = floor;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 o = OnCircle(th, ManifoldProceduralWorld.Radius - 2.6f + 2.6f * k, floor + 2.6f);
                    int n = Physics.RaycastNonAlloc(o, Vector3.down, Hits, 4f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                    for (int j = 0; j < n; j++)
                        if (world.IsWorldCollider(Hits[j].collider)) top = Mathf.Max(top, Mathf.Min(Hits[j].point.y, floor + 2.2f));
                }
                profile[i] = top;
            }
        }

        /// <summary>Topo mais alto sob a mão (largura ±halfWidth no caminho) em s; sem perfil, a altura da laje.</summary>
        float FloorUnderHand(float s, float halfWidth)
        {
            if (profileCount < 2) return world.HeightAtTheta(world.SToTheta(s));
            int a = Mathf.Clamp(Mathf.FloorToInt((s - halfWidth - profileS0) / ProfileStep), 0, profileCount - 1);
            int b = Mathf.Clamp(Mathf.CeilToInt((s + halfWidth - profileS0) / ProfileStep), 0, profileCount - 1);
            float m = float.MinValue;
            for (int i = a; i <= b; i++) m = Mathf.Max(m, profile[i]);
            return m;
        }

        int SideFor(Vector3 p) => p.x >= 0f ? 1 : 0;

        void BeginSweep(float theta)
        {
            attack = AttackKind.Sweep;
            attackPhase = AttackPhase.Windup;
            attackT = 0f;
            hitDone = false;
            lastWasSweep = true;
            attackSide = SideFor(player.transform.position);
            prevHandValid = false;
            float sp = world.ThetaToS(theta);
            BuildProfile(sp - 28f, sp + 34f);
            sweepPlayerS = sp;
            sweepGroundY = player.Motor.IsGrounded ? player.transform.position.y : world.HeightAtTheta(theta);
            // a mão não começa dentro do corredor, do muro de pelo ou do topo à frente
            sweepLimit = world.PathLength;
            foreach (var pc in world.Pieces)
            {
                var k = pc.kind;
                if (k != ManifoldProceduralWorld.PieceKind.Corridor && k != ManifoldProceduralWorld.PieceKind.FurWall &&
                    k != ManifoldProceduralWorld.PieceKind.Top) continue;
                float a = world.ThetaToS(pc.thS);
                if (a > sp) sweepLimit = Mathf.Min(sweepLimit, a - 4f);
            }
            AbyssAudio.Play2D(AbyssSfx.Groan, 0.7f, 0.9f);
            AttackWarned?.Invoke(AttackKind.Sweep);
        }

        void BeginSlam()
        {
            attack = AttackKind.Slam;
            attackPhase = AttackPhase.Windup;
            attackT = 0f;
            hitDone = false;
            lastWasSweep = false;
            attackSide = SideFor(player.transform.position);
            prevHandValid = false;
            shadowRoot.gameObject.SetActive(true);
            AbyssAudio.Play2D(AbyssSfx.Groan, 0.6f, 1.1f);
            AttackWarned?.Invoke(AttackKind.Slam);
        }

        void CancelAttack()
        {
            attack = AttackKind.None;
            attackPhase = AttackPhase.None;
            Telegraph = 0f;
            SweepEta = -1f;
            SlamDanger = false;
            profileCount = 0;
            if (shadowRoot != null) shadowRoot.gameObject.SetActive(false);
        }

        void EndAttack()
        {
            CancelAttack();
            float lo = Mathf.Min(tuning.attackInterval.x, tuning.attackInterval.y);
            float hi = Mathf.Max(tuning.attackInterval.x, tuning.attackInterval.y);
            nextAttackAt = Time.time + UnityEngine.Random.Range(lo, hi);
        }

        void TickAttack(float dt)
        {
            attackT += dt;
            RestArm(1 - attackSide, 2.5f);
            if (attack == AttackKind.Sweep) TickSweep();
            else TickSlam();
        }

        /// <summary>Pose da mão no varrimento no comprimento de caminho s (palma 'lift' metros acima da passada).</summary>
        void SweepPose(float s, float lift, out Vector3 wrist, out Quaternion rot)
        {
            float th = world.SToTheta(s);
            float floor = FloorUnderHand(s, 3.6f);
            // perto do jogador a mão desce até o chão dele: é por cima dela que o pulo tem de passar. Só com o topo
            // mais alto embaixo da mão, numa escada ou rampa subindo ela chegava na altura do peito e o pulo entrava
            // nela (pular no "JUMP!" não salvava). Longe dele continua por cima dos degraus.
            float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 14f, Mathf.Abs(s - sweepPlayerS)));
            floor = Mathf.Lerp(floor, sweepGroundY, near);
            Vector3 palm = OnCircle(th, SweepPalmRadius, floor + tuning.sweepHeight + lift);
            rot = Quaternion.LookRotation(ManifoldProceduralWorld.Radial(th), Vector3.up);
            wrist = ColossusBody.WristForPalm(palm, rot);
        }

        void TickSweep()
        {
            Vector3 p = player.transform.position;
            world.Locate(p, out float th, out _);
            float sp = world.ThetaToS(th);
            sweepPlayerS = sp;
            if (player.Motor.IsGrounded) sweepGroundY = p.y;
            // velocidade do jogador ao longo do caminho (correndo para a mão, ela chega antes)
            float ds = Vector3.Dot(player.Motor.Velocity, ManifoldProceduralWorld.PathTangent(th));
            switch (attackPhase)
            {
                case AttackPhase.Windup:
                {
                    // a mão vem para a frente do jogador e desce até a laje (segue ele até travar)
                    float k = Mathf.Clamp01(attackT / tuning.sweepTelegraph);
                    Telegraph = k;
                    sweepS0 = Mathf.Min(Mathf.Min(world.PathLength, sp + tuning.sweepLength * 0.5f), sweepLimit);
                    SweepPose(sweepS0 + 3f * (1f - k), Mathf.Lerp(7f, 0f, AbyssKit.EaseInOut(k)), out Vector3 w, out Quaternion r);
                    SetArm(attackSide, w, r, PoleUp(attackSide), 0.05f, Mathf.Lerp(3f, 14f, k));
                    float v = tuning.sweepLength / Mathf.Max(0.05f, tuning.sweepTime);
                    SweepEta = tuning.sweepTelegraph - attackT + Mathf.Max(0f, sweepS0 - 3.6f - sp) / Mathf.Max(5f, v + ds);
                    if (attackT >= tuning.sweepTelegraph)
                    {
                        sweepS1 = Mathf.Max(0f, sweepS0 - tuning.sweepLength);
                        attackPhase = AttackPhase.Strike;
                        attackT = 0f;
                        AbyssAudio.At(AbyssSfx.Gust, body.PalmPoint(attackSide), 1f, 0.8f, 120f);
                    }
                    break;
                }
                case AttackPhase.Strike:
                {
                    Telegraph = 1f;
                    float k = Mathf.Clamp01(attackT / tuning.sweepTime);
                    float s = Mathf.Lerp(sweepS0, sweepS1, k);
                    float v = (sweepS0 - sweepS1) / Mathf.Max(0.05f, tuning.sweepTime);
                    float gap = s - 3.6f - sp;
                    SweepEta = gap >= 0f && v > 0.1f ? gap / Mathf.Max(5f, v + ds) : -1f;
                    SweepPose(s, 0f, out Vector3 w, out Quaternion r);
                    SetArm(attackSide, w, r, PoleUp(attackSide), 0.05f, 0f);
                    if (Time.frameCount % 3 == 0)
                        AbyssKit.InkBurst(body.PalmPoint(attackSide), Vector3.up, 3, 2f, 6f, 0.8f, 0.08f, 0.22f, 0.6f);
                    if (attackT >= tuning.sweepTime)
                    {
                        attackPhase = AttackPhase.Recover;
                        attackT = 0f;
                        SweepEta = -1f;
                    }
                    break;
                }
                case AttackPhase.Recover:
                    Telegraph = 0f;
                    RestArm(attackSide, 3f);
                    if (attackT > 0.7f) EndAttack();
                    break;
            }
        }

        void TickSlam()
        {
            Vector3 p = player.transform.position;
            float hover = 12f;
            Quaternion rot;
            switch (attackPhase)
            {
                case AttackPhase.Windup:
                {
                    float k = Mathf.Clamp01(attackT / tuning.slamTrack);
                    Telegraph = k * 0.8f;
                    world.Locate(p, out float th, out _);
                    slamFloor = world.HeightAtTheta(th);
                    Vector3 target = new Vector3(p.x, slamFloor, p.z);
                    slamPoint = attackT < 0.05f ? target : Vector3.Lerp(slamPoint, target, 1f - Mathf.Exp(-9f * Time.deltaTime));
                    rot = SlamRotation(slamPoint);
                    SetArm(attackSide, ColossusBody.WristForPalm(slamPoint + Vector3.up * hover, rot), rot, PoleUp(attackSide), 0.35f, 5f);
                    PlaceShadow(k);
                    if (attackT >= tuning.slamTrack)
                    {
                        attackPhase = AttackPhase.Lock;
                        attackT = 0f;
                    }
                    break;
                }
                case AttackPhase.Lock:
                {
                    // trava: a sombra para, a mão recua para cima (antecipação)
                    float k = Mathf.Clamp01(attackT / tuning.slamLock);
                    Telegraph = 0.8f + 0.2f * k;
                    SlamDanger = InShadow(p);
                    rot = SlamRotation(slamPoint);
                    SetArm(attackSide, ColossusBody.WristForPalm(slamPoint + Vector3.up * (hover + 2.5f * k), rot), rot, PoleUp(attackSide), 0.45f, 10f);
                    PlaceShadow(1f);
                    if (attackT >= tuning.slamLock)
                    {
                        attackPhase = AttackPhase.Strike;
                        attackT = 0f;
                        AbyssAudio.At(AbyssSfx.Whistle, slamPoint + Vector3.up * 8f, 1f, 0.7f, 120f);
                    }
                    break;
                }
                case AttackPhase.Strike:
                {
                    Telegraph = 1f;
                    SlamDanger = InShadow(p);
                    float k = Mathf.Clamp01(attackT / tuning.slamDrop);
                    rot = SlamRotation(slamPoint);
                    float h = (hover + 2.5f) * (1f - k * k);
                    SetArm(attackSide, ColossusBody.WristForPalm(slamPoint + Vector3.up * (h + 0.02f), rot), rot, PoleUp(attackSide), 0.2f, 0f);
                    PlaceShadow(1f);
                    if (attackT >= tuning.slamDrop) SlamImpact();
                    break;
                }
                case AttackPhase.Recover:
                {
                    Telegraph = 0f;
                    SlamDanger = false;
                    if (attackT < 0.45f) break;   // a mão fica espalmada um instante
                    RestArm(attackSide, 3f);
                    if (attackT > 1.2f) EndAttack();
                    break;
                }
            }
        }

        bool InShadow(Vector3 p) => new Vector2(p.x - slamPoint.x, p.z - slamPoint.z).magnitude < tuning.slamRadius + 0.4f;

        Quaternion SlamRotation(Vector3 point)
        {
            Vector3 radial = point;
            radial.y = 0f;
            radial = radial.sqrMagnitude > 0.01f ? radial.normalized : Vector3.forward;
            return Quaternion.LookRotation(radial, Vector3.up);
        }

        void SlamImpact()
        {
            attackPhase = AttackPhase.Recover;
            attackT = 0f;
            shadowRoot.gameObject.SetActive(false);
            AbyssAudio.At(AbyssSfx.Impact, slamPoint, 1f, 0.55f, 160f);
            AbyssKit.InkBurst(slamPoint + Vector3.up * 0.2f, Vector3.up, 70, 5f, 14f, 1.2f, 0.15f, 0.5f, 1.1f);
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a));
                AbyssKit.InkBurst(slamPoint + d * tuning.slamRadius * 0.8f, d, 2, 4f, 9f, 0.3f, 0.12f, 0.3f, 0.7f);
            }
            var cam = player.Camera;
            Vector3 p = player.transform.position;
            float dist = new Vector2(p.x - slamPoint.x, p.z - slamPoint.z).magnitude;
            if (cam != null) cam.AddTrauma(Mathf.Lerp(0.7f, 0.15f, Mathf.InverseLerp(3f, 40f, dist)));
            if (hitDone) return;
            bool under = dist < 2.6f && p.y < slamFloor + 3f;
            bool wave = dist < tuning.slamRadius && p.y < slamFloor + 1.6f && p.y > slamFloor - 2f;
            if (under || wave)
            {
                hitDone = true;
                Vector3 away = p - slamPoint;
                away.y = 0f;
                Knockback(away, AttackKind.Slam);
            }
        }

        void BuildShadow()
        {
            shadowRoot = new GameObject("SlamShadow").transform;
            shadowRoot.SetParent(transform, false);
            var disc = AbyssKit.Part(shadowRoot, AbyssKit.Prism(32, 1f), Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), new Vector3(1f, 1f, 0.04f), AbyssKit.InkBlack, false, "ShadowDisc");
            shadowDisc = disc.GetComponent<MeshRenderer>();
            var ring = AbyssKit.Part(shadowRoot, AbyssKit.Torus, new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one, AbyssKit.InkBlack, false, "ShadowRing");
            shadowRing = ring.GetComponent<MeshRenderer>();
            foreach (var r in shadowRoot.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            shadowRoot.gameObject.SetActive(false);
        }

        /// <summary>Sombra de tinta onde a mão vai cair: cresce até o raio do golpe e o anel pulsa.</summary>
        void PlaceShadow(float k)
        {
            if (shadowRoot == null) return;
            shadowRoot.position = slamPoint + Vector3.up * 0.04f;
            float r = tuning.slamRadius * Mathf.Lerp(0.4f, 1f, AbyssKit.EaseOutCubic(k));
            shadowDisc.transform.localScale = new Vector3(r * 2f, r * 2f, 0.04f);
            float pulse = 1f + 0.06f * Mathf.Sin(Time.time * (10f + 20f * k));
            shadowRing.transform.localScale = Vector3.one * (tuning.slamRadius * 2f * pulse);
        }

        /// <summary>Teste da mão do varrimento contra o jogador (sub-passos entre o quadro anterior e este).</summary>
        void TrackHandForHits()
        {
            Transform h = body.Hand(attackSide);
            Matrix4x4 now = h.localToWorldMatrix;
            if (attack == AttackKind.Sweep && attackPhase == AttackPhase.Strike && !hitDone && prevHandValid && SweepHits(prevHand, now))
            {
                hitDone = true;
                Vector3 dir = now.GetColumn(3) - prevHand.GetColumn(3);
                Knockback(dir, AttackKind.Sweep);
            }
            prevHand = now;
            prevHandValid = true;
        }

        bool SweepHits(Matrix4x4 a, Matrix4x4 b)
        {
            var m = player.Motor;
            Vector3 feet = player.transform.position;
            float r = m.radius;
            // faixa de baixo da mão (palma até SweepHitBand acima), dedos inteiros, mais o raio do jogador
            Vector3 min = new Vector3(-3.1f - r, -ColossusBody.HandHalfThickness - r, 0.4f - r);
            Vector3 max = new Vector3(3.1f + r, -ColossusBody.HandHalfThickness + SweepHitBand, 10.8f + r);
            Vector3 pa = a.GetColumn(3), pb = b.GetColumn(3);
            Quaternion qa = a.rotation, qb = b.rotation;
            for (int i = 0; i <= 4; i++)
            {
                float t = i / 4f;
                var inv = Matrix4x4.TRS(Vector3.Lerp(pa, pb, t), Quaternion.Slerp(qa, qb, t), Vector3.one).inverse;
                Vector3 s0 = inv.MultiplyPoint3x4(feet + Vector3.up * 0.05f);
                Vector3 s1 = inv.MultiplyPoint3x4(feet + Vector3.up * (m.CurrentHeight - 0.05f));
                if (SegmentHitsBox(s0, s1, min, max)) return true;
            }
            return false;
        }

        static bool SegmentHitsBox(Vector3 p0, Vector3 p1, Vector3 min, Vector3 max)
        {
            Vector3 d = p1 - p0;
            float t0 = 0f, t1 = 1f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-6f)
                {
                    if (p0[i] < min[i] || p0[i] > max[i]) return false;
                    continue;
                }
                float inv = 1f / d[i];
                float a = (min[i] - p0[i]) * inv, b = (max[i] - p0[i]) * inv;
                if (a > b) { float tmp = a; a = b; b = tmp; }
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>Arremessa o jogador para fora da espiral (a morte é a queda).</summary>
        void Knockback(Vector3 push, AttackKind kind)
        {
            var m = player.Motor;
            if (climb != null)
            {
                if (climb.IsGripping) climb.Release(Vector3.zero, false);
                climb.BlockGrab(1.5f);
            }
            if (vault != null) vault.Block(1.5f);
            Vector3 p = player.transform.position;
            Vector3 outward = new Vector3(p.x, 0f, p.z);
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
            push.y = 0f;
            Vector3 dir = push.sqrMagnitude > 0.01f ? (outward * 0.75f + push.normalized * 0.45f).normalized : outward;
            m.SetHorizontalVelocity(dir * tuning.knockOut);
            m.SetVerticalSpeed(tuning.knockUp);
            StartCoroutine(LockInput(0.4f));
            var cam = player.Camera;
            if (cam != null)
            {
                cam.AddTrauma(0.65f);
                cam.Kick(10f);
            }
            AbyssKit.InkBurst(player.Center, dir + Vector3.up, 40, 4f, 12f, 0.9f, 0.1f, 0.35f, 0.9f);
            AbyssAudio.At(AbyssSfx.Impact, p, 1f, 0.9f, 60f);
            PlayerHit?.Invoke(kind);
        }

        IEnumerator LockInput(float seconds)
        {
            var m = player.Motor;
            m.InputLocked = true;
            yield return new WaitForSeconds(seconds);
            if (m != null) m.InputLocked = false;
        }

        // =====================================================================
        // Fase 2: o corredor
        // =====================================================================

        void TickCorridor(float dt)
        {
            Telegraph = 0f;
            RestArm(1, 2.5f);
            if (hold != null && hold.WantsHand(out Vector3 palm, out Quaternion rot, out float w))
            {
                Vector3 wrist = ColossusBody.WristForPalm(palm, rot);
                var rest = body.RestGoal(0);
                Vector3 pole = transform.TransformPoint(new Vector3(-34f, 30f, 4f));
                Quaternion hr = Quaternion.Slerp(rest.hand, rot, w);
                Vector3 wr = Vector3.Lerp(rest.wrist + Vector3.up * 8f * Mathf.Sin(w * Mathf.PI), wrist, w);
                float rate = hold.Current == HoldToSurvive.Phase.Warning ? 8f : 0f;
                SetArm(0, wr, hr, Vector3.Lerp(rest.pole, pole, w), Mathf.Lerp(0.25f, 0.45f, w), rate);
                body.LookTarget = palm;
            }
            else
            {
                RestArm(0, 3f);
                if (hold == null || !hold.Running)
                {
                    Enter(State.Hunting);
                    nextAttackAt = Time.time + 2.5f;
                }
            }
        }

        // =====================================================================
        // Fase 3: a mão oferecida, o braço virado, o braço erguido
        // =====================================================================

        /// <summary>Deita a mão direita na laje do topo. announce: som e evento OfferStarted (não nos recomeços).</summary>
        void BeginOffer(bool announce = true)
        {
            CancelAttack();
            Enter(State.Offering);
            offerSettled = false;
            armGripTime = 0f;
            EnableArmColliders(false);
            var top = world.TopPiece;
            float th = Mathf.Lerp(top.thS, top.thE, 0.7f);
            Vector3 palm = OnCircle(th, ManifoldProceduralWorld.Radius, top.y + 0.03f);
            Vector3 fingers = -ManifoldProceduralWorld.PathTangent(th);   // para o jogador que chega
            offerHand = Quaternion.LookRotation(fingers, Vector3.up);
            offerWrist = ColossusBody.WristForPalm(palm, offerHand);
            Vector3 radial = ManifoldProceduralWorld.Radial(th);
            offerPole = body.ShoulderWorld(1) + radial * 24f + Vector3.up * 4f - Vector3.forward * 14f;
            fromGoal = body.Goal[1];
            if (!announce) return;
            AbyssAudio.Play2D(AbyssSfx.Groan, 0.8f, 0.6f);
            OfferStarted?.Invoke();
        }

        /// <summary>Depois de uma queda: a mão volta da pose em que estava para a laje do topo.</summary>
        void ReturnToOffer()
        {
            Enter(State.Offering);
            fromGoal = body.Goal[1];
            offerSettled = false;
            armGripTime = 0f;
            EnableArmColliders(false);
            if (climb != null) climb.Pinned = false;
        }

        void TickOffering(float dt)
        {
            Telegraph = 0f;
            RestArm(0, 2.5f);
            float k = AbyssKit.EaseInOut(Mathf.Clamp01(stateT / 1.8f));
            // arco: a mão sobe por cima e desce espalmada na laje
            Vector3 w = Vector3.Lerp(fromGoal.wrist, offerWrist, k) + Vector3.up * (6f * Mathf.Sin(k * Mathf.PI));
            Quaternion hr = Quaternion.Slerp(fromGoal.hand, offerHand, k);
            Vector3 pole = Vector3.Lerp(fromGoal.pole, offerPole, k);
            if (k >= 1f)
            {
                // assentada: respira de leve (sem tirar a palma da laje)
                SetArm(1, offerWrist, offerHand, offerPole, 0.1f, 0f);
                if (!offerSettled)
                {
                    offerSettled = true;
                    AbyssAudio.At(AbyssSfx.Impact, body.PalmPoint(1), 0.8f, 0.6f, 100f);
                    if (player.Camera != null) player.Camera.AddTrauma(0.25f);
                }
                if (!collidersOn && !PlayerInsideHand()) EnableArmColliders(true);
            }
            else SetArm(1, w, hr, pole, 0.1f, 0f);

            if (OnArm)
            {
                armGripTime += dt;
                if (ArmProgress >= tuning.inversionAt || armGripTime >= tuning.inversionAfter) BeginInversion();
            }
        }

        bool PlayerInsideHand()
        {
            var h = body.Hand(1);
            var m = player.Motor;
            Vector3 c = h.TransformPoint(new Vector3(0f, 0f, 2.9f));
            int n = Physics.OverlapBoxNonAlloc(c, new Vector3(3.1f, 0.9f, 2.7f), Overlap, h.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Overlap[i] != null && Overlap[i].transform.IsChildOf(player.transform)) return true;
            return m == null;
        }

        void EnableArmColliders(bool on)
        {
            collidersOn = on;
            body.SetArmColliders(on);
        }

        void BeginInversion()
        {
            Enter(State.Inverting);
            invertedSent = false;
            fromGoal = body.Goal[1];
            rollAxis = body.Forearm(1).forward;
            invertedHand = Quaternion.AngleAxis(180f, rollAxis) * offerHand;
            AbyssAudio.Play2D(AbyssSfx.Groan, 1f, 0.75f);
            InversionWarned?.Invoke();
        }

        void TickInverting(float dt)
        {
            RestArm(0, 2.5f);
            CheckLetGo();
            float tw = tuning.inversionWarning, tr = tuning.inversionRoll, ts = tuning.inversionShake;
            Vector3 lifted = offerWrist + Vector3.up * 3.5f;
            if (stateT < tw)
            {
                // aviso: a mão descola da laje e treme
                float k = AbyssKit.EaseInOut(stateT / tw);
                Vector3 jitter = UnityEngine.Random.insideUnitSphere * 0.12f * k;
                SetArm(1, Vector3.Lerp(offerWrist, lifted, k) + jitter, offerHand, offerPole, 0.1f, 0f);
            }
            else if (stateT < tw + tr)
            {
                float k = AbyssKit.EaseInOut((stateT - tw) / tr);
                if (k > 0f && stateT - dt < tw)
                {
                    AbyssAudio.Play2D(AbyssSfx.Roar, 0.9f, 0.85f);
                    if (player.Camera != null) player.Camera.AddTrauma(0.35f);
                }
                Quaternion r = Quaternion.AngleAxis(180f * k, rollAxis) * offerHand;
                SetArm(1, lifted, r, offerPole, 0.1f, 0f);
                if (!invertedSent && stateT + dt >= tw + tr)
                {
                    invertedSent = true;
                    Inverted?.Invoke();
                }
            }
            else
            {
                // virado: chacoalha para derrubar quem não segura
                float t = stateT - tw - tr;
                Vector3 shake = new Vector3(Mathf.PerlinNoise(t * 9f, 1f) - 0.5f, Mathf.PerlinNoise(t * 9f, 2f) - 0.5f, Mathf.PerlinNoise(t * 9f, 3f) - 0.5f) * 2.2f;
                SetArm(1, lifted + shake, invertedHand, offerPole, 0.1f, 0f);
                if (OnArm && player.Camera != null) player.Camera.AddTrauma(dt * 0.7f);
                if (t >= ts) BeginRaise();
            }
        }

        void BeginRaise()
        {
            Enter(State.Raising);
            fromGoal = body.Goal[1];
            ArmRaised = OnArm;
            if (OnArm)
            {
                climb.Pinned = true;
                armHoldLocal = body.Forearm(1).InverseTransformPoint(climb.GripPoint);
                if (kill != null) kill.ReachArmCheckpoint();
            }
            AbyssAudio.Play2D(AbyssSfx.Flap, 1f, 0.6f);
            RaiseStarted?.Invoke();
        }

        /// <summary>Braço erguido na frente do rosto: antebraço deitado (cotovelo à direita, pulso à esquerda), pelo para cima.</summary>
        void RaisedGoal(out Vector3 wrist, out Quaternion hand, out Vector3 pole)
        {
            wrist = transform.TransformPoint(new Vector3(-3f, 43f, 15f));
            Vector3 elbow = transform.TransformPoint(new Vector3(17f, 42f, 16f));
            Vector3 fore = (wrist - elbow).normalized;
            hand = Quaternion.LookRotation(fore, Vector3.up);
            pole = elbow + (elbow - body.ShoulderWorld(1)).normalized * 10f + Vector3.up * 2f;
        }

        void TickRaising(float dt)
        {
            RestArm(0, 2.5f);
            CheckLetGo();
            RaisedGoal(out Vector3 w1, out Quaternion r1, out Vector3 p1);
            float k = AbyssKit.EaseInOut(Mathf.Clamp01(stateT / Mathf.Max(0.1f, tuning.raiseTime)));
            Vector3 S = body.ShoulderWorld(1);
            Vector3 w = S + Vector3.Slerp(fromGoal.wrist - S, w1 - S, k);
            SetArm(1, w, Quaternion.Slerp(fromGoal.hand, r1, k), Vector3.Lerp(fromGoal.pole, p1, k), 0.15f, 0f);
            if (k >= 1f)
            {
                if (!OnArm)
                {
                    // não estava mais no braço (a morte já veio ou vem): a mão volta para a laje
                    ArmRaised = false;
                    if (kill == null || !kill.Respawning) ReturnToOffer();
                    return;
                }
                Enter(State.Inspecting);
            }
        }

        void TickInspecting(float dt)
        {
            RestArm(0, 2.5f);
            RaisedGoal(out Vector3 w, out Quaternion r, out Vector3 pole);
            float breathe = Mathf.Sin(Time.time * 0.9f) * 0.25f;
            SetArm(1, w + Vector3.up * breathe, r, pole, 0.15f, 6f);
            body.EyeGlow = Mathf.MoveTowards(body.EyeGlow, 1.8f, dt);
            if (qte == null || qte.Current != SwordImpaleQTE.Stage.Idle) return;
            if (OnArm && stateT > 0.9f && (kill == null || !kill.Respawning))
            {
                qte.BeginLeapQTE(body);
                InspectStarted?.Invoke();
            }
        }

        void OnLeapMissed()
        {
            if (Current != State.Inspecting) return;
            Enter(State.ShakeOff);
            shakeOffSent = false;
            AbyssAudio.Play2D(AbyssSfx.Roar, 1f, 0.7f);
        }

        void TickShakeOff(float dt)
        {
            RestArm(0, 2.5f);
            RaisedGoal(out Vector3 w, out Quaternion r, out Vector3 pole);
            float t = stateT;
            Vector3 shake = new Vector3(Mathf.PerlinNoise(t * 14f, 1f) - 0.5f, Mathf.PerlinNoise(t * 14f, 2f) - 0.5f, Mathf.PerlinNoise(t * 14f, 3f) - 0.5f) * 3.5f;
            SetArm(1, w + shake, r * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 30f) * 14f), pole, 0.15f, 0f);
            if (OnArm && player.Camera != null) player.Camera.AddTrauma(dt * 1.2f);
            if (t >= 0.6f && OnArm)
            {
                Vector3 p = player.transform.position;
                Vector3 outward = new Vector3(p.x, 0f, p.z).normalized;
                climb.Release(outward * 9f + Vector3.up * 3f, false);
                climb.BlockGrab(5f);
                if (vault != null) vault.Block(5f);
                if (kill != null) kill.ForceDeath(0.9f);
                shakeOffSent = true;
                ShookOff?.Invoke();
            }
            else if (t >= 0.6f && !shakeOffSent && kill != null)
            {
                // segurança: ninguém agarrado ao braço (não devia acontecer) → morte e volta ao C5, QTE de novo
                shakeOffSent = true;
                kill.ForceDeath(0.3f);
            }
        }

        // =====================================================================
        // Fase 4: espada na testa
        // =====================================================================

        void OnImpaled()
        {
            Enter(State.Impaled);
            struggleAt = Time.time + 1.4f;
            body.Flash(1.2f);
            AbyssAudio.Play2D(AbyssSfx.Roar, 1f, 0.5f);
            ImpaleStarted?.Invoke();
        }

        void TickImpaled(float dt)
        {
            // os braços se debatem
            for (int s = 0; s < 2; s++)
            {
                var rest = body.RestGoal(s);
                // ruído centrado nos três eixos (o z sem o −0,5 jogava as mãos sempre para a frente, na câmera do jogador)
                Vector3 flail = new Vector3(Mathf.PerlinNoise(Time.time * 1.3f, s * 7f) - 0.5f, Mathf.PerlinNoise(Time.time * 1.1f, s * 7f + 3f) - 0.5f, Mathf.PerlinNoise(Time.time * 1.2f, s * 7f + 5f) - 0.5f) * 14f;
                SetArm(s, rest.wrist + Vector3.up * 14f + flail, rest.hand, rest.pole, 0.8f, 2f);
            }
            body.EyeGlow = 1.2f + Mathf.PerlinNoise(Time.time * 8f, 0f) * 1.8f;
            if (Time.time >= struggleAt && qte != null)
            {
                struggleAt = Time.time + UnityEngine.Random.Range(1.2f, 2f);
                body.Thrash = 1f;
                qte.Struggle();
                AbyssAudio.Play2D(AbyssSfx.Groan, 0.9f, UnityEngine.Random.Range(0.6f, 0.8f));
            }
        }

        void OnMashCompleted()
        {
            if (Current == State.Dying) return;
            Enter(State.Dying);
            body.Flash(2f);
            Died?.Invoke();
        }
    }
}
