using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wrath.Core
{
    /// <summary>
    /// Visual retrô: renderiza em baixa resolução e amplia com filtro "nearest" (pixels nítidos), estilo PS1/boomer shooter.
    /// Altera o URP Asset só enquanto o jogo roda e restaura ao sair (não suja o projeto).
    /// As Configurações (GameSettings) mudam escala, pixelado, névoa e distância das sombras via ApplySettings.
    /// </summary>
    public class RetroRenderSettings : MonoBehaviour
    {
        [Range(0.2f, 1f)] public float renderScale = 0.5f;
        public bool pixelatedUpscale = true;
        public bool applyFog = true;
        public Color fogColor = new Color(0.09f, 0.015f, 0.01f);
        public float fogStart = 18f;
        public float fogEnd = 85f;

        UniversalRenderPipelineAsset asset;
        float prevScale, prevShadowDistance;
        int prevCascades;
#pragma warning disable 0618
        UpscalingFilterSelection prevFilter;
#pragma warning restore 0618
        bool applied;

        void OnEnable()
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                prevScale = asset.renderScale;
                prevShadowDistance = asset.shadowDistance;
                prevCascades = asset.shadowCascadeCount;
#pragma warning disable 0618
                prevFilter = asset.upscalingFilter;
#pragma warning restore 0618
                applied = true;
                ApplyAsset(-1);
            }
            ApplyFog();
        }

        /// <summary>Chamado pelas Configurações. shadows: 0 desligadas, 1 baixas, 2 altas.</summary>
        public void ApplySettings(float scale, bool pixelated, bool fog, int shadows)
        {
            renderScale = Mathf.Clamp(scale, 0.2f, 1f);
            pixelatedUpscale = pixelated;
            applyFog = fog;
            ApplyAsset(shadows);
            ApplyFog();
        }

        /// <summary>Névoa da área atual (lobby, antessala, arena). Continua respeitando a opção de névoa das Configurações.</summary>
        public void SetFog(Color color, float start, float end)
        {
            fogColor = color;
            fogStart = start;
            fogEnd = end;
            ApplyFog();
        }

        void ApplyAsset(int shadows)
        {
            if (!applied || asset == null) return;
            asset.renderScale = renderScale;
#pragma warning disable 0618
            asset.upscalingFilter = pixelatedUpscale ? UpscalingFilterSelection.Point : prevFilter;
#pragma warning restore 0618
            if (shadows >= 0)
            {
                // baixas: uma cascata só e mais perto (metade do custo das sombras do sol)
                asset.shadowDistance = shadows == 0 ? 0f : shadows == 1 ? Mathf.Min(prevShadowDistance, 30f) : prevShadowDistance;
                asset.shadowCascadeCount = shadows == 1 ? 1 : prevCascades;
            }
        }

        void ApplyFog()
        {
            RenderSettings.fog = applyFog;
            if (!applyFog) return;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        void OnValidate()
        {
            if (applied && asset != null) asset.renderScale = renderScale;
        }

        void OnDisable()
        {
            if (!applied || asset == null) return;
            asset.renderScale = prevScale;
            asset.shadowDistance = prevShadowDistance;
            asset.shadowCascadeCount = prevCascades;
#pragma warning disable 0618
            asset.upscalingFilter = prevFilter;
#pragma warning restore 0618
            applied = false;
        }
    }
}
