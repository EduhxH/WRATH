using System;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// A única morte do Ato 4: cair no abismo. Sem barra de vida, sem plataformas de resgate.
    /// Mede a queda a partir do último apoio (chão, pelo, borda, ou um roteiro carregando o jogador): passou killDrop
    /// metros abaixo dele (ou abaixo de killFloor), funde para branco e devolve o jogador ao último checkpoint:
    ///   C0 partida, C1, C2 (antes do corredor), C3 (depois), C4 topo, C5 agarrado ao braço erguido (QTE de novo).
    /// Os roteiros em que soltar = morrer (corredor virado, braço virado, sacudido do braço) chamam ForceDeath: a morte
    /// vem em fração de segundo, não importa o que tenha embaixo.
    /// Respawn rápido (≈0,85 s reais) e respawnGrace segundos sem golpes do Colosso.
    /// Desarmado até o pouso da entrada (o Act4Director arma) e no fim (buraco negro).
    /// Ordem -55, no LateUpdate: lê a posição depois de o motor mover o jogador no quadro.
    /// </summary>
    [DefaultExecutionOrder(-55)]
    public class AbyssKillZone : MonoBehaviour
    {
        /// <summary>Checkpoint virtual do braço erguido (depois de C4, o topo).</summary>
        public const int ArmCheckpoint = 5;

        public static AbyssKillZone Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();

        /// <summary>Checkpoint atual (o mais alto alcançado): 0..4 nas lajes, 5 no braço.</summary>
        public int Checkpoint { get; private set; }
        /// <summary>No meio da morte (fade para branco, troca, fade de volta).</summary>
        public bool Respawning => stage != Stage.None;
        /// <summary>Acabou de voltar: o Colosso não golpeia.</summary>
        public bool InGrace => Time.time < graceUntil;
        /// <summary>Branco por cima da tela (0..1): o Act4HUD desenha.</summary>
        public float Fade01 { get; private set; }
        public int Deaths { get; private set; }
        /// <summary>Altura do último apoio.</summary>
        public float ReferenceHeight => refY;
        /// <summary>Mata quem cai. Armar zera a referência na altura atual do jogador.</summary>
        public bool Armed
        {
            get => armed;
            set
            {
                if (armed == value) return;
                armed = value;
                if (value && Bind()) refY = player.transform.position.y;
                if (!value) forcedAt = -1f;
            }
        }

        /// <summary>Chegou num checkpoint novo (índice).</summary>
        public event Action<int> CheckpointReached;
        /// <summary>Caiu: começou o fade para branco.</summary>
        public event Action Fell;
        /// <summary>Voltou no checkpoint (índice), ainda no branco.</summary>
        public event Action<int> Respawned;

        enum Stage { None, FadeOut, Hold, FadeIn }

        WrathPlayer player;
        ManifoldProceduralWorld world;
        ColossusClimb climb;
        MotionWarp warp;
        HoldToSurvive hold;
        SwordImpaleQTE qte;
        ColossusBossController boss;
        bool armed;
        float refY, graceUntil, forcedAt = -1f;
        Stage stage;
        float stageT;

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
            if (hold != null) hold.Failed -= OnHoldFailed;
        }

        public void Init(Act4Tuning t, ManifoldProceduralWorld w, ColossusClimb c, MotionWarp mw, HoldToSurvive h, SwordImpaleQTE q, ColossusBossController b)
        {
            if (t != null) tuning = t;
            world = w;
            climb = c;
            warp = mw;
            hold = h;
            qte = q;
            boss = b;
            if (hold != null) hold.Failed += OnHoldFailed;
        }

        bool Bind()
        {
            if (player == null) player = WrathPlayer.Instance;
            return player != null && player.Motor != null && world != null;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Começar já num checkpoint (testes, fases de depuração): marca os anteriores.</summary>
        public void SetCheckpoint(int index)
        {
            Checkpoint = Mathf.Clamp(index, 0, ArmCheckpoint);
            if (world == null) return;
            for (int i = 0; i <= Mathf.Min(Checkpoint, world.CheckpointCount - 1); i++) world.MarkCheckpoint(i);
        }

        /// <summary>O braço subiu com o jogador agarrado: o próximo respawn é no braço (C5).</summary>
        public void ReachArmCheckpoint()
        {
            if (Checkpoint >= ArmCheckpoint) return;
            Checkpoint = ArmCheckpoint;
            CheckpointReached?.Invoke(Checkpoint);
        }

        /// <summary>Morte certa em 'delay' segundos reais (soltou quando não podia). Não cancela.</summary>
        public void ForceDeath(float delay)
        {
            if (!armed || Respawning) return;
            float at = Time.unscaledTime + Mathf.Max(0f, delay);
            forcedAt = forcedAt < 0f ? at : Mathf.Min(forcedAt, at);
        }

        /// <summary>Volta ao checkpoint agora (tecla de reiniciar), com o mesmo fade. Não com a espada já cravada.</summary>
        public void RespawnNow()
        {
            if (!Bind() || Respawning || (qte != null && qte.Committed)) return;
            Die();
        }

        // =====================================================================
        // Quadro
        // =====================================================================

        void LateUpdate()
        {
            if (!Bind() || TimeController.Paused) return;
            if (stage != Stage.None)
            {
                TickFade(Time.unscaledDeltaTime);
                return;
            }
            Vector3 p = player.transform.position;
            TrackCheckpoint();
            var m = player.Motor;
            // apoiado, ou carregado por um roteiro (corredor, salto, mantle): a queda conta daqui
            if ((climb != null && climb.Supported) || m.ExternalControl) refY = p.y;
            if (!armed) return;
            if (forcedAt >= 0f && Time.unscaledTime >= forcedAt)
            {
                Die();
                return;
            }
            if (p.y < refY - tuning.killDrop || p.y < tuning.killFloor) Die();
        }

        void TrackCheckpoint()
        {
            if (climb == null || climb.GroundCollider == null || Checkpoint >= ArmCheckpoint) return;
            int i = world.CheckpointIndex(world.PieceOf(climb.GroundCollider));
            if (i <= Checkpoint) return;
            Checkpoint = i;
            world.MarkCheckpoint(i);
            Vector3 p = player.transform.position;
            AbyssAudio.Chime(p + Vector3.up * 2f, 4 + i, 0.8f);
            AbyssAudio.Chime(p + Vector3.up * 2f, 7 + i % 3, 0.5f);
            CheckpointReached?.Invoke(i);
        }

        void OnHoldFailed()
        {
            // soltou o Shift no corredor virado: cai do corredor e morre
            ForceDeath(0.75f);
        }

        void Die()
        {
            forcedAt = -1f;
            stage = Stage.FadeOut;
            stageT = 0f;
            Deaths++;
            AbyssAudio.Play2D(AbyssSfx.Whistle, 0.8f, 0.55f);
            Fell?.Invoke();
        }

        void TickFade(float dt)
        {
            stageT += dt;
            switch (stage)
            {
                case Stage.FadeOut:
                {
                    float d = Mathf.Max(0.01f, tuning.respawnFadeOut);
                    Fade01 = Mathf.Clamp01(stageT / d);
                    if (stageT >= d)
                    {
                        Fade01 = 1f;
                        stage = Stage.Hold;
                        stageT = 0f;
                        Respawn();
                    }
                    break;
                }
                case Stage.Hold:
                    Fade01 = 1f;
                    if (stageT >= tuning.respawnHold)
                    {
                        stage = Stage.FadeIn;
                        stageT = 0f;
                    }
                    break;
                case Stage.FadeIn:
                {
                    float d = Mathf.Max(0.01f, tuning.respawnFadeIn);
                    Fade01 = 1f - Mathf.Clamp01(stageT / d);
                    if (stageT >= d)
                    {
                        Fade01 = 0f;
                        stage = Stage.None;
                    }
                    break;
                }
            }
        }

        /// <summary>Devolve o jogador ao checkpoint (no meio do branco).</summary>
        void Respawn()
        {
            TimeController.SlowMotion(1f, 0f);
            var m = player.Motor;
            var cam = player.Camera;
            if (warp != null && warp.Active) warp.Stop(true);
            if (qte != null) qte.CancelForRespawn();
            if (hold != null && !hold.Completed) hold.ResetEvent();
            if (climb != null)
            {
                climb.Suspended = false;
                climb.ResetState();
            }
            m.ExternalControl = false;
            m.InputLocked = false;
            m.AltSlideHeld = false;
            if (cam != null)
            {
                cam.ExtraRoll = 0f;
                cam.ExtraPitch = 0f;
                cam.ExtraYaw = 0f;
                cam.ClearYawLimit();
            }

            int index = Checkpoint;
            bool onArm = index >= ArmCheckpoint && boss != null && boss.TryRespawnOnArm();
            if (!onArm)
            {
                index = Mathf.Min(index, Mathf.Max(0, world.CheckpointCount - 1));
                world.CheckpointPose(index, out Vector3 feet, out Quaternion facing);
                m.Teleport(feet + Vector3.up * 0.05f, Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
                if (cam != null) cam.SetLook(facing.eulerAngles.y, 4f);
            }
            else
            {
                index = ArmCheckpoint;
                if (cam != null && boss.Body != null && boss.Body.Forehead != null) LookAt(cam, boss.Body.Forehead.position);
            }
            m.SetHorizontalVelocity(Vector3.zero);
            m.SetVerticalSpeed(0f);
            Physics.SyncTransforms();
            refY = player.transform.position.y;
            graceUntil = Time.time + tuning.respawnGrace;
            if (boss != null) boss.OnPlayerRespawned(index);
            Respawned?.Invoke(index);
        }

        void LookAt(PlayerCamera cam, Vector3 target)
        {
            Vector3 d = target - player.EyePosition;
            if (d.sqrMagnitude < 0.01f) return;
            d.Normalize();
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
            cam.SetLook(yaw, pitch);
        }
    }
}
