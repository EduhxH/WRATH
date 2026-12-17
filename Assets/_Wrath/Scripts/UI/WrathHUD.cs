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
    /// HUD inteira gerada por código (uGUI), sem prefabs. Barras inclinadas e placas escuras, números grossos:
    /// - Embaixo à esquerda: o ícone de vida (gota de sangue), o número da vida e a barra vermelha com 10 marcas (o dano pisca,
    ///   deixa um rastro claro que escoa; o dano que não volta fica listrado no fim). Acima, as cargas do dash
    ///   (uma barrinha dourada por carga) e as 9 relíquias (losangos que acendem na cor de cada uma).
    /// - Embaixo à direita: a silhueta da arma atual, os slots (1-4) e a placa com o nome.
    /// - No alto à direita: pontos de estilo, a letra do rank que enche de baixo para cima, a palavra e o feed.
    /// - No alto, no meio: a barra do chefe (BossBar). Centro: mira e hitmarker.
    /// - Legendas embaixo (nome de quem fala + a fala, sobre uma faixa escura) e o cartão de título (pincelada de
    ///   tinta preta com o título grande e o subtítulo vermelho).
    /// - Telas: morte (DeathScreen) e fim da demo (ShowEnd).
    /// </summary>
    public class WrathHUD : MonoBehaviour
    {
        public static WrathHUD Instance { get; private set; }

        static readonly Color HpRed = new Color(0.88f, 0.13f, 0.14f);
        static readonly Color HpLow = new Color(1f, 0.42f, 0.2f);
        static readonly Color StGold = new Color(0.98f, 0.74f, 0.27f);
        static readonly Color PlateDark = new Color(0.02f, 0.02f, 0.025f, 0.66f);

        Canvas canvas;
        CanvasGroup rootGroup, playGroup;

        /// <summary>
        /// Fade de tela cheia dos atos (0..1, o ChaseHUD e o Act4HUD escrevem todo quadro): por baixo do branco/preto
        /// a HUD de jogo (vida, arma, estilo, chefe, mira) some; o cartão de título e as legendas continuam por cima.
        /// </summary>
        public float Cover { get; set; }
        CanvasGroup weaponGroup;

        // jogador
        RectTransform playerPanel, staminaGroup, relicGroup, staminaRow;
        SlantBar hpBar;
        Image hpIcon;
        Text hpText;
        readonly List<SlantBar> stBars = new List<SlantBar>();
        readonly Image[] relicPips = new Image[9], relicGlow = new Image[9];
        readonly bool[] relicOwned = new bool[9];
        readonly float[] relicPop = new float[9];
        readonly Color[] relicColor = new Color[9];
        float lastHp = -1f, barShake, iconFlash, introT;
        int shownHp = -1, lastCharges = -1, stCount = -1;

        // estilo
        CanvasGroup styleGroup, rankGroup;
        RectTransform rankRoot, rankFillMask;
        Text scoreText, rankBack, rankFront, rankWord;
        readonly Text[] feedLines = new Text[7];
        readonly string[] feedShownLabel = new string[7];
        readonly int[] feedShownCount = new int[7];
        const float LetterH = 230f;
        float rankPunch, rankSlam = 1f, rankShake, scoreShown, scorePunch;
        int shownRank = -1, shownScore = -1;

        // arma
        RectTransform weaponPanel, weaponIconRt;
        RawImage weaponIcon;
        Text weaponText;
        readonly List<Image> slotPlates = new List<Image>();
        readonly List<Text> slotNums = new List<Text>();
        Texture2D[] weaponIcons;
        int shownWeapon = -1, slotCount = -1;
        float weaponSwapT = 1f;

        // chefe
        BossBar bossBar;

        // centro
        RectTransform crosshair;
        readonly Image[] hitmarks = new Image[4];
        float hitT = 1f;
        Color hitColor = Color.white;

        // overlays
        Image damageVignette, healFlash;
        float damageT, healT;
        SubtitleView subtitles;

        // cartão de título
        RectTransform bigRoot, bigMask, bigStroke;
        CanvasGroup bigGroup;
        Text bigTitle, bigSub, bigNotice;
        float bigStart = -10f, bigUntil;
        bool bigNoticeMode;

        /// <summary>O cartão de título está na tela (os avisos dos atos esperam ele sair para não sobrepor).</summary>
        public bool BigMessageActive => Time.unscaledTime < bigUntil;

        /// <summary>Recolhe o cartão de título agora (um aviso urgente dos atos tomou a tela).</summary>
        public void DismissBigMessage()
        {
            if (Time.unscaledTime < bigUntil) bigUntil = Time.unscaledTime;
        }

        // telas
        DeathScreen deathScreen;
        GameObject endScreen;
        Text endStats, endValues;
        float endShownAt = -1f;
        CanvasGroup endGroup;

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
            rootGroup = gameObject.AddComponent<CanvasGroup>();
            rootGroup.interactable = false;

            // overlays de tela cheia (atrás de tudo)
            var vignetteSprite = RadialSprite();
            damageVignette = UIKit.Image(root, "DamageVignette", new Color(HpRed.r, HpRed.g, HpRed.b, 0f), null, vignetteSprite);
            healFlash = UIKit.Image(root, "HealFlash", new Color(1f, 0.9f, 0.75f, 0f), null, vignetteSprite);

            // a HUD de jogo num grupo só (some sob os fades dos atos)
            var play = UIKit.Stretch("Play", root);
            playGroup = play.gameObject.AddComponent<CanvasGroup>();
            playGroup.interactable = false;
            playGroup.blocksRaycasts = false;
            BuildPlayerPanel(play);
            BuildWeaponPanel(play);
            BuildStylePanel(play);
            bossBar = BossBar.Create(play);
            BuildCrosshair(play);
            BuildSubtitles(root);
            BuildBigMessage(root);
            BuildEndScreen(root);
            deathScreen = DeathScreen.Create();
        }

        /// <summary>Canvas próprio para um painel que muda todo frame: só ele é remontado, não a HUD inteira.</summary>
        static void Isolate(RectTransform rt) => rt.gameObject.AddComponent<Canvas>();

        void BuildPlayerPanel(RectTransform root)
        {
            playerPanel = UIKit.BottomLeft(root, "PlayerPanel", 56f, 48f, 620f, 150f);
            Isolate(playerPanel);

            // vida: ícone (gota de sangue numa placa vermelha), número e a barra
            var iconRt = UIKit.BottomLeft(playerPanel, "HpIcon", 0f, 0f, 50f, 40f);
            hpIcon = HudKit.Plate(iconRt, "Plate", UIKit.Stretch("Plate", iconRt), HpRed);
            // gota de sangue branca na placa vermelha
            UIKit.Image(iconRt, "Drop", Color.white, UIKit.Rect("Drop", iconRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 1f), new Vector2(30f, 30f)), HudKit.Drop);
            hpText = HudKit.Number(UIKit.BottomLeft(playerPanel, "HpNumber", 60f, -3f, 90f, 46f), "100", 46, TextAnchor.MiddleLeft, Color.white);
            var barRt = UIKit.BottomLeft(playerPanel, "HpBar", 146f, 4f, 400f, 32f);
            hpBar = SlantBar.Create(barRt, HpRed, HudKit.Slant, 10);
            hpBar.Snap(0f);

            // dash: uma barrinha dourada por carga
            staminaGroup = UIKit.Rect("Stamina", playerPanel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            staminaRow = UIKit.BottomLeft(staminaGroup, "Row", 160f, 46f, 250f, 14f);

            // relíquias: 9 losangos inclinados
            relicGroup = UIKit.Rect("Relics", playerPanel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            for (int i = 0; i < 9; i++)
            {
                var rt = UIKit.BottomLeft(relicGroup, "Relic" + i, 166f + i * 22f, 70f, 15f, 15f);
                HudKit.Plate(rt, "Back", UIKit.Stretch("Back", rt), new Color(0f, 0f, 0f, 0.55f));
                var inner = UIKit.Stretch("Inner", rt, 2f);
                relicGlow[i] = UIKit.Image(rt, "Glow", new Color(1f, 1f, 1f, 0f), UIKit.Rect("Glow", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f)), UIKit.SoftDot);
                relicPips[i] = HudKit.Plate(inner, "Fill", inner, new Color(1f, 1f, 1f, 0.14f));
                relicColor[i] = UIKit.Gold;
            }
        }

        /// <summary>Refaz as barrinhas do dash (uma por carga).</summary>
        void BuildStaminaBars(int count)
        {
            stCount = count;
            for (int i = staminaRow.childCount - 1; i >= 0; i--) Destroy(staminaRow.GetChild(i).gameObject);
            stBars.Clear();
            float gap = 8f, w = (staminaRow.sizeDelta.x - gap * (count - 1)) / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                var rt = UIKit.BottomLeft(staminaRow, "Charge" + i, i * (w + gap), 0f, w, staminaRow.sizeDelta.y);
                var b = SlantBar.Create(rt, StGold, HudKit.Slant, 0, new Color(1f, 1f, 1f, 0.6f), 3f);
                b.Instant = true;
                b.Snap(0f);
                stBars.Add(b);
            }
        }

        /// <summary>Embaixo à direita: silhueta da arma atual (foto do modelo 3D), slots e a placa com o nome.</summary>
        void BuildWeaponPanel(RectTransform root)
        {
            weaponPanel = UIKit.BottomRight(root, "WeaponPanel", 56f, 48f, 520f, 250f);
            Isolate(weaponPanel);
            weaponGroup = weaponPanel.gameObject.AddComponent<CanvasGroup>();
            weaponGroup.alpha = 0f;   // só aparece com uma arma na mão
            var plateRt = UIKit.BottomRight(weaponPanel, "NamePlate", 0f, 0f, 340f, 42f);
            HudKit.Plate(plateRt, "Plate", UIKit.Stretch("Plate", plateRt), PlateDark, HudKit.Slant, plateRt);
            HudKit.Plate(plateRt, "Rim", UIKit.Rect("Rim", plateRt, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f)), new Color(1f, 1f, 1f, 0.28f), HudKit.Slant, plateRt);
            HudKit.Plate(plateRt, "Accent", UIKit.Rect("Accent", plateRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 0f)), UIKit.Red, HudKit.Slant, plateRt);
            weaponText = UIKit.Label(UIKit.Rect("Name", plateRt, Vector2.zero, Vector2.one, new Vector2(1f, 0.5f), new Vector2(-30f, 1f), new Vector2(-50f, 0f)),
                "", 28, TextAnchor.MiddleRight, Color.white, Face.Bold, 2f, true, true);
            UIKit.SlashIn(weaponText.GetComponent<AnimatedText>());

            weaponIconRt = UIKit.Rect("Icon", weaponPanel, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 92f), new Vector2(380f, 150f));
            weaponIcon = weaponIconRt.gameObject.AddComponent<RawImage>();
            weaponIcon.raycastTarget = false;
            weaponIcon.enabled = false;
            var sh = weaponIconRt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.7f);
            sh.effectDistance = new Vector2(4f, -4f);
        }

        void BuildSlots(int count)
        {
            slotCount = count;
            foreach (var p in slotPlates) if (p != null) Destroy(p.transform.parent.gameObject);
            slotPlates.Clear();
            slotNums.Clear();
            for (int i = 0; i < count; i++)
            {
                float x = (count - 1 - i) * 40f;
                var rt = UIKit.BottomRight(weaponPanel, "Slot" + i, x + 6f, 50f, 34f, 28f);
                slotPlates.Add(HudKit.Plate(rt, "Plate", UIKit.Stretch("Plate", rt), PlateDark));
                slotNums.Add(UIKit.Label(UIKit.Stretch("Num", rt), (i + 1).ToString(), 22, TextAnchor.MiddleCenter, UIKit.Grey, Face.Display, 0f, false));
            }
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
            if (slotCount != list.Count) { BuildSlots(list.Count); shownWeapon = -1; }

            int cur = p.Weapons.CurrentIndex;
            weaponGroup.alpha = Mathf.MoveTowards(weaponGroup.alpha, cur >= 0 && cur < list.Count ? 1f : 0f, dt * 5f);
            if (cur != shownWeapon && cur >= 0 && cur < list.Count)
            {
                shownWeapon = cur;
                weaponSwapT = 0f;
                var tex = cur < weaponIcons.Length ? weaponIcons[cur] : null;
                weaponIcon.texture = tex;
                weaponIcon.enabled = tex != null;
                if (tex != null)
                {
                    // a silhueta cabe na caixa sem distorcer
                    float aspect = tex.width / (float)Mathf.Max(1, tex.height);
                    float w = Mathf.Min(380f, 150f * aspect), h = w / Mathf.Max(0.01f, aspect);
                    weaponIconRt.sizeDelta = new Vector2(w, h);
                }
                weaponText.text = (list[cur].displayName ?? "").ToUpperInvariant();
                weaponText.GetComponent<AnimatedText>().Restart();
                for (int i = 0; i < slotPlates.Count; i++)
                {
                    bool on = i == cur;
                    slotPlates[i].color = on ? Color.white : PlateDark;
                    slotNums[i].color = on ? UIKit.Ink : UIKit.Grey;
                }
            }

            // troca: a silhueta entra da direita, clara, e assenta; depois balança de leve
            weaponSwapT = Mathf.Min(1f, weaponSwapT + dt / 0.3f);
            float e = 1f - Mathf.Pow(1f - weaponSwapT, 3f);
            float t = Time.unscaledTime;
            weaponIconRt.anchoredPosition = new Vector2(-10f + (1f - e) * 120f, 92f + Mathf.Sin(t * 1.7f) * 1.5f);
            Color c = Color.Lerp(new Color(1f, 0.55f, 0.45f), new Color(0.95f, 0.94f, 0.92f), e);
            c.a = Mathf.Clamp01(e * 1.4f) * 0.95f;
            weaponIcon.color = c;
        }

        void BuildStylePanel(RectTransform root)
        {
            var panel = UIKit.TopRight(root, "StylePanel", 56f, 40f, 460f, 600f);
            Isolate(panel);
            styleGroup = panel.gameObject.AddComponent<CanvasGroup>();

            UIKit.Caption(UIKit.TopRight(panel, "Label", 0f, 0f, 300f, 22f), "STYLE", 16, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.75f), true);
            scoreText = HudKit.Number(UIKit.TopRight(panel, "Score", 0f, 18f, 360f, 58f), "0", 58, TextAnchor.MiddleRight, Color.white);
            HudKit.Plate(panel, "Rule", UIKit.TopRight(panel, "Rule", 0f, 82f, 200f, 3f), new Color(1f, 1f, 1f, 0.5f));

            // a letra do rank: fundo apagado e a frente que enche de baixo para cima (máscara)
            var rankBox = UIKit.TopRight(panel, "Rank", 0f, 92f, 460f, 330f);
            rankGroup = rankBox.gameObject.AddComponent<CanvasGroup>();
            rankRoot = UIKit.Rect("Letter", rankBox, Vector2.one, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-110f, -LetterH * 0.5f), new Vector2(220f, LetterH));
            rankBack = UIKit.Label(UIKit.Stretch("Back", rankRoot), "D", 250, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.2f), Face.Display, 0f, false);
            var bo = rankBack.gameObject.AddComponent<Outline>();
            bo.effectColor = new Color(0f, 0f, 0f, 0.35f);
            bo.effectDistance = new Vector2(2f, -2f);
            rankFillMask = UIKit.Rect("Fill", rankRoot, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 0f));
            rankFillMask.gameObject.AddComponent<RectMask2D>();
            rankFront = UIKit.Label(UIKit.Rect("Front", rankFillMask, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, LetterH)),
                "D", 250, TextAnchor.MiddleCenter, Color.white, Face.Display, 0f, false);
            var fs = rankFront.gameObject.AddComponent<Shadow>();
            fs.effectColor = new Color(0f, 0f, 0f, 0.6f);
            fs.effectDistance = new Vector2(5f, -5f);
            rankWord = UIKit.Label(UIKit.TopRight(rankBox, "Word", 0f, LetterH - 18f, 460f, 48f), "", 40, TextAnchor.MiddleRight, Color.white, Face.Display, 5f, true, true);
            UIKit.SlashIn(rankWord.GetComponent<AnimatedText>());
            rankGroup.alpha = 0f;

            for (int i = 0; i < feedLines.Length; i++)
            {
                feedLines[i] = UIKit.Label(UIKit.TopRight(panel, "Feed" + i, 0f, 372f + i * 30f, 460f, 30f), "", 25, TextAnchor.MiddleRight, Color.white, Face.Condensed, 1.2f, true, true);
                UIKit.SlashIn(feedLines[i].GetComponent<AnimatedText>());
            }
            styleGroup.alpha = 0f;
        }

        void BuildCrosshair(RectTransform root)
        {
            crosshair = UIKit.Rect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            Color c = new Color(1f, 1f, 1f, 0.92f);
            void Tick(string n, Vector2 pos, Vector2 size)
            {
                var img = UIKit.Image(crosshair, n, c, UIKit.Rect(n, crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size));
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.55f);
                o.effectDistance = new Vector2(1f, -1f);
            }
            Tick("Dot", Vector2.zero, new Vector2(3f, 3f));
            Tick("L", new Vector2(-12f, 0f), new Vector2(8f, 2f));
            Tick("R", new Vector2(12f, 0f), new Vector2(8f, 2f));
            Tick("U", new Vector2(0f, 12f), new Vector2(2f, 8f));
            Tick("D", new Vector2(0f, -12f), new Vector2(2f, 8f));
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                hitmarks[i] = UIKit.Image(crosshair, "Hit" + i, Color.white, UIKit.Rect("Hit" + i, crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dir * 17f, new Vector2(13f, 3f)));
                hitmarks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, a);
                hitmarks[i].enabled = false;
            }
        }

        void BuildSubtitles(RectTransform root) => subtitles = SubtitleView.Create(root);

        void BuildBigMessage(RectTransform root)
        {
            bigRoot = UIKit.Rect("BigMessage", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1280f, 220f));
            bigGroup = bigRoot.gameObject.AddComponent<CanvasGroup>();
            bigGroup.blocksRaycasts = false;
            // a pincelada entra da esquerda (máscara que cresce)
            bigMask = UIKit.Rect("Mask", bigRoot, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1280f, 0f));
            bigMask.gameObject.AddComponent<RectMask2D>();
            bigStroke = UIKit.Rect("Stroke", bigMask, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1280f, 0f));
            UIKit.Raw(bigStroke, "Ink", UIKit.InkTexture(1280, 220, UIKit.InkShape.Stroke, 5), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.93f));
            bigTitle = UIKit.Label(UIKit.Rect("Title", bigRoot, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(-120f, 120f)),
                "", 112, TextAnchor.MiddleCenter, Color.white, Face.Display, 7f, false, true);
            UIKit.TitleIn(bigTitle.GetComponent<AnimatedText>());
            bigSub = UIKit.Label(UIKit.Rect("Sub", bigRoot, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(-160f, 40f)),
                "", 28, TextAnchor.MiddleCenter, new Color(1f, 0.3f, 0.28f), Face.Bold, 6f, false, true);
            UIKit.SlashIn(bigSub.GetComponent<AnimatedText>(), 0.35f);
            // aviso sem título: uma linha só, grande
            bigNotice = UIKit.Label(UIKit.Rect("Notice", bigRoot, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(-160f, 90f)),
                "", 64, TextAnchor.MiddleCenter, Color.white, Face.Display, 4f, false, true);
            bigNotice.resizeTextForBestFit = true;
            bigNotice.resizeTextMinSize = 34;
            bigNotice.resizeTextMaxSize = 64;
            bigNotice.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIKit.SlashIn(bigNotice.GetComponent<AnimatedText>(), 0.12f);
            bigGroup.alpha = 0f;
        }

        void BuildEndScreen(RectTransform root)
        {
            var bg = UIKit.Image(root, "EndScreen", new Color(0f, 0f, 0f, 0.82f));
            bg.raycastTarget = true;
            endScreen = bg.gameObject;
            endGroup = endScreen.AddComponent<CanvasGroup>();
            var t = endScreen.transform;
            // tinta à esquerda, como nos menus
            var ink = UIKit.Rect("Ink", t, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1120f, 0f));
            UIKit.Raw(ink, "Texture", UIKit.InkTexture(1120, 1080, UIKit.InkShape.Panel, 7, 0.66f), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.97f));
            UIKit.Caption(UIKit.TopLeft(t, "Kicker", 104f, 120f, 900f, 26f), "CIRCLE I  ·  LIMBO  ·  CLEARED", 18, TextAnchor.MiddleLeft, UIKit.Grey);
            UIKit.Header(UIKit.TopLeft(t, "Title", 96f, 146f, 1100f, 220f), "THE FIRST CIRCLE\nFALLS SILENT", 96, TextAnchor.UpperLeft);
            endStats = UIKit.Label(UIKit.TopLeft(t, "Labels", 104f, 420f, 360f, 300f), "", 28, TextAnchor.UpperLeft, UIKit.Grey, Face.Condensed, 1.5f, false);
            endStats.lineSpacing = 1.42f;
            endValues = UIKit.Label(UIKit.TopLeft(t, "Values", 104f, 420f, 560f, 300f), "", 28, TextAnchor.UpperRight, Color.white, Face.Condensed, 1.5f, false);
            endValues.lineSpacing = 1.42f;
            PromptBar.Create(UIKit.BottomRight(t, "Prompts", 72f, 52f, 1100f, 40f), false, 22,
                new PromptBar.Entry("R", null, "PLAY AGAIN"), new PromptBar.Entry("ESC", null, "TITLE SCREEN"));
            UIKit.Caption(UIKit.BottomLeft(t, "Footer", 104f, 40f, 800f, 24f), "WRATH: ADAPT OR DIE  ·  DEMO", 14, TextAnchor.MiddleLeft, UIKit.Dim);
            endScreen.SetActive(false);
        }

        // =====================================================================
        // Atualização
        // =====================================================================

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // por baixo dos menus (pausa, opções) a HUD some: nada fica sobreposto à tinta do menu
            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, WrathMenu.Covering ? 0f : 1f, dt * 10f);
            playGroup.alpha = 1f - Mathf.Clamp01(Cover);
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
            // entrada: o painel desliza da esquerda
            float ke = Intro(0f, 0.4f), eased = 1f - (1f - ke) * (1f - ke) * (1f - ke);
            Vector2 basePos = new Vector2(56f - (1f - eased) * 120f, 48f);

            var p = WrathPlayer.Instance;
            if (p == null || p.Health == null) { playerPanel.anchoredPosition = basePos; return; }
            var h = p.Health;
            float max = Mathf.Max(1f, h.maxHealth);
            float hp = Mathf.Clamp01(h.Health / max);
            hpBar.Value = introT < 0.25f ? 0f : hp;
            hpBar.Hard = Mathf.Clamp01(h.HardDamage / max);

            // dano: clarão e tremida
            if (lastHp >= 0f && hp < lastHp - 0.0001f)
            {
                hpBar.Flash();
                iconFlash = 1f;
                barShake = Mathf.Min(1f, barShake + 0.35f + (lastHp - hp) * 3f);
            }
            else if (lastHp >= 0f && hp > lastHp + 0.002f) hpBar.Flash(0.5f);
            lastHp = hp;

            int hpNum = Mathf.CeilToInt(h.Health);
            if (hpNum != shownHp)
            {
                shownHp = hpNum;
                hpText.text = Mathf.Max(0, hpNum).ToString();
            }

            float low = hp < 0.3f && !h.IsDead ? 1f - hp / 0.3f : 0f;
            float beat = low > 0f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 6f)), 6f) : 0f;
            hpBar.Danger = low;
            hpBar.FillColor = low > 0f ? Color.Lerp(HpRed, HpLow, beat * low) : HpRed;
            iconFlash = Mathf.MoveTowards(iconFlash, 0f, dt * 3f);
            hpIcon.color = Color.Lerp(HpRed, Color.white, Mathf.Max(iconFlash, beat * low * 0.6f));
            hpText.color = low > 0f ? Color.Lerp(Color.white, HpLow, beat * low) : Color.white;

            barShake = Mathf.MoveTowards(barShake, 0f, dt * 3f);
            playerPanel.anchoredPosition = basePos + (barShake > 0f
                ? new Vector2(Mathf.PerlinNoise(t * 45f, 3f) - 0.5f, Mathf.PerlinNoise(7f, t * 45f) - 0.5f) * 14f * barShake * barShake
                : Vector2.zero);

            // dash: uma barrinha por carga; a que está carregando enche; pronta = clarão
            int count = Mathf.Max(1, p.Motor.MaxStamina);
            if (count != stCount) BuildStaminaBars(count);
            float st = p.Motor.Stamina;
            int charges = Mathf.FloorToInt(st);
            for (int i = 0; i < stBars.Count; i++)
            {
                bool lit = introT >= 0.35f + i * 0.06f;
                float f = lit ? Mathf.Clamp01(st - i) : 0f;
                stBars[i].Value = f;
                stBars[i].FillColor = f >= 1f ? StGold : new Color(StGold.r * 0.62f, StGold.g * 0.5f, StGold.b * 0.35f, 0.85f);
                if (lastCharges >= 0 && charges > lastCharges && i == charges - 1) stBars[i].Flash();
            }
            lastCharges = charges;

            // relíquias: acendem na cor de cada uma (e dão um pulo ao chegar)
            for (int i = 0; i < 9; i++)
            {
                if (!relicOwned[i]) continue;
                relicPop[i] = Mathf.MoveTowards(relicPop[i], 0f, dt * 1.2f);
                Color c = Color.Lerp(relicColor[i], Color.white, relicPop[i]);
                float pulse = 0.85f + 0.15f * Mathf.Sin(t * 2.4f + i);
                relicPips[i].color = new Color(c.r, c.g, c.b, pulse);
                relicGlow[i].color = new Color(c.r, c.g, c.b, 0.18f + 0.6f * relicPop[i]);
                relicPips[i].transform.parent.localScale = Vector3.one * (1f + relicPop[i] * 0.6f);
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
                scoreText.text = sc.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            }
            scorePunch = Mathf.MoveTowards(scorePunch, 0f, dt * 4f);
            scoreText.rectTransform.localScale = Vector3.one * (1f + 0.06f * scorePunch);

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
                    rankWord.GetComponent<AnimatedText>().Restart(0.06f);
                    rankSlam = up ? 0f : 0.5f;
                    rankShake = up ? 1f : 0.4f;
                }
            }
            rankGroup.alpha = Mathf.MoveTowards(rankGroup.alpha, shownRank >= 0 ? 1f : 0f, dt * (shownRank >= 0 ? 8f : 2.5f));
            if (shownRank >= 0)
            {
                var r = s.CurrentRank;
                Color c = r.color;
                bool top = s.RankIndex == s.ranks.Length - 1;
                if (top) c = Color.Lerp(c, Color.white, Mathf.PingPong(t * 6f, 0.35f));

                rankSlam = Mathf.MoveTowards(rankSlam, 1f, dt / 0.2f);
                float e = 1f - (1f - rankSlam) * (1f - rankSlam) * (1f - rankSlam);
                rankPunch = Mathf.MoveTowards(rankPunch, 0f, dt * 3f);
                rankShake = Mathf.MoveTowards(rankShake, 0f, dt * 2.5f);
                rankRoot.localScale = Vector3.one * (Mathf.Lerp(1.9f, 1f, e) + rankPunch * 0.12f);
                rankRoot.localRotation = Quaternion.Euler(0f, 0f, (1f - e) * -8f);
                Vector2 jitter = rankShake > 0f ? new Vector2(Mathf.PerlinNoise(t * 50f, 1f) - 0.5f, Mathf.PerlinNoise(2f, t * 50f) - 0.5f) * 18f * rankShake * rankShake : Vector2.zero;
                rankRoot.anchoredPosition = new Vector2(-110f, -LetterH * 0.5f) + jitter;
                rankFront.color = Color.Lerp(Color.white, c, e);
                rankBack.color = new Color(c.r, c.g, c.b, 0.24f);
                rankWord.color = c;

                // a letra enche de baixo para cima com a barra de estilo (a área útil do glifo é o meio do retângulo)
                float fill = Mathf.Clamp01(s.Fill);
                float hFill = LetterH * (0.2f + 0.6f * fill);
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
                    feedLines[i].text = "<color=#F9BD45>+</color> " + en.label.ToUpperInvariant() + (en.count > 1 ? "  <color=#F9BD45>×" + en.count + "</color>" : "");
                    if (fresh) feedLines[i].GetComponent<AnimatedText>().Restart();
                }
                float age = Time.time - en.time;
                feedLines[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(3.5f - age));
            }
        }

        void UpdateOverlays(float dt)
        {
            float now = Time.unscaledTime;
            damageT = Mathf.MoveTowards(damageT, 0f, dt * 2.5f);
            healT = Mathf.MoveTowards(healT, 0f, dt * 4f);
            var p = WrathPlayer.Instance;
            float low = 0f;
            if (p != null && p.Health != null && !p.Health.IsDead)
            {
                float hp = p.Health.Health / p.Health.maxHealth;
                if (hp < 0.3f) low = (0.3f - hp) / 0.3f * (0.22f + 0.13f * Mathf.Sin(now * 6f));
            }
            // vinhetas de tela cheia: desligadas quando invisíveis (o GPU não desenha à toa)
            float vigA = Mathf.Clamp01(damageT * 0.7f + low);
            damageVignette.enabled = vigA > 0.002f;
            if (damageVignette.enabled) damageVignette.color = new Color(HpRed.r * 0.85f, HpRed.g * 0.6f, HpRed.b * 0.6f, vigA);
            healFlash.enabled = healT > 0.002f;
            if (healFlash.enabled) healFlash.color = new Color(1f, 0.85f, 0.7f, healT * 0.22f);

            hitT = Mathf.MoveTowards(hitT, 1f, dt * 6f);
            bool showHit = hitT < 1f;
            for (int i = 0; i < 4; i++)
            {
                hitmarks[i].enabled = showHit;
                if (showHit) hitmarks[i].color = new Color(hitColor.r, hitColor.g, hitColor.b, 1f - hitT);
            }

            // cartão de título: a pincelada pinta da esquerda para a direita; sai com fade
            bool showBig = now < bigUntil;
            bigGroup.alpha = Mathf.MoveTowards(bigGroup.alpha, showBig ? 1f : 0f, dt * (showBig ? 6f : 2.4f));
            if (bigGroup.alpha > 0.001f)
            {
                float wk = Mathf.Clamp01((now - bigStart) / 0.32f);
                float we = 1f - (1f - wk) * (1f - wk) * (1f - wk);
                float full = bigNoticeMode ? 1040f : 1280f;
                bigMask.sizeDelta = new Vector2(full * we, 0f);
                bigMask.anchoredPosition = new Vector2((1280f - full) * 0.5f, 0f);
                bigRoot.anchoredPosition = new Vector2(showBig ? 0f : (1f - bigGroup.alpha) * 40f, 190f);
            }

            if (endScreen.activeSelf && endShownAt >= 0f)
                endGroup.alpha = Mathf.Clamp01((now - endShownAt) / 0.5f);
        }

        // =====================================================================
        // API usada pelos diretores
        // =====================================================================

        /// <summary>
        /// Tela de morte (DeathScreen): corte para o preto, a alma de brasa racha e estilhaça, falas digitadas com
        /// voz e música, e depois RISE AGAIN / TITLE SCREEN. flow = o diretor da cena (Restart / ReturnToMenu).
        /// R e Esc continuam funcionando a qualquer momento (o diretor da cena cuida deles).
        /// </summary>
        public void ShowDeath(DeathContext context, IGameFlow flow)
        {
            if (deathScreen == null) deathScreen = DeathScreen.Create();
            HideTransient();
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

        /// <summary>Mantido por compatibilidade: a pausa agora é a do WrathMenu (a HUD só some com ela).</summary>
        public void ShowPause(bool show) { }
        public void SetCrosshairVisible(bool show) => crosshair.gameObject.SetActive(show);
        /// <summary>Esconde o painel da arma (o Ato 3 não tem combate).</summary>
        public void SetWeaponPanelVisible(bool show) { if (weaponPanel != null) weaponPanel.gameObject.SetActive(show); }
        public void SetPlayerPanelVisible(bool show) { if (playerPanel != null) playerPanel.gameObject.SetActive(show); }
        /// <summary>Mostra/esconde as barrinhas do dash (o Ato 4 desliga o dash e mostra o anel de escalada).</summary>
        public void SetStaminaPipsVisible(bool show)
        {
            if (staminaGroup != null) staminaGroup.gameObject.SetActive(show);
        }

        /// <summary>Some na hora com o que é passageiro (legenda, cartão de título): telas cheias por cima não ficam sobrepostas.</summary>
        public void HideTransient()
        {
            bigUntil = 0f;
            if (subtitles != null) subtitles.Hide();
            if (bigGroup != null) bigGroup.alpha = 0f;
        }

        public void ShowEnd(float seconds, int kills, int score, int highestRank, float damageTaken)
        {
            HideTransient();
            // a HUD de jogo inteira sai (vida, arma, estilo, barra do chefe, mira): nada aparece através da tinta
            if (playGroup != null) playGroup.gameObject.SetActive(false);
            endScreen.SetActive(true);
            endShownAt = Time.unscaledTime;
            endGroup.alpha = 0f;
            var s = StyleMeter.Instance;
            string rank = s != null && highestRank >= 0 ? s.ranks[highestRank].letter + "  ·  " + s.ranks[highestRank].word : "NONE";
            int min = Mathf.FloorToInt(seconds / 60f), sec = Mathf.FloorToInt(seconds % 60f);
            endStats.text = "TIME\nKILLS\nSTYLE\nHIGHEST RANK\nBLOOD LOST\nRELIC CLAIMED";
            endValues.text =
                min.ToString("00") + ":" + sec.ToString("00") + "\n" +
                kills + "\n" +
                score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "\n" +
                rank + "\n" +
                Mathf.RoundToInt(damageTaken) + "\n" +
                "HALO FRAGMENT  ·  1 / 9";
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        void OnPlayerDamaged(float amount) => damageT = Mathf.Clamp01(damageT + 0.35f + amount / 60f);
        void OnPlayerHealed(float amount) => healT = Mathf.Clamp01(healT + amount / 20f);
        void OnHit() { hitT = 0f; hitColor = Color.white; }
        void OnKill() { hitT = 0f; hitColor = HpRed; rankPunch = 1f; }
        void OnParried(Vector3 p) { hitT = 0f; hitColor = UIKit.Gold; rankPunch = 1f; }

        void OnSubtitle(string speaker, string text, float duration)
        {
            if (!GameSettings.Current.subtitles) return;
            if (endScreen.activeSelf || (deathScreen != null && deathScreen.Running)) return;
            subtitles.Show(speaker, text, duration);
        }

        void OnBigMessage(string title, string sub)
        {
            if (endScreen.activeSelf || (deathScreen != null && deathScreen.Running)) return;
            bigNoticeMode = string.IsNullOrEmpty(title);
            title = (title ?? "").ToUpperInvariant();
            sub = (sub ?? "").ToUpperInvariant();
            if (bigNoticeMode)
            {
                bigTitle.text = "";
                bigSub.text = "";
                bigNotice.text = sub;
                bigNotice.GetComponent<AnimatedText>().Restart(0.12f);
            }
            else
            {
                bigNotice.text = "";
                bigTitle.text = title;
                bigTitle.fontSize = title.Length > 16 ? 84 : 112;
                bigSub.text = sub;
                var ls = bigSub.GetComponent<LetterSpacing>();
                if (ls != null) ls.spacing = sub.Length > 36 ? 1.5f : 6f;
                bigSub.fontSize = sub.Length > 48 ? 22 : 28;
                bigTitle.GetComponent<AnimatedText>().Restart(0.08f);
                bigSub.GetComponent<AnimatedText>().Restart(0.35f);
            }
            bigStart = Time.unscaledTime;
            bigUntil = Time.unscaledTime + 3.4f;
        }

        void OnBossStarted(EnemyHealth b) => bossBar.Bind(b);

        /// <summary>
        /// Barra de chefe para algo sem EnemyHealth (o Colosso do Ato 4): health = 0..1, dead = a barra estoura,
        /// phase2 = cor da segunda fase, hidden = some enquanto for verdade.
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
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        static Sprite radialSprite;

        static Sprite RadialSprite()
        {
            if (radialSprite != null) return radialSprite;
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
            radialSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            return radialSprite;
        }
    }
}
