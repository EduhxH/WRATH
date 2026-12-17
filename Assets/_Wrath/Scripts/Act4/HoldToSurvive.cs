using System;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// Fase 2: o corredor suspenso no meio da espiral.
    /// O jogador entra no terço do meio → os portões descem → aviso de desenho animado "HOLD SHIFT" → a mão esquerda do
    /// Colosso agarra o encaixe do teto, levanta o corredor, chacoalha, VIRA 180° (câmera e mundo de ponta-cabeça),
    /// chacoalha de novo, completa a volta e devolve o corredor. Segurando Shift o jogador fica preso ao piso (no espaço do
    /// corredor). Soltar depois que ele levanta (com corridorGripGrace de tolerância) = os colisores somem, o jogador é
    /// jogado para fora e cai no abismo (AbyssKillZone → checkpoint C2, e ResetEvent devolve tudo).
    /// O ColossusBossController lê WantsHand a cada quadro e põe a mão esquerda no encaixe.
    /// Ordem -74: move o pivô do corredor antes do Colosso (-70) resolver o braço e antes da escalada (-60).
    /// </summary>
    [DefaultExecutionOrder(-74)]
    public class HoldToSurvive : MonoBehaviour
    {
        public enum Phase { Idle, Warning, Lift, Shake, Flip, InvertedShake, FlipBack, Lower, Release, Done, Failed }

        public static HoldToSurvive Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();
        [Tooltip("O evento só começa quando o Colosso já despertou (o diretor liga).")]
        public bool armed = true;

        public Phase Current { get; private set; } = Phase.Idle;
        /// <summary>O corredor foi vencido (não dispara de novo).</summary>
        public bool Completed { get; private set; }
        /// <summary>O jogador está preso ao piso do corredor.</summary>
        public bool Attached { get; private set; }
        /// <summary>Shift seguro agora (o HUD mostra o aviso enquanto não estiver).</summary>
        public bool Holding { get; private set; }
        /// <summary>Precisa segurar agora (o corredor está no ar).</summary>
        public bool MustHold => Attached && Current >= Phase.Lift && Current <= Phase.Lower;
        /// <summary>0..1 do aviso (a mão chegando).</summary>
        public float Warning01 => Current == Phase.Warning ? Mathf.Clamp01(phaseT / Mathf.Max(0.05f, tuning.corridorWarning)) : 0f;
        /// <summary>0..1: quanto da tolerância de soltar já passou (o HUD treme o aviso).</summary>
        public float Slip01 => MustHold ? Mathf.Clamp01(slipT / Mathf.Max(0.05f, tuning.corridorGripGrace)) : 0f;
        /// <summary>Ângulo atual da virada (graus, 0..360).</summary>
        public float FlipAngle { get; private set; }
        public bool Running => Current != Phase.Idle && Current != Phase.Done;

        public event Action Started, Lifted, Inverted, Survived, Failed;

        ManifoldProceduralWorld world;
        ManifoldProceduralWorld.CorridorRig rig;
        ColossusClimb climb;
        WrathPlayer player;
        float phaseT, slipT, handW, rollSign = 1f, failT, rollNow;
        Vector3 localFeet;
        bool yawLimited, ownsRoll;
        float noiseSeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            noiseSeed = UnityEngine.Random.value * 50f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Init(Act4Tuning t, ManifoldProceduralWorld w, ColossusClimb c)
        {
            if (t != null) tuning = t;
            world = w;
            climb = c;
            rig = w != null ? w.Corridor : null;
        }

        /// <summary>
        /// A mão esquerda do Colosso deve estar no encaixe? palm = centro da palma (mundo), rot = rotação da mão (dedos para
        /// fora da espiral, dorso para cima do corredor), weight 0..1 (a mão chegando / indo embora).
        /// </summary>
        public bool WantsHand(out Vector3 palm, out Quaternion rot, out float weight)
        {
            palm = Vector3.zero;
            rot = Quaternion.identity;
            weight = handW;
            if (rig == null || handW <= 0.001f) return false;
            Transform p = rig.pivot;
            palm = p.position;
            rot = Quaternion.LookRotation(-p.right, p.up);
            return true;
        }

        // =====================================================================
        // Quadro
        // =====================================================================

        void Update()
        {
            if (rig == null || rig.pivot == null) return;
            if (player == null) player = WrathPlayer.Instance;
            if (player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            switch (Current)
            {
                case Phase.Idle:
                    handW = Mathf.MoveTowards(handW, 0f, dt / 0.6f);
                    if (armed && !Completed && ShouldTrigger()) Begin();
                    break;
                case Phase.Done:
                    handW = Mathf.MoveTowards(handW, 0f, dt / 0.6f);
                    break;
                case Phase.Failed:
                    TickFailed(dt);
                    break;
                default:
                    TickEvent(dt);
                    break;
            }
            UpdateCamera(dt);
        }

        bool ShouldTrigger()
        {
            var motor = player.Motor;
            if (motor == null || !motor.IsGrounded || motor.ExternalControl) return false;
            if (player.Health != null && player.Health.IsDead) return false;
            Vector3 feet = player.transform.position;
            if (!rig.Inside(feet + Vector3.up * 0.5f, -0.2f)) return false;
            Vector3 l = rig.body.InverseTransformPoint(feet);
            return Mathf.Abs(l.z) < rig.halfLength / 3f;
        }

        void Begin()
        {
            Current = Phase.Warning;
            phaseT = 0f;
            slipT = 0f;
            FlipAngle = 0f;
            world.SetGates(true, false, 0.18f);
            if (climb != null) climb.Suspended = true;   // Shift aqui não desliza nem agarra: é para segurar
            AbyssAudio.Play2D(AbyssSfx.Groan, 0.9f, 0.7f);
            AbyssAudio.At(AbyssSfx.Clack, rig.gateIn.position, 1f, 0.7f, 60f);
            AbyssAudio.At(AbyssSfx.Clack, rig.gateOut.position, 1f, 0.75f, 60f);
            if (player.Camera != null) player.Camera.AddTrauma(0.25f);
            Started?.Invoke();
        }

        void TickEvent(float dt)
        {
            phaseT += dt;
            Holding = (WrathInput.GrabHeld && WrathInput.GameplayEnabled) || Act4Director.JustResumed;
            Transform pivot = rig.pivot;
            float lift = tuning.corridorLiftHeight;
            Vector3 up = Vector3.up;

            switch (Current)
            {
                case Phase.Warning:
                    handW = AbyssKit.EaseInOut(Warning01);
                    if (phaseT >= tuning.corridorWarning)
                    {
                        if (!rig.Inside(player.transform.position + Vector3.up * 0.5f, 0.3f)) { Abort(); return; }
                        Attach();
                        Next(Phase.Lift);
                        AbyssAudio.At(AbyssSfx.Impact, pivot.position, 1f, 0.6f, 120f);
                        if (player.Camera != null) player.Camera.AddTrauma(0.4f);
                        Lifted?.Invoke();
                    }
                    break;
                case Phase.Lift:
                {
                    handW = 1f;
                    float k = AbyssKit.EaseInOut(Mathf.Clamp01(phaseT / tuning.corridorLift));
                    pivot.SetPositionAndRotation(rig.restPosition + up * (lift * k), rig.restRotation);
                    rollNow = 0f;
                    if (phaseT >= tuning.corridorLift) Next(Phase.Shake);
                    break;
                }
                case Phase.Shake:
                    Shake(rig.restPosition + up * lift, 0f, 1f);
                    if (phaseT >= tuning.corridorShake) Next(Phase.Flip);
                    break;
                case Phase.Flip:
                {
                    float k = AbyssKit.EaseInOut(Mathf.Clamp01(phaseT / tuning.corridorFlip));
                    FlipAngle = rollNow = 180f * k;
                    pivot.SetPositionAndRotation(rig.restPosition + up * lift, rig.restRotation * Quaternion.Euler(0f, 0f, FlipAngle));
                    if (phaseT >= tuning.corridorFlip)
                    {
                        Next(Phase.InvertedShake);
                        AbyssAudio.Play2D(AbyssSfx.Roar, 0.8f, 0.8f);
                        Inverted?.Invoke();
                    }
                    break;
                }
                case Phase.InvertedShake:
                    Shake(rig.restPosition + up * lift, 180f, 1.15f);
                    if (phaseT >= tuning.corridorInvertedShake) Next(Phase.FlipBack);
                    break;
                case Phase.FlipBack:
                {
                    float k = AbyssKit.EaseInOut(Mathf.Clamp01(phaseT / tuning.corridorFlipBack));
                    FlipAngle = rollNow = 180f + 180f * k;
                    pivot.SetPositionAndRotation(rig.restPosition + up * lift, rig.restRotation * Quaternion.Euler(0f, 0f, FlipAngle));
                    if (phaseT >= tuning.corridorFlipBack)
                    {
                        FlipAngle = 0f;
                        Next(Phase.Lower);
                    }
                    break;
                }
                case Phase.Lower:
                {
                    float k = AbyssKit.EaseInOut(Mathf.Clamp01(phaseT / tuning.corridorLower));
                    pivot.SetPositionAndRotation(rig.restPosition + up * (lift * (1f - k)), rig.restRotation);
                    rollNow = 0f;
                    if (phaseT >= tuning.corridorLower)
                    {
                        rig.ResetPose();
                        AbyssAudio.At(AbyssSfx.Impact, pivot.position, 0.9f, 0.75f, 120f);
                        if (player.Camera != null) player.Camera.AddTrauma(0.35f);
                        Next(Phase.Release);
                    }
                    break;
                }
                case Phase.Release:
                    // a mão solta; o jogador fica livre já no primeiro quadro (de pé no piso)
                    if (Attached) Detach(true);
                    handW = Mathf.MoveTowards(handW, 0f, dt / 0.6f);
                    if (phaseT > 0.25f)
                    {
                        world.SetGates(false);
                        Completed = true;
                        Current = Phase.Done;
                        Survived?.Invoke();
                    }
                    return;
            }

            if (Attached)
            {
                // soltou o Shift com o corredor no ar: tolerância curta, depois cai
                if (MustHold && !Holding)
                {
                    slipT += dt;
                    if (slipT >= tuning.corridorGripGrace) { Fail(); return; }
                }
                else slipT = 0f;
                PlaceAttached();
            }
        }

        void Next(Phase p)
        {
            Current = p;
            phaseT = 0f;
        }

        /// <summary>Chacoalha em volta de 'center' (ruído suave na posição e na rotação), virado 'roll' graus.</summary>
        void Shake(Vector3 center, float roll, float strength)
        {
            float t = Time.time * 7.5f;
            float a = tuning.corridorShakeAmp * strength;
            Vector3 off = new Vector3(Mathf.PerlinNoise(noiseSeed, t) - 0.5f, Mathf.PerlinNoise(noiseSeed + 3f, t) - 0.5f, Mathf.PerlinNoise(noiseSeed + 6f, t) - 0.5f) * (2f * a);
            float rz = (Mathf.PerlinNoise(noiseSeed + 9f, t * 0.8f) - 0.5f) * 12f * strength;
            float rx = (Mathf.PerlinNoise(noiseSeed + 12f, t * 0.8f) - 0.5f) * 6f * strength;
            rollNow = roll + rz;
            rig.pivot.SetPositionAndRotation(center + off, rig.restRotation * Quaternion.Euler(rx, 0f, rollNow));
            if (player.Camera != null) player.Camera.AddTrauma(Time.deltaTime * 0.9f * strength);
        }

        // =====================================================================
        // O jogador preso ao piso
        // =====================================================================

        void Attach()
        {
            var motor = player.Motor;
            Vector3 l = rig.body.InverseTransformPoint(player.transform.position);
            l.x = Mathf.Clamp(l.x, -1.6f, 1.6f);
            l.z = Mathf.Clamp(l.z, -rig.halfLength + 1.3f, rig.halfLength - 1.3f);
            l.y = 0f;
            localFeet = l;
            Attached = true;
            slipT = 0f;
            motor.ExternalControl = true;
            motor.SetHorizontalVelocity(Vector3.zero);
            motor.SetVerticalSpeed(0f);
            // câmera: olhando ao longo do corredor (o rolar da câmera é o da virada)
            var cam = player.Camera;
            if (cam != null)
            {
                Vector3 f = rig.pivot.forward;
                f.y = 0f;
                float yawF = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                float yawB = yawF + 180f;
                float center = Mathf.Abs(Mathf.DeltaAngle(cam.Yaw, yawF)) <= 90f ? yawF : yawB;
                rollSign = center == yawF ? 1f : -1f;
                cam.LimitYaw(center, 70f);
                yawLimited = true;
            }
        }

        void PlaceAttached()
        {
            var cam = player.Camera;
            float eye = cam != null ? cam.eyeHeightStand : 1.65f;
            // o olho fica onde estaria preso ao piso; o CharacterController (que não gira) fica pendurado embaixo dele
            Vector3 eyeWorld = rig.body.TransformPoint(localFeet + Vector3.up * eye);
            player.transform.position = eyeWorld - Vector3.up * eye;
            Physics.SyncTransforms();
        }

        void Detach(bool standing)
        {
            if (!Attached) return;
            Attached = false;
            var motor = player.Motor;
            if (standing) PlaceAttached();
            motor.ExternalControl = false;
            motor.SetHorizontalVelocity(Vector3.zero);
            motor.SetVerticalSpeed(0f);
            if (climb != null) climb.Suspended = false;
        }

        void UpdateCamera(float dt)
        {
            var cam = player != null ? player.Camera : null;
            if (cam == null) return;
            if (Attached)
            {
                // a câmera rola junto com o corredor (virada e chacoalhar)
                cam.ExtraRoll = rollSign * rollNow;
                ownsRoll = true;
            }
            else if (ownsRoll)
            {
                // desvira a câmera rápido (caindo ou devolvido ao piso)
                float r = Mathf.Repeat(cam.ExtraRoll + 180f, 360f) - 180f;
                cam.ExtraRoll = Mathf.MoveTowards(r, 0f, dt * 420f);
                if (Mathf.Abs(cam.ExtraRoll) < 0.01f)
                {
                    cam.ExtraRoll = 0f;
                    ownsRoll = false;
                }
            }
            if (!Attached && yawLimited)
            {
                cam.ClearYawLimit();
                yawLimited = false;
            }
        }

        // =====================================================================
        // Falha e reinício
        // =====================================================================

        void Fail()
        {
            Current = Phase.Failed;
            failT = 0f;
            Attached = false;
            var motor = player.Motor;
            // sem colisores um instante: o jogador atravessa o teto virado e cai para fora da espiral
            rig.SetColliders(false);
            Vector3 outward = player.transform.position;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
            motor.ExternalControl = false;
            motor.SetHorizontalVelocity(outward * 7f);
            motor.SetVerticalSpeed(-2f);
            if (climb != null)
            {
                climb.Suspended = false;
                climb.BlockGrab(3f);
            }
            AbyssAudio.Play2D(AbyssSfx.Whistle, 0.8f, 0.8f);
            if (player.Camera != null) player.Camera.AddTrauma(0.5f);
            Failed?.Invoke();
        }

        void TickFailed(float dt)
        {
            failT += dt;
            // o corredor fica virado no ar, chacoalhando de leve, até o respawn chamar ResetEvent
            Shake(rig.restPosition + Vector3.up * tuning.corridorLiftHeight, FlipAngle, 0.5f);
            if (failT > 1.5f) rig.SetColliders(true);
        }

        /// <summary>Volta tudo ao começo (respawn antes do corredor): corredor no lugar, portões abertos, mão solta.</summary>
        public void ResetEvent()
        {
            if (Attached) Detach(false);
            if (rig != null)
            {
                rig.ResetPose();
                if (world != null) world.SetGates(false, true);
            }
            if (climb != null) climb.Suspended = false;
            if (!Completed) Current = Phase.Idle;
            handW = 0f;
            FlipAngle = 0f;
            slipT = 0f;
            Holding = false;
            var cam = player != null ? player.Camera : null;
            if (cam != null)
            {
                if (ownsRoll) cam.ExtraRoll = 0f;
                if (yawLimited) cam.ClearYawLimit();
            }
            yawLimited = false;
            ownsRoll = false;
            rollNow = 0f;
        }

        /// <summary>Marca como vencido sem jogar (começar de um checkpoint depois do corredor).</summary>
        public void MarkCompleted()
        {
            ResetEvent();
            Completed = true;
            Current = Phase.Done;
        }

        /// <summary>O jogador saiu antes da mão levantar: desarma e espera ele entrar de novo.</summary>
        void Abort()
        {
            world.SetGates(false);
            if (climb != null) climb.Suspended = false;
            Current = Phase.Idle;
            phaseT = 0f;
        }
    }
}
