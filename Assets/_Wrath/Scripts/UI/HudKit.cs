using UnityEngine;
using UnityEngine.UI;

namespace Wrath.UI
{
    /// <summary>
    /// Peças da HUD: barras e placas inclinadas (paralelogramos), na linguagem das HUDs de tiro com cara de
    /// quadrinho: placa escura translúcida, fio claro no alto, preenchimento com degradê vertical, rastro do que se
    /// perdeu e marcas. Todas as camadas de uma barra inclinam em volta do mesmo meio (Skew.reference), então as
    /// pontas ficam paralelas.
    /// </summary>
    public static class HudKit
    {
        /// <summary>Inclinação padrão da HUD (x anda isto por px de altura).</summary>
        public const float Slant = 0.36f;

        /// <summary>Placa inclinada (cor livre), alinhada à inclinação de 'reference' (ou dela mesma).</summary>
        public static Image Plate(Transform parent, string name, RectTransform rt, Color color, float slant = Slant, RectTransform reference = null)
            => Skew.On(UIKit.Image(parent, name, color, rt), slant, reference);

        /// <summary>Camada que vai de 0 até a fração 'to' do pai (a largura muda pelas âncoras).</summary>
        public static RectTransform Span(Transform parent, string name) =>
            UIKit.Rect(name, parent, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        /// <summary>Camada que vai da fração 'from' até o fim do pai.</summary>
        public static RectTransform SpanRight(Transform parent, string name) =>
            UIKit.Rect(name, parent, new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);

        public static void SetSpan(RectTransform rt, float to)
        {
            var max = new Vector2(Mathf.Clamp01(to), 1f);
            if (rt.anchorMax == max) return;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static void SetSpanRight(RectTransform rt, float from)
        {
            var min = new Vector2(Mathf.Clamp01(from), 0f);
            if (rt.anchorMin == min) return;
            rt.anchorMin = min;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Sprite drop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => drop = null;

        /// <summary>Gota de sangue (ponta para cima), branca: o ícone da vida.</summary>
        public static Sprite Drop
        {
            get
            {
                if (drop != null) return drop;
                const int N = 64;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "WRATH_Drop", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[N * N];
                const float cy = 0.36f, r = 0.3f, tip = 0.96f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < 4; sy++)
                            for (int sx = 0; sx < 4; sx++)
                            {
                                float u = (x + (sx + 0.5f) / 4f) / N - 0.5f, v = (y + (sy + 0.5f) / 4f) / N;
                                float half;
                                if (v <= cy) { float k = (v - cy) / r; half = k < -1f ? -1f : r * Mathf.Sqrt(Mathf.Max(0f, 1f - k * k)); }
                                else half = v >= tip ? -1f : r * Mathf.Pow(1f - (v - cy) / (tip - cy), 1.35f);
                                if (half > 0f && Mathf.Abs(u) <= half) hits++;
                            }
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                drop = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
                return drop;
            }
        }

        /// <summary>Número grosso da HUD (Bebas) com sombra dura.</summary>
        public static Text Number(RectTransform rt, string text, int size, TextAnchor anchor, Color color)
        {
            var t = UIKit.Label(rt, text, size, anchor, color, Face.Display, size * 0.02f, false);
            var s = rt.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.75f);
            s.effectDistance = new Vector2(Mathf.Max(2f, size * 0.05f), -Mathf.Max(2f, size * 0.05f));
            return t;
        }
    }

    /// <summary>
    /// Barra inclinada: placa escura, preenchimento com degradê e um fio de brilho no alto, rastro claro do que se
    /// perdeu (segura um instante e escoa), trecho final listrado (dano que não volta: Hard), marcas e clarão.
    /// O valor mostrado corre até o alvo (Value); Flash() pisca branco; Danger faz o preenchimento pulsar.
    /// O RectTransform passado deve ter tamanho fixo.
    /// </summary>
    public class SlantBar : MonoBehaviour
    {
        RectTransform root, channel, fillRt, ghostRt, flashRt, hardRt;
        Image plate, fill, ghostImg, flash, hardImg, shine;
        VerticalGradient grad;
        float target = 1f, shown = 1f, ghost = 1f, ghostHold, flashT, hard;
        Color color;
        float slant;

        public float Value { get => target; set => target = Mathf.Clamp01(value); }
        /// <summary>Fração final (0..1) listrada: o que foi perdido para sempre.</summary>
        public float Hard { get => hard; set { hard = Mathf.Clamp01(value); HudKit.SetSpanRight(hardRt, 1f - hard); hardImg.enabled = hard > 0.001f; } }
        public float Shown => shown;
        public float Danger { get; set; }
        public bool Instant { get; set; }
        public float GhostDrain { get; set; } = 0.55f;
        public RectTransform Channel => channel;
        public Image PlateImage => plate;

        public Color FillColor
        {
            get => color;
            set { color = value; if (fill != null) fill.color = value; }
        }

        public static SlantBar Create(RectTransform rt, Color fillColor, float slant = HudKit.Slant, int ticks = 0, Color? ghostColor = null,
            float inset = 4f, Color? plateColor = null)
        {
            var b = rt.gameObject.AddComponent<SlantBar>();
            b.Build(rt, fillColor, slant, ticks, ghostColor ?? new Color(1f, 0.93f, 0.82f, 0.85f), inset, plateColor ?? new Color(0.02f, 0.02f, 0.025f, 0.66f));
            return b;
        }

        void Build(RectTransform rt, Color fillColor, float slant, int ticks, Color ghostColor, float inset, Color plateColor)
        {
            root = rt;
            this.slant = slant;
            color = fillColor;
            plate = HudKit.Plate(rt, "Plate", UIKit.Stretch("Plate", rt), plateColor, slant, rt);

            channel = UIKit.Stretch("Channel", rt);
            channel.offsetMin = new Vector2(inset, inset);
            channel.offsetMax = new Vector2(-inset, -inset);

            ghostRt = HudKit.Span(channel, "Ghost");
            ghostImg = HudKit.Plate(ghostRt, "Img", UIKit.Stretch("Img", ghostRt), ghostColor, slant, rt);
            fillRt = HudKit.Span(channel, "Fill");
            fill = HudKit.Plate(fillRt, "Img", UIKit.Stretch("Img", fillRt), fillColor, slant, rt);
            grad = fill.gameObject.AddComponent<VerticalGradient>();
            grad.top = Color.white;
            grad.bottom = new Color(0.62f, 0.6f, 0.6f);
            // fio de brilho no terço de cima do preenchimento
            var shineRt = UIKit.Rect("Shine", fillRt, new Vector2(0f, 0.62f), new Vector2(1f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            shine = HudKit.Plate(shineRt, "Shine", shineRt, new Color(1f, 1f, 1f, 0.2f), slant, rt);
            hardRt = HudKit.SpanRight(channel, "Hard");
            hardImg = HudKit.Plate(hardRt, "Img", UIKit.Stretch("Img", hardRt), new Color(0.32f, 0.3f, 0.3f, 0.9f), slant, rt);
            hardImg.sprite = UIKit.Stripes;
            hardImg.type = Image.Type.Tiled;
            hardImg.enabled = false;
            HudKit.SetSpanRight(hardRt, 1f);
            flashRt = HudKit.Span(channel, "Flash");
            flash = HudKit.Plate(flashRt, "Img", UIKit.Stretch("Img", flashRt), new Color(1f, 1f, 1f, 0f), slant, rt);
            for (int i = 1; i < ticks; i++)
            {
                float u = i / (float)ticks;
                HudKit.Plate(channel, "Tick" + i, UIKit.Rect("Tick" + i, channel, new Vector2(u, 0f), new Vector2(u, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 0f)),
                    new Color(0f, 0f, 0f, 0.5f), slant, rt);
            }
            // fio claro no alto da placa (a borda de cima, deslocada pela inclinação)
            HudKit.Plate(rt, "Rim", UIKit.Rect("Rim", rt, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f)),
                new Color(1f, 1f, 1f, 0.28f), slant, rt);
            Snap(1f);
        }

        public void Flash(float k = 1f) => flashT = Mathf.Max(flashT, Mathf.Clamp01(k));

        /// <summary>Pula para o valor sem animar.</summary>
        public void Snap(float v)
        {
            target = shown = ghost = Mathf.Clamp01(v);
            Apply();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            float before = shown;
            shown = Instant ? target : Mathf.Lerp(shown, target, 1f - Mathf.Exp(-14f * dt));
            if (Mathf.Abs(shown - target) < 0.0005f) shown = target;
            if (shown < before - 0.004f) ghostHold = 0.45f;
            ghostHold -= dt;
            if (ghost < shown) ghost = shown;
            else if (ghostHold <= 0f) ghost = Mathf.MoveTowards(ghost, shown, dt * GhostDrain);
            flashT = Mathf.MoveTowards(flashT, 0f, dt * 4f);
            float beat = Danger > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 8f)), 6f) * Danger : 0f;
            flash.color = new Color(1f, 1f, 1f, Mathf.Max(flashT * 0.75f, beat * 0.4f));
            Apply();
        }

        void Apply()
        {
            HudKit.SetSpan(fillRt, shown);
            HudKit.SetSpan(flashRt, shown);
            HudKit.SetSpan(ghostRt, ghost);
            ghostImg.enabled = ghost > shown + 0.002f;
        }
    }
}
