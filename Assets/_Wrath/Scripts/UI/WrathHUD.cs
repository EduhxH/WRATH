using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Style;
using Wrath.Weapons;

namespace Wrath.UI
{
    /// <summary>
    /// HUD inteira gerada por código (uGUI), sem prefabs:
    /// - Canto inferior esquerdo: vida (com dano duro), estamina (3 cargas), arma atual, 9 slots de relíquias.
    /// - Direita: rank de estilo + barra + feed de bônus.
    /// - Topo: barra do chefe.  Centro: mira + hitmarker.  Baixo: legendas.
    /// - Telas: morte (ADAPT OR DIE), pausa e fim da demo.
    /// </summary>
    public class WrathHUD : MonoBehaviour
    {
        public static WrathHUD Instance { get; private set; }

        static readonly Color Panel = new Color(0f, 0f, 0f, 0.6f);
        static readonly Color Blood = new Color(0.78f, 0.05f, 0.06f);
        static readonly Color HardDmg = new Color(0.25f, 0.25f, 0.27f);
        static readonly Color Stamina = new Color(0.45f, 0.85f, 1f);
        static readonly Color Ember = new Color(1f, 0.45f, 0.22f);
        static readonly Color Bone = new Color(0.93f, 0.89f, 0.84f);

        Font font;
        Canvas canvas;

        // jogador
        RectTransform hpFill, hpHard, hpGhost;
        Text hpText;
        RectTransform[] staminaFills = new RectTransform[3];
        Image[] staminaImgs = new Image[3];
        Text weaponText, slotText;
        Image[] relicSlots = new Image[9];
        float hpGhostValue = 1f;
        int shownHp = int.MinValue;   // só reescreve o texto quando o número muda (sem lixo de memória por frame)

        // estilo
        CanvasGroup styleGroup;
        Text rankLetter, rankWord;
        RectTransform rankFill;
        Image rankFillImg;
        Text[] feedLines = new Text[8];
        readonly string[] feedShownLabel = new string[8];
        readonly int[] feedShownCount = new int[8];
        float rankPunch;

        // arma (canto inferior direito, estilo ULTRAKILL)
        RectTransform weaponPanel, weaponIconRt, playerPanel;
        RawImage weaponIcon;
        Texture2D[] weaponIcons;
        int shownWeapon = -1;
        float weaponSwapT = 1f;

        // chefe (barra animada com moldura de pixel art)
        BossBar bossBar;

        // centro
        RectTransform crosshair;
        Image[] hitmarks = new Image[4];
        float hitT = 1f;
        Color hitColor = Color.white;

        // overlays
        Image damageVignette, healFlash;
        float damageT, healT;
        Text subtitleSpeaker, subtitleText, subtitleHint;
        CanvasGroup subtitleGroup;
        float subtitleUntil;
        Text bigTitle, bigSub;
        CanvasGroup bigGroup;
        float bigUntil;

        // telas
        GameObject deathScreen, pauseScreen, endScreen;
        Text endStats;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public static WrathHUD Create()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[WrathHUD]");
            return go.AddComponent<WrathHUD>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            GameEvents.PlayerHealed += OnPlayerHealed;
            GameEvents.HitConfirmed += OnHit;
            GameEvents.KillConfirmed += OnKill;
            GameEvents.Subtitle += OnSubtitle;
            GameEvents.BigMessage += OnBigMessage;
            GameEvents.BossStarted += OnBossStarted;
            GameEvents.BossDefeated += OnBossDefeated;
            GameEvents.EnchantmentGained += OnEnchantment;
            GameEvents.Parried += OnParried;
        }

        void OnDisable()
        {
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            GameEvents.PlayerHealed -= OnPlayerHealed;
            GameEvents.HitConfirmed -= OnHit;
            GameEvents.KillConfirmed -= OnKill;
            GameEvents.Subtitle -= OnSubtitle;
            GameEvents.BigMessage -= OnBigMessage;
            GameEvents.BossStarted -= OnBossStarted;
            GameEvents.BossDefeated -= OnBossDefeated;
            GameEvents.EnchantmentGained -= OnEnchantment;
            GameEvents.Parried -= OnParried;
        }

        // =====================================================================
        // Construção
        // =====================================================================

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)transform;

            // overlays de tela cheia (atrás de tudo)
            var vignetteSprite = RadialSprite();
            damageVignette = Img("DamageVignette", root, Stretch(), Blood);
            damageVignette.sprite = vignetteSprite;
            damageVignette.raycastTarget = false;
            healFlash = Img("HealFlash", root, Stretch(), new Color(1f, 0.25f, 0.2f, 0f));
            healFlash.sprite = vignetteSprite;

            BuildPlayerPanel(root);
            BuildWeaponPanel(root);
            BuildStylePanel(root);
            BuildBossPanel(root);
            BuildCrosshair(root);
            BuildTexts(root);
            BuildScreens(root);
        }

        void BuildPlayerPanel(RectTransform root)
        {
            var panel = playerPanel = Rect("PlayerPanel", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 32f), new Vector2(470f, 138f));
            Isolate(panel);
            Img("Bg", panel, Stretch(), Panel);
            Img("TopLine", panel, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f)), Blood);

            hpText = Txt("HP", panel, R(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(110f, 60f)), "100", 50, TextAnchor.MiddleLeft, Color.white);

            var hpBar = Rect("HPBar", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -24f), new Vector2(328f, 30f));
            Img("Bg", hpBar, Stretch(), new Color(0.08f, 0f, 0f, 0.9f));
            hpGhost = Img("Ghost", hpBar, Stretch(), new Color(1f, 0.9f, 0.85f, 0.85f)).rectTransform;
            hpFill = Img("Fill", hpBar, Stretch(), Blood).rectTransform;
            hpHard = Img("Hard", hpBar, Stretch(), HardDmg).rectTransform;
            Txt("Label", hpBar, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -2f), new Vector2(0f, 18f)), "VITALITY", 13, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.5f));

            for (int i = 0; i < 3; i++)
            {
                var pip = Rect("Stamina" + i, panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f + i * 112f, -84f), new Vector2(104f, 12f));
                Img("Bg", pip, Stretch(), new Color(0.05f, 0.12f, 0.16f, 0.9f));
                staminaImgs[i] = Img("Fill", pip, Stretch(), Stamina);
                staminaFills[i] = staminaImgs[i].rectTransform;
            }

            Txt("RelicLabel", panel, R(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -104f), new Vector2(110f, 20f)), "RELICS", 13, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.5f));
            for (int i = 0; i < 9; i++)
            {
                var slot = Rect("Relic" + i, panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(136f + i * 24f, -114f), new Vector2(14f, 14f));
                slot.localRotation = Quaternion.Euler(0f, 0f, 45f);
                relicSlots[i] = Img("Gem", slot, Stretch(), new Color(1f, 1f, 1f, 0.12f));
            }

        }

        /// <summary>Canto inferior direito: silhueta da arma atual (foto do modelo 3D), nome e slots.</summary>
        void BuildWeaponPanel(RectTransform root)
        {
            weaponPanel = Rect("WeaponPanel", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 30f), new Vector2(460f, 250f));
            Isolate(weaponPanel);
            var glow = Img("Glow", weaponPanel, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(0f, 200f)), new Color(0.9f, 0.1f, 0.05f, 0.22f));
            glow.sprite = RadialGlowSprite();
            weaponIconRt = Rect("Icon", weaponPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(0f, 200f));
            weaponIcon = weaponIconRt.gameObject.AddComponent<RawImage>();
            weaponIcon.raycastTarget = false;
            weaponIcon.color = Bone;
            weaponIcon.enabled = false;
            var o1 = weaponIconRt.gameObject.AddComponent<Outline>();
            o1.effectColor = new Color(0.85f, 0.06f, 0.04f, 0.95f);
            o1.effectDistance = new Vector2(3f, -3f);
            var o2 = weaponIconRt.gameObject.AddComponent<Shadow>();
            o2.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o2.effectDistance = new Vector2(6f, -6f);
            weaponText = Txt("Weapon", weaponPanel, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 14f), new Vector2(-150f, 36f)), "", 26, TextAnchor.MiddleRight, Bone);
            UIKit.Animate(weaponText).revealStagger = 0.025f;
            slotText = Txt("Slots", weaponPanel, R(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 14f), new Vector2(150f, 36f)), "1 2 3 4", 22, TextAnchor.MiddleLeft, Color.white);
            slotText.supportRichText = true;
        }

        void UpdateWeapon(float dt)
        {
            var p = WrathPlayer.Instance;
            if (p == null || p.Weapons == null || p.Weapons.Weapons.Count == 0) return;
            var list = p.Weapons.Weapons;
            if (weaponIcons == null)
            {
                foreach (var w in list) if (w == null || w.model == null) return;   // ainda inicializando
                weaponIcons = new Texture2D[list.Count];
                for (int i = 0; i < list.Count; i++) weaponIcons[i] = HudArt.WeaponIcon(list[i]);
            }

            int cur = p.Weapons.CurrentIndex;
            if (cur != shownWeapon && cur >= 0 && cur < list.Count)
            {
                shownWeapon = cur;
                weaponSwapT = 0f;
                var tex = cur < weaponIcons.Length ? weaponIcons[cur] : null;
                weaponIcon.texture = tex;
                weaponIcon.enabled = tex != null;
                weaponText.text = list[cur].displayName;
                var a = weaponText.GetComponent<AnimatedText>();
                if (a != null) a.Restart();
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append("  ");
                    if (i == cur) sb.Append("<color=#ff7340>").Append(i + 1).Append("</color>");
                    else sb.Append("<color=#ffffff55>").Append(i + 1).Append("</color>");
                }
                slotText.text = sb.ToString();
            }

            // troca: entra da direita girando, pisca em brasa e assenta; depois balança de leve
            weaponSwapT = Mathf.Min(1f, weaponSwapT + dt / 0.35f);
            float e = 1f - Mathf.Pow(1f - weaponSwapT, 3f);
            float t = Time.unscaledTime;
            weaponIconRt.anchoredPosition = new Vector2((1f - e) * 160f + Mathf.Sin(t * 1.3f) * 3f, 52f + Mathf.Sin(t * 2.1f) * 2f);
            weaponIconRt.localRotation = Quaternion.Euler(0f, 0f, (1f - e) * -14f + Mathf.Sin(t * 1.1f) * 0.8f);
            weaponIconRt.localScale = Vector3.one * (1f + (1f - e) * 0.25f);
            Color c = Color.Lerp(new Color(1f, 0.55f, 0.3f), Bone, e);
            c.a = Mathf.Clamp01(e * 1.5f);
            weaponIcon.color = c;
        }

        void BuildStylePanel(RectTransform root)
        {
            var panel = Rect("StylePanel", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-32f, 90f), new Vector2(340f, 420f));
            Isolate(panel);
            styleGroup = panel.gameObject.AddComponent<CanvasGroup>();
            Img("Bg", panel, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 190f)), Panel);
            rankLetter = Txt("Letter", panel, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(-20f, 120f)), "D", 112, TextAnchor.MiddleCenter, Color.white);
            rankWord = Txt("Word", panel, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(-20f, 34f)), "DAMNED", 26, TextAnchor.MiddleCenter, Color.white);
            var bar = Rect("RankBar", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(-40f, 10f));
            Img("Bg", bar, Stretch(), new Color(1f, 1f, 1f, 0.12f));
            rankFillImg = Img("Fill", bar, Stretch(), Color.white);
            rankFill = rankFillImg.rectTransform;

            for (int i = 0; i < feedLines.Length; i++)
            {
                feedLines[i] = Txt("Feed" + i, panel, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -200f - i * 26f), new Vector2(-20f, 26f)), "", 20, TextAnchor.MiddleRight, Color.white);
            }
            styleGroup.alpha = 0f;
        }

        void BuildBossPanel(RectTransform root) => bossBar = BossBar.Create(root);

        void BuildCrosshair(RectTransform root)
        {
            crosshair = Rect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            Color c = new Color(1f, 1f, 1f, 0.9f);
            Img("Dot", crosshair, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 3f)), c);
            Img("L", crosshair, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-11f, 0f), new Vector2(9f, 2f)), c);
            Img("R", crosshair, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(11f, 0f), new Vector2(9f, 2f)), c);
            Img("U", crosshair, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 11f), new Vector2(2f, 9f)), c);
            Img("D", crosshair, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -11f), new Vector2(2f, 9f)), c);
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                hitmarks[i] = Img("Hit" + i, crosshair, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dir * 16f, new Vector2(12f, 3f)), Color.white);
                hitmarks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, a);
                hitmarks[i].enabled = false;
            }
        }

        void BuildTexts(RectTransform root)
        {
            var sub = Rect("Subtitles", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(1400f, 110f));
            subtitleGroup = sub.gameObject.AddComponent<CanvasGroup>();
            subtitleSpeaker = Txt("Speaker", sub, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 30f)), "", 22, TextAnchor.MiddleCenter, Blood);
            subtitleText = Txt("Line", sub, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(0f, 84f)), "", 34, TextAnchor.UpperCenter, Color.white);
            subtitleText.horizontalOverflow = HorizontalWrapMode.Wrap;   // falas longas ("Run, pilgrim...") quebram em 2 linhas dentro dos 1400 px
            subtitleHint = Txt("Hint", sub, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 24f)), "[ the tongue of angels — you cannot understand it ]", 16, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f));
            subtitleGroup.alpha = 0f;

            var big = Rect("BigMessage", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1600f, 160f));
            bigGroup = big.gameObject.AddComponent<CanvasGroup>();
            bigTitle = Txt("Title", big, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 90f)), "", 72, TextAnchor.MiddleCenter, Color.white);
            bigSub = Txt("Sub", big, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 60f)), "", 28, TextAnchor.MiddleCenter, Ember);
            var ta = UIKit.Animate(bigTitle);
            ta.tracking = 10f;
            ta.revealStagger = 0.06f;
            ta.revealRise = 40f;
            ta.flicker = 0.12f;
            ta.glitchChance = 0.3f;
            var sa = UIKit.Animate(bigSub);
            sa.revealDelay = 0.35f;
            sa.tracking = 4f;
            bigGroup.alpha = 0f;
        }

        void BuildScreens(RectTransform root)
        {
            deathScreen = MakeScreen(root, "DeathScreen", new Color(0.05f, 0f, 0f, 0.82f));
            var dt = UIKit.Animate(Txt("Title", deathScreen.transform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(0f, 140f)), "ADAPT OR DIE", 120, TextAnchor.MiddleCenter, Blood));
            dt.tracking = 8f; dt.revealStagger = 0.07f; dt.revealRise = 60f; dt.jitter = 1.2f; dt.flicker = 0.15f; dt.glitchChance = 0.6f;
            Txt("Sub", deathScreen.transform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(0f, 40f)), "YOU CHOSE TO DIE.        [R] TRY AGAIN        [ESC] MAIN MENU", 28, TextAnchor.MiddleCenter, Color.white);

            pauseScreen = MakeScreen(root, "PauseScreen", new Color(0f, 0f, 0f, 0.7f));
            Txt("Title", pauseScreen.transform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(0f, 120f)), "PAUSED", 96, TextAnchor.MiddleCenter, Color.white);
            Txt("Sub", pauseScreen.transform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(0f, 40f)), "[ESC] RESUME      [R] RESTART", 28, TextAnchor.MiddleCenter, Ember);
            Txt("Controls", pauseScreen.transform, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(0f, 120f)),
                "WASD MOVE   SPACE JUMP / WALL JUMP   SHIFT DASH   CTRL SLIDE (GROUND) / SLAM (AIR)\n" +
                "MOUSE1 ATTACK   MOUSE2 HOLD = SWORD THRUST   F PARRY   1-4 / WHEEL WEAPONS", 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));

            endScreen = MakeScreen(root, "EndScreen", new Color(0f, 0f, 0f, 0.85f));
            var et = UIKit.Animate(Txt("Title", endScreen.transform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(0f, 110f)), "THE FIRST CIRCLE FALLS SILENT", 64, TextAnchor.MiddleCenter, Ember));
            et.revealStagger = 0.04f; et.tracking = 4f;
            endStats = Txt("Stats", endScreen.transform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(0f, 260f)), "", 30, TextAnchor.MiddleCenter, Color.white);
            Txt("Sub", endScreen.transform, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(0f, 40f)), "WRATH: ADAPT OR DIE — DEMO        [R] PLAY AGAIN        [ESC] MAIN MENU", 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
        }

        GameObject MakeScreen(RectTransform root, string name, Color bg)
        {
            var img = Img(name, root, Stretch(), bg);
            img.raycastTarget = true;
            img.gameObject.SetActive(false);
            return img.gameObject;
        }

        // =====================================================================
        // Atualização
        // =====================================================================

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdatePlayer(dt);
            UpdateWeapon(dt);
            UpdateStyle(dt);
            UpdateOverlays(dt);
        }

        void UpdatePlayer(float dt)
        {
            var p = WrathPlayer.Instance;
            if (p == null || p.Health == null) return;
            var h = p.Health;
            float hp = Mathf.Clamp01(h.Health / h.maxHealth);
            float hard = Mathf.Clamp01(h.HardDamage / h.maxHealth);
            SetFill(hpFill, 0f, hp);
            SetFill(hpHard, 1f - hard, 1f);
            hpGhostValue = Mathf.Max(hp, Mathf.MoveTowards(hpGhostValue, hp, dt * 0.6f));
            SetFill(hpGhost, 0f, hpGhostValue);
            int hpInt = Mathf.CeilToInt(h.Health);
            if (hpInt != shownHp)
            {
                shownHp = hpInt;
                hpText.text = hpInt.ToString();
            }
            hpText.color = hp < 0.3f ? Color.Lerp(Color.white, Blood, Mathf.PingPong(Time.unscaledTime * 4f, 1f)) : Color.white;

            float st = p.Motor.Stamina;
            for (int i = 0; i < 3; i++)
            {
                float f = Mathf.Clamp01(st - i);
                SetFill(staminaFills[i], 0f, f);
                staminaImgs[i].color = f >= 1f ? Stamina : new Color(Stamina.r, Stamina.g, Stamina.b, 0.35f);
            }

        }

        void UpdateStyle(float dt)
        {
            var s = StyleMeter.Instance;
            if (s == null) { styleGroup.alpha = 0f; return; }

            bool visible = s.RankIndex >= 0 || s.Feed.Count > 0;
            styleGroup.alpha = Mathf.MoveTowards(styleGroup.alpha, visible ? 1f : 0f, dt * 4f);
            if (s.RankIndex >= 0)
            {
                var r = s.CurrentRank;
                rankLetter.text = r.letter;
                rankWord.text = r.word;
                Color c = r.color;
                if (s.RankIndex == s.ranks.Length - 1) c = Color.Lerp(c, Color.white, Mathf.PingPong(Time.unscaledTime * 6f, 0.35f));
                rankLetter.color = c;
                rankWord.color = c;
                rankFillImg.color = c;
                SetFill(rankFill, 0f, s.Fill);
            }
            if (rankPunch > 0f || rankLetter.rectTransform.localScale != Vector3.one)
            {
                rankPunch = Mathf.MoveTowards(rankPunch, 0f, dt * 3f);
                rankLetter.rectTransform.localScale = Vector3.one * (1f + rankPunch * 0.35f);
            }

            for (int i = 0; i < feedLines.Length; i++)
            {
                int idx = s.Feed.Count - 1 - i;
                if (idx < 0)
                {
                    if (feedShownLabel[i] != null) { feedLines[i].text = ""; feedShownLabel[i] = null; }
                    continue;
                }
                var e = s.Feed[idx];
                if (!ReferenceEquals(feedShownLabel[i], e.label) || feedShownCount[i] != e.count)
                {
                    feedShownLabel[i] = e.label;
                    feedShownCount[i] = e.count;
                    feedLines[i].text = "+ " + e.label + (e.count > 1 ? " x" + e.count : "");
                }
                float age = Time.time - e.time;
                feedLines[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(3.5f - age));
            }
        }

        void UpdateOverlays(float dt)
        {
            damageT = Mathf.MoveTowards(damageT, 0f, dt * 2.5f);
            healT = Mathf.MoveTowards(healT, 0f, dt * 4f);
            var p = WrathPlayer.Instance;
            float low = 0f;
            if (p != null && p.Health != null && !p.Health.IsDead)
            {
                float hp = p.Health.Health / p.Health.maxHealth;
                if (hp < 0.3f) low = (0.3f - hp) / 0.3f * (0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f));
            }
            // vinhetas de tela cheia: desligadas quando invisíveis (o GPU não desenha à toa)
            float vigA = Mathf.Clamp01(damageT * 0.7f + low);
            damageVignette.enabled = vigA > 0.002f;
            if (damageVignette.enabled) damageVignette.color = new Color(Blood.r, Blood.g, Blood.b, vigA);
            healFlash.enabled = healT > 0.002f;
            if (healFlash.enabled) healFlash.color = new Color(1f, 0.3f, 0.25f, healT * 0.25f);

            hitT = Mathf.MoveTowards(hitT, 1f, dt * 6f);
            bool showHit = hitT < 1f;
            for (int i = 0; i < 4; i++)
            {
                hitmarks[i].enabled = showHit;
                if (showHit) hitmarks[i].color = new Color(hitColor.r, hitColor.g, hitColor.b, 1f - hitT);
            }

            subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, Time.unscaledTime < subtitleUntil ? 1f : 0f, dt * 3f);
            bigGroup.alpha = Mathf.MoveTowards(bigGroup.alpha, Time.unscaledTime < bigUntil ? 1f : 0f, dt * 2f);
        }

        static void SetFill(RectTransform rt, float from, float to)
        {
            var min = new Vector2(Mathf.Clamp01(from), 0f);
            var max = new Vector2(Mathf.Clamp01(Mathf.Max(from, to)), 1f);
            if (rt.anchorMin == min && rt.anchorMax == max) return;   // sem mudança: não suja o canvas
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Canvas próprio para um painel que muda todo frame: só ele é remontado, não o HUD inteiro.
        /// </summary>
        static void Isolate(RectTransform rt) => rt.gameObject.AddComponent<Canvas>();

        // =====================================================================
        // API usada pelo GameDirector
        // =====================================================================

        public void ShowDeath(bool show) => deathScreen.SetActive(show);
        /// <summary>Esconde a HUD inteira (menu principal).</summary>
        public void SetVisible(bool visible) { if (canvas != null) canvas.enabled = visible; }
        public void ShowPause(bool show) => pauseScreen.SetActive(show);
        public void SetCrosshairVisible(bool show) => crosshair.gameObject.SetActive(show);
        /// <summary>Esconde o painel da arma (o Ato 3 não tem combate).</summary>
        public void SetWeaponPanelVisible(bool show) { if (weaponPanel != null) weaponPanel.gameObject.SetActive(show); }
        public void SetPlayerPanelVisible(bool show) { if (playerPanel != null) playerPanel.gameObject.SetActive(show); }
        /// <summary>Mostra/esconde os 3 traços de estamina do dash (o Ato 4 desliga o dash e mostra o anel de escalada).</summary>
        public void SetStaminaPipsVisible(bool show)
        {
            foreach (var img in staminaImgs) if (img != null) img.transform.parent.gameObject.SetActive(show);
        }

        public void ShowEnd(float seconds, int kills, int score, int highestRank, float damageTaken)
        {
            endScreen.SetActive(true);
            var s = StyleMeter.Instance;
            string rank = s != null && highestRank >= 0 ? s.ranks[highestRank].word : "NONE";
            int min = Mathf.FloorToInt(seconds / 60f), sec = Mathf.FloorToInt(seconds % 60f);
            endStats.text =
                "TIME            " + min.ToString("00") + ":" + sec.ToString("00") + "\n" +
                "KILLS           " + kills + "\n" +
                "STYLE           " + score + "\n" +
                "HIGHEST RANK    " + rank + "\n" +
                "BLOOD LOST      " + Mathf.RoundToInt(damageTaken) + "\n\n" +
                "RELIC CLAIMED: HALO FRAGMENT  (1 / 9)";
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        void OnPlayerDamaged(float amount) => damageT = Mathf.Clamp01(damageT + 0.35f + amount / 60f);
        void OnPlayerHealed(float amount) => healT = Mathf.Clamp01(healT + amount / 20f);
        void OnHit() { hitT = 0f; hitColor = Color.white; }
        void OnKill() { hitT = 0f; hitColor = Blood; rankPunch = 1f; }
        void OnParried(Vector3 p) { hitT = 0f; hitColor = Ember; rankPunch = 1f; }

        void OnSubtitle(string speaker, string text, float duration)
        {
            if (!GameSettings.Current.subtitles) return;
            subtitleSpeaker.text = speaker;
            subtitleSpeaker.color = speaker == VoiceLines.Guide ? new Color(1f, 0.85f, 0.55f) : Blood;   // a luz fala em ouro
            subtitleText.text = text;
            // "a língua dos anjos" só sob a glossolalia (letras gregas); as falas gravadas são em inglês
            subtitleHint.enabled = text.Length > 0 && text[0] >= '\u0391' && text[0] <= '\u03A9';
            subtitleUntil = Time.unscaledTime + duration;
        }

        void OnBigMessage(string title, string sub)
        {
            bigTitle.text = title;
            bigSub.text = sub;
            bigTitle.GetComponent<AnimatedText>()?.Restart();
            var sa = bigSub.GetComponent<AnimatedText>();
            if (sa != null) sa.Restart(string.IsNullOrEmpty(title) ? 0f : 0.35f);
            bigUntil = Time.unscaledTime + 3.2f;
        }

        void OnBossStarted(EnemyHealth b) => bossBar.Bind(b);

        void OnBossDefeated(EnemyHealth b) { }

        void OnEnchantment(SwordEnchantment e)
        {
            int i = Mathf.Clamp(e.circle, 0, 8);
            relicSlots[i].color = e.color;
            relicSlots[i].rectTransform.parent.localScale = Vector3.one * 1.3f;
        }

        // =====================================================================
        // Helpers de UI
        // =====================================================================

        struct RectSpec
        {
            public Vector2 min, max, pivot, pos, size;
        }

        static RectSpec Stretch() => new RectSpec { min = Vector2.zero, max = Vector2.one, pivot = new Vector2(0.5f, 0.5f), pos = Vector2.zero, size = Vector2.zero };

        static RectSpec R(Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size) =>
            new RectSpec { min = min, max = max, pivot = pivot, pos = pos, size = size };

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static Image Img(string name, Transform parent, RectSpec s, Color color)
        {
            var rt = Rect(name, parent, s.min, s.max, s.pivot, s.pos, s.size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(string name, Transform parent, RectSpec s, string text, int size, TextAnchor anchor, Color color)
        {
            var rt = Rect(name, parent, s.min, s.max, s.pivot, s.pos, s.size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static Sprite radialGlow;

        static Sprite RadialGlowSprite()
        {
            if (radialGlow != null) return radialGlow;
            const int w = 128, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WRATH_WeaponGlow" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w - 0.5f, dy = (y + 0.5f) / h - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            radialGlow = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return radialGlow;
        }

        static Sprite RadialSprite()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WRATH_Vignette" };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s - 0.5f, dy = (y + 0.5f) / s - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float a = Mathf.SmoothStep(0.45f, 1.15f, d);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }
    }
}
