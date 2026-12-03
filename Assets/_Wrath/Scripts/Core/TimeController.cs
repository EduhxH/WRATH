using UnityEngine;

namespace Wrath.Core
{
    /// <summary>
    /// Controla Time.timeScale: hitstop (congela por alguns ms no impacto), câmera lenta e pausa.
    /// Criado sob demanda; não precisa estar na cena.
    /// </summary>
    public class TimeController : MonoBehaviour
    {
        static TimeController instance;
        const float BaseFixedDelta = 1f / 60f;

        float hitstopUntil;
        float slowmoUntil;
        float slowmoScale = 1f;
        bool paused;

        public static bool Paused
        {
            get => instance != null && instance.paused;
            set => Get().paused = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static TimeController Get()
        {
            if (instance == null)
            {
                var go = new GameObject("[TimeController]");
                instance = go.AddComponent<TimeController>();
            }
            return instance;
        }

        /// <summary>Congela o jogo por 'duration' segundos reais (sensação de impacto).</summary>
        public static void Hitstop(float duration)
        {
            var t = Get();
            t.hitstopUntil = Mathf.Max(t.hitstopUntil, Time.unscaledTime + duration);
            t.Apply();
        }

        public static void SlowMotion(float scale, float duration)
        {
            var t = Get();
            t.slowmoScale = Mathf.Clamp(scale, 0.05f, 1f);
            t.slowmoUntil = Time.unscaledTime + duration;
            t.Apply();
        }

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
        }

        void Update() => Apply();

        void Apply()
        {
            float now = Time.unscaledTime;
            float scale;
            if (paused) scale = 0f;
            else if (now < hitstopUntil) scale = 0.02f;
            else if (now < slowmoUntil) scale = slowmoScale;
            else scale = 1f;

            Time.timeScale = scale;
            Time.fixedDeltaTime = BaseFixedDelta * Mathf.Max(scale, 0.1f);
        }

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                Time.timeScale = 1f;
                Time.fixedDeltaTime = BaseFixedDelta;
            }
        }
    }
}
