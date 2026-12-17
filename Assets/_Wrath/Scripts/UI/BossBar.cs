using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Enemies;

namespace Wrath.UI
{
    /// <summary>
    /// Barra de vida do chefe, no alto e no meio da tela, na linguagem da HUD (barras inclinadas, placas escuras):
    /// a etiqueta vermelha "BOSS" e o nome em letras grossas em cima, a barra longa com quatro marcas embaixo.
    /// - entrada: a barra desce do topo, o nome corta para dentro e a vida enche da esquerda para a direita;
    /// - dano: a barra treme, pisca branco e solta lascas inclinadas na ponta; o rastro claro do que se perdeu segura
    ///   um instante e escoa;
    /// - vida baixa (&lt;25%): a barra pulsa; troca de fase: clarão, lascas pela barra toda e a cor vira violeta;
    /// - morte: a barra estoura em lascas, desce um pouco e some.
    /// Liga a um EnemyHealth (Bind) ou a qualquer medida de vida (o Colosso do Ato 4 não tem vida: a luta em etapas).
    /// </summary>
    public class BossBar : MonoBehaviour
    {
        const float W = 880f, H = 104f;
        const float BarY = 10f, BarH = 30f;

        static readonly Color Fill = new Color(0.88f, 0.13f, 0.14f);
        static readonly Color PhaseTwo = new Color(0.66f, 0.34f, 1f);
        static readonly Color Lost = new Color(1f, 0.9f, 0.72f, 0.9f);

        CanvasGroup group;
        RectTransform body;
        SlantBar bar;
        Image tagPlate;
        Text nameText, tagText;

        struct Bit { public RectTransform rt; public Image img; public Vector2 vel; public float life, max, spin; }
        readonly List<Bit> chips = new List<Bit>();

        Func<float> healthFn;
        Func<bool> deadFn, phase2Fn, hiddenFn;
        bool fallen;
        float intro = 1f, lastHealth, shake, flashT, deadT;

        public static BossBar Create(RectTransform root)
        {
            var panel = UIKit.Rect("BossBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(W, H));
            panel.gameObject.AddComponent<Canvas>();   // anima todo frame: só ela é remontada
            var b = panel.gameObject.AddComponent<BossBar>();
            b.Build(panel);
            return b;
        }

        /// <summary>Retângulo a partir do canto inferior esquerdo do pai.</summary>
        static RectTransform BL(Transform parent, string name, float x, float y, float w, float h, Vector2? pivot = null) =>
            UIKit.Rect(name, parent, Vector2.zero, Vector2.zero, pivot ?? Vector2.zero, new Vector2(x, y), new Vector2(w, h));

        void Build(RectTransform panel)
        {
            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            body = UIKit.Stretch("Body", panel);

            // sombra suave atrás de tudo (lê sobre céu claro e fogo)
            UIKit.Image(body, "Shade", new Color(0f, 0f, 0f, 0.42f), BL(body, "Shade", -120f, -50f, W + 240f, H + 90f), UIKit.SoftDot);

            // etiqueta e nome
            var tagRt = BL(body, "Tag", 6f, BarY + BarH + 12f, 74f, 28f);
            tagPlate = HudKit.Plate(tagRt, "Plate", UIKit.Stretch("Plate", tagRt), UIKit.Red);
            tagText = UIKit.Label(UIKit.Stretch("Text", tagRt), "BOSS", 17, TextAnchor.MiddleCenter, Color.white, Face.Bold, 3f, false);
            nameText = UIKit.Label(BL(body, "Name", 94f, BarY + BarH + 4f, W - 100f, 50f), "BOSS", 44, TextAnchor.LowerLeft, Color.white, Face.Display, 3f, false, true);
            var sh = nameText.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(3f, -3f);
            UIKit.SlashIn(nameText.GetComponent<AnimatedText>(), 0.25f);

            var barRt = BL(body, "Bar", 0f, BarY, W, BarH);
            bar = SlantBar.Create(barRt, Fill, HudKit.Slant, 4, Lost, 4f, new Color(0.02f, 0.02f, 0.025f, 0.82f));
            bar.GhostDrain = 0.3f;
            bar.Snap(0f);

            for (int i = 0; i < 36; i++)
            {
                var rt = BL(body, "Chip", 0f, 0f, 10f, 6f, new Vector2(0.5f, 0.5f));
                var c = HudKit.Plate(rt, "Img", UIKit.Stretch("Img", rt), new Color(1f, 1f, 1f, 0f));
                chips.Add(new Bit { rt = rt, img = c });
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
        /// Mostra a barra com uma medida de vida qualquer (0..1). dead = a barra estoura e some; phase2 = cor violeta;
        /// hidden = some enquanto for verdade (fades e cenas).
        /// </summary>
        public void Bind(string name, Func<float> health, Func<bool> dead, Func<bool> phase2 = null, Func<bool> hidden = null)
        {
            healthFn = health;
            deadFn = dead;
            phase2Fn = phase2;
            hiddenFn = hidden;
            nameText.text = (name ?? "").ToUpperInvariant();
            nameText.fontSize = nameText.text.Length > 22 ? 36 : 44;
            nameText.GetComponent<AnimatedText>().Restart(0.25f);
            intro = 0f;
            lastHealth = health != null ? Mathf.Clamp01(health()) : 0f;
            deadT = 0f;
            fallen = false;
            bar.FillColor = Fill;
            tagPlate.color = UIKit.Red;
            bar.Snap(0f);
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

            // troca de fase: clarão, lascas pela barra toda e a cor vira violeta
            bool nowFallen = phase2Fn != null && phase2Fn();
            if (nowFallen != fallen)
            {
                fallen = nowFallen;
                bar.FillColor = fallen ? PhaseTwo : Fill;
                tagPlate.color = fallen ? PhaseTwo : UIKit.Red;
                bar.Flash();
                flashT = 1f;
                shake = 1f;
                for (int i = 0; i < 16; i++) SpawnChip(BarPoint(UnityEngine.Random.value, UnityEngine.Random.value), fallen ? PhaseTwo : Fill, true);
            }

            // entrada: a barra desce do topo e a vida enche
            intro = Mathf.Min(1f, intro + dt / 1.5f);
            float drop = Mathf.Clamp01(intro * 3f);
            float lift = (1f - drop) * (1f - drop) * 60f;
            float fillK = Mathf.Clamp01((intro - 0.25f) / 0.75f);
            fillK = 1f - (1f - fillK) * (1f - fillK);
            bar.Instant = intro < 1f;
            bar.Value = intro < 1f ? Mathf.Min(health, fillK) : health;

            // dano: tremida, clarão e lascas na ponta (o rastro claro fica a cargo da barra)
            if (intro >= 1f && health < lastHealth - 0.0001f)
            {
                float dmg = lastHealth - health;
                shake = Mathf.Min(1f, shake + Mathf.Clamp(dmg * 14f, 0.15f, 0.8f));
                bar.Flash(0.8f);
                int n = Mathf.Clamp(Mathf.RoundToInt(dmg * 300f), 2, 9);
                for (int i = 0; i < n; i++) SpawnChip(BarPoint(health, UnityEngine.Random.Range(0.15f, 0.85f)), Color.Lerp(fallen ? PhaseTwo : Fill, Color.white, 0.35f), false);
            }
            lastHealth = health;

            // vida baixa: a barra pulsa
            bar.Danger = health < 0.25f && health > 0f ? 1f - health / 0.25f : 0f;

            flashT = Mathf.MoveTowards(flashT, 0f, dt * 1.4f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.6f);

            // morte: estoura, desce um pouco e some
            float fall = 0f;
            if (isDead)
            {
                if (deadT == 0f)
                {
                    bar.Flash();
                    for (int i = 0; i < 30; i++) SpawnChip(BarPoint(UnityEngine.Random.value, UnityEngine.Random.value), i % 3 == 0 ? Color.white : (fallen ? PhaseTwo : Fill), true);
                }
                deadT += dt;
                float k = Mathf.Max(0f, deadT - 0.5f);
                fall = k * k * 60f;
            }
            Vector2 jitter = shake > 0f ? new Vector2(Mathf.PerlinNoise(t * 40f, 1f) - 0.5f, Mathf.PerlinNoise(2f, t * 40f) - 0.5f) * 14f * shake * shake : Vector2.zero;
            body.anchoredPosition = new Vector2(0f, lift - fall) + jitter;
            float alphaTarget = isDead ? Mathf.Clamp01(1.8f - deadT) : 1f;
            if (hiddenFn != null && hiddenFn()) alphaTarget = 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, alphaTarget, dt * 3f);
            if (isDead && deadT > 2f) healthFn = null;

            UpdateChips(dt);
        }

        /// <summary>Ponto sobre a barra (u ao longo, v na altura), em coordenadas do corpo.</summary>
        static Vector2 BarPoint(float u, float v)
        {
            float x = 4f + Mathf.Clamp01(u) * (W - 8f);
            float y = BarY + 4f + Mathf.Clamp01(v) * (BarH - 8f);
            return new Vector2(x + (v - 0.5f) * BarH * HudKit.Slant, y);
        }

        void SpawnChip(Vector2 pos, Color color, bool burst)
        {
            for (int i = 0; i < chips.Count; i++)
            {
                if (chips[i].life > 0f) continue;
                var c = chips[i];
                c.rt.anchoredPosition = pos;
                c.vel = burst ? new Vector2(UnityEngine.Random.Range(-180f, 180f), UnityEngine.Random.Range(-60f, 260f)) : new Vector2(UnityEngine.Random.Range(-30f, 170f), UnityEngine.Random.Range(-40f, 220f));
                c.max = c.life = UnityEngine.Random.Range(0.4f, 0.8f);
                c.spin = UnityEngine.Random.Range(-540f, 540f);
                c.img.color = color;
                c.rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-30f, 30f));
                float s = UnityEngine.Random.Range(0.6f, 1.4f);
                c.rt.sizeDelta = new Vector2(12f * s, 5f * s);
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
                c.rt.localRotation = Quaternion.Euler(0f, 0f, c.rt.localEulerAngles.z + c.spin * dt);
                var col = c.img.color;
                col.a = Mathf.Clamp01(c.life / c.max);
                c.img.color = col;
                chips[i] = c;
            }
        }
    }
}
