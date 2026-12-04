using UnityEngine;
using Wrath.Core;

namespace Wrath.Player
{
    /// <summary>
    /// Sons do próprio jogador: passos, pulo, wall jump, dash, slide (loop), aterrissagem, slam, dano, cura e morte.
    /// Ouve os eventos do PlayerMotor e do GameEvents; o parry e as armas tocam os próprios sons.
    /// O WrathPlayer adiciona este componente sozinho.
    /// </summary>
    public class PlayerAudio : MonoBehaviour
    {
        [Tooltip("Passos por segundo na velocidade máxima (o mesmo ritmo do balanço da arma).")]
        public float stepsPerSecond = 3.5f;
        [Tooltip("Velocidade de queda (m/s) a partir da qual a aterrissagem soa pesada.")]
        public float heavyLandingSpeed = 10f;

        PlayerMotor motor;
        PlayerHealth health;
        float stepPhase;
        SfxHandle slide;
        float healPending, lastHealSound = -10f, lastHealTime = -10f;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            health = GetComponent<PlayerHealth>();
        }

        void OnEnable()
        {
            if (motor != null)
            {
                motor.Jumped += OnJumped;
                motor.WallJumped += OnWallJumped;
                motor.Dashed += OnDashed;
                motor.SlideStarted += OnSlideStarted;
                motor.Landed += OnLanded;
                motor.SlamLanded += OnSlamLanded;
            }
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.PlayerHealed += OnHealed;
            GameEvents.PlayerDied += OnDied;
        }

        void OnDisable()
        {
            if (motor != null)
            {
                motor.Jumped -= OnJumped;
                motor.WallJumped -= OnWallJumped;
                motor.Dashed -= OnDashed;
                motor.SlideStarted -= OnSlideStarted;
                motor.Landed -= OnLanded;
                motor.SlamLanded -= OnSlamLanded;
            }
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.PlayerHealed -= OnHealed;
            GameEvents.PlayerDied -= OnDied;
            Sfx.Stop(slide, 0f);
            slide = default;
        }

        void Update()
        {
            if (motor == null || health == null || health.IsDead) return;

            // passos no ritmo do balanço da arma
            float speed = motor.HorizontalSpeed;
            if (motor.IsGrounded && motor.State == MoveState.Normal && speed > 1.5f)
            {
                float k = Mathf.Clamp01(speed / motor.runSpeed);
                stepPhase += Time.deltaTime * stepsPerSecond * k;
                if (stepPhase >= 1f)
                {
                    stepPhase -= 1f;
                    Footstep(Mathf.Lerp(0.6f, 1f, k));
                }
            }
            else stepPhase = 0.6f;   // ao voltar a correr, o primeiro passo vem logo

            if (slide.IsValid && !motor.IsSliding)
            {
                Sfx.Stop(slide, 0.12f);
                slide = default;
            }
        }

        static void Footstep(float volume) =>
            Sfx.Play2D("player/footstep", volume, pitchJitter: 0.08f, maxInstances: 2, priority: 150);

        void OnJumped() => Sfx.Play2D("player/jump", pitchJitter: 0.06f, priority: 90);
        void OnWallJumped() => Sfx.Play2D("player/wall_jump", priority: 80);
        void OnDashed() => Sfx.Play2D("player/dash", pitchJitter: 0.05f, priority: 60);

        void OnSlideStarted()
        {
            if (!Sfx.IsPlaying(slide))
                slide = Sfx.Play2D("player/slide_loop", loop: true, pitchJitter: 0f, maxInstances: 1, priority: 70);
        }

        void OnLanded(float impact)
        {
            stepPhase = 0f;
            if (impact >= heavyLandingSpeed)
                Sfx.Play2D("player/land", Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(heavyLandingSpeed, 45f, impact)), priority: 80);
            else if (impact > 4f) Footstep(0.9f);
        }

        void OnSlamLanded(float height) =>
            Sfx.Play2D("player/slam_impact", Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(height / 15f)), priority: 20);

        void OnDamaged(float amount) =>
            Sfx.Play2D("player/hurt", Mathf.Clamp(0.6f + amount / 50f, 0.6f, 1f), maxInstances: 1, priority: 10, minInterval: 0.12f);

        /// <summary>O sangue cura em gotas pequenas: um som só quando junta bastante cura (e não mais que 1 a cada 1,5 s).</summary>
        void OnHealed(float amount)
        {
            if (Time.time - lastHealTime > 1.2f) healPending = 0f;
            healPending += amount;
            lastHealTime = Time.time;
            if (healPending < 15f || Time.time - lastHealSound < 1.5f) return;
            Sfx.Play2D("player/heal", Mathf.Clamp(healPending / 40f, 0.5f, 1f), maxInstances: 1, priority: 70);
            healPending = 0f;
            lastHealSound = Time.time;
        }

        void OnDied()
        {
            Sfx.Stop(slide, 0.05f);
            slide = default;
            Sfx.Play2D("player/death", pitchJitter: 0f, priority: 0);
        }
    }
}
