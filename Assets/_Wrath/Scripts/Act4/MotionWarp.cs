using System;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Act4
{
    /// <summary>
    /// Motion Warping (como o componente do UE5 que o sistema de escalada de nbertoa usa): leva o jogador por um arco até
    /// um alvo com nome e re-mira o fim a cada quadro (AddOrUpdateWarpTargetFromLocation / FromComponent): se o alvo se
    /// mexe (a testa do Colosso balançando, a mão onde se sobe), o arco dobra até ele. Sem root motion aqui: o "clipe" é
    /// a forma do arco (Arc = reta + parábola de altura apex; Mantle = sobe primeiro, depois avança por cima da borda).
    /// Usado pelo vault/mantle da espiral (ParkourVault) e pelo salto em câmera lenta até a testa.
    /// Quem chama solta o que tiver do jogador antes (ColossusClimb.Suspended); o arco põe o motor em ExternalControl.
    /// Ordem -57: depois da escalada (-60) e do vault (-58), antes da câmera (-50) e do PlayerMotor (0).
    /// </summary>
    [DefaultExecutionOrder(-57)]
    public class MotionWarp : MonoBehaviour
    {
        public enum Shape { Arc, Mantle }

        public static MotionWarp Instance { get; private set; }

        public bool Active { get; private set; }
        /// <summary>Nome do alvo do arco atual (null parado).</summary>
        public string Current { get; private set; }
        /// <summary>0..1 do arco atual.</summary>
        public float Progress => Active ? Mathf.Clamp01(t / duration) : 0f;
        /// <summary>Um arco terminou (nome do alvo).</summary>
        public event Action<string> Finished;

        struct Target
        {
            public Transform t;
            public Vector3 pos;
        }

        readonly Dictionary<string, Target> targets = new Dictionary<string, Target>();
        WrathPlayer player;
        Vector3 start, exitVelocity;
        float t, duration, apex;
        Shape shape;
        bool realtime, keepControl;
        Action onDone;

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

        // =====================================================================
        // Alvos
        // =====================================================================

        /// <summary>Alvo fixo no mundo (pés do jogador no fim do arco).</summary>
        public void AddOrUpdateWarpTargetFromLocation(string name, Vector3 location) =>
            targets[name] = new Target { t = null, pos = location };

        /// <summary>Alvo preso a um transform (segue ele): localOffset no espaço dele.</summary>
        public void AddOrUpdateWarpTargetFromComponent(string name, Transform component, Vector3 localOffset) =>
            targets[name] = new Target { t = component, pos = localOffset };

        public void RemoveWarpTarget(string name) => targets.Remove(name);

        public bool TryGetWarpTarget(string name, out Vector3 position)
        {
            position = default;
            if (name == null || !targets.TryGetValue(name, out var tg)) return false;
            position = tg.t != null ? tg.t.TransformPoint(tg.pos) : tg.pos;
            return true;
        }

        // =====================================================================
        // Arco
        // =====================================================================

        /// <summary>
        /// Começa um arco até o alvo 'target' (precisa existir). seconds: duração (de jogo, ou reais com realtimeClock).
        /// apexHeight: altura acima da reta no meio (Arc) ou acima do alvo (Mantle). exit: velocidade ao soltar.
        /// keepControlAtEnd: o motor continua em ExternalControl no fim (quem chamou segue com o jogador).
        /// </summary>
        public bool Play(string target, float seconds, float apexHeight, Shape arcShape = Shape.Arc, bool realtimeClock = false,
                         Vector3 exit = default, bool keepControlAtEnd = false, Action done = null)
        {
            if (player == null) player = WrathPlayer.Instance;
            if (player == null || player.Motor == null || !targets.ContainsKey(target)) return false;
            if (Active) Stop(false);
            Current = target;
            start = player.transform.position;
            t = 0f;
            duration = Mathf.Max(0.02f, seconds);
            apex = apexHeight;
            shape = arcShape;
            realtime = realtimeClock;
            exitVelocity = exit;
            keepControl = keepControlAtEnd;
            onDone = done;
            Active = true;
            var m = player.Motor;
            m.ExternalControl = true;
            m.AltSlideHeld = false;
            m.SetHorizontalVelocity(Vector3.zero);
            m.SetVerticalSpeed(0f);
            return true;
        }

        /// <summary>Para o arco no meio. release: devolve o controle ao PlayerMotor.</summary>
        public void Stop(bool release)
        {
            if (!Active) return;
            Active = false;
            Current = null;
            onDone = null;
            if (release && player != null && player.Motor != null) player.Motor.ExternalControl = false;
        }

        void Update()
        {
            if (!Active) return;
            if (player == null || player.Motor == null || TimeController.Paused) return;
            float dt = realtime ? Time.unscaledDeltaTime : Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / duration);
            if (!TryGetWarpTarget(Current, out Vector3 end)) end = start;
            player.transform.position = Evaluate(k, end);
            Physics.SyncTransforms();
            if (k >= 1f) Finish();
        }

        Vector3 Evaluate(float k, Vector3 end)
        {
            if (shape == Shape.Arc)
            {
                Vector3 p = Vector3.Lerp(start, end, k);
                p.y += apex * 4f * k * (1f - k);
                return p;
            }
            // Mantle: sobe primeiro (passa um pouco do topo), depois avança e assenta
            float up = AbyssKit.EaseOutCubic(Mathf.Clamp01(k * 1.6f));
            float fwd = AbyssKit.EaseInOut(Mathf.Clamp01((k - 0.25f) / 0.75f));
            float over = apex * Mathf.Sin(Mathf.Clamp01(k * 1.25f) * Mathf.PI);
            float y = Mathf.Max(Mathf.Lerp(start.y, end.y, up), Mathf.Lerp(start.y, end.y, fwd)) + over * (1f - fwd);
            return new Vector3(Mathf.Lerp(start.x, end.x, fwd), y, Mathf.Lerp(start.z, end.z, fwd));
        }

        void Finish()
        {
            Active = false;
            string name = Current;
            Current = null;
            var m = player.Motor;
            if (!keepControl)
            {
                m.ExternalControl = false;
                m.SetHorizontalVelocity(new Vector3(exitVelocity.x, 0f, exitVelocity.z));
                m.SetVerticalSpeed(exitVelocity.y);
            }
            var cb = onDone;
            onDone = null;
            cb?.Invoke();
            Finished?.Invoke(name);
        }
    }
}
