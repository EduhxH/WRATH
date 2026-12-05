using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Wrath.UI
{
    /// <summary>
    /// Kit de UI gerado por código (uGUI). Estética gótica (GothicArt): molduras de ferro com filete de bronze,
    /// botões com placa de metal, gema e ponta de lâmina, letras animadas no estilo dos jogos de ação estilosos
    /// (letras que chegam de lado com clarão, títulos que se fecham) e controles "&lt; valor &gt;".
    /// Fonte do jogo inteiro: Cloister Black (Resources/Fonts/CloisterBlack.ttf, licença 1001Fonts FFC); sem ela,
    /// volta à fonte padrão. Blackletter em CAIXA ALTA fica ilegível, então GothicText deixa as palavras em
    /// maiúsculas como "Título" (siglas e numerais romanos ficam como estão: ver Smart).
    /// Paleta do inferno: osso, carmesim e brasa. Funciona com mouse, teclado (setas/Enter) e gamepad (D-pad/A).
    /// </summary>
    public static class UIKit
    {
        // ---- paleta ----
        public static readonly Color Bone = new Color(0.93f, 0.89f, 0.84f);
        public static readonly Color Blood = new Color(0.72f, 0.04f, 0.05f);
        public static readonly Color Crimson = new Color(1f, 0.16f, 0.1f);
        public static readonly Color Ember = new Color(1f, 0.45f, 0.22f);
        public static readonly Color Ash = new Color(0.93f, 0.89f, 0.84f, 0.6f);
        public static readonly Color Faint = new Color(0.93f, 0.89f, 0.84f, 0.35f);
        public static readonly Color PanelIdle = new Color(0.32f, 0.05f, 0.05f, 0.78f);
        public static readonly Color PanelHover = new Color(0.75f, 0.12f, 0.08f, 0.92f);
        public static readonly Color GlassBg = new Color(0.16f, 0.025f, 0.03f, 0.82f);
        public static readonly Color TextGlow = new Color(0.9f, 0.08f, 0.05f, 0.45f);

        static Font font;
        static bool gothic;

        /// <summary>Fonte do jogo: a gótica (Resources/Fonts/CloisterBlack) ou, sem ela, a padrão da Unity.</summary>
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = Resources.Load<Font>("Fonts/CloisterBlack");
                gothic = font != null;
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>A fonte gótica está em uso (os textos trocam CAIXA ALTA por "Título" e ficam um pouco maiores).</summary>
        public static bool Gothic { get { var _ = Font; return gothic; } }

        /// <summary>Tamanho ajustado à fonte: a gótica tem o olho da letra menor.</summary>
        public static int Size(int size) => Gothic ? Mathf.RoundToInt(size * 1.12f) : size;

        static readonly HashSet<string> KeepCaps = new HashSet<string>
        {
            "WASD", "ESC", "FPS", "FOV", "LB", "RB", "LT", "RT", "HP", "HUD", "UI", "OK", "AI", "RMB", "LMB", "MMB", "QTE",
            "II", "III", "IV", "VI", "VII", "VIII", "IX", "XI", "XII",
        };
        static readonly HashSet<string> SmallWords = new HashSet<string>
        {
            "OR", "OF", "THE", "TO", "AN", "AND", "IN", "ON", "AT", "FOR", "BY", "IS", "IT", "AS", "YOUR",
        };
        static readonly List<int> visible = new List<int>();

        /// <summary>
        /// Com a fonte gótica, palavras em CAIXA ALTA viram "Título" ("TITLE SCREEN" → "Title Screen",
        /// "ADAPT OR DIE" → "Adapt or Die"). Siglas (WASD, LB...), numerais romanos e letras sozinhas ficam;
        /// tags de rich text são puladas (uma palavra pode atravessar uma tag). Texto já misto não muda.
        /// </summary>
        public static string Smart(string s)
        {
            if (string.IsNullOrEmpty(s) || !Gothic) return s;
            bool any = false;
            for (int i = 0; i + 1 < s.Length; i++)
                if (char.IsUpper(s[i]) && char.IsUpper(s[i + 1])) { any = true; break; }
            if (!any) return s;

            visible.Clear();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '<')
                {
                    int close = s.IndexOf('>', i);
                    if (close > i && close - i < 40 && i + 1 < s.Length && (char.IsLetter(s[i + 1]) || s[i + 1] == '/')) { i = close; continue; }
                }
                visible.Add(i);
            }
            var chars = s.ToCharArray();
            bool firstWord = true;
            int w = 0;
            var sb = new System.Text.StringBuilder(16);
            while (w < visible.Count)
            {
                char c = s[visible[w]];
                if (!char.IsLetter(c)) { w++; continue; }
                int start = w;
                sb.Clear();
                while (w < visible.Count && (char.IsLetter(s[visible[w]]) || (s[visible[w]] == '\'' && w + 1 < visible.Count && char.IsLetter(s[visible[w + 1]]))))
                    sb.Append(s[visible[w++]]);
                string word = sb.ToString();
                bool upper = word.Length >= 2;
                foreach (char ch in word) if (char.IsLetter(ch) && !char.IsUpper(ch)) { upper = false; break; }
                if (upper && !KeepCaps.Contains(word))
                {
                    bool lower = !firstWord && SmallWords.Contains(word);
                    for (int k = start; k < w; k++)
                    {
                        int at = visible[k];
                        chars[at] = (k == start && !lower) ? char.ToUpperInvariant(s[at]) : char.ToLowerInvariant(s[at]);
                    }
                }
                firstWord = false;
            }
            return new string(chars);
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        // =====================================================================
        // Layout
        // =====================================================================

        public static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            var rt = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static RectTransform TopLeft(Transform parent, string name, float x, float y, float w, float h) =>
            Rect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));

        public static RectTransform TopRight(Transform parent, string name, float x, float y, float w, float h) =>
            Rect(name, parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-x, -y), new Vector2(w, h));

        public static Image Image(Transform parent, string name, Color color, RectTransform rt = null, Sprite sprite = null, bool sliced = false)
        {
            if (rt == null) rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            }
            return img;
        }

        /// <summary>Painel de vidro com borda brilhante (e brilho externo opcional).</summary>
        /// <summary>Painel: moldura de ferro com filete de bronze e miolo escuro (GothicArt.Frame), com brilho carmesim opcional.</summary>
        public static Image Glass(Transform parent, string name, RectTransform rt, Color tint, float glow = 0f)
        {
            if (glow > 0f)
            {
                var g = Image(parent, name + "Glow", new Color(Crimson.r, Crimson.g, Crimson.b, glow), Expand(rt, name + "Glow", 26f), GlowSprite, true);
                g.transform.SetSiblingIndex(rt.GetSiblingIndex());
            }
            return Image(parent, name, new Color(1f, 1f, 1f, Mathf.Max(0.85f, tint.a)), rt, GothicArt.Frame, true);
        }

        static RectTransform Expand(RectTransform target, string name, float by)
        {
            var rt = Rect(name, target.parent, target.anchorMin, target.anchorMax, target.pivot, target.anchoredPosition, target.sizeDelta + Vector2.one * by * 2f);
            if (target.anchorMin != target.anchorMax)
            {
                rt.offsetMin = target.offsetMin - Vector2.one * by;
                rt.offsetMax = target.offsetMax + Vector2.one * by;
            }
            else
            {
                Vector2 p = target.pivot;
                rt.anchoredPosition = target.anchoredPosition + new Vector2((p.x - 0.5f) * 2f * by, (p.y - 0.5f) * 2f * by);
            }
            return rt;
        }

        // =====================================================================
        // Texto
        // =====================================================================

        /// <summary>Texto grosso com contorno escuro e brilho carmesim. animated = letras animadas (AnimatedText).</summary>
        public static Text Text(RectTransform rt, string text, int size, TextAnchor anchor, Color color, bool glow = true, bool animated = false)
        {
            var t = rt.gameObject.AddComponent<GothicText>();
            t.font = Font;
            t.text = text;
            t.fontSize = Size(size);
            t.fontStyle = Gothic ? FontStyle.Normal : FontStyle.Bold;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            // a animação vem ANTES dos contornos: eles copiam as letras já animadas
            if (animated) rt.gameObject.AddComponent<AnimatedText>();
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            if (glow)
            {
                var g = rt.gameObject.AddComponent<Outline>();
                g.effectColor = TextGlow;
                g.effectDistance = new Vector2(Mathf.Max(2f, size * 0.05f), Mathf.Max(2f, size * 0.05f));
            }
            return t;
        }

        public static Text Paragraph(RectTransform rt, string text, int size, TextAnchor anchor, Color color)
        {
            var t = Text(rt, text, size, anchor, color, false);
            t.fontStyle = FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        /// <summary>Deixa um Text que já existe com letras animadas (põe o efeito antes dos contornos).</summary>
        public static AnimatedText Animate(Text t)
        {
            var existing = t.GetComponent<AnimatedText>();
            if (existing != null) return existing;
            var effects = new List<(Type type, Color color, Vector2 dist)>();
            foreach (var s in t.GetComponents<Shadow>())
            {
                effects.Add((s.GetType(), s.effectColor, s.effectDistance));
                UnityEngine.Object.DestroyImmediate(s);
            }
            var a = t.gameObject.AddComponent<AnimatedText>();
            foreach (var e in effects)
            {
                var s = (Shadow)t.gameObject.AddComponent(e.type);
                s.effectColor = e.color;
                s.effectDistance = e.dist;
            }
            return a;
        }

        // =====================================================================
        // Botões
        // =====================================================================

        /// <summary>Botão de vidro brilhante (estilo da referência). Texto centralizado com letras animadas.</summary>
        public static Button GlowButton(RectTransform rt, string label, int size, UnityAction onClick, bool panel = true)
        {
            var body = Stretch("Body", rt);
            Image glow = null, plate = null;
            RectTransform shine = null;
            if (panel)
            {
                glow = Image(body, "Glow", new Color(Crimson.r, Crimson.g, Crimson.b, 0.1f), null, GlowSprite, true);
                glow.rectTransform.offsetMin = new Vector2(-26f, -26f);
                glow.rectTransform.offsetMax = new Vector2(26f, 26f);
                plate = Image(body, "Panel", PanelIdle, null, PanelSprite, true);
                var clip = Stretch("Clip", body, 3f);
                clip.gameObject.AddComponent<RectMask2D>();
                var sh = Image(clip, "Shine", new Color(1f, 0.85f, 0.75f, 0.35f),
                    Rect("Shine", clip, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-400f, 0f), new Vector2(140f, 0f)), ShineSprite);
                shine = sh.rectTransform;
            }
            var hit = plate != null ? plate : Image(body, "Hit", new Color(0f, 0f, 0f, 0f));
            hit.raycastTarget = true;
            var txt = Text(Stretch("Label", body), label, size, panel ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, Bone, true, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            if (onClick != null) b.onClick.AddListener(onClick);
            var fx = rt.gameObject.AddComponent<GlowButtonFx>();
            fx.Setup(body, glow, plate, shine, txt);
            return b;
        }

        /// <summary>
        /// Item de menu gótico (centralizado): sem foco é só o texto; no foco uma placa de metal cresce atrás dele,
        /// com a gema na ponta esquerda, a ponta de lâmina na direita e um brilho carmesim; as letras se afastam e
        /// clareiam. Clique pisca. "Fixed" (aba escolhida) deixa a placa meio acesa.
        /// </summary>
        public static Button BannerButton(RectTransform rt, string label, int size, UnityAction onClick)
        {
            var body = Stretch("Body", rt);
            var hit = Image(body, "Hit", new Color(0f, 0f, 0f, 0f));
            hit.raycastTarget = true;
            float ph = Mathf.Min(52f, Mathf.Max(34f, size * 1.15f));
            var plateRt = Rect("Plate", body, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, ph));
            var glow = Image(plateRt, "Glow", new Color(Crimson.r, Crimson.g, Crimson.b, 0f), null, GlowSprite, true);
            glow.rectTransform.offsetMin = new Vector2(-26f, -26f);
            glow.rectTransform.offsetMax = new Vector2(26f, 26f);
            var plate = Image(plateRt, "Rail", new Color(1f, 1f, 1f, 0f), null, GothicArt.Rail, true);
            var blade = Image(plateRt, "Blade", new Color(1f, 1f, 1f, 0f),
                Rect("Blade", plateRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-14f, 0f), new Vector2(ph * 1.75f, ph * 0.95f)), GothicArt.Blade);
            var gem = Image(plateRt, "Gem", new Color(1f, 1f, 1f, 0f),
                Rect("Gem", plateRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(ph * 0.75f, ph)), GothicArt.Gem);
            var txt = Text(Stretch("Label", body), label, size, TextAnchor.MiddleCenter, Bone, true, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            if (onClick != null) b.onClick.AddListener(onClick);
            var fx = rt.gameObject.AddComponent<GlowButtonFx>();
            fx.Setup(body, null, null, null, txt);
            fx.SetGothic(plateRt, plate, glow, blade, gem);
            return b;
        }

        /// <summary>Entrada de texto no estilo dos jogos de ação: letras chegam da direita esticadas e brancas, uma a uma.</summary>
        public static AnimatedText SlashIn(AnimatedText a, float delay = 0f)
        {
            a.reveal = true;
            a.revealDelay = delay;
            a.revealStagger = 0.03f;
            a.revealDuration = 0.32f;
            a.revealRise = 0f;
            a.revealScale = 1f;
            a.revealSlide = 70f;
            a.revealStretch = 1.4f;
            a.revealFlash = 1f;
            a.revealSpread = 0f;
            return a;
        }

        /// <summary>Título de missão: letras abertas que se fecham no lugar, crescendo de leve, com clarão branco.</summary>
        public static AnimatedText TitleIn(AnimatedText a, float delay = 0f)
        {
            a.reveal = true;
            a.revealDelay = delay;
            a.revealStagger = 0.025f;
            a.revealDuration = 0.7f;
            a.revealRise = 0f;
            a.revealScale = 1.25f;
            a.revealSlide = 0f;
            a.revealStretch = 0f;
            a.revealFlash = 1f;
            a.revealSpread = 46f;
            return a;
        }

        public static Text LabelOf(Button b) => b.GetComponentInChildren<Text>();
        public static GlowButtonFx FxOf(Selectable b) => b.GetComponent<GlowButtonFx>();

        /// <summary>Linha de configuração: rótulo à esquerda, "&lt; valor &gt;" à direita e barra opcional.</summary>
        public static UIStepper Stepper(Transform parent, string name, string label, Func<string> display, Action<int> step, Func<float> fill = null)
        {
            var row = Rect(name, parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 54f));
            var plate = Image(row, "Plate", new Color(1f, 1f, 1f, 0.55f), null, GothicArt.CellSlot, true);
            plate.raycastTarget = true;
            var glow = Image(row, "Glow", new Color(Crimson.r, Crimson.g, Crimson.b, 0f), null, GlowSprite, true);
            glow.rectTransform.offsetMin = new Vector2(-20f, -20f);
            glow.rectTransform.offsetMax = new Vector2(20f, 20f);
            var lbl = Text(Rect("Label", row, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(-20f, 0f)), label, 24, TextAnchor.MiddleLeft, Bone, false, true);

            var valueArea = Rect("Value", row, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var minus = ArrowButton(Rect("Prev", valueArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(56f, 0f)), "<");
            var plus = ArrowButton(Rect("Next", valueArea, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(56f, 0f)), ">");
            var val = Text(Rect("Text", valueArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-130f, 0f)), "", 24, TextAnchor.MiddleCenter, Ember, false, true);
            var anim = val.GetComponent<AnimatedText>();
            anim.reveal = false;

            Image barFill = null;
            if (fill != null)
            {
                var barBg = Image(valueArea, "BarBg", new Color(1f, 1f, 1f, 0.9f),
                    Rect("BarBg", valueArea, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-6f, 5f), new Vector2(-150f, 7f)), GothicArt.CellSlot, true);
                barFill = Image(barBg.rectTransform, "Fill", Crimson, null, GothicArt.CellFill);
            }

            var s = row.gameObject.AddComponent<UIStepper>();
            s.Setup(lbl, val, anim, plate, glow, barFill, display, step, fill);
            minus.onClick.AddListener(() => s.Step(-1));
            plus.onClick.AddListener(() => s.Step(1));
            var nav = new Navigation { mode = Navigation.Mode.None };
            minus.navigation = nav;
            plus.navigation = nav;
            return s;
        }

        static Button ArrowButton(RectTransform rt, string glyph)
        {
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var t = Text(Stretch("Label", rt), glyph, 30, TextAnchor.MiddleCenter, Color.white, false);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = Ash;
            c.highlightedColor = Ember;
            c.selectedColor = Ash;
            c.pressedColor = Crimson;
            c.fadeDuration = 0.05f;
            b.colors = c;
            return b;
        }

        /// <summary>Liga a navegação vertical (setas/D-pad) de uma lista de itens, em ordem (com volta).</summary>
        public static void ChainVertical(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                items[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = items[(i - 1 + items.Length) % items.Length],
                    selectOnDown = items[(i + 1) % items.Length],
                };
            }
        }

        // =====================================================================
        // Sprites procedurais (cache)
        // =====================================================================

        static Sprite panelSprite, glowSprite, shineSprite, diamondSprite, vignetteSprite, frameSprite, softDot;
        static Texture2D cursorTex, bannerTex, distressTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            panelSprite = glowSprite = shineSprite = diamondSprite = vignetteSprite = frameSprite = softDot = null;
            cursorTex = bannerTex = distressTex = null;
        }

        /// <summary>Distância (px) até um retângulo de cantos chanfrados; negativa dentro.</summary>
        static float Chamfer(float x, float y, float cx, float cy, float hw, float hh, float cut)
        {
            float qx = Mathf.Abs(x - cx) - hw, qy = Mathf.Abs(y - cy) - hh;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f);
            float corner = (qx + qy + cut) * 0.70710678f;
            return Mathf.Max(outside, corner);
        }

        static Sprite MakeSprite(Texture2D tex, float border)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        /// <summary>Vidro: miolo escuro com degradê, borda clara de 2 px e reflexo no topo.</summary>
        public static Sprite PanelSprite
        {
            get
            {
                if (panelSprite != null) return panelSprite;
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UIPanel" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Chamfer(x + 0.5f, y + 0.5f, S * 0.5f, S * 0.5f, S * 0.5f - 1f, S * 0.5f - 1f, 12f);
                        float v = y / (float)S;
                        Color c = new Color(0.32f + 0.18f * v, 0.32f + 0.18f * v, 0.32f + 0.18f * v, 0.6f + 0.15f * v);   // miolo
                        if (d > -6f && d <= -3.2f && v > 0.5f) c = Color.Lerp(c, new Color(0.85f, 0.85f, 0.85f, 0.7f), 0.55f);   // reflexo
                        float border = Mathf.Clamp01(1f - Mathf.Abs(d + 1.4f) / 1.4f);
                        c = Color.Lerp(c, Color.white, border);
                        c.a *= Mathf.Clamp01(-d + 0.5f);
                        px[y * S + x] = c;
                    }
                tex.SetPixels(px);
                panelSprite = MakeSprite(tex, 22f);
                return panelSprite;
            }
        }

        /// <summary>Brilho suave em volta de um retângulo chanfrado (fica atrás do painel, 26 px para fora).</summary>
        public static Sprite GlowSprite
        {
            get
            {
                if (glowSprite != null) return glowSprite;
                const int S = 128;
                const float M = 26f;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UIGlow" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Chamfer(x + 0.5f, y + 0.5f, S * 0.5f, S * 0.5f, S * 0.5f - M, S * 0.5f - M, 12f);
                        float a = d > 0f ? Mathf.Exp(-d / 8f) : Mathf.Exp(d / 5f) * 0.9f;
                        px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                    }
                tex.SetPixels(px);
                glowSprite = MakeSprite(tex, 48f);
                return glowSprite;
            }
        }

        /// <summary>Faixa diagonal de luz (passa por cima do botão ao focar).</summary>
        public static Sprite ShineSprite
        {
            get
            {
                if (shineSprite != null) return shineSprite;
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UIShine" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float k = (x - y * 0.6f - 13f) / 9f;
                        px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Exp(-k * k));
                    }
                tex.SetPixels(px);
                shineSprite = MakeSprite(tex, 0f);
                return shineSprite;
            }
        }

        public static Sprite DiamondSprite
        {
            get
            {
                if (diamondSprite != null) return diamondSprite;
                const int S = 32;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UIDiamond" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Mathf.Abs(x + 0.5f - S * 0.5f) + Mathf.Abs(y + 0.5f - S * 0.5f);
                        px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(S * 0.42f - d));
                    }
                tex.SetPixels(px);
                diamondSprite = MakeSprite(tex, 0f);
                return diamondSprite;
            }
        }

        /// <summary>Moldura vazada de cantos chanfrados (2 px), 9-slice: o selo da HUD (relíquias, fase do chefe).</summary>
        public static Sprite FrameSprite
        {
            get
            {
                if (frameSprite != null) return frameSprite;
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UIFrame" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Chamfer(x + 0.5f, y + 0.5f, S * 0.5f, S * 0.5f, S * 0.5f - 1f, S * 0.5f - 1f, 12f);
                        float edge = Mathf.Clamp01(1f - Mathf.Abs(d + 1.5f) / 1.5f);
                        float inner = d < -3f ? 0.14f : 0f;   // miolo levemente preenchido
                        px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Max(edge, inner) * Mathf.Clamp01(-d + 0.5f));
                    }
                tex.SetPixels(px);
                frameSprite = MakeSprite(tex, 18f);
                return frameSprite;
            }
        }

        /// <summary>Ponto de luz redondo e macio (brilhos, brasas, aura da alma).</summary>
        public static Sprite SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UISoftDot" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x + 0.5f) / S - 0.5f, dy = (y + 0.5f) / S - 0.5f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                        px[y * S + x] = new Color(1f, 1f, 1f, a * a);
                    }
                tex.SetPixels(px);
                softDot = MakeSprite(tex, 0f);
                return softDot;
            }
        }

        /// <summary>
        /// Faixa vertical dos menus (referência: banner escuro à esquerda): carvão quente com veios verticais,
        /// arranhões, manchas, topo um pouco mais claro e bordas laterais roídas.
        /// </summary>
        public static Texture2D BannerTexture
        {
            get
            {
                if (bannerTex != null) return bannerTex;
                const int W = 256, H = 512;
                var rng = new System.Random(1313);
                bannerTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "WRATH_UIBanner", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[W * H];
                var scratch = new float[W * H];
                for (int k = 0; k < 70; k++)
                {
                    int x = rng.Next(6, W - 6), y = rng.Next(0, H), len = rng.Next(12, 90);
                    float a = 0.4f + (float)rng.NextDouble() * 0.6f;
                    float drift = ((float)rng.NextDouble() - 0.5f) * 0.25f;
                    for (int j = 0; j < len; j++)
                    {
                        int xx = Mathf.Clamp(x + Mathf.RoundToInt(j * drift), 0, W - 1), yy = y - j;
                        if (yy < 0) break;
                        scratch[yy * W + xx] = Mathf.Max(scratch[yy * W + xx], a * (1f - j / (float)len));
                    }
                }
                for (int y = 0; y < H; y++)
                {
                    float v01 = y / (float)H;
                    int el = Mathf.RoundToInt(Mathf.PerlinNoise(3.1f, y * 0.06f) * 5f + Mathf.PerlinNoise(9.7f, y * 0.4f) * 2f);
                    int er = Mathf.RoundToInt(Mathf.PerlinNoise(17.3f, y * 0.06f) * 5f + Mathf.PerlinNoise(23.9f, y * 0.4f) * 2f);
                    for (int x = 0; x < W; x++)
                    {
                        float grain = Mathf.PerlinNoise(x * 0.35f, y * 0.012f) * 0.6f + Mathf.PerlinNoise(x * 1.3f + 50f, y * 0.05f) * 0.4f;
                        float speck = rng.NextDouble() < 0.004 ? 0.6f : 0f;
                        float v = 0.022f + 0.022f * grain + 0.018f * v01 + 0.05f * scratch[y * W + x] - 0.012f * speck;
                        float a = 0.95f;
                        if (x < el || x >= W - er) a = 0f;
                        else if (x == el || x == W - er - 1) a = 0.6f;
                        px[y * W + x] = new Color(v * 1.45f, v * 0.72f, v * 0.66f, a);
                    }
                }
                bannerTex.SetPixels32(px);
                bannerTex.Apply(false, false);
                return bannerTex;
            }
        }

        /// <summary>
        /// Manchas e arranhões na cor do banner, para pôr por cima de um título com Mask (letras "gastas", como
        /// o título da referência). Fora das letras a Mask esconde tudo.
        /// </summary>
        public static Texture2D DistressTexture
        {
            get
            {
                if (distressTex != null) return distressTex;
                const int W = 256, H = 96;
                var rng = new System.Random(66613);
                distressTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "WRATH_UIDistress", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                var px = new Color32[W * H];
                var ink = new Color32(10, 5, 5, 0);
                for (int i = 0; i < px.Length; i++) px[i] = ink;
                void Dot(int x, int y, byte a)
                {
                    x = ((x % W) + W) % W;
                    if (y < 0 || y >= H) return;
                    var c = px[y * W + x];
                    if (a > c.a) { c.a = a; px[y * W + x] = c; }
                }
                // manchas grandes (ruído com limiar)
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.07f + 5f, y * 0.11f + 9f) * 0.7f + Mathf.PerlinNoise(x * 0.31f, y * 0.37f) * 0.3f;
                        if (n > 0.66f) Dot(x, y, (byte)Mathf.Clamp(255f * (n - 0.66f) * 6f, 0f, 235f));
                    }
                // pontinhos
                for (int k = 0; k < 900; k++) Dot(rng.Next(W), rng.Next(H), (byte)rng.Next(150, 255));
                // arranhões diagonais finos
                for (int k = 0; k < 26; k++)
                {
                    int x = rng.Next(W), y = rng.Next(H), len = rng.Next(8, 40);
                    float dx = 1f, dy = (float)rng.NextDouble() * 0.8f - 0.4f;
                    for (int j = 0; j < len; j++) Dot(x + Mathf.RoundToInt(j * dx), y + Mathf.RoundToInt(j * dy), 230);
                }
                distressTex.SetPixels32(px);
                distressTex.Apply(false, false);
                return distressTex;
            }
        }

        public static Sprite VignetteSprite
        {
            get
            {
                if (vignetteSprite != null) return vignetteSprite;
                const int S = 128;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_UIVignette" };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x + 0.5f) / S - 0.5f, dy = (y + 0.5f) / S - 0.5f;
                        float d = Mathf.Sqrt(dx * dx * 1.2f + dy * dy) * 2f;
                        px[y * S + x] = new Color(0f, 0f, 0f, Mathf.SmoothStep(0.6f, 1.6f, d) * 0.7f);
                    }
                tex.SetPixels(px);
                vignetteSprite = MakeSprite(tex, 0f);
                return vignetteSprite;
            }
        }

        /// <summary>Cursor próprio (seta osso com contorno carmesim) nos menus; null = cursor do sistema.</summary>
        public static void UseMenuCursor(bool on)
        {
            if (!on) { Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); return; }
            if (cursorTex == null)
            {
                const int S = 32;
                cursorTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_Cursor", filterMode = FilterMode.Point };
                var px = new Color[S * S];
                // seta: triângulo com ponta no canto superior esquerdo (a textura cresce de baixo para cima)
                bool Inside(float x, float y) => x >= 0f && y >= 0f && x <= 18f && y <= 26f && x <= y * 0.72f + 1f && y - x * 0.4f <= 26f - (x > 9f ? (x - 9f) * 1.2f : 0f);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float fy = S - 1 - y;
                        bool core = Inside(x, fy);
                        bool edge = !core && (Inside(x - 1, fy) || Inside(x + 1, fy) || Inside(x, fy - 1) || Inside(x, fy + 1) || Inside(x - 2, fy) || Inside(x, fy - 2));
                        px[y * S + x] = core ? Color.Lerp(Bone, Color.white, fy / 26f) : edge ? new Color(0.8f, 0.06f, 0.04f, 1f) : Color.clear;
                    }
                cursorTex.SetPixels(px);
                cursorTex.Apply(false, false);
            }
            Cursor.SetCursor(cursorTex, new Vector2(1f, 1f), CursorMode.Auto);
        }
    }

    // =========================================================================
    // Texto com a caixa ajustada à fonte gótica
    // =========================================================================

    /// <summary>Text que passa tudo o que recebe por UIKit.Smart (CAIXA ALTA vira "Título" com a fonte gótica).</summary>
    public class GothicText : Text
    {
        public override string text
        {
            get => base.text;
            set => base.text = UIKit.Smart(value);
        }
    }

    // =========================================================================
    // Letras animadas
    // =========================================================================

    /// <summary>
    /// Anima cada letra de um Text: entrada (sobe e aparece uma a uma), onda, cintilar de fogo, tremida de
    /// glitch, espaçamento extra e degradê vertical. Fica antes dos Outline/Shadow no GameObject.
    /// </summary>
    public class AnimatedText : BaseMeshEffect
    {
        public bool reveal = true;
        public float revealDelay;
        public float revealStagger = 0.035f;
        public float revealDuration = 0.4f;
        public float revealRise = 22f;
        public float revealScale = 1.6f;    // escala da letra no começo da entrada
        public float revealSlide;           // px: a letra chega da direita
        public float revealStretch;         // esticada na horizontal no começo (0 = nada)
        public float revealFlash;           // 0..1: a letra entra branca e ganha a cor
        public float revealSpread;          // px extras entre letras no começo (título que se fecha)
        public float waveAmp;
        public float waveSpeed = 4f;
        public float wavePhase = 0.55f;
        [Range(0f, 1f)] public float flicker;
        public float jitter;
        public float glitchChance;          // por segundo: chance de um surto de tremida forte
        public float tracking;              // px extras entre letras
        public bool gradient;
        public Color top = Color.white, bottom = Color.white;

        float startTime;
        float glitchUntil;
        float nextDirty;
        bool settled;
        static readonly List<UIVertex> Verts = new List<UIVertex>();

        public void Restart(float delay = 0f)
        {
            startTime = Time.unscaledTime;
            revealDelay = delay;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            startTime = Time.unscaledTime;
        }

        /// <summary>
        /// Só refaz a malha do texto quando há algo animando: revelação das letras, onda, cintilar, tremida ou glitch.
        /// Efeitos contínuos rodam a 30 quadros por segundo; texto invisível (alfa herdado zero) não é refeito.
        /// Refazer texto todo frame obrigava o canvas inteiro a ser remontado (era o maior custo da interface).
        /// </summary>
        void Update()
        {
            float now = Time.unscaledTime;
            if (glitchChance > 0f && now > glitchUntil && UnityEngine.Random.value < glitchChance * Time.unscaledDeltaTime)
                glitchUntil = now + UnityEngine.Random.Range(0.08f, 0.22f);
            if (graphic == null) return;
            bool revealing = reveal && now - startTime < RevealEnd();
            bool continuous = waveAmp != 0f || flicker > 0f || jitter > 0f || now < glitchUntil;
            if (!revealing && !continuous)
            {
                if (!settled)
                {
                    settled = true;
                    graphic.SetVerticesDirty();   // uma última vez: letras na posição final
                }
                return;
            }
            settled = false;
            if (graphic.canvasRenderer.GetInheritedAlpha() <= 0.001f) return;
            if (!revealing && now < nextDirty) return;
            nextDirty = now + 1f / 30f;
            graphic.SetVerticesDirty();
        }

        float RevealEnd()
        {
            int letters = graphic is Text t && t.text != null ? t.text.Length : 32;
            return revealDelay + letters * revealStagger + revealDuration;
        }

        static float Hash(int a, int b)
        {
            unchecked
            {
                int h = a * 374761393 + b * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            int quads = Verts.Count / 6;
            float now = Time.unscaledTime;
            float t = now - startTime;
            bool glitching = now < glitchUntil;
            int frame = Mathf.FloorToInt(now * 24f);

            float minY = float.MaxValue, maxY = float.MinValue;
            if (gradient)
                foreach (var v in Verts) { minY = Mathf.Min(minY, v.position.y); maxY = Mathf.Max(maxY, v.position.y); }

            for (int q = 0; q < quads; q++)
            {
                float k = reveal ? Mathf.Clamp01((t - revealDelay - q * revealStagger) / revealDuration) : 1f;
                float ease = 1f - (1f - k) * (1f - k) * (1f - k);
                Vector3 off = new Vector3((q - (quads - 1) * 0.5f) * (tracking + revealSpread * (1f - ease)) + (1f - ease) * revealSlide, (1f - ease) * -revealRise, 0f);
                if (waveAmp != 0f) off.y += Mathf.Sin(now * waveSpeed + q * wavePhase) * waveAmp;
                float j = jitter + (glitching ? 9f : 0f);
                if (j > 0f) off += new Vector3(Hash(q, frame) - 0.5f, Hash(q + 77, frame) - 0.5f, 0f) * j;
                float a = ease;
                if (flicker > 0f) a *= 1f - flicker * Mathf.PerlinNoise(q * 1.7f, now * 7f);

                // centro da letra (para o "pop" de escala na entrada)
                Vector3 c = Vector3.zero;
                for (int v = 0; v < 6; v++) c += Verts[q * 6 + v].position;
                c /= 6f;
                float scale = Mathf.Lerp(revealScale, 1f, ease);
                float sx = scale * (1f + revealStretch * (1f - ease));
                float flash = revealFlash * (1f - ease);
                for (int v = 0; v < 6; v++)
                {
                    int idx = q * 6 + v;
                    var vert = Verts[idx];
                    Vector3 rel = vert.position - c;
                    vert.position = c + new Vector3(rel.x * sx, rel.y * scale, rel.z) + off;
                    Color col = vert.color;
                    if (flash > 0f) col = Color.Lerp(col, new Color(1f, 1f, 1f, col.a), flash);
                    if (gradient && maxY > minY)
                    {
                        float g = Mathf.InverseLerp(minY, maxY, Verts[idx].position.y);
                        Color gc = Color.Lerp(bottom, top, g);
                        col = new Color(col.r * gc.r, col.g * gc.g, col.b * gc.b, col.a);
                    }
                    if (glitching && Hash(q, frame + 3) > 0.6f) col = new Color(1f, 0.25f, 0.2f, col.a);
                    col.a *= a;
                    vert.color = col;
                    Verts[idx] = vert;
                }
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }
    }

    // =========================================================================
    // Comportamento dos botões
    // =========================================================================

    /// <summary>
    /// Botão de vidro: entra deslizando, brilha e cresce ao focar (mouse ou gamepad), uma faixa de luz passa
    /// por cima, as letras se afastam e ondulam; clique pisca. "Fixed" mantém aceso (opção escolhida).
    /// </summary>
    public class GlowButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerDownHandler, ISubmitHandler
    {
        public bool Fixed { get; set; }
        public event Action Focused;

        RectTransform body, shine, gPlateRt;
        Image glow, plate, gPlate, gGlow, gBlade, gGem;
        float labelHalf;
        int letters;
        Text label;
        AnimatedText anim;
        Selectable selectable;
        bool hover, selected;
        float h, press, shineT = -1f, enterStart = -1f;
        Color labelBase;

        public void Setup(RectTransform body, Image glow, Image plate, RectTransform shine, Text label)
        {
            this.body = body; this.glow = glow; this.plate = plate; this.shine = shine; this.label = label;
            anim = label.GetComponent<AnimatedText>();
            labelBase = label.color;
            selectable = GetComponent<Selectable>();
        }

        /// <summary>Item gótico: a placa de metal (com brilho, lâmina e gema) cresce atrás do texto no foco.</summary>
        public void SetGothic(RectTransform plateRt, Image plateImg, Image glowImg, Image blade, Image gem)
        {
            gPlateRt = plateRt; gPlate = plateImg; gGlow = glowImg; gBlade = blade; gGem = gem;
            if (label == null) return;
            labelHalf = label.preferredWidth * 0.5f;
            letters = 0;
            foreach (char ch in label.text) if (!char.IsWhiteSpace(ch)) letters++;
        }

        /// <summary>Animação de entrada (chamada quando a tela abre), com atraso para escalonar.</summary>
        public void PlayEntrance(float delay)
        {
            enterStart = Time.unscaledTime + delay;
            if (anim != null) anim.Restart(delay + 0.05f);
            Apply(0f);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            if (selectable != null && selectable.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerExit(PointerEventData e) => hover = false;

        public void OnSelect(BaseEventData e)
        {
            selected = true;
            shineT = 0f;
            Focused?.Invoke();
        }

        public void OnDeselect(BaseEventData e) => selected = false;
        public void OnPointerDown(PointerEventData e) => press = 1f;
        public void OnSubmit(BaseEventData e) => press = 1f;

        void OnDisable()
        {
            hover = selected = false;
            h = 0f;
            press = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool interactable = selectable == null || selectable.interactable;
            float target = interactable && (hover || selected) ? 1f : (Fixed ? 0.55f : 0f);
            h = Mathf.MoveTowards(h, target, dt * 6f);
            press = Mathf.MoveTowards(press, 0f, dt * 5f);
            if (shineT >= 0f)
            {
                shineT += dt * 2.2f;
                if (shineT > 1f) shineT = -1f;
            }
            float enter = enterStart < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - enterStart) / 0.38f);
            Apply(enter);
        }

        void Apply(float enter)
        {
            float e = 1f - (1f - enter) * (1f - enter) * (1f - enter);
            bool interactable = selectable == null || selectable.interactable;
            float pulse = selected ? Mathf.Sin(Time.unscaledTime * 5f) * 0.08f : 0f;
            if (body != null)
            {
                body.anchoredPosition = new Vector2((1f - e) * -70f, 0f);
                body.localScale = Vector3.one * (1f + 0.035f * h + press * 0.02f);
            }
            if (glow != null) glow.color = new Color(UIKit.Crimson.r, UIKit.Crimson.g * (1f + press * 2f), UIKit.Crimson.b, (0.1f + 0.75f * h + pulse + press * 0.5f) * e);
            if (plate != null)
            {
                Color c = Color.Lerp(UIKit.PanelIdle, UIKit.PanelHover, h);
                c = Color.Lerp(c, new Color(1f, 0.45f, 0.25f, 1f), press * 0.6f);
                c.a *= e * (interactable ? 1f : 0.45f);
                plate.color = c;
            }
            if (shine != null)
            {
                var parent = (RectTransform)shine.parent;
                float w = parent.rect.width;
                shine.gameObject.SetActive(shineT >= 0f);
                shine.anchoredPosition = new Vector2(Mathf.Lerp(-120f, w + 120f, Mathf.Max(0f, shineT)), 0f);
            }
            if (label != null)
            {
                Color lc = Color.Lerp(labelBase, Color.white, h);
                lc.a = labelBase.a * (interactable ? 1f : 0.4f);
                label.color = lc;
            }
            float track = gPlateRt != null ? 5f * h : 3.5f * h;
            if (anim != null)
            {
                anim.tracking = track;
                anim.waveAmp = 1.6f * h;
            }
            if (gPlateRt != null)
            {
                float half = labelHalf + track * Mathf.Max(0, letters - 1) * 0.5f;
                float k = Mathf.Clamp01(h * e);
                float grow = 1f - (1f - k) * (1f - k);
                gPlateRt.sizeDelta = new Vector2((half * 2f + 120f) * grow, gPlateRt.sizeDelta.y);
                gPlateRt.anchoredPosition = new Vector2(-8f * (1f - grow), 0f);
                gPlate.color = new Color(1f, 1f, 1f, k * 0.95f);
                gBlade.color = new Color(1f, 1f, 1f, k);
                float gemPulse = selected ? 0.08f * Mathf.Sin(Time.unscaledTime * 5f) : 0f;
                gGem.color = new Color(1f, 1f, 1f, k);
                gGem.rectTransform.localScale = Vector3.one * (1f + gemPulse + press * 0.25f);
                gGlow.color = new Color(UIKit.Crimson.r, UIKit.Crimson.g * (1f + press * 2f), UIKit.Crimson.b, (0.55f * k + press * 0.5f) * e);
            }
        }
    }

    // =========================================================================
    // Opção com valores
    // =========================================================================

    /// <summary>Setas esquerda/direita (teclado, D-pad), Enter/A avança, clique nos "&lt; &gt;".</summary>
    public class UIStepper : Selectable, ISubmitHandler
    {
        Text label, valueText;
        AnimatedText valueAnim;
        Image plate, glow, barFill;
        Func<string> display;
        Action<int> step;
        Func<float> fill;
        bool focused;
        float h, bump;

        public void Setup(Text label, Text valueText, AnimatedText valueAnim, Image plate, Image glow, Image barFill, Func<string> display, Action<int> step, Func<float> fill)
        {
            this.label = label; this.valueText = valueText; this.valueAnim = valueAnim; this.plate = plate; this.glow = glow; this.barFill = barFill;
            this.display = display; this.step = step; this.fill = fill;
            targetGraphic = plate;
            transition = Transition.None;
            Refresh();
        }

        public void Step(int dir)
        {
            step?.Invoke(dir);
            Refresh();
            bump = 1f;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void Refresh()
        {
            if (valueText != null && display != null) valueText.text = display();
            if (barFill != null && fill != null)
            {
                float f = Mathf.Clamp01(fill());
                var rt = barFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(f, 1f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
        }

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Step(-1); e.Use(); return; }
            if (e.moveDir == MoveDirection.Right) { Step(1); e.Use(); return; }
            base.OnMove(e);
        }

        public void OnSubmit(BaseEventData e) => Step(1);

        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public override void OnSelect(BaseEventData e) { base.OnSelect(e); focused = true; }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); focused = false; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            h = Mathf.MoveTowards(h, focused ? 1f : 0f, dt * 6f);
            bump = Mathf.MoveTowards(bump, 0f, dt * 4f);
            if (plate != null) plate.color = Color.Lerp(new Color(1f, 1f, 1f, 0.55f), new Color(1f, 0.62f, 0.55f, 1f), h);
            if (glow != null) glow.color = new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, 0.5f * h);
            if (label != null) label.color = Color.Lerp(UIKit.Bone, Color.white, h);
            if (valueAnim != null)
            {
                valueAnim.waveAmp = 1.2f * h + bump * 3f;
                valueAnim.tracking = bump * 2f;
            }
        }
    }
}
