using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Player;
using Wrath.UI;
using Wrath.Weapons;

namespace Wrath.Levels
{
    /// <summary>
    /// Painel das habilidades da Espada do Éden: aparece quando o jogador pega a espada no altar (Ato 1).
    /// Caixa de tinta preta com o cabeçalho vermelho carimbado; cada linha mostra a tecla (a do teclado/rato ou a do
    /// gamepad, conforme o aparelho em uso), o nome e o que o golpe faz. Quando o jogador usa o golpe, a linha pisca e
    /// a caixinha da direita enche. O painel some sozinho quando todas foram usadas, depois de um tempo, ou quando a
    /// transição da água começa (Hide()).
    /// </summary>
    public class SwordTutorial : MonoBehaviour
    {
        struct Move
        {
            public string keys, name, desc;
        }

        static readonly Move[] Moves =
        {
            new Move { keys = "[M1|RT]", name = "SLASH", desc = "Three-hit combo. The third blow falls from above. Cuts projectiles." },
            new Move { keys = "[M2|LT]", name = "STAB", desc = "A quick jab, without moving." },
            new Move { keys = "HOLD [M2|LT]", name = "THRUST", desc = "Charge, then release to lunge forward. Costs 1 stamina." },
            new Move { keys = "[F|RB]", name = "PARRY", desc = "Sends projectiles back, interrupts attacks and heals you." },
        };

        [Tooltip("Segundos até o painel sumir sozinho, mesmo sem usar todos os golpes.")]
        public float lifetime = 20f;

        WrathPlayer player;
        CanvasGroup group;
        RectTransform panel;
        readonly bool[] used = new bool[Moves.Length];
        readonly Image[] bands = new Image[Moves.Length];
        readonly Text[] names = new Text[Moves.Length];
        readonly Image[] marks = new Image[Moves.Length];
        readonly float[] flash = new float[Moves.Length];
        float shownAt, aliveT, allUsedAt = -1f, altDownAt = -1f;
        bool closing;

        public static SwordTutorial Show(WrathPlayer player)
        {
            var t = new GameObject("[SwordTutorial]").AddComponent<SwordTutorial>();
            t.player = player;
            t.Build();
            return t;
        }

        /// <summary>Some com fade (ex.: o jogador entrou na água).</summary>
        public void Hide() => closing = true;

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;   // acima do HUD (100), abaixo do clarão da água (150) e dos menus (200)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var root = (RectTransform)transform;
            const float rowH = 90f, top = 142f, w = 660f;
            float h = top + Moves.Length * rowH + 18f;
            panel = UIKit.Rect("Panel", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 30f), new Vector2(w, h));
            // caixa de tinta (as bordas roídas passam um pouco do painel)
            var ink = UIKit.Stretch("Ink", panel);
            ink.offsetMin = new Vector2(-34f, -30f);
            ink.offsetMax = new Vector2(40f, 26f);
            UIKit.Raw(ink, "Texture", UIKit.InkTexture(740, 560, UIKit.InkShape.Box, 13), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.93f));

            UIKit.Header(UIKit.TopLeft(panel, "Title", 26f, 14f, 620f, 72f), "SWORD OF EDEN", 66);
            UIKit.Caption(UIKit.TopLeft(panel, "Sub", 32f, 86f, 600f, 24f), "THE RELIC ANSWERS YOUR HAND", 16, TextAnchor.MiddleLeft, UIKit.Grey);
            UIKit.Image(panel, "Rule", new Color(UIKit.Red.r, UIKit.Red.g, UIKit.Red.b, 0.85f), UIKit.TopLeft(panel, "Rule", 32f, 122f, 590f, 2f), UIKit.FadeRight);

            for (int i = 0; i < Moves.Length; i++)
            {
                var m = Moves[i];
                float y = top + i * rowH;
                bands[i] = UIKit.Image(panel, "Band" + i, new Color(UIKit.Red.r, UIKit.Red.g, UIKit.Red.b, 0f), UIKit.TopLeft(panel, "Band" + i, 20f, y, 620f, rowH - 8f), UIKit.FadeRight);
                // tecla (teclado/rato ou gamepad, conforme o aparelho em uso)
                KeyLine.Create(UIKit.TopLeft(panel, "Key" + i, 28f, y + 4f, 150f, 40f), m.keys, 24, UIKit.White);
                names[i] = UIKit.Label(UIKit.TopLeft(panel, "Name" + i, 196f, y + 2f, 380f, 40f), m.name, 32, TextAnchor.MiddleLeft, UIKit.White, Face.Condensed, 1.5f, false);
                UIKit.Paragraph(UIKit.TopLeft(panel, "Desc" + i, 197f, y + 42f, 400f, 44f), m.desc, 18, TextAnchor.UpperLeft, new Color(0.7f, 0.68f, 0.66f));
                // caixinha: enche quando o golpe é usado
                var box = UIKit.TopLeft(panel, "Box" + i, 604f, y + 10f, 24f, 24f);
                UIKit.Image(box, "Frame", new Color(1f, 1f, 1f, 0.55f), null, UIKit.SquareOutline, true);
                marks[i] = UIKit.Image(box, "Fill", UIKit.Red, UIKit.Stretch("Fill", box, 5f));
                marks[i].enabled = false;
            }
            shownAt = Time.unscaledTime;
        }

        void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (!closing)
            {
                DetectMoves();
                bool allUsed = true;
                foreach (bool u in used) allUsed &= u;
                if (allUsed && allUsedAt < 0f) allUsedAt = now;
                if ((allUsedAt > 0f && now - allUsedAt > 1.6f) || aliveT > lifetime) closing = true;
            }

            // entra deslizando da esquerda; sai com fade; some por baixo dos menus (e o tempo não corre)
            bool covered = WrathMenu.Covering;
            if (!covered) aliveT += dt;
            float target = closing || covered ? 0f : 1f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, dt * (closing ? 1.6f : covered ? 10f : 2.5f));
            panel.anchoredPosition = new Vector2(Mathf.Lerp(-80f, 56f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - shownAt) / 0.5f))), 30f);
            for (int i = 0; i < Moves.Length; i++)
            {
                if (flash[i] <= 0f) continue;
                flash[i] = Mathf.Max(0f, flash[i] - dt * 2.2f);
                bands[i].color = new Color(UIKit.Red.r, UIKit.Red.g, UIKit.Red.b, 0.55f * flash[i]);
                names[i].color = Color.Lerp(new Color(1f, 0.4f, 0.38f), Color.white, flash[i]);
            }
            if (closing && group.alpha <= 0f) Destroy(gameObject);
        }

        /// <summary>Lê o input direto (o painel é só visual: não muda o que os botões fazem).</summary>
        void DetectMoves()
        {
            if (player == null || player.Health.IsDead || !WrathInput.GameplayEnabled) return;
            var sword = player.Weapons.Current as SwordOfEden;
            if (sword != null)
            {
                if (WrathInput.FirePressed) Mark(0);
                if (WrathInput.AltFirePressed) altDownAt = Time.time;
                if (WrathInput.AltFireReleased && altDownAt >= 0f)
                {
                    Mark(Time.time - altDownAt >= sword.thrustChargeTime ? 2 : 1);
                    altDownAt = -1f;
                }
            }
            if (WrathInput.ParryPressed) Mark(3);
        }

        void Mark(int i)
        {
            if (used[i]) return;
            used[i] = true;
            flash[i] = 1f;
            marks[i].enabled = true;
        }
    }
}
