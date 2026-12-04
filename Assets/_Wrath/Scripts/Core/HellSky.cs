using System.Collections;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>
    /// Céu animado do Limbo (shader WRATH/HellSky): nuvens de fogo, sol eclipsado com coroa e brasas.
    /// Relâmpagos de vez em quando: clareiam as nuvens, a luz principal e o ambiente por um instante.
    /// No menu os relâmpagos são frequentes; na luta, raros.
    /// </summary>
    public class HellSky : MonoBehaviour
    {
        public static HellSky Instance { get; private set; }

        public float minInterval = 5f;
        public float maxInterval = 11f;

        Material sky;
        Light sun;
        float sunBase;
        Color ambientSky, ambientEquator;
        float nextStrike;
        float flash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>Põe o céu na cena (cópia do material, para não sujar o asset) e liga o céu nas câmeras.</summary>
        public static HellSky Install()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[HellSky]");
            return go.AddComponent<HellSky>();
        }

        void Awake()
        {
            Instance = this;
            sky = new Material(WrathMaterials.Get(WrathMaterials.HellSky)) { name = "WRATH_HellSky (runtime)" };
            sky.SetColor("_HorizonColor", new Color(0.62f, 0.11f, 0.04f));
            sky.SetColor("_ZenithColor", new Color(0.07f, 0.012f, 0.02f));
            sky.SetColor("_CloudColor", new Color(0.24f, 0.04f, 0.03f));
            sky.SetColor("_CloudLitColor", new Color(1.5f, 0.45f, 0.12f));
            sky.SetColor("_CoronaColor", new Color(2.8f, 0.62f, 0.16f));
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (sun != null)
            {
                sunBase = sun.intensity;
                // o eclipse fica no lado de onde vem a luz, mais baixo no céu (aparece atrás das paredes)
                Vector3 from = -sun.transform.forward; from.y = 0f;
                if (from.sqrMagnitude < 0.01f) from = Vector3.forward;
                Vector3 dir = (from.normalized * Mathf.Cos(24f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(24f * Mathf.Deg2Rad)).normalized;
                sky.SetVector("_SunDir", dir);
            }
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            RenderSettings.skybox = sky;
            UseSkyOn(Camera.allCameras);
            Schedule(2f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Restore();
            if (sky != null) Destroy(sky);
        }

        /// <summary>Câmeras que limpavam com cor sólida passam a desenhar o céu.</summary>
        public static void UseSkyOn(params Camera[] cams)
        {
            foreach (var c in cams)
                if (c != null && c.clearFlags == CameraClearFlags.SolidColor) c.clearFlags = CameraClearFlags.Skybox;
        }

        /// <summary>Muda onde o sol eclipsado fica no céu (o menu o mantém enquadrado atrás da cena).</summary>
        public void SetSunDirection(Vector3 dir)
        {
            if (sky != null) sky.SetVector("_SunDir", dir.normalized);
        }

        public void SetFrequency(float min, float max)
        {
            minInterval = min;
            maxInterval = max;
            Schedule(Random.Range(min * 0.5f, min));
        }

        void Schedule(float delay) => nextStrike = Time.unscaledTime + delay;

        void Update()
        {
            if (Time.unscaledTime >= nextStrike)
            {
                StartCoroutine(Strike());
                Schedule(Random.Range(minInterval, maxInterval));
            }
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 3.5f);
            Apply();
        }

        /// <summary>Relâmpago agora (também usado pelo menu).</summary>
        public void Strike(float strength)
        {
            flash = Mathf.Max(flash, strength);
            Thunder(strength >= 0.9f);
        }

        /// <summary>Trovão depois do clarão: perto = logo em seguida, longe = com atraso e mais fraco.</summary>
        static void Thunder(bool near) =>
            Sfx.Play2D(near ? "ambience/thunder_near" : "ambience/thunder_far", delay: near ? Random.Range(0.05f, 0.35f) : Random.Range(0.8f, 2f),
                pitchJitter: 0.08f, maxInstances: 2, priority: 120, ignorePause: true);

        IEnumerator Strike()
        {
            Thunder(Random.value < 0.4f);
            int pulses = Random.Range(2, 4);
            for (int i = 0; i < pulses; i++)
            {
                flash = Mathf.Max(flash, Random.Range(0.55f, 1f));
                yield return new WaitForSecondsRealtime(Random.Range(0.05f, 0.14f));
            }
        }

        void Apply()
        {
            if (sky != null) sky.SetFloat("_Lightning", flash);
            if (sun != null) sun.intensity = sunBase + flash * 2.2f;
            var bolt = new Color(0.55f, 0.45f, 0.7f);
            RenderSettings.ambientSkyColor = ambientSky + bolt * flash * 0.6f;
            RenderSettings.ambientEquatorColor = ambientEquator + bolt * flash * 0.3f;
        }

        void Restore()
        {
            if (sun != null) sun.intensity = sunBase;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
        }
    }
}
