using System;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;
using Wrath.Weapons;

namespace Wrath.Act4
{
    /// <summary>
    /// O golpe final, com a Espada do Éden pilotada aqui o ato inteiro (SwordOfEden.ExternallyDriven: sem combo).
    ///  Lead: o Colosso ergue o braço com o jogador e o olha; o tempo cai para qteSlowmo, a câmera foca a testa.
    ///  Window: aparece o ESPAÇO (estilo God of War) por qteWindow segundos reais.
    ///    • errou (o tempo acabou) → Missed: LeapMissed (o Colosso sacode o braço, o jogador cai e volta no C5);
    ///    • acertou → Leap: Motion Warping até a testa (alvo "Forehead" preso a ela, re-mirado a cada quadro),
    ///      em câmera lenta, espada erguida acima da cabeça.
    ///  Impale: pousa e crava a espada na testa (hitstop, clarão, tinta jorrando). Impaled.
    ///  Mash: botão direito repetido enche a barra (mashPerPress); o Colosso empurra (mashDecay, trancos em Struggle).
    ///    Barra cheia → Done: Completed (o Colosso morre; o fim assume o jogador).
    /// Ordem 20: depois do PlayerMotor (0) e da câmera (-50), pose da espada no LateUpdate.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class SwordImpaleQTE : MonoBehaviour
    {
        public enum Stage { Idle, Lead, Window, Leap, Impale, Mash, Done, Missed }

        public const string WarpTarget = "Forehead";
        /// <summary>Pés do jogador no espaço da testa ao cravar (um pouco abaixo e à frente dela).</summary>
        static readonly Vector3 PerchLocal = new Vector3(0f, -1.45f, 1.35f);

        public static SwordImpaleQTE Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();

        public Stage Current { get; private set; } = Stage.Idle;
        /// <summary>Fração da janela do ESPAÇO que ainda resta (1 → 0).</summary>
        public float Window01 => Current == Stage.Window ? 1f - Mathf.Clamp01(stageT / Mathf.Max(0.05f, tuning.qteWindow)) : 0f;
        /// <summary>0..1 do foco da câmera antes da janela (o HUD escurece as bordas).</summary>
        public float Focus01 { get; private set; }
        /// <summary>Barra do cravar (0..1).</summary>
        public float Mash01 { get; private set; }
        /// <summary>Hora (real) do último clique e do último tranco: o HUD pulsa/treme a barra.</summary>
        public float LastPress { get; private set; } = -10f;
        public float LastStruggle { get; private set; } = -10f;
        public bool Busy => Current != Stage.Idle && Current != Stage.Missed;
        /// <summary>A espada já entrou na testa (cravar, fim): daqui não há morte nem volta ao checkpoint.</summary>
        public bool Committed => Current == Stage.Impale || Current == Stage.Mash || Current == Stage.Done;
        public SwordOfEden Sword => sword;

        public event Action WindowOpened, LeapStarted, LeapMissed, Impaled, Completed;

        WrathPlayer player;
        SwordOfEden sword;
        ColossusClimb climb;
        MotionWarp warp;
        ColossusBody body;
        float stageT;
        Vector3 curDir, curEdge, curPos;
        bool poseInit, snapPose;
        float fov;

        // poses da lâmina (espaço do viewmodel): erguida acima da cabeça, cravada, empurrando
        static readonly Vector3 ReadyDir = new Vector3(0.05f, 0.75f, 0.66f).normalized;
        static readonly Vector3 ReadyPos = new Vector3(0.12f, -0.12f, 0.42f);
        static readonly Vector3 OverheadDir = new Vector3(0.02f, 0.55f, -0.83f).normalized;
        static readonly Vector3 OverheadPos = new Vector3(0.1f, 0.18f, 0.25f);
        static readonly Vector3 PlungeDir = new Vector3(0.01f, -0.12f, 1f).normalized;
        static readonly Vector3 PlungePos = new Vector3(0.06f, -0.2f, 0.55f);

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
            if (sword != null) sword.ExternallyDriven = false;
            RestoreFov();
        }

        public void Init(Act4Tuning t, ColossusClimb c, MotionWarp w)
        {
            if (t != null) tuning = t;
            climb = c;
            warp = w;
        }

        bool EnsureSword()
        {
            if (player == null) player = WrathPlayer.Instance;
            if (player == null || player.Weapons == null) return false;
            if (sword == null)
            {
                sword = player.Weapons.Sword;
                if (sword == null) return false;
            }
            if (!sword.ExternallyDriven) sword.ExternallyDriven = true;
            if (sword.Pivot != null && !poseInit)
            {
                poseInit = true;
                curPos = sword.Pivot.localPosition;
                curDir = sword.Pivot.localRotation * Vector3.forward;
                curEdge = sword.Pivot.localRotation * Vector3.up;
            }
            return sword.IsEquipped;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>O Colosso olha o jogador agarrado ao braço erguido: começa o QTE.</summary>
        public void BeginLeapQTE(ColossusBody b)
        {
            if (Current != Stage.Idle && Current != Stage.Missed) return;
            body = b;
            Enter(Stage.Lead);
            Focus01 = 0f;
            TimeController.SlowMotion(tuning.qteSlowmo, tuning.qteLead + tuning.qteWindow + 0.5f);
            AbyssAudio.Play2D(AbyssSfx.Glare, 0.8f, 0.6f);
        }

        /// <summary>Começa já cravado na testa (fase de depuração "Impale").</summary>
        public void BeginAtForehead(ColossusBody b)
        {
            body = b;
            if (!EnsureSword() || body == null || body.Forehead == null) return;
            if (climb != null) climb.Suspended = true;
            var m = player.Motor;
            m.ExternalControl = true;
            m.SetHorizontalVelocity(Vector3.zero);
            m.SetVerticalSpeed(0f);
            player.transform.position = body.Forehead.TransformPoint(PerchLocal);
            Physics.SyncTransforms();
            Land();
        }

        /// <summary>O Colosso se debate (Fase 4): a barra perde um pedaço e tudo treme.</summary>
        public void Struggle()
        {
            if (Current != Stage.Mash) return;
            Mash01 = Mathf.Max(0f, Mash01 - tuning.mashStruggle);
            LastStruggle = Time.unscaledTime;
            if (player != null && player.Camera != null)
            {
                player.Camera.AddTrauma(0.45f);
                player.Camera.Kick(-4f);
            }
            if (body != null && body.Forehead != null)
                AbyssKit.InkBurst(body.Forehead.position, body.Forehead.forward, 30, 5f, 13f, 0.7f, 0.1f, 0.35f, 0.9f);
        }

        /// <summary>Respawn no meio do QTE (errou e caiu): volta ao repouso. No cravar não há como morrer.</summary>
        public void CancelForRespawn()
        {
            if (Committed) return;
            if (warp != null && warp.Active && warp.Current == WarpTarget) warp.Stop(true);
            Enter(Stage.Idle);
            Focus01 = 0f;
            RestoreFov();
            if (sword != null && sword.SwingTrail != null) sword.SwingTrail.Emitting = false;
        }

        /// <summary>O fim assumiu o jogador: solta a espada de volta (sem combo, ainda pilotada).</summary>
        public void Finish()
        {
            Enter(Stage.Idle);
            RestoreFov();
        }

        // =====================================================================
        // Quadro
        // =====================================================================

        void Enter(Stage s)
        {
            Current = s;
            stageT = 0f;
        }

        void Update()
        {
            if (!EnsureSword() || TimeController.Paused) return;
            float rdt = Time.unscaledDeltaTime;
            stageT += rdt;
            switch (Current)
            {
                case Stage.Lead:
                    Focus01 = Mathf.Clamp01(stageT / Mathf.Max(0.05f, tuning.qteLead));
                    FocusCamera(rdt, 5f, -10f * Focus01);
                    if (stageT >= tuning.qteLead)
                    {
                        Enter(Stage.Window);
                        AbyssAudio.Play2D(AbyssSfx.Reveal, 0.9f, 1.2f);
                        WindowOpened?.Invoke();
                    }
                    break;
                case Stage.Window:
                    Focus01 = 1f;
                    FocusCamera(rdt, 8f, -10f);
                    if (WrathInput.JumpPressed) StartLeap();
                    else if (stageT >= tuning.qteWindow) Miss();
                    break;
                case Stage.Leap:
                    FocusCamera(rdt, 10f, 6f);
                    break;
                case Stage.Impale:
                    Perch();
                    FocusCamera(rdt, 6f, -4f);
                    if (stageT >= 0.55f)
                    {
                        Enter(Stage.Mash);
                        if (Mash01 < 0.12f) Mash01 = 0.12f;
                    }
                    break;
                case Stage.Mash:
                    Perch();
                    FocusCamera(rdt, 5f, -4f);
                    TickMash(rdt);
                    break;
                case Stage.Done:
                    Perch();
                    break;
            }
        }

        void StartLeap()
        {
            if (body == null || body.Forehead == null || warp == null)
            {
                Miss();
                return;
            }
            Enter(Stage.Leap);
            if (climb != null) climb.Suspended = true;
            warp.AddOrUpdateWarpTargetFromComponent(WarpTarget, body.Forehead, PerchLocal);
            TimeController.SlowMotion(tuning.warpSlowmo, tuning.warpTime / Mathf.Max(0.05f, tuning.warpSlowmo) + 0.3f);
            if (!warp.Play(WarpTarget, tuning.warpTime, tuning.warpApex, MotionWarp.Shape.Arc, false, default, true, Land))
            {
                Miss();
                return;
            }
            snapPose = false;
            if (sword.SwingTrail != null) sword.SwingTrail.Emitting = true;
            AbyssAudio.Play2D(AbyssSfx.Gust, 1f, 0.7f);
            AbyssAudio.Play2D(AbyssSfx.Glare, 0.7f, 1.3f);
            if (player.Camera != null) player.Camera.Kick(8f);
            LeapStarted?.Invoke();
        }

        void Miss()
        {
            Enter(Stage.Missed);
            Focus01 = 0f;
            TimeController.SlowMotion(1f, 0f);
            RestoreFov();
            AbyssAudio.Play2D(AbyssSfx.Roar, 0.6f, 1.3f);
            LeapMissed?.Invoke();
        }

        /// <summary>Pousou na testa: crava.</summary>
        void Land()
        {
            Enter(Stage.Impale);
            Mash01 = 0f;
            snapPose = true;
            TimeController.SlowMotion(1f, 0f);
            TimeController.Hitstop(0.14f);
            if (sword.SwingTrail != null) sword.SwingTrail.Emitting = false;
            var m = player.Motor;
            m.ExternalControl = true;
            if (body != null)
            {
                body.Flash(1.5f);
                Vector3 f = body.Forehead.position;
                AbyssKit.InkBurst(f, body.Forehead.forward, 90, 6f, 18f, 0.9f, 0.12f, 0.5f, 1.3f);
                AbyssKit.InkBurst(f, Vector3.up, 40, 4f, 10f, 0.6f, 0.08f, 0.3f, 1f);
            }
            AbyssAudio.Play2D(AbyssSfx.Stab, 1f, 0.8f);
            AbyssAudio.Play2D(AbyssSfx.Impact, 0.8f, 0.6f);
            if (player.Camera != null)
            {
                player.Camera.AddTrauma(0.8f);
                player.Camera.Kick(-10f);
            }
            Impaled?.Invoke();
        }

        void TickMash(float rdt)
        {
            Mash01 = Mathf.Max(0f, Mash01 - tuning.mashDecay * rdt);
            if (WrathInput.AltFirePressed)
            {
                Mash01 = Mathf.Min(1f, Mash01 + tuning.mashPerPress);
                LastPress = Time.unscaledTime;
                if (player.Camera != null)
                {
                    player.Camera.AddTrauma(0.12f);
                    player.Camera.Kick(-1.2f);
                }
                if (body != null && body.Forehead != null)
                {
                    Vector3 f = body.Forehead.position;
                    AbyssKit.InkBurst(f, (body.Forehead.forward + UnityEngine.Random.insideUnitSphere * 0.5f).normalized, 14, 4f, 12f, 0.5f, 0.08f, 0.3f, 0.8f);
                    body.Flash(0.35f);
                }
                AbyssAudio.Play2D(AbyssSfx.Stab, 0.55f, UnityEngine.Random.Range(0.9f, 1.25f));
            }
            if (Mash01 >= 1f)
            {
                Enter(Stage.Done);
                TimeController.Hitstop(0.2f);
                if (player.Camera != null) player.Camera.AddTrauma(1f);
                if (body != null && body.Forehead != null)
                    AbyssKit.InkBurst(body.Forehead.position, body.Forehead.forward, 140, 8f, 24f, 1.2f, 0.15f, 0.6f, 1.6f);
                AbyssAudio.Play2D(AbyssSfx.Shatter, 1f, 0.6f);
                Completed?.Invoke();
            }
        }

        /// <summary>Mantém o jogador preso à testa (a cabeça se debate).</summary>
        void Perch()
        {
            if (body == null || body.Forehead == null) return;
            var m = player.Motor;
            if (!m.ExternalControl) m.ExternalControl = true;
            Vector3 jolt = Vector3.zero;
            float since = Time.unscaledTime - LastStruggle;
            if (since < 0.35f) jolt = UnityEngine.Random.insideUnitSphere * (0.18f * (1f - since / 0.35f));
            player.transform.position = body.Forehead.TransformPoint(PerchLocal) + jolt;
            Physics.SyncTransforms();
        }

        /// <summary>Gira a câmera até a testa (o mouse não manda no QTE). extraFov: zoom do foco.</summary>
        void FocusCamera(float rdt, float rate, float extraFov)
        {
            var cam = player.Camera;
            if (cam == null || body == null || body.Forehead == null) return;
            Vector3 d = body.Forehead.position - player.EyePosition;
            if (d.sqrMagnitude > 0.01f)
            {
                d.Normalize();
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
                float k = 1f - Mathf.Exp(-rate * rdt);
                cam.SetLook(Mathf.LerpAngle(cam.Yaw, yaw, k), Mathf.Lerp(cam.Pitch, pitch, k));
            }
            float kf = 1f - Mathf.Exp(-6f * rdt);
            float next = Mathf.Lerp(fov, extraFov, kf);
            cam.ExtraFov += next - fov;
            fov = next;
        }

        void RestoreFov()
        {
            if (player != null && player.Camera != null) player.Camera.ExtraFov -= fov;
            fov = 0f;
        }

        // =====================================================================
        // Pose da espada
        // =====================================================================

        void LateUpdate()
        {
            if (sword == null || sword.Pivot == null || !sword.IsEquipped || !sword.ExternallyDriven) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 tDir, tEdge, tPos;
            float rate = 12f;
            switch (Current)
            {
                case Stage.Lead:
                case Stage.Window:
                {
                    // segura a espada pronta (treme na janela)
                    float tremble = Current == Stage.Window ? 0.004f : 0.001f;
                    tDir = (ReadyDir + UnityEngine.Random.insideUnitSphere * tremble).normalized;
                    tEdge = Vector3.Cross(ReadyDir, Vector3.right).normalized;
                    tPos = ReadyPos + UnityEngine.Random.insideUnitSphere * tremble;
                    break;
                }
                case Stage.Leap:
                    tDir = OverheadDir;
                    tEdge = Vector3.up;
                    tPos = OverheadPos;
                    rate = 9f;
                    break;
                case Stage.Impale:
                case Stage.Mash:
                case Stage.Done:
                {
                    // cravada; empurra mais fundo conforme a barra enche, sacode nos cliques
                    float depth = Mathf.Lerp(0f, 0.18f, Mash01);
                    float push = Mathf.Clamp01(1f - (Time.unscaledTime - LastPress) / 0.12f) * 0.05f;
                    tDir = PlungeDir;
                    tEdge = Vector3.up;
                    tPos = PlungePos + new Vector3(0f, 0f, depth + push) + UnityEngine.Random.insideUnitSphere * (0.004f + 0.01f * Mash01);
                    rate = 22f;
                    break;
                }
                default:
                    tDir = SwordOfEden.RestDirection;
                    tEdge = sword.RestEdge;
                    tPos = SwordOfEden.RestPosition + new Vector3(0f, Mathf.Sin(Time.time * 1.6f) * 0.008f, 0f);
                    rate = 9f;
                    break;
            }
            if (snapPose)
            {
                snapPose = false;
                curDir = tDir;
                curEdge = tEdge;
                curPos = tPos;
            }
            else
            {
                float k = 1f - Mathf.Exp(-rate * dt);
                curDir = Vector3.Slerp(curDir, tDir, k);
                curEdge = Vector3.Slerp(curEdge, tEdge, k);
                curPos = Vector3.Lerp(curPos, tPos, k);
            }
            if (curDir.sqrMagnitude < 0.0001f) curDir = Vector3.forward;
            Vector3 edge = curEdge - curDir * Vector3.Dot(curEdge, curDir);
            if (edge.sqrMagnitude < 1e-4f) edge = Vector3.up;
            sword.Pivot.localPosition = curPos;
            sword.Pivot.localRotation = Quaternion.LookRotation(curDir, edge);
            if (sword.BladeLight != null)
            {
                float target = Current == Stage.Window ? 2.4f : Current == Stage.Leap ? 3f : Current == Stage.Mash ? 1.5f + 2f * Mash01 : 0.8f;
                sword.BladeLight.intensity = Mathf.Lerp(sword.BladeLight.intensity, target, 1f - Mathf.Exp(-8f * dt));
            }
        }
    }
}
