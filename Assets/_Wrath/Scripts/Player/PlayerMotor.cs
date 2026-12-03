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

        // ---------------- Eventos (câmera/HUD/áudio) ----------------
        public event Action Jumped;
        public event Action Dashed;
        public event Action WallJumped;
        public event Action SlideStarted;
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

            MoveInput = InputLocked ? Vector2.zero : WrathInput.Move;
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = transform.right; right.y = 0f; right.Normalize();
            Vector3 wishDir = fwd * MoveInput.y + right * MoveInput.x;
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            UpdateGrounded();
            if (IsGrounded && !wasGrounded) OnLand();
            wasGrounded = IsGrounded;

            if (!InputLocked && WrathInput.JumpPressed) jumpBufferTimer = jumpBufferTime;
            else jumpBufferTimer -= dt;

            if (State != MoveState.Dash && State != MoveState.Lunge)
                Stamina = Mathf.Min(staminaPips, Stamina + staminaRegenPerSecond * dt);

            // Dash pode cancelar quase tudo
            if (!InputLocked && WrathInput.DashPressed && Stamina >= 1f && State != MoveState.Lunge)
                StartDash(wishDir.sqrMagnitude > 0.01f ? wishDir : fwd);

            switch (State)
            {
                case MoveState.Normal: TickNormal(dt, wishDir, fwd); break;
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

        void TickNormal(float dt, Vector3 wishDir, Vector3 fwd)
        {
            Vector3 h = new Vector3(velocity.x, 0f, velocity.z);

            if (IsGrounded)
            {
                WallJumpsLeft = maxWallJumps;
                Vector3 target = wishDir * runSpeed;
                float accel = h.magnitude > runSpeed + 0.5f ? overspeedDecel : groundAccel;
                h = Vector3.MoveTowards(h, target, accel * dt);
                velocity = new Vector3(h.x, -4f, h.z);

                if (jumpBufferTimer > 0f)
                {
                    // pulo turbinado logo depois de um slam
                    float bonus = Time.time < slamBounceUntil ? slamBounceBonus : 0f;
                    DoJump(jumpSpeed + bonus);
                    return;
                }

                if (!InputLocked && WrathInput.SlideHeld && Time.time > groundLockUntil)
                {
                    StartSlide(wishDir.sqrMagnitude > 0.01f ? wishDir : (h.sqrMagnitude > 1f ? h.normalized : fwd));
                    return;
                }
            }
            else
            {
                // controle no ar estilo Quake: acelera na direção desejada sem cortar o momento
                if (wishDir.sqrMagnitude > 0.01f)
                {
                    float proj = Vector3.Dot(h, wishDir);
                    float add = Mathf.Clamp(airMaxSpeed - proj, 0f, airAccel * dt);
                    h += wishDir * add;
                }
                velocity.x = h.x;
                velocity.z = h.z;
                velocity.y = Mathf.Max(velocity.y - gravity * dt, -maxFallSpeed);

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
                    if (WallJumpsLeft > 0 && FindWall(out Vector3 n))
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
            // o slide mantém a direção, com um leve controle lateral
            if (wishDir.sqrMagnitude > 0.01f)
                slideDir = Vector3.RotateTowards(slideDir, wishDir, 0.6f * dt, 0f).normalized;

            velocity.x = slideDir.x * slideSpeed;
            velocity.z = slideDir.z * slideSpeed;
            velocity.y = IsGrounded ? -6f : Mathf.Max(velocity.y - gravity * dt, -maxFallSpeed);

            if (jumpBufferTimer > 0f && (IsGrounded || Time.time - lastGroundedTime < coyoteTime))
            {
                // slide jump: pulo longo mantendo a velocidade do slide
                if (TryStand())
                {
                    State = MoveState.Normal;
                    DoJump(jumpSpeed);
                    velocity.x = slideDir.x * slideSpeed;
                    velocity.z = slideDir.z * slideSpeed;
                }
                return;
            }

            bool wantsStop = InputLocked || !WrathInput.SlideHeld;
            if ((wantsStop && stateTimer > slideMinTime) || (!IsGrounded && Time.time - lastGroundedTime > coyoteTime))
            {
                if (TryStand()) State = MoveState.Normal;
            }
        }

        void TickSlam()
        {
            velocity = new Vector3(0f, -slamSpeed, 0f);
            if (IsGrounded)
            {
                float height = Mathf.Max(0f, slamStartY - transform.position.y);
                State = MoveState.Normal;
                velocity = Vector3.zero;
                slamBounceUntil = Time.time + slamBounceWindow;
                slamBounceBonus = Mathf.Min(height * 0.6f, slamBounceMaxBonus);
                SlamShockwave(height);
                SlamLanded?.Invoke(height);
            }
        }

        void TickLunge(float dt)
        {
            stateTimer -= dt;
            velocity = dashDir * lungeSpeed;
            if (stateTimer <= 0f)
            {
                ExitToNormal();
                velocity = dashDir * runSpeed;
                velocity.y = Mathf.Max(velocity.y, 2f);
                lungeEnded?.Invoke();
                lungeEnded = null;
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
            stateTimer = 0f;
            State = MoveState.Slide;
            SetHeight(slideHeight);
            SlideStarted?.Invoke();
        }

        void StartSlam()
        {
            slamStartY = transform.position.y;
            State = MoveState.Slam;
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

        void ExitToNormal()
        {
            if (Mathf.Abs(controller.height - standHeight) > 0.01f) TryStand();
            State = MoveState.Normal;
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
            if (State == MoveState.Normal && !InputLocked && WrathInput.SlideHeld)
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
