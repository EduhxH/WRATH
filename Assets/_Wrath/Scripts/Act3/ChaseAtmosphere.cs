using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wrath.Core;

namespace Wrath.Act3
{
    /// <summary>
    /// A noite do vale e o pós-processamento reagindo ao perigo d (0..1):
    ///   céu WRATH/TempleNight (estrelas, lua atrás do jogador, o feixe do templo à frente), lua como luz direcional
    ///   pálida, névoa prateada densa (o horizonte do céu tem a mesma cor: o chão some nele sem emenda), cor quase
    ///   monocromática (saturação baixa) e bloom para a luz divina (juntas do caminho, templo).
    ///   vinheta = base + 0,22·d + 0,25·pulso, puxando para o vermelho escuro só com o anjo colado
    ///   fim da névoa × lerp(1; 0,8; d): com o anjo perto, o mundo "fecha"
    /// ExitBlend (0..1): chegando no templo, a névoa e o céu clareiam até o branco. Whiteout: atravessou a porta.
    /// Tudo é aplicado em runtime (cenas antigas também recebem). As opções de vinheta e névoa das Configurações
    /// continuam valendo (só mexe no que está ligado).
    /// </summary>
    public class ChaseAtmosphere : MonoBehaviour
    {
        /// <summary>0 = noite, 1 = luz branca do templo.</summary>
        public float ExitBlend { get; set; }
        /// <summary>0..1: a tela toda vira luz (passou pela porta).</summary>
        public float Whiteout { get; set; }

        // Luz ambiente (Trilight) da noite: azul-prateada em cima, quase preta embaixo (a fenda).
        public static readonly Color AmbientSky = new Color(0.25f, 0.27f, 0.34f);
        public static readonly Color AmbientEquator = new Color(0.16f, 0.17f, 0.2f);
        public static readonly Color AmbientGround = new Color(0.05f, 0.05f, 0.06f);
        public static readonly Color MoonColor = new Color(0.64f, 0.71f, 0.88f);
        public const float MoonIntensity = 0.75f;
        /// <summary>Direção PARA a lua (atrás e acima do jogador: as sombras apontam para o templo).</summary>
        public static readonly Vector3 MoonDir = new Vector3(-0.35f, 0.42f, -0.84f);
        static readonly Color DangerVignette = new Color(0.32f, 0.02f, 0.02f);
        static readonly Color LightFog = new Color(0.86f, 0.84f, 0.8f);
        static readonly Color LightAmbient = new Color(0.9f, 0.86f, 0.78f);

        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int BeaconId = Shader.PropertyToID("_BeaconIntensity");
        static readonly int WhiteoutId = Shader.PropertyToID("_Whiteout");

        ChaseRunner runner;
        ChaseTuning tuning;
        RetroRenderSettings retro;
        Camera cam;
        Light moon;
        Material sky;
        Vignette vignette;
        ChromaticAberration chroma;
        LensDistortion lens;
        ColorAdjustments color;
        Bloom bloom;
        float baseVignette, baseChroma, baseLens, baseSaturation, baseExposure, baseBloom;
        Color baseVignetteColor;
        float pulse, heart, lensKick;
        float lastAmbient = -1f;

        public void Init(ChaseRunner r, ChaseTuning t)
        {
            runner = r;
            tuning = t;
            retro = FindAnyObjectByType<RetroRenderSettings>();
            cam = r != null && r.Cam != null ? r.Cam.Cam : Camera.main;

            // a cena pode ter sido criada com a névoa vermelha antiga: os valores do tuning mandam
            if (retro != null)
            {
                retro.fogColor = t.fogColor;
                retro.fogStart = t.fogStart;
                retro.fogEnd = t.fogEnd;
            }
            if (RenderSettings.fog)
            {
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = t.fogColor;
                RenderSettings.fogStartDistance = t.fogStart;
                RenderSettings.fogEndDistance = t.fogEnd;
            }

            // céu (instância: o feixe, o horizonte e o branco final são animados)
            sky = new Material(TempleKit.Mat(TempleKit.Sky)) { name = "Act3_NightSky (runtime)" };
            sky.SetColor(HorizonId, t.fogColor);
            RenderSettings.skybox = sky;
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;

            // lua: luz direcional fria, sombras duras
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { moon = l; break; }
            if (moon == null) moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.LookRotation(-MoonDir.normalized);
            moon.color = MoonColor;
            moon.intensity = MoonIntensity;
            moon.shadows = LightShadows.Hard;
            moon.shadowStrength = 0.8f;
            RenderSettings.sun = moon;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            ApplyAmbient(1f, 0f);
            DynamicGI.UpdateEnvironment();

            Volume vol = null;
            foreach (var v in FindObjectsByType<Volume>())
                if (v.isGlobal && !Wrath.UI.MenuGrade.IsMenuVolume(v)) { vol = v; break; }
            if (vol == null) return;
            var prof = vol.profile;   // cópia em Play Mode
            if (prof == null) return;
            vignette = Get<Vignette>(prof);
            chroma = Get<ChromaticAberration>(prof);
            lens = Get<LensDistortion>(prof);
            color = Get<ColorAdjustments>(prof);
            bloom = Get<Bloom>(prof);

            // valores da noite (a cena antiga tinha o perfil vermelho do corredor)
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.35f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.94f, 0.82f));
            color.postExposure.Override(0.15f);
            color.contrast.Override(14f);
            color.saturation.Override(-42f);
            color.colorFilter.Override(new Color(0.93f, 0.96f, 1f));
            vignette.color.Override(new Color(0.01f, 0.012f, 0.025f));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.55f);
            chroma.intensity.Override(0.04f);
            lens.intensity.Override(0f);

            baseVignette = vignette.intensity.value;
            baseVignetteColor = vignette.color.value;
            baseChroma = chroma.intensity.value;
            baseLens = lens.intensity.value;
            baseSaturation = color.saturation.value;
            baseExposure = color.postExposure.value;
            baseBloom = bloom.intensity.value;
        }

        static T Get<T>(VolumeProfile prof) where T : VolumeComponent
        {
            if (!prof.TryGet(out T c)) c = prof.Add<T>(true);
            c.active = true;
            return c;
        }

        /// <summary>Pulso (tropeço): tira a cor e aperta a vinheta.</summary>
        public void Pulse(float amount) => pulse = Mathf.Clamp01(pulse + amount);
        public void LensKick(float amount) => lensKick += amount;
        public void HeartBeat(float strength) => heart = Mathf.Max(heart, strength);

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float d = runner != null ? runner.Danger : 0f;
            pulse = Mathf.Max(0f, pulse - dt * 1.6f);
            heart = Mathf.Max(0f, heart - dt * 5f);
            lensKick = Mathf.Lerp(lensKick, 0f, 1f - Mathf.Exp(-5f * dt));
            float e = Mathf.Clamp01(ExitBlend);
            float w = Mathf.Clamp01(Whiteout);

            if (vignette != null)
            {
                vignette.intensity.Override(Mathf.Clamp01((baseVignette + 0.22f * d + 0.25f * pulse + 0.08f * heart * d) * (1f - e)));
                vignette.color.Override(Color.Lerp(baseVignetteColor, DangerVignette, Mathf.Max(d * d, pulse)));
            }
            if (chroma != null) chroma.intensity.Override(Mathf.Clamp01(baseChroma + 0.4f * d + 0.6f * pulse + 0.25f * e));
            if (lens != null) lens.intensity.Override(Mathf.Clamp(baseLens - 0.35f * lensKick - 0.3f * e, -0.9f, 0.9f));
            if (color != null)
            {
                color.saturation.Override(Mathf.Clamp(baseSaturation - 30f * pulse, -100f, 100f));
                color.postExposure.Override(baseExposure + 0.6f * e + 2.5f * w);
            }
            if (bloom != null) bloom.intensity.Override(baseBloom * (1f + 1.2f * e + 2f * w));

            Color fog = Color.Lerp(tuning != null ? tuning.fogColor : RenderSettings.fogColor, LightFog, Mathf.Max(e * e, w));
            if (RenderSettings.fog && retro != null)
            {
                RenderSettings.fogStartDistance = retro.fogStart * Mathf.Lerp(1f, 0.4f, Mathf.Max(e, w));
                RenderSettings.fogEndDistance = retro.fogEnd * Mathf.Lerp(1f, 0.8f, d) * Mathf.Lerp(1f, 0.55f, e) * Mathf.Lerp(1f, 0.2f, w);
                RenderSettings.fogColor = fog;
            }
            if (sky != null)
            {
                sky.SetColor(HorizonId, fog);
                sky.SetFloat(BeaconId, Mathf.Lerp(0.6f, 2.4f, e));
                sky.SetFloat(WhiteoutId, w);
            }
            if (moon != null) moon.intensity = MoonIntensity * Mathf.Lerp(1f, 0.8f, d) * (1f + e);
            ApplyAmbient(Mathf.Lerp(1f, 0.8f, d) + 0.1f * heart * d, Mathf.Max(e * 0.6f, w));
        }

        void ApplyAmbient(float k, float light)
        {
            float key = k + light * 10f;
            if (Mathf.Abs(key - lastAmbient) < 0.005f) return;   // só mexe quando muda (refaz a sonda ambiente)
            lastAmbient = key;
            RenderSettings.ambientSkyColor = Color.Lerp(AmbientSky * k, LightAmbient, light);
            RenderSettings.ambientEquatorColor = Color.Lerp(AmbientEquator * k, LightAmbient * 0.8f, light);
            RenderSettings.ambientGroundColor = Color.Lerp(AmbientGround * k, LightAmbient * 0.5f, light);
        }
    }
}
