using System;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>
    /// Limitador no fim de toda a mixagem. Fica no objeto do AudioListener, onde OnAudioFilterRead recebe o som final.
    /// Quando muitos sons somam além de -1 dBFS (explosão + chumbo + hitmarker + música...), ele abaixa o volume na hora
    /// e solta em ~150 ms, em vez de estourar (clipping). O que ainda passar de 0,95 é arredondado suavemente: nunca passa de 1.
    /// Um vigia (criado sozinho ao abrir qualquer cena) coloca o limitador no AudioListener ativo, mesmo se a câmera mudar.
    /// </summary>
    public class MasterLimiter : MonoBehaviour
    {
        const float Ceiling = 0.89f;          // -1 dBFS
        const float ReleaseSeconds = 0.15f;
        const float Knee = 0.95f;

        /// <summary>Menor ganho aplicado desde o último ResetMeter (1 = nunca precisou agir). Para testes e ajuste da mixagem.</summary>
        public static float MinGain { get; private set; } = 1f;
        public static void ResetMeter() => MinGain = 1f;

        bool watcher;
        float nextCheck;
        float envelope, release;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => MinGain = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("[WRATH Master Limiter]");
            DontDestroyOnLoad(go);
            go.AddComponent<MasterLimiter>().watcher = true;   // sem AudioListener aqui: este só vigia
        }

        void Awake() => release = Mathf.Exp(-1f / (ReleaseSeconds * Mathf.Max(8000, AudioSettings.outputSampleRate)));

        void Update()
        {
            if (!watcher || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && listener.GetComponent<MasterLimiter>() == null)
                listener.gameObject.AddComponent<MasterLimiter>();
        }

        // Thread de áudio: só matemática aqui, nada da API do Unity.
        void OnAudioFilterRead(float[] data, int channels)
        {
            float minGain = 1f;
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float a = Math.Abs(data[i + c]);
                    if (a > peak) peak = a;
                }
                envelope = peak > envelope ? peak : envelope * release + peak * (1f - release);   // sobe na hora, desce devagar
                float gain = envelope > Ceiling ? Ceiling / envelope : 1f;
                if (gain < minGain) minGain = gain;
                for (int c = 0; c < channels; c++)
                {
                    float x = data[i + c] * gain;
                    if (x > Knee) x = Knee + (1f - Knee) * MathF.Tanh((x - Knee) / (1f - Knee));
                    else if (x < -Knee) x = -Knee - (1f - Knee) * MathF.Tanh((-x - Knee) / (1f - Knee));
                    data[i + c] = x;
                }
            }
            if (minGain < MinGain) MinGain = minGain;
        }
    }
}
