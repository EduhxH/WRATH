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
    /// Cada linha mostra a tecla (rato/teclado e comando), o nome e o que o golpe faz. Quando o jogador usa
    /// o golpe, a linha acende e ganha uma marca. O painel some sozinho quando todas foram usadas, depois de
    /// um tempo, ou quando a transição da água começa (Hide()).
    /// </summary>
    public class SwordTutorial : MonoBehaviour
    {
        struct Move
        {
            public string key, pad, name, desc;
        }

        static readonly Move[] Moves =
        {
            new Move { key = "M1", pad = "RT", name = "SLASH", desc = "Three-hit combo. The third blow falls from above. Cuts projectiles." },
            new Move { key = "M2", pad = "LT", name = "STAB", desc = "A quick jab, without moving." },
            new Move { key = "HOLD M2", pad = "HOLD LT", name = "THRUST", desc = "Charge, then release to lunge forward. Costs 1 stamina." },
            new Move { key = "F", pad = "RB", name = "PARRY", desc = "Sends projectiles back, interrupts attacks and heals you." },
        };

        [Tooltip("Segundos até o painel sumir sozinho, mesmo sem usar todos os golpes.")]
        public float lifetime = 20f;

        WrathPlayer player;
        CanvasGroup group;
        RectTransform panel;
        readonly bool[] used = new bool[Moves.Length];
        readonly Image[] caps = new Image[Moves.Length];
        readonly Text[] names = new Text[Moves.Length];
        readonly Image[] marks = new Image[Moves.Length];
        readonly float[] flash = new float[Moves.Length];
        float shownAt, allUsedAt = -1f, altDownAt = -1f;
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
            const float rowH = 96f, top = 112f;
            float h = top + Moves.Length * rowH + 24f;
            panel = UIKit.Rect("Panel", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 30f), new Vector2(640f, h));
            UIKit.Glass(root, "Panel", panel, UIKit.GlassBg, 0.3f);

            var title = UIKit.Text(UIKit.TopLeft(panel, "Title", 30f, 18f, 600f, 52f), "SWORD OF EDEN", 40, TextAnchor.MiddleLeft, Color.white, true, true);
            var ta = title.GetComponent<AnimatedText>();
            ta.gradient = true;
            ta.top = new Color(1f, 0.82f, 0.45f);
            ta.bottom = new Color(0.8f, 0.35f, 0.1f);
            ta.tracking = 5f;
            ta.revealStagger = 0.04f;
            UIKit.Text(UIKit.TopLeft(panel, "Sub", 32f, 68f, 600f, 28f), "THE RELIC ANSWERS YOUR HAND", 18, TextAnchor.MiddleLeft, UIKit.Ash, false);
            UIKit.Image(panel, "Line", new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, 0.55f), UIKit.TopLeft(panel, "Line", 30f, 100f, 580f, 2f));

            for (int i = 0; i < Moves.Length; i++)
            {
                var m = Moves[i];
                float y = top + i * rowH;
                // tecla do rato/teclado (grande) e do comando (pequena, embaixo)
                var capRt = UIKit.TopLeft(panel, "Key" + i, 28f, y + 8f, 150f, 52f);
                caps[i] = UIKit.Glass(panel, "Key" + i, capRt, new Color(0.3f, 0.06f, 0.05f, 0.9f));
                UIKit.Text(UIKit.Stretch("KeyText", capRt), m.key, m.key.Length > 3 ? 22 : 28, TextAnchor.MiddleCenter, UIKit.Bone, false);
                UIKit.Text(UIKit.TopLeft(panel, "Pad" + i, 28f, y + 62f, 150f, 22f), m.pad, 15, TextAnchor.MiddleCenter, UIKit.Faint, false);
                names[i] = UIKit.Text(UIKit.TopLeft(panel, "Name" + i, 200f, y + 4f, 380f, 38f), m.name, 30, TextAnchor.MiddleLeft, UIKit.Bone, true);
                UIKit.Paragraph(UIKit.TopLeft(panel, "Desc" + i, 202f, y + 42f, 400f, 50f), m.desc, 18, TextAnchor.UpperLeft, UIKit.Ash);
                marks[i] = UIKit.Image(panel, "Mark" + i, UIKit.Ember, UIKit.TopLeft(panel, "Mark" + i, 596f, y + 14f, 24f, 24f), UIKit.DiamondSprite);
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
                if ((allUsedAt > 0f && now - allUsedAt > 1.6f) || now - shownAt > lifetime) closing = true;
            }

            // entra deslizando da esquerda; sai com fade
            float target = closing ? 0f : 1f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, dt * (closing ? 1.6f : 2.5f));
            panel.anchoredPosition = new Vector2(Mathf.Lerp(-80f, 56f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - shownAt) / 0.5f))), 30f);
            for (int i = 0; i < Moves.Length; i++)
            {
                if (flash[i] <= 0f) continue;
                flash[i] = Mathf.Max(0f, flash[i] - dt * 2f);
                caps[i].color = Color.Lerp(new Color(0.75f, 0.14f, 0.08f, 0.95f), new Color(1f, 0.7f, 0.35f, 1f), flash[i]);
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
            names[i].color = UIKit.Ember;
        }
    }
}
