using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act4
{
    /// <summary>
    /// A luz do Ato 4 em tinta e papel: céu e névoa numa bruma branca luminosa (branco no zênite, cinza claro no
    /// horizonte, cinza mais fundo no abismo), luz ambiente de hemisfério e um sol branco que desenha sombras duras.
    /// Escreve as variáveis globais lidas por WRATH/AbyssBlock, WRATH/InkSurface, WRATH/InkFur e WRATH/AbyssSky
    /// (AbyssCommon.hlsl), então céu, névoa e luz sempre combinam. Roda também no editor (as globais não são salvas).
    /// No fim (buraco negro) HoleAmount escurece o céu e a névoa.
    /// Cenas salvas com a paleta antiga (pastel) recebem a paleta P&B sozinhas (paletteVersion).
    /// </summary>
    [ExecuteAlways]
    public class AbyssAtmosphere : MonoBehaviour
    {
        const int PaletteVersion = 2;

        [Header("Céu (o mesmo degradê é a cor da névoa)")]
        public Color zenith = new Color(0.99f, 0.99f, 0.99f);
        public Color upper = new Color(0.97f, 0.97f, 0.97f);
        public Color horizon = new Color(0.93f, 0.93f, 0.93f);
        public Color lower = new Color(0.8f, 0.8f, 0.8f);
        public Color nadir = new Color(0.58f, 0.58f, 0.59f);

        [Header("Névoa")]
        public float fogStart = 60f;
        public float fogEnd = 950f;
        [Tooltip("Curva da névoa (maior = clareia rápido e depois satura).")]
        public float fogCurve = 2f;
        [Tooltip("Névoa extra no fundo do abismo (a queda infinita some na bruma).")]
        [Range(0f, 1f)] public float abyssHaze = 0.7f;

        [Header("Luz")]
        public Light sun;
        [Tooltip("Direção PARA o sol (de frente para o Colosso, por cima do ombro do jogador).")]
        public Vector3 sunDirection = new Vector3(0.42f, 0.78f, 0.46f);
        public Color sunColor = Color.white;
        public float sunIntensity = 0.78f;
        [Tooltip("Brilho do sol de bruma no céu.")]
        public float skyGlow = 0.6f;
        public Color ambientSky = new Color(0.56f, 0.56f, 0.56f);
        public Color ambientGround = new Color(0.34f, 0.34f, 0.34f);

        [SerializeField, HideInInspector] int paletteVersion;

        /// <summary>0..1: o buraco negro escurece o céu (fim do ato).</summary>
        public float HoleAmount { get; set; }
        public Vector3 HolePosition { get; set; }

        static readonly int ZenithId = Shader.PropertyToID("_AbyssZenith");
        static readonly int UpperId = Shader.PropertyToID("_AbyssUpper");
        static readonly int HorizonId = Shader.PropertyToID("_AbyssHorizon");
        static readonly int LowerId = Shader.PropertyToID("_AbyssLower");
        static readonly int NadirId = Shader.PropertyToID("_AbyssNadir");
        static readonly int FogId = Shader.PropertyToID("_AbyssFog");
        static readonly int SunId = Shader.PropertyToID("_AbyssSun");
        static readonly int SunColorId = Shader.PropertyToID("_AbyssSunColor");
        static readonly int AmbSkyId = Shader.PropertyToID("_AbyssAmbSky");
        static readonly int AmbGroundId = Shader.PropertyToID("_AbyssAmbGround");
        static readonly int HoleId = Shader.PropertyToID("_AbyssHole");

        void OnEnable()
        {
            UpgradePalette();
            Apply();
        }

        void OnValidate()
        {
            UpgradePalette();
            Apply();
        }

        void Reset() => paletteVersion = PaletteVersion;

        /// <summary>Paleta salva antiga (pastel colorido) → valores P&B atuais (os mesmos dos campos acima).</summary>
        void UpgradePalette()
        {
            if (paletteVersion >= PaletteVersion) return;
            zenith = new Color(0.99f, 0.99f, 0.99f);
            upper = new Color(0.97f, 0.97f, 0.97f);
            horizon = new Color(0.93f, 0.93f, 0.93f);
            lower = new Color(0.8f, 0.8f, 0.8f);
            nadir = new Color(0.58f, 0.58f, 0.59f);
            fogStart = 60f;
            fogEnd = 950f;
            fogCurve = 2f;
            abyssHaze = 0.7f;
            sunDirection = new Vector3(0.42f, 0.78f, 0.46f);
            sunColor = Color.white;
            sunIntensity = 0.78f;
            skyGlow = 0.6f;
            ambientSky = new Color(0.56f, 0.56f, 0.56f);
            ambientGround = new Color(0.34f, 0.34f, 0.34f);
            paletteVersion = PaletteVersion;
        }

        void LateUpdate()
        {
            if (Application.isPlaying) ApplyHole();
        }

        /// <summary>Escreve tudo (globais, sol, ambiente e céu da cena em Play Mode).</summary>
        public void Apply()
        {
            Shader.SetGlobalColor(ZenithId, zenith);
            Shader.SetGlobalColor(UpperId, upper);
            Shader.SetGlobalColor(HorizonId, horizon);
            Shader.SetGlobalColor(LowerId, lower);
            Shader.SetGlobalColor(NadirId, nadir);
            Shader.SetGlobalVector(FogId, new Vector4(fogStart, fogEnd, fogCurve, abyssHaze));
            Vector3 sd = sunDirection.sqrMagnitude > 0.0001f ? sunDirection.normalized : Vector3.up;
            Shader.SetGlobalVector(SunId, new Vector4(sd.x, sd.y, sd.z, skyGlow));
            Shader.SetGlobalColor(SunColorId, sunColor);
            Shader.SetGlobalColor(AmbSkyId, ambientSky);
            Shader.SetGlobalColor(AmbGroundId, ambientGround);
            ApplyHole();

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-sd);
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.shadows = LightShadows.Hard;   // sombra de tinta: borda dura
            }
            if (!Application.isPlaying) return;   // no editor: só as globais (RenderSettings sujaria a cena)

            RenderSettings.skybox = AbyssKit.Mat(AbyssKit.Sky);
            if (sun != null) RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientSky, horizon, 0.5f) * 0.8f;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = false;   // a névoa do Ato 4 é a do shader (cor do céu); a do Unity tingiria o resto
        }

        void ApplyHole()
        {
            Vector3 p = HolePosition;
            Shader.SetGlobalVector(HoleId, new Vector4(p.x, p.y, p.z, Mathf.Clamp01(HoleAmount)));
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(HoleId, Vector4.zero);
        }
    }
}
