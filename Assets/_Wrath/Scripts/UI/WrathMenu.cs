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
    /// Menus do jogo, gerados por código (uGUI) com o UIKit: painéis de vidro com borda brilhante, letras animadas,
    /// telas que entram com fade e botões escalonados.
    /// - Título: sem botões, por cima do lobby (a MenuCamera mostra a sala). Qualquer tecla começa; Esc abre as Configurações.
    /// - Configurações (Tela, Iluminação, Controles, Áudio, Jogo; a dificuldade fica na aba Jogo) e Pausa.
    /// O GameDirector abre/fecha os menus e trata o Esc (Back()).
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

        GameDirector director;
        Canvas canvas;
        RectTransform root;
        GameObject mainScreen, settingsScreen, pauseScreen, vignette, pauseDim;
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
            UIKit.UseMenuCursor(false);
        }

        // =====================================================================
        // API usada pelo GameDirector
        // =====================================================================

        public void OpenTitle()
        {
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

            // sem botões: o jogo começa com qualquer tecla (o GameDirector escuta)
            var press = UIKit.Text(UIKit.Rect("PressAnyKey", t, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1200f, 60f)),
                "PRESS  ANY  KEY", 34, TextAnchor.MiddleCenter, UIKit.Bone, true, true);
            var pa = press.GetComponent<AnimatedText>();
            pa.revealDelay = 1.4f;
            pa.tracking = 8f;
            pa.flicker = 0.35f;
            pa.waveAmp = 1.5f;
            pa.waveSpeed = 2f;

            var hint = UIKit.Text(UIKit.Rect("Hint", t, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(150f, 40f), new Vector2(1300f, 30f)),
                "ESC  SETTINGS", 18, TextAnchor.MiddleLeft, UIKit.Faint, false, true);
            hint.GetComponent<AnimatedText>().revealDelay = 1.2f;
            UIKit.Text(UIKit.Rect("Version", t, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(800f, 30f)),
                "CIRCLE I  ·  LIMBO  ·  DEMO", 18, TextAnchor.MiddleRight, UIKit.Faint, false);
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
                "MUSIC PLAYS IN THE LOBBY AND THE ARENA. SOUND EFFECTS COME WITH THE AUDIO SYSTEM.", 19, TextAnchor.LowerLeft, UIKit.Ash);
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
            var menu = MenuButton(t, "TITLE SCREEN", 150f, y += step, () => director.ReturnToMenu());
            UIKit.ChainVertical(resume, settings, restart, menu);
            firstItem[pauseScreen] = resume;
            UIKit.Text(UIKit.Rect("Hint", t, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(800f, 30f)),
                "ESC RESUME    R RESTART", 18, TextAnchor.MiddleRight, UIKit.Faint, false);
        }
    }
}
