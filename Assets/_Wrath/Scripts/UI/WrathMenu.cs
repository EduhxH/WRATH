using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Style;

namespace Wrath.UI
{
    /// <summary>
    /// Menus do jogo, gerados por código (uGUI) como a HUD:
    /// - Principal (por cima da arena, com a MenuCamera girando): Jogar/Continuar, Dificuldade, Saves, Configurações, Sair.
    /// - Dificuldade: 4 níveis (Difficulty).  Saves: 3 slots (SaveSystem).
    /// - Configurações (GameSettings): Tela, Iluminação, Controles, Áudio, Jogo. Tudo aplica na hora e é salvo.
    /// - Pausa: Continuar, Configurações, Reiniciar, Menu principal.
    /// O GameDirector abre/fecha os menus e trata o Esc (Back()).
    /// </summary>
    public class WrathMenu : MonoBehaviour
    {
        public static WrathMenu Instance { get; private set; }

        public bool IsOpen => canvas != null && canvas.enabled;
        public bool InSubScreen => current != null && current != mainScreen && current != pauseScreen;

        GameDirector director;
        Canvas canvas;
        RectTransform root;
        GameObject mainScreen, difficultyScreen, savesScreen, settingsScreen, pauseScreen, backdrop, pauseDim;
        GameObject current;
        readonly Stack<GameObject> history = new Stack<GameObject>();
        readonly Dictionary<GameObject, Selectable> firstItem = new Dictionary<GameObject, Selectable>();

        // principal
        Text playLabel, difficultyLabel, savesLabel, slotSummary;
        // dificuldade
        readonly List<Text> difficultyNames = new List<Text>();
        // saves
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

        public static WrathMenu Create(GameDirector director)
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
        }

        // =====================================================================
        // API usada pelo GameDirector
        // =====================================================================

        public void OpenMain()
        {
            canvas.enabled = true;
            backdrop.SetActive(true);
            pauseDim.SetActive(false);
            history.Clear();
            Show(mainScreen, false);
        }

        public void ShowPause(bool show)
        {
            if (!show) { Close(); return; }
            canvas.enabled = true;
            backdrop.SetActive(false);
            pauseDim.SetActive(true);
            history.Clear();
            Show(pauseScreen, false);
        }

        public void Close()
        {
            if (current == settingsScreen) GameSettings.Save();
            history.Clear();
            if (current != null) current.SetActive(false);
            current = null;
            canvas.enabled = false;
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
            Refresh();
            if (firstItem.TryGetValue(screen, out var first) && first != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void Refresh()
        {
            var save = SaveSystem.Active;
            int slot = SaveSystem.ActiveSlot;
            if (playLabel != null) playLabel.text = save.IsNew ? "NEW GAME" : "CONTINUE";
            if (difficultyLabel != null) difficultyLabel.text = "DIFFICULTY   <color=#ffcc55>" + Difficulty.Name + "</color>";
            if (savesLabel != null) savesLabel.text = "SAVES   <color=#ffcc55>SLOT " + (slot + 1) + "</color>";
            if (slotSummary != null)
                slotSummary.text = save.IsNew
                    ? "SLOT " + (slot + 1) + "  ·  A NEW PILGRIMAGE"
                    : "SLOT " + (slot + 1) + "  ·  RELICS " + save.CirclesCleared + "/9  ·  BEST " + SaveSystem.FormatTime(save.bestTime) + "  ·  " + SaveSystem.FormatPlayTime(save.playTime) + " PLAYED";

            for (int i = 0; i < difficultyNames.Count; i++)
            {
                bool sel = i == Difficulty.Level;
                difficultyNames[i].text = (sel ? "> " : "") + Difficulty.Names[i];
                difficultyNames[i].color = sel ? UIKit.Blood : Color.white;
            }
            for (int i = 0; i < SaveSystem.SlotCount; i++) RefreshSlot(i);
            foreach (var s in allSteppers) s.Refresh();
        }

        void Update()
        {
            if (!IsOpen) return;
            // botão "apagar" desarma sozinho depois de 3 s
            for (int i = 0; i < SaveSystem.SlotCount; i++)
                if (deleteArmedUntil[i] > 0f && Time.unscaledTime > deleteArmedUntil[i])
                {
                    deleteArmedUntil[i] = 0f;
                    UIKit.LabelOf(slotDelete[i]).text = "DELETE";
                }
            // LB/RB trocam a aba das configurações no gamepad
            var g = UnityEngine.InputSystem.Gamepad.current;
            if (current == settingsScreen && g != null)
            {
                if (g.leftShoulder.wasPressedThisFrame) SelectTab((currentTab + tabPanels.Count - 1) % tabPanels.Count, true);
                if (g.rightShoulder.wasPressedThisFrame) SelectTab((currentTab + 1) % tabPanels.Count, true);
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

            // fundo: degradê escuro à esquerda (menu principal) ou escurecido inteiro (pausa)
            var grad = UIKit.Image(root, "Backdrop", new Color(0f, 0f, 0f, 1f),
                UIKit.Rect("Backdrop", root, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero));
            grad.sprite = GradientSprite();
            backdrop = grad.gameObject;
            pauseDim = UIKit.Image(root, "PauseDim", new Color(0f, 0f, 0f, 0.72f)).gameObject;

            BuildMain();
            BuildDifficulty();
            BuildSaves();
            BuildSettings();
            BuildPause();
            foreach (var s in new[] { mainScreen, difficultyScreen, savesScreen, settingsScreen, pauseScreen }) s.SetActive(false);
        }

        GameObject Screen(string name) => UIKit.Stretch(name, root).gameObject;

        static RectTransform TopLeft(Transform parent, string name, float x, float y, float w, float h) =>
            UIKit.Rect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));

        Button MenuButton(Transform parent, string text, float x, float y, UnityAction onClick, int size = 48, float w = 720f) =>
            UIKit.Button(TopLeft(parent, text, x, y, w, 66f), text, size, onClick);

        void Title(Transform parent, string title, string sub)
        {
            UIKit.Text(TopLeft(parent, "Title", 120f, 90f, 1200f, 110f), title, 84, TextAnchor.MiddleLeft, UIKit.Gold);
            if (!string.IsNullOrEmpty(sub))
                UIKit.Text(TopLeft(parent, "Sub", 124f, 190f, 1200f, 40f), sub, 24, TextAnchor.MiddleLeft, UIKit.Dim);
        }

        void BuildMain()
        {
            mainScreen = Screen("MainScreen");
            var t = mainScreen.transform;
            UIKit.Text(TopLeft(t, "Logo", 110f, 110f, 1200f, 190f), "WRATH", 190, TextAnchor.MiddleLeft, UIKit.Blood);
            UIKit.Text(TopLeft(t, "Tagline", 122f, 290f, 1200f, 50f), "ADAPT OR DIE", 44, TextAnchor.MiddleLeft, UIKit.Gold);

            float y = 420f, step = 80f;
            var play = MenuButton(t, "PLAY", 130f, y, () => director.StartRun());
            playLabel = UIKit.LabelOf(play);
            var diff = MenuButton(t, "DIFFICULTY", 130f, y += step, () => Open(difficultyScreen));
            difficultyLabel = UIKit.LabelOf(diff);
            var saves = MenuButton(t, "SAVES", 130f, y += step, () => Open(savesScreen));
            savesLabel = UIKit.LabelOf(saves);
            var settings = MenuButton(t, "SETTINGS", 130f, y += step, () => { Open(settingsScreen); SelectTab(currentTab, true); });
            var quit = MenuButton(t, "QUIT", 130f, y += step, () => director.Quit());
            UIKit.ChainVertical(play, diff, saves, settings, quit);
            firstItem[mainScreen] = play;

            slotSummary = UIKit.Text(TopLeft(t, "Slot", 134f, y + 100f, 1100f, 36f), "", 24, TextAnchor.MiddleLeft, UIKit.Dim);
            UIKit.Text(UIKit.Rect("Hint", t, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(130f, 40f), new Vector2(1200f, 30f)),
                "MOUSE / ARROWS / GAMEPAD    ENTER SELECT    ESC BACK", 20, TextAnchor.MiddleLeft, UIKit.Faint);
            UIKit.Text(UIKit.Rect("Version", t, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-50f, 40f), new Vector2(800f, 30f)),
                "CIRCLE I  ·  LIMBO  ·  DEMO", 20, TextAnchor.MiddleRight, UIKit.Faint);
        }

        void BuildDifficulty()
        {
            difficultyScreen = Screen("DifficultyScreen");
            var t = difficultyScreen.transform;
            Title(t, "DIFFICULTY", "APPLIES FROM THE NEXT FIGHT. SAVES KEEP YOUR HARDEST VICTORY.");
            var items = new List<Selectable>();
            float y = 270f;
            for (int i = 0; i < Difficulty.Names.Length; i++)
            {
                int level = i;
                var b = MenuButton(t, Difficulty.Names[i], 130f, y, () =>
                {
                    GameSettings.Current.difficulty = level;
                    GameSettings.Save();
                    Refresh();
                }, 46);
                difficultyNames.Add(UIKit.LabelOf(b));
                UIKit.Paragraph(TopLeft(t, "Desc" + i, 134f, y + 58f, 900f, 50f), Difficulty.Descriptions[i], 22, TextAnchor.UpperLeft, UIKit.Dim);
                items.Add(b);
                y += 140f;
            }
            var back = MenuButton(t, "BACK", 130f, y + 10f, () => Back(), 40);
            items.Add(back);
            UIKit.ChainVertical(items.ToArray());
            firstItem[difficultyScreen] = items[0];
        }

        void BuildSaves()
        {
            savesScreen = Screen("SavesScreen");
            var t = savesScreen.transform;
            Title(t, "SAVES", "PROGRESS: RELICS, BEST TIME, BEST RANK. THE ACTIVE SLOT IS USED WHEN YOU PLAY.");
            var items = new List<Selectable>();
            float y = 260f;
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                int slot = i;
                var card = UIKit.Image(t, "Slot" + i, UIKit.PanelBg, TopLeft(t, "Slot" + i, 120f, y, 1180f, 190f));
                var ct = card.transform;
                slotHeaders[i] = UIKit.Text(TopLeft(ct, "Header", 24f, 16f, 700f, 44f), "", 34, TextAnchor.MiddleLeft, Color.white);
                slotBodies[i] = UIKit.Text(TopLeft(ct, "Body", 26f, 66f, 880f, 110f), "", 20, TextAnchor.UpperLeft, UIKit.Dim);
                slotBodies[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                var use = UIKit.Button(UIKit.Rect("Use", ct, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -30f), new Vector2(230f, 56f)),
                    "USE SLOT", 32, () => { SaveSystem.ActiveSlot = slot; Refresh(); }, TextAnchor.MiddleRight);
                slotDelete[i] = UIKit.Button(UIKit.Rect("Delete", ct, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -104f), new Vector2(230f, 56f)),
                    "DELETE", 28, () => DeleteSlot(slot), TextAnchor.MiddleRight);
                items.Add(use);
                items.Add(slotDelete[i]);
                y += 210f;
            }
            var back = MenuButton(t, "BACK", 130f, y + 10f, () => Back(), 40);
            items.Add(back);
            UIKit.ChainVertical(items.ToArray());
            firstItem[savesScreen] = items[0];
        }

        void RefreshSlot(int i)
        {
            if (slotHeaders[i] == null) return;
            bool active = i == SaveSystem.ActiveSlot;
            var d = SaveSystem.Load(i);
            slotHeaders[i].text = "SLOT " + (i + 1) + (active ? "   <color=#ffcc55>ACTIVE</color>" : "");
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
            settingsScreen = Screen("SettingsScreen");
            var t = settingsScreen.transform;
            Title(t, "SETTINGS", "CHANGES APPLY RIGHT AWAY AND ARE SAVED.   LB / RB SWITCH TABS ON A GAMEPAD.");

            string[] tabs = { "SCREEN", "LIGHTING", "CONTROLS", "AUDIO", "GAME" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                var b = UIKit.Button(TopLeft(t, "Tab" + i, 120f + i * 230f, 250f, 220f, 56f), tabs[i], 30, () => SelectTab(idx, false), TextAnchor.MiddleLeft);
                tabButtons.Add(b);
            }
            var panelRect = TopLeft(t, "Panel", 110f, 320f, 1060f, 560f);
            UIKit.Image(t, "PanelBg", UIKit.PanelBg, panelRect);

            tabItems.Add(BuildTab(panelRect, "Screen", BuildScreenRows));
            tabItems.Add(BuildTab(panelRect, "Lighting", BuildLightingRows));
            tabItems.Add(BuildTab(panelRect, "Controls", BuildControlRows));
            tabItems.Add(BuildTab(panelRect, "Audio", BuildAudioRows));
            tabItems.Add(BuildTab(panelRect, "Game", BuildGameRows));

            settingsReset = MenuButton(t, "RESET DEFAULTS", 130f, 900f, () => { GameSettings.ResetToDefaults(); Refresh(); }, 34, 400f);
            settingsBack = MenuButton(t, "BACK", 560f, 900f, () => Back(), 34, 300f);
            SelectTab(0, false);
        }

        List<Selectable> BuildTab(RectTransform panel, string name, Action<RectTransform, List<Selectable>> rows)
        {
            var content = UIKit.Stretch(name, panel, 24f);
            var items = new List<Selectable>();
            rows(content, items);
            float y = 0f;
            foreach (var it in items)
            {
                var rt = (RectTransform)it.transform;
                rt.anchoredPosition = new Vector2(0f, -y);
                y += 62f;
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
                UIKit.LabelOf(tabButtons[i]).color = i == index ? UIKit.Blood : Color.white;
            }
            // navegação: abas na horizontal, linhas na vertical, depois Reset/Voltar
            var items = new List<Selectable>(tabItems[index]) { settingsReset, settingsBack };
            UIKit.ChainVertical(items.ToArray());
            var first = items[0];
            var tabFirst = first.navigation;
            tabFirst.selectOnUp = tabButtons[index];
            first.navigation = tabFirst;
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

        UIStepper Row(RectTransform parent, List<Selectable> items, string label, Func<string> display, Action<int> step, Func<float> fill = null, bool display_ = false)
        {
            var st = UIKit.Stepper(parent, label, label, display, d =>
            {
                step(d);
                GameSettings.Apply(display_);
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
            var s = GameSettings.Current;
            var res = GameSettings.Resolutions();
            Func<int> resIndex = () =>
            {
                var cur = new Vector2Int(s.resolutionWidth > 0 ? s.resolutionWidth : UnityEngine.Screen.width, s.resolutionHeight > 0 ? s.resolutionHeight : UnityEngine.Screen.height);
                int i = res.IndexOf(cur);
                return i < 0 ? 0 : i;
            };
            Row(p, items, "RESOLUTION", () => { var r = res[resIndex()]; return r.x + " x " + r.y; },
                d => { var r = res[(resIndex() + d + res.Count) % res.Count]; s.resolutionWidth = r.x; s.resolutionHeight = r.y; }, null, true);
            Choice(p, items, "WINDOW MODE", GameSettings.WindowModes, () => s.windowMode, v => s.windowMode = v, true);
            Toggle(p, items, "V-SYNC", () => s.vSync, v => s.vSync = v);
            var fps = new string[GameSettings.FpsOptions.Length];
            for (int i = 0; i < fps.Length; i++) fps[i] = GameSettings.FpsOptions[i] == 0 ? "UNLIMITED" : GameSettings.FpsOptions[i].ToString();
            Choice(p, items, "FPS LIMIT", fps, () => Mathf.Max(0, Array.IndexOf(GameSettings.FpsOptions, s.fpsLimit)), v => s.fpsLimit = GameSettings.FpsOptions[v]);
            Num(p, items, "FIELD OF VIEW", () => s.fov, v => s.fov = v, 80f, 130f, 5f, v => Mathf.RoundToInt(v) + "°");
            Num(p, items, "RENDER SCALE (PIXELS)", () => s.renderScale, v => s.renderScale = v, 0.25f, 1f, 0.05f, Pct);
            Toggle(p, items, "SHARP PIXELS", () => s.pixelated, v => s.pixelated = v);
        }

        void BuildLightingRows(RectTransform p, List<Selectable> items)
        {
            var s = GameSettings.Current;
            Num(p, items, "BRIGHTNESS", () => s.brightness, v => s.brightness = v, -1f, 1f, 0.1f, v => (v >= 0f ? "+" : "") + v.ToString("0.0"));
            Num(p, items, "BLOOM", () => s.bloom, v => s.bloom = v, 0f, 2f, 0.1f, Pct);
            Choice(p, items, "SHADOWS", GameSettings.ShadowModes, () => s.shadows, v => s.shadows = v);
            Toggle(p, items, "FOG", () => s.fog, v => s.fog = v);
            Toggle(p, items, "VIGNETTE", () => s.vignette, v => s.vignette = v);
        }

        void BuildControlRows(RectTransform p, List<Selectable> items)
        {
            var s = GameSettings.Current;
            Num(p, items, "MOUSE SENSITIVITY", () => s.mouseSensitivity, v => s.mouseSensitivity = v, 0.02f, 0.5f, 0.01f, v => (v * 10f).ToString("0.0"));
            Num(p, items, "GAMEPAD LOOK SPEED", () => s.gamepadSensitivity, v => s.gamepadSensitivity = v, 60f, 480f, 20f, v => Mathf.RoundToInt(v).ToString());
            Toggle(p, items, "INVERT Y", () => s.invertY, v => s.invertY = v);
            UIKit.Paragraph(UIKit.Rect("Binds", p, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-36f, 200f)),
                "WASD MOVE   ·   SPACE JUMP / WALL JUMP   ·   SHIFT DASH   ·   CTRL SLIDE / SLAM\n" +
                "MOUSE1 ATTACK   ·   MOUSE2 HOLD = SWORD THRUST   ·   F PARRY   ·   1-4 / WHEEL WEAPONS\n" +
                "GAMEPAD: STICKS MOVE / LOOK · A JUMP · LB DASH · B SLIDE · RT ATTACK · LT ALT · RB PARRY · Y WEAPON",
                20, TextAnchor.LowerLeft, UIKit.Dim);
        }

        void BuildAudioRows(RectTransform p, List<Selectable> items)
        {
            var s = GameSettings.Current;
            Num(p, items, "MASTER VOLUME", () => s.masterVolume, v => s.masterVolume = v, 0f, 1f, 0.05f, Pct);
            Num(p, items, "MUSIC", () => s.musicVolume, v => s.musicVolume = v, 0f, 1f, 0.05f, Pct);
            Num(p, items, "EFFECTS", () => s.sfxVolume, v => s.sfxVolume = v, 0f, 1f, 0.05f, Pct);
            UIKit.Paragraph(UIKit.Rect("Note", p, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-36f, 60f)),
                "THE GAME IS STILL SILENT: MUSIC AND EFFECT VOLUMES ARE SAVED FOR THE AUDIO SYSTEM.", 20, TextAnchor.LowerLeft, UIKit.Dim);
        }

        void BuildGameRows(RectTransform p, List<Selectable> items)
        {
            var s = GameSettings.Current;
            Choice(p, items, "DIFFICULTY", Difficulty.Names, () => s.difficulty, v => { s.difficulty = v; Refresh(); });
            Num(p, items, "SCREEN SHAKE", () => s.screenShake, v => s.screenShake = v, 0f, 1.5f, 0.1f, Pct);
            Num(p, items, "GORE", () => s.gore, v => s.gore = v, 0f, 2f, 0.25f, Pct);
            Toggle(p, items, "SUBTITLES", () => s.subtitles, v => s.subtitles = v);
        }

        // ---------------------------------------------------------------------
        // Pausa
        // ---------------------------------------------------------------------

        void BuildPause()
        {
            pauseScreen = Screen("PauseScreen");
            var t = pauseScreen.transform;
            UIKit.Text(TopLeft(t, "Title", 120f, 160f, 1200f, 130f), "PAUSED", 110, TextAnchor.MiddleLeft, Color.white);
            float y = 380f, step = 80f;
            var resume = MenuButton(t, "RESUME", 130f, y, () => director.SetPaused(false));
            var settings = MenuButton(t, "SETTINGS", 130f, y += step, () => { Open(settingsScreen); SelectTab(currentTab, true); });
            var restart = MenuButton(t, "RESTART", 130f, y += step, () => director.Restart());
            var menu = MenuButton(t, "MAIN MENU", 130f, y += step, () => director.ReturnToMenu());
            UIKit.ChainVertical(resume, settings, restart, menu);
            firstItem[pauseScreen] = resume;
            UIKit.Text(UIKit.Rect("Hint", t, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(800f, 30f)),
                "ESC RESUME    R RESTART", 20, TextAnchor.MiddleRight, UIKit.Faint);
        }

        static Sprite GradientSprite()
        {
            const int w = 256;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WRATH_MenuGradient" };
            var px = new Color32[w];
            for (int x = 0; x < w; x++)
            {
                float k = x / (float)(w - 1);
                px[x] = new Color32(0, 0, 0, (byte)(Mathf.Lerp(0.88f, 0f, Mathf.SmoothStep(0.25f, 1f, k)) * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f));
        }
    }
}
