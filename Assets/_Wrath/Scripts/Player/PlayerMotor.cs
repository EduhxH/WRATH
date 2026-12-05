using System;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Player
{
    public enum MoveState { Normal, Dash, Slide, Slam, Lunge }

    /// <summary>
    /// Movimentação estilo "movement shooter": corrida rápida, pulo com coyote time e buffer,
    /// dash com 3 cargas de estamina, slide (com slide-jump), slam (com pulo turbinado ao aterrissar),
    /// wall jump limitado, wall slide e impulsos externos (rocket jump, knockback).
    /// Usa CharacterController; o pivô do objeto fica nos pés.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("Corpo")]
        public float standHeight = 1.9f;
        public float slideHeight = 0.9f;
        public float radius = 0.4f;

        [Header("Chão")]
        public float runSpeed = 16f;
        public float groundAccel = 140f;
        public float overspeedDecel = 45f;   // freio quando está acima da velocidade de corrida (pós dash/slide)

        [Header("Ar")]
        public float airAccel = 55f;
        public float airMaxSpeed = 16f;
        public float gravity = 42f;
        public float maxFallSpeed = 75f;

        [Header("Pulo")]
        public float jumpSpeed = 13.5f;
        public float coyoteTime = 0.12f;
        public float jumpBufferTime = 0.12f;

        [Header("Dash")]
        [Tooltip("Desligado = Shift/LB não dão dash (Ato 4: o Shift vira o botão de agarrar no Colosso).")]
        public bool dashEnabled = true;
        public int staminaPips = 3;
        public float staminaRegenPerSecond = 1.4f;
        public float dashSpeed = 50f;
        public float dashDuration = 0.18f;
        public float dashJumpSpeed = 30f;     // velocidade horizontal ao pular durante o dash

        [Header("Slide")]
        public float slideSpeed = 24f;
        public float slideMinTime = 0.15f;

        [Header("Slam")]
        public float slamSpeed = 85f;
        public float slamBounceWindow = 0.25f;
        public float slamBounceMaxBonus = 22f;
        public float slamShockwaveRadius = 4.5f;
        public float slamShockwaveDamage = 15f;

        [Header("Parede")]
        public int maxWallJumps = 3;
        public float wallJumpUp = 14f;
        public float wallJumpOut = 15f;
        public float wallSlideMaxFall = 7f;

        [Header("Corrida automática (Ato 3)")]
        [Tooltip("Corre sozinho para a frente do MoveSpace (perseguição do Ato 3). Frente e lado são tratados separadamente: " +
                 "W/S não existem aqui (quem quiser variar a velocidade muda autoRunSpeed), A/D andam de lado.")]
        public bool autoRun;
        public float autoRunSpeed = 15f;
        public float strafeSpeed = 8.5f;
        public float strafeAccel = 75f;
        public float forwardAccel = 30f;
        public float forwardDecel = 20f;
        public float airStrafeAccel = 40f;

        [Header("Slide com impulso (padrão: velocidade constante)")]
        [Tooltip("Velocidade extra no começo do slide; decai com slideDecay (por segundo).")]
        public float slideBoost;
        public float slideDecay;
        [Tooltip("Duração máxima do slide em segundos (0 = enquanto segurar).")]
        public float slideMaxTime;
        [Tooltip("O slide só começa num novo aperto (segurar não emenda um slide no outro).")]
        public bool slideNeedsPress;
        public float slideCooldown;
        [Tooltip("Corrida automática: fração do controle lateral que sobra durante o slide.")]
        [Range(0f, 1f)] public float slideStrafeControl = 0.6f;

        // ---------------- Estado público ----------------
        public MoveState State { get; private set; } = MoveState.Normal;
        public Vector3 Velocity => velocity;
        public bool IsGrounded { get; private set; }
        public bool IsSliding => State == MoveState.Slide;
        public bool IsDashing => State == MoveState.Dash || State == MoveState.Lunge;
        public bool IsSlamming => State == MoveState.Slam;
        public bool IsInvulnerable => State == MoveState.Dash;
        public float Stamina { get; private set; }
        public int MaxStamina => staminaPips;
        public int WallJumpsLeft { get; private set; }
        public Vector2 MoveInput { get; private set; }
        public bool IsAgainstWall => Time.time - lastWallTime < 0.12f;
        public Vector3 WallNormal => lastWallNormal;
        public float CurrentHeight => controller.height;
        public float HorizontalSpeed => new Vector3(velocity.x, 0f, velocity.z).magnitude;
        public bool InputLocked { get; set; }
        /// <summary>Mantém o slide mesmo sem a tecla e além do tempo máximo (Ato 3: viga logo à frente). Padrão: false.</summary>
        public bool ForceSlide { get; set; }
        /// <summary>
        /// Outro sistema move o jogador (Ato 4: agarrado ao Colosso, sugado pelo buraco negro). O motor não lê input,
        /// não aplica gravidade nem chama CharacterController.Move. Padrão: false.
        /// </summary>
        public bool ExternalControl { get; set; }
        /// <summary>
        /// Slide pedido por outro sistema (Ato 4: Shift no chão, sem nada para agarrar ao alcance). Vale como segurar a
        /// tecla de slide, mas nunca vira slam no ar. Escrito a cada quadro antes do motor. Padrão: false.
        /// </summary>
        public bool AltSlideHeld { get; set; }
        bool altSlideWasHeld;
        bool SlideHeldAny => WrathInput.SlideHeld || AltSlideHeld;

        /// <summary>Base do movimento (frente/direita). Vazio = o próprio jogador (segue o yaw da câmera).</summary>
        public Transform MoveSpace { get; set; }
        /// <summary>Multiplica as velocidades-alvo no chão (tropeço do Ato 3). 1 = normal.</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>Multiplica a gravidade (zona "Up is Down" do Ato 3). 1 = normal.</summary>
        public float GravityScale { get; set; } = 1f;
        /// <summary>
        /// Multiplica a gravidade no ar durante o Air Combo (ápice e janela de juggle). Só o AerialCombat mexe;
        /// fica separado do GravityScale para não brigar com as zonas do Ato 3. 1 = normal.
        /// </summary>
        public float ComboGravityScale { get; set; } = 1f;

        /// <summary>Velocidade ao longo da frente do MoveSpace (sem MoveSpace: a velocidade horizontal).</summary>
        public float ForwardSpeed
        {
            get
            {
                if (MoveSpace == null) return HorizontalSpeed;
                Vector3 f = MoveSpace.forward; f.y = 0f;
                return Vector3.Dot(velocity, f.normalized);
            }
        }

        // ---------------- Eventos (câmera/HUD/áudio) ----------------
        public event Action Jumped;
        public event Action Dashed;
        public event Action WallJumped;
        public event Action SlideStarted;
        public event Action SlamStarted;            // o Aerial Slam da espada nasce daqui
        public event Action<float> Landed;          // velocidade de impacto
        public event Action<float> SlamLanded;      // altura da queda
        public event Action<Vector3> LungeHit;

        CharacterController controller;
        Vector3 velocity;
        float lastGroundedTime = -10f;
        float lastJumpTime = -10f;
        float jumpBufferTimer;
        float stateTimer;
        Vector3 dashDir;
        Vector3 slideDir;
        float slamStartY;
        float slamBounceUntil;
        float slamBounceBonus;
        float lastWallTime = -10f;
        Vector3 lastWallNormal;
        float groundLockUntil;    // impede "grudar" no chão logo após pular/impulso
        bool wasGrounded;
        float lungeSpeed;
        Action lungeEnded;
        float slideBonus;            // impulso atual do slide (decai)
        float lastSlidePress = -10f;
        float lastSlideEnd = -10f;

        static readonly RaycastHit[] CastBuffer = new RaycastHit[16];
        static readonly IDamageable[] DamageBuffer = new IDamageable[32];

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.height = standHeight;
            controller.radius = radius;
            controller.center = new Vector3(0f, standHeight * 0.5f, 0f);
            controller.stepOffset = 0.45f;
            controller.slopeLimit = 50f;
            controller.skinWidth = 0.06f;
            controller.minMoveDistance = 0f;
            Stamina = staminaPips;
            WallJumpsLeft = maxWallJumps;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (ExternalControl)
            {
                MoveInput = Vector2.zero;
                IsGrounded = false;
                wasGrounded = false;
                return;
            }

            MoveInput = InputLocked ? Vector2.zero : WrathInput.Move;
            Transform basis = MoveSpace != null ? MoveSpace : transform;
            Vector3 fwd = basis.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = basis.right; right.y = 0f; right.Normalize();
            Vector3 wishDir = fwd * MoveInput.y + right * MoveInput.x;
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            UpdateGrounded();
            if (IsGrounded && !wasGrounded) OnLand();
            wasGrounded = IsGrounded;

            if (!InputLocked && WrathInput.JumpPressed) jumpBufferTimer = jumpBufferTime;
            else jumpBufferTimer -= dt;
            bool altSlidePressed = AltSlideHeld && !altSlideWasHeld;
            altSlideWasHeld = AltSlideHeld;
            if (!InputLocked && (WrathInput.SlidePressed || altSlidePressed)) lastSlidePress = Time.time;

            if (State != MoveState.Dash && State != MoveState.Lunge)
                Stamina = Mathf.Min(staminaPips, Stamina + staminaRegenPerSecond * dt);

            // Dash pode cancelar quase tudo. Na corrida automática ele vai para a frente e troca ~1,5 faixa para o lado.
            Vector3 dashWish = autoRun ? (fwd + right * MoveInput.x * 0.45f).normalized : (wishDir.sqrMagnitude > 0.01f ? wishDir : fwd);
            if (dashEnabled && !InputLocked && WrathInput.DashPressed && Stamina >= 1f && State != MoveState.Lunge)
                StartDash(dashWish);

            switch (State)
            {
                case MoveState.Normal: TickNormal(dt, wishDir, fwd, right); break;
                case MoveState.Dash: TickDash(dt); break;
                case MoveState.Slide: TickSlide(dt, wishDir); break;
                case MoveState.Slam: TickSlam(); break;
                case MoveState.Lunge: TickLunge(dt); break;
            }

            Vector3 before = transform.position;
            CollisionFlags flags = controller.Move(velocity * dt);

            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            if ((flags & CollisionFlags.Sides) != 0)
            {
                Vector3 actual = (transform.position - before) / dt;
                if (State == MoveState.Normal)
                {
                    // ao raspar na parede, perde só a componente que entra nela
                    velocity.x = actual.x;
                    velocity.z = actual.z;
                }
                else if (State == MoveState.Slide && new Vector3(actual.x, 0f, actual.z).magnitude < slideSpeed * 0.3f)
                {
                    // bateu de frente numa parede deslizando: para o slide
                    if (TryStand()) { State = MoveState.Normal; velocity.x = actual.x; velocity.z = actual.z; }
                }
            }
        }

        // ---------------- Estados ----------------

        void TickNormal(float dt, Vector3 wishDir, Vector3 fwd, Vector3 right)
        {
            Vector3 h = new Vector3(velocity.x, 0f, velocity.z);

            if (IsGrounded)
            {
                WallJumpsLeft = maxWallJumps;
                if (autoRun)
                {
                    h = AutoRunStep(h, fwd, right, dt, true);
                }
                else
                {
                    float speed = runSpeed * SpeedScale;
                    Vector3 target = wishDir * speed;
                    float accel = h.magnitude > speed + 0.5f ? overspeedDecel : groundAccel;
                    h = Vector3.MoveTowards(h, target, accel * dt);
                }
                velocity = new Vector3(h.x, -4f, h.z);

                if (jumpBufferTimer > 0f)
                {
                    // pulo turbinado logo depois de um slam
                    float bonus = Time.time < slamBounceUntil ? slamBounceBonus : 0f;
                    DoJump(jumpSpeed + bonus);
                    return;
                }

                if (!InputLocked && SlideRequested() && Time.time > groundLockUntil)
                {
                    lastSlidePress = -10f;
                    StartSlide(autoRun ? fwd : (wishDir.sqrMagnitude > 0.01f ? wishDir : (h.sqrMagnitude > 1f ? h.normalized : fwd)));
                    return;
                }
            }
            else
            {
                if (autoRun)
                {
                    h = AutoRunStep(h, fwd, right, dt, false);
                }
                else if (wishDir.sqrMagnitude > 0.01f)
                {
                    // controle no ar estilo Quake: acelera na direção desejada sem cortar o momento
                    float proj = Vector3.Dot(h, wishDir);
                    float add = Mathf.Clamp(airMaxSpeed - proj, 0f, airAccel * dt);
                    h += wishDir * add;
                }
                velocity.x = h.x;
                velocity.z = h.z;
                velocity.y = Mathf.Max(velocity.y - gravity * GravityScale * ComboGravityScale * dt, -maxFallSpeed);

                // wall slide
                if (IsAgainstWall && velocity.y < -wallSlideMaxFall && Vector3.Dot(wishDir, -lastWallNormal) > 0.3f)
                    velocity.y = -wallSlideMaxFall;

                if (jumpBufferTimer > 0f)
                {
                    if (Time.time - lastGroundedTime < coyoteTime && lastJumpTime < lastGroundedTime)
                    {
                        DoJump(jumpSpeed);
                        return;
                    }
                    // na perseguição o wall jump jogaria o jogador de uma parede na outra: desligado
                    if (!autoRun && WallJumpsLeft > 0 && FindWall(out Vector3 n))
                    {
                        DoWallJump(n);
                        return;
                    }
                }

                if (!InputLocked && WrathInput.SlidePressed)
                {
                    StartSlam();
                }
            }
        }

        void TickDash(float dt)
        {
            stateTimer -= dt;
            velocity = dashDir * dashSpeed;

            if (jumpBufferTimer > 0f)
            {
                if (IsGrounded || Time.time - lastGroundedTime < coyoteTime)
                {
                    // dash jump: muito momento horizontal
                    jumpBufferTimer = 0f;
                    ExitToNormal();
                    velocity = dashDir * dashJumpSpeed + Vector3.up * jumpSpeed * 0.9f;
                    MarkJumped();
                    Jumped?.Invoke();
                    return;
                }
                if (WallJumpsLeft > 0 && FindWall(out Vector3 n))
                {
                    ExitToNormal();
                    DoWallJump(n);
                    return;
                }
            }

            if (stateTimer <= 0f)
            {
                ExitToNormal();
                velocity = dashDir * runSpeed;
            }
        }

        void TickSlide(float dt, Vector3 wishDir)
        {
            stateTimer += dt;
            if (slideDecay > 0f) slideBonus *= Mathf.Exp(-slideDecay * dt);

            if (autoRun)
            {
                // perseguição: sempre para a frente do corredor (slideDir), com parte do controle lateral
                Vector3 side = Vector3.Cross(Vector3.up, slideDir);
                float s = Vector3.Dot(new Vector3(velocity.x, 0f, velocity.z), side);
                s = Mathf.MoveTowards(s, InputLocked ? 0f : MoveInput.x * strafeSpeed * slideStrafeControl, strafeAccel * slideStrafeControl * dt);
                float f = autoRunSpeed * SpeedScale + slideBonus;
                velocity.x = slideDir.x * f + side.x * s;
                velocity.z = slideDir.z * f + side.z * s;
            }
            else
            {
                // o slide mantém a direção, com um leve controle lateral
                if (wishDir.sqrMagnitude > 0.01f)
                    slideDir = Vector3.RotateTowards(slideDir, wishDir, 0.6f * dt, 0f).normalized;
                velocity.x = slideDir.x * (slideSpeed + slideBonus);
                velocity.z = slideDir.z * (slideSpeed + slideBonus);
            }
            velocity.y = IsGrounded ? -6f : Mathf.Max(velocity.y - gravity * GravityScale * dt, -maxFallSpeed);

            if (jumpBufferTimer > 0f && (IsGrounded || Time.time - lastGroundedTime < coyoteTime))
            {
                // slide jump: pulo longo mantendo a velocidade do slide
                if (TryStand())
                {
                    Vector3 keep = new Vector3(velocity.x, 0f, velocity.z);
                    State = MoveState.Normal;
                    lastSlideEnd = Time.time;
                    DoJump(jumpSpeed);
                    velocity.x = keep.x;
                    velocity.z = keep.z;
                }
                return;
            }

            bool wantsStop = InputLocked || (!ForceSlide && (!SlideHeldAny || (slideMaxTime > 0f && stateTimer > slideMaxTime)));
            if ((wantsStop && stateTimer > slideMinTime) || (!IsGrounded && Time.time - lastGroundedTime > coyoteTime))
            {
                if (TryStand())
                {
                    State = MoveState.Normal;
                    lastSlideEnd = Time.time;
                }
            }
        }

        void TickSlam()
        {
            // na corrida automática o slam é uma "queda rápida" que mantém o momento para a frente
            Vector3 h = autoRun ? new Vector3(velocity.x, 0f, velocity.z) : Vector3.zero;
            velocity = h + Vector3.down * (autoRun ? slamSpeed * 0.55f : slamSpeed);
            if (IsGrounded)
            {
                float height = Mathf.Max(0f, slamStartY - transform.position.y);
                State = MoveState.Normal;
                velocity = h;
                slamBounceUntil = Time.time + slamBounceWindow;
                slamBounceBonus = Mathf.Min(height * 0.6f, slamBounceMaxBonus);
                SlamShockwave(height);
                SlamLanded?.Invoke(height);
                // segurando o slide ao tocar o chão: já entra deslizando
                if (autoRun && !InputLocked && WrathInput.SlideHeld && h.sqrMagnitude > 4f) StartSlide(h.normalized);
            }
        }

        /// <summary>
        /// Corrida automática: a componente para a frente vai até autoRunSpeed (× SpeedScale) e a lateral segue A/D.
        /// No ar quase não perde velocidade para a frente (pulo e vault mantêm o momento).
        /// </summary>
        Vector3 AutoRunStep(Vector3 h, Vector3 fwd, Vector3 right, float dt, bool grounded)
        {
            float f = Vector3.Dot(h, fwd);
            float s = Vector3.Dot(h, right);
            float targetF = InputLocked ? 0f : autoRunSpeed * SpeedScale;
            float targetS = InputLocked ? 0f : MoveInput.x * strafeSpeed;
            if (grounded)
            {
                f = Mathf.MoveTowards(f, targetF, (f < targetF ? forwardAccel : forwardDecel) * dt);
                s = Mathf.MoveTowards(s, targetS, strafeAccel * dt);
            }
            else
            {
                if (f < targetF) f = Mathf.MoveTowards(f, targetF, forwardAccel * 0.35f * dt);
                s = Mathf.MoveTowards(s, targetS, airStrafeAccel * dt);
            }
            return fwd * f + right * s;
        }

        bool SlideRequested()
        {
            if (!slideNeedsPress) return SlideHeldAny;
            return Time.time - lastSlidePress < 0.15f && Time.time - lastSlideEnd > slideCooldown;
        }

        void TickLunge(float dt)
        {
            stateTimer -= dt;
            velocity = dashDir * lungeSpeed;
            if (stateTimer <= 0f)
            {
                velocity = dashDir * runSpeed;
                velocity.y = Mathf.Max(velocity.y, 2f);
                ExitToNormal();   // avisa quem começou a estocada
            }
        }

        // ---------------- Ações ----------------

        void DoJump(float speed)
        {
            jumpBufferTimer = 0f;
            velocity.y = speed;
            MarkJumped();
            Jumped?.Invoke();
        }

        void MarkJumped()
        {
            lastJumpTime = Time.time;
            groundLockUntil = Time.time + 0.12f;
            IsGrounded = false;
            slamBounceUntil = 0f;
        }

        void DoWallJump(Vector3 normal)
        {
            jumpBufferTimer = 0f;
            WallJumpsLeft--;
            Vector3 h = new Vector3(velocity.x, 0f, velocity.z);
            h = Vector3.ProjectOnPlane(h, normal) * 0.5f;   // mantém metade do momento ao longo da parede
            velocity = h + normal * wallJumpOut + Vector3.up * wallJumpUp;
            MarkJumped();
            WallJumped?.Invoke();
        }

        void StartDash(Vector3 dir)
        {
            if (State == MoveState.Slide && !TryStand()) return;
            Stamina -= 1f;
            dashDir = dir.normalized;
            stateTimer = dashDuration;
            State = MoveState.Dash;
            Dashed?.Invoke();
        }

        void StartSlide(Vector3 dir)
        {
            slideDir = dir.normalized;
            slideBonus = slideBoost;
            stateTimer = 0f;
            State = MoveState.Slide;
            SetHeight(slideHeight);
            SlideStarted?.Invoke();
        }

        void StartSlam()
        {
            slamStartY = transform.position.y;
            State = MoveState.Slam;
            SlamStarted?.Invoke();
        }

        /// <summary>Começa o slam agora, se estiver no ar no estado normal (o Aerial Slam da espada usa).</summary>
        public bool TrySlam()
        {
            if (ExternalControl || InputLocked || IsGrounded || State != MoveState.Normal) return false;
            StartSlam();
            return true;
        }

        /// <summary>Estocada da espada: dispara o jogador na direção da mira.</summary>
        public void StartLunge(Vector3 dir, float speed, float duration, Action onEnd = null)
        {
            if (State == MoveState.Slide) TryStand();
            dir.y = Mathf.Clamp(dir.y, -0.5f, 0.35f);
            dashDir = dir.normalized;
            lungeSpeed = speed;
            stateTimer = duration;
            lungeEnded = onEnd;
            State = MoveState.Lunge;
            MarkJumped();
        }

        public bool TrySpendStamina(float amount)
        {
            if (Stamina < amount) return false;
            Stamina -= amount;
            return true;
        }

        /// <summary>Impulso externo (explosões, knockback de inimigos, rocket jump).</summary>
        public void AddImpulse(Vector3 impulse)
        {
            if (State == MoveState.Slide) TryStand();
            if (State != MoveState.Normal) ExitToNormal();
            if (impulse.y > 0f)
            {
                if (velocity.y < 0f) velocity.y = 0f;
                MarkJumped();
            }
            velocity += impulse;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = true;
            velocity = Vector3.zero;
            ExitToNormal();
        }

        public void RefillStamina() => Stamina = staminaPips;

        /// <summary>Pula agora (sai do slide se houver espaço). Usado pelo vault automático do Ato 3.</summary>
        public bool TryJump(float speed)
        {
            if (State == MoveState.Slide)
            {
                if (!TryStand()) return false;
                State = MoveState.Normal;
                lastSlideEnd = Time.time;
            }
            if (State != MoveState.Normal) return false;
            DoJump(speed);
            return true;
        }

        /// <summary>Troca só a velocidade vertical, sem mudar de estado (vault, empurrões para cima).</summary>
        public void SetVerticalSpeed(float vy)
        {
            velocity.y = vy;
            if (vy > 0f) MarkJumped();
        }

        /// <summary>Troca a velocidade horizontal (aterrissar já correndo, tropeço, impulso do vault).</summary>
        public void SetHorizontalVelocity(Vector3 h)
        {
            velocity.x = h.x;
            velocity.z = h.z;
        }

        void ExitToNormal()
        {
            if (Mathf.Abs(controller.height - standHeight) > 0.01f) TryStand();
            bool wasLunge = State == MoveState.Lunge;
            State = MoveState.Normal;
            // a estocada pode acabar antes da hora (knockback de um golpe do boss, teleporte): avisa sempre,
            // senão a espada fica presa no estado de estocada
            if (wasLunge)
            {
                var ended = lungeEnded;
                lungeEnded = null;
                ended?.Invoke();
            }
        }

        bool TryStand()
        {
            if (Mathf.Abs(controller.height - standHeight) < 0.01f) return true;
            // há espaço acima da cabeça?
            Vector3 bottom = transform.position + Vector3.up * (radius + 0.05f);
            Vector3 top = transform.position + Vector3.up * (standHeight - radius);
            if (Physics.CheckCapsule(bottom, top, radius * 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            SetHeight(standHeight);
            return true;
        }

        void SetHeight(float h)
        {
            controller.height = h;
            controller.center = new Vector3(0f, h * 0.5f, 0f);
        }

        // ---------------- Detecção ----------------

        void UpdateGrounded()
        {
            if (Time.time < groundLockUntil || velocity.y > 0.5f)
            {
                IsGrounded = false;
                return;
            }
            Vector3 origin = transform.position + Vector3.up * (radius + 0.1f);
            float dist = 0.1f + controller.skinWidth + 0.12f;
            int n = Physics.SphereCastNonAlloc(origin, radius * 0.92f, Vector3.down, CastBuffer, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool grounded = false;
            for (int i = 0; i < n; i++)
            {
                var hit = CastBuffer[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue;
                if (Vector3.Angle(hit.normal, Vector3.up) <= controller.slopeLimit + 5f) { grounded = true; break; }
            }
            if (!grounded && controller.isGrounded && velocity.y <= 0f) grounded = true;
            IsGrounded = grounded;
            if (grounded) lastGroundedTime = Time.time;
        }

        bool FindWall(out Vector3 normal)
        {
            if (IsAgainstWall) { normal = lastWallNormal; return true; }
            Vector3 origin = transform.position + Vector3.up * (controller.height * 0.5f);
            float best = float.MaxValue;
            normal = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Physics.Raycast(origin, dir, out RaycastHit hit, radius + 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (Mathf.Abs(hit.normal.y) < 0.35f && hit.distance < best)
                    {
                        best = hit.distance;
                        normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                    }
                }
            }
            return best < float.MaxValue;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (Mathf.Abs(hit.normal.y) < 0.35f)
            {
                lastWallTime = Time.time;
                lastWallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            }
            if (State == MoveState.Lunge)
            {
                var d = DamageUtil.Find(hit.collider);
                if (d != null) LungeHit?.Invoke(hit.point);
            }
        }

        void OnLand()
        {
            float impact = -velocity.y;
            if (State == MoveState.Slam) return; // tratado em TickSlam
            Landed?.Invoke(impact);
            // segurando ctrl ao aterrissar = entra em slide direto (mantém o momento)
            if (State == MoveState.Normal && !InputLocked && SlideHeldAny)
            {
                Vector3 h = new Vector3(velocity.x, 0f, velocity.z);
                if (h.sqrMagnitude > 4f) StartSlide(h.normalized);
            }
        }

        void SlamShockwave(float height)
        {
            float mult = 1f + Mathf.Clamp01(height / 15f);
            int n = DamageUtil.OverlapDamageables(transform.position + Vector3.up * 0.5f, slamShockwaveRadius, DamageBuffer);
            for (int i = 0; i < n; i++)
            {
                var d = DamageBuffer[i];
                if (d is Component c && c.transform.IsChildOf(transform)) continue;
                if (d.IsDead) continue;
                Vector3 p = DamageUtil.PositionOf(d);
                Vector3 dir = (p - transform.position); dir.y = 0f;
                d.TakeDamage(new DamageInfo(slamShockwaveDamage * mult, p + Vector3.up, dir + Vector3.up, DamageType.Slam, gameObject, true, 8f, "slam"));
            }
            Gore.GoreSystem.Dust(transform.position, 1f + mult);
        }
    }
}
