using UnityEngine;
using UnityEngine.UI;
using Wrath.UI;

namespace Wrath.Act3
{
    /// <summary>
    /// HUD da perseguição, por cima do WrathHUD normal (que continua mostrando vida e estamina):
    /// no alto e no meio, o destino e a distância ("TEMPLE · 120 M"), a barra inclinada dourada do caminho e, menor,
    /// a vermelha da proximidade do anjo (pulsa quando ele está colado); avisos rápidos numa pincelada ("CLOSE CALL",
    /// "SEAL", "DON'T STOP"); dica de controle com as teclas desenhadas; e o fade (preto na entrada, branco no templo).
    /// Canvas com sortingOrder 90: o fade fica embaixo do título grande e da tela de morte do WrathHUD (100); a HUD de
    /// jogo do WrathHUD (vida, arma, estilo, mira) some junto com o fade (WrathHUD.Cover).
    /// </summary>
    public class ChaseHUD : MonoBehaviour
    {
        static readonly Color Path = new Color(0.98f, 0.74f, 0.27f);

        Canvas canvas;
        CanvasGroup uiGroup, topGroup;
        Text distText, chaseLabel;
        SlantBar journey, chase;
        InkPop pop;
        HintPlate hintPlate;
        CanvasGroup hintGroup;
        Image fade;
        float hintUntil;
        int shownMeters = -1;
        Color fadeFrom, fadeTo;
        float fadeT = 1f, fadeTime = 1f;

        ChaseRunner runner;
        BossPursuitAI angel;
        ChunkSpawner spawner;

        public bool Visible
        {
            get => canvas != null && canvas.enabled;
            set { if (canvas != null) canvas.enabled = value; }
        }

        /// <summary>Barra e distância (escondidas na queda de entrada).</summary>
        public bool ShowTracker { get; set; }

        public static ChaseHUD Create(ChaseRunner r, BossPursuitAI a, ChunkSpawner s)
        {
            var go = new GameObject("[ChaseHUD]");
            var hud = go.AddComponent<ChaseHUD>();
            hud.runner = r;
            hud.angel = a;
            hud.spawner = s;
            hud.Build();
            return hud;
        }

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)transform;

            fade = UIKit.Image(root, "Fade", new Color(0f, 0f, 0f, 0f));
            // tudo menos o fade: some por baixo dos menus
            var ui = UIKit.Stretch("UI", root);
            uiGroup = ui.gameObject.AddComponent<CanvasGroup>();
            uiGroup.blocksRaycasts = false;

            // topo: destino e distância, a barra do caminho e a da proximidade do anjo
            var top = UIKit.Rect("Tracker", ui, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(640f, 150f));
            top.gameObject.AddComponent<Canvas>();   // muda todo frame: só ela é remontada
            topGroup = top.gameObject.AddComponent<CanvasGroup>();
            topGroup.alpha = 0f;
            var line = UIKit.Rect("Line", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640f, 50f));
            UIKit.Caption(UIKit.Rect("Dest", line, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, -2f), new Vector2(300f, 30f)),
                "TEMPLE", 20, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.8f), true);
            distText = HudKit.Number(UIKit.Rect("Dist", line, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(300f, 50f)),
                "0 M", 46, TextAnchor.MiddleLeft, Color.white);
            journey = SlantBar.Create(UIKit.Rect("Journey", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(560f, 24f)),
                Path, HudKit.Slant, 10, new Color(1f, 1f, 1f, 0.7f), 4f);
            journey.Snap(0f);
            chase = SlantBar.Create(UIKit.Rect("Proximity", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(420f, 16f)),
                UIKit.Red, HudKit.Slant, 8, new Color(1f, 0.9f, 0.8f, 0.7f), 3f);
            chase.Snap(0f);
            chaseLabel = UIKit.Caption(UIKit.Rect("Label", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(520f, 26f)),
                "IT FOLLOWS", 17, TextAnchor.MiddleCenter, UIKit.Ash, true);

            // avisos numa pincelada, no lugar do cartão de título (esperam o cartão sair)
            pop = InkPop.Create(UIKit.Rect("Pop", ui, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1200f, 120f)), 62);

            // dica de controle com as teclas desenhadas
            var hint = UIKit.Rect("Hint", ui, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 244f), new Vector2(1600f, 70f));
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintPlate = HintPlate.Create(hint, 26);
        }

        public void Pop(string text, Color color, float duration = 0.9f) => pop.Show(text, color, duration);

        public void Hint(string text, float duration)
        {
            hintPlate.SetText(text);
            hintUntil = Time.unscaledTime + duration;
        }

        /// <summary>Escurece (ou clareia) a tela inteira em 'seconds'.</summary>
        public void FadeTo(float alpha, float seconds)
        {
            fadeFrom = fade.color;
            fadeTo = new Color(fade.color.r, fade.color.g, fade.color.b, Mathf.Clamp01(alpha));
            fadeTime = Mathf.Max(0.01f, seconds);
            fadeT = 0f;
        }

        /// <summary>Igual, trocando a cor do fade (preto na entrada, branco na luz do templo).</summary>
        public void FadeTo(float alpha, float seconds, Color color)
        {
            // transparente: troca a cor na hora; visível: a cor também faz a transição (branco → preto)
            if (fade.color.a < 0.01f) fade.color = new Color(color.r, color.g, color.b, 0f);
            fadeFrom = fade.color;
            fadeTo = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
            fadeTime = Mathf.Max(0.01f, seconds);
            fadeT = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            uiGroup.alpha = Mathf.MoveTowards(uiGroup.alpha, WrathMenu.Covering ? 0f : 1f, dt * 10f);
            var whud = WrathHUD.Instance;
            if (whud != null) whud.Cover = fade.color.a;   // sob o branco/preto, a HUD de jogo some junto
            topGroup.alpha = Mathf.MoveTowards(topGroup.alpha, ShowTracker ? 1f : 0f, dt * 3f);
            if (runner != null && spawner != null)
            {
                int meters = Mathf.Max(0, Mathf.CeilToInt(spawner.DoorZ - runner.transform.position.z));
                if (meters != shownMeters)
                {
                    shownMeters = meters;
                    distText.text = meters + " M";
                }
            }
            if (runner != null && spawner != null && spawner.DoorZ > 0f)
                journey.Value = Mathf.Clamp01(runner.transform.position.z / spawner.DoorZ);
            float c = angel != null ? angel.Closeness : 0f;
            chase.Value = c;
            chase.Danger = c > 0.7f ? (c - 0.7f) / 0.3f : 0f;
            chaseLabel.color = Color.Lerp(UIKit.Ash, new Color(1f, 0.3f, 0.28f), c);

            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, Time.unscaledTime < hintUntil ? 1f : 0f, dt * 2.5f);

            if (fadeT < 1f)
            {
                fadeT = Mathf.Min(1f, fadeT + dt / fadeTime);
                fade.color = Color.Lerp(fadeFrom, fadeTo, fadeT);
            }
        }
    }
}
