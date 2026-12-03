using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wrath.Core
{
    /// <summary>
    /// Visual retrô: renderiza em baixa resolução e amplia com filtro "nearest" (pixels nítidos), estilo PS1/boomer shooter.
    /// Altera o URP Asset só enquanto o jogo roda e restaura ao sair (não suja o projeto).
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
        float prevScale;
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
#pragma warning disable 0618
                prevFilter = asset.upscalingFilter;
                asset.renderScale = renderScale;
                if (pixelatedUpscale) asset.upscalingFilter = UpscalingFilterSelection.Point;
#pragma warning restore 0618
                applied = true;
            }

            if (applyFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
            }
        }

        void OnValidate()
        {
            if (applied && asset != null) asset.renderScale = renderScale;
        }

        void OnDisable()
        {
            if (!applied || asset == null) return;
            asset.renderScale = prevScale;
#pragma warning disable 0618
            asset.upscalingFilter = prevFilter;
#pragma warning restore 0618
            applied = false;
        }
    }
}
