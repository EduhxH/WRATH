using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;

namespace Wrath.UI
{
    /// <summary>
    /// Peças de aviso usadas pelas HUDs de cada ato, na mesma linguagem dos menus e da HUD:
    /// - HintPlate: dica de controle numa pincelada de tinta preta, com as teclas desenhadas no meio do texto;
    /// - InkPop: aviso curto e grande ("CLOSE CALL", "CHECKPOINT") sobre uma pincelada;
    /// - HudWidgets.KeyCap: tampinha de tecla grande (QTE, agarrar), que vira o botão do gamepad quando ele é o
    ///   aparelho em uso.
    /// Marcação das teclas no texto: [TECLADO|GAMEPAD], por exemplo "[SHIFT|RB]  GRAB" ou "[A D|LS]  CHANGE LANE"
    /// (espaço separa teclas que aparecem juntas; sem a parte do gamepad, vale a do teclado).
    /// </summary>
    public static class HudWidgets
    {
        /// <summary>
        /// Tampinha de tecla que ocupa o RectTransform: clara, cantos arredondados, nome escuro. Com o gamepad, mostra
        /// 'pad' (A/B/X/Y viram círculos). Devolve o componente que troca sozinho.
        /// </summary>
        public static KeyCapSwap KeyCap(RectTransform rt, string key, int size, string pad = null)
        {
            var k = rt.gameObject.AddComponent<KeyCapSwap>();
            k.Init(key, pad, size);
            return k;
        }

        /// <summary>Partes de um texto com marcação de teclas: (texto, false) ou (teclas, true).</summary>
        public static List<(string text, bool key)> Parse(string markup, bool pad)
        {
            var parts = new List<(string, bool)>();
            int i = 0;
            while (i < markup.Length)
            {
                int open = markup.IndexOf('[', i);
                if (open < 0) { parts.Add((markup.Substring(i), false)); break; }
                if (open > i) parts.Add((markup.Substring(i, open - i), false));
                int close = markup.IndexOf(']', open + 1);
                if (close < 0) { parts.Add((markup.Substring(open), false)); break; }
                string inner = markup.Substring(open + 1, close - open - 1);
                int bar = inner.IndexOf('|');
                string kb = bar >= 0 ? inner.Substring(0, bar) : inner;
                string gp = bar >= 0 ? inner.Substring(bar + 1) : kb;
                parts.Add((pad ? gp : kb, true));
                i = close + 1;
            }
            return parts;
        }

        /// <summary>
        /// Monta uma linha de texto com teclas (marcação [KB|PAD]) dentro de 'row', a partir de x = 0, centrada na
        /// altura. Devolve a largura total.
        /// </summary>
        public static float BuildLine(RectTransform row, string markup, int size, Color color, bool pad, Face face = Face.Condensed)
        {
            float x = 0f;
            float capH = Mathf.Round(size * (face == Face.Display ? 0.95f : 1.28f));
            float spacing = face == Face.Display ? size * 0.04f : 1f;
            foreach (var (text, key) in Parse(markup ?? "", pad))
            {
                if (key)
                {
                    foreach (var k in text.Split(' '))
                    {
                        if (k.Length == 0) continue;
                        var cap = UIKit.KeyGlyph(row, k, x, 0f, capH);
                        x += cap.sizeDelta.x + 5f;
                    }
                    x += 3f;
                    continue;
                }
                if (text.Trim().Length == 0) { x += size * 0.35f * text.Length; continue; }
                var lbl = UIKit.Label(UIKit.Rect("Text", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(10f, size * 1.3f)),
                    text, size, TextAnchor.MiddleLeft, color, face, spacing, true);
                float w = lbl.preferredWidth + Mathf.Max(0, text.Length - 1) * spacing;
                lbl.rectTransform.sizeDelta = new Vector2(w + 2f, size * 1.3f);
                x += w;
            }
            return x;
        }
    }

    /// <summary>
    /// Linha de texto com teclas desenhadas (marcação [KB|PAD]), centrada no RectTransform; refaz as teclas quando o
    /// jogador troca de aparelho. Width = largura da linha montada.
    /// </summary>
    public class KeyLine : MonoBehaviour
    {
        string markup = "";
        int size;
        Color color;
        Face face;
        bool builtPad, built;
        RectTransform line;

        public float Width { get; private set; }

        public static KeyLine Create(RectTransform rt, string markup, int size, Color color, Face face = Face.Condensed)
        {
            var k = rt.gameObject.AddComponent<KeyLine>();
            k.size = size;
            k.color = color;
            k.face = face;
            k.Set(markup);
            return k;
        }

        public void Set(string text)
        {
            text = text ?? "";
            if (built && text == markup) return;
            markup = text;
            Rebuild();
        }

        void Update()
        {
            if (!built || InputGlyphs.Gamepad != builtPad) Rebuild();
        }

        void Rebuild()
        {
            built = true;
            builtPad = InputGlyphs.Gamepad;
            if (line != null) Destroy(line.gameObject);
            var rt = (RectTransform)transform;
            float h = rt.rect.height > 1f ? rt.rect.height : size * 1.4f;
            line = UIKit.Rect("Line", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, h));
            var inner = UIKit.Rect("Inner", line, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, h));
            Width = HudWidgets.BuildLine(inner, markup, size, color, builtPad, face);
            line.sizeDelta = new Vector2(Width, h);
            inner.sizeDelta = new Vector2(Width, h);
        }
    }

    /// <summary>Tampinha de tecla que mostra a tecla do teclado ou o botão do gamepad, conforme o último aparelho usado.</summary>
    public class KeyCapSwap : MonoBehaviour
    {
        string key, pad;
        int size;
        bool builtPad, built;
        RectTransform shown;

        public void Init(string key, string pad, int size)
        {
            this.key = key;
            this.pad = string.IsNullOrEmpty(pad) ? key : pad;
            this.size = size;
            Rebuild();
        }

        void Update()
        {
            if (!built || InputGlyphs.Gamepad != builtPad) Rebuild();
        }

        void Rebuild()
        {
            built = true;
            builtPad = InputGlyphs.Gamepad;
            if (shown != null) Destroy(shown.gameObject);
            var rt = (RectTransform)transform;
            string k = builtPad ? pad : key;
            float h = rt.rect.height > 1f ? rt.rect.height : size * 1.6f;
            shown = UIKit.Rect("Glyph", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, h));
            var cap = UIKit.KeyGlyph(shown, k, 0f, 0f, h);
            shown.sizeDelta = new Vector2(cap.sizeDelta.x, h);
            cap.anchorMin = cap.anchorMax = new Vector2(0f, 0.5f);
            cap.anchoredPosition = Vector2.zero;
        }
    }

    /// <summary>
    /// Dica de controle: pincelada de tinta preta com o texto e as teclas (marcação [KB|PAD]); a pincelada pinta da
    /// esquerda para a direita e o texto entra deslizando. Refaz as teclas quando o jogador troca de aparelho.
    /// </summary>
    public class HintPlate : MonoBehaviour
    {
        RectTransform box, mask, stroke, row;
        CanvasGroup rowGroup;
        string markup = "";
        int size;
        bool builtPad;
        float shownAt = -10f, width = 400f;

        public static HintPlate Create(RectTransform rt, int size = 26)
        {
            var p = rt.gameObject.AddComponent<HintPlate>();
            p.size = size;
            p.Build(rt);
            return p;
        }

        void Build(RectTransform rt)
        {
            float h = Mathf.Round(size * 2.6f);
            box = UIKit.Rect("Box", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, h));
            mask = UIKit.Rect("Mask", box, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            mask.gameObject.AddComponent<RectMask2D>();
            stroke = UIKit.Rect("Stroke", mask, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            UIKit.Raw(stroke, "Ink", UIKit.InkTexture(1000, 130, UIKit.InkShape.Stroke, 23), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.92f));
            row = UIKit.Rect("Row", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, h));
            rowGroup = row.gameObject.AddComponent<CanvasGroup>();
            rowGroup.blocksRaycasts = false;
        }

        public void SetText(string text)
        {
            markup = text ?? "";
            Rebuild();
            shownAt = Time.unscaledTime;
        }

        void Rebuild()
        {
            builtPad = InputGlyphs.Gamepad;
            for (int i = row.childCount - 1; i >= 0; i--) Destroy(row.GetChild(i).gameObject);
            var line = UIKit.Rect("Line", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, row.sizeDelta.y));
            float w = HudWidgets.BuildLine(line, markup, size, UIKit.White, builtPad);
            line.sizeDelta = new Vector2(w, row.sizeDelta.y);
            row.sizeDelta = new Vector2(w, row.sizeDelta.y);
            width = w + size * 6f;
            box.sizeDelta = new Vector2(width, box.sizeDelta.y);
            stroke.sizeDelta = new Vector2(width, 0f);
        }

        void Update()
        {
            if (InputGlyphs.Gamepad != builtPad && markup.Length > 0) Rebuild();
            float k = Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.26f);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            mask.sizeDelta = new Vector2(width * e, 0f);
            float tk = Mathf.Clamp01((Time.unscaledTime - shownAt - 0.08f) / 0.24f);
            float te = 1f - (1f - tk) * (1f - tk);
            rowGroup.alpha = te;
            row.anchoredPosition = new Vector2((1f - te) * -16f, 0f);
        }
    }

    /// <summary>
    /// Aviso curto e grande sobre uma pincelada de tinta (Bebas): a pincelada pinta da esquerda, as letras acendem
    /// (UIKit.TitleIn) e tudo some com um fade no fim. Show(texto, cor, segundos).
    /// </summary>
    public class InkPop : MonoBehaviour
    {
        RectTransform box, mask, stroke;
        CanvasGroup group;
        Text label;
        float shownAt = -10f, until, duration = 1f, width = 600f;
        int size;
        // aviso que chegou com o cartão de título na tela: espera ele sair (no mesmo lugar, um de cada vez)
        string pendingText;
        Color pendingColor;
        float pendingSeconds, pendingAt;

        public static InkPop Create(RectTransform rt, int size = 60)
        {
            var p = rt.gameObject.AddComponent<InkPop>();
            p.size = size;
            p.Build(rt);
            return p;
        }

        void Build(RectTransform rt)
        {
            group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            float h = Mathf.Round(size * 1.9f);
            box = UIKit.Rect("Box", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, h));
            mask = UIKit.Rect("Mask", box, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            mask.gameObject.AddComponent<RectMask2D>();
            stroke = UIKit.Rect("Stroke", mask, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            UIKit.Raw(stroke, "Ink", UIKit.InkTexture(1000, 190, UIKit.InkShape.Stroke, 41), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.9f));
            label = UIKit.Label(UIKit.Stretch("Text", box), "", size, TextAnchor.MiddleCenter, Color.white, Face.Display, size * 0.06f, false, true);
            var sh = label.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
            sh.effectDistance = new Vector2(3f, -3f);
            UIKit.TitleIn(label.GetComponent<AnimatedText>()).revealDuration = 0.3f;
        }

        public void Show(string text, Color color, float seconds)
        {
            var hud = WrathHUD.Instance;
            if (hud != null && hud.BigMessageActive)
            {
                pendingText = text;
                pendingColor = color;
                pendingSeconds = seconds;
                pendingAt = Time.unscaledTime;
                return;
            }
            pendingText = null;
            label.text = (text ?? "").ToUpperInvariant();
            label.color = color;
            label.GetComponent<AnimatedText>().Restart(0.05f);
            width = label.preferredWidth + Mathf.Max(0, label.text.Length - 1) * size * 0.06f + size * 3.2f;
            box.sizeDelta = new Vector2(width, box.sizeDelta.y);
            stroke.sizeDelta = new Vector2(width, 0f);
            shownAt = Time.unscaledTime;
            duration = Mathf.Max(0.3f, seconds);
            until = shownAt + duration;
            group.alpha = 1f;
            box.localScale = Vector3.one * 1.12f;
        }

        void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (pendingText != null)
            {
                var hud = WrathHUD.Instance;
                if (now - pendingAt > 5f) pendingText = null;   // velho demais: já não diz nada
                else if (hud == null || !hud.BigMessageActive) Show(pendingText, pendingColor, pendingSeconds);
            }
            float left = until - now;
            group.alpha = left > 0f ? Mathf.Clamp01(left / Mathf.Min(0.3f, duration)) : 0f;
            if (group.alpha <= 0f) return;
            float k = Mathf.Clamp01((now - shownAt) / 0.2f);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            mask.sizeDelta = new Vector2(width * e, 0f);
            box.localScale = Vector3.Lerp(box.localScale, Vector3.one, 1f - Mathf.Exp(-16f * dt));
        }
    }

    // =========================================================================
    // Legendas (a mesma faixa na HUD e fora dela)
    // =========================================================================

    /// <summary>
    /// Legenda das falas: nome do falante em caixa alta espaçada (dourado para o Guia, vermelho para o resto),
    /// a fala em Barlow logo abaixo (até 2 linhas) e uma faixa escura que acompanha o tamanho do texto.
    /// Fica embaixo, no meio, entre a vida e a arma; as dicas dos atos ficam logo acima.
    /// </summary>
    public class SubtitleView : MonoBehaviour
    {
        public static readonly Color GuideColor = new Color(0.98f, 0.8f, 0.48f);
        public static readonly Color VoiceColor = new Color(1f, 0.32f, 0.3f);

        Text speaker, line, hint;
        CanvasGroup group;
        RectTransform band;
        float until;

        public bool Visible => Time.unscaledTime < until;

        public static SubtitleView Create(RectTransform parent)
        {
            var sub = UIKit.Rect("Subtitles", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(900f, 120f));
            var v = sub.gameObject.AddComponent<SubtitleView>();
            v.group = sub.gameObject.AddComponent<CanvasGroup>();
            v.group.blocksRaycasts = false;
            v.group.interactable = false;
            v.band = UIKit.Rect("Band", sub, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1140f, 170f));
            UIKit.Image(v.band, "Img", new Color(0f, 0f, 0f, 0.7f), null, UIKit.FadeBand);
            v.speaker = UIKit.Label(UIKit.Rect("Speaker", sub, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 28f)),
                "", 21, TextAnchor.MiddleCenter, VoiceColor, Face.Bold, 4f, true);
            // contorno escuro: o nome (vermelho ou dourado) lê até na borda clara da faixa, sobre o branco do Ato 4
            var edge = v.speaker.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0f, 0f, 0f, 0.6f);
            edge.effectDistance = new Vector2(1.2f, -1.2f);
            v.line = UIKit.Label(UIKit.Rect("Line", sub, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(0f, 84f)),
                "", 31, TextAnchor.UpperCenter, Color.white, Face.Body, 0f, true);
            v.line.horizontalOverflow = HorizontalWrapMode.Wrap;   // falas longas quebram em 2 linhas
            v.hint = UIKit.Label(UIKit.Rect("Hint", sub, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(0f, 22f)),
                "THE TONGUE OF ANGELS  ·  YOU CANNOT UNDERSTAND IT", 15, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.5f), Face.Bold, 3f, true);
            v.group.alpha = 0f;
            return v;
        }

        public void Show(string who, string text, float seconds)
        {
            text = text ?? "";
            speaker.text = (who ?? "").ToUpperInvariant();
            speaker.color = who == VoiceLines.Guide ? GuideColor : VoiceColor;
            line.text = text;
            // "a língua dos anjos" só sob a glossolalia (letras gregas); as falas gravadas são em inglês
            hint.enabled = text.Length > 0 && text[0] >= '\u0391' && text[0] <= '\u03A9';
            until = Time.unscaledTime + seconds;
            // a faixa escura acompanha o tamanho da fala
            float w = Mathf.Clamp(Mathf.Min(900f, Mathf.Max(line.preferredWidth, speaker.preferredWidth)) + 280f, 600f, 1180f);
            band.sizeDelta = new Vector2(w, line.preferredHeight > 50f ? 196f : 164f);   // o nome do falante fica dentro da parte escura
        }

        /// <summary>Some na hora (uma tela cheia vai entrar por cima).</summary>
        public void Hide()
        {
            until = 0f;
            group.alpha = 0f;
        }

        void Update() => group.alpha = Mathf.MoveTowards(group.alpha, Visible ? 1f : 0f, Time.unscaledDeltaTime * 4f);
    }
}
