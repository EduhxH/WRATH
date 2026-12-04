using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Enemies;

namespace Wrath.UI
{
    /// <summary>
    /// Barra de vida do chefe, animada, com moldura de pixel art (HudArt):
    /// - entrada: a moldura desce, a vida enche da esquerda para a direita com um brilho na ponta;
    /// - vida "líquida": sangue escorrendo dentro da barra e um reflexo que passa de tempos em tempos;
    /// - dano: a moldura treme, a barra pisca e solta lascas na ponta; a parte perdida esvazia devagar;
    /// - olhos das caveiras (fase 2) / gemas e auréola (fase 1) brilham e pulsam;
    /// - vida baixa (&lt;25%): a barra bate como um coração; troca de fase: clarão e lascas pela moldura toda;
    /// - morte: a moldura racha e cai.
    /// </summary>
    public class BossBar : MonoBehaviour
    {
        const float S = 3f;   // escala da pixel art

        CanvasGroup group;
        RectTransform frameRt, interior, fill, ghost, shine, flowRt;
        Image frame, frameFlash, fillImg, hitFlash, backGlow;
        RawImage flow;
        Text nameText;
        readonly List<Image> glows = new List<Image>();
        readonly List<Vector2> glowPts = new List<Vector2>();

        struct Chip { public RectTransform rt; public Image img; public Vector2 vel; public float life, max; }
        readonly List<Chip> chips = new List<Chip>();

        EnemyHealth boss;
        FallenAngelBoss angel;
        bool fallen;
        float intro = 1f, shown, ghostValue, ghostHold, lastHealth, shake, flashT, hitT, shineT = -1f, nextShine, deadT, flowScroll;

        static Sprite glowDot;
        static Texture2D flowTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { glowDot = null; flowTex = null; }

        public static BossBar Create(RectTransform root)
        {
            var panel = UIKit.Rect("BossBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f),
                new Vector2(HudArt.FrameW * S, HudArt.FrameH * S + 44f));
            panel.gameObject.AddComponent<Canvas>();   // anima todo frame (sangue, brilho): só ela é remontada
            var bar = panel.gameObject.AddComponent<BossBar>();
            bar.Build(panel);
            return bar;
        }

        void Build(RectTransform panel)
        {
            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            nameText = UIKit.Text(UIKit.Rect("Name", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 42f)),
                "BOSS", 30, TextAnchor.MiddleCenter, UIKit.Bone, true, true);
            var na = nameText.GetComponent<AnimatedText>();
            na.reveal = false;
            na.tracking = 5f;

            frameRt = UIKit.Rect("Frame", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(HudArt.FrameW * S, HudArt.FrameH * S));
            var r = HudArt.Interior;
            interior = UIKit.Rect("Interior", frameRt, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(r.xMin * S, r.yMin * S), new Vector2(r.width * S, r.height * S));

            backGlow = UIKit.Image(frameRt, "BackGlow", new Color(1f, 0.1f, 0.05f, 0f), null, UIKit.GlowSprite, true);
            backGlow.rectTransform.SetAsFirstSibling();
            var bg = backGlow.rectTransform;
            bg.anchorMin = bg.anchorMax = Vector2.zero;
            bg.pivot = Vector2.zero;
            bg.anchoredPosition = new Vector2(r.xMin * S - 30f, r.yMin * S - 30f);
            bg.sizeDelta = new Vector2(r.width * S + 60f, r.height * S + 60f);

            interior.gameObject.AddComponent<RectMask2D>();
            UIKit.Image(interior, "Bg", new Color(0.05f, 0f, 0.01f, 0.94f));
            ghost = UIKit.Image(interior, "Ghost", new Color(1f, 0.88f, 0.82f, 0.85f)).rectTransform;
            fillImg = UIKit.Image(interior, "Fill", Color.white, null, HudArt.FillSprite);
            fill = fillImg.rectTransform;
            flow = UIKit.Stretch("Flow", fill).gameObject.AddComponent<RawImage>();
            flow.texture = FlowTexture;
            flow.color = new Color(1f, 0.55f, 0.45f, 0.32f);
            flow.raycastTarget = false;
            flowRt = flow.rectTransform;
            hitFlash = UIKit.Image(fill, "HitFlash", new Color(1f, 1f, 1f, 0f));
            shine = UIKit.Image(interior, "Shine", new Color(1f, 0.9f, 0.85f, 0.55f),
                UIKit.Rect("Shine", interior, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-200f, 0f), new Vector2(90f, 0f)), UIKit.ShineSprite).rectTransform;
            UIKit.Image(interior, "PhaseNotch", new Color(1f, 1f, 1f, 0.7f),
                UIKit.Rect("PhaseNotch", interior, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 0f)));

            frame = UIKit.Image(frameRt, "Art", Color.white, null, HudArt.BossFrame(false));
            frameFlash = UIKit.Image(frameRt, "Flash", new Color(1f, 1f, 1f, 0f), null, frame.sprite);
            SetGlows(false);

            for (int i = 0; i < 32; i++)
            {
                var c = UIKit.Image(frameRt, "Chip", new Color(1f, 0.3f, 0.2f, 0f), UIKit.Rect("Chip", frameRt, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(S * 2f, S * 2f)));
                chips.Add(new Chip { rt = c.rectTransform, img = c });
            }
        }

        void SetGlows(bool fallenPhase)
        {
            foreach (var g in glows) if (g != null) Destroy(g.gameObject);
            glows.Clear();
            glowPts.Clear();
            glowPts.AddRange(HudArt.GlowPoints(fallenPhase));
            foreach (var p in glowPts)
            {
                float size = fallenPhase ? 30f : 54f;
                var g = UIKit.Image(frameRt, "Glow", new Color(1f, 0.2f, 0.1f, 0f),
                    UIKit.Rect("Glow", frameRt, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), p * S, new Vector2(size, size)), GlowDot);
                glows.Add(g);
            }
        }

        /// <summary>Mostra a barra para este chefe (com a animação de entrada).</summary>
        public void Bind(EnemyHealth b)
        {
            boss = b;
            angel = b != null ? b.GetComponent<FallenAngelBoss>() : null;
            nameText.text = b != null ? b.displayName : "";
            intro = 0f;
            shown = 0f;
            ghostValue = 0f;
            lastHealth = b != null ? b.Normalized : 0f;
            deadT = 0f;
            fallen = false;
            frame.sprite = HudArt.BossFrame(false);
            frameFlash.sprite = frame.sprite;
            SetGlows(false);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            if (boss == null)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, dt * 2f);
                return;
            }

            float health = boss.IsDead ? 0f : boss.Normalized;

            // troca de fase: moldura de caveiras, clarão e lascas pela barra toda
            bool nowFallen = angel != null && angel.Phase >= 2;
            if (nowFallen != fallen)
            {
                fallen = nowFallen;
                frame.sprite = HudArt.BossFrame(fallen);
                frameFlash.sprite = frame.sprite;
                SetGlows(fallen);
                flashT = 1f;
                shake = 1f;
                for (int i = 0; i < 18; i++) SpawnChip(new Vector2(Random.Range(HudArt.Interior.xMin, HudArt.Interior.xMax) * S, Random.Range(HudArt.Interior.yMin, HudArt.Interior.yMax + 8) * S), new Color(0.9f, 0.85f, 0.8f));
            }

            // entrada: moldura desce e a vida enche
            intro = Mathf.Min(1f, intro + dt / 1.7f);
            float dropK = Mathf.Clamp01(intro * 2.5f);
            float drop = (1f - dropK) * (1f - dropK) * 90f;
            float fillK = Mathf.Clamp01((intro - 0.25f) / 0.75f);
            fillK = 1f - (1f - fillK) * (1f - fillK);
            float target = Mathf.Min(health, fillK);

            // dano: tremida, flash, lascas; a parte perdida segura um instante e esvazia
            if (intro >= 1f && health < lastHealth - 0.0001f)
            {
                float dmg = lastHealth - health;
                shake = Mathf.Min(1f, shake + Mathf.Clamp(dmg * 14f, 0.18f, 0.8f));
                hitT = 1f;
                ghostHold = 0.45f;
                int n = Mathf.Clamp(Mathf.RoundToInt(dmg * 400f), 3, 12);
                for (int i = 0; i < n; i++) SpawnChip(new Vector2((HudArt.Interior.xMin + HudArt.Interior.width * health) * S, Random.Range(HudArt.Interior.yMin, HudArt.Interior.yMax) * S), new Color(1f, Random.Range(0.15f, 0.4f), 0.15f));
            }
            lastHealth = health;
            shown = intro < 1f ? target : health;
            ghostHold -= dt;
            if (ghostValue < shown || intro < 1f) ghostValue = shown;
            else if (ghostHold <= 0f) ghostValue = Mathf.MoveTowards(ghostValue, shown, dt * 0.35f);

            SetFill(fill, shown);
            SetFill(ghost, ghostValue);

            // sangue escorrendo e reflexo
            flowScroll += dt * 0.09f;
            float fw = Mathf.Max(1f, fill.rect.width);
            flow.uvRect = new Rect(flowScroll, 0f, fw / 240f, 1f);
            if (shineT < 0f && t >= nextShine) { shineT = 0f; nextShine = t + Random.Range(2.2f, 3.6f); }
            if (intro < 1f) shine.anchoredPosition = new Vector2(interior.rect.width * fillK, 0f);
            else if (shineT >= 0f)
            {
                shineT += dt * 0.9f;
                shine.anchoredPosition = new Vector2(Mathf.Lerp(-100f, interior.rect.width * shown + 60f, shineT), 0f);
                if (shineT >= 1f) shineT = -1f;
            }
            shine.gameObject.SetActive(intro < 1f || shineT >= 0f);

            // vida baixa: batimento
            float low = health < 0.25f && health > 0f ? 1f - health / 0.25f : 0f;
            float beat = low > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 7.5f)), 8f) * (0.6f + 0.4f * low) : 0f;
            fillImg.color = Color.Lerp(Color.white, new Color(1.4f, 0.8f, 0.8f), beat);
            backGlow.color = new Color(1f, 0.1f, 0.05f, 0.15f * low + beat * 0.6f + hitT * 0.35f);
            hitT = Mathf.MoveTowards(hitT, 0f, dt * 5f);
            hitFlash.color = new Color(1f, 1f, 1f, hitT * 0.55f);

            // brilhos: olhos das caveiras / gemas e auréola
            for (int i = 0; i < glows.Count; i++)
            {
                float pulse = 0.55f + 0.25f * Mathf.Sin(t * (fallen ? 3.2f : 1.6f) + i * 1.7f);
                Color c = fallen ? new Color(1f, 0.15f, 0.08f) : new Color(1f, 0.75f, 0.4f);
                float a = (pulse + beat * 0.8f + flashT * 0.5f) * Mathf.Clamp01(intro * 1.5f - 0.6f);
                glows[i].color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a) * (fallen ? 1f : 0.7f));
                glows[i].rectTransform.localScale = Vector3.one * (1f + beat * 0.5f);
            }

            flashT = Mathf.MoveTowards(flashT, 0f, dt * 1.4f);
            frameFlash.color = new Color(1f, 0.4f, 0.25f, flashT);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.6f);

            // morte: a moldura racha, cai girando e some
            float fall = 0f, tilt = 0f;
            if (boss.IsDead)
            {
                if (deadT == 0f)
                    for (int i = 0; i < 24; i++) SpawnChip(new Vector2(Random.Range(10f, HudArt.FrameW - 10f) * S, Random.Range(10f, HudArt.FrameH - 10f) * S), new Color(0.6f, 0.55f, 0.55f));
                deadT += dt;
                float k = Mathf.Max(0f, deadT - 0.6f);
                fall = k * k * 420f;
                tilt = k * k * 14f;
            }
            Vector2 jitter = shake > 0f ? new Vector2(Mathf.PerlinNoise(t * 40f, 1f) - 0.5f, Mathf.PerlinNoise(2f, t * 40f) - 0.5f) * 16f * shake * shake : Vector2.zero;
            frameRt.anchoredPosition = new Vector2(0f, drop - fall) + jitter;
            frameRt.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            float alphaTarget = boss.IsDead ? Mathf.Clamp01(1.8f - deadT) : 1f;
            group.alpha = Mathf.MoveTowards(group.alpha, alphaTarget, dt * 3f);
            if (boss.IsDead && deadT > 2f) boss = null;

            UpdateChips(dt);
        }

        void SetFill(RectTransform rt, float v)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        void SpawnChip(Vector2 pos, Color color)
        {
            for (int i = 0; i < chips.Count; i++)
            {
                if (chips[i].life > 0f) continue;
                var c = chips[i];
                c.rt.anchoredPosition = pos;
                c.vel = new Vector2(Random.Range(-60f, 160f), Random.Range(60f, 260f));
                c.max = c.life = Random.Range(0.45f, 0.8f);
                c.img.color = color;
                c.rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
                chips[i] = c;
                return;
            }
        }

        void UpdateChips(float dt)
        {
            for (int i = 0; i < chips.Count; i++)
            {
                var c = chips[i];
                if (c.life <= 0f) { if (c.img.color.a > 0f) c.img.color = new Color(0f, 0f, 0f, 0f); continue; }
                c.life -= dt;
                c.vel.y -= 900f * dt;
                c.rt.anchoredPosition += c.vel * dt;
                var col = c.img.color;
                col.a = Mathf.Clamp01(c.life / c.max);
                c.img.color = col;
                chips[i] = c;
            }
        }

        // ---------------------------------------------------------------------

        static Sprite GlowDot
        {
            get
            {
                if (glowDot != null) return glowDot;
                const int s = 32;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WRATH_GlowDot" };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f) / s - 0.5f, dy = (y + 0.5f) / s - 0.5f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                        px[y * s + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, false);
                glowDot = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                return glowDot;
            }
        }

        /// <summary>Faixas de sangue (ruído esticado na horizontal) que escorrem dentro da barra.</summary>
        static Texture2D FlowTexture
        {
            get
            {
                if (flowTex != null) return flowTex;
                const int w = 128, h = 12;
                flowTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, name = "WRATH_BossFlow" };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.09f, y * 0.55f) * 0.7f + Mathf.PerlinNoise(x * 0.31f + 40f, y * 0.9f) * 0.3f;
                        float a = Mathf.Clamp01((n - 0.45f) * 3f);
                        px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                // costura sem emenda na horizontal
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < 8; x++)
                    {
                        float k = x / 8f;
                        var a = px[y * w + x];
                        var b = px[y * w + (w - 8 + x)];
                        px[y * w + (w - 8 + x)] = Color32.Lerp(b, a, k);
                    }
                flowTex.SetPixels32(px);
                flowTex.Apply(false, false);
                return flowTex;
            }
        }
    }
}
