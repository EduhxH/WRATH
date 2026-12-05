using System;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// Parkour da espiral (referência: Climbing-Movement-Component de Deema35), sem botão: é só correr.
    ///  • VAULT: correndo contra um muro baixo e fino (até 1,5 m), passa por cima dele e sai um pouco mais rápido.
    ///    Um degrau baixo antes de um vão (o lábio no fim do slide) vira um pulo com o embalo.
    ///  • MANTLE: andando contra uma borda de até 2,1 m (um bloco grosso, a mão do Colosso), sobe nela.
    ///  • AGARRAR A BORDA NO AR: chegando num pulo curto com os pés até 1,9 m abaixo do topo, sobe (perdoa pulos
    ///    errados na espiral: a borda segura).
    /// O movimento é um arco do MotionWarp (alvo "Vault", preso ao colisor: vale em coisas que se movem).
    /// Nunca em cima do pelo (isso é escalada) nem no ar subindo rápido (o pulo termina primeiro).
    /// Ordem -58: depois da escalada (-60), antes do MotionWarp (-57), da câmera (-50) e do PlayerMotor (0).
    /// </summary>
    [DefaultExecutionOrder(-58)]
    public class ParkourVault : MonoBehaviour
    {
        public const string WarpTarget = "Vault";

        public static ParkourVault Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();
        [Tooltip("Muro mais alto que ainda é vault (acima disso, sobe nele).")]
        public float vaultMaxHeight = 1.5f;
        [Tooltip("Borda mais alta que dá para subir do chão.")]
        public float mantleMaxHeight = 2.1f;
        [Tooltip("No ar: borda até tantos metros acima dos pés.")]
        public float airMantleMaxHeight = 1.9f;
        [Tooltip("Multiplica a velocidade na saída do vault (aceleração do parkour).")]
        public float vaultBoost = 1.1f;

        /// <summary>No meio de um vault/mantle.</summary>
        public bool Busy => warp != null && warp.Active && warp.Current == WarpTarget;
        /// <summary>Começou um movimento (true = vault por cima, false = subiu numa borda).</summary>
        public event Action<bool> Performed;

        WrathPlayer player;
        PlayerMotor motor;
        ColossusClimb climb;
        MotionWarp warp;
        float cooldownUntil;

        static readonly RaycastHit[] Hits = new RaycastHit[12];
        static readonly Collider[] Overlap = new Collider[24];
        static readonly float[] AirRayHeights = { 0.35f, 0.9f, 1.5f };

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

        public void Init(Act4Tuning t, ColossusClimb c, MotionWarp w)
        {
            if (t != null) tuning = t;
            climb = c;
            warp = w;
        }

        /// <summary>Sem vault nem mantle automático por alguns segundos (arremessado pelo Colosso: nada de cancelar o voo).</summary>
        public void Block(float seconds) => cooldownUntil = Mathf.Max(cooldownUntil, Time.time + seconds);

        bool Bind()
        {
            if (player == null) player = WrathPlayer.Instance;
            if (player == null) return false;
            if (motor == null) motor = player.Motor;
            if (climb == null) climb = ColossusClimb.Instance;
            if (warp == null) warp = MotionWarp.Instance;
            return motor != null && warp != null;
        }

        void Update()
        {
            if (!Bind() || !tuning.autoVault || TimeController.Paused || Time.deltaTime <= 0f) return;
            if (motor.ExternalControl || motor.InputLocked || !WrathInput.GameplayEnabled || motor.IsSliding) return;
            if (climb != null && (climb.IsGripping || climb.IsMantling || climb.Suspended)) return;
            if (player.Health != null && player.Health.IsDead) return;
            if (Time.time < cooldownUntil) return;

            Vector2 mv = WrathInput.Move;
            if (mv.y < 0.35f) return;   // só indo para a frente
            Vector3 fwd = player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 dir = (fwd * mv.y + right * mv.x).normalized;
            Vector3 h = motor.Velocity;
            h.y = 0f;
            float speed = h.magnitude;

            if (motor.IsGrounded) TryFromGround(dir, speed);
            else TryFromAir(dir, speed);
        }

        // =====================================================================
        // Do chão: vault (muro fino e baixo) ou mantle (bloco)
        // =====================================================================

        void TryFromGround(Vector3 dir, float speed)
        {
            Vector3 feet = player.transform.position;
            float reach = motor.radius + 0.45f + speed * 0.05f;
            if (!Physics.Raycast(feet + Vector3.up * 0.6f, dir, out RaycastHit wall, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (!IsFace(wall, dir, out Vector3 into)) return;
            if (!FindTop(wall.point, into, feet.y, mantleMaxHeight, out RaycastHit top)) return;
            float height = top.point.y - feet.y;
            if (height < 0.5f) return;   // degrau: o CharacterController sobe sozinho

            // fino o bastante para passar por cima? (o chão do outro lado é mais baixo que o topo)
            if (height <= vaultMaxHeight && speed > 3.5f && FarSide(wall.point, into, top.point.y, out float depth))
            {
                Vector3 landProbe = wall.point + into * (depth + 1.3f + speed * 0.04f);
                landProbe.y = top.point.y + 0.6f;
                bool ground = Physics.Raycast(landProbe, Vector3.down, out RaycastHit land, height + 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                              && land.normal.y > 0.7f && !IsPlayer(land.collider) && land.point.y > top.point.y - 3f;
                float exitSpeed = Mathf.Max(speed, motor.runSpeed) * vaultBoost;
                if (ground && !BodyBlocked(land.point + Vector3.up * 0.05f))
                {
                    Vector3 to = land.point + Vector3.up * 0.05f;
                    float apex = Mathf.Max(0.3f, top.point.y + 0.25f - (feet.y + to.y) * 0.5f);
                    Begin(to, land.collider, 0.3f, apex, MotionWarp.Shape.Arc, dir * exitSpeed, true);
                    return;
                }
                if (!ground && height <= 0.8f)
                {
                    // lábio antes de um vão: sobe e sai em pulo com o embalo
                    Vector3 to = top.point + into * (depth + 0.3f) + Vector3.up * 0.35f;
                    Begin(to, null, 0.16f, 0.2f, MotionWarp.Shape.Arc, dir * exitSpeed + Vector3.up * 6.5f, true);
                    return;
                }
            }

            // bloco grosso / borda alta: sobe e fica em cima
            Vector3 onTop = top.point + into * 0.45f + Vector3.up * 0.05f;
            if (BodyBlocked(onTop)) return;
            float time = Mathf.Lerp(0.26f, 0.42f, Mathf.InverseLerp(0.5f, mantleMaxHeight, height));
            Begin(onTop, top.collider, time, 0.15f, MotionWarp.Shape.Mantle, dir * Mathf.Min(speed, 6f), false);
        }

        // =====================================================================
        // No ar: a borda segura
        // =====================================================================

        void TryFromAir(Vector3 dir, float speed)
        {
            if (motor.Velocity.y > 6f) return;   // ainda subindo forte: deixa o pulo terminar
            Vector3 feet = player.transform.position;
            float reach = motor.radius + 0.55f + Mathf.Min(speed, 16f) * 0.03f;
            foreach (float hgt in AirRayHeights)
            {
                if (!Physics.Raycast(feet + Vector3.up * hgt, dir, out RaycastHit wall, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!IsFace(wall, dir, out Vector3 into)) return;
                if (!FindTop(wall.point, into, feet.y - 0.2f, airMantleMaxHeight + 0.2f, out RaycastHit top)) return;
                float height = top.point.y - feet.y;
                if (height < -0.15f || height > airMantleMaxHeight) return;
                Vector3 onTop = top.point + into * 0.45f + Vector3.up * 0.05f;
                if (BodyBlocked(onTop)) return;
                float time = Mathf.Lerp(0.22f, 0.38f, Mathf.InverseLerp(0f, airMantleMaxHeight, height));
                Begin(onTop, top.collider, time, 0.12f, MotionWarp.Shape.Mantle, dir * Mathf.Clamp(speed, 3f, 8f), false);
                return;
            }
        }

        // =====================================================================
        // Sondas
        // =====================================================================

        /// <summary>Face quase vertical, de frente, que não é pelo nem o jogador. into = para dentro dela (plano).</summary>
        bool IsFace(RaycastHit wall, Vector3 dir, out Vector3 into)
        {
            into = -wall.normal;
            into.y = 0f;
            if (Mathf.Abs(wall.normal.y) > 0.35f || IsPlayer(wall.collider)) return false;
            if (ClimbableSurface.IsClimbable(wall.collider)) return false;   // pelo: é de escalar (Shift)
            if (!Allowed(wall.collider)) return false;
            if (into.sqrMagnitude < 1e-4f) return false;
            into.Normalize();
            return Vector3.Dot(into, dir) > 0.45f;
        }

        /// <summary>O topo plano logo atrás da face, até maxAbove acima de 'baseY'.</summary>
        bool FindTop(Vector3 facePoint, Vector3 into, float baseY, float maxAbove, out RaycastHit top)
        {
            Vector3 probe = facePoint + into * 0.3f;
            probe.y = baseY + maxAbove + 0.5f;
            if (!Physics.Raycast(probe, Vector3.down, out top, maxAbove + 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (top.normal.y < 0.7f || IsPlayer(top.collider) || !Allowed(top.collider)) return false;
            // espaço livre acima do topo (a cabeça passa)
            return !Physics.Raycast(top.point + Vector3.up * 0.05f, Vector3.up, motor.standHeight * 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>O muro acaba logo (fino)? depth = onde acaba, a partir da face.</summary>
        bool FarSide(Vector3 facePoint, Vector3 into, float topY, out float depth)
        {
            for (depth = 0.45f; depth <= 1.25f; depth += 0.4f)
            {
                Vector3 p = facePoint + into * depth;
                p.y = topY + 0.4f;
                if (!Physics.Raycast(p, Vector3.down, out RaycastHit h, 0.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
                if (h.point.y < topY - 0.35f) return true;
            }
            return false;
        }

        /// <summary>Só o chão do mundo e partes do Colosso que não são pelo (a mão).</summary>
        static bool Allowed(Collider c)
        {
            var world = ManifoldProceduralWorld.Instance;
            if (world != null && world.IsWorldCollider(c)) return true;
            var ms = c.GetComponentInParent<MovingSurface>();
            return ms != null && ms.colossus;
        }

        bool IsPlayer(Collider c) => c != null && c.transform.IsChildOf(player.transform);

        bool BodyBlocked(Vector3 feet)
        {
            float r = motor.radius * 0.9f;
            Vector3 a = feet + Vector3.up * (r + 0.08f);
            Vector3 b = feet + Vector3.up * (motor.standHeight - r - 0.05f);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, Overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Overlap[i] != null && !IsPlayer(Overlap[i])) return true;
            return false;
        }

        void Begin(Vector3 feetTarget, Collider onto, float seconds, float apex, MotionWarp.Shape shape, Vector3 exit, bool vault)
        {
            if (onto != null) warp.AddOrUpdateWarpTargetFromComponent(WarpTarget, onto.transform, onto.transform.InverseTransformPoint(feetTarget));
            else warp.AddOrUpdateWarpTargetFromLocation(WarpTarget, feetTarget);
            if (!warp.Play(WarpTarget, seconds, apex, shape, false, exit)) return;
            cooldownUntil = Time.time + seconds + 0.2f;
            var cam = player.Camera;
            if (cam != null)
            {
                cam.Dip(vault ? 1.4f : 0.9f);
                if (vault) cam.Kick(3f);
            }
            AbyssAudio.At(vault ? AbyssSfx.Gust : AbyssSfx.Grab, feetTarget, vault ? 0.5f : 0.6f, vault ? 1.4f : 0.85f, 20f);
            Performed?.Invoke(vault);
        }
    }
}
