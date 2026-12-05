using UnityEngine;
using UnityEngine.UI;
using Wrath.UI;

namespace Wrath.Act3
{
    /// <summary>
    /// HUD da perseguição, por cima do WrathHUD normal (que continua mostrando vida e estamina):
    /// distância até a porta do templo, barra de proximidade do anjo (pulsa quando ele está colado),
    /// avisos rápidos ("CLOSE CALL", "SEAL", "DON'T STOP"), dica de controle e o fade (preto na entrada, branco no templo).
    /// Canvas com sortingOrder 90: o fade fica embaixo do título grande e da tela de morte do WrathHUD (100).
    /// </summary>
    public class ChaseHUD : MonoBehaviour
    {
        Canvas canvas;
        CanvasGroup topGroup;
        Text exitText, chaseLabel;
        GothicMeter journey, chase;
        Text popText;
        GothicPlaque hintPlaque;
        CanvasGroup popGroup, hintGroup;
        Image fade;
        float popUntil, popDuration = 1f, hintUntil;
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

            // topo (estilo gótico): distância até o templo, o caminho em vidro dourado e o anjo em vidro carmesim
            var top = UIKit.Rect("Tracker", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(640f, 170f));
            topGroup = top.gameObject.AddComponent<CanvasGroup>();
            topGroup.alpha = 0f;
            exitText = UIKit.Text(UIKit.Rect("Exit", top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 46f)),
                "", 36, TextAnchor.MiddleCenter, UIKit.Bone);
            journey = GothicMeter.Create(UIKit.Rect("Journey", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(560f, 32f)),
                new Color(1f, 0.8f, 0.32f), 10, true, true);
            chase = GothicMeter.Create(UIKit.Rect("Proximity", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(440f, 28f)),
                UIKit.Crimson, 8, false, true, true);
            chaseLabel = UIKit.Text(UIKit.Rect("Label", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(520f, 30f)),
                "IT FOLLOWS", 20, TextAnchor.MiddleCenter, UIKit.Ash, false);

            // avisos no meio: entram como título de missão
            var pop = UIKit.Rect("Pop", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1200f, 90f));
            popGroup = pop.gameObject.AddComponent<CanvasGroup>();
            popGroup.alpha = 0f;
            popText = UIKit.Text(pop, "", 60, TextAnchor.MiddleCenter, UIKit.Crimson, true, true);
            UIKit.TitleIn(popText.GetComponent<AnimatedText>()).revealDuration = 0.35f;

            // dica de controle numa placa de metal
            var hint = UIKit.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(1600f, 50f));
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintPlaque = GothicPlaque.Create(hint, 26, UIKit.Bone);
        }

        public void Pop(string text, Color color, float duration = 0.9f)
        {
            popText.text = text;
            popText.color = color;
            popUntil = Time.unscaledTime + duration;
            popDuration = duration;
            popGroup.alpha = 1f;
            popText.rectTransform.localScale = Vector3.one * 1.25f;
            popText.GetComponent<AnimatedText>().Restart();
        }

        public void Hint(string text, float duration)
        {
            hintPlaque.SetText(text);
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

            topGroup.alpha = Mathf.MoveTowards(topGroup.alpha, ShowTracker ? 1f : 0f, dt * 3f);
            if (runner != null && spawner != null)
            {
                int meters = Mathf.Max(0, Mathf.CeilToInt(spawner.DoorZ - runner.transform.position.z));
                exitText.text = "<color=#e8d6a8>TEMPLE</color>  ·  " + meters + " M";
            }
            if (runner != null && spawner != null && spawner.DoorZ > 0f)
                journey.Value = Mathf.Clamp01(runner.transform.position.z / spawner.DoorZ);
            float c = angel != null ? angel.Closeness : 0f;
            chase.Value = c;
            chase.Danger = c > 0.7f ? (c - 0.7f) / 0.3f : 0f;
            chaseLabel.color = Color.Lerp(UIKit.Ash, UIKit.Crimson, c);

            // aviso: aparece grande e encolhe; some no fim
            float left = popUntil - Time.unscaledTime;
            popGroup.alpha = left > 0f ? Mathf.Clamp01(left / Mathf.Min(0.3f, popDuration)) : 0f;
            popText.rectTransform.localScale = Vector3.Lerp(popText.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-14f * dt));

            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, Time.unscaledTime < hintUntil ? 1f : 0f, dt * 2.5f);

            if (fadeT < 1f)
            {
                fadeT = Mathf.Min(1f, fadeT + dt / fadeTime);
                fade.color = Color.Lerp(fadeFrom, fadeTo, fadeT);
            }
        }
    }
}
