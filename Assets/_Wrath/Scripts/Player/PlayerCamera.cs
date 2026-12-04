using UnityEngine;
using UnityEngine.Rendering.Universal;
using Wrath.Core;

namespace Wrath.Player
{
    /// <summary>
    /// Câmera em primeira pessoa: mouse look, FOV dinâmico, inclinação (strafe/slide/parede),
    /// "afundada" ao aterrissar, recoil e screen shake por trauma.
    /// Cria a própria hierarquia: Player > CameraRoot > Shake > Camera > Viewmodel.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerCamera : MonoBehaviour
    {
        [Header("Visão")]
        public float horizontalFov = 105f;
        public float eyeHeightStand = 1.65f;
        public float eyeHeightSlide = 0.65f;

        [Header("Inclinação")]
        public float strafeTilt = 1.5f;
        public float slideTilt = 5f;
        public float wallTilt = 7f;

        [Header("FOV dinâmico")]
        public float dashFovKick = 10f;
        public float speedFovScale = 0.35f;
        public float maxSpeedFov = 14f;

        [Header("Balanço ao andar")]
        public float headBobAmount = 0.03f;
        public float headBobFrequency = 1.7f;

        [Header("Tremor")]
        public float maxShakeAngle = 4f;
        public float maxShakeOffset = 0.12f;
        public float traumaDecay = 1.6f;

        public Camera Cam { get; private set; }
        public Transform CameraRoot { get; private set; }
        public Transform ShakeRoot { get; private set; }
        public Transform ViewmodelRoot { get; private set; }
        public float Pitch => pitch;
        public float Yaw => yaw;
        public Vector3 AimOrigin => Cam.transform.position;
        public Vector3 AimDirection => Cam.transform.forward;

        // ---- Extras somados por outros sistemas (Ato 3: ChaseRunner / Act3Director). Padrão = sem efeito. ----
        /// <summary>Graus somados ao FOV horizontal.</summary>
        public float ExtraFov { get; set; }
        /// <summary>Graus somados à inclinação lateral (roll).</summary>
        public float ExtraRoll { get; set; }
        /// <summary>Graus somados ao pitch só na imagem (a mira do mouse não muda).</summary>
        public float ExtraPitch { get; set; }
        /// <summary>Yaw só da câmera, em graus (olhar para trás sem virar o corpo).</summary>
        public float ExtraYaw { get; set; }
        /// <summary>Deslocamento local da cabeça (balanço de passada).</summary>
        public Vector3 ExtraOffset { get; set; }
        /// <summary>Multiplica o balanço padrão ao andar (0 = desliga).</summary>
        public float HeadBobScale { get; set; } = 1f;

        bool yawLimited;
        float yawCenter, yawHalfRange;

        PlayerMotor motor;
        float yaw, pitch, roll;
        float eyeHeight;
        float fovKick;
        float trauma;
        float dip, dipVel;
        float recoil;
        float bobPhase;
        bool dead;
        float noiseSeed;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            BuildRig();
            yaw = transform.eulerAngles.y;
            eyeHeight = eyeHeightStand;
            noiseSeed = Random.value * 100f;
        }

        void OnEnable()
        {
            motor.Dashed += OnDashed;
            motor.Landed += OnLanded;
            motor.SlamLanded += OnSlamLanded;
            motor.WallJumped += OnWallJumped;
        }

        void OnDisable()
        {
            motor.Dashed -= OnDashed;
            motor.Landed -= OnLanded;
            motor.SlamLanded -= OnSlamLanded;
            motor.WallJumped -= OnWallJumped;
        }

        void BuildRig()
        {
            CameraRoot = transform.Find("CameraRoot");
            if (CameraRoot == null)
            {
                CameraRoot = new GameObject("CameraRoot").transform;
                CameraRoot.SetParent(transform, false);
            }
            ShakeRoot = CameraRoot.Find("Shake");
            if (ShakeRoot == null)
            {
                ShakeRoot = new GameObject("Shake").transform;
                ShakeRoot.SetParent(CameraRoot, false);
            }
            Cam = ShakeRoot.GetComponentInChildren<Camera>();
            if (Cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.transform.SetParent(ShakeRoot, false);
                Cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            Cam.nearClipPlane = 0.01f;   // o viewmodel fica encolhido perto do olho (PlayerWeapons.viewmodelScale)
            Cam.farClipPlane = 600f;
            var data = Cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;

            ViewmodelRoot = Cam.transform.Find("Viewmodel");
            if (ViewmodelRoot == null)
            {
                ViewmodelRoot = new GameObject("Viewmodel").transform;
                ViewmodelRoot.SetParent(Cam.transform, false);
            }
        }

        void Update()
        {
            // Rotação antes do PlayerMotor (ordem de execução -50) para o movimento usar o yaw atual
            if (!dead && !TimeController.Paused)
            {
                Vector2 look = WrathInput.LookDelta;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
                if (yawLimited) yaw = yawCenter + Mathf.Clamp(Mathf.DeltaAngle(yawCenter, yaw), -yawHalfRange, yawHalfRange);
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;

            // altura dos olhos (slide abaixa)
            float targetEye = dead ? 0.35f : (motor.IsSliding ? eyeHeightSlide : eyeHeightStand);
            eyeHeight = Mathf.Lerp(eyeHeight, targetEye, 1f - Mathf.Exp(-14f * dt));

            // mola da "afundada" ao aterrissar
            float k = 180f, damping = 18f;
            dipVel += (-k * dip - damping * dipVel) * dt;
            dip += dipVel * dt;

            // balanço ao andar
            float bob = 0f;
            float hSpeed = motor.HorizontalSpeed;
            if (motor.IsGrounded && motor.State == MoveState.Normal && hSpeed > 1f)
            {
                bobPhase += dt * headBobFrequency * Mathf.PI * 2f * Mathf.Clamp(hSpeed / motor.runSpeed, 0.3f, 1.3f);
                bob = Mathf.Sin(bobPhase) * headBobAmount;
            }

            // inclinação (roll)
            float targetRoll = -motor.MoveInput.x * strafeTilt;
            if (motor.IsSliding) targetRoll += slideTilt;
            if (!motor.IsGrounded && motor.IsAgainstWall)
            {
                float side = Vector3.Dot(motor.WallNormal, transform.right);
                targetRoll += side * wallTilt;
            }
            if (dead) targetRoll = 30f;
            roll = Mathf.Lerp(roll, targetRoll, 1f - Mathf.Exp(-10f * dt));

            // recoil volta sozinho
            recoil = Mathf.Lerp(recoil, 0f, 1f - Mathf.Exp(-12f * udt));

            CameraRoot.localPosition = new Vector3(0f, eyeHeight + dip + bob * HeadBobScale, 0f) + ExtraOffset;
            CameraRoot.localRotation = Quaternion.Euler(pitch - recoil + ExtraPitch, ExtraYaw, roll + ExtraRoll);

            // tremor (usa tempo real para tremer até durante o hitstop)
            trauma = Mathf.Max(0f, trauma - traumaDecay * udt);
            float shake = trauma * trauma;
            float t = Time.unscaledTime * 22f;
            ShakeRoot.localRotation = Quaternion.Euler(
                maxShakeAngle * shake * (Mathf.PerlinNoise(noiseSeed, t) * 2f - 1f),
                maxShakeAngle * shake * (Mathf.PerlinNoise(noiseSeed + 1f, t) * 2f - 1f),
                maxShakeAngle * shake * (Mathf.PerlinNoise(noiseSeed + 2f, t) * 2f - 1f));
            ShakeRoot.localPosition = new Vector3(
                maxShakeOffset * shake * (Mathf.PerlinNoise(noiseSeed + 3f, t) * 2f - 1f),
                maxShakeOffset * shake * (Mathf.PerlinNoise(noiseSeed + 4f, t) * 2f - 1f), 0f);

            // FOV
            fovKick = Mathf.Lerp(fovKick, 0f, 1f - Mathf.Exp(-6f * udt));
            float speedFov = Mathf.Clamp((hSpeed - motor.runSpeed) * speedFovScale, 0f, maxSpeedFov);
            float hfov = horizontalFov + speedFov + fovKick + ExtraFov;
            float aspect = Cam.aspect > 0.01f ? Cam.aspect : 16f / 9f;
            Cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Mathf.Clamp(hfov, 60f, 150f), aspect);
        }

        // ---------------- API ----------------

        /// <summary>Multiplicador global do tremor de tela (Configurações > Jogo).</summary>
        public static float ShakeScale = 1f;

        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount * ShakeScale);
        public void AddRecoil(float degrees) => recoil += degrees;
        public void Kick(float fov) => fovKick += fov;
        public void Dip(float amount) => dipVel -= amount;
        public void SetDead(bool value) => dead = value;

        public void SetLook(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = newPitch;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Limita o yaw do mouse a ±halfRange graus em volta de center (corredor do Ato 3).</summary>
        public void LimitYaw(float center, float halfRange)
        {
            yawLimited = true;
            yawCenter = center;
            yawHalfRange = Mathf.Max(0f, halfRange);
        }

        public void ClearYawLimit() => yawLimited = false;

        void OnDashed() => fovKick += dashFovKick;
        void OnWallJumped() => AddTrauma(0.08f);

        void OnLanded(float impact)
        {
            if (impact > 8f) Dip(Mathf.Clamp(impact * 0.12f, 0f, 6f));
        }

        void OnSlamLanded(float height)
        {
            Dip(6f + Mathf.Min(height * 0.2f, 6f));
            AddTrauma(0.35f + Mathf.Min(height / 30f, 0.4f));
        }
    }
}
