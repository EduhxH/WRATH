using System;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// Escalada e estamina estilo Shadow of the Colossus, e o "referencial" que carrega o jogador em coisas que se movem.
    ///
    /// Referencial (MovingSurface): em pé numa superfície móvel (osso do Colosso, ilha de resgate), o movimento dela
    /// é aplicado ao jogador ANTES do PlayerMotor, direto no transform (sem colisão: como um elevador), e o yaw da
    /// câmera gira junto. No ar continua no referencial AirFrame (o Colosso inteiro) enquanto estiver no domínio dele:
    /// os pulos entre as placas das costas são relativos ao Colosso, não ao céu. Ao sair, herda a velocidade do ponto.
    ///
    /// Agarrar: segurando Shift / RB perto de uma superfície com runas (ClimbableSurface), o jogador fica preso nela
    /// (PlayerMotor.ExternalControl). WASD escala (relativo à câmera), pular gasta estamina (W = salto para cima,
    /// senão salto para trás), soltar o botão = cair. Saindo da área escalável por cima/do lado para um topo plano,
    /// sobe nele sozinho.
    ///
    /// Estamina: gasta devagar agarrado e rápido durante o tremor; recupera solto: rápido em plataformas de
    /// descanso e ilhas, devagar em outras partes do Colosso. Zerou agarrado = solta e só agarra de novo com 30%.
    /// Em pé no Colosso durante o tremor (sem agarrar): arremessado depois de flingGrace.
    ///
    /// Ordem -60: depois do Colosso/ilhas (-70) moverem os transforms e antes da câmera (-50) e do PlayerMotor (0).
    /// Faz o Physics.SyncTransforms do quadro.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class ColossusClimbAndStamina : MonoBehaviour
    {
        public static ColossusClimbAndStamina Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();

        public float Stamina { get; private set; }
        public float MaxStamina => Mathf.Max(1f, tuning.maxStamina);
        public float StaminaFraction => Stamina / MaxStamina;
        public bool IsGripping { get; private set; }
        /// <summary>No referencial de algo que se move (em pé, agarrado ou no ar perto dele).</summary>
        public bool InFrame => frame != null;
        public MovingSurface Frame => frame;
        public bool OnColossus => (frame != null && frame.colossus) || (IsGripping && gripSurface != null && gripSurface.colossus);
        public bool Exhausted => Time.time < exhaustedUntil || exhaustedLock;
        /// <summary>Escrito pelo ColossusBossController: o Colosso está tremendo.</summary>
        public bool ShakeActive { get; set; }
        /// <summary>Desliga agarrar e o arremesso (cutscenes, fim).</summary>
        public bool Disabled { get; set; }
        /// <summary>Velocidade do referencial no ponto do jogador.</summary>
        public Vector3 FrameVelocity => frameVel;
        /// <summary>Superfície agarrada (normal para fora).</summary>
        public Vector3 GripNormal => gripNormalWorld;
        public Collider GroundCollider { get; private set; }

        public event Action Gripped, Released, Flung, StaminaEmpty;

        WrathPlayer player;
        PlayerMotor motor;
        PlayerCamera cam;

        // referencial
        MovingSurface frame;
        Vector3 anchorLocal;
        Transform yawRef;
        Quaternion yawRefPrev;
        float airborneTime;
        Vector3 frameVel;
        bool hasAnchor;

        // agarrado
        Collider gripCol;
        Transform gripT;
        Vector3 holdLocal, normalLocal, gripNormalWorld;
        MovingSurface gripSurface;
        float regrabBlockUntil, exhaustedUntil, stepTimer, flingTimer, gripTime;
        bool exhaustedLock;

        static readonly Collider[] Overlap = new Collider[32];
        static readonly RaycastHit[] Hits = new RaycastHit[8];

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

        public void Init(Act4Tuning t)
        {
            if (t != null) tuning = t;
            Stamina = MaxStamina;
        }

        bool Bind()
        {
            if (player != null && motor != null) return true;
            player = WrathPlayer.Instance;
            if (player == null) return false;
            motor = player.Motor;
            cam = player.Camera;
            if (Stamina <= 0f && !exhaustedLock) Stamina = MaxStamina;
            return motor != null;
        }

        // =====================================================================
        // Update: carregar, agarrar, estamina
        // =====================================================================

        void Update()
        {
            if (!Bind()) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool dead = player.Health != null && player.Health.IsDead;

            ApplyYawCarry();
            if (IsGripping)
            {
                if (dead || Disabled) Release(Vector3.zero, false);
                else TickGrip(dt);
            }
            else if (frame != null && hasAnchor)
            {
                // carrega: o ponto do jogador no referencial vai para onde o referencial foi
                Vector3 target = frame.transform.TransformPoint(anchorLocal);
                Vector3 delta = target - player.transform.position;
                if (delta.sqrMagnitude > 1e-8f) player.transform.position = target;
                frameVel = Vector3.Lerp(frameVel, delta / dt, 0.5f);
            }

            if (!IsGripping && !dead && !Disabled) TryGrab();
            if (!Disabled) TickFling(dt);
            TickStamina(dt);
            Physics.SyncTransforms();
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
        // LateUpdate: chão e referencial
        // =====================================================================

        void LateUpdate()
        {
            if (!Bind()) return;
            float dt = Time.deltaTime;
            Vector3 p = player.transform.position;
            GroundCollider = null;
            if (!IsGripping && motor.IsGrounded) GroundCollider = FindGround(p);

            if (IsGripping)
            {
                SetFrame(gripSurface);
                airborneTime = 0f;
            }
            else if (motor.IsGrounded && !motor.ExternalControl)
            {
                MovingSurface s = GroundCollider != null ? GroundCollider.GetComponentInParent<MovingSurface>() : null;
                SetFrame(s);
                airborneTime = 0f;
            }
            else if (frame != null && !motor.ExternalControl)
            {
                var air = frame.AirFrame;
                if (air != frame) SetFrame(air);
                airborneTime += dt;
                if (airborneTime > Mathf.Max(0.05f, air.airborneFollow) || !air.InDomain(p)) ReleaseFrame(true);
            }

            hasAnchor = frame != null;
            if (frame != null) anchorLocal = frame.transform.InverseTransformPoint(p);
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
        // Agarrar
        // =====================================================================

        void TryGrab()
        {
            if (!WrathInput.GrabHeld || Exhausted || Time.time < regrabBlockUntil || motor.ExternalControl || Stamina <= 0f) return;
            Vector3 chest = player.transform.position + Vector3.up * 1.25f;
            int n = Physics.OverlapSphereNonAlloc(chest, tuning.grabReach + motor.radius, Overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider best = null;
            Vector3 bestPoint = Vector3.zero;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = Overlap[i];
                if (!ClimbableSurface.IsClimbable(c)) continue;
                Vector3 q = c.ClosestPoint(chest);
                float d = (q - chest).sqrMagnitude;
                if (d < 1e-6f) continue;   // dentro do colisor
                if (d < bestD) { bestD = d; best = c; bestPoint = q; }
            }
            if (best == null) return;
            Vector3 dir = bestPoint - chest;
            if (!best.Raycast(new Ray(chest - dir.normalized * 0.2f, dir.normalized), out RaycastHit hit, dir.magnitude + 0.6f)) return;
            BeginGrip(best, hit.point, hit.normal);
        }

        void BeginGrip(Collider c, Vector3 point, Vector3 normal)
        {
            gripCol = c;
            gripT = c.transform;
            holdLocal = gripT.InverseTransformPoint(point);
            normalLocal = gripT.InverseTransformDirection(normal);
            gripNormalWorld = normal;
            gripSurface = c.GetComponentInParent<MovingSurface>();
            IsGripping = true;
            gripTime = Time.time;
            motor.ExternalControl = true;
            motor.SetHorizontalVelocity(Vector3.zero);
            motor.SetVerticalSpeed(0f);
            hasAnchor = false;
            SetFrame(gripSurface);
            player.transform.position = FeetFor(point, normal);
            AbyssAudio.At(AbyssSfx.Grab, point, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f), 25f);
            if (cam != null) cam.Dip(0.4f);
            Gripped?.Invoke();
        }

        /// <summary>Posição dos pés para segurar em 'hold' numa superfície de normal 'n'.</summary>
        Vector3 FeetFor(Vector3 hold, Vector3 n)
        {
            float up = Mathf.Clamp01(n.y);
            float off = motor.radius + 0.15f;
            return hold + n * off * (1f - up) + Vector3.up * Mathf.Lerp(-1.35f, 0.04f, up);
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
            gripNormalWorld = n;

            if (!WrathInput.GrabHeld)
            {
                Release(Vector3.zero, false);
                return;
            }

            Vector2 mv = motor.InputLocked ? Vector2.zero : WrathInput.Move;
            if (WrathInput.JumpPressed && !motor.InputLocked)
            {
                Leap(n, mv);
                return;
            }

            if (mv.sqrMagnitude > 0.01f)
            {
                Vector3 surfUp, surfRight;
                Basis(n, out surfUp, out surfRight);
                Vector3 move = (surfRight * mv.x + surfUp * mv.y);
                if (move.sqrMagnitude > 1f) move.Normalize();
                move *= tuning.climbSpeed * (ShakeActive ? 0.45f : 1f) * dt;
                TryClimbMove(ref hold, ref n, move, mv.y > 0.3f);
                if (!IsGripping) return;   // subiu num topo (mantle)
                stepTimer -= dt;
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.42f;
                    AbyssAudio.At(AbyssSfx.Scrape, hold, 0.45f, UnityEngine.Random.Range(0.85f, 1.15f), 20f);
                }
            }

            player.transform.position = FeetFor(hold, n);
            if (ShakeActive && cam != null) cam.AddTrauma(dt * 1.2f);
        }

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

        /// <summary>Anda pela superfície: re-sonda em cada passo; sai para um topo plano se acabar a área escalável.</summary>
        void TryClimbMove(ref Vector3 hold, ref Vector3 n, Vector3 move, bool goingUp)
        {
            Vector3 next = hold + move;
            var ray = new Ray(next + n * 0.6f, -n);
            if (Physics.Raycast(ray, out RaycastHit hit, 1.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(player.transform))
            {
                if (ClimbableSurface.IsClimbable(hit.collider) && Vector3.Dot(hit.normal, n) > 0.2f)
                {
                    if (!BodyBlocked(FeetFor(hit.point, hit.normal), hit.collider))
                    {
                        if (hit.collider != gripCol)
                        {
                            gripCol = hit.collider;
                            gripT = hit.collider.transform;
                            gripSurface = hit.collider.GetComponentInParent<MovingSurface>();
                        }
                        hold = hit.point;
                        n = Vector3.Slerp(n, hit.normal, 0.5f).normalized;
                        holdLocal = gripT.InverseTransformPoint(hold);
                        normalLocal = gripT.InverseTransformDirection(n);
                        return;
                    }
                }
                else if (hit.normal.y > 0.7f && TryMantle(hit.point)) return;
            }
            // acabou a área escalável: um topo plano ao alcance? sobe nele
            Vector3 probe = hold + move.normalized * 0.6f + Vector3.up * 1.7f - n * 0.9f;
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit top, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && top.normal.y > 0.7f && !top.collider.transform.IsChildOf(player.transform)
                && (goingUp || top.point.y < hold.y + 0.8f))
                TryMantle(top.point);
        }

        bool BodyBlocked(Vector3 feet, Collider ignore)
        {
            float r = motor.radius * 0.85f;
            Vector3 a = feet + Vector3.up * (r + 0.1f);
            Vector3 b = feet + Vector3.up * (motor.standHeight - r - 0.05f);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, Overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Overlap[i];
                if (c == ignore || c.transform.IsChildOf(player.transform)) continue;
                if (ClimbableSurface.IsClimbable(c)) continue;   // a própria faixa de runas
                return true;
            }
            return false;
        }

        bool TryMantle(Vector3 top)
        {
            Vector3 feet = top + Vector3.up * 0.06f;
            if (BodyBlocked(feet, null)) return false;
            Release(Vector3.zero, false);
            player.transform.position = feet;
            if (cam != null) cam.Dip(1.2f);
            AbyssAudio.At(AbyssSfx.Grab, top, 0.6f, 0.8f, 20f);
            return true;
        }

        void Leap(Vector3 n, Vector2 mv)
        {
            if (Stamina < tuning.leapCost)
            {
                Release(Vector3.zero, false);
                return;
            }
            Stamina -= tuning.leapCost;
            Vector3 impulse;
            if (mv.y > 0.4f)
            {
                // salto para cima ao longo da parede (agarra de novo logo depois)
                Vector3 surfUp = Mathf.Abs(n.y) < 0.8f ? Vector3.ProjectOnPlane(Vector3.up, n).normalized : Vector3.up;
                impulse = surfUp * 11f + n * 1.5f;
                Release(impulse, true);
                regrabBlockUntil = Time.time + 0.15f;
            }
            else
            {
                // salto para trás (para longe da superfície), com um pouco da direção lateral
                Basis(n, out _, out Vector3 right);
                impulse = n * 9f + Vector3.up * 7f + right * mv.x * 5f;
                Release(impulse, true);
                regrabBlockUntil = Time.time + 0.35f;
            }
        }

        /// <summary>Solta a superfície. jumped = o impulso é um pulo (não cancela a subida).</summary>
        public void Release(Vector3 impulse, bool jumped)
        {
            if (!IsGripping) return;
            IsGripping = false;
            gripCol = null;
            gripT = null;
            if (motor != null)
            {
                motor.ExternalControl = false;
                motor.SetHorizontalVelocity(new Vector3(impulse.x, 0f, impulse.z));
                motor.SetVerticalSpeed(impulse.y);
            }
            if (!jumped) regrabBlockUntil = Mathf.Max(regrabBlockUntil, Time.time + 0.2f);
            // continua no referencial (no ar): cai relativo ao Colosso
            hasAnchor = false;
            if (player != null && frame != null) { anchorLocal = frame.transform.InverseTransformPoint(player.transform.position); hasAnchor = true; }
            Released?.Invoke();
        }

        // =====================================================================
        // Tremor: em pé no Colosso = arremessado
        // =====================================================================

        void TickFling(float dt)
        {
            bool standingOnColossus = !IsGripping && motor.IsGrounded && frame != null && frame.colossus;
            if (!ShakeActive || !standingOnColossus)
            {
                flingTimer = 0f;
                return;
            }
            flingTimer += dt;
            if (cam != null) cam.AddTrauma(dt * 1.5f);
            if (flingTimer < tuning.flingGrace) return;
            flingTimer = 0f;
            Vector3 axis = frame.AirFrame.transform.TransformPoint(new Vector3(0f, 12f, 0f));
            Vector3 away = player.transform.position - axis;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = UnityEngine.Random.insideUnitSphere;
            away.y = 0f;
            away.Normalize();
            motor.AddImpulse(away * 15f + Vector3.up * 10f);
            if (cam != null) cam.AddTrauma(0.6f);
            Flung?.Invoke();
        }

        // =====================================================================
        // Estamina
        // =====================================================================

        void TickStamina(float dt)
        {
            if (IsGripping)
            {
                float drain = tuning.gripDrain * (ShakeActive ? tuning.shakeDrainMultiplier : 1f);
                if (Time.time - gripTime < 0.25f) drain *= 0.5f;
                Stamina -= drain * dt;
                if (Stamina <= 0f)
                {
                    Stamina = 0f;
                    exhaustedLock = true;
                    exhaustedUntil = Time.time + 0.8f;
                    Release(Vector3.zero, false);
                    StaminaEmpty?.Invoke();
                }
                return;
            }
            float regen = 0f;
            if (motor.IsGrounded)
            {
                if (ClimbableSurface.IsRest(GroundCollider)) regen = tuning.regenRest;
                else if (frame != null && frame.colossus) regen = tuning.regenBody;
                else regen = tuning.regenIsland;
            }
            Stamina = Mathf.Min(MaxStamina, Stamina + regen * dt);
            if (exhaustedLock && Stamina >= MaxStamina * 0.3f) exhaustedLock = false;
        }

        /// <summary>Enche a estamina (checkpoint, epílogo).</summary>
        public void Refill()
        {
            Stamina = MaxStamina;
            exhaustedLock = false;
        }

        /// <summary>Solta tudo e sai de qualquer referencial (cutscene / teleporte).</summary>
        public void ResetState()
        {
            if (IsGripping) Release(Vector3.zero, false);
            frame = null;
            hasAnchor = false;
            frameVel = Vector3.zero;
            yawRef = null;
        }
    }
}
