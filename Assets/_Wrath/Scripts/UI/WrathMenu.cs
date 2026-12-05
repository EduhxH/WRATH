using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Wrath.Core;

namespace Wrath.UI
{
    /// <summary>
    /// Menus do jogo, gerados por código (uGUI) com o UIKit, na estética gótica da HUD (GothicArt, fonte Cloister Black):
    /// uma faixa escura vertical à esquerda (carvão gasto, bordas de ferro com filete de bronze, brasas subindo) com o
    /// título e um menu de texto centralizado; no foco, uma placa de metal com a gema e a ponta de lâmina cresce atrás
    /// do item. Títulos entram como título de missão (letras que se fecham com clarão) e os itens entram cortando.
    /// O cenário aparece inteiro à direita.
    /// - Título: por cima do lobby (a MenuCamera mostra a sala): o logo oficial (Resources/UI/WrathLogo.png),
    ///   PLAY / SETTINGS / QUIT. Esc abre as Configurações.
    /// - Configurações: título e abas (Tela, Iluminação, Controles, Áudio, Jogo) na faixa; as opções num painel à direita.
    /// - Pausa: PAUSED, RESUME / SETTINGS / RESTART / TITLE SCREEN, com o jogo congelado à direita.
    /// O diretor da cena (IGameFlow: GameDirector, Act3Director, Act4Director, EpilogueDirector) abre/fecha os menus
    /// e trata o Esc (Back()). O PLAY chama a ação passada em OpenTitle.
    /// </summary>
    public class WrathMenu : MonoBehaviour
    {
        public static WrathMenu Instance { get; private set; }

        public bool IsOpen => canvas != null && canvas.enabled;
        public bool InSubScreen => current != null && current != mainScreen && current != pauseScreen;
        /// <summary>A tela de título está aberta (e não as Configurações por cima dela).</summary>
        public bool OnTitle => IsOpen && current == mainScreen;
        /// <summary>Segundos desde que a tela atual abriu (evita que o clique que fechou um menu já comece o jogo).</summary>
        public float ScreenAge => Time.unscaledTime - screenShownAt;

        const float BannerX = 90f, BannerW = 560f;

        IGameFlow director;
        Canvas canvas;
        RectTransform root, bannerRt;
        CanvasGroup bannerGroup;
        GameObject mainScreen, settingsScreen, pauseScreen, vignette, pauseDim;
        Action playAction;
        float openedAt;
        RectTransform logoRt;
        Image logoGlow;
        readonly List<AnimatedText> titles = new List<AnimatedText>();

        struct Ember { public RectTransform rt; public Image img; public float speed, phase, life; }
        readonly List<Ember> embers = new List<Ember>();
        GameObject current;
        float screenShownAt;
        readonly Stack<GameObject> history = new Stack<GameObject>();
        readonly Dictionary<GameObject, Selectable> firstItem = new Dictionary<GameObject, Selectable>();

        // configurações
        readonly List<GameObject> tabPanels = new List<GameObject>();
        readonly List<Button> tabButtons = new List<Button>();
        readonly List<List<Selectable>> tabItems = new List<List<Selectable>>();
        readonly List<UIStepper> allSteppers = new List<UIStepper>();
        Button settingsBack, settingsReset;
        int currentTab;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public static WrathMenu Create(IGameFlow director)
        {
            if (Instance != null) { Instance.director = director; return Instance; }
            UIKit.EnsureEventSystem();
            var go = new GameObject("[WrathMenu]");
            var m = go.AddComponent<WrathMenu>();
            m.director = director;
            return m;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
            canvas.enabled = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UIKit.UseMenuCursor(false);
        }

        // =====================================================================
        // API usada pelo diretor da cena (GameDirector / Act3Director)
        // =====================================================================

        /// <summary>Tela de título. onPlay = o que o PLAY faz (o GameDirector voa a câmera e começa a partida).</summary>
        public void OpenTitle(Action onPlay = null)
        {
            playAction = onPlay;
            Opened();
            canvas.enabled = true;
            vignette.SetActive(true);
            pauseDim.SetActive(false);
            history.Clear();
            UIKit.UseMenuCursor(true);
            Show(mainScreen, false);
        }

        /// <summary>Abre as Configurações por cima da tela atual (Esc/Voltar retorna).</summary>
        public void OpenSettings()
        {
            Open(settingsScreen);
            SelectTab(currentTab, true);
        }

        public void ShowPause(bool show)
        {
            if (!show) { Close(); return; }
            Opened();
            canvas.enabled = true;
            vignette.SetActive(false);
            pauseDim.SetActive(true);
            history.Clear();
            UIKit.UseMenuCursor(true);
            Show(pauseScreen, false);
        }

        void Opened()
        {
            if (!canvas.enabled) openedAt = Time.unscaledTime;
        }

        public void Close()
        {
            if (current == settingsScreen) GameSettings.Save();
            history.Clear();
            if (current != null) current.SetActive(false);
            current = null;
            canvas.enabled = false;
            UIKit.UseMenuCursor(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Volta um nível (Esc). Devolve false se já está na tela raiz (principal ou pausa).</summary>
        public bool Back()
        {
            if (!IsOpen || history.Count == 0) return false;
            if (current == settingsScreen) GameSettings.Save();
            Show(history.Pop(), false);
            return true;
        }

        // =====================================================================
        // Navegação entre telas
        // =====================================================================

        void Open(GameObject screen) => Show(screen, true);

        void Show(GameObject screen, bool push)
        {
            if (push && current != null) history.Push(current);
            if (current != null) current.SetActive(false);
            current = screen;
            current.SetActive(true);
            screenShownAt = Time.unscaledTime;
            Refresh();

            // entrada: título de missão e botões escalonados (as letras entram cortando)
            foreach (var a in titles) if (a != null && a.transform.IsChildOf(current.transform)) a.Restart(0.05f);
            int i = 0;
            foreach (var fx in current.GetComponentsInChildren<GlowButtonFx>(true)) fx.PlayEntrance(0.08f + i++ * 0.06f);

            if (firstItem.TryGetValue(screen, out var first) && first != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void Refresh()
        {
            foreach (var st in allSteppers) st.Refresh();
        }

        void Update()
        {
            if (!IsOpen) return;
            var g = UnityEngine.InputSystem.Gamepad.current;
            if (current == settingsScreen && g != null)
            {
                if (g.leftShoulder.wasPressedThisFrame) SelectTab((currentTab + tabPanels.Count - 1) % tabPanels.Count, true);
                if (g.rightShoulder.wasPressedThisFrame) SelectTab((currentTab + 1) % tabPanels.Count, true);
            }
            // fade da tela atual
            if (current != null)
            {
                var cg = current.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = Mathf.Clamp01((Time.unscaledTime - screenShownAt) / 0.25f);
            }
            // a faixa entra deslizando da esquerda quando o menu abre
            float k = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.35f);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            bannerRt.anchoredPosition = new Vector2(BannerX - (1f - e) * 120f, 0f);
            bannerGroup.alpha = e;
            UpdateEmbers(Time.unscaledDeltaTime);

            // logo: desce grande e assenta com um clarão; depois respira devagar
            if (logoRt != null && current == mainScreen)
            {
                float lk = Mathf.Clamp01((Time.unscaledTime - screenShownAt - 0.1f) / 0.5f);
                float le = 1f - (1f - lk) * (1f - lk) * (1f - lk);
                float breathe = 1f + 0.012f * Mathf.Sin(Time.unscaledTime * 1.6f);
                logoRt.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, le) * breathe;
                float flash = Mathf.Clamp01(1f - Mathf.Abs(lk - 0.85f) * 6f);
                logoGlow.color = new Color(1f, 0.15f, 0.08f, 0.35f + 0.1f * Mathf.Sin(Time.unscaledTime * 2.3f) + flash * 0.6f);
            }
        }

        /// <summary>Brasas subindo devagar dentro da faixa.</summary>
        void UpdateEmbers(float dt)
        {
            float h = bannerRt.rect.height;
            for (int i = 0; i < embers.Count; i++)
            {
                var em = embers[i];
                em.life += dt * em.speed;
                if (em.life > 1f)
                {
                    em.life = 0f;
                    em.phase = UnityEngine.Random.Range(0f, 10f);
                    em.speed = UnityEngine.Random.Range(0.05f, 0.12f);
                }
                float x = 40f + Mathf.Repeat(em.phase * 97f, BannerW - 80f) + Mathf.Sin(Time.unscaledTime * 0.9f + em.phase) * 14f;
                em.rt.anchoredPosition = new Vector2(x, em.life * h);
                float a = Mathf.Sin(em.life * Mathf.PI) * (0.35f + 0.35f * Mathf.PerlinNoise(em.phase, Time.unscaledTime * 3f));
                em.img.color = new Color(1f, 0.42f + 0.2f * em.life, 0.16f, a);
                embers[i] = em;
            }
        }

        // =====================================================================
        // Construção
        // =====================================================================

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            root = (RectTransform)transform;

            vignette = UIKit.Image(root, "Vignette", Color.white, null, UIKit.VignetteSprite).gameObject;
            var dim = UIKit.Image(root, "PauseDim", new Color(0.05f, 0f, 0f, 0.55f));
            pauseDim = dim.gameObject;
            UIKit.Image(dim.transform, "Vignette", Color.white, null, UIKit.VignetteSprite);

            BuildBanner();
            BuildMain();
            BuildSettings();
            BuildPause();
            foreach (var s in new[] { mainScreen, settingsScreen, pauseScreen }) s.SetActive(false);

            // sem letras entrando uma a uma nem glitch ao abrir: o texto já aparece pronto
            // (continuam só os efeitos de foco nos botões e o cintilar suave do título)
            foreach (var a in GetComponentsInChildren<AnimatedText>(true))
            {
                a.reveal = false;
                a.glitchChance = 0f;
            }
            // ...menos os títulos e os itens de menu, que entram como nos jogos de ação (título de missão / corte)
            foreach (var a in titles) UIKit.TitleIn(a);
            foreach (var fx in GetComponentsInChildren<GlowButtonFx>(true))
            {
                var la = fx.GetComponentInChildren<AnimatedText>(true);
                if (la != null) UIKit.SlashIn(la).revealSlide = 50f;
            }
        }

        /// <summary>A faixa escura da esquerda (a mesma em todas as telas: só o conteúdo troca).</summary>
        void BuildBanner()
        {
            bannerRt = UIKit.Rect("Banner", root, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(BannerX, 0f), new Vector2(BannerW, 40f));
            bannerGroup = bannerRt.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            var shadow = UIKit.Image(bannerRt, "Shadow", new Color(0f, 0f, 0f, 0.6f), null, UIKit.GlowSprite, true);
            shadow.rectTransform.offsetMin = new Vector2(-46f, -46f);
            shadow.rectTransform.offsetMax = new Vector2(46f, 46f);
            var cloth = UIKit.Stretch("Cloth", bannerRt).gameObject.AddComponent<RawImage>();
            cloth.texture = UIKit.BannerTexture;
            cloth.raycastTarget = false;
            // bordas de ferro com filete de bronze e um fio carmesim por dentro
            UIKit.Image(bannerRt, "EdgeR", Color.white, UIKit.Rect("EdgeR", bannerRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(4f, 0f), new Vector2(16f, 0f)), GothicArt.Trim, true);
            UIKit.Image(bannerRt, "EdgeL", Color.white, UIKit.Rect("EdgeL", bannerRt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(-4f, 0f), new Vector2(16f, 0f)), GothicArt.Trim, true);
            UIKit.Image(bannerRt, "RimR", new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, 0.45f),
                UIKit.Rect("RimR", bannerRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(2f, 0f)));
            // brilho de brasa no pé da faixa
            UIKit.Image(bannerRt, "Heat", new Color(1f, 0.2f, 0.05f, 0.22f),
                UIKit.Rect("Heat", bannerRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BannerW * 1.3f, 380f)), UIKit.SoftDot);
            for (int i = 0; i < 18; i++)
            {
                var img = UIKit.Image(bannerRt, "Ember", new Color(1f, 0.5f, 0.2f, 0f),
                    UIKit.Rect("Ember", bannerRt, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * UnityEngine.Random.Range(3f, 6f)));
                embers.Add(new Ember { rt = img.rectTransform, img = img, life = UnityEngine.Random.value, phase = UnityEngine.Random.Range(0f, 10f), speed = UnityEngine.Random.Range(0.05f, 0.12f) });
            }
        }

        GameObject NewScreen(string name)
        {
            var go = UIKit.Stretch(name, root).gameObject;
            go.AddComponent<CanvasGroup>();
            return go;
        }

        /// <summary>Item de menu centralizado na faixa (y = topo, em px da referência 1920x1080).</summary>
        Button BannerItem(Transform parent, string text, float y, UnityAction onClick, int size = 40) =>
            UIKit.BannerButton(UIKit.TopLeft(parent, text, BannerX, y, BannerW, 62f), text, size, onClick);

        /// <summary>Item preso ao pé da faixa (y = distância do pé da tela).</summary>
        Button BannerFootItem(Transform parent, string text, float y, UnityAction onClick, int size = 28) =>
            UIKit.BannerButton(UIKit.Rect(text, parent, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(BannerX, y), new Vector2(BannerW, 54f)), text, size, onClick);

        /// <summary>Título grande em letra gótica (osso com brasa embaixo), que entra como título de missão.</summary>
        Text BannerTitle(Transform parent, string title, float y, int size, float height)
        {
            var t = UIKit.Text(UIKit.TopLeft(parent, "Title", BannerX + 38f, y, 1200f, height), title, size, TextAnchor.MiddleLeft, Color.white, true, true);
            var a = t.GetComponent<AnimatedText>();
            a.gradient = true;
            a.top = new Color(1f, 0.96f, 0.9f);
            a.bottom = new Color(1f, 0.6f, 0.42f);
            a.flicker = 0.08f;
            a.tracking = 2f;
            titles.Add(a);
            return t;
        }

        /// <summary>Altura / largura do logo oficial recortado (1600 × 322).</summary>
        const float LogoAspect = 322f / 1600f;

        /// <summary>Logo oficial do jogo (Resources/UI/WrathLogo.png) com um brilho vermelho atrás; sem o arquivo, título em texto.</summary>
        void Logo(Transform parent, float y)
        {
            var tex = Resources.Load<Texture2D>("UI/WrathLogo");
            if (tex == null) { BannerTitle(parent, "WRATH", y, 176, 210f); return; }
            const float w = 760f;
            float h = w * LogoAspect;   // proporção do arquivo original (a importação pode redimensionar a textura)
            logoRt = UIKit.Rect("Logo", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(BannerX + 30f + w * 0.5f, -y - h * 0.5f), new Vector2(w, h));
            logoGlow = UIKit.Image(logoRt, "Glow", new Color(1f, 0.15f, 0.08f, 0.35f),
                UIKit.Rect("Glow", logoRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w * 1.25f, h * 2.6f)), UIKit.SoftDot);
            var shadow = UIKit.Stretch("Shadow", logoRt).gameObject.AddComponent<RawImage>();
            shadow.texture = tex;
            shadow.color = new Color(0f, 0f, 0f, 0.75f);
            shadow.raycastTarget = false;
            shadow.rectTransform.anchoredPosition = new Vector2(6f, -6f);
            var img = UIKit.Stretch("Image", logoRt).gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
        }

        /// <summary>Divisor: um tubo de metal fino com a gema no meio.</summary>
        void Divider(Transform parent, float y)
        {
            UIKit.Image(parent, "Divider", Color.white, UIKit.TopLeft(parent, "Divider", BannerX + 40f, y - 7f, BannerW - 80f, 16f), GothicArt.Rail, true);
            UIKit.Image(parent, "DividerGem", Color.white, UIKit.Rect("DividerGem", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(BannerX + BannerW * 0.5f, -y - 1f), new Vector2(22f, 30f)), GothicArt.Gem);
        }

        Text Tagline(Transform parent, string text, float y, int size = 30)
        {
            var tag = UIKit.Text(UIKit.TopLeft(parent, "Tagline", BannerX + 42f, y, BannerW - 60f, 44f), text, size, TextAnchor.MiddleLeft, UIKit.Ember, true, true);
            var ta = tag.GetComponent<AnimatedText>();
            ta.tracking = 6f;
            ta.waveAmp = 1f;
            ta.waveSpeed = 2.5f;
            return tag;
        }

        Text Footer(Transform parent, string text, float y = 34f) =>
            UIKit.Text(UIKit.Rect("Footer", parent, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(BannerX, y), new Vector2(BannerW, 28f)), text, 16, TextAnchor.MiddleCenter, UIKit.Faint, false);

        void BuildMain()
        {
            mainScreen = NewScreen("MainScreen");
            var t = mainScreen.transform;
            Logo(t, 96f);
            Tagline(t, "ADAPT  OR  DIE", 292f, 34);
            Divider(t, 356f);

            var play = BannerItem(t, "PLAY", 470f, () => { if (playAction != null) playAction(); });
            var settings = BannerItem(t, "SETTINGS", 548f, () => { Open(settingsScreen); SelectTab(currentTab, true); });
            var quit = BannerItem(t, "QUIT", 626f, () => director.Quit());
            UIKit.ChainVertical(play, settings, quit);
            firstItem[mainScreen] = play;
            Footer(t, "CIRCLE I  ·  LIMBO  ·  DEMO");
        }

        // ---------------------------------------------------------------------
        // Configurações
        // ---------------------------------------------------------------------

        void BuildSettings()
        {
            settingsScreen = NewScreen("SettingsScreen");
            var t = settingsScreen.transform;
            BannerTitle(t, "SETTINGS", 96f, 74, 110f);
            Divider(t, 220f);

            string[] tabs = { "SCREEN", "LIGHTING", "CONTROLS", "AUDIO", "GAME" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                var tab = BannerItem(t, tabs[i], 262f + i * 66f, () =>
                {
                    SelectTab(idx, false);
                    var items = tabItems[idx];
                    if (items.Count > 0 && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(items[0].gameObject);
                }, 32);
                UIKit.FxOf(tab).Focused += () => { if (currentTab != idx) SelectTab(idx, false); };   // passar por uma aba já a mostra
                tabButtons.Add(tab);
            }

            // painel das opções à direita da faixa (estica com a largura da tela)
            UIKit.Text(UIKit.Rect("Hint", t, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(BannerX + BannerW + 64f, -104f), new Vector2(-(BannerX + BannerW + 64f) - 60f, 30f)),
                "CHANGES APPLY RIGHT AWAY AND ARE SAVED.   LB / RB SWITCH TABS ON A GAMEPAD.", 20, TextAnchor.MiddleLeft, UIKit.Ash, false, true);
            var panelRect = UIKit.Rect("Panel", t, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(BannerX + BannerW + 56f, -150f), new Vector2(-(BannerX + BannerW + 56f) - 56f, 560f));
            UIKit.Glass(t, "Panel", panelRect, UIKit.GlassBg, 0.35f);

            tabItems.Add(BuildTab(panelRect, "Screen", BuildScreenRows));
            tabItems.Add(BuildTab(panelRect, "Lighting", BuildLightingRows));
            tabItems.Add(BuildTab(panelRect, "Controls", BuildControlRows));
            tabItems.Add(BuildTab(panelRect, "Audio", BuildAudioRows));
            tabItems.Add(BuildTab(panelRect, "Game", BuildGameRows));

            settingsReset = BannerFootItem(t, "RESET DEFAULTS", 120f, () => { GameSettings.ResetToDefaults(); Refresh(); }, 26);
            settingsBack = BannerFootItem(t, "BACK", 60f, () => Back(), 30);
            SelectTab(0, false);
        }

        List<Selectable> BuildTab(RectTransform panel, string name, Action<RectTransform, List<Selectable>> rows)
        {
            var content = UIKit.Stretch(name, panel, 28f);
            var items = new List<Selectable>();
            rows(content, items);
            float y = 0f;
            foreach (var it in items)
            {
                ((RectTransform)it.transform).anchoredPosition = new Vector2(0f, -y);
                y += 64f;
            }
            tabPanels.Add(content.gameObject);
            return items;
        }

        /// <summary>
        /// Mostra uma aba. Navegação: na faixa, cima/baixo passa pelas abas, RESET e BACK (com volta) e direita entra
        /// nas opções; nas opções, cima/baixo anda entre elas (esquerda/direita mudam o valor) e passar do topo volta à aba.
        /// </summary>
        void SelectTab(int index, bool focusFirst)
        {
            currentTab = index;
            for (int i = 0; i < tabPanels.Count; i++)
            {
                tabPanels[i].SetActive(i == index);
                var fx = UIKit.FxOf(tabButtons[i]);
                if (fx != null) fx.Fixed = i == index;
            }
            var items = tabItems[index];
            Selectable first = items.Count > 0 ? items[0] : null;
            if (items.Count > 0)
            {
                UIKit.ChainVertical(items.ToArray());
                var nav = first.navigation;
                nav.selectOnUp = tabButtons[index];
                first.navigation = nav;
                var last = items[items.Count - 1];
                nav = last.navigation;
                nav.selectOnDown = settingsReset;
                last.navigation = nav;
            }
            var column = new List<Selectable>(tabButtons) { settingsReset, settingsBack };
            for (int i = 0; i < column.Count; i++)
                column[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = column[(i + column.Count - 1) % column.Count],
                    selectOnDown = column[(i + 1) % column.Count],
                    selectOnRight = first,
                };
            firstItem[settingsScreen] = tabButtons[index];
            foreach (var st in allSteppers) st.Refresh();
            if (focusFirst && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(tabButtons[index].gameObject);
        }

        UIStepper Row(RectTransform parent, List<Selectable> items, string label, Func<string> display, Action<int> step, Func<float> fill = null, bool applyDisplay = false)
        {
            var st = UIKit.Stepper(parent, label, label, display, d =>
            {
                step(d);
                GameSettings.Apply(applyDisplay);
                GameSettings.Save();
            }, fill);
            items.Add(st);
            allSteppers.Add(st);
            return st;
        }

        UIStepper Num(RectTransform parent, List<Selectable> items, string label, Func<float> get, Action<float> set, float min, float max, float step, Func<float, string> fmt)
            => Row(parent, items, label, () => fmt(get()), d => set(Mathf.Clamp(Mathf.Round((get() + d * step) / step) * step, min, max)), () => Mathf.InverseLerp(min, max, get()));

        UIStepper Toggle(RectTransform parent, List<Selectable> items, string label, Func<bool> get, Action<bool> set)
            => Row(parent, items, label, () => get() ? "ON" : "OFF", d => set(!get()));

        UIStepper Choice(RectTransform parent, List<Selectable> items, string label, string[] options, Func<int> get, Action<int> set, bool display = false)
            => Row(parent, items, label, () => options[Mathf.Clamp(get(), 0, options.Length - 1)], d => set((get() + d + options.Length) % options.Length), null, display);

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        void BuildScreenRows(RectTransform p, List<Selectable> items)
        {
            var res = GameSettings.Resolutions();
            Func<int> resIndex = () =>
            {
                var s = GameSettings.Current;
                var cur = new Vector2Int(s.resolutionWidth > 0 ? s.resolutionWidth : UnityEngine.Screen.width, s.resolutionHeight > 0 ? s.resolutionHeight : UnityEngine.Screen.height);
                int i = res.IndexOf(cur);
                return i < 0 ? 0 : i;
            };
            Row(p, items, "RESOLUTION", () => { var r = res[resIndex()]; return r.x + " x " + r.y; },
                d => { var r = res[(resIndex() + d + res.Count) % res.Count]; GameSettings.Current.resolutionWidth = r.x; GameSettings.Current.resolutionHeight = r.y; }, null, true);
            Choice(p, items, "WINDOW MODE", GameSettings.WindowModes, () => GameSettings.Current.windowMode, v => GameSettings.Current.windowMode = v, true);
            Toggle(p, items, "V-SYNC", () => GameSettings.Current.vSync, v => GameSettings.Current.vSync = v);
            var fps = new string[GameSettings.FpsOptions.Length];
            for (int i = 0; i < fps.Length; i++) fps[i] = GameSettings.FpsOptions[i] == 0 ? "UNLIMITED" : GameSettings.FpsOptions[i].ToString();
            Choice(p, items, "FPS LIMIT", fps, () => Mathf.Max(0, Array.IndexOf(GameSettings.FpsOptions, GameSettings.Current.fpsLimit)), v => GameSettings.Current.fpsLimit = GameSettings.FpsOptions[v]);
            Num(p, items, "FIELD OF VIEW", () => GameSettings.Current.fov, v => GameSettings.Current.fov = v, 80f, 130f, 5f, v => Mathf.RoundToInt(v) + "°");
            Num(p, items, "RENDER SCALE (PIXELS)", () => GameSettings.Current.renderScale, v => GameSettings.Current.renderScale = v, 0.25f, 1f, 0.05f, Pct);
            Toggle(p, items, "SHARP PIXELS", () => GameSettings.Current.pixelated, v => GameSettings.Current.pixelated = v);
        }

        void BuildLightingRows(RectTransform p, List<Selectable> items)
        {
            Num(p, items, "BRIGHTNESS", () => GameSettings.Current.brightness, v => GameSettings.Current.brightness = v, -1f, 1f, 0.1f, v => (v >= 0f ? "+" : "") + v.ToString("0.0"));
            Num(p, items, "BLOOM", () => GameSettings.Current.bloom, v => GameSettings.Current.bloom = v, 0f, 2f, 0.1f, Pct);
            Choice(p, items, "SHADOWS", GameSettings.ShadowModes, () => GameSettings.Current.shadows, v => GameSettings.Current.shadows = v);
            Toggle(p, items, "FOG", () => GameSettings.Current.fog, v => GameSettings.Current.fog = v);
            Toggle(p, items, "VIGNETTE", () => GameSettings.Current.vignette, v => GameSettings.Current.vignette = v);
        }

        void BuildControlRows(RectTransform p, List<Selectable> items)
        {
            Num(p, items, "MOUSE SENSITIVITY", () => GameSettings.Current.mouseSensitivity, v => GameSettings.Current.mouseSensitivity = v, 0.02f, 0.5f, 0.01f, v => (v * 10f).ToString("0.0"));
            Num(p, items, "GAMEPAD LOOK SPEED", () => GameSettings.Current.gamepadSensitivity, v => GameSettings.Current.gamepadSensitivity = v, 60f, 480f, 20f, v => Mathf.RoundToInt(v).ToString());
            Toggle(p, items, "INVERT Y", () => GameSettings.Current.invertY, v => GameSettings.Current.invertY = v);
            UIKit.Paragraph(UIKit.Rect("Binds", p, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-30f, 200f)),
                "WASD MOVE   ·   SPACE JUMP / WALL JUMP   ·   SHIFT DASH   ·   CTRL SLIDE / SLAM\n" +
                "MOUSE1 ATTACK   ·   MOUSE2 HOLD = SWORD THRUST   ·   F PARRY   ·   1-4 / WHEEL WEAPONS\n" +
                "GAMEPAD: STICKS MOVE / LOOK · A JUMP · LB DASH · B SLIDE · RT ATTACK · LT ALT · RB PARRY · Y WEAPON",
                19, TextAnchor.LowerLeft, UIKit.Ash);
        }

        void BuildAudioRows(RectTransform p, List<Selectable> items)
        {
            Num(p, items, "MASTER VOLUME", () => GameSettings.Current.masterVolume, v => GameSettings.Current.masterVolume = v, 0f, 1f, 0.05f, Pct);
            Num(p, items, "MUSIC", () => GameSettings.Current.musicVolume, v => GameSettings.Current.musicVolume = v, 0f, 1f, 0.05f, Pct);
            Num(p, items, "EFFECTS", () => GameSettings.Current.sfxVolume, v =>
            {
                GameSettings.Current.sfxVolume = v;
                Sfx.Play2D("ui/ui_hitmarker", pitchJitter: 0f, minInterval: 0.08f);   // amostra do volume novo
            }, 0f, 1f, 0.05f, Pct);
        }

        void BuildGameRows(RectTransform p, List<Selectable> items)
        {
            Choice(p, items, "DIFFICULTY", Difficulty.Names, () => GameSettings.Current.difficulty, v => { GameSettings.Current.difficulty = v; Refresh(); });
            Num(p, items, "SCREEN SHAKE", () => GameSettings.Current.screenShake, v => GameSettings.Current.screenShake = v, 0f, 1.5f, 0.1f, Pct);
            Num(p, items, "GORE", () => GameSettings.Current.gore, v => GameSettings.Current.gore = v, 0f, 2f, 0.25f, Pct);
            Toggle(p, items, "SUBTITLES", () => GameSettings.Current.subtitles, v => GameSettings.Current.subtitles = v);
        }

        // ---------------------------------------------------------------------
        // Pausa
        // ---------------------------------------------------------------------

        void BuildPause()
        {
            pauseScreen = NewScreen("PauseScreen");
            var t = pauseScreen.transform;
            BannerTitle(t, "PAUSED", 100f, 104, 130f);
            Tagline(t, "ADAPT  OR  DIE", 236f, 26);
            Divider(t, 296f);
            float y = 400f, step = 78f;
            var resume = BannerItem(t, "RESUME", y, () => director.SetPaused(false));
            var settings = BannerItem(t, "SETTINGS", y += step, () => { Open(settingsScreen); SelectTab(currentTab, true); });
            var restart = BannerItem(t, "RESTART", y += step, () => director.Restart());
            var menu = BannerItem(t, "TITLE SCREEN", y += step, () => director.ReturnToMenu());
            UIKit.ChainVertical(resume, settings, restart, menu);
            firstItem[pauseScreen] = resume;
            Footer(t, "ESC  RESUME    ·    R  RESTART");
        }
    }
}
