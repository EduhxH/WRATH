using UnityEngine;
using UnityEngine.UI;

namespace Wrath.UI
{
    /// <summary>
    /// Peças da interface gótica usadas pelas HUDs de cada ato (arte em GothicArt):
    /// - GothicMeter: barra de progresso num tubo de metal (gema à esquerda, ponta de lâmina, vidro marcado);
    /// - GothicPlaque: placa de metal para dicas e avisos, que se ajusta ao tamanho do texto;
    /// - GothicUI.KeyCap: tecla de ferro com a letra gótica.
    /// </summary>
    public static class GothicUI
    {
        /// <summary>Tecla de ferro (moldura com filete de bronze) com o nome em letra gótica.</summary>
        public static Image KeyCap(RectTransform rt, string label, int size)
        {
            var cap = UIKit.Image(rt, "Cap", Color.white, UIKit.Stretch("Cap", rt), GothicArt.Frame, true);
            UIKit.Text(UIKit.Stretch("Label", rt), label, size, TextAnchor.MiddleCenter, UIKit.Bone, true);
            return cap;
        }

        /// <summary>Camada que vai de 0 até a fração 'to' do pai (a largura muda pelas âncoras).</summary>
        public static RectTransform Span(Transform parent, string name) =>
            UIKit.Rect(name, parent, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        public static void SetSpan(RectTransform rt, float to)
        {
            var max = new Vector2(Mathf.Clamp01(to), 1f);
            if (rt.anchorMax == max) return;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// Barra de progresso gótica: tubo de metal (GothicArt.Rail) com a gema na ponta esquerda, ponta de lâmina na
    /// direita, encaixe escuro com o preenchimento de vidro tingido e marcas. Anima sozinha: o valor mostrado corre
    /// até o alvo, uma queda deixa um rastro laranja que escoa, Flash() pisca branco, Danger faz o brilho pulsar.
    /// O RectTransform passado deve ter tamanho fixo (âncoras iguais).
    /// </summary>
    public class GothicMeter : MonoBehaviour
    {
        static readonly Color LostColor = new Color(1f, 0.55f, 0.15f);

        RectTransform fillRt, ghostRt, flashRt, tipRt;
        Image fill, flash, glow, tip, gem;
        float target, shown, ghost, ghostHold, flashT;
        Color color;

        /// <summary>Valor alvo (0..1).</summary>
        public float Value { get => target; set => target = Mathf.Clamp01(value); }
        /// <summary>0..1: o brilho carmesim em volta pulsa (perigo).</summary>
        public float Danger { get; set; }
        /// <summary>Sem suavização (o valor mostrado é sempre o alvo).</summary>
        public bool Instant { get; set; }
        public Image Gem => gem;

        public Color FillColor
        {
            get => color;
            set { color = value; if (fill != null) fill.color = value; }
        }

        public static GothicMeter Create(RectTransform rt, Color fillColor, int marks = 10, bool showGem = true, bool bladeRight = true, bool bladeLeft = false)
        {
            var m = rt.gameObject.AddComponent<GothicMeter>();
            m.Build(rt, fillColor, marks, showGem, bladeRight, bladeLeft);
            return m;
        }

        void Build(RectTransform rt, Color fillColor, int marks, bool showGem, bool bladeRight, bool bladeLeft)
        {
            float h = rt.sizeDelta.y;
            color = fillColor;
            glow = UIKit.Image(rt, "Glow", new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, 0f), null, UIKit.GlowSprite, true);
            glow.rectTransform.offsetMin = new Vector2(-24f, -24f);
            glow.rectTransform.offsetMax = new Vector2(24f, 24f);
            if (bladeLeft)
            {
                var bl = UIKit.Image(rt, "BladeL", Color.white, UIKit.Rect("BladeL", rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(h * 1.8f, h * 1.05f)), GothicArt.Blade);
                bl.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            }
            if (bladeRight)
                UIKit.Image(rt, "BladeR", Color.white, UIKit.Rect("BladeR", rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-12f, 0f), new Vector2(h * 1.8f, h * 1.05f)), GothicArt.Blade);
            UIKit.Image(rt, "Rail", Color.white, null, GothicArt.Rail, true);

            // canal das células (mesma proporção do tubo: linhas 10..38 de 48)
            var channel = UIKit.Stretch("Channel", rt);
            channel.offsetMin = new Vector2(showGem ? h * 0.62f : 14f, h * 10f / 48f);
            channel.offsetMax = new Vector2(-14f, -h * 10f / 48f);
            channel.gameObject.AddComponent<RectMask2D>();
            UIKit.Image(channel, "Slot", Color.white, null, GothicArt.CellSlot, true);
            ghostRt = GothicUI.Span(channel, "Lost");
            Inset(UIKit.Image(ghostRt, "Img", LostColor, null, GothicArt.CellFill));
            fillRt = GothicUI.Span(channel, "Fill");
            fill = UIKit.Image(fillRt, "Img", fillColor, null, GothicArt.CellFill);
            Inset(fill);
            flashRt = GothicUI.Span(channel, "Flash");
            flash = UIKit.Image(flashRt, "Img", new Color(1f, 1f, 1f, 0f));
            Inset(flash);
            for (int i = 1; i < marks; i++)
                UIKit.Image(channel, "Mark" + i, new Color(0f, 0f, 0f, 0.55f),
                    UIKit.Rect("Mark" + i, channel, new Vector2(i / (float)marks, 0f), new Vector2(i / (float)marks, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 0f)));
            tipRt = UIKit.Rect("Tip", channel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h * 1.2f, h * 1.2f));
            tip = UIKit.Image(tipRt, "Img", new Color(1f, 0.9f, 0.8f, 0f), null, UIKit.SoftDot);

            if (showGem)
                gem = UIKit.Image(rt, "Gem", Color.white, UIKit.Rect("Gem", rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(h * 0.32f, 0f), new Vector2(h * 0.72f, h * 0.98f)), GothicArt.Gem);
        }

        static void Inset(Image img)
        {
            img.rectTransform.offsetMin = new Vector2(2f, 2f);
            img.rectTransform.offsetMax = new Vector2(-2f, -2f);
        }

        /// <summary>Pisca o preenchimento de branco (golpe, carga completa).</summary>
        public void Flash() => flashT = 1f;

        /// <summary>Pula para o valor sem animar (começo de cena).</summary>
        public void Snap(float v)
        {
            target = shown = ghost = Mathf.Clamp01(v);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            float before = shown;
            shown = Instant ? target : Mathf.Lerp(shown, target, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(shown - target) < 0.0005f) shown = target;
            if (shown < before - 0.01f) ghostHold = 0.4f;
            ghostHold -= dt;
            if (ghost < shown) ghost = shown;
            else if (ghostHold <= 0f) ghost = Mathf.MoveTowards(ghost, shown, dt * 0.5f);

            GothicUI.SetSpan(fillRt, shown);
            GothicUI.SetSpan(ghostRt, ghost);
            GothicUI.SetSpan(flashRt, shown);
            flashT = Mathf.MoveTowards(flashT, 0f, dt * 4f);
            float beat = Danger > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 9f)), 4f) * Danger : 0f;
            flash.color = new Color(1f, 1f, 1f, Mathf.Max(flashT * 0.7f, beat * 0.35f));
            tipRt.anchorMin = tipRt.anchorMax = new Vector2(shown, 0.5f);
            tip.color = new Color(1f, 0.9f, 0.8f, shown > 0.01f && shown < 0.995f ? 0.55f + 0.2f * Mathf.Sin(t * 6f) : 0f);
            glow.color = new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, 0.1f + 0.55f * beat + 0.35f * flashT);
            if (gem != null) gem.rectTransform.localScale = Vector3.one * (1f + 0.15f * beat + 0.2f * flashT);
        }
    }

    /// <summary>
    /// Placa de metal para dicas e avisos: o tubo (GothicArt.Rail) atrás do texto, a gema na ponta esquerda e a ponta
    /// de lâmina na direita; a largura acompanha o texto. As letras entram cortando da direita (UIKit.SlashIn).
    /// </summary>
    public class GothicPlaque : MonoBehaviour
    {
        RectTransform plate;
        Text label;
        AnimatedText anim;

        public Text Label => label;

        public static GothicPlaque Create(RectTransform rt, int size, Color color, float plateHeight = 50f)
        {
            var p = rt.gameObject.AddComponent<GothicPlaque>();
            p.Build(rt, size, color, plateHeight);
            return p;
        }

        void Build(RectTransform rt, int size, Color color, float ph)
        {
            plate = UIKit.Rect("Plate", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, ph));
            var glow = UIKit.Image(plate, "Glow", new Color(0f, 0f, 0f, 0.55f), null, UIKit.GlowSprite, true);
            glow.rectTransform.offsetMin = new Vector2(-30f, -30f);
            glow.rectTransform.offsetMax = new Vector2(30f, 30f);
            UIKit.Image(plate, "Rail", new Color(1f, 1f, 1f, 0.95f), null, GothicArt.Rail, true);
            UIKit.Image(plate, "Blade", Color.white, UIKit.Rect("Blade", plate, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-12f, 0f), new Vector2(ph * 1.75f, ph * 0.95f)), GothicArt.Blade);
            UIKit.Image(plate, "Gem", Color.white, UIKit.Rect("Gem", plate, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(ph * 0.72f, ph * 0.98f)), GothicArt.Gem);
            label = UIKit.Text(UIKit.Stretch("Label", rt), "", size, TextAnchor.MiddleCenter, color, true, true);
            anim = UIKit.SlashIn(label.GetComponent<AnimatedText>());
            anim.revealSlide = 40f;
            anim.revealStagger = 0.015f;
        }

        public void SetText(string text)
        {
            label.text = text;
            plate.sizeDelta = new Vector2(label.preferredWidth + 130f, plate.sizeDelta.y);
            anim.Restart();
        }
    }
}
