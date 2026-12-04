using UnityEngine;

namespace Wrath.Levels
{
    /// <summary>Rola a textura de materiais (água, cascata, névoa) e pode desbotar a cor deles para outra.</summary>
    public class UVScroll : MonoBehaviour
    {
        public Material[] materials;
        public Vector2 speed;

        Vector2 offset;
        Color[] fromColor, toColor;
        float fadeT = 1f, fadeDuration;

        void Update()
        {
            offset += speed * Time.deltaTime;
            offset.x %= 1f;
            offset.y %= 1f;
            if (fadeT < 1f) fadeT = Mathf.Min(1f, fadeT + Time.deltaTime / Mathf.Max(0.01f, fadeDuration));
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null) continue;
                m.SetTextureOffset("_BaseMap", offset);
                if (fromColor != null)
                {
                    var c = Color.Lerp(fromColor[i], toColor[i], fadeT);
                    m.SetColor("_BaseColor", c);
                    m.SetColor("_Color", c);
                }
            }
        }

        /// <summary>Desbota a cor de todos os materiais para target (mantendo o alfa de cada um) em seconds.</summary>
        public void FadeTo(Color target, float seconds)
        {
            fromColor = new Color[materials.Length];
            toColor = new Color[materials.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                fromColor[i] = materials[i] != null ? materials[i].GetColor("_BaseColor") : Color.white;
                toColor[i] = new Color(target.r, target.g, target.b, fromColor[i].a);
            }
            fadeT = 0f;
            fadeDuration = seconds;
        }
    }
}
