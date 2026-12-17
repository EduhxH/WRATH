using System;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// Escalada do Ato 4 (referências: o sistema de escalada de nbertoa para UE5 e o Climbing-Movement-Component de
    /// Deema35), mais o "referencial" que carrega o jogador em coisas que se movem.
    ///
    /// Dois contextos de input (Ground / Climb, como os dois Input Mapping Contexts do original):
    ///  • Chão: Shift (RB) com pelo de tinta ao alcance = AGARRAR. Sem nada ao alcance, no chão = SLIDE
    ///    (PlayerMotor.AltSlideHeld: nunca vira slam no ar). No ar, segurar Shift perto do pelo agarra.
    ///  • Escalada: segurar Shift = continuar agarrado (soltar = cair). WASD anda pela superfície (relativo à câmera),
    ///    Espaço + direção = impulso curto pela superfície, Espaço sozinho = salto para longe dela.
    ///
    /// Superfície (ProcessClimbableSurfaceInfo): grade N×N de raios em volta do ponto agarrado, contra a normal; a média
    /// dos pontos e das normais dos acertos escaláveis é a superfície "lisa" (o antebraço é um cilindro).
    /// Encaixe (SnapMovementToClimbableSurfaces): cada passo é projetado no plano da superfície e re-sondado de fora para
    /// dentro no ponto projetado (projeção para a frente): o jogador contorna a curva do braço sem descolar. Placa lisa
    /// (fora da faixa de pelo) bloqueia o passo. Saindo por cima para um topo plano, sobe nele (mantle animado).
    ///
    /// Referencial (MovingSurface): em pé numa superfície móvel (mão do Colosso, corredor), o movimento dela é aplicado
    /// ao jogador antes do PlayerMotor (direto no transform, como num elevador) e o yaw da câmera gira junto. Agarrado,
    /// o ponto fica guardado no espaço do colisor: o braço pode girar e subir com o jogador pendurado. Ao sair, herda a
    /// velocidade do ponto.
    ///
    /// Ordem -60: depois do Colosso e do mundo (-70) moverem os transforms, antes da câmera (-50) e do PlayerMotor (0).
    /// Faz o Physics.SyncTransforms do quadro.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class ColossusClimb : MonoBehaviour
    {
        public static ColossusClimb Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();

        /// <summary>Duração do impulso agarrado (Espaço + direção), em segundos.</summary>
        const float LungeTime = 0.26f;

        public bool IsGripping { get; private set; }
        public bool IsMantling => mantling;
        /// <summary>Preso pelo roteiro (braço erguido, mira na testa): não precisa de Shift e não anda.</summary>
        public bool Pinned { get; set; }
        /// <summary>
        /// Outro sistema tem o jogador (corredor virando, salto para a testa, fim): nada de agarrar nem carregar.
        /// Ligar solta o que estiver agarrado: ligue ANTES de pôr o motor em ExternalControl.
        /// </summary>
        public bool Suspended
        {
            get => suspended;
            set
            {
                if (suspended == value) return;
                suspended = value;
                if (value) ResetState();
            }
        }
        public Collider GripCollider => IsGripping ? gripCol : null;
        public Vector3 GripPoint => gripPoint;
        public Vector3 GripNormal => gripNormal;
        public float GripTime => IsGripping ? Time.time - gripStart : 0f;
        /// <summary>Tem pelo ao alcance agora (o HUD mostra "SHIFT — GRAB").</summary>
        public bool GrabAvailable { get; private set; }
        public MovingSurface Frame => frame;
        /// <summary>Velocidade do referencial no ponto do jogador.</summary>
        public Vector3 FrameVelocity => frameVel;
        public Collider GroundCollider { get; private set; }
        /// <summary>Apoiado (em pé, agarrado ou subindo numa borda): o AbyssKillZone mede a queda a partir daqui.</summary>
        public bool Supported => IsGripping || mantling || (motor != null && motor.IsGrounded && !motor.ExternalControl);

        public event Action Gripped;
        /// <summary>Soltou o pelo (true = soltou o Shift ou pulou; false = forçado).</summary>
        public event Action<bool> Released;
        public event Action Mantled;

        WrathPlayer player;
        PlayerMotor motor;
        PlayerCamera cam;
        bool suspended;

        // referencial
        MovingSurface frame;
        Vector3 anchorLocal, frameVel;
        bool hasAnchor;
        float airborneTime;
        Transform yawRef;
        Quaternion yawRefPrev;

        // agarrado
        Collider gripCol;
        Transform gripT;
        Vector3 holdLocal, normalLocal, gripPoint, gripNormal, lastHold;
        float gripStart, regrabBlockUntil, scrapeTimer;
        Vector3 snapFrom;
        float snapT = 1f;
        Vector2 lungeMove;
        float lungeLeft;

        // subir numa borda
        bool mantling;
        Transform mantleRef;
        Vector3 mantleFromLocal, mantleToLocal, mantleExit;
        float mantleT, mantleTime;

        static readonly Collider[] Overlap = new Collider[48];
        static readonly RaycastHit[] Hits = new RaycastHit[16];
        // subir num topo: deslocamentos para o lado (ao longo da superfície) e de profundidade (+ = para dentro dela)
        static readonly float[] MantleSide = { 0f, 0.6f, -0.6f, 1.2f, -1.2f };
        static readonly float[] MantleDepth = { 0.7f, 1.3f, -0.4f };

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

        void OnDisable()
        {
            if (motor != null) motor.AltSlideHeld = false;
        }

        public void Init(Act4Tuning t)
        {
            if (t != null) tuning = t;
        }

        bool Bind()
        {
            if (player != null && motor != null) return true;
            player = WrathPlayer.Instance;
            if (player == null) return false;
            motor = player.Motor;
            cam = player.Camera;
            return motor != null;
        }

        Vector3 Chest => player.transform.position + Vector3.up * 1.25f;
        float EyeHeight => cam != null ? cam.eyeHeightStand : 1.65f;

        // =====================================================================
        // Update: carregar, agarrar, escalar
        // =====================================================================

        void Update()
        {
            if (!Bind()) return;
            float dt = Time.deltaTime;
            motor.AltSlideHeld = false;
            if (dt <= 0f || suspended)
            {
                GrabAvailable = false;
                return;
            }
            if (player.Health != null && player.Health.IsDead)
            {
                if (IsGripping || mantling) ResetState();
                GrabAvailable = false;
                return;
            }

            ApplyYawCarry();
            if (mantling) TickMantle(dt);
            else if (IsGripping) TickGrip(dt);
            else if (frame != null && hasAnchor && !motor.ExternalControl) Carry(dt);

            if (!IsGripping && !mantling) TickGround();
            else GrabAvailable = false;
            Physics.SyncTransforms();
        }

        /// <summary>Em pé (ou no ar perto) de algo que se move: o ponto do jogador vai para onde o referencial foi.</summary>
        void Carry(float dt)
        {
            Vector3 target = frame.transform.TransformPoint(anchorLocal);
            Vector3 delta = target - player.transform.position;
            if (delta.sqrMagnitude > 1e-8f) player.transform.position = target;
            frameVel = Vector3.Lerp(frameVel, delta / dt, 0.5f);
        }

        void ApplyYawCarry()
        {
            Transform r = IsGripping ? gripT : frame != null ? frame.transform : null;
            if (r != yawRef)
            {
                yawRef = r;
                if (r != null) yawRefPrev = r.rotation;
                return;
            }
            if (r == null || cam == null) return;
            Quaternion dq = r.rotation * Quaternion.Inverse(yawRefPrev);
            yawRefPrev = r.rotation;
            Vector3 f = player.transform.forward;
            Vector3 f2 = dq * f;
            f.y = 0f;
            f2.y = 0f;
            if (f.sqrMagnitude < 1e-4f || f2.sqrMagnitude < 1e-4f) return;
            float dyaw = Vector3.SignedAngle(f, f2, Vector3.up);
            if (Mathf.Abs(dyaw) > 1e-4f && Mathf.Abs(dyaw) < 45f) cam.SetLook(cam.Yaw + dyaw, cam.Pitch);
        }

        // =====================================================================
        // Contexto chão: Shift agarra (pelo ao alcance) ou desliza
        // =====================================================================

        void TickGround()
        {
            GrabAvailable = false;
            if (motor.ExternalControl || motor.InputLocked || !WrathInput.GameplayEnabled) return;
            bool shift = WrathInput.GrabHeld;
            if (Time.time >= regrabBlockUntil && FindGrip(out Collider c, out Vector3 point, out Vector3 normal))
            {
                GrabAvailable = true;
                if (shift)
                {
                    BeginGrip(c, point, normal);
                    return;
                }
            }
            // nada para agarrar: no chão, Shift desliza (no ar não faz nada)
            if (shift && tuning.shiftSlides && motor.IsGrounded) motor.AltSlideHeld = true;
        }

        /// <summary>O ponto de pelo mais perto do peito (dentro da faixa, sem parede no meio).</summary>
        bool FindGrip(out Collider best, out Vector3 bestPoint, out Vector3 bestNormal)
        {
            best = null;
            bestPoint = bestNormal = Vector3.zero;
            Vector3 chest = Chest;
            float reach = tuning.grabReach;
            int n = Physics.OverlapSphereNonAlloc(chest, reach + motor.radius, Overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = Overlap[i];
                if (c == null || !c.TryGetComponent(out ClimbableSurface s) || !s.climbable || !s.isActiveAndEnabled) continue;
                if (!NearestInBand(c, s, chest, reach, out Vector3 p, out Vector3 nn)) continue;
                float d = (p - chest).sqrMagnitude;
                if (d >= bestD || Occluded(chest, p, c)) continue;
                bestD = d;
                best = c;
                bestPoint = p;
                bestNormal = nn;
            }
            return best != null;
        }

        /// <summary>
        /// Ponto escalável do colisor mais perto de 'from'. Se o ponto mais perto cair fora da faixa (a parte de baixo
        /// do braço, a placa lisa), tenta de novo chegando pelo lado da faixa (origem deslocada ao longo do eixo dela).
        /// </summary>
        bool NearestInBand(Collider c, ClimbableSurface s, Vector3 from, float reach, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            float bestD = float.MaxValue;
            Vector3 axis = s.band ? s.transform.TransformDirection(s.bandAxis).normalized : Vector3.zero;
            int tries = s.band ? 4 : 1;
            for (int k = 0; k < tries; k++)
            {
                Vector3 o = from + axis * (k * 1.1f);
                Vector3 q = c.ClosestPoint(o);
                Vector3 d = q - o;
                float len = d.magnitude;
                if (len < 1e-3f) continue;   // origem dentro do colisor
                d /= len;
                if (!c.Raycast(new Ray(o - d * 0.3f, d), out RaycastHit hit, len + 0.9f)) continue;
                if (!s.Accepts(hit.normal)) continue;
                float dd = (hit.point - from).sqrMagnitude;
                if (dd > reach * reach || dd >= bestD) continue;
                bestD = dd;
                point = hit.point;
                normal = hit.normal;
            }
            return bestD < float.MaxValue;
        }

        /// <summary>Tem algo sólido (que não seja pelo, o alvo ou o próprio jogador) entre os dois pontos?</summary>
        bool Occluded(Vector3 from, Vector3 to, Collider target)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.05f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, Hits, len - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null || c == target || c.transform.IsChildOf(player.transform)) continue;
                if (ClimbableSurface.IsClimbable(c)) continue;
                return true;
            }
            return false;
        }

        // =====================================================================
        // Contexto escalada
        // =====================================================================

        void BeginGrip(Collider c, Vector3 point, Vector3 normal)
        {
            SetGrip(c);
            holdLocal = gripT.InverseTransformPoint(point);
            normalLocal = gripT.InverseTransformDirection(normal);
            gripPoint = lastHold = point;
            gripNormal = normal;
            IsGripping = true;
            gripStart = Time.time;
            lungeLeft = 0f;
            motor.ExternalControl = true;
            motor.AltSlideHeld = false;
            motor.SetHorizontalVelocity(Vector3.zero);
            motor.SetVerticalSpeed(0f);
            hasAnchor = false;
            SetFrame(c.GetComponentInParent<MovingSurface>());
            snapFrom = player.transform.position;
            snapT = 0f;
            AbyssAudio.At(AbyssSfx.Grab, point, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f), 25f);
            if (cam != null) cam.Dip(0.4f);
            Gripped?.Invoke();
        }

        void SetGrip(Collider c)
        {
            gripCol = c;
            gripT = c.transform;
        }

        void TickGrip(float dt)
        {
            if (gripT == null || gripCol == null || !gripCol.enabled || !gripCol.gameObject.activeInHierarchy)
            {
                Release(Vector3.zero, false);
                return;
            }
            Vector3 hold = gripT.TransformPoint(holdLocal);
            Vector3 n = gripT.TransformDirection(normalLocal).normalized;
            // velocidade do ponto agarrado (o braço se mexendo), herdada ao soltar
            frameVel = Vector3.Lerp(frameVel, (hold - lastHold) / dt, 0.5f);

            bool held = Pinned || (WrathInput.GrabHeld && WrathInput.GameplayEnabled) || Act4Director.JustResumed;
            if (!held && Time.time - gripStart > 0.06f)
            {
                Release(Vector3.zero, true);
                return;
            }

            // média da superfície em volta do ponto: normal lisa e o ponto encaixado nela
            if (AverageSurface(hold, n, out Vector3 avgPoint, out Vector3 avgNormal))
            {
                float k = 1f - Mathf.Exp(-18f * dt);
                n = Vector3.Slerp(n, avgNormal, k).normalized;
                hold = Vector3.Lerp(hold, avgPoint, k);
            }

            bool canMove = !Pinned && !motor.InputLocked && WrathInput.GameplayEnabled;
            Vector2 mv = canMove ? WrathInput.Move : Vector2.zero;
            if (canMove && WrathInput.JumpPressed && lungeLeft <= 0f)
            {
                if (mv.sqrMagnitude > 0.09f)
                {
                    // impulso pela superfície (o "salto agarrado" do original), na direção do WASD
                    lungeMove = mv.normalized;
                    lungeLeft = tuning.hopUp * LungeTime;
                    if (cam != null) cam.Dip(-0.6f);
                    AbyssAudio.At(AbyssSfx.Scrape, hold, 0.7f, 1.2f, 20f);
                }
                else
                {
                    JumpOff(n);
                    return;
                }
            }

            if (lungeLeft > 0f)
            {
                float d = Mathf.Min(lungeLeft, tuning.hopUp * dt);
                lungeLeft -= d;
                if (!Step(ref hold, ref n, lungeMove, d)) lungeLeft = 0f;
            }
            else if (mv.sqrMagnitude > 0.01f)
            {
                Step(ref hold, ref n, mv, tuning.climbSpeed * Mathf.Min(1f, mv.magnitude) * dt);
                scrapeTimer -= dt;
                if (scrapeTimer <= 0f)
                {
                    scrapeTimer = 0.3f;
                    AbyssAudio.At(AbyssSfx.Scrape, hold, 0.4f, UnityEngine.Random.Range(0.85f, 1.15f), 20f);
                }
            }
            if (!IsGripping || mantling) return;   // subiu num topo

            holdLocal = gripT.InverseTransformPoint(hold);
            normalLocal = gripT.InverseTransformDirection(n);
            gripPoint = lastHold = hold;
            gripNormal = n;
            Vector3 feet = FeetFor(hold, n);
            if (snapT < 1f)
            {
                snapT = Mathf.Min(1f, snapT + dt / 0.16f);
                feet = Vector3.Lerp(snapFrom, feet, AbyssKit.EaseOutCubic(snapT));
            }
            player.transform.position = feet;
        }

        /// <summary>
        /// ProcessClimbableSurfaceInfo: N×N raios em volta de 'hold' contra a normal; média dos pontos e normais que
        /// acertam pelo (os que caem na placa lisa ficam de fora, puxando o jogador para o meio da faixa). O ponto médio
        /// é re-projetado na superfície pela normal média.
        /// </summary>
        bool AverageSurface(Vector3 hold, Vector3 n, out Vector3 avgPoint, out Vector3 avgNormal)
        {
            avgPoint = hold;
            avgNormal = n;
            int g = Mathf.Clamp(tuning.traceGrid, 2, 5);
            float sp = tuning.traceSpacing;
            Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            Vector3 v = Vector3.Cross(n, u);
            Vector3 sumP = Vector3.zero, sumN = Vector3.zero;
            int count = 0;
            float c0 = (g - 1) * 0.5f;
            for (int i = 0; i < g; i++)
                for (int j = 0; j < g; j++)
                {
                    Vector3 o = hold + u * ((i - c0) * sp) + v * ((j - c0) * sp);
                    if (!Probe(o, n, out RaycastHit h)) continue;
                    sumP += h.point;
                    sumN += h.normal;
                    count++;
                }
            if (count == 0 || sumN.sqrMagnitude < 1e-6f) return false;
            avgNormal = sumN.normalized;
            Vector3 mean = sumP / count;
            avgPoint = Probe(mean, avgNormal, out RaycastHit c) ? c.point : mean;
            return true;
        }

        /// <summary>Raio de fora para dentro em 'target': o primeiro acerto tem de ser pelo virado mais ou menos para 'n'.</summary>
        bool Probe(Vector3 target, Vector3 n, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(target + n * 0.9f, -n, Hits, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = Hits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(player.transform) || h.distance >= bestD) continue;
                bestD = h.distance;
                best = h;
            }
            if (bestD == float.MaxValue) return false;
            return ClimbableSurface.IsClimbableAt(best.collider, best.normal) && Vector3.Dot(best.normal, n) > 0.25f;
        }

        /// <summary>
        /// SnapMovementToClimbableSurfaces: anda 'dist' pela superfície em sub-passos de até 0,25 m. Cada sub-passo vai pelo
        /// plano tangente e re-sonda no ponto projetado. false = bloqueado (fim do pelo, placa lisa, o corpo não cabe).
        /// </summary>
        bool Step(ref Vector3 hold, ref Vector3 n, Vector2 mv, float dist)
        {
            Basis(n, out Vector3 up, out Vector3 right);
            Vector3 dir = right * mv.x + up * mv.y;
            if (dir.sqrMagnitude < 1e-6f || dist <= 0f) return false;
            dir.Normalize();
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 0.25f));
            float d = dist / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 target = hold + dir * d;
                if (Probe(target, n, out RaycastHit hit))
                {
                    if (BodyBlocked(FeetFor(hit.point, hit.normal), hit.collider)) return false;
                    if (hit.collider != gripCol) SetGrip(hit.collider);
                    hold = hit.point;
                    Vector3 nn = Vector3.Slerp(n, hit.normal, 0.6f).normalized;
                    Vector3 nd = Vector3.ProjectOnPlane(dir, nn);
                    if (nd.sqrMagnitude < 1e-6f) return true;
                    dir = nd.normalized;
                    n = nn;
                    continue;
                }
                // acabou o pelo: subindo, procura um topo para ficar de pé
                if (mv.y > 0.3f && FindMantleSpot(hold, n, dir, out Vector3 top, out Collider topCol)) BeginMantle(top, topCol);
                return false;
            }
            return true;
        }

        /// <summary>Cima e direita na superfície (relativos à câmera em pisos e tetos).</summary>
        void Basis(Vector3 n, out Vector3 surfUp, out Vector3 surfRight)
        {
            Transform c = cam != null && cam.Cam != null ? cam.Cam.transform : player.transform;
            if (Mathf.Abs(n.y) < 0.8f)
            {
                surfUp = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
                surfRight = Vector3.ProjectOnPlane(c.right, n);
                if (surfRight.sqrMagnitude < 0.05f) surfRight = Vector3.Cross(n, surfUp);
                surfRight.Normalize();
            }
            else
            {
                surfUp = Vector3.ProjectOnPlane(c.forward, n);
                if (surfUp.sqrMagnitude < 0.05f) surfUp = Vector3.ProjectOnPlane(c.up, n);
                surfUp.Normalize();
                surfRight = Vector3.Cross(n, surfUp).normalized;
                if (n.y < 0f) surfRight = -surfRight;
            }
        }

        /// <summary>
        /// Onde ficam os olhos agarrado em 'hold' numa superfície de normal 'n': parede = a gripDistance dela, um pouco
        /// acima das mãos; topo = em pé; embaixo (braço virado) = pendurado, abaixo das pontas do pelo.
        /// O CharacterController não gira: os pés ficam sempre embaixo dos olhos.
        /// </summary>
        Vector3 EyeFor(Vector3 hold, Vector3 n)
        {
            float off = tuning.gripDistance;
            float y = Mathf.Clamp(n.y, -1f, 1f);
            if (y >= 0f) return hold + n * (off * (1f - y)) + Vector3.up * Mathf.Lerp(0.3f, EyeHeight + 0.04f, y);
            return hold + n * Mathf.Lerp(off, off + 0.15f, -y) + Vector3.up * Mathf.Lerp(0.3f, 0f, -y);
        }

        Vector3 FeetFor(Vector3 hold, Vector3 n) => EyeFor(hold, n) - Vector3.up * EyeHeight;

        /// <summary>O corpo (cápsula em pé) bate em algo que não seja pelo, o próprio Colosso ou o colisor ignorado?</summary>
        bool BodyBlocked(Vector3 feet, Collider ignore)
        {
            float r = motor.radius * 0.85f;
            Vector3 a = feet + Vector3.up * (r + 0.1f);
            Vector3 b = feet + Vector3.up * (motor.standHeight - r - 0.05f);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, Overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            MovingSurface own = gripCol != null ? gripCol.GetComponentInParent<MovingSurface>() : null;
            for (int i = 0; i < n; i++)
            {
                var c = Overlap[i];
                if (c == null || c == ignore || c.transform.IsChildOf(player.transform)) continue;
                if (ClimbableSurface.IsClimbable(c)) continue;
                // o resto do mesmo corpo (mão, braço): quem bloqueia o caminho ali é o Probe
                if (own != null && own.colossus)
                {
                    var ms = c.GetComponentInParent<MovingSurface>();
                    if (ms != null && ms.AirFrame == own.AirFrame) continue;
                }
                return true;
            }
            return false;
        }

        void JumpOff(Vector3 n)
        {
            Vector3 away = n;
            away.y = Mathf.Max(0f, away.y);
            Release(away.normalized * 7f + Vector3.up * 8f, true);
            regrabBlockUntil = Time.time + 0.4f;
        }

        // =====================================================================
        // Subir numa borda (mantle)
        // =====================================================================

        /// <summary>
        /// Procura onde ficar de pé saindo do pelo por cima: à frente do movimento, deslocado para os lados (até 1,2 m) e
        /// em três profundidades. Só no chão do mundo (a espiral), nunca no corpo do Colosso.
        /// </summary>
        bool FindMantleSpot(Vector3 hold, Vector3 n, Vector3 dir, out Vector3 spot, out Collider spotCol)
        {
            spot = Vector3.zero;
            spotCol = null;
            var world = ManifoldProceduralWorld.Instance;
            Basis(n, out _, out Vector3 right);
            Vector3 chest = Chest;
            float bestScore = float.MaxValue;
            for (int d = 0; d < MantleDepth.Length; d++)
                for (int s = 0; s < MantleSide.Length; s++)
                {
                    float score = Mathf.Abs(MantleSide[s]) + d * 0.5f;
                    if (score >= bestScore) continue;
                    Vector3 probe = hold + dir * 0.5f + right * MantleSide[s] - n * MantleDepth[d] + Vector3.up * 2.2f;
                    if (!Physics.Raycast(probe, Vector3.down, out RaycastHit top, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (top.normal.y < 0.7f || top.collider.transform.IsChildOf(player.transform)) continue;
                    if (world != null && !world.IsWorldCollider(top.collider)) continue;
                    if (top.point.y < hold.y - 1.2f || top.point.y > hold.y + 2.4f) continue;
                    Vector3 feet = top.point + Vector3.up * 0.06f;
                    if (BodyBlocked(feet, null)) continue;
                    if (Occluded(chest, feet + Vector3.up * 1f, top.collider)) continue;
                    bestScore = score;
                    spot = top.point;
                    spotCol = top.collider;
                }
            return spotCol != null;
        }

        void BeginMantle(Vector3 top, Collider col)
        {
            Vector3 from = player.transform.position;
            Vector3 to = top + Vector3.up * 0.06f;
            bool wasGripping = IsGripping;
            IsGripping = false;
            gripCol = null;
            gripT = null;
            lungeLeft = 0f;
            Pinned = false;
            mantling = true;
            mantleRef = col != null ? col.transform : null;
            mantleFromLocal = mantleRef != null ? mantleRef.InverseTransformPoint(from) : from;
            mantleToLocal = mantleRef != null ? mantleRef.InverseTransformPoint(to) : to;
            mantleT = 0f;
            mantleTime = Mathf.Lerp(0.24f, 0.42f, Mathf.InverseLerp(0.3f, 2.2f, to.y - from.y));
            Vector3 fwd = to - from;
            fwd.y = 0f;
            mantleExit = fwd.sqrMagnitude > 1e-4f ? fwd.normalized * 3f : Vector3.zero;
            motor.ExternalControl = true;
            AbyssAudio.At(AbyssSfx.Grab, top, 0.6f, 0.8f, 20f);
            if (cam != null) cam.Dip(0.8f);
            if (wasGripping) Released?.Invoke(true);
        }

        void TickMantle(float dt)
        {
            mantleT += dt / Mathf.Max(0.05f, mantleTime);
            float k = Mathf.Clamp01(mantleT);
            Vector3 a = mantleRef != null ? mantleRef.TransformPoint(mantleFromLocal) : mantleFromLocal;
            Vector3 b = mantleRef != null ? mantleRef.TransformPoint(mantleToLocal) : mantleToLocal;
            // primeiro sobe, depois avança: o corpo passa por cima da borda
            float up = AbyssKit.EaseOutCubic(Mathf.Clamp01(k * 1.6f));
            float fwd = AbyssKit.EaseInOut(Mathf.Clamp01((k - 0.25f) / 0.75f));
            float y = Mathf.Max(Mathf.Lerp(a.y, b.y, up), Mathf.Lerp(a.y, b.y, fwd));
            player.transform.position = new Vector3(Mathf.Lerp(a.x, b.x, fwd), y, Mathf.Lerp(a.z, b.z, fwd));
            if (k < 1f) return;
            mantling = false;
            mantleRef = null;
            motor.ExternalControl = false;
            motor.SetHorizontalVelocity(mantleExit);
            motor.SetVerticalSpeed(0f);
            regrabBlockUntil = Time.time + 0.3f;
            Mantled?.Invoke();
        }

        // =====================================================================
        // LateUpdate: chão e referencial
        // =====================================================================

        void LateUpdate()
        {
            if (!Bind() || suspended) return;
            float dt = Time.deltaTime;
            Vector3 p = player.transform.position;
            GroundCollider = null;
            bool standing = !IsGripping && !mantling && motor.IsGrounded && !motor.ExternalControl;
            if (standing) GroundCollider = FindGround(p);

            if (IsGripping)
            {
                SetFrame(gripCol != null ? gripCol.GetComponentInParent<MovingSurface>() : null);
                airborneTime = 0f;
            }
            else if (mantling)
            {
                SetFrame(mantleRef != null ? mantleRef.GetComponentInParent<MovingSurface>() : null);
                airborneTime = 0f;
            }
            else if (standing)
            {
                SetFrame(GroundCollider != null ? GroundCollider.GetComponentInParent<MovingSurface>() : null);
                airborneTime = 0f;
            }
            else if (motor.ExternalControl)
            {
                ReleaseFrame(false);   // outro sistema pegou o jogador (vault, salto, corredor)
            }
            else if (frame != null)
            {
                var air = frame.AirFrame;
                if (air != frame) SetFrame(air);
                airborneTime += dt;
                if (airborneTime > Mathf.Max(0.05f, air.airborneFollow) || !air.InDomain(p)) ReleaseFrame(true);
            }

            hasAnchor = frame != null && !IsGripping && !mantling;
            if (hasAnchor) anchorLocal = frame.transform.InverseTransformPoint(p);
        }

        void SetFrame(MovingSurface s)
        {
            if (s == frame) return;
            frame = s;
            if (s == null) frameVel = Vector3.zero;
        }

        void ReleaseFrame(bool inheritVelocity)
        {
            if (frame == null) return;
            if (inheritVelocity && motor != null)
            {
                Vector3 v = motor.Velocity;
                motor.SetHorizontalVelocity(new Vector3(v.x + frameVel.x, 0f, v.z + frameVel.z));
                motor.SetVerticalSpeed(v.y + frameVel.y);
            }
            frame = null;
            frameVel = Vector3.zero;
            hasAnchor = false;
        }

        Collider FindGround(Vector3 p)
        {
            float r = motor.radius;
            int n = Physics.SphereCastNonAlloc(p + Vector3.up * (r + 0.1f), r * 0.92f, Vector3.down, Hits, 0.45f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(player.transform)) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;
                if (h.normal.y < 0.5f) continue;
                if (h.distance < bestD) { bestD = h.distance; best = h.collider; }
            }
            return best;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Solta o pelo. voluntary = soltou o Shift ou pulou (o impulso é um pulo).</summary>
        public void Release(Vector3 impulse, bool voluntary)
        {
            if (!IsGripping) return;
            IsGripping = false;
            gripCol = null;
            gripT = null;
            lungeLeft = 0f;
            Pinned = false;
            if (motor != null)
            {
                motor.ExternalControl = false;
                motor.SetHorizontalVelocity(new Vector3(impulse.x, 0f, impulse.z));
                motor.SetVerticalSpeed(impulse.y);
            }
            regrabBlockUntil = Mathf.Max(regrabBlockUntil, Time.time + 0.2f);
            // continua no referencial (no ar): cai relativo ao que estava agarrado, depois herda a velocidade dele
            hasAnchor = false;
            if (player != null && frame != null)
            {
                anchorLocal = frame.transform.InverseTransformPoint(player.transform.position);
                hasAnchor = true;
                airborneTime = 0f;
            }
            Released?.Invoke(voluntary);
        }

        /// <summary>Agarra já (respawn no braço erguido, roteiro). pinned = não precisa de Shift e não anda.</summary>
        public void ForceGrip(Collider c, Vector3 point, Vector3 normal, bool pinned)
        {
            if (!Bind() || c == null) return;
            suspended = false;
            if (mantling)
            {
                mantling = false;
                mantleRef = null;
            }
            IsGripping = false;
            BeginGrip(c, point, normal);
            snapT = 1f;
            Pinned = pinned;
            player.transform.position = FeetFor(point, normal);
            Physics.SyncTransforms();
        }

        /// <summary>Bloqueia agarrar por alguns segundos (arremessado pelo Colosso).</summary>
        public void BlockGrab(float seconds) => regrabBlockUntil = Mathf.Max(regrabBlockUntil, Time.time + seconds);

        /// <summary>Solta tudo e sai de qualquer referencial (respawn, cutscene, teleporte).</summary>
        public void ResetState()
        {
            if (IsGripping) Release(Vector3.zero, false);
            if (mantling)
            {
                mantling = false;
                mantleRef = null;
                if (motor != null) motor.ExternalControl = false;
            }
            frame = null;
            hasAnchor = false;
            frameVel = Vector3.zero;
            yawRef = null;
            Pinned = false;
            lungeLeft = 0f;
            GrabAvailable = false;
            if (motor != null) motor.AltSlideHeld = false;
        }
    }
}
