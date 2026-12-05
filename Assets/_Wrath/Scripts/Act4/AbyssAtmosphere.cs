using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act4
{
    /// <summary>
    /// A luz infinita do Ato 4 (Imagens de referência 1-2): degradê pastel do céu, névoa que é o próprio céu,
    /// luz ambiente de hemisfério (pêssego em cima, ciano do abismo embaixo) e um sol de bruma suave.
    /// Escreve as variáveis globais lidas por WRATH/AbyssBlock e WRATH/AbyssSky (AbyssCommon.hlsl), então
    /// céu, névoa e luz sempre combinam. Roda também no editor (as globais não são salvas na cena).
    /// No fim (buraco negro) HoleAmount escurece o céu e a névoa.
    /// </summary>
    [ExecuteAlways]
    public class AbyssAtmosphere : MonoBehaviour
    {
        [Header("Céu (o mesmo degradê é a cor da névoa)")]
        public Color zenith = new Color(0.98f, 0.74f, 0.58f);
        public Color upper = new Color(1f, 0.9f, 0.76f);
        public Color horizon = new Color(0.99f, 0.97f, 0.92f);
        public Color lower = new Color(0.78f, 0.9f, 0.9f);
        public Color nadir = new Color(0.55f, 0.78f, 0.84f);

        [Header("Névoa")]
        public float fogStart = 70f;
        public float fogEnd = 1150f;
        [Tooltip("Curva da névoa (maior = clareia rápido e depois satura).")]
        public float fogCurve = 2.2f;
        [Tooltip("Névoa extra no fundo do abismo (a queda infinita some no ciano).")]
        [Range(0f, 1f)] public float abyssHaze = 0.65f;

        [Header("Luz")]
        public Light sun;
        [Tooltip("Direção PARA o sol.")]
        public Vector3 sunDirection = new Vector3(0.38f, 0.8f, -0.46f);
        public Color sunColor = new Color(1f, 0.92f, 0.8f);
        public float sunIntensity = 0.62f;
        [Tooltip("Brilho do sol de bruma no céu.")]
        public float skyGlow = 1f;
        public Color ambientSky = new Color(0.62f, 0.55f, 0.5f);
        public Color ambientGround = new Color(0.3f, 0.45f, 0.48f);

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

        void OnEnable() => Apply();
        void OnValidate() => Apply();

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
