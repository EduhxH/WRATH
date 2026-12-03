using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Wrath.UI
{
    /// <summary>
    /// Peças de UI geradas por código (uGUI), no mesmo estilo da HUD: texto grosso com contorno,
    /// vermelho-sangue e dourado. Funciona com mouse, teclado (setas/Enter) e gamepad (D-pad/A).
    /// </summary>
    public static class UIKit
    {
        public static readonly Color Blood = new Color(0.78f, 0.05f, 0.06f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.35f);
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f);
        public static readonly Color Faint = new Color(1f, 1f, 1f, 0.35f);
        public static readonly Color PanelBg = new Color(0f, 0f, 0f, 0.72f);

        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Garante um EventSystem com o módulo do Input System (cliques e navegação).</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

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

        public static Image Image(Transform parent, string name, Color color, RectTransform rt = null)
        {
            if (rt == null) rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(RectTransform rt, string text, int size, TextAnchor anchor, Color color, bool outline = true)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.85f);
                o.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        /// <summary>Texto que quebra linha (descrições).</summary>
        public static Text Paragraph(RectTransform rt, string text, int size, TextAnchor anchor, Color color)
        {
            var t = Text(rt, text, size, anchor, color, false);
            t.fontStyle = FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        static ColorBlock MenuColors(Color normal)
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = normal;
            c.highlightedColor = Gold;
            c.selectedColor = Gold;
            c.pressedColor = Blood;
            c.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.06f;
            return c;
        }

        /// <summary>Botão de texto. O texto fica dourado ao passar o mouse / selecionar com o gamepad.</summary>
        public static Button Button(RectTransform rt, string label, int size, UnityAction onClick, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);   // área clicável invisível
            var txtRt = Stretch("Label", rt);
            var t = Text(txtRt, label, size, anchor, Color.white);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            b.colors = MenuColors(new Color(1f, 1f, 1f, 0.82f));
            if (onClick != null) b.onClick.AddListener(onClick);
            rt.gameObject.AddComponent<MenuItemFx>().label = txtRt;
            return b;
        }

        public static Text LabelOf(Button b) => b.GetComponentInChildren<Text>();

        /// <summary>Linha de configuração: rótulo à esquerda, "&lt; valor &gt;" à direita e barra opcional.</summary>
        public static UIStepper Stepper(Transform parent, string name, string label, Func<string> display, Action<int> step, Func<float> fill = null)
        {
            var row = Rect(name, parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 54f));
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);

            var bg = Image(row, "Highlight", new Color(1f, 0.8f, 0.35f, 0f));
            var lbl = Text(Rect("Label", row, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(-18f, 0f)), label, 26, TextAnchor.MiddleLeft, Color.white);

            var valueArea = Rect("Value", row, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var minus = Button(Rect("Prev", valueArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(56f, 0f)), "<", 30, null, TextAnchor.MiddleCenter);
            var plus = Button(Rect("Next", valueArea, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(56f, 0f)), ">", 30, null, TextAnchor.MiddleCenter);
            var val = Text(Rect("Text", valueArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-130f, 0f)), "", 26, TextAnchor.MiddleCenter, UIKit.Gold);

            Image barFill = null;
            if (fill != null)
            {
                var barBg = Image(valueArea, "BarBg", new Color(1f, 1f, 1f, 0.12f),
                    Rect("BarBg", valueArea, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-6f, 6f), new Vector2(-150f, 4f)));
                barFill = Image(barBg.rectTransform, "Fill", UIKit.Gold);
            }

            var s = row.gameObject.AddComponent<UIStepper>();
            s.Setup(lbl, val, bg, barFill, display, step, fill);
            minus.onClick.AddListener(() => s.Step(-1));
            plus.onClick.AddListener(() => s.Step(1));
            var nav = new Navigation { mode = Navigation.Mode.None };
            minus.navigation = nav;
            plus.navigation = nav;
            return s;
        }

        /// <summary>Liga a navegação vertical (setas/D-pad) de uma lista de itens, em ordem.</summary>
        public static void ChainVertical(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var n = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = items[(i - 1 + items.Length) % items.Length],
                    selectOnDown = items[(i + 1) % items.Length],
                };
                if (items[i] is UIStepper) { n.selectOnLeft = null; n.selectOnRight = null; }
                items[i].navigation = n;
            }
        }
    }

    /// <summary>Marcador "&gt;" e leve deslocamento quando o item está em foco.</summary>
    public class MenuItemFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public RectTransform label;
        bool hover, selected;
        float t;

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            var sel = GetComponent<Selectable>();
            if (sel != null && sel.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerExit(PointerEventData e) => hover = false;
        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = false;

        void OnDisable() { hover = selected = false; t = 0f; if (label != null) label.anchoredPosition = Vector2.zero; }

        void Update()
        {
            t = Mathf.MoveTowards(t, hover || selected ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            if (label != null) label.anchoredPosition = new Vector2(14f * t, 0f);
        }
    }

    /// <summary>
    /// Opção com valores: setas esquerda/direita (teclado, D-pad), Enter/A avança, clique nos "&lt; &gt;".
    /// </summary>
    public class UIStepper : Selectable, ISubmitHandler, IPointerEnterHandler
    {
        Text label, valueText;
        Image highlight, barFill;
        Func<string> display;
        Action<int> step;
        Func<float> fill;
        bool focused;

        public void Setup(Text label, Text valueText, Image highlight, Image barFill, Func<string> display, Action<int> step, Func<float> fill)
        {
            this.label = label; this.valueText = valueText; this.highlight = highlight; this.barFill = barFill;
            this.display = display; this.step = step; this.fill = fill;
            targetGraphic = highlight;
            transition = Transition.None;
            Refresh();
        }

        public void Step(int dir)
        {
            step?.Invoke(dir);
            Refresh();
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
            if (highlight != null)
            {
                var c = highlight.color;
                c.a = Mathf.MoveTowards(c.a, focused ? 0.12f : 0f, Time.unscaledDeltaTime * 2f);
                highlight.color = c;
            }
            if (label != null) label.color = focused ? UIKit.Gold : Color.white;
        }
    }
}
