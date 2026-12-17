using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Wrath.Core;

namespace Wrath.UI
{
    /// <summary>Famílias de letra da interface (Resources/Fonts, licença SIL OFL em Resources/Fonts/Licenses).</summary>
    public enum Face
    {
        /// <summary>Bebas Neue: títulos, cabeçalhos e números grandes.</summary>
        Display,
        /// <summary>Barlow Condensed SemiBold: itens de menu, rótulos e a maior parte do texto.</summary>
        Condensed,
        /// <summary>Barlow Condensed Bold: rótulos pequenos da HUD, teclas e legendas de quem fala.</summary>
        Bold,
        /// <summary>Barlow Medium: parágrafos, descrições e legendas.</summary>
        Body,
    }

    /// <summary>
    /// Kit de UI gerado por código (uGUI), sem prefabs. Linguagem visual do WRATH:
    /// - menus e caixas de texto: tinta preta com bordas orgânicas respingadas (texturas procedurais, Ink), cabeçalhos
    ///   vermelhos carimbados (Header), itens condensados em caixa alta: cinza parado, branco com o quadradinho branco
    ///   quando escolhido (MenuItem), descrição embaixo à esquerda e os comandos embaixo à direita (PromptBar);
    /// - HUD: barras inclinadas de pontas cortadas, placas escuras e números grossos (SlantBar, em HudKit.cs).
    /// Movimento curto e seco: entradas deslizando, cortes e piscadas; nada de brilho, onda ou tremida.
    /// Funciona com mouse, teclado (setas/Enter/Esc) e gamepad (D-pad/A/B), e as teclas mostradas acompanham o último
    /// aparelho usado (InputGlyphs).
    /// </summary>
    public static class UIKit
    {
        // ---- paleta ----
        public static readonly Color Ink = new Color(0.018f, 0.017f, 0.02f);
        public static readonly Color Red = new Color(0.86f, 0.1f, 0.12f);
        public static readonly Color RedDeep = new Color(0.4f, 0.03f, 0.045f);
        public static readonly Color White = new Color(0.97f, 0.96f, 0.94f);
        public static readonly Color Grey = new Color(0.6f, 0.585f, 0.57f);
        public static readonly Color Dim = new Color(0.38f, 0.37f, 0.365f);
        public static readonly Color Gold = new Color(0.98f, 0.74f, 0.27f);

        // nomes antigos, na paleta nova (usados pelas HUDs dos atos e pelos créditos)
        public static readonly Color Bone = White;
        public static readonly Color Blood = Red;
        public static readonly Color Crimson = new Color(0.95f, 0.17f, 0.16f);
        public static readonly Color Ember = Gold;
        public static readonly Color Ash = new Color(0.97f, 0.96f, 0.94f, 0.64f);
        public static readonly Color Faint = new Color(0.97f, 0.96f, 0.94f, 0.38f);
        public static readonly Color TextShadow = new Color(0f, 0f, 0f, 0.6f);

        static Font display, condensed, bold, body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            display = condensed = bold = body = null;
            roundRect = circle = triangle = fadeBand = fadeBarH = stripes = softDot = vignetteSprite = squareOutline = diamondSprite = null;
            cursorTex = distressTex = null;
            inkCache.Clear();
        }

        public static Font FontOf(Face face)
        {
            switch (face)
            {
                case Face.Display: return display != null ? display : display = LoadFont("BebasNeue-Regular");
                case Face.Bold: return bold != null ? bold : bold = LoadFont("BarlowCondensed-Bold");
                case Face.Body: return body != null ? body : body = LoadFont("Barlow-Medium");
                default: return condensed != null ? condensed : condensed = LoadFont("BarlowCondensed-SemiBold");
            }
        }

        static Font LoadFont(string name)
        {
            var f = Resources.Load<Font>("Fonts/" + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Fonte padrão (Barlow Condensed SemiBold).</summary>
        public static Font Font => FontOf(Face.Condensed);

        /// <summary>Mantido por compatibilidade: as fontes novas não precisam de ajuste de tamanho.</summary>
        public static int Size(int size) => size;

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

        /// <summary>Retângulo a partir do canto superior esquerdo do pai (x para a direita, y para baixo).</summary>
        public static RectTransform TopLeft(Transform parent, string name, float x, float y, float w, float h) =>
            Rect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));

        /// <summary>Retângulo a partir do canto superior direito do pai (x para a esquerda, y para baixo).</summary>
        public static RectTransform TopRight(Transform parent, string name, float x, float y, float w, float h) =>
            Rect(name, parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-x, -y), new Vector2(w, h));

        /// <summary>Retângulo a partir do canto inferior esquerdo do pai (x para a direita, y para cima).</summary>
        public static RectTransform BottomLeft(Transform parent, string name, float x, float y, float w, float h) =>
            Rect(name, parent, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(x, y), new Vector2(w, h));

        /// <summary>Retângulo a partir do canto inferior direito do pai (x para a esquerda, y para cima).</summary>
        public static RectTransform BottomRight(Transform parent, string name, float x, float y, float w, float h) =>
            Rect(name, parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-x, y), new Vector2(w, h));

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

        public static RawImage Raw(Transform parent, string name, Texture tex, Color color, RectTransform rt = null)
        {
            if (rt == null) rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Linha fina (separadores, sublinhados).</summary>
        public static Image Hairline(Transform parent, string name, Color color, RectTransform rt) => Image(parent, name, color, rt);

        // =====================================================================
        // Texto
        // =====================================================================

        /// <summary>
        /// Texto numa das famílias da interface. spacing = px extras entre letras (respeita o alinhamento);
        /// shadow = sombra escura curta (legível sobre o cenário); animated = letras animadas (AnimatedText).
        /// </summary>
        public static Text Label(RectTransform rt, string text, int size, TextAnchor anchor, Color color, Face face = Face.Condensed,
            float spacing = 0f, bool shadow = true, bool animated = false)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = FontOf(face);
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Normal;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.lineSpacing = face == Face.Body ? 1.12f : 1f;
            // ordem dos efeitos: animação, espaçamento e só depois a sombra (que copia as letras já no lugar)
            if (animated) rt.gameObject.AddComponent<AnimatedText>();
            if (spacing != 0f) rt.gameObject.AddComponent<LetterSpacing>().spacing = spacing;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = TextShadow;
                s.effectDistance = new Vector2(Mathf.Max(1.5f, size * 0.045f), -Mathf.Max(1.5f, size * 0.045f));
            }
            return t;
        }

        /// <summary>Texto condensado (compatível com a assinatura antiga: glow agora é a sombra curta).</summary>
        public static Text Text(RectTransform rt, string text, int size, TextAnchor anchor, Color color, bool glow = true, bool animated = false)
            => Label(rt, text, size, anchor, color, Face.Condensed, 0f, glow, animated);

        /// <summary>Parágrafo em Barlow, com quebra de linha.</summary>
        public static Text Paragraph(RectTransform rt, string text, int size, TextAnchor anchor, Color color, bool shadow = false)
        {
            var t = Label(rt, text, size, anchor, color, Face.Body, 0f, shadow);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        /// <summary>Rótulo pequeno em caixa alta e espaçado (legendas de seção, "THE RELIC ANSWERS YOUR HAND").</summary>
        public static Text Caption(RectTransform rt, string text, int size, TextAnchor anchor, Color color, bool shadow = false)
            => Label(rt, text, size, anchor, color, Face.Bold, Mathf.Max(1.5f, size * 0.16f), shadow);

        /// <summary>
        /// Cabeçalho carimbado: Bebas vermelho com degradê, um fio de luz branca no alto das letras e desgaste
        /// (manchas de tinta por cima, só dentro das letras, com Mask).
        /// </summary>
        public static Text Header(RectTransform rt, string text, int size, TextAnchor anchor = TextAnchor.MiddleLeft, bool worn = true)
        {
            var t = Label(rt, text, size, anchor, Color.white, Face.Display, size * 0.035f, false);
            var g = rt.gameObject.AddComponent<VerticalGradient>();
            g.top = new Color(1f, 0.2f, 0.2f);
            g.bottom = new Color(0.66f, 0.04f, 0.07f);
            var edge = rt.gameObject.AddComponent<Shadow>();
            edge.effectColor = new Color(1f, 0.93f, 0.9f, 0.75f);
            edge.effectDistance = new Vector2(-1.2f, 1.6f);
            if (worn)
            {
                var mask = rt.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = true;
                var grit = Raw(rt, "Wear", DistressTexture, new Color(Ink.r, Ink.g, Ink.b, 0.92f));
                float w = Mathf.Max(64f, rt.rect.width > 1f ? rt.rect.width : size * text.Length * 0.6f);
                float h = Mathf.Max(32f, rt.rect.height > 1f ? rt.rect.height : size * 1.2f);
                grit.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, w / 300f, h / 150f);
            }
            return t;
        }

        /// <summary>
        /// Deixa um Text que já existe com letras animadas (o AnimatedText precisa vir antes dos outros efeitos:
        /// sombras e espaçamento são refeitos depois dele).
        /// </summary>
        public static AnimatedText Animate(Text t)
        {
            var existing = t.GetComponent<AnimatedText>();
            if (existing != null) return existing;
            var redo = new List<Action<GameObject>>();
            foreach (var e in t.GetComponents<BaseMeshEffect>())
            {
                switch (e)
                {
                    case Outline o:
                    {
                        Color c = o.effectColor; Vector2 d = o.effectDistance;
                        redo.Add(go => { var n = go.AddComponent<Outline>(); n.effectColor = c; n.effectDistance = d; });
                        break;
                    }
                    case Shadow s:
                    {
                        Color c = s.effectColor; Vector2 d = s.effectDistance;
                        redo.Add(go => { var n = go.AddComponent<Shadow>(); n.effectColor = c; n.effectDistance = d; });
                        break;
                    }
                    case LetterSpacing l:
                    {
                        float sp = l.spacing;
                        redo.Add(go => go.AddComponent<LetterSpacing>().spacing = sp);
                        break;
                    }
                    case VerticalGradient g:
                    {
                        Color top = g.top, bottom = g.bottom;
                        redo.Add(go => { var n = go.AddComponent<VerticalGradient>(); n.top = top; n.bottom = bottom; });
                        break;
                    }
                    default:
                        continue;
                }
                UnityEngine.Object.DestroyImmediate(e);
            }
            var a = t.gameObject.AddComponent<AnimatedText>();
            a.reveal = false;
            foreach (var r in redo) r(t.gameObject);
            return a;
        }

        /// <summary>Entrada seca: as letras aparecem da esquerda para a direita, deslizando poucos px (corte de tinta).</summary>
        public static AnimatedText SlashIn(AnimatedText a, float delay = 0f)
        {
            a.reveal = true;
            a.revealDelay = delay;
            a.revealStagger = 0.016f;
            a.revealDuration = 0.2f;
            a.revealRise = 0f;
            a.revealScale = 1f;
            a.revealSlide = -14f;
            a.revealStretch = 0f;
            a.revealFlash = 0f;
            a.revealSpread = 0f;
            return a;
        }

        /// <summary>Título grande: as letras se aproximam um pouco e acendem, com um clarão curto.</summary>
        public static AnimatedText TitleIn(AnimatedText a, float delay = 0f)
        {
            a.reveal = true;
            a.revealDelay = delay;
            a.revealStagger = 0.022f;
            a.revealDuration = 0.36f;
            a.revealRise = 0f;
            a.revealScale = 1.08f;
            a.revealSlide = 0f;
            a.revealStretch = 0f;
            a.revealFlash = 0.5f;
            a.revealSpread = 12f;
            return a;
        }

        public static Text LabelOf(Selectable b) => b.GetComponentInChildren<Text>();
        public static MenuItemFx FxOf(Selectable b) => b.GetComponent<MenuItemFx>();

        // =====================================================================
        // Itens de menu e opções
        // =====================================================================

        /// <summary>
        /// Item de menu: texto condensado em caixa alta alinhado à esquerda; parado fica cinza, escolhido fica branco,
        /// anda um pouco para a direita e ganha o quadradinho branco na frente. Clique/Enter pisca em vermelho.
        /// description = a linha que aparece embaixo à esquerda quando o item está escolhido.
        /// </summary>
        public static Button MenuItem(RectTransform rt, string label, int size, UnityAction onClick, string description = null)
        {
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            var content = Stretch("Content", rt);
            float sq = Mathf.Round(Mathf.Clamp(size * 0.24f, 8f, 14f));
            var bullet = Image(content, "Bullet", new Color(1f, 1f, 1f, 0f),
                Rect("Bullet", content, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(sq * 0.5f, -size * 0.02f), new Vector2(sq, sq)));
            var txtRt = Rect("Label", content, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            txtRt.offsetMin = new Vector2(sq + Mathf.Round(size * 0.42f), 0f);
            txtRt.offsetMax = Vector2.zero;
            var txt = Label(txtRt, label, size, TextAnchor.MiddleLeft, Grey, Face.Condensed, size * 0.02f, false);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            if (onClick != null) b.onClick.AddListener(onClick);
            var fx = rt.gameObject.AddComponent<MenuItemFx>();
            fx.Setup(content, bullet, txt);
            fx.Description = description;
            return b;
        }

        /// <summary>
        /// Linha de opção: rótulo à esquerda e o valor à direita. Três jeitos: escolha ("◀ VALOR ▶"), barra (fill) ou
        /// liga/desliga (toggle: caixinha que enche). Esquerda/direita mudam, Enter/A avança, clique nas setas.
        /// </summary>
        public static UIStepper Stepper(Transform parent, string name, string label, Func<string> display, Action<int> step,
            Func<float> fill = null, Func<bool> toggle = null, string description = null)
        {
            var row = Rect(name, parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 56f));
            var hit = Image(row, "Hit", new Color(0f, 0f, 0f, 0f));
            hit.raycastTarget = true;
            var band = Image(row, "Band", new Color(Red.r, Red.g, Red.b, 0f), null, FadeRight);
            Image(row, "Rule", new Color(1f, 1f, 1f, 0.06f), Rect("Rule", row, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1f)));
            var bullet = Image(row, "Bullet", new Color(1f, 1f, 1f, 0f), Rect("Bullet", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(9f, 9f)));
            var lbl = Label(Rect("Label", row, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(-44f, 0f)),
                label, 27, TextAnchor.MiddleLeft, Grey, Face.Condensed, 0.6f, false);

            var valueArea = Rect("Value", row, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(430f, 0f));
            Text val;
            Image barFill = null, check = null;
            Image prevImg = null, nextImg = null;
            Button minus = null, plus = null;
            if (toggle != null)
            {
                // caixinha à direita, palavra antes dela
                var box = Rect("Box", valueArea, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(24f, 24f));
                Image(box, "Frame", new Color(1f, 1f, 1f, 0.75f), null, SquareOutline, true);
                check = Image(box, "Check", Color.white, Stretch("Check", box, 6f));
                val = Label(Rect("Text", valueArea, Vector2.zero, Vector2.one, new Vector2(1f, 0.5f), new Vector2(-44f, 0f), new Vector2(-44f, 0f)),
                    "", 26, TextAnchor.MiddleRight, White, Face.Condensed, 1f, false);
            }
            else if (fill != null)
            {
                var track = Image(valueArea, "Track", new Color(1f, 1f, 1f, 0.16f),
                    Rect("Track", valueArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(270f, 6f)));
                barFill = Image(track.rectTransform, "Fill", White, Rect("Fill", track.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero));
                val = Label(Rect("Text", valueArea, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-44f, 0f), new Vector2(76f, 0f)),
                    "", 26, TextAnchor.MiddleRight, White, Face.Condensed, 0.5f, false);
                minus = Arrow(valueArea, "Prev", new Vector2(14f, 0f), false, out prevImg);
                plus = Arrow(valueArea, "Next", new Vector2(-14f, 0f), true, out nextImg);
            }
            else
            {
                val = Label(Rect("Text", valueArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-80f, 0f)),
                    "", 26, TextAnchor.MiddleCenter, White, Face.Condensed, 1f, false);
                minus = Arrow(valueArea, "Prev", new Vector2(14f, 0f), false, out prevImg);
                plus = Arrow(valueArea, "Next", new Vector2(-14f, 0f), true, out nextImg);
            }

            var s = row.gameObject.AddComponent<UIStepper>();
            s.Setup(hit, band, bullet, lbl, val, barFill, check, prevImg, nextImg, display, step, fill, toggle);
            s.Description = description;
            if (minus != null) minus.onClick.AddListener(() => s.Step(-1));
            if (plus != null) plus.onClick.AddListener(() => s.Step(1));
            var nav = new Navigation { mode = Navigation.Mode.None };
            if (minus != null) minus.navigation = nav;
            if (plus != null) plus.navigation = nav;
            return s;
        }

        static Button Arrow(RectTransform area, string name, Vector2 pos, bool right, out Image img)
        {
            var rt = Rect(name, area, new Vector2(right ? 1f : 0f, 0.5f), new Vector2(right ? 1f : 0f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(30f, 40f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            img = Image(rt, "Glyph", White, Rect("Glyph", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 16f)), Triangle);
            if (!right) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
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
        // Teclas e comandos
        // =====================================================================

        /// <summary>
        /// Desenha a tecla de um comando: teclado = tampinha clara arredondada com a letra escura; botões do gamepad
        /// (A, B, X, Y) = círculo; "UPDOWN"/"LEFTRIGHT" = setas desenhadas. Devolve o RectTransform (largura já certa),
        /// com o pivô na esquerda e o centro na altura y.
        /// </summary>
        public static RectTransform KeyGlyph(Transform parent, string key, float x, float y, float height = 30f, Color? tint = null)
        {
            Color c = tint ?? new Color(0.95f, 0.94f, 0.92f, 1f);
            bool face = key == "A" || key == "B" || key == "X" || key == "Y";
            bool arrows = key == "UPDOWN" || key == "LEFTRIGHT";
            float w;
            int fs = Mathf.RoundToInt(height * (key.Length == 1 ? 0.7f : 0.62f));
            if (face) w = height;
            else if (arrows) w = height * 1.35f;
            else
            {
                float est = 0f;
                var f = FontOf(Face.Bold);
                f.RequestCharactersInTexture(key, fs, FontStyle.Normal);
                foreach (char ch in key)
                    if (f.GetCharacterInfo(ch, out var ci, fs, FontStyle.Normal)) est += ci.advance;
                    else est += fs * 0.5f;
                w = Mathf.Max(height, est + height * 0.6f);
            }
            var rt = Rect("Key_" + key, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(w, height));
            Image(rt, "Cap", c, null, face ? Circle : RoundRect, !face);
            if (arrows)
            {
                bool vertical = key == "UPDOWN";
                for (int i = 0; i < 2; i++)
                {
                    float off = (i == 0 ? -1f : 1f) * height * 0.2f;
                    var tri = Image(rt, "Arrow", Ink, Rect("Arrow", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        vertical ? new Vector2(0f, off) : new Vector2(off, 0f), new Vector2(height * 0.26f, height * 0.32f)), Triangle);
                    float rot = vertical ? (i == 0 ? -90f : 90f) : (i == 0 ? 180f : 0f);
                    tri.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
                }
            }
            else
            {
                var t = Label(Stretch("Text", rt), key, fs, TextAnchor.MiddleCenter, Ink, Face.Bold, 0f, false);
                t.rectTransform.anchoredPosition = new Vector2(0f, height * 0.02f);
            }
            return rt;
        }

        // =====================================================================
        // Sprites e texturas procedurais (cache)
        // =====================================================================

        static Sprite roundRect, circle, triangle, fadeBand, fadeBarH, fadeRight, stripes, softDot, vignetteSprite, squareOutline, diamondSprite;
        static Texture2D cursorTex, distressTex;
        static readonly Dictionary<string, Texture2D> inkCache = new Dictionary<string, Texture2D>();

        static Sprite MakeSprite(Texture2D tex, float border)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        static Sprite Procedural(string name, int w, int h, float border, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f));
            tex.SetPixels32(px);
            return MakeSprite(tex, border);
        }

        /// <summary>Retângulo de cantos arredondados (tampinha de tecla), 9-slice.</summary>
        public static Sprite RoundRect => roundRect != null ? roundRect : roundRect = Procedural("WRATH_UIRound", 64, 64, 20f, (x, y) =>
        {
            float qx = Mathf.Abs(x - 32f) - 32f + 12f, qy = Mathf.Abs(y - 32f) - 32f + 12f;
            float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - 11f;
            return 0.5f - d;
        });

        /// <summary>Círculo cheio (botões do gamepad).</summary>
        public static Sprite Circle => circle != null ? circle : circle = Procedural("WRATH_UICircle", 64, 64, 0f, (x, y) =>
            31f - new Vector2(x - 32f, y - 32f).magnitude + 0.5f);

        /// <summary>Triângulo apontando para a direita (setas das opções).</summary>
        public static Sprite Triangle => triangle != null ? triangle : triangle = Procedural("WRATH_UITriangle", 32, 32, 0f, (x, y) =>
        {
            // lados do triângulo (2,2)-(2,30)-(30,16), com antisserrilhado pela distância às retas
            float d1 = x - 3f;
            float d2 = ((30f - x) * 14f - (y - 16f) * 28f) / 31.3f;
            float d3 = ((30f - x) * 14f + (y - 16f) * 28f) / 31.3f;
            return Mathf.Min(d1, Mathf.Min(d2, d3)) + 0.5f;
        });

        /// <summary>Faixa macia (some nas pontas e em cima/embaixo): fundo das legendas.</summary>
        public static Sprite FadeBand => fadeBand != null ? fadeBand : fadeBand = Procedural("WRATH_UIBand", 256, 64, 0f, (x, y) =>
        {
            float u = x / 256f, v = y / 64f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / 0.28f) * Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.34f);
        });

        /// <summary>Barra que some nas duas pontas (faixa vermelha das abas).</summary>
        public static Sprite FadeBarH => fadeBarH != null ? fadeBarH : fadeBarH = Procedural("WRATH_UIBarH", 256, 4, 0f, (x, y) =>
        {
            float u = x / 256f;
            float k = Mathf.Min(u, 1f - u) / 0.5f;
            return Mathf.Pow(Mathf.SmoothStep(0f, 1f, k), 0.7f);
        });

        /// <summary>Degradê que acende na esquerda e some para a direita (faixa da opção escolhida).</summary>
        public static Sprite FadeRight => fadeRight != null ? fadeRight : fadeRight = Procedural("WRATH_UIFadeRight", 256, 4, 0f, (x, y) =>
        {
            float u = x / 256f;
            return Mathf.Pow(1f - u, 1.6f);
        });

        /// <summary>Listras diagonais (dano permanente na vida), para Image.Type.Tiled.</summary>
        public static Sprite Stripes => stripes != null ? stripes : stripes = Procedural("WRATH_UIStripes", 16, 16, 0f, (x, y) =>
        {
            float k = Mathf.Repeat(x + y, 8f);
            return k < 3.5f ? 1f : 0.25f;
        });

        /// <summary>Moldura quadrada de 2 px (caixinha das opções liga/desliga), 9-slice.</summary>
        public static Sprite SquareOutline => squareOutline != null ? squareOutline : squareOutline = Procedural("WRATH_UISquare", 32, 32, 6f, (x, y) =>
        {
            float d = Mathf.Min(Mathf.Min(x, 32f - x), Mathf.Min(y, 32f - y));
            return d < 2.5f ? 1f : 0f;
        });

        /// <summary>Losango (marcas pequenas).</summary>
        public static Sprite DiamondSprite => diamondSprite != null ? diamondSprite : diamondSprite = Procedural("WRATH_UIDiamond", 32, 32, 0f, (x, y) =>
            32f * 0.42f - (Mathf.Abs(x - 16f) + Mathf.Abs(y - 16f)));

        /// <summary>Ponto de luz redondo e macio.</summary>
        public static Sprite SoftDot => softDot != null ? softDot : softDot = Procedural("WRATH_UISoftDot", 64, 64, 0f, (x, y) =>
        {
            float dx = x / 64f - 0.5f, dy = y / 64f - 0.5f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
            return a * a;
        });

        /// <summary>Vinheta escura nas bordas (tela cheia).</summary>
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

        /// <summary>
        /// Desgaste dos cabeçalhos: manchas de tinta, pontinhos e riscos finos (alfa), repetível. Vai por cima das letras
        /// com Mask, na cor do fundo: as letras parecem carimbadas.
        /// </summary>
        public static Texture2D DistressTexture
        {
            get
            {
                if (distressTex != null) return distressTex;
                const int W = 300, H = 150;
                var rng = new System.Random(66613);
                distressTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "WRATH_UIDistress", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var a = new float[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.045f + 5.3f, y * 0.07f + 9.1f) * 0.62f + Mathf.PerlinNoise(x * 0.21f + 1.7f, y * 0.26f + 3.3f) * 0.38f;
                        a[y * W + x] = Mathf.Clamp01((n - 0.63f) * 9f);
                    }
                void Disc(float cx, float cy, float r, float alpha)
                {
                    int x0 = Mathf.FloorToInt(cx - r - 1), x1 = Mathf.CeilToInt(cx + r + 1), y0 = Mathf.FloorToInt(cy - r - 1), y1 = Mathf.CeilToInt(cy + r + 1);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int xx = ((x % W) + W) % W, yy = ((y % H) + H) % H;
                            float k = Mathf.Clamp01(r - new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude + 0.5f) * alpha;
                            if (k > a[yy * W + xx]) a[yy * W + xx] = k;
                        }
                }
                for (int k = 0; k < 520; k++) Disc((float)rng.NextDouble() * W, (float)rng.NextDouble() * H, 0.5f + (float)rng.NextDouble() * 1.3f, 0.75f + (float)rng.NextDouble() * 0.25f);
                for (int k = 0; k < 22; k++)
                {
                    float x = (float)rng.NextDouble() * W, y = (float)rng.NextDouble() * H, len = 10f + (float)rng.NextDouble() * 50f;
                    float dy = ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    for (float s = 0f; s < len; s += 0.6f) Disc(x + s, y + s * dy, 0.45f + 0.35f * (1f - s / len), 0.9f);
                }
                var px = new Color32[W * H];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(a[i] * 255f));
                distressTex.SetPixels32(px);
                distressTex.Apply(false, false);
                return distressTex;
            }
        }

        public enum InkShape
        {
            /// <summary>Tinta cheia à esquerda e borda direita roída e respingada (fundo dos menus).</summary>
            Panel,
            /// <summary>Caixa de tinta com as quatro bordas irregulares e respingos (caixas de texto).</summary>
            Box,
            /// <summary>Pincelada horizontal com a ponta final seca (títulos de missão, rótulos).</summary>
            Stroke,
        }

        /// <summary>
        /// Textura de tinta (branca + alfa; pinte com a cor da imagem) no tamanho pedido, em px da referência 1920x1080.
        /// seed muda o desenho. Panel: edge = onde fica a borda (fração da largura). Fica em cache.
        /// </summary>
        public static Texture2D InkTexture(int w, int h, InkShape shape, int seed, float edge = 0.72f)
        {
            string key = shape + ":" + w + "x" + h + ":" + seed + ":" + edge.ToString("0.000");
            if (inkCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var a = new float[w * h];
            var rng = new System.Random(seed);
            float so = (seed % 977) * 1.731f + 11.3f;
            switch (shape)
            {
                case InkShape.Panel: InkPanel(a, w, h, rng, so, edge); break;
                case InkShape.Box: InkBox(a, w, h, rng, so); break;
                default: InkStroke(a, w, h, rng, so); break;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "WRATH_Ink_" + shape, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a[i]) * 255f));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            inkCache[key] = tex;
            return tex;
        }

        /// <summary>Ruído fractal 1D (-amp..amp aproximado).</summary>
        static float Fbm(float seed, float t, float freq, float amp, int octaves = 5)
        {
            float v = 0f;
            for (int o = 0; o < octaves; o++)
            {
                v += (Mathf.PerlinNoise(seed + o * 17.31f, t * freq + o * 3.7f) - 0.5f) * 2f * amp;
                freq *= 2.2f;
                amp *= 0.47f;
            }
            return v;
        }

        static void InkDisc(float[] a, int w, int h, float cx, float cy, float r, float alpha = 1f)
        {
            if (r < 0.35f) return;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float k = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f) * alpha;
                    int i = y * w + x;
                    if (k > a[i]) a[i] = k;
                }
        }

        /// <summary>Risco de tinta afinando (respingo arrastado): de (x0,y0) por len px na direção (dx,dy) normalizada.</summary>
        static void InkFlick(float[] a, int w, int h, float x0, float y0, float dx, float dy, float len, float thick)
        {
            for (float s = 0f; s < len; s += 0.6f)
            {
                float t = s / len;
                InkDisc(a, w, h, x0 + dx * s, y0 + dy * s, thick * 0.5f * Mathf.Pow(1f - t, 0.65f) + 0.25f);
            }
        }

        static void InkPanel(float[] a, int w, int h, System.Random rng, float so, float edgeFrac)
        {
            var edge = new float[h];
            float baseX = w * edgeFrac;
            for (int y = 0; y < h; y++)
            {
                float e = baseX + Fbm(so, y, 0.0035f, 46f) + Fbm(so + 40f, y, 0.03f, 10f, 3);
                // dentadas e pontas: o pincel falha ou escorre em alguns trechos
                float spike = Mathf.PerlinNoise(so + 90f, y * 0.022f);
                e += Mathf.Pow(Mathf.Max(0f, spike - 0.55f) * 2.2f, 2f) * 70f;
                float bite = Mathf.PerlinNoise(so + 130f, y * 0.017f);
                e -= Mathf.Pow(Mathf.Max(0f, bite - 0.6f) * 2.5f, 2f) * 60f;
                edge[y] = e;
            }
            for (int y = 0; y < h; y++)
            {
                float e = edge[y];
                int row = y * w;
                for (int x = 0; x < w; x++) a[row + x] = Mathf.Clamp01(e - (x + 0.5f) + 0.5f);
            }
            // pincel seco perto da borda: falhas horizontais curtas dentro da tinta
            int gaps = h / 60;
            for (int i = 0; i < gaps; i++)
            {
                int y = rng.Next(h);
                float len = 18f + (float)rng.NextDouble() * 70f;
                float x0 = edge[y] - len - (float)rng.NextDouble() * 12f;
                float th = 0.6f + (float)rng.NextDouble() * 1.4f;
                for (float s = 0f; s < len; s += 0.7f)
                {
                    int x = Mathf.RoundToInt(x0 + s);
                    for (int yy = Mathf.Max(0, y - 1); yy <= Mathf.Min(h - 1, y + 1); yy++)
                    {
                        if (x < 0 || x >= w) continue;
                        float k = Mathf.Clamp01(th - Mathf.Abs(yy - y)) * Mathf.Sin(s / len * Mathf.PI);
                        a[yy * w + x] = Mathf.Min(a[yy * w + x], 1f - k * 0.85f);
                    }
                }
            }
            // respingos: mais perto da borda, maiores e mais juntos
            int blobs = h / 3;
            for (int i = 0; i < blobs; i++)
            {
                int y = rng.Next(h);
                float d = -Mathf.Log(1f - (float)rng.NextDouble() * 0.999f) * 46f;
                float x = edge[y] + d - 4f;
                float r = Mathf.Lerp(0.7f, 10f, Mathf.Pow((float)rng.NextDouble(), 2.2f)) * Mathf.Exp(-d / 150f);
                InkDisc(a, w, h, x, y, r);
                if (r > 3.5f && rng.NextDouble() < 0.6)
                    for (int k = 0; k < 4; k++)
                        InkDisc(a, w, h, x + ((float)rng.NextDouble() - 0.5f) * r * 6f, y + ((float)rng.NextDouble() - 0.5f) * r * 6f, r * (0.12f + 0.25f * (float)rng.NextDouble()));
            }
            // riscos arrastados saindo da borda
            int flicks = h / 70;
            for (int i = 0; i < flicks; i++)
            {
                int y = rng.Next(h);
                float ang = ((float)rng.NextDouble() - 0.5f) * 0.5f;
                float len = 16f + Mathf.Pow((float)rng.NextDouble(), 2.2f) * 90f;
                float th = 2f + (float)rng.NextDouble() * 4f;
                InkFlick(a, w, h, edge[y] - 6f, y, Mathf.Cos(ang), Mathf.Sin(ang), len, th);
                if (rng.NextDouble() < 0.55) InkDisc(a, w, h, edge[y] - 6f + Mathf.Cos(ang) * (len + 6f + (float)rng.NextDouble() * 16f), y + Mathf.Sin(ang) * len, th * (0.4f + 0.4f * (float)rng.NextDouble()));
            }
        }

        static void InkBox(float[] a, int w, int h, System.Random rng, float so)
        {
            const float m = 22f;
            float amp = 7f;
            var left = new float[h]; var right = new float[h];
            var bottom = new float[w]; var top = new float[w];
            for (int y = 0; y < h; y++)
            {
                left[y] = m + Fbm(so, y, 0.02f, amp) + Mathf.Pow(Mathf.Max(0f, Mathf.PerlinNoise(so + 7f, y * 0.05f) - 0.62f) * 2.6f, 2f) * 16f;
                right[y] = w - m - Fbm(so + 21f, y, 0.02f, amp) - Mathf.Pow(Mathf.Max(0f, Mathf.PerlinNoise(so + 9f, y * 0.05f) - 0.62f) * 2.6f, 2f) * 16f;
            }
            for (int x = 0; x < w; x++)
            {
                bottom[x] = m + Fbm(so + 43f, x, 0.015f, amp) + Mathf.Pow(Mathf.Max(0f, Mathf.PerlinNoise(so + 11f, x * 0.04f) - 0.64f) * 2.6f, 2f) * 14f;
                top[x] = h - m - Fbm(so + 67f, x, 0.015f, amp) - Mathf.Pow(Mathf.Max(0f, Mathf.PerlinNoise(so + 13f, x * 0.04f) - 0.64f) * 2.6f, 2f) * 14f;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float d = Mathf.Min(Mathf.Min(px - left[y], right[y] - px), Mathf.Min(py - bottom[x], top[x] - py));
                    a[y * w + x] = Mathf.Clamp01(d + 0.5f);
                }
            // respingos e riscos para fora, mais nos lados
            int blobs = (w + h) / 14;
            for (int i = 0; i < blobs; i++)
            {
                int side = rng.Next(4);
                float d = -Mathf.Log(1f - (float)rng.NextDouble() * 0.999f) * 9f;
                float r = Mathf.Lerp(0.6f, 4.5f, Mathf.Pow((float)rng.NextDouble(), 2f)) * Mathf.Exp(-d / 30f);
                if (side == 0) { int y = rng.Next(h); InkDisc(a, w, h, left[y] - d, y, r); }
                else if (side == 1) { int y = rng.Next(h); InkDisc(a, w, h, right[y] + d, y, r); }
                else if (side == 2) { int x = rng.Next(w); InkDisc(a, w, h, x, bottom[x] - d, r); }
                else { int x = rng.Next(w); InkDisc(a, w, h, x, top[x] + d, r); }
            }
            int flicks = 3 + h / 90;
            for (int i = 0; i < flicks; i++)
            {
                bool r = rng.NextDouble() < 0.6;
                int y = rng.Next((int)m, h - (int)m);
                float len = 10f + (float)rng.NextDouble() * (m - 4f);
                InkFlick(a, w, h, r ? right[y] - 2f : left[y] + 2f, y, r ? 1f : -1f, ((float)rng.NextDouble() - 0.5f) * 0.15f, len, 1.2f + (float)rng.NextDouble() * 2.4f);
            }
        }

        static void InkStroke(float[] a, int w, int h, System.Random rng, float so)
        {
            float cy = h * 0.5f;
            float half = h * 0.34f;
            float startX = h * 0.08f, endX = w - h * 0.05f;
            for (int x = 0; x < w; x++)
            {
                float u = Mathf.InverseLerp(startX, endX, x + 0.5f);
                if (u <= 0f || u >= 1f) continue;
                // começo cheio e arredondado, fim que afina; a linha central ondula de leve
                float body = Mathf.Sqrt(Mathf.Clamp01(u / 0.035f)) * Mathf.Pow(Mathf.Clamp01((1f - u) / 0.22f), 0.55f);
                float c = cy + Fbm(so, x, 0.003f, h * 0.05f, 3);
                float t = half * body * (1f + Fbm(so + 50f, x, 0.01f, 0.12f, 3));
                float topEdge = c + t + Fbm(so + 80f, x, 0.06f, 2.2f, 3);
                float botEdge = c - t + Fbm(so + 95f, x, 0.06f, 2.2f, 3);
                float dry = Mathf.Clamp01((u - 0.62f) / 0.38f);   // fim do pincel: falhas entre as cerdas
                for (int y = 0; y < h; y++)
                {
                    float py = y + 0.5f;
                    float d = Mathf.Min(topEdge - py, py - botEdge);
                    float k = Mathf.Clamp01(d + 0.5f);
                    if (k <= 0f) continue;
                    if (dry > 0f)
                    {
                        float bristle = Mathf.PerlinNoise(so + py * 0.55f, x * 0.004f + 3f);
                        float cut = Mathf.Lerp(1.1f, 0.35f, dry);
                        if (bristle > cut) k *= Mathf.Clamp01(1f - (bristle - cut) * 9f);
                    }
                    // cerdas: listras horizontais um pouco mais claras no corpo
                    float streak = Mathf.PerlinNoise(so + py * 0.9f, x * 0.002f);
                    k *= 1f - Mathf.Max(0f, streak - 0.72f) * 0.9f;
                    a[y * w + x] = Mathf.Max(a[y * w + x], k);
                }
            }
            // respingos em volta do começo e do corpo
            for (int i = 0; i < w / 18; i++)
            {
                float x = startX + (float)rng.NextDouble() * (endX - startX) * 0.85f;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float d = -Mathf.Log(1f - (float)rng.NextDouble() * 0.999f) * h * 0.06f;
                InkDisc(a, w, h, x, cy + side * (half + d), Mathf.Lerp(0.6f, h * 0.035f, Mathf.Pow((float)rng.NextDouble(), 2f)) * Mathf.Exp(-d / (h * 0.2f)));
            }
        }

        /// <summary>Cursor próprio nos menus: seta clara com contorno escuro; false = cursor do sistema.</summary>
        public static void UseMenuCursor(bool on)
        {
            if (!on) { Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); return; }
            if (cursorTex == null)
            {
                const int S = 32;
                cursorTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "WRATH_Cursor", filterMode = FilterMode.Point };
                var px = new Color[S * S];
                bool Inside(float x, float y) => x >= 0f && y >= 0f && y <= 21f && x <= y * 0.62f + 0.5f && x + y * 0.08f <= 13.5f - Mathf.Max(0f, y - 15f) * 1.9f;
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float fy = S - 1 - y;
                        bool core = Inside(x, fy);
                        bool edge = !core && (Inside(x - 1, fy) || Inside(x + 1, fy) || Inside(x, fy - 1) || Inside(x, fy + 1));
                        px[y * S + x] = core ? new Color(0.97f, 0.96f, 0.94f, 1f) : edge ? new Color(0.02f, 0.02f, 0.02f, 1f) : Color.clear;
                    }
                cursorTex.SetPixels(px);
                cursorTex.Apply(false, false);
            }
            Cursor.SetCursor(cursorTex, new Vector2(1f, 1f), CursorMode.Auto);
        }
    }

    // =========================================================================
    // Efeitos de malha
    // =========================================================================

    /// <summary>
    /// Espaço extra entre letras, respeitando o alinhamento do Text (esquerda, centro, direita) e as linhas.
    /// Fica antes das sombras no GameObject.
    /// </summary>
    public class LetterSpacing : BaseMeshEffect
    {
        public float spacing;
        static readonly List<UIVertex> Verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || spacing == 0f || vh.currentVertCount == 0) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            int quads = Verts.Count / 6;
            if (quads < 2) return;
            float align = 0f;
            if (graphic is Text t)
            {
                switch (t.alignment)
                {
                    case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter: align = 0.5f; break;
                    case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: align = 1f; break;
                }
            }
            // linhas: uma letra que volta para a esquerda (e desce) começa uma linha nova
            int lineStart = 0;
            float prevX = float.MinValue, prevY = float.MaxValue;
            for (int q = 0; q <= quads; q++)
            {
                bool newLine = q == quads;
                float qx = 0f, qy = 0f;
                if (!newLine)
                {
                    qx = Verts[q * 6].position.x;
                    qy = Verts[q * 6].position.y;
                    if (q > lineStart && qx < prevX - 1f && qy < prevY - 1f) newLine = true;
                }
                if (newLine)
                {
                    int n = q - lineStart;
                    float shift = -(n - 1) * spacing * align;
                    for (int k = 0; k < n; k++)
                    {
                        float off = k * spacing + shift;
                        for (int v = 0; v < 6; v++)
                        {
                            int idx = (lineStart + k) * 6 + v;
                            var vert = Verts[idx];
                            vert.position.x += off;
                            Verts[idx] = vert;
                        }
                    }
                    lineStart = q;
                }
                prevX = qx;
                prevY = qy;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }
    }

    /// <summary>Degradê vertical multiplicado na cor (cabeçalhos, barras).</summary>
    public class VerticalGradient : BaseMeshEffect
    {
        public Color top = Color.white, bottom = Color.white;
        static readonly List<UIVertex> Verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            Rect r = graphic.rectTransform.rect;
            float minY = r.yMin, maxY = r.yMax;
            if (graphic is Text)
            {
                minY = float.MaxValue; maxY = float.MinValue;
                foreach (var v in Verts) { minY = Mathf.Min(minY, v.position.y); maxY = Mathf.Max(maxY, v.position.y); }
            }
            for (int i = 0; i < Verts.Count; i++)
            {
                var v = Verts[i];
                float k = maxY > minY ? Mathf.InverseLerp(minY, maxY, v.position.y) : 1f;
                Color g = Color.Lerp(bottom, top, k);
                Color c = v.color;
                v.color = new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
                Verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }

        public void Refresh() { if (graphic != null) graphic.SetVerticesDirty(); }
    }

    /// <summary>
    /// Inclina a malha (paralelogramo): x += (y − centro) × amount. As barras da HUD usam o mesmo amount e a mesma
    /// altura em todas as camadas, então as pontas inclinadas ficam alinhadas.
    /// </summary>
    public class Skew : BaseMeshEffect
    {
        public float amount = 0.3f;
        /// <summary>Opcional: o centro da inclinação é o meio deste retângulo (camadas de alturas diferentes ficam alinhadas).</summary>
        public RectTransform reference;
        static readonly List<UIVertex> Verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || amount == 0f || vh.currentVertCount == 0) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            var own = graphic.rectTransform;
            float cy = own.rect.center.y;
            if (reference != null && reference != own)
                cy = own.InverseTransformPoint(reference.TransformPoint(reference.rect.center)).y;
            for (int i = 0; i < Verts.Count; i++)
            {
                var v = Verts[i];
                v.position.x += (v.position.y - cy) * amount;
                Verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }

        public static T On<T>(T g, float amount, RectTransform reference = null) where T : Graphic
        {
            var k = g.gameObject.AddComponent<Skew>();
            k.amount = amount;
            k.reference = reference;
            return g;
        }
    }

    // =========================================================================
    // Letras animadas
    // =========================================================================

    /// <summary>
    /// Anima cada letra de um Text: entrada (as letras aparecem uma a uma), onda, cintilar e tremida.
    /// Fica antes de LetterSpacing/Shadow/Outline no GameObject.
    /// </summary>
    public class AnimatedText : BaseMeshEffect
    {
        public bool reveal = true;
        public float revealDelay;
        public float revealStagger = 0.035f;
        public float revealDuration = 0.4f;
        public float revealRise = 22f;
        public float revealScale = 1.6f;    // escala da letra no começo da entrada
        public float revealSlide;           // px: a letra chega da direita (negativo = da esquerda)
        public float revealStretch;         // esticada na horizontal no começo (0 = nada)
        public float revealFlash;           // 0..1: a letra entra branca e ganha a cor
        public float revealSpread;          // px extras entre letras no começo (título que se fecha)
        public float waveAmp;
        public float waveSpeed = 4f;
        public float wavePhase = 0.55f;
        [Range(0f, 1f)] public float flicker;
        public float jitter;
        public float glitchChance;          // por segundo: chance de um surto de tremida forte
        public float tracking;              // px extras entre letras (em volta do centro)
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
            settled = false;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            startTime = Time.unscaledTime;
        }

        /// <summary>Só refaz a malha quando há algo animando (refazer texto todo frame remonta o canvas inteiro).</summary>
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
                    graphic.SetVerticesDirty();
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
    // Itens de menu
    // =========================================================================

    /// <summary>
    /// Comportamento do item de menu: entra deslizando (PlayEntrance), escolhido = branco + quadradinho + leve passo para
    /// a direita, clique pisca em vermelho. Fixed = a aba aberta (fica clara com o quadradinho apagado).
    /// </summary>
    public class MenuItemFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerDownHandler, ISubmitHandler
    {
        public bool Fixed { get; set; }
        public string Description { get; set; }
        public event Action Focused;
        public bool IsFocused => selected;

        RectTransform content;
        Image bullet;
        Text label;
        Selectable selectable;
        bool hover, selected;
        float h, press, enterStart = -1f;

        public void Setup(RectTransform content, Image bullet, Text label)
        {
            this.content = content; this.bullet = bullet; this.label = label;
            selectable = GetComponent<Selectable>();
            Apply(1f);
        }

        public void SetLabel(string text) { if (label != null) label.text = text; }

        public void PlayEntrance(float delay)
        {
            enterStart = Time.unscaledTime + delay;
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
            if (!selected) Sfx.Play2D("ui/ui_hitmarker", 0.22f, 1.55f, pitchJitter: 0f, minInterval: 0.05f);
            selected = true;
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
            h = Mathf.MoveTowards(h, interactable && selected ? 1f : 0f, dt * 9f);
            press = Mathf.MoveTowards(press, 0f, dt * 3.5f);
            float enter = enterStart < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - enterStart) / 0.26f);
            Apply(enter);
        }

        void Apply(float enter)
        {
            if (content == null) return;
            float e = 1f - (1f - enter) * (1f - enter) * (1f - enter);
            bool interactable = selectable == null || selectable.interactable;
            float hs = h * h * (3f - 2f * h);
            content.anchoredPosition = new Vector2(-26f * (1f - e) + 7f * hs, 0f);
            float lit = Mathf.Max(hs, Fixed ? 0.75f : 0f);
            Color c = Color.Lerp(UIKit.Grey, UIKit.White, lit);
            if (press > 0f) c = Color.Lerp(c, UIKit.Red, Mathf.Clamp01(Mathf.Sin(press * Mathf.PI) * 1.4f));
            c.a = e * (interactable ? 1f : 0.35f);
            label.color = c;
            float b = Mathf.Max(hs, Fixed ? 0.35f : 0f);
            bullet.color = new Color(1f, 1f, 1f, b * e);
            float pop = b >= 1f ? 1f : b + Mathf.Sin(b * Mathf.PI) * 0.35f;
            bullet.rectTransform.localScale = Vector3.one * Mathf.Max(0.01f, pop);
        }
    }

    // =========================================================================
    // Opção com valores
    // =========================================================================

    /// <summary>Linha de opção: setas esquerda/direita (teclado, D-pad), Enter/A avança, clique nas setas.</summary>
    public class UIStepper : Selectable, ISubmitHandler
    {
        Image band, bullet, barFill, check, prev, next;
        Text label, valueText;
        Func<string> display;
        Action<int> step;
        Func<float> fill;
        Func<bool> toggle;
        bool focused;
        float h, bump;
        public string Description { get; set; }
        public event Action Focused;

        public void Setup(Image hit, Image band, Image bullet, Text label, Text valueText, Image barFill, Image check, Image prev, Image next,
            Func<string> display, Action<int> step, Func<float> fill, Func<bool> toggle)
        {
            this.band = band; this.bullet = bullet; this.label = label; this.valueText = valueText; this.barFill = barFill; this.check = check;
            this.prev = prev; this.next = next;
            this.display = display; this.step = step; this.fill = fill; this.toggle = toggle;
            targetGraphic = hit;
            transition = Transition.None;
            Refresh();
        }

        public void Step(int dir)
        {
            step?.Invoke(dir);
            Refresh();
            bump = 1f;
            Sfx.Play2D("ui/ui_hitmarker", 0.28f, 1.3f, pitchJitter: 0f, minInterval: 0.05f);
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
            if (check != null && toggle != null) check.enabled = toggle();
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

        public override void OnPointerDown(PointerEventData e)
        {
            base.OnPointerDown(e);
            if (toggle != null && e.button == PointerEventData.InputButton.Left) Step(1);
        }

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            if (!focused) Sfx.Play2D("ui/ui_hitmarker", 0.2f, 1.55f, pitchJitter: 0f, minInterval: 0.05f);
            focused = true;
            Focused?.Invoke();
        }

        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); focused = false; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            h = Mathf.MoveTowards(h, focused ? 1f : 0f, dt * 9f);
            bump = Mathf.MoveTowards(bump, 0f, dt * 5f);
            float hs = h * h * (3f - 2f * h);
            if (band != null) band.color = new Color(UIKit.Red.r, UIKit.Red.g, UIKit.Red.b, 0.42f * hs);
            if (bullet != null)
            {
                bullet.color = new Color(1f, 1f, 1f, hs);
                bullet.rectTransform.localScale = Vector3.one * Mathf.Max(0.01f, hs);
            }
            if (label != null) label.color = Color.Lerp(UIKit.Grey, UIKit.White, hs);
            if (valueText != null)
            {
                Color vc = Color.Lerp(new Color(0.8f, 0.79f, 0.77f), Color.white, hs);
                valueText.color = Color.Lerp(vc, UIKit.Red, bump * 0.8f);
            }
            float arrows = 0.28f + 0.72f * hs;
            if (prev != null) prev.color = new Color(1f, 1f, 1f, arrows);
            if (next != null) next.color = new Color(1f, 1f, 1f, arrows);
        }
    }

    // =========================================================================
    // Comandos na tela
    // =========================================================================

    /// <summary>Qual aparelho o jogador usou por último (as teclas mostradas acompanham).</summary>
    public static class InputGlyphs
    {
        static int lastFrame = -1;
        static bool pad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { lastFrame = -1; pad = false; }

        public static bool Gamepad { get { Poll(); return pad; } }

        public static void Poll()
        {
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            if (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame ||
                               gp.buttonWest.wasPressedThisFrame || gp.startButton.wasPressedThisFrame || gp.selectButton.wasPressedThisFrame ||
                               gp.leftShoulder.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame ||
                               gp.dpad.ReadValue().sqrMagnitude > 0.25f || gp.leftStick.ReadValue().sqrMagnitude > 0.3f || gp.rightStick.ReadValue().sqrMagnitude > 0.3f))
                pad = true;
            var kb = Keyboard.current;
            var ms = Mouse.current;
            if ((kb != null && kb.anyKey.wasPressedThisFrame) || (ms != null && (ms.leftButton.wasPressedThisFrame || ms.delta.ReadValue().sqrMagnitude > 16f)))
                pad = false;
        }
    }

    /// <summary>
    /// Linha de comandos (embaixo à direita nos menus): "[ENTER] SELECT  [ESC] BACK". Cada entrada tem a tecla do teclado
    /// e a do gamepad; a linha se refaz quando o jogador troca de aparelho. Alinhada pela direita (ou pela esquerda).
    /// </summary>
    public class PromptBar : MonoBehaviour
    {
        public struct Entry
        {
            public string key, pad, label;
            public Entry(string key, string pad, string label) { this.key = key; this.pad = pad; this.label = label; }
        }

        Entry[] entries = new Entry[0];
        bool builtPad, built, alignLeft;
        int size = 22;
        RectTransform row;

        public static PromptBar Create(RectTransform rt, bool alignLeft = false, int size = 22, params Entry[] entries)
        {
            var p = rt.gameObject.AddComponent<PromptBar>();
            p.alignLeft = alignLeft;
            p.size = size;
            p.entries = entries ?? new Entry[0];
            p.Rebuild();
            return p;
        }

        public void Set(params Entry[] e)
        {
            entries = e ?? new Entry[0];
            Rebuild();
        }

        void Update()
        {
            if (InputGlyphs.Gamepad != builtPad || !built) Rebuild();
        }

        void Rebuild()
        {
            builtPad = InputGlyphs.Gamepad;
            built = true;
            if (row != null) Destroy(row.gameObject);
            var rt = (RectTransform)transform;
            row = UIKit.Rect("Row", rt, new Vector2(alignLeft ? 0f : 1f, 0.5f), new Vector2(alignLeft ? 0f : 1f, 0.5f), new Vector2(alignLeft ? 0f : 1f, 0.5f), Vector2.zero, new Vector2(10f, rt.rect.height > 1f ? rt.rect.height : 36f));
            float x = 0f;
            float capH = Mathf.Round(size * 1.32f);
            var widths = new List<float>();
            var items = new List<RectTransform>();
            foreach (var e in entries)
            {
                string k = builtPad ? e.pad : e.key;
                if (string.IsNullOrEmpty(k)) continue;
                var item = UIKit.Rect("Prompt", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, capH));
                float ix = 0f;
                foreach (var part in k.Split('|'))
                {
                    var cap = UIKit.KeyGlyph(item, part, ix, 0f, capH);
                    ix += cap.sizeDelta.x + 4f;
                }
                ix += 6f;
                var lbl = UIKit.Label(UIKit.Rect("Label", item, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(ix, 0f), new Vector2(400f, capH)),
                    e.label, size, TextAnchor.MiddleLeft, UIKit.White, Face.Condensed, 0.8f, true);
                float lw = lbl.preferredWidth + Mathf.Max(0, e.label.Length - 1) * 0.8f;
                lbl.rectTransform.sizeDelta = new Vector2(lw + 4f, capH);
                float w = ix + lw;
                item.sizeDelta = new Vector2(w, capH);
                items.Add(item);
                widths.Add(w);
            }
            float gap = size * 1.4f;
            float total = 0f;
            for (int i = 0; i < widths.Count; i++) total += widths[i] + (i > 0 ? gap : 0f);
            x = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                items[i].anchoredPosition = new Vector2(x, 0f);
                x += widths[i] + gap;
            }
            row.sizeDelta = new Vector2(Mathf.Max(10f, total), row.sizeDelta.y);
        }
    }
}
