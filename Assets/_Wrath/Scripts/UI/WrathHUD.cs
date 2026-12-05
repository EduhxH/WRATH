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
    /// HUD inteira gerada por código (uGUI), sem prefabs, no estilo das HUDs de ação góticas (arte em GothicArt):
    /// - Canto superior esquerdo: emblema (cruz de ferro, garras, gema vermelha que pulsa), a vida em 10 células
    ///   verdes dentro de um tubo de metal com ponta de lâmina (o dano pisca branco e deixa um rastro laranja que
    ///   esvazia; o dano duro escurece as células do fim), a estamina em células douradas (uma por carga do dash)
    ///   e 9 garras de ferro onde acende uma chama por relíquia conquistada.
    ///   A HUD entra animada: o emblema gira, os tubos se estendem e as células acendem uma a uma.
    /// - Canto superior direito: pontos de estilo com a gema (contam subindo), a letra do rank enorme que enche
    ///   de baixo para cima com a barra de estilo (bate na tela ao subir, cai ao descer), a palavra do rank que
    ///   entra cortando da direita e o feed de bônus.
    /// - Canto inferior direito: arma atual.  Embaixo: barra do chefe (BossBar).  Centro: mira, hitmarker,
    ///   títulos de "missão" (letras que se fecham com clarão e um risco de luz).  Legendas embaixo.
    /// - Telas: morte (DeathScreen), pausa antiga e fim da demo.
    /// Fonte: a gótica do UIKit (Cloister Black).
    /// </summary>
    public class WrathHUD : MonoBehaviour
    {
        public static WrathHUD Instance { get; private set; }

        static readonly Color Blood = new Color(0.78f, 0.05f, 0.06f);
        static readonly Color Ember = new Color(1f, 0.45f, 0.22f);
        static readonly Color Bone = new Color(0.93f, 0.89f, 0.84f);
        static readonly Color HpGreen = new Color(0.25f, 0.9f, 0.18f);
        static readonly Color HpLost = new Color(1f, 0.5f, 0.12f);
        static readonly Color HpHard = new Color(0.2f, 0.19f, 0.21f, 0.96f);
        static readonly Color StGold = new Color(1f, 0.8f, 0.3f);

        // geometria do painel do jogador (px da referência 1920x1080, a partir do canto superior esquerdo do painel)
        const int HpCells = 10;
        const float CellX = 160f, CellW = 34f, CellGap = 4f, CellY = 49f, CellH = 22f;
        const float StX = 160f, StY = 95f, StW = 236f, StH = 18f;

        Font font;
        Canvas canvas;

        // jogador
        RectTransform playerPanel, emblemRt, hpRailRt, hpBladeRt, stRailRt, stBladeRt, stCellsRt, glintRt, staminaGroup;
        Image gemGlow;
        readonly Image[] hpFill = new Image[HpCells], hpGhost = new Image[HpCells], hpHard = new Image[HpCells], hpFlash = new Image[HpCells];
        readonly float[] cellFlash = new float[HpCells], shownFill = new float[HpCells], shownGhost = new float[HpCells], shownHard = new float[HpCells];
        readonly List<Image> stFill = new List<Image>(), stFlash = new List<Image>();
        readonly List<float> stFlashT = new List<float>();
        readonly RectTransform[] claws = new RectTransform[9];
        readonly Image[] flames = new Image[9], flameGlows = new Image[9];
        readonly bool[] relicOwned = new bool[9];
        readonly float[] relicPop = new float[9];
        readonly Color[] relicColor = new Color[9];
        Text weaponText, slotText;
        float hpGhostValue = 1f, ghostHold, lastHp = -1f, barShake, gemFlash, glintT = -1f, introT;
        int lastCharges = -1, stCount = -1;

        // estilo
        CanvasGroup styleGroup, rankGroup;
        RectTransform rankRoot, rankFillMask, scoreGemRt;
        Text scoreText, rankBack, rankFront, rankWord;
        Outline rankFrontGlow;
        readonly Text[] feedLines = new Text[8];
        readonly string[] feedShownLabel = new string[8];
        readonly int[] feedShownCount = new int[8];
        const float LetterH = 250f;
        float rankPunch, rankSlam = 1f, rankShake, scoreShown, scorePunch;
        int shownRank = -1, shownScore = -1;

        // arma (canto inferior direito, estilo ULTRAKILL)
        RectTransform weaponPanel, weaponIconRt;
        RawImage weaponIcon;
        Texture2D[] weaponIcons;
        int shownWeapon = -1;
        float weaponSwapT = 1f;

        // chefe
        BossBar bossBar;

        // centro
        RectTransform crosshair;
        Image[] hitmarks = new Image[4];
        float hitT = 1f;
        Color hitColor = Color.white;

        // overlays
        Image damageVignette, healFlash, bigLine;
        float damageT, healT, bigStart = -10f;
        Text subtitleSpeaker, subtitleText, subtitleHint;
        CanvasGroup subtitleGroup;
        float subtitleUntil;
        Text bigTitle, bigSub;
        CanvasGroup bigGroup;
        float bigUntil;

        // telas
        DeathScreen deathScreen;
        GameObject pauseScreen, endScreen;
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
            font = UIKit.Font;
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
            var panel = playerPanel = Rect("PlayerPanel", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(700f, 190f));
            Isolate(panel);
            // sombra macia atrás: continua legível em cenário claro (Ato 4)
            var shade = Img("Shade", panel, TLs(-120f, -60f, 900f, 330f), new Color(0f, 0f, 0f, 0.5f));
            shade.sprite = UIKit.SoftDot;

            // vida: tubo de metal, 10 células, ponta de lâmina
            hpRailRt = Sliced("HPRail", panel, TLs(118f, 40f, 440f, 40f), GothicArt.Rail).rectTransform;
            for (int i = 0; i < HpCells; i++)
            {
                var slot = Sliced("Cell" + i, panel, TLs(CellX + i * (CellW + CellGap), CellY, CellW, CellH), GothicArt.CellSlot);
                var srt = slot.rectTransform;
                hpGhost[i] = CellImage("Ghost", srt, HpLost, 1);
                hpFill[i] = CellImage("Fill", srt, HpGreen, 1);
                hpHard[i] = CellImage("Hard", srt, HpHard, 0);
                hpFlash[i] = CellImage("Flash", srt, new Color(1f, 1f, 1f, 0f), 1);
                hpFlash[i].fillAmount = 1f;
                hpGhost[i].fillAmount = hpFill[i].fillAmount = hpHard[i].fillAmount = 0f;
            }
            // reflexo que passa nas células quando cura
            var glintBox = Rect("Glint", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(CellX, -CellY), new Vector2(HpCells * (CellW + CellGap), CellH));
            glintBox.gameObject.AddComponent<RectMask2D>();
            var glint = Img("Sweep", glintBox, R(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-100f, 0f), new Vector2(70f, 0f)), new Color(1f, 1f, 0.9f, 0.7f));
            glint.sprite = UIKit.ShineSprite;
            glintRt = glint.rectTransform;
            hpBladeRt = Img("HPBlade", panel, TLs(548f, 36f, 88f, 48f), Color.white).rectTransform;
            hpBladeRt.GetComponent<Image>().sprite = GothicArt.Blade;

            // estamina: tubo menor, uma célula dourada por carga do dash
            staminaGroup = Rect("Stamina", panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            stRailRt = Sliced("STRail", staminaGroup, TLs(118f, 88f, 292f, 32f), GothicArt.Rail).rectTransform;
            stCellsRt = Rect("Cells", staminaGroup, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(StX, -StY), new Vector2(StW, StH));
            stBladeRt = Img("STBlade", staminaGroup, TLs(402f, 86f, 66f, 36f), Color.white).rectTransform;
            stBladeRt.GetComponent<Image>().sprite = GothicArt.Blade;

            // garras das relíquias: uma chama por círculo conquistado
            for (int i = 0; i < 9; i++)
            {
                var claw = Img("Claw" + i, panel, TLs(148f + i * 30f, 122f, 30f, 46f), Color.white);
                claw.sprite = GothicArt.Claw;
                claws[i] = claw.rectTransform;
                flameGlows[i] = Img("Glow", claws[i], R(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(10f, -10f), new Vector2(40f, 40f)), new Color(1f, 0.4f, 0.1f, 0f));
                flameGlows[i].sprite = UIKit.SoftDot;
                flames[i] = Img("Flame", claws[i], R(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.35f), new Vector2(10f, -13f), new Vector2(17f, 26f)), Color.white);
                flames[i].sprite = GothicArt.Flame;
                flames[i].enabled = false;
                flameGlows[i].enabled = false;
                relicColor[i] = Ember;
            }

            // emblema por cima da ponta dos tubos, com o brilho da gema
            var emblem = Img("Emblem", panel, TLs(0f, 0f, 172f, 172f), Color.white);
            emblem.sprite = GothicArt.Emblem;
            emblemRt = emblem.rectTransform;
            emblemRt.pivot = new Vector2(0.5f, 0.5f);
            emblemRt.anchoredPosition = new Vector2(86f, -86f);
            gemGlow = Img("GemGlow", emblemRt, R(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(84f, 104f)), new Color(1f, 0.1f, 0.12f, 0f));
            gemGlow.sprite = UIKit.SoftDot;
        }

        /// <summary>Retângulo a partir do canto superior esquerdo do pai (x para a direita, y para baixo).</summary>
        static RectSpec TLs(float x, float y, float w, float h) =>
            R(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));

        static Image Sliced(string name, Transform parent, RectSpec s, Sprite sprite)
        {
            var img = Img(name, parent, s, Color.white);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Preenchimento de célula (brilho de vidro tingido), enchendo da esquerda (origin 0) ou da direita (1).</summary>
        static Image CellImage(string name, RectTransform slot, Color c, int origin)
        {
            var rt = Rect(name, slot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(2f, 2f);
            rt.offsetMax = new Vector2(-2f, -2f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = GothicArt.CellFill;
            img.color = c;
            img.raycastTarget = false;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = origin == 0 ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
            return img;
        }

        /// <summary>Refaz as células da estamina (uma por carga do dash).</summary>
        void BuildStaminaCells(int count)
        {
            stCount = count;
            for (int i = stCellsRt.childCount - 1; i >= 0; i--) Destroy(stCellsRt.GetChild(i).gameObject);
            stFill.Clear(); stFlash.Clear(); stFlashT.Clear();
            float gap = 5f, w = (StW - gap * (count - 1)) / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                var slot = Sliced("Cell" + i, stCellsRt, TLs(i * (w + gap), 0f, w, StH), GothicArt.CellSlot);
                stFill.Add(CellImage("Fill", slot.rectTransform, StGold, 1));
                var f = CellImage("Flash", slot.rectTransform, new Color(1f, 1f, 1f, 0f), 1);
                f.fillAmount = 1f;
                stFlash.Add(f);
                stFlashT.Add(0f);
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
            var panel = Rect("StylePanel", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -20f), new Vector2(480f, 620f));
            Isolate(panel);
            styleGroup = panel.gameObject.AddComponent<CanvasGroup>();
            var shade = Img("Shade", panel, TRs(-60f, -40f, 640f, 520f), new Color(0f, 0f, 0f, 0.35f));
            shade.sprite = UIKit.SoftDot;

            // pontos de estilo com a gema (como o contador de orbes)
            scoreText = Txt("Score", panel, TRs(0f, 0f, 380f, 62f), "0", 48, TextAnchor.MiddleRight, Bone);
            GlowOutline(scoreText, UIKit.TextGlow, 3f);
            var gem = Img("Gem", panel, R(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-80f, -31f), new Vector2(34f, 46f)), Color.white);
            gem.sprite = GothicArt.Gem;
            scoreGemRt = gem.rectTransform;

            // a letra do rank: fundo apagado e a frente que enche de baixo para cima (máscara)
            var rankBox = Rect("Rank", panel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -66f), new Vector2(480f, 360f));
            rankGroup = rankBox.gameObject.AddComponent<CanvasGroup>();
            rankRoot = Rect("Letter", rankBox, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -LetterH * 0.5f), new Vector2(260f, LetterH));
            rankBack = Txt("Back", rankRoot, Stretch(), "D", 200, TextAnchor.MiddleCenter, new Color(0.12f, 0.1f, 0.1f, 0.85f));
            rankFillMask = Rect("Fill", rankRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 0f));
            rankFillMask.gameObject.AddComponent<RectMask2D>();
            rankFront = Txt("Front", rankFillMask, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, LetterH)), "D", 200, TextAnchor.MiddleCenter, Color.white);
            rankFrontGlow = GlowOutline(rankFront, UIKit.TextGlow, 6f);
            rankWord = Txt("Word", rankBox, TRs(0f, LetterH - 26f, 480f, 80f), "", 64, TextAnchor.MiddleRight, Color.white);
            GlowOutline(rankWord, new Color(1f, 1f, 1f, 0.35f), 2f);
            UIKit.SlashIn(UIKit.Animate(rankWord));
            rankGroup.alpha = 0f;

            for (int i = 0; i < feedLines.Length; i++)
            {
                feedLines[i] = Txt("Feed" + i, panel, TRs(0f, 412f + i * 28f, 480f, 28f), "", 24, TextAnchor.MiddleRight, Color.white);
                var fa = UIKit.SlashIn(UIKit.Animate(feedLines[i]));
                fa.revealSlide = 40f;
            }
            styleGroup.alpha = 0f;
        }

        /// <summary>Retângulo a partir do canto superior direito do pai (x para a esquerda, y para baixo).</summary>
        static RectSpec TRs(float x, float y, float w, float h) =>
            R(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-x, -y), new Vector2(w, h));

        static Outline GlowOutline(Text t, Color c, float dist)
        {
            var g = t.gameObject.AddComponent<Outline>();
            g.effectColor = c;
            g.effectDistance = new Vector2(dist, dist);
            return g;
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

            // título de "missão": letras abertas que se fecham com clarão, um risco de luz embaixo, subtítulo cortando
            var big = Rect("BigMessage", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1600f, 190f));
            bigGroup = big.gameObject.AddComponent<CanvasGroup>();
            bigTitle = Txt("Title", big, R(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 120f)), "", 104, TextAnchor.MiddleCenter, Bone);
            GlowOutline(bigTitle, UIKit.TextGlow, 5f);
            bigLine = Img("Slash", big, R(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 66f), new Vector2(1100f, 14f)), new Color(1f, 0.2f, 0.1f, 0.9f));
            bigLine.sprite = UIKit.SoftDot;
            Img("Core", bigLine.rectTransform, R(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-80f, 2f)), new Color(1f, 0.9f, 0.8f, 0.9f));
            bigSub = Txt("Sub", big, R(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 56f)), "", 38, TextAnchor.MiddleCenter, Ember);
            var ta = UIKit.TitleIn(UIKit.Animate(bigTitle));
            ta.tracking = 6f;
            ta.flicker = 0.08f;
            UIKit.SlashIn(UIKit.Animate(bigSub), 0.45f).tracking = 3f;
            bigGroup.alpha = 0f;
        }

        void BuildScreens(RectTransform root)
        {
            deathScreen = DeathScreen.Create();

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

        float Intro(float a, float b) => Mathf.Clamp01((introT - a) / (b - a));

        void UpdatePlayer(float dt)
        {
            introT += dt;
            float t = Time.unscaledTime;

            // entrada: o emblema gira e pousa, os tubos se estendem, as lâminas aparecem
            float ke = Intro(0f, 0.45f), eased = 1f - (1f - ke) * (1f - ke) * (1f - ke);
            emblemRt.localRotation = Quaternion.Euler(0f, 0f, (1f - eased) * 200f);
            float k1 = Intro(0.2f, 0.55f), k2 = Intro(0.3f, 0.65f);
            hpRailRt.localScale = new Vector3(k1 * (2f - k1), 1f, 1f);
            stRailRt.localScale = new Vector3(k2 * (2f - k2), 1f, 1f);
            float kb = Intro(0.5f, 0.7f);
            hpBladeRt.localScale = stBladeRt.localScale = new Vector3(kb, kb, 1f);

            var p = WrathPlayer.Instance;
            if (p == null || p.Health == null)
            {
                emblemRt.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, eased);
                return;
            }
            var h = p.Health;
            float max = Mathf.Max(1f, h.maxHealth);
            float hp = Mathf.Clamp01(h.Health / max);
            float hard = Mathf.Clamp01(h.HardDamage / max);

            // dano: as células atingidas piscam branco, o rastro laranja segura e esvazia, tudo treme
            if (lastHp >= 0f && hp < lastHp - 0.0001f)
            {
                ghostHold = 0.5f;
                gemFlash = 1f;
                barShake = Mathf.Min(1f, barShake + 0.35f + (lastHp - hp) * 3f);
                for (int i = 0; i < HpCells; i++)
                {
                    float lo = i / (float)HpCells, hi = (i + 1) / (float)HpCells;
                    if (hi > hp && lo < lastHp) cellFlash[i] = 1f;
                }
            }
            else if (lastHp >= 0f && hp > lastHp + 0.002f && glintT < 0f) glintT = 0f;
            lastHp = hp;
            ghostHold -= dt;
            if (hpGhostValue < hp) hpGhostValue = hp;
            else if (ghostHold <= 0f) hpGhostValue = Mathf.MoveTowards(hpGhostValue, hp, dt * 0.5f);

            float low = hp < 0.3f && !h.IsDead ? 1f - hp / 0.3f : 0f;
            float beat = low > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 6f)), 6f) : 0f;
            Color green = low > 0f ? Color.Lerp(HpGreen, new Color(1f, 0.35f, 0.12f), beat * (0.4f + 0.6f * low)) : HpGreen;
            for (int i = 0; i < HpCells; i++)
            {
                bool lit = introT >= 0.55f + i * 0.05f;
                if (lit && shownFill[i] < 0f) cellFlash[i] = 1f;   // acendeu agora (entrada)
                float lo = i / (float)HpCells;
                float f = lit ? Mathf.Clamp01((hp - lo) * HpCells) : 0f;
                float g = lit ? Mathf.Clamp01((hpGhostValue - lo) * HpCells) : 0f;
                float hd = Mathf.Clamp01((lo + 1f / HpCells - (1f - hard)) * HpCells);
                if (!Mathf.Approximately(f, shownFill[i])) { hpFill[i].fillAmount = f; shownFill[i] = f; }
                if (!Mathf.Approximately(g, shownGhost[i])) { hpGhost[i].fillAmount = g; shownGhost[i] = g; }
                if (!Mathf.Approximately(hd, shownHard[i])) { hpHard[i].fillAmount = hd; shownHard[i] = hd; }
                if (low > 0f || hpFill[i].color != HpGreen) hpFill[i].color = green;
                if (cellFlash[i] > 0f || hpFlash[i].color.a > 0f)
                {
                    cellFlash[i] = Mathf.MoveTowards(cellFlash[i], 0f, dt * 4f);
                    hpFlash[i].color = new Color(1f, 1f, 1f, cellFlash[i] * 0.85f);
                }
                if (!lit) shownFill[i] = -1f;
            }

            // cura: um reflexo passa pelas células
            if (glintT >= 0f)
            {
                glintT += dt * 1.6f;
                glintRt.anchoredPosition = new Vector2(Mathf.Lerp(-60f, HpCells * (CellW + CellGap) + 60f, glintT), 0f);
                if (glintT >= 1f) { glintT = -1f; glintRt.anchoredPosition = new Vector2(-100f, 0f); }
            }

            // gema: pulsa com a vida baixa, clarão no dano
            gemFlash = Mathf.MoveTowards(gemFlash, 0f, dt * 2.5f);
            gemGlow.color = new Color(1f, 0.1f, 0.12f, Mathf.Clamp01(0.18f + 0.08f * Mathf.Sin(t * 2.2f) + gemFlash * 0.8f + beat * low * 0.8f));
            gemGlow.rectTransform.localScale = Vector3.one * (1f + 0.25f * gemFlash + 0.2f * beat * low);
            emblemRt.localScale = Vector3.one * (Mathf.Lerp(1.8f, 1f, eased) + 0.05f * gemFlash);

            barShake = Mathf.MoveTowards(barShake, 0f, dt * 3f);
            playerPanel.anchoredPosition = new Vector2(22f, -16f) + (barShake > 0f
                ? new Vector2(Mathf.PerlinNoise(t * 45f, 3f) - 0.5f, Mathf.PerlinNoise(7f, t * 45f) - 0.5f) * 16f * barShake * barShake
                : Vector2.zero);

            // estamina: uma célula por carga; a que está carregando fica apagada; pronta = clarão
            int count = Mathf.Max(1, p.Motor.MaxStamina);
            if (count != stCount) BuildStaminaCells(count);
            float st = p.Motor.Stamina;
            int charges = Mathf.FloorToInt(st);
            for (int i = 0; i < stFill.Count; i++)
            {
                bool lit = introT >= 0.9f + i * 0.08f;
                float f = lit ? Mathf.Clamp01(st - i) : 0f;
                if (!Mathf.Approximately(stFill[i].fillAmount, f)) stFill[i].fillAmount = f;
                stFill[i].color = f >= 1f ? StGold : new Color(StGold.r * 0.7f, StGold.g * 0.6f, StGold.b * 0.4f, 0.75f);
                if (lastCharges >= 0 && charges > lastCharges && i == charges - 1) stFlashT[i] = 1f;
                if (stFlashT[i] > 0f || stFlash[i].color.a > 0f)
                {
                    stFlashT[i] = Mathf.MoveTowards(stFlashT[i], 0f, dt * 4f);
                    stFlash[i].color = new Color(1f, 1f, 1f, stFlashT[i] * 0.8f);
                }
            }
            lastCharges = charges;

            // garras: caem na entrada; a chama da relíquia tremula (e explode ao chegar)
            for (int i = 0; i < 9; i++)
            {
                float kc = Intro(0.8f + i * 0.04f, 1.05f + i * 0.04f);
                claws[i].anchoredPosition = new Vector2(148f + i * 30f, -122f + (1f - kc) * 26f);
                claws[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, kc);
                if (!relicOwned[i]) continue;
                relicPop[i] = Mathf.MoveTowards(relicPop[i], 0f, dt * 1.5f);
                float fl = Mathf.PerlinNoise(t * 9f, i * 3.1f);
                Color c = Color.Lerp(relicColor[i], Color.white, relicPop[i]);
                flames[i].color = new Color(c.r, c.g, c.b, kc * (0.75f + 0.25f * fl));
                flames[i].rectTransform.localScale = new Vector3(1f + 0.06f * fl, 0.9f + 0.2f * fl, 1f) * (1f + relicPop[i]);
                flameGlows[i].color = new Color(c.r, c.g, c.b, kc * (0.35f + 0.25f * fl + 0.5f * relicPop[i]));
            }
        }

        void UpdateStyle(float dt)
        {
            var s = StyleMeter.Instance;
            if (s == null) { styleGroup.alpha = 0f; return; }
            float t = Time.unscaledTime;

            bool visible = s.RankIndex >= 0 || s.Feed.Count > 0 || s.TotalScore > 0;
            styleGroup.alpha = Mathf.MoveTowards(styleGroup.alpha, visible ? 1f : 0f, dt * 4f);

            // pontos: o número corre até o total e dá um pulo a cada ganho
            if (scoreShown < s.TotalScore)
            {
                scoreShown = Mathf.MoveTowards(scoreShown, s.TotalScore, Mathf.Max(40f, (s.TotalScore - scoreShown) * 6f) * dt);
                scorePunch = 1f;
            }
            else scoreShown = s.TotalScore;
            int sc = Mathf.RoundToInt(scoreShown);
            if (sc != shownScore)
            {
                shownScore = sc;
                scoreText.text = sc.ToString();
                scoreGemRt.anchoredPosition = new Vector2(-(scoreText.preferredWidth + 14f), -31f);
            }
            scorePunch = Mathf.MoveTowards(scorePunch, 0f, dt * 4f);
            scoreText.rectTransform.localScale = Vector3.one * (1f + 0.08f * scorePunch);
            scoreGemRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f) * 4f);

            // troca de rank: subir = a letra bate na tela; descer = encolhe e entra de novo; sem rank = some
            if (s.RankIndex != shownRank)
            {
                bool up = s.RankIndex > shownRank;
                shownRank = s.RankIndex;
                if (shownRank >= 0)
                {
                    var r = s.CurrentRank;
                    rankBack.text = r.letter;
                    rankFront.text = r.letter;
                    rankWord.text = r.word;
                    rankWord.GetComponent<AnimatedText>().Restart(0.08f);
                    rankSlam = 0f;
                    rankShake = up ? 1f : 0.4f;
                    if (!up) rankSlam = 0.5f;
                }
            }
            rankGroup.alpha = Mathf.MoveTowards(rankGroup.alpha, shownRank >= 0 ? 1f : 0f, dt * (shownRank >= 0 ? 8f : 2.5f));
            if (shownRank >= 0)
            {
                var r = s.CurrentRank;
                Color c = r.color;
                bool top = s.RankIndex == s.ranks.Length - 1;
                if (top) c = Color.Lerp(c, Color.white, Mathf.PingPong(t * 6f, 0.35f));

                // entrada da letra: de 2,4x girada e branca para o tamanho certo
                rankSlam = Mathf.MoveTowards(rankSlam, 1f, dt / 0.22f);
                float e = 1f - (1f - rankSlam) * (1f - rankSlam) * (1f - rankSlam);
                rankPunch = Mathf.MoveTowards(rankPunch, 0f, dt * 3f);
                rankShake = Mathf.MoveTowards(rankShake, 0f, dt * 2.5f);
                rankRoot.localScale = Vector3.one * (Mathf.Lerp(2.4f, 1f, e) + rankPunch * 0.18f);
                rankRoot.localRotation = Quaternion.Euler(0f, 0f, (1f - e) * -14f);
                Vector2 jitter = rankShake > 0f ? new Vector2(Mathf.PerlinNoise(t * 50f, 1f) - 0.5f, Mathf.PerlinNoise(2f, t * 50f) - 0.5f) * 22f * rankShake * rankShake : Vector2.zero;
                rankRoot.anchoredPosition = new Vector2(-150f, -LetterH * 0.5f) + jitter;
                Color white = Color.Lerp(Color.white, c, e);
                rankFront.color = white;
                rankFrontGlow.effectColor = new Color(c.r, c.g * 0.6f, c.b * 0.6f, 0.55f);
                rankWord.color = c;

                // a letra enche de baixo para cima com a barra de estilo (a área útil do glifo é o meio do retângulo)
                float fill = Mathf.Clamp01(s.Fill);
                float hFill = LetterH * (0.18f + 0.66f * fill);
                if (Mathf.Abs(rankFillMask.sizeDelta.y - hFill) > 0.5f) rankFillMask.sizeDelta = new Vector2(0f, hFill);
            }

            for (int i = 0; i < feedLines.Length; i++)
            {
                int idx = s.Feed.Count - 1 - i;
                if (idx < 0)
                {
                    if (feedShownLabel[i] != null) { feedLines[i].text = ""; feedShownLabel[i] = null; }
                    continue;
                }
                var en = s.Feed[idx];
                if (!ReferenceEquals(feedShownLabel[i], en.label) || feedShownCount[i] != en.count)
                {
                    bool fresh = i == 0 && !ReferenceEquals(feedShownLabel[i], en.label);
                    feedShownLabel[i] = en.label;
                    feedShownCount[i] = en.count;
                    feedLines[i].text = "+ " + en.label + (en.count > 1 ? " x" + en.count : "");
                    if (fresh) feedLines[i].GetComponent<AnimatedText>().Restart();
                }
                float age = Time.time - en.time;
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
            // o risco de luz embaixo do título abre do meio para os lados
            float lk = Mathf.Clamp01((Time.unscaledTime - bigStart - 0.25f) / 0.45f);
            bigLine.rectTransform.localScale = new Vector3(1f - (1f - lk) * (1f - lk), 1f, 1f);
            bigLine.enabled = bigGroup.alpha > 0.001f && !string.IsNullOrEmpty(bigTitle.text);
        }

        /// <summary>
        /// Canvas próprio para um painel que muda todo frame: só ele é remontado, não o HUD inteiro.
        /// </summary>
        static void Isolate(RectTransform rt) => rt.gameObject.AddComponent<Canvas>();

        // =====================================================================
        // API usada pelo GameDirector
        // =====================================================================

        /// <summary>
        /// Tela de morte (DeathScreen): corte para o preto, a alma de brasa racha e estilhaça, falas digitadas com
        /// voz e música, e depois RISE AGAIN / TITLE SCREEN. flow = o diretor da cena (Restart / ReturnToMenu).
        /// R e Esc continuam funcionando a qualquer momento (o diretor da cena cuida deles).
        /// </summary>
        public void ShowDeath(DeathContext context, IGameFlow flow)
        {
            if (deathScreen == null) deathScreen = DeathScreen.Create();
            deathScreen.Play(context, flow);
        }

        public void HideDeath() { if (deathScreen != null) deathScreen.Hide(); }
        /// <summary>Esconde a HUD inteira (menu principal).</summary>
        public void SetVisible(bool visible)
        {
            if (canvas == null) return;
            if (visible && !canvas.enabled) introT = 0f;   // a HUD entra animada de novo
            canvas.enabled = visible;
        }
        public void ShowPause(bool show) => pauseScreen.SetActive(show);
        public void SetCrosshairVisible(bool show) => crosshair.gameObject.SetActive(show);
        /// <summary>Esconde o painel da arma (o Ato 3 não tem combate).</summary>
        public void SetWeaponPanelVisible(bool show) { if (weaponPanel != null) weaponPanel.gameObject.SetActive(show); }
        public void SetPlayerPanelVisible(bool show) { if (playerPanel != null) playerPanel.gameObject.SetActive(show); }
        /// <summary>Mostra/esconde a barra de estamina do dash (o Ato 4 desliga o dash e mostra o anel de escalada).</summary>
        public void SetStaminaPipsVisible(bool show)
        {
            if (staminaGroup != null) staminaGroup.gameObject.SetActive(show);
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
            if (sa != null) sa.Restart(string.IsNullOrEmpty(title) ? 0f : 0.45f);
            bigStart = Time.unscaledTime;
            bigUntil = Time.unscaledTime + 3.4f;
        }

        void OnBossStarted(EnemyHealth b) => bossBar.Bind(b);

        /// <summary>
        /// Barra de chefe para algo sem EnemyHealth (o Colosso do Ato 4): health = 0..1, dead = estilhaça e cai,
        /// phase2 = líquido violeta, hidden = some enquanto for verdade.
        /// </summary>
        public void ShowBossBar(string name, System.Func<float> health, System.Func<bool> dead, System.Func<bool> phase2 = null, System.Func<bool> hidden = null)
            => bossBar.Bind(name, health, dead, phase2, hidden);

        void OnBossDefeated(EnemyHealth b) { }

        void OnEnchantment(SwordEnchantment e)
        {
            int i = Mathf.Clamp(e.circle, 0, 8);
            relicColor[i] = e.color;
            relicOwned[i] = true;
            relicPop[i] = 1f;
            flames[i].enabled = true;
            flameGlows[i].enabled = true;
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
            var t = rt.gameObject.AddComponent<GothicText>();
            t.font = font;
            t.text = text;
            t.fontSize = UIKit.Size(size);
            t.fontStyle = UIKit.Gothic ? FontStyle.Normal : FontStyle.Bold;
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
