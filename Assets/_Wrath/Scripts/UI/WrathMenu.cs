using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Style;

namespace Wrath.UI
{
    /// <summary>
    /// Menus do jogo, gerados por código (uGUI) com o UIKit: painéis de vidro com borda brilhante, letras animadas,
    /// telas que entram com fade e botões escalonados.
    /// - Principal (por cima da arena; a MenuCamera gira, segue o mouse e o anjo reage ao botão em foco).
    /// - Dificuldade, Saves (3 slots), Configurações (Tela, Iluminação, Controles, Áudio, Jogo) e Pausa.
    /// O diretor da cena (IGameFlow: GameDirector ou Act3Director) abre/fecha os menus e trata o Esc (Back()).
    /// </summary>
    public class WrathMenu : MonoBehaviour
    {
        public static WrathMenu Instance { get; private set; }

        public bool IsOpen => canvas != null && canvas.enabled;
        public bool InSubScreen => current != null && current != mainScreen && current != pauseScreen;

        IGameFlow director;
        Canvas canvas;
        RectTransform root;
        GameObject mainScreen, difficultyScreen, savesScreen, settingsScreen, pauseScreen, vignette, pauseDim;
        GameObject current;
        float screenShownAt;
        readonly Stack<GameObject> history = new Stack<GameObject>();
        readonly Dictionary<GameObject, Selectable> firstItem = new Dictionary<GameObject, Selectable>();

        // principal
        Text playLabel, difficultyValue, savesValue, slotSummary;
        // dificuldade
        readonly List<Button> difficultyButtons = new List<Button>();
        // saves
        readonly Image[] slotCards = new Image[SaveSystem.SlotCount];
        readonly Text[] slotHeaders = new Text[SaveSystem.SlotCount];
        readonly Text[] slotBodies = new Text[SaveSystem.SlotCount];
        readonly Button[] slotDelete = new Button[SaveSystem.SlotCount];
        readonly float[] deleteArmedUntil = new float[SaveSystem.SlotCount];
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

        public void OpenMain()
        {
            canvas.enabled = true;
            vignette.SetActive(true);
            pauseDim.SetActive(false);
            history.Clear();
            UIKit.UseMenuCursor(true);
            Show(mainScreen, false);
        }

        public void ShowPause(bool show)
        {
            if (!show) { Close(); return; }
            canvas.enabled = true;
            vignette.SetActive(false);
            pauseDim.SetActive(true);
            history.Clear();
            UIKit.UseMenuCursor(true);
            Show(pauseScreen, false);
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

            // entrada: botões escalonados
            int i = 0;
            foreach (var fx in current.GetComponentsInChildren<GlowButtonFx>(true)) fx.PlayEntrance(0.08f + i++ * 0.06f);

            if (screen != mainScreen) MenuCamera.Instance?.React(AngelVisual.Pose.Idle, 0f, 0f);
            if (firstItem.TryGetValue(screen, out var first) && first != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void Refresh()
        {
            var save = SaveSystem.Active;
            int slot = SaveSystem.ActiveSlot;
            if (playLabel != null) playLabel.text = save.IsNew ? "NEW GAME" : "CONTINUE";
            if (difficultyValue != null) difficultyValue.text = Difficulty.Name;
            if (savesValue != null) savesValue.text = "SLOT " + (slot + 1);
            if (slotSummary != null)
                slotSummary.text = save.IsNew
                    ? "SLOT " + (slot + 1) + "  ·  A NEW PILGRIMAGE"
                    : "SLOT " + (slot + 1) + "  ·  RELICS " + save.CirclesCleared + "/9  ·  BEST " + SaveSystem.FormatTime(save.bestTime) + "  ·  " + SaveSystem.FormatPlayTime(save.playTime) + " PLAYED";

            for (int i = 0; i < difficultyButtons.Count; i++)
            {
                var fx = UIKit.FxOf(difficultyButtons[i]);
                if (fx != null) fx.Fixed = i == Difficulty.Level;
                var mark = difficultyButtons[i].transform.Find("Body/Mark");
                if (mark != null) mark.gameObject.SetActive(i == Difficulty.Level);
            }
            for (int i = 0; i < SaveSystem.SlotCount; i++) RefreshSlot(i);
            foreach (var s in allSteppers) s.Refresh();
        }

        void Update()
        {
            if (!IsOpen) return;
            for (int i = 0; i < SaveSystem.SlotCount; i++)
                if (deleteArmedUntil[i] > 0f && Time.unscaledTime > deleteArmedUntil[i])
                {
                    deleteArmedUntil[i] = 0f;
                    UIKit.LabelOf(slotDelete[i]).text = "DELETE";
                }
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
            // cartão do slot ativo pulsa
            for (int i = 0; i < SaveSystem.SlotCount; i++)
                if (slotCards[i] != null)
                {
                    bool active = i == SaveSystem.ActiveSlot;
                    float p = active ? 0.85f + Mathf.Sin(Time.unscaledTime * 3f) * 0.1f : 0.55f;
                    slotCards[i].color = active ? new Color(0.55f, 0.08f, 0.06f, p) : new Color(0.2f, 0.03f, 0.04f, 0.75f);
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
            var dim = UIKit.Image(root, "PauseDim", new Color(0.05f, 0f, 0f, 0.78f));
            pauseDim = dim.gameObject;
            var dimVig = UIKit.Image(dim.transform, "Vignette", Color.white, null, UIKit.VignetteSprite);

            BuildMain();
            BuildDifficulty();
            BuildSaves();
            BuildSettings();
            BuildPause();
            foreach (var s in new[] { mainScreen, difficultyScreen, savesScreen, settingsScreen, pauseScreen }) s.SetActive(false);

            // sem letras entrando uma a uma nem glitch ao abrir: o texto já aparece pronto
            // (continuam só os efeitos de foco nos botões e o cintilar suave do título)
            foreach (var a in GetComponentsInChildren<AnimatedText>(true))
            {
                a.reveal = false;
                a.glitchChance = 0f;
            }
        }

        GameObject NewScreen(string name)
        {
            var go = UIKit.Stretch(name, root).gameObject;
            go.AddComponent<CanvasGroup>();
            return go;
        }

        Button MenuButton(Transform parent, string text, float x, float y, UnityAction onClick, float w = 440f, float h = 76f, int size = 38) =>
            UIKit.GlowButton(UIKit.TopLeft(parent, text, x, y, w, h), text, size, onClick);

        /// <summary>Título de tela (osso, brilho carmesim, letras entram uma a uma) + subtítulo digitando.</summary>
        void Title(Transform parent, string title, string sub)
        {
            var t = UIKit.Text(UIKit.TopLeft(parent, "Title", 120f, 70f, 1400f, 110f), title, 86, TextAnchor.MiddleLeft, UIKit.Bone, true, true);
            var a = t.GetComponent<AnimatedText>();
            a.tracking = 6f;
            a.revealStagger = 0.05f;
            if (string.IsNullOrEmpty(sub)) return;
            var s = UIKit.Text(UIKit.TopLeft(parent, "Sub", 124f, 178f, 1400f, 36f), sub, 22, TextAnchor.MiddleLeft, UIKit.Ash, false, true);
            var sa = s.GetComponent<AnimatedText>();
            sa.revealDelay = 0.35f;
            sa.revealStagger = 0.008f;
            sa.revealRise = 6f;
            var line = UIKit.Image(parent, "Line", new Color(UIKit.Crimson.r, UIKit.Crimson.g, UIKit.Crimson.b, 0.55f), UIKit.TopLeft(parent, "Line", 122f, 220f, 900f, 2f));
        }

        void BuildMain()
        {
            mainScreen = NewScreen("MainScreen");
            var t = mainScreen.transform;

            // título à direita, como na referência: letras de fogo que cintilam e às vezes dão um glitch
            var logo = UIKit.Text(UIKit.TopRight(t, "Logo", 90f, 40f, 1100f, 220f), "WRATH", 210, TextAnchor.MiddleRight, Color.white, true, true);
            var la = logo.GetComponent<AnimatedText>();
            la.gradient = true;
            la.top = new Color(1f, 0.62f, 0.3f);
            la.bottom = new Color(0.62f, 0.02f, 0.03f);
            la.flicker = 0.22f;
            la.glitchChance = 0.12f;
            la.tracking = 10f;
            la.revealStagger = 0.11f;
            la.revealRise = 90f;
            la.revealDuration = 0.55f;
            var tag = UIKit.Text(UIKit.TopRight(t, "Tagline", 96f, 255f, 1100f, 50f), "ADAPT  OR  DIE", 40, TextAnchor.MiddleRight, UIKit.Bone, true, true);
            var ta = tag.GetComponent<AnimatedText>();
            ta.revealDelay = 0.7f;
            ta.revealStagger = 0.045f;
            ta.tracking = 6f;
            ta.waveAmp = 1.2f;
            ta.waveSpeed = 2.5f;

            float x = 150f, y = 360f, step = 98f;
            var play = MenuButton(t, "PLAY", x, y, () => director.StartRun());
            playLabel = UIKit.LabelOf(play);
            // Ato 3 (perseguição): só aparece se a cena existir (WRATH > Criar Ato 3 a coloca na build)
            Button act3 = null;
            if (Act3.Act3Director.Available)
            {
                act3 = MenuButton(t, "ACT III", x, y += step, () => Act3.Act3Director.Launch());
                SideValue(t, x, y).text = "RUN FOR YOUR LIFE";
            }
            var diff = MenuButton(t, "DIFFICULTY", x, y += step, () => Open(difficultyScreen));
            difficultyValue = SideValue(t, x, y);
            var saves = MenuButton(t, "SAVES", x, y += step, () => Open(savesScreen));
            savesValue = SideValue(t, x, y);
            var settings = MenuButton(t, "SETTINGS", x, y += step, () => { Open(settingsScreen); SelectTab(currentTab, true); });
            var quit = MenuButton(t, "EXIT", x, y += step, () => director.Quit());
            if (act3 != null) UIKit.ChainVertical(play, act3, diff, saves, settings, quit);
            else UIKit.ChainVertical(play, diff, saves, settings, quit);
            firstItem[mainScreen] = play;

            // o anjo reage ao botão em foco
            React(play, AngelVisual.Pose.Cast, 0.7f, 1.6f);
            if (act3 != null) React(act3, AngelVisual.Pose.DashAim, 0.5f, 2f);
            React(diff, AngelVisual.Pose.OverheadWindup, 0f, 1.2f);
            React(saves, AngelVisual.Pose.Judgement, 1f, 0f);
            React(settings, AngelVisual.Pose.WingsSpread, 0.3f, 0f);
            React(quit, AngelVisual.Pose.NovaGather, 0f, 0f);

            slotSummary = UIKit.Text(UIKit.TopLeft(t, "Slot", 154f, y + 112f, 1100f, 32f), "", 22, TextAnchor.MiddleLeft, UIKit.Ash, false, true);
            var hint = UIKit.Text(UIKit.Rect("Hint", t, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(150f, 40f), new Vector2(1300f, 30f)),
                "MOUSE / ARROWS / GAMEPAD     ENTER SELECT     ESC BACK     CLICK THE ARENA TO CALL A PILLAR OF LIGHT", 18, TextAnchor.MiddleLeft, UIKit.Faint, false, true);
            hint.GetComponent<AnimatedText>().revealDelay = 1.2f;
            UIKit.Text(UIKit.Rect("Version", t, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(800f, 30f)),
                "CIRCLE I  ·  LIMBO  ·  DEMO", 18, TextAnchor.MiddleRight, UIKit.Faint, false);
        }

        Text SideValue(Transform parent, float x, float y)
        {
            var v = UIKit.Text(UIKit.TopLeft(parent, "Value", x + 470f, y + 4f, 400f, 68f), "", 26, TextAnchor.MiddleLeft, UIKit.Ember, false, true);
            var a = v.GetComponent<AnimatedText>();
            a.revealDelay = 0.5f;
            a.waveAmp = 0.8f;
            a.waveSpeed = 2f;
            return v;
        }

        static void React(Button b, AngelVisual.Pose pose, float halo, float fire)
        {
            var fx = UIKit.FxOf(b);
            if (fx != null) fx.Focused += () => MenuCamera.Instance?.React(pose, halo, fire);
        }

        void BuildDifficulty()
        {
            difficultyScreen = NewScreen("DifficultyScreen");
            var t = difficultyScreen.transform;
            Title(t, "DIFFICULTY", "APPLIES FROM THE NEXT FIGHT. SAVES REMEMBER YOUR HARDEST VICTORY.");
            var items = new List<Selectable>();
            float y = 250f;
            for (int i = 0; i < Difficulty.Names.Length; i++)
            {
                int level = i;
                var b = UIKit.GlowButton(UIKit.TopLeft(t, Difficulty.Names[i], 130f, y, 900f, 118f), "", 1, () =>
                {
                    GameSettings.Current.difficulty = level;
                    GameSettings.Save();
                    Refresh();
                });
                var body = b.transform.Find("Body");
                var name = UIKit.Text(UIKit.TopLeft(body, "Name", 70f, 14f, 600f, 52f), Difficulty.Names[i], 40, TextAnchor.MiddleLeft, UIKit.Bone, true, true);
                name.GetComponent<AnimatedText>().revealDelay = 0.1f + i * 0.06f;
                UIKit.Paragraph(UIKit.TopLeft(body, "Desc", 72f, 66f, 800f, 44f), Difficulty.Descriptions[i], 20, TextAnchor.UpperLeft, UIKit.Ash);
                var mark = UIKit.Image(body, "Mark", UIKit.Ember, UIKit.Rect("Mark", body, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(22f, 22f)), UIKit.DiamondSprite);
                difficultyButtons.Add(b);
                items.Add(b);
                y += 138f;
            }
            var back = MenuButton(t, "BACK", 130f, y + 10f, () => Back(), 260f, 64f, 30);
            items.Add(back);
            UIKit.ChainVertical(items.ToArray());
            firstItem[difficultyScreen] = items[0];
        }

        void BuildSaves()
        {
            savesScreen = NewScreen("SavesScreen");
            var t = savesScreen.transform;
            Title(t, "SAVES", "PROGRESS: RELICS, BEST TIME, BEST RANK. THE ACTIVE SLOT IS USED WHEN YOU PLAY.");
            var items = new List<Selectable>();
            float y = 250f;
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                int slot = i;
                var cardRt = UIKit.TopLeft(t, "Slot" + i, 120f, y, 1180f, 186f);
                slotCards[i] = UIKit.Glass(t, "Slot" + i, cardRt, new Color(0.2f, 0.03f, 0.04f, 0.75f));
                var ct = cardRt;
                slotHeaders[i] = UIKit.Text(UIKit.TopLeft(ct, "Header", 30f, 16f, 700f, 46f), "", 34, TextAnchor.MiddleLeft, UIKit.Bone, true, true);
                slotBodies[i] = UIKit.Text(UIKit.TopLeft(ct, "Body", 32f, 68f, 840f, 110f), "", 20, TextAnchor.UpperLeft, UIKit.Ash, false);
                slotBodies[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                var use = UIKit.GlowButton(UIKit.Rect("Use", ct, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -22f), new Vector2(240f, 62f)),
                    "USE SLOT", 28, () => { SaveSystem.ActiveSlot = slot; Refresh(); });
                slotDelete[i] = UIKit.GlowButton(UIKit.Rect("Delete", ct, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -102f), new Vector2(240f, 62f)),
                    "DELETE", 26, () => DeleteSlot(slot));
                items.Add(use);
                items.Add(slotDelete[i]);
                y += 206f;
            }
            var back = MenuButton(t, "BACK", 130f, y + 10f, () => Back(), 260f, 64f, 30);
            items.Add(back);
            UIKit.ChainVertical(items.ToArray());
            firstItem[savesScreen] = items[0];
        }

        void RefreshSlot(int i)
        {
            if (slotHeaders[i] == null) return;
            bool active = i == SaveSystem.ActiveSlot;
            var d = SaveSystem.Load(i);
            slotHeaders[i].text = "SLOT " + (i + 1) + (active ? "   <color=#ff7340>ACTIVE</color>" : "");
            slotDelete[i].interactable = d != null;
            if (d == null || d.IsNew)
            {
                slotBodies[i].text = "EMPTY  ·  A NEW PILGRIMAGE AWAITS";
                return;
            }
            var meter = StyleMeter.Instance;
            string rank = d.bestRank >= 0 && meter != null && d.bestRank < meter.ranks.Length ? meter.ranks[d.bestRank].word : "-";
            string cleared = d.CirclesCleared > 0 ? "CIRCLE I CLEARED" : "CIRCLE I";
            string hardest = d.bestDifficulty >= 0 ? Difficulty.Names[Mathf.Clamp(d.bestDifficulty, 0, Difficulty.Names.Length - 1)] : "-";
            slotBodies[i].text =
                cleared + "  ·  RELICS " + d.CirclesCleared + "/9  ·  HARDEST WIN " + hardest + "\n" +
                "BEST TIME " + SaveSystem.FormatTime(d.bestTime) + "  ·  BEST RANK " + rank + "  ·  BEST STYLE " + d.bestScore + "\n" +
                "RUNS " + d.runs + "  ·  DEATHS " + d.deaths + "  ·  " + SaveSystem.FormatPlayTime(d.playTime) + " PLAYED  ·  LAST " + d.lastPlayed;
        }

        void DeleteSlot(int slot)
        {
            var label = UIKit.LabelOf(slotDelete[slot]);
            if (deleteArmedUntil[slot] <= 0f)
            {
                deleteArmedUntil[slot] = Time.unscaledTime + 3f;
                label.text = "CONFIRM?";
                return;
            }
            deleteArmedUntil[slot] = 0f;
            label.text = "DELETE";
            SaveSystem.Delete(slot);
            Refresh();
        }

        // ---------------------------------------------------------------------
        // Configurações
        // ---------------------------------------------------------------------

        void BuildSettings()
        {
            settingsScreen = NewScreen("SettingsScreen");
            var t = settingsScreen.transform;
            Title(t, "SETTINGS", "CHANGES APPLY RIGHT AWAY AND ARE SAVED.   LB / RB SWITCH TABS ON A GAMEPAD.");

            string[] tabs = { "SCREEN", "LIGHTING", "CONTROLS", "AUDIO", "GAME" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                tabButtons.Add(UIKit.GlowButton(UIKit.TopLeft(t, "Tab" + i, 120f + i * 222f, 246f, 206f, 58f), tabs[i], 26, () => SelectTab(idx, false)));
            }
            var panelRect = UIKit.TopLeft(t, "Panel", 110f, 330f, 1080f, 540f);
            UIKit.Glass(t, "Panel", panelRect, UIKit.GlassBg, 0.35f);

            tabItems.Add(BuildTab(panelRect, "Screen", BuildScreenRows));
            tabItems.Add(BuildTab(panelRect, "Lighting", BuildLightingRows));
            tabItems.Add(BuildTab(panelRect, "Controls", BuildControlRows));
            tabItems.Add(BuildTab(panelRect, "Audio", BuildAudioRows));
            tabItems.Add(BuildTab(panelRect, "Game", BuildGameRows));

            settingsReset = MenuButton(t, "RESET DEFAULTS", 120f, 900f, () => { GameSettings.ResetToDefaults(); Refresh(); }, 360f, 62f, 26);
            settingsBack = MenuButton(t, "BACK", 500f, 900f, () => Back(), 240f, 62f, 28);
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

        void SelectTab(int index, bool focusFirst)
        {
            currentTab = index;
            for (int i = 0; i < tabPanels.Count; i++)
            {
                tabPanels[i].SetActive(i == index);
                var fx = UIKit.FxOf(tabButtons[i]);
                if (fx != null) fx.Fixed = i == index;
            }
            var items = new List<Selectable>(tabItems[index]) { settingsReset, settingsBack };
            UIKit.ChainVertical(items.ToArray());
            var first = items[0];
            var nav = first.navigation;
            nav.selectOnUp = tabButtons[index];
            first.navigation = nav;
            for (int i = 0; i < tabButtons.Count; i++)
                tabButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = tabButtons[(i + tabButtons.Count - 1) % tabButtons.Count],
                    selectOnRight = tabButtons[(i + 1) % tabButtons.Count],
                    selectOnDown = first,
                    selectOnUp = settingsBack,
                };
            firstItem[settingsScreen] = first;
            foreach (var st in allSteppers) st.Refresh();
            if (focusFirst && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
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
            Num(p, items, "EFFECTS", () => GameSettings.Current.sfxVolume, v => GameSettings.Current.sfxVolume = v, 0f, 1f, 0.05f, Pct);
            UIKit.Paragraph(UIKit.Rect("Note", p, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-30f, 60f)),
                "THE GAME IS STILL SILENT: MUSIC AND EFFECT VOLUMES ARE SAVED FOR THE AUDIO SYSTEM.", 19, TextAnchor.LowerLeft, UIKit.Ash);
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
            var title = UIKit.Text(UIKit.TopLeft(t, "Title", 140f, 170f, 1200f, 140f), "PAUSED", 120, TextAnchor.MiddleLeft, UIKit.Bone, true, true);
            var ta = title.GetComponent<AnimatedText>();
            ta.tracking = 8f;
            ta.flicker = 0.12f;
            ta.revealStagger = 0.06f;
            float y = 380f, step = 96f;
            var resume = MenuButton(t, "RESUME", 150f, y, () => director.SetPaused(false));
            var settings = MenuButton(t, "SETTINGS", 150f, y += step, () => { Open(settingsScreen); SelectTab(currentTab, true); });
            var restart = MenuButton(t, "RESTART", 150f, y += step, () => director.Restart());
            var menu = MenuButton(t, "MAIN MENU", 150f, y += step, () => director.ReturnToMenu());
            UIKit.ChainVertical(resume, settings, restart, menu);
            firstItem[pauseScreen] = resume;
            UIKit.Text(UIKit.Rect("Hint", t, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(800f, 30f)),
                "ESC RESUME    R RESTART", 18, TextAnchor.MiddleRight, UIKit.Faint, false);
        }
    }
}
