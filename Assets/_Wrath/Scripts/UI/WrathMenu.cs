using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Wrath.Core;

namespace Wrath.UI
{
    /// <summary>
    /// Menus do jogo, gerados por código (uGUI) com o UIKit, na linguagem dos menus dos jogos de ação estilosos:
    /// - à esquerda, uma área de tinta preta com a borda roída e respingada (textura procedural); à direita o mundo
    ///   aparece em vermelho e preto (MenuGrade: o Volume do menu tira a cor e tinge de vermelho);
    /// - cabeçalho vermelho carimbado (OPTIONS, PAUSED) ou o logo; itens condensados em caixa alta, cinza parados e
    ///   brancos com o quadradinho branco quando escolhidos; a descrição do item embaixo à esquerda; os comandos
    ///   (teclado ou gamepad, conforme o último usado) embaixo à direita.
    /// Telas:
    /// - Título: por cima do lobby (MenuCamera), logo (Resources/UI/WrathLogo.png), PLAY / OPTIONS / QUIT.
    ///   Esc abre as opções (o diretor chama OpenSettings).
    /// - Opções: categorias na tinta (SCREEN, LIGHTING, CONTROLS, AUDIO, GAME, RESET DEFAULTS, BACK) e, à direita,
    ///   a faixa vermelha da categoria (Q/E ou LB/RB trocam) sobre a lista de opções.
    /// - Pausa: PAUSED, RESUME / OPTIONS / RESTART / TITLE SCREEN, com o jogo congelado em vermelho à direita.
    /// O diretor da cena (IGameFlow: GameDirector, Act3Director, Act4Director, EpilogueDirector) abre/fecha os menus
    /// e trata o Esc (Back()). O PLAY chama a ação passada em OpenTitle.
    /// </summary>
    public class WrathMenu : MonoBehaviour
    {
        public static WrathMenu Instance { get; private set; }

        public bool IsOpen => canvas != null && canvas.enabled;
        /// <summary>Algum menu está cobrindo o jogo (as HUDs se escondem por baixo dele).</summary>
        public static bool Covering => Instance != null && Instance.IsOpen;
        public bool InSubScreen => current != null && current != mainScreen && current != pauseScreen;
        /// <summary>A tela de título está aberta (e não as opções por cima dela).</summary>
        public bool OnTitle => IsOpen && current == mainScreen;
        /// <summary>Segundos desde que a tela atual abriu (evita que o clique que fechou um menu já comece o jogo).</summary>
        public float ScreenAge => Time.unscaledTime - screenShownAt;

        const float X = 104f;          // margem esquerda do conteúdo (onde fica o quadradinho dos itens)
        const float InkW = 1120f;      // largura da textura de tinta (a borda fica perto de 0.66 disso)
        const float PanelX = 840f;     // começo do painel das opções
        const float PanelRight = 86f;
        const float PanelTop = 118f;

        IGameFlow director;
        Canvas canvas;
        RectTransform root, inkRt;
        CanvasGroup inkGroup;
        Image shade;
        GameObject mainScreen, settingsScreen, pauseScreen;
        Action playAction;
        float openedAt, screenShownAt;
        GameObject current;
        readonly Stack<GameObject> history = new Stack<GameObject>();
        readonly Dictionary<GameObject, Selectable> firstItem = new Dictionary<GameObject, Selectable>();
        readonly Dictionary<GameObject, PromptBar.Entry[]> screenPrompts = new Dictionary<GameObject, PromptBar.Entry[]>();

        struct Entrance { public RectTransform rt; public CanvasGroup cg; public Vector2 pos; public float delay; public GameObject screen; }
        readonly List<Entrance> entrances = new List<Entrance>();

        // descrição (embaixo à esquerda) e comandos (embaixo à direita)
        Text description;
        RectTransform descRt;
        float descT = 1f;
        PromptBar prompts;
        RectTransform logoRt;
        CanvasGroup logoGroup;

        // opções
        readonly List<GameObject> tabPanels = new List<GameObject>();
        readonly List<Button> tabButtons = new List<Button>();
        readonly List<List<Selectable>> tabItems = new List<List<Selectable>>();
        readonly List<UIStepper> allSteppers = new List<UIStepper>();
        readonly Dictionary<UIStepper, Func<string>> rowDesc = new Dictionary<UIStepper, Func<string>>();
        readonly string[] tabNames = { "SCREEN", "LIGHTING", "CONTROLS", "AUDIO", "GAME" };
        Button settingsBack, settingsReset;
        Text tabLabel;
        RectTransform tabStrip;
        GameObject[] tabKeysPad = new GameObject[2], tabKeysKb = new GameObject[2];
        float tabSwitchT = 1f;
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
            MenuGrade.Set(false, 0.01f);
        }

        // =====================================================================
        // API usada pelo diretor da cena
        // =====================================================================

        /// <summary>Tela de título. onPlay = o que o PLAY faz (o GameDirector voa a câmera e começa a partida).</summary>
        public void OpenTitle(Action onPlay = null)
        {
            playAction = onPlay;
            Opened();
            canvas.enabled = true;
            shade.enabled = false;
            history.Clear();
            UIKit.UseMenuCursor(true);
            MenuGrade.Set(true, 0.6f);
            Show(mainScreen, false);
        }

        /// <summary>Abre as opções por cima da tela atual (Esc/Voltar retorna).</summary>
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
            shade.enabled = true;
            history.Clear();
            UIKit.UseMenuCursor(true);
            MenuGrade.Set(true, 0.3f);
            Show(pauseScreen, false);
        }

        void Opened()
        {
            if (!canvas.enabled) openedAt = Time.unscaledTime;
        }

        public void Close()
        {
            if (current == settingsScreen) GameSettings.Save();
            bool fromTitle = current == mainScreen;
            history.Clear();
            if (current != null) current.SetActive(false);
            current = null;
            canvas.enabled = false;
            UIKit.UseMenuCursor(false);
            MenuGrade.Set(false, fromTitle ? 1.1f : 0.25f);   // do título a cor volta durante o voo da câmera
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Volta um nível (Esc). Devolve false se já está na tela raiz (título ou pausa).</summary>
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

            int i = 0;
            foreach (var fx in current.GetComponentsInChildren<MenuItemFx>(true)) fx.PlayEntrance(0.1f + i++ * 0.045f);
            if (screenPrompts.TryGetValue(screen, out var p)) prompts.Set(p);
            SetDescription(null, true);

            if (firstItem.TryGetValue(screen, out var first) && first != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
            UpdateEntrances();
        }

        void Refresh()
        {
            foreach (var st in allSteppers) st.Refresh();
        }

        void SetDescription(string text, bool instant = false)
        {
            text = text ?? "";
            if (description.text == text) return;
            description.text = text;
            descT = instant ? 1f : 0f;
        }

        void Update()
        {
            if (!IsOpen) return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (current == settingsScreen)
            {
                var g = Gamepad.current;
                var kb = Keyboard.current;
                bool prev = (g != null && g.leftShoulder.wasPressedThisFrame) || (kb != null && kb.qKey.wasPressedThisFrame);
                bool next = (g != null && g.rightShoulder.wasPressedThisFrame) || (kb != null && kb.eKey.wasPressedThisFrame);
                if (prev) SelectTab((currentTab + tabPanels.Count - 1) % tabPanels.Count, false, true);
                if (next) SelectTab((currentTab + 1) % tabPanels.Count, false, true);
                bool pad = InputGlyphs.Gamepad;
                for (int i = 0; i < 2; i++)
                {
                    if (tabKeysPad[i].activeSelf != pad) tabKeysPad[i].SetActive(pad);
                    if (tabKeysKb[i].activeSelf == pad) tabKeysKb[i].SetActive(!pad);
                }
                tabSwitchT = Mathf.MoveTowards(tabSwitchT, 1f, dt / 0.22f);
                float te = 1f - (1f - tabSwitchT) * (1f - tabSwitchT);
                tabLabel.rectTransform.anchoredPosition = new Vector2((1f - te) * 18f, 0f);
                var lc = tabLabel.color;
                lc.a = te;
                tabLabel.color = lc;
            }
            // fade da tela atual
            if (current != null)
            {
                var cg = current.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = Mathf.Clamp01((now - screenShownAt) / 0.18f);
            }
            // a tinta entra da esquerda quando o menu abre
            float k = Mathf.Clamp01((now - openedAt) / 0.32f);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            inkRt.anchoredPosition = new Vector2(-(1f - e) * 160f, 0f);
            inkGroup.alpha = e;
            if (shade.enabled) shade.color = new Color(0f, 0f, 0f, 0.3f * e);

            // logo: assenta de leve e aparece
            if (logoRt != null && current == mainScreen)
            {
                float lk = Mathf.Clamp01((now - screenShownAt - 0.05f) / 0.45f);
                float le = 1f - (1f - lk) * (1f - lk) * (1f - lk);
                logoRt.localScale = Vector3.one * Mathf.Lerp(1.05f, 1f, le);
                logoGroup.alpha = le;
            }

            // descrição: entra deslizando um pouco
            descT = Mathf.MoveTowards(descT, 1f, dt / 0.2f);
            float de = 1f - (1f - descT) * (1f - descT);
            descRt.anchoredPosition = new Vector2(X + (1f - de) * -10f, 88f);
            var dc = description.color;
            dc.a = de;
            description.color = dc;

            UpdateEntrances();
        }

        void UpdateEntrances()
        {
            float now = Time.unscaledTime;
            foreach (var en in entrances)
            {
                if (en.screen != current) continue;
                float k = Mathf.Clamp01((now - screenShownAt - en.delay) / 0.3f);
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                en.rt.anchoredPosition = en.pos + new Vector2(-24f * (1f - e), 0f);
                en.cg.alpha = e;
            }
        }

        /// <summary>Faz um elemento entrar deslizando da esquerda quando a tela abre.</summary>
        void Enter(GameObject screen, RectTransform rt, float delay)
        {
            var cg = rt.gameObject.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            entrances.Add(new Entrance { rt = rt, cg = cg, pos = rt.anchoredPosition, delay = delay, screen = screen });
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

            // o jogo pausado fica um pouco mais escuro (além do vermelho do MenuGrade)
            shade = UIKit.Image(root, "Shade", new Color(0f, 0f, 0f, 0.3f));

            // a tinta da esquerda: preta, borda direita roída e respingada
            inkRt = UIKit.Rect("Ink", root, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(InkW, 0f));
            inkGroup = inkRt.gameObject.AddComponent<CanvasGroup>();
            inkGroup.blocksRaycasts = false;
            UIKit.Raw(inkRt, "Texture", UIKit.InkTexture((int)InkW, 1080, UIKit.InkShape.Panel, 7, 0.66f), UIKit.Ink);   // opaca: preta até sobre o branco do Ato 4

            // descrição do item escolhido (embaixo à esquerda) e comandos (embaixo à direita), comuns às telas
            descRt = UIKit.Rect("Description", root, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(X, 88f), new Vector2(600f, 60f));
            description = UIKit.Paragraph(descRt, "", 22, TextAnchor.LowerLeft, new Color(0.78f, 0.76f, 0.74f));
            var promptRt = UIKit.BottomRight(root, "Prompts", 72f, 52f, 1100f, 40f);
            prompts = PromptBar.Create(promptRt, false, 22);

            BuildMain();
            BuildSettings();
            BuildPause();
            foreach (var s in new[] { mainScreen, settingsScreen, pauseScreen }) s.SetActive(false);
            // a descrição e os comandos ficam por cima das telas
            descRt.SetAsLastSibling();
            promptRt.SetAsLastSibling();
        }

        GameObject NewScreen(string name)
        {
            var go = UIKit.Stretch(name, root).gameObject;
            go.AddComponent<CanvasGroup>();
            return go;
        }

        /// <summary>Item de menu (y = topo, em px da referência 1920x1080).</summary>
        Button Item(GameObject screen, string text, float y, UnityAction onClick, string desc, int size = 46)
        {
            float h = Mathf.Round(size * 1.3f);
            var b = UIKit.MenuItem(UIKit.TopLeft(screen.transform, text, X, y, 560f, h), text, size, onClick, desc);
            UIKit.FxOf(b).Focused += () => SetDescription(desc);
            return b;
        }

        Text Header(GameObject screen, string text, float y = 92f, int size = 112)
        {
            var rt = UIKit.TopLeft(screen.transform, "Header", X - 8f, y, 900f, size * 1.12f);
            var t = UIKit.Header(rt, text, size);
            Enter(screen, rt, 0f);
            return t;
        }

        /// <summary>Altura / largura do logo oficial recortado (1600 × 322).</summary>
        const float LogoAspect = 322f / 1600f;

        void BuildMain()
        {
            mainScreen = NewScreen("MainScreen");
            var t = mainScreen.transform;

            // logo oficial do jogo; sem o arquivo, o nome em cabeçalho
            var tex = Resources.Load<Texture2D>("UI/WrathLogo");
            if (tex != null)
            {
                const float w = 560f;
                float h = w * LogoAspect;
                logoRt = UIKit.Rect("Logo", t, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(X - 10f + w * 0.5f, -150f - h * 0.5f), new Vector2(w, h));
                logoGroup = logoRt.gameObject.AddComponent<CanvasGroup>();
                var img = UIKit.Raw(logoRt, "Image", tex, Color.white);
                img.raycastTarget = false;
            }
            else Header(mainScreen, "WRATH", 140f, 150);

            var tag = UIKit.TopLeft(t, "Tagline", X, 278f, 560f, 30f);
            UIKit.Caption(tag, "ADAPT OR DIE", 20, TextAnchor.MiddleLeft, UIKit.Grey);
            Enter(mainScreen, tag, 0.12f);

            var play = Item(mainScreen, "PLAY", 452f, () => { if (playAction != null) playAction(); }, "Begin the descent. The first circle is waiting.");
            var options = Item(mainScreen, "OPTIONS", 520f, OpenSettings, "Screen, lighting, controls, audio and game settings.");
            var quit = Item(mainScreen, "QUIT", 588f, () => director.Quit(), "Leave WRATH and return to the desktop.");
            UIKit.ChainVertical(play, options, quit);
            firstItem[mainScreen] = play;

            var foot = UIKit.BottomLeft(t, "Footer", X, 40f, 600f, 24f);
            UIKit.Caption(foot, "CIRCLE I  ·  LIMBO  ·  DEMO", 14, TextAnchor.MiddleLeft, UIKit.Dim);

            screenPrompts[mainScreen] = new[]
            {
                new PromptBar.Entry("ENTER", "A", "SELECT"),
                new PromptBar.Entry("ESC", "B", "OPTIONS"),
            };
        }

        // ---------------------------------------------------------------------
        // Opções
        // ---------------------------------------------------------------------

        void BuildSettings()
        {
            settingsScreen = NewScreen("SettingsScreen");
            var t = settingsScreen.transform;
            Header(settingsScreen, "OPTIONS");

            string[] descs =
            {
                "Resolution, window mode, frame rate, field of view and pixel size.",
                "Brightness, bloom, shadows, fog and vignette.",
                "Mouse and gamepad sensitivity, inverted look and the default bindings.",
                "Master, music and effects volume.",
                "Difficulty, screen shake, gore and subtitles.",
            };
            for (int i = 0; i < tabNames.Length; i++)
            {
                int idx = i;
                var tab = Item(settingsScreen, tabNames[i], 288f + i * 60f, () =>
                {
                    SelectTab(idx, false);
                    var items = tabItems[idx];
                    if (items.Count > 0 && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(items[0].gameObject);
                }, descs[i], 40);
                UIKit.FxOf(tab).Focused += () => { if (currentTab != idx) SelectTab(idx, false); };   // passar por uma categoria já a mostra
                tabButtons.Add(tab);
            }
            settingsReset = Item(settingsScreen, "RESET DEFAULTS", 640f, () => { GameSettings.ResetToDefaults(); Refresh(); }, "Restore every option to its default value.", 32);
            settingsBack = Item(settingsScreen, "BACK", 690f, () => Back(), "Save the changes and go back.", 32);

            // painel das opções à direita (estica com a largura da tela)
            var panel = UIKit.Rect("Panel", t, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(PanelX, -PanelTop), new Vector2(-(PanelX + PanelRight), 640f));
            var back = UIKit.Rect("InkBox", panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            back.offsetMin = new Vector2(-26f, -26f);
            back.offsetMax = new Vector2(26f, 26f);
            UIKit.Raw(back, "Ink", UIKit.InkTexture(1100, 700, UIKit.InkShape.Box, 31), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.98f));
            Enter(settingsScreen, panel, 0.06f);

            // faixa vermelha da categoria: some nas pontas; Q/E (LB/RB) nas pontas, o nome no meio
            tabStrip = UIKit.Rect("TabStrip", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-20f, 54f));
            UIKit.Image(tabStrip, "Bar", new Color(UIKit.Red.r, UIKit.Red.g, UIKit.Red.b, 0.95f), null, UIKit.FadeBarH);
            UIKit.Image(tabStrip, "Line", new Color(1f, 0.55f, 0.5f, 0.55f), UIKit.Rect("Line", tabStrip, new Vector2(0.2f, 1f), new Vector2(0.8f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1f)));
            var labelBox = UIKit.Stretch("LabelBox", tabStrip);
            tabLabel = UIKit.Label(UIKit.Stretch("Label", labelBox), tabNames[0], 38, TextAnchor.MiddleCenter, Color.white, Face.Display, 3f, true);
            for (int s = 0; s < 2; s++)
            {
                int dir = s == 0 ? -1 : 1;
                var end = UIKit.Rect(s == 0 ? "Prev" : "Next", tabStrip, new Vector2(s, 0.5f), new Vector2(s, 0.5f), new Vector2(s, 0.5f), new Vector2(s == 0 ? 14f : -14f, 0f), new Vector2(96f, 46f));
                var hit = end.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                var btn = end.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => SelectTab((currentTab + tabPanels.Count + dir) % tabPanels.Count, false, true));
                var kb = UIKit.Rect("Keyboard", end, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var kcap = UIKit.KeyGlyph(kb, s == 0 ? "Q" : "E", 0f, 0f, 30f);
                kcap.anchoredPosition = new Vector2(s == 0 ? 8f : 96f - 8f - kcap.sizeDelta.x, 0f);
                var arrow = UIKit.Image(kb, "Arrow", Color.white, UIKit.Rect("Arrow", kb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s == 0 ? 20f : -20f, 0f), new Vector2(12f, 16f)), UIKit.Triangle);
                if (s == 0) arrow.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                var pd = UIKit.Rect("Gamepad", end, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var pcap = UIKit.KeyGlyph(pd, s == 0 ? "LB" : "RB", 0f, 0f, 30f);
                pcap.anchoredPosition = new Vector2(s == 0 ? 8f : 96f - 8f - pcap.sizeDelta.x, 0f);
                var arrow2 = UIKit.Image(pd, "Arrow", Color.white, UIKit.Rect("Arrow", pd, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s == 0 ? 26f : -26f, 0f), new Vector2(12f, 16f)), UIKit.Triangle);
                if (s == 0) arrow2.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                tabKeysKb[s] = kb.gameObject;
                tabKeysPad[s] = pd.gameObject;
                pd.gameObject.SetActive(false);
            }

            var list = UIKit.Rect("List", panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            list.offsetMin = new Vector2(10f, 20f);
            list.offsetMax = new Vector2(-10f, -82f);
            tabItems.Add(BuildTab(list, "Screen", BuildScreenRows));
            tabItems.Add(BuildTab(list, "Lighting", BuildLightingRows));
            tabItems.Add(BuildTab(list, "Controls", BuildControlRows));
            tabItems.Add(BuildTab(list, "Audio", BuildAudioRows));
            tabItems.Add(BuildTab(list, "Game", BuildGameRows));
            SelectTab(0, false);

            screenPrompts[settingsScreen] = new[]
            {
                new PromptBar.Entry("UPDOWN", "UPDOWN", "SELECT"),
                new PromptBar.Entry("LEFTRIGHT", "LEFTRIGHT", "CHANGE"),
                new PromptBar.Entry("Q|E", "LB|RB", "CATEGORY"),
                new PromptBar.Entry("ESC", "B", "BACK"),
            };
        }

        List<Selectable> BuildTab(RectTransform list, string name, Action<RectTransform, List<Selectable>> rows)
        {
            var content = UIKit.Stretch(name, list);
            var items = new List<Selectable>();
            rows(content, items);
            float y = 0f;
            foreach (var it in items)
            {
                ((RectTransform)it.transform).anchoredPosition = new Vector2(0f, -y);
                y += 62f;
            }
            tabPanels.Add(content.gameObject);
            return items;
        }

        /// <summary>
        /// Mostra uma categoria. Navegação: na tinta, cima/baixo passa pelas categorias, RESET e BACK (com volta) e direita
        /// entra nas opções; nas opções, cima/baixo anda entre elas (esquerda/direita mudam o valor) e passar do topo volta
        /// à categoria. fromKeys = troca por Q/E/LB/RB (o foco vai junto para a categoria nova).
        /// </summary>
        void SelectTab(int index, bool focusFirst, bool fromKeys = false)
        {
            if (index != currentTab || tabLabel.text != tabNames[index]) tabSwitchT = 0f;
            currentTab = index;
            tabLabel.text = tabNames[index];
            for (int i = 0; i < tabPanels.Count; i++)
            {
                tabPanels[i].SetActive(i == index);
                var fx = UIKit.FxOf(tabButtons[i]);
                if (fx != null) fx.Fixed = i == index;
            }
            var items = tabItems.Count > index ? tabItems[index] : new List<Selectable>();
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
            if (EventSystem.current != null)
            {
                if (focusFirst) EventSystem.current.SetSelectedGameObject(tabButtons[index].gameObject);
                else if (fromKeys)
                {
                    // trocou de categoria pelas teclas: se o foco estava nas opções, vai para a primeira da categoria nova
                    var sel = EventSystem.current.currentSelectedGameObject;
                    bool inRows = sel != null && sel.GetComponent<UIStepper>() != null;
                    EventSystem.current.SetSelectedGameObject(inRows && first != null ? first.gameObject : tabButtons[index].gameObject);
                }
            }
        }

        UIStepper Row(RectTransform parent, List<Selectable> items, string label, Func<string> display, Action<int> step, Func<float> fill = null,
            bool applyDisplay = false, Func<bool> toggle = null, Func<string> desc = null)
        {
            UIStepper st = null;
            st = UIKit.Stepper(parent, label, label, display, d =>
            {
                step(d);
                GameSettings.Apply(applyDisplay);
                GameSettings.Save();
                if (desc != null) SetDescription(desc());
            }, fill, toggle);
            if (desc != null)
            {
                rowDesc[st] = desc;
                st.Focused += () => SetDescription(desc());
            }
            items.Add(st);
            allSteppers.Add(st);
            return st;
        }

        UIStepper Num(RectTransform parent, List<Selectable> items, string label, Func<float> get, Action<float> set, float min, float max, float step, Func<float, string> fmt, string desc)
            => Row(parent, items, label, () => fmt(get()), d => set(Mathf.Clamp(Mathf.Round((get() + d * step) / step) * step, min, max)), () => Mathf.InverseLerp(min, max, get()), false, null, () => desc);

        UIStepper Toggle(RectTransform parent, List<Selectable> items, string label, Func<bool> get, Action<bool> set, string desc)
            => Row(parent, items, label, () => get() ? "ON" : "OFF", d => set(!get()), null, false, get, () => desc);

        UIStepper Choice(RectTransform parent, List<Selectable> items, string label, string[] options, Func<int> get, Action<int> set, string desc, bool display = false)
            => Row(parent, items, label, () => options[Mathf.Clamp(get(), 0, options.Length - 1)], d => set((get() + d + options.Length) % options.Length), null, display, null, () => desc);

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
            Row(p, items, "RESOLUTION", () => { var r = res[resIndex()]; return r.x + " × " + r.y; },
                d => { var r = res[(resIndex() + d + res.Count) % res.Count]; GameSettings.Current.resolutionWidth = r.x; GameSettings.Current.resolutionHeight = r.y; },
                null, true, null, () => "The size of the game window, in pixels.");
            Choice(p, items, "WINDOW MODE", GameSettings.WindowModes, () => GameSettings.Current.windowMode, v => GameSettings.Current.windowMode = v,
                "Fullscreen, borderless window or a regular window.", true);
            Toggle(p, items, "V-SYNC", () => GameSettings.Current.vSync, v => GameSettings.Current.vSync = v, "Match the frame rate to the display to stop tearing.");
            var fps = new string[GameSettings.FpsOptions.Length];
            for (int i = 0; i < fps.Length; i++) fps[i] = GameSettings.FpsOptions[i] == 0 ? "UNLIMITED" : GameSettings.FpsOptions[i].ToString();
            Choice(p, items, "FPS LIMIT", fps, () => Mathf.Max(0, Array.IndexOf(GameSettings.FpsOptions, GameSettings.Current.fpsLimit)), v => GameSettings.Current.fpsLimit = GameSettings.FpsOptions[v],
                "Cap the frame rate.");
            Num(p, items, "FIELD OF VIEW", () => GameSettings.Current.fov, v => GameSettings.Current.fov = v, 80f, 130f, 5f, v => Mathf.RoundToInt(v) + "°",
                "How wide the camera sees.");
            Num(p, items, "RENDER SCALE", () => GameSettings.Current.renderScale, v => GameSettings.Current.renderScale = v, 0.25f, 1f, 0.05f, Pct,
                "Lower values draw the world with bigger, chunkier pixels.");
            Toggle(p, items, "SHARP PIXELS", () => GameSettings.Current.pixelated, v => GameSettings.Current.pixelated = v, "Keep the pixels crisp instead of smoothing them.");
        }

        void BuildLightingRows(RectTransform p, List<Selectable> items)
        {
            Num(p, items, "BRIGHTNESS", () => GameSettings.Current.brightness, v => GameSettings.Current.brightness = v, -1f, 1f, 0.1f, v => (v >= 0f ? "+" : "") + v.ToString("0.0"),
                "Overall brightness of the image.");
            Num(p, items, "BLOOM", () => GameSettings.Current.bloom, v => GameSettings.Current.bloom = v, 0f, 2f, 0.1f, Pct, "The glow around bright lights and fire.");
            Choice(p, items, "SHADOWS", GameSettings.ShadowModes, () => GameSettings.Current.shadows, v => GameSettings.Current.shadows = v, "Shadow quality.");
            Toggle(p, items, "FOG", () => GameSettings.Current.fog, v => GameSettings.Current.fog = v, "Distance fog and haze.");
            Toggle(p, items, "VIGNETTE", () => GameSettings.Current.vignette, v => GameSettings.Current.vignette = v, "Darkened corners of the screen.");
        }

        void BuildControlRows(RectTransform p, List<Selectable> items)
        {
            Num(p, items, "MOUSE SENSITIVITY", () => GameSettings.Current.mouseSensitivity, v => GameSettings.Current.mouseSensitivity = v, 0.02f, 0.5f, 0.01f, v => (v * 10f).ToString("0.0"),
                "How fast the camera turns with the mouse.");
            Num(p, items, "GAMEPAD LOOK SPEED", () => GameSettings.Current.gamepadSensitivity, v => GameSettings.Current.gamepadSensitivity = v, 60f, 480f, 20f, v => Mathf.RoundToInt(v).ToString(),
                "How fast the camera turns with the right stick.");
            Toggle(p, items, "INVERT Y", () => GameSettings.Current.invertY, v => GameSettings.Current.invertY = v, "Invert vertical look.");

            // atalhos padrão: duas colunas de "tecla  ação" com as tampinhas de tecla
            var binds = UIKit.Rect("Binds", p, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(-40f, 250f));
            UIKit.Caption(UIKit.TopLeft(binds, "Title", 22f, 0f, 400f, 26f), "DEFAULT BINDINGS", 16, TextAnchor.MiddleLeft, UIKit.Grey);
            string[,] kb =
            {
                { "WASD", "MOVE" }, { "SPACE", "JUMP  ·  WALL JUMP" }, { "SHIFT", "DASH" }, { "CTRL", "SLIDE  ·  SLAM" },
                { "M1", "ATTACK" }, { "M2", "HOLD TO THRUST" }, { "F", "PARRY" }, { "1-4", "WEAPONS" },
            };
            for (int i = 0; i < kb.GetLength(0); i++)
            {
                int col = i / 4, rowI = i % 4;
                float x = 22f + col * 420f, y = 36f + rowI * 42f;
                var cell = UIKit.TopLeft(binds, "Bind" + i, x, y, 400f, 34f);
                var cap = UIKit.KeyGlyph(cell, kb[i, 0], 0f, 0f, 30f);
                cap.anchorMin = cap.anchorMax = new Vector2(0f, 0.5f);
                UIKit.Label(UIKit.Rect("Action", cell, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(cap.sizeDelta.x + 14f, 0f), new Vector2(-(cap.sizeDelta.x + 14f), 0f)),
                    kb[i, 1], 22, TextAnchor.MiddleLeft, new Color(0.82f, 0.8f, 0.78f), Face.Condensed, 0.6f, false);
            }
            UIKit.Paragraph(UIKit.Rect("Pad", binds, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(22f, -6f), new Vector2(-44f, 30f)),
                "Gamepad: sticks move and look · A jump · LB dash · B slide · RT attack · LT alt · RB parry · Y weapon", 18, TextAnchor.LowerLeft, UIKit.Grey);
        }

        void BuildAudioRows(RectTransform p, List<Selectable> items)
        {
            Num(p, items, "MASTER VOLUME", () => GameSettings.Current.masterVolume, v => GameSettings.Current.masterVolume = v, 0f, 1f, 0.05f, Pct, "Overall volume.");
            Num(p, items, "MUSIC", () => GameSettings.Current.musicVolume, v => GameSettings.Current.musicVolume = v, 0f, 1f, 0.05f, Pct, "Music volume.");
            Num(p, items, "EFFECTS", () => GameSettings.Current.sfxVolume, v =>
            {
                GameSettings.Current.sfxVolume = v;
                Sfx.Play2D("ui/ui_hitmarker", pitchJitter: 0f, minInterval: 0.08f);   // amostra do volume novo
            }, 0f, 1f, 0.05f, Pct, "Sound effects volume.");
        }

        void BuildGameRows(RectTransform p, List<Selectable> items)
        {
            Row(p, items, "DIFFICULTY", () => Difficulty.Names[Mathf.Clamp(GameSettings.Current.difficulty, 0, Difficulty.Names.Length - 1)],
                d => { GameSettings.Current.difficulty = (GameSettings.Current.difficulty + d + Difficulty.Names.Length) % Difficulty.Names.Length; Refresh(); },
                null, false, null, () => Difficulty.Descriptions[Difficulty.Level]);
            Num(p, items, "SCREEN SHAKE", () => GameSettings.Current.screenShake, v => GameSettings.Current.screenShake = v, 0f, 1.5f, 0.1f, Pct, "Camera shake from hits, slams and explosions.");
            Num(p, items, "GORE", () => GameSettings.Current.gore, v => GameSettings.Current.gore = v, 0f, 2f, 0.25f, Pct, "How much blood the damned leave behind.");
            Toggle(p, items, "SUBTITLES", () => GameSettings.Current.subtitles, v => GameSettings.Current.subtitles = v, "Show spoken lines on screen.");
        }

        // ---------------------------------------------------------------------
        // Pausa
        // ---------------------------------------------------------------------

        void BuildPause()
        {
            pauseScreen = NewScreen("PauseScreen");
            var t = pauseScreen.transform;
            Header(pauseScreen, "PAUSED");
            var tag = UIKit.TopLeft(t, "Tagline", X, 222f, 560f, 30f);
            UIKit.Caption(tag, "ADAPT OR DIE", 20, TextAnchor.MiddleLeft, UIKit.Grey);
            Enter(pauseScreen, tag, 0.08f);

            float y = 330f, step = 66f;
            var resume = Item(pauseScreen, "RESUME", y, () => director.SetPaused(false), "Back to the fight.");
            var options = Item(pauseScreen, "OPTIONS", y += step, OpenSettings, "Screen, lighting, controls, audio and game settings.");
            var restart = Item(pauseScreen, "RESTART", y += step, () => director.Restart(), "Start this circle again from the beginning.");
            var menu = Item(pauseScreen, "TITLE SCREEN", y += step, () => director.ReturnToMenu(), "Abandon this run and return to the title screen.");
            UIKit.ChainVertical(resume, options, restart, menu);
            firstItem[pauseScreen] = resume;

            screenPrompts[pauseScreen] = new[]
            {
                new PromptBar.Entry("ENTER", "A", "SELECT"),
                new PromptBar.Entry("ESC", "B", "RESUME"),
                new PromptBar.Entry("R", null, "RESTART"),
            };
        }
    }
}
