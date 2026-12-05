using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Enemies;

namespace Wrath.UI
{
    /// <summary>
    /// Barra de vida do chefe, embaixo e no meio da tela, em pixel art (GothicArt.BossFrame): um crânio de carneiro
    /// dentro de um chifre enrolado, um bulbo de vidro vermelho, uma luva amarrada com gavinhas e um tubo de vidro
    /// longo com tampa escura. A vida é o líquido vermelho dentro do tubo (anda em degraus de pixel de arte).
    /// - entrada: a barra sobe, o líquido enche da esquerda para a direita e o olho do crânio pisca;
    /// - líquido: bolhas sobem e andam devagar, e a borda do líquido brilha;
    /// - dano: a barra treme, o líquido pisca branco e espirra gotas na ponta; o rastro do que se perdeu
    ///   (mais claro) segura um instante e escoa devagar;
    /// - vida baixa (&lt;25%): o bulbo e o olho batem como um coração; troca de fase: clarão, gotas e o líquido
    ///   fica violeta;
    /// - morte: o vidro estilhaça em cacos e gotas, a barra cai girando e some.
    /// O nome do chefe fica em cima, em letra gótica, entrando em corte.
    /// Liga a um EnemyHealth (Bind) ou a qualquer medida de vida (o Colosso do Ato 4 não tem vida: a luta em etapas).
    /// </summary>
    public class BossBar : MonoBehaviour
    {
        const float S = 3f;   // escala da pixel art

        static readonly Color PhaseTwo = new Color(0.78f, 0.55f, 1f);
        static readonly Color Lost = new Color(1f, 0.78f, 0.5f);
        static readonly Color Drop = new Color(0.9f, 0.08f, 0.14f);

        CanvasGroup group;
        RectTransform body, frameRoot, tubeRt, liquidRt, ghostRt, flashRt, bubbleBox, meniscus;
        Image liquid, flash, bulbGlow, eyeGlow, eyeDot, backGlow, meniscusImg;
        Text nameText;

        struct Bit { public RectTransform rt; public Image img; public Vector2 vel; public float life, max, u, v, speed; }
        readonly List<Bit> chips = new List<Bit>();
        readonly List<Bit> bubbles = new List<Bit>();

        Func<float> healthFn;
        Func<bool> deadFn, phase2Fn, hiddenFn;
        bool fallen;
        float intro = 1f, shown, ghostValue, ghostHold, lastHealth, shake, flashT, hitT, deadT, eyeBlink;

        static float TubeW => GothicArt.BossTube.width * S;
        static float TubeH => GothicArt.BossTube.height * S;

        public static BossBar Create(RectTransform root)
        {
            var panel = UIKit.Rect("BossBar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f),
                new Vector2(GothicArt.BossW * S, GothicArt.BossH * S + 56f));
            panel.gameObject.AddComponent<Canvas>();   // anima todo frame (líquido, bolhas): só ela é remontada
            var b = panel.gameObject.AddComponent<BossBar>();
            b.Build(panel);
            return b;
        }

        /// <summary>Retângulo a partir do canto inferior esquerdo do pai.</summary>
        static RectTransform BL(Transform parent, string name, float x, float y, float w, float h, Vector2? pivot = null) =>
            UIKit.Rect(name, parent, Vector2.zero, Vector2.zero, pivot ?? Vector2.zero, new Vector2(x, y), new Vector2(w, h));

        /// <summary>Camada do miolo do tubo que vai de 0 até 'to' (a largura muda pelas âncoras).</summary>
        static RectTransform Span(Transform parent, string name) =>
            UIKit.Rect(name, parent, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        static void SetSpan(RectTransform rt, float to)
        {
            var max = new Vector2(Mathf.Clamp01(to), 1f);
            if (rt.anchorMax == max) return;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        void Build(RectTransform panel)
        {
            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            body = UIKit.Stretch("Body", panel);
            float fw = GothicArt.BossW * S, fh = GothicArt.BossH * S;

            UIKit.Image(body, "Shade", new Color(0f, 0f, 0f, 0.45f), BL(body, "Shade", -140f, -70f, fw + 280f, fh + 160f), UIKit.SoftDot);
            nameText = UIKit.Text(BL(body, "Name", 60f * S, 33f * S, 640f, 54f), "BOSS", 40, TextAnchor.LowerLeft, UIKit.Bone, true, true);
            UIKit.SlashIn(nameText.GetComponent<AnimatedText>()).tracking = 2f;

            frameRoot = BL(body, "Frame", 0f, 0f, fw, fh);
            backGlow = UIKit.Image(frameRoot, "BackGlow", new Color(1f, 0.08f, 0.1f, 0f),
                BL(frameRoot, "BackGlow", fw * 0.5f, fh * 0.5f, fw * 1.05f, fh * 1.5f, new Vector2(0.5f, 0.5f)), UIKit.SoftDot);

            // miolo do tubo: vidro vazio, rastro do dano, líquido, bolhas, borda do líquido, clarão do golpe
            var tube = GothicArt.BossTube;
            tubeRt = BL(frameRoot, "Tube", tube.x * S, tube.y * S, TubeW, TubeH);
            UIKit.Image(tubeRt, "Glass", Color.white, null, GothicArt.BossGlass);
            ghostRt = Span(tubeRt, "Lost");
            UIKit.Image(ghostRt, "Img", Lost, null, GothicArt.BossLiquid);
            liquidRt = Span(tubeRt, "Liquid");
            liquid = UIKit.Image(liquidRt, "Img", Color.white, null, GothicArt.BossLiquid);
            bubbleBox = Span(tubeRt, "Bubbles");
            bubbleBox.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i < 9; i++)
            {
                float size = (i % 3 == 0 ? 2f : 1f) * S;
                var img = UIKit.Image(bubbleBox, "Bubble", new Color(1f, 0.82f, 0.85f, 0.7f), BL(bubbleBox, "Bubble", 0f, 0f, size, size));
                bubbles.Add(new Bit { rt = img.rectTransform, img = img, u = UnityEngine.Random.value, v = UnityEngine.Random.Range(0.2f, 0.8f), speed = UnityEngine.Random.Range(0.006f, 0.02f) });
            }
            meniscus = UIKit.Rect("Edge", tubeRt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(S, -2f * S));
            meniscusImg = UIKit.Image(meniscus, "Img", new Color(1f, 0.7f, 0.74f, 0.8f));
            flashRt = Span(tubeRt, "Flash");
            flash = UIKit.Image(flashRt, "Img", new Color(1f, 1f, 1f, 0f));

            // a moldura em pixel art por cima, com o brilho do bulbo e o olho
            UIKit.Image(frameRoot, "Art", Color.white, null, GothicArt.BossFrame);
            Vector2 bulb = GothicArt.BossBulb * S, eye = GothicArt.BossEye * S;
            bulbGlow = UIKit.Image(frameRoot, "BulbGlow", new Color(1f, 0.2f, 0.25f, 0f), BL(frameRoot, "BulbGlow", bulb.x, bulb.y, 34f * S, 34f * S, new Vector2(0.5f, 0.5f)), UIKit.SoftDot);
            eyeGlow = UIKit.Image(frameRoot, "EyeGlow", new Color(1f, 0.1f, 0.1f, 0f), BL(frameRoot, "EyeGlow", eye.x, eye.y, 14f * S, 14f * S, new Vector2(0.5f, 0.5f)), UIKit.SoftDot);
            eyeDot = UIKit.Image(frameRoot, "EyeDot", new Color(1f, 0.15f, 0.12f, 0f), BL(frameRoot, "EyeDot", eye.x, eye.y, 2f * S, 2f * S, new Vector2(0.5f, 0.5f)));

            for (int i = 0; i < 40; i++)
            {
                var c = UIKit.Image(body, "Chip", new Color(1f, 0.3f, 0.2f, 0f), BL(body, "Chip", 0f, 0f, S * 2f, S * 2f, new Vector2(0.5f, 0.5f)));
                chips.Add(new Bit { rt = c.rectTransform, img = c });
            }
        }

        /// <summary>Mostra a barra para este chefe (com a animação de entrada).</summary>
        public void Bind(EnemyHealth b)
        {
            if (b == null) { healthFn = null; return; }
            var angel = b.GetComponent<FallenAngelBoss>();
            Bind(b.displayName, () => b != null ? b.Normalized : 0f, () => b == null || b.IsDead,
                angel != null ? () => angel != null && angel.Phase >= 2 : (Func<bool>)null);
        }

        /// <summary>
        /// Mostra a barra com uma medida de vida qualquer (0..1). dead = a barra estilhaça e cai; phase2 = líquido violeta;
        /// hidden = some enquanto for verdade (fades e cenas).
        /// </summary>
        public void Bind(string name, Func<float> health, Func<bool> dead, Func<bool> phase2 = null, Func<bool> hidden = null)
        {
            healthFn = health;
            deadFn = dead;
            phase2Fn = phase2;
            hiddenFn = hidden;
            nameText.text = name ?? "";
            nameText.GetComponent<AnimatedText>().Restart(0.35f);
            intro = 0f;
            shown = 0f;
            ghostValue = 0f;
            lastHealth = health != null ? Mathf.Clamp01(health()) : 0f;
            deadT = 0f;
            fallen = false;
            eyeBlink = 1f;
            liquid.color = Color.white;
        }

        /// <summary>Arredonda para pixels de arte (o líquido anda em degraus, como pixel art).</summary>
        static float Snap(float v)
        {
            float px = GothicArt.BossTube.width;
            return Mathf.Round(Mathf.Clamp01(v) * px) / px;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            if (healthFn == null)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, dt * 2f);
                UpdateChips(dt);
                return;
            }

            bool isDead = deadFn != null && deadFn();
            float health = isDead ? 0f : Mathf.Clamp01(healthFn());

            // troca de fase: o líquido fica violeta, clarão e gotas pelo tubo todo
            bool nowFallen = phase2Fn != null && phase2Fn();
            if (nowFallen != fallen)
            {
                fallen = nowFallen;
                liquid.color = fallen ? PhaseTwo : Color.white;
                flashT = 1f;
                shake = 1f;
                eyeBlink = 1f;
                for (int i = 0; i < 18; i++) SpawnChip(TubePoint(UnityEngine.Random.value, UnityEngine.Random.value), fallen ? new Color(0.6f, 0.1f, 0.5f) : Drop, true);
            }

            // entrada: a barra sobe e o líquido enche
            intro = Mathf.Min(1f, intro + dt / 1.7f);
            float rise = Mathf.Clamp01(intro * 2.5f);
            float lift = (1f - rise) * (1f - rise) * -70f;
            float fillK = Mathf.Clamp01((intro - 0.3f) / 0.7f);
            fillK = 1f - (1f - fillK) * (1f - fillK);
            float target = Mathf.Min(health, fillK);

            // dano: tremida, clarão, gotas na ponta; o rastro segura um instante e escoa
            if (intro >= 1f && health < lastHealth - 0.0001f)
            {
                float dmg = lastHealth - health;
                shake = Mathf.Min(1f, shake + Mathf.Clamp(dmg * 14f, 0.18f, 0.8f));
                hitT = 1f;
                ghostHold = 0.45f;
                int n = Mathf.Clamp(Mathf.RoundToInt(dmg * 400f), 3, 12);
                for (int i = 0; i < n; i++) SpawnChip(TubePoint(health, UnityEngine.Random.Range(0.2f, 0.8f)), fallen ? new Color(0.65f, 0.12f, 0.55f) : Drop, false);
            }
            lastHealth = health;
            shown = intro < 1f ? target : health;
            ghostHold -= dt;
            if (ghostValue < shown || intro < 1f) ghostValue = shown;
            else if (ghostHold <= 0f) ghostValue = Mathf.MoveTowards(ghostValue, shown, dt * 0.35f);

            float px = Snap(shown);
            SetSpan(liquidRt, px);
            SetSpan(bubbleBox, px);
            SetSpan(flashRt, px);
            SetSpan(ghostRt, Snap(ghostValue));
            meniscus.anchorMin = new Vector2(px, 0f);
            meniscus.anchorMax = new Vector2(px, 1f);
            meniscus.anchoredPosition = Vector2.zero;
            meniscusImg.enabled = px > 0.002f && px < 0.998f;

            // bolhas: andam devagar para a esquerda, balançando; somem fora do líquido (máscara)
            for (int i = 0; i < bubbles.Count; i++)
            {
                var bb = bubbles[i];
                bb.u -= bb.speed * dt;
                if (bb.u < 0f || bb.u > Mathf.Max(0.02f, px)) { bb.u = UnityEngine.Random.Range(0f, Mathf.Max(0.02f, px)); bb.v = UnityEngine.Random.Range(0.2f, 0.8f); }
                float wob = Mathf.Sin(t * 3f + i * 1.7f) * 0.12f;
                float x = Mathf.Round(bb.u * GothicArt.BossTube.width) * S;
                float y = Mathf.Round(Mathf.Clamp01(bb.v + wob) * (GothicArt.BossTube.height - 2)) * S;
                bb.rt.anchoredPosition = new Vector2(x, y);
                bubbles[i] = bb;
            }

            // vida baixa: bulbo e olho batem; o olho acende na fase 2 e pisca na entrada
            float low = health < 0.25f && health > 0f ? 1f - health / 0.25f : 0f;
            float beat = low > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 7.5f)), 8f) * (0.6f + 0.4f * low) : 0f;
            Color glowC = fallen ? new Color(0.75f, 0.2f, 1f) : new Color(1f, 0.15f, 0.15f);
            backGlow.color = new Color(glowC.r, glowC.g, glowC.b, 0.08f + 0.15f * low + beat * 0.45f + hitT * 0.25f + flashT * 0.35f);
            bulbGlow.color = new Color(glowC.r, glowC.g + 0.1f, glowC.b + 0.1f, Mathf.Clamp01(0.15f + 0.1f * Mathf.Sin(t * 2f) + beat * 0.8f + hitT * 0.4f + flashT * 0.6f));
            eyeBlink = Mathf.MoveTowards(eyeBlink, 0f, dt * 1.5f);
            float eye = Mathf.Clamp01((fallen ? 0.7f : 0.15f) + beat + eyeBlink + 0.15f * Mathf.Sin(t * 3.1f));
            eyeGlow.color = new Color(glowC.r, glowC.g, glowC.b, eye * 0.8f);
            eyeDot.color = new Color(Mathf.Lerp(glowC.r, 1f, 0.3f), glowC.g + 0.2f, glowC.b + 0.2f, eye);
            hitT = Mathf.MoveTowards(hitT, 0f, dt * 5f);
            flash.color = new Color(1f, 1f, 1f, Mathf.Max(hitT * 0.6f, Mathf.Max(flashT * 0.5f, beat * 0.25f)));

            flashT = Mathf.MoveTowards(flashT, 0f, dt * 1.4f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.6f);

            // morte: o vidro estilhaça, a barra cai girando e some
            float fall = 0f, tilt = 0f;
            if (isDead)
            {
                if (deadT == 0f)
                    for (int i = 0; i < 30; i++) SpawnChip(TubePoint(UnityEngine.Random.value, UnityEngine.Random.value), i % 2 == 0 ? new Color(0.75f, 0.72f, 0.78f) : Drop, true);
                deadT += dt;
                float k = Mathf.Max(0f, deadT - 0.6f);
                fall = k * k * 420f;
                tilt = k * k * 14f;
            }
            Vector2 jitter = shake > 0f ? new Vector2(Mathf.PerlinNoise(t * 40f, 1f) - 0.5f, Mathf.PerlinNoise(2f, t * 40f) - 0.5f) * 16f * shake * shake : Vector2.zero;
            body.anchoredPosition = new Vector2(0f, lift - fall) + jitter;
            body.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            float alphaTarget = isDead ? Mathf.Clamp01(1.8f - deadT) : 1f;
            if (hiddenFn != null && hiddenFn()) alphaTarget = 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, alphaTarget, dt * 3f);
            if (isDead && deadT > 2f) healthFn = null;

            UpdateChips(dt);
        }

        /// <summary>Ponto dentro do tubo (u ao longo, v na altura), em coordenadas do corpo da barra.</summary>
        static Vector2 TubePoint(float u, float v)
        {
            var tube = GothicArt.BossTube;
            return new Vector2(tube.x * S + Mathf.Clamp01(u) * TubeW, tube.y * S + Mathf.Clamp01(v) * TubeH);
        }

        void SpawnChip(Vector2 pos, Color color, bool burst)
        {
            for (int i = 0; i < chips.Count; i++)
            {
                if (chips[i].life > 0f) continue;
                var c = chips[i];
                c.rt.anchoredPosition = pos;
                c.vel = burst ? new Vector2(UnityEngine.Random.Range(-160f, 160f), UnityEngine.Random.Range(40f, 300f)) : new Vector2(UnityEngine.Random.Range(-40f, 160f), UnityEngine.Random.Range(60f, 260f));
                c.max = c.life = UnityEngine.Random.Range(0.45f, 0.85f);
                c.img.color = color;
                c.rt.localRotation = Quaternion.identity;   // pixel art: os cacos não giram
                c.rt.sizeDelta = Vector2.one * S * (UnityEngine.Random.value < 0.3f ? 2f : 1f);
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
                Vector2 p = c.rt.anchoredPosition + c.vel * dt;
                c.rt.anchoredPosition = p;
                var col = c.img.color;
                col.a = Mathf.Clamp01(c.life / c.max);
                c.img.color = col;
                chips[i] = c;
            }
        }
    }
}
