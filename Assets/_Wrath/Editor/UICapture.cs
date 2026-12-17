using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Levels;
using Wrath.Player;
using Wrath.Style;
using Wrath.UI;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Prints da interface sem abrir a janela do editor (para revisar a UI e comparar antes/depois):
    ///   Unity.exe -batchmode -projectPath . -executeMethod Wrath.EditorTools.UICapture.Run -captureOut &lt;pasta&gt;
    /// Abre o Level1_2, entra no Play e fotografa: título, configurações, HUD, caixas de texto (painel da espada,
    /// legenda, título de círculo), combate (estilo, chefe, dano), pausa e morte. Também em Tools/WRATH/Capture UI.
    /// Como funciona: a cena é renderizada pela câmera do jogo (com o pós-processamento); os canvases Overlay passam
    /// por um instante para uma câmera só de UI, renderizada duas vezes (fundo preto e fundo branco). Com as duas
    /// imagens dá para compor a UI por cima da cena exatamente como o Overlay faz (Final = Preto + (Branco - Preto) × Cena).
    /// O Play mexe no save (partidas jogadas): faça backup de &lt;persistentDataPath&gt; antes, se quiser preservar.
    /// </summary>
    public static class UICapture
    {
        /// <summary>Cena de cada roteiro (-captureSet main | act3 | act4 | act4b | act4end | epilogue).</summary>
        static string ScenePathFor(string set)
        {
            switch (set)
            {
                case "act3": return "Assets/_Wrath/Scenes/WRATH_Act3_RunForYourLife.unity";
                case "act4":
                case "act4b":
                case "act4end":
                case "act4atk":
                case "act4hold":
                case "act4arm": return "Assets/_Wrath/Scenes/WRATH_Act4_UpIsDown.unity";
                case "epilogue": return "Assets/_Wrath/Scenes/WRATH_Epilogue_Valley.unity";
                default: return "Assets/Level1_2_Core/Scenes/Level1_2.unity";
            }
        }
        const int W = 1920, H = 1080;
        const int UILayer = 31;

        struct Step
        {
            public string shot;
            public float wait;   // espera máxima
            public Action act;
            public Func<bool> until;   // fotografa assim que der verdadeiro (ou no fim da espera)
        }

        static readonly List<Step> steps = new List<Step>();
        static string outDir;
        static int index;
        static double nextAt, startedAt;
        static string pendingShot;
        static Func<bool> pendingUntil;
        static bool batch, running;
        static int failures;

        [MenuItem("Tools/WRATH/Capture UI")]
        static void FromMenu()
        {
            batch = false;
            set = "main";
            Begin(Path.GetFullPath("Temp/UICapture"));
        }

        /// <summary>Entrada do -executeMethod.</summary>
        public static void Run()
        {
            batch = true;
            set = Arg("-captureSet") ?? "main";
            Begin(Arg("-captureOut") ?? Path.GetFullPath("Temp/UICapture"));
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        static void Begin(string dir)
        {
            if (running) return;
            running = true;
            failures = 0;
            holdShift = false;
            probe = null;
            outDir = dir;
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;   // sem o shader ciano de "compilando"
            EditorSceneManager.OpenScene(ScenePathFor(set));
            PrepareScene();   // mudanças só na memória: o Play usa a cena como está, nada é salvo
            BuildSteps();
            index = 0;
            pendingShot = null;
            startedAt = nextAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
            Debug.Log("[UICapture] play mode requested, output: " + outDir);
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - startedAt > 300.0)
            {
                Debug.LogError("[UICapture] timeout");
                Finish(3);
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (holdShift && ResumedAt != null) ResumedAt.SetValue(null, Time.unscaledTime);
            if (probe != null)
            {
                try { probe(); }
                catch (Exception e) { Debug.LogError("[UICapture] probe failed\n" + e); probe = null; }
            }
            if (now < nextAt && !Ready(pendingUntil)) return;
            if (pendingShot != null)
            {
                try { Capture(pendingShot); }
                catch (Exception e) { failures++; Debug.LogError("[UICapture] capture failed: " + pendingShot + "\n" + e); }
                pendingShot = null;
            }
            if (index >= steps.Count) { Finish(failures > 0 ? 2 : 0); return; }
            var s = steps[index++];
            try { s.act?.Invoke(); }
            catch (Exception e) { failures++; Debug.LogError("[UICapture] step failed before " + s.shot + "\n" + e); }
            pendingShot = s.shot;
            pendingUntil = s.until;
            nextAt = now + s.wait;
        }

        static bool Ready(Func<bool> until)
        {
            if (until == null) return false;
            try { return until(); }
            catch { return false; }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            running = false;
            holdShift = false;
            probe = null;
            ShaderUtil.allowAsyncCompilation = true;
            Debug.Log("[UICapture] done, failures=" + failures);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            if (batch) EditorApplication.Exit(code);
        }

        // =====================================================================
        // Roteiro
        // =====================================================================

        static GameDirector Director => UnityEngine.Object.FindAnyObjectByType<GameDirector>();

        static void Call(object target, string method, params object[] args)
        {
            if (target == null) throw new Exception("no target for " + method);
            var m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) throw new Exception("method not found: " + method);
            var ps = m.GetParameters();
            var full = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++) full[i] = i < args.Length ? args[i] : (ps[i].HasDefaultValue ? ps[i].DefaultValue : null);
            m.Invoke(target, full);
        }

        static T Field<T>(object target, string name)
        {
            var f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null) throw new Exception("field not found: " + name);
            return (T)f.GetValue(target);
        }

        /// <summary>Opções: mostra a categoria e põe o foco numa linha dela (-1 = na categoria).</summary>
        static void FocusOption(int tab, int row)
        {
            var m = WrathMenu.Instance;
            Call(m, "SelectTab", tab, true);
            if (row < 0) return;
            var items = Field<List<List<Selectable>>>(m, "tabItems");
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(items[tab][row].gameObject);
        }

        static string set = "main";

        static void SetField(object target, string name, object value)
        {
            var f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null) throw new Exception("field not found: " + name);
            f.SetValue(target, value);
        }

        static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();

        /// <summary>Atalhos de teste dos diretores (sem a introdução), antes do Play.</summary>
        static void PrepareScene()
        {
            switch (set)
            {
                case "act3":
                    var a3 = Find<Wrath.Act3.Act3Director>();
                    if (a3 != null) a3.skipIntro = true;
                    break;
                case "act4":
                    var a4 = Find<Wrath.Act4.Act4Director>();
                    if (a4 != null) a4.debugStart = Wrath.Act4.Act4Director.DebugStart.C1;
                    break;
                case "act4b":
                    var b4 = Find<Wrath.Act4.Act4Director>();
                    if (b4 != null) b4.debugStart = Wrath.Act4.Act4Director.DebugStart.Impale;
                    break;
                case "act4end":
                    var e4 = Find<Wrath.Act4.Act4Director>();
                    if (e4 != null) e4.debugStart = Wrath.Act4.Act4Director.DebugStart.C5_RaisedArm;
                    break;
                case "act4atk":
                case "act4hold":
                case "act4arm":
                    var s4 = Find<Wrath.Act4.Act4Director>();
                    if (s4 != null)
                        s4.debugStart = set == "act4atk" ? Wrath.Act4.Act4Director.DebugStart.C1
                            : set == "act4hold" ? Wrath.Act4.Act4Director.DebugStart.C2_BeforeCorridor
                            : Wrath.Act4.Act4Director.DebugStart.C4_Top;
                    break;
                case "epilogue":
                    var ep = Find<Wrath.Epilogue.EpilogueDirector>();
                    if (ep != null) ep.skipWakeUp = true;
                    break;
            }
        }

        // =====================================================================
        // Ato 4 simulado (caça de bugs): ataques na espiral, corredor virando, braço do Colosso
        // =====================================================================

        static Action probe;   // roda a cada quadro do Play, antes do roteiro
        static bool holdShift;   // Shift "segurado": renova o meio segundo de tolerância de quem acabou de sair da pausa
        static readonly FieldInfo ResumedAt = typeof(Wrath.Act4.Act4Director).GetField("resumedAt", BindingFlags.Static | BindingFlags.NonPublic);

        static void SimLog(string msg)
        {
            var p = WrathPlayer.Instance;
            string where = p != null ? " pos=" + p.transform.position.ToString("F1") : "";
            Debug.Log("[Act4Sim] t=" + Time.time.ToString("0.00") + " " + msg + where);
        }

        /// <summary>Liga os eventos do Ato 4 ao log e acompanha o estado do Colosso, do corredor e da escalada.</summary>
        static void WatchAct4()
        {
            var boss = Wrath.Act4.ColossusBossController.Instance;
            var kill = Wrath.Act4.AbyssKillZone.Instance;
            var hold = Wrath.Act4.HoldToSurvive.Instance;
            if (boss != null)
            {
                boss.AttackWarned += k => SimLog("attack warned: " + k);
                boss.PlayerHit += k => SimLog("PLAYER HIT by " + k);
                boss.OfferStarted += () => SimLog("offer started");
                boss.InversionWarned += () => SimLog("inversion warned");
                boss.Inverted += () => SimLog("arm inverted");
                boss.RaiseStarted += () => SimLog("raise started");
                boss.InspectStarted += () => SimLog("inspect started");
                boss.ShookOff += () => SimLog("shook off");
            }
            if (kill != null)
            {
                kill.Fell += () => SimLog("FELL");
                kill.Respawned += i => SimLog("respawned at C" + i);
                kill.CheckpointReached += i => SimLog("checkpoint C" + i);
            }
            if (hold != null)
            {
                hold.Started += () => SimLog("corridor: started");
                hold.Lifted += () => SimLog("corridor: lifted");
                hold.Inverted += () => SimLog("corridor: inverted");
                hold.Survived += () => SimLog("corridor: survived");
                hold.Failed += () => SimLog("CORRIDOR FAILED");
            }
            var lastBoss = (Wrath.Act4.ColossusBossController.State)(-1);
            var lastHold = (Wrath.Act4.HoldToSurvive.Phase)(-1);
            bool lastGrip = false;
            probe = () =>
            {
                var b = Wrath.Act4.ColossusBossController.Instance;
                if (b != null && b.Current != lastBoss) { lastBoss = b.Current; SimLog("boss: " + lastBoss); }
                var h = Wrath.Act4.HoldToSurvive.Instance;
                if (h != null && h.Current != lastHold) { lastHold = h.Current; SimLog("corridor phase: " + lastHold); }
                var c = Wrath.Act4.ColossusClimb.Instance;
                bool grip = c != null && c.IsGripping;
                if (grip != lastGrip) { lastGrip = grip; SimLog(grip ? "grip ON " + c.GripCollider.name : "grip OFF"); }
            };
        }

        static void BuildAct4Sim(Action<string, float, Action> Add)
        {
            Wrath.Act4.ColossusBossController Boss() => Wrath.Act4.ColossusBossController.Instance;
            Wrath.Act4.HoldToSurvive Hold() => Wrath.Act4.HoldToSurvive.Instance;
            Wrath.Act4.AbyssKillZone Kill() => Wrath.Act4.AbyssKillZone.Instance;
            void Until(string shot, float wait, Func<bool> until, Action act = null) => steps.Add(new Step { shot = shot, wait = wait, act = act, until = until });

            Add(null, 4f, null);   // a cena assenta
            Add(null, 0.2f, () => { GodMode(); WatchAct4(); SimLog("sim start: " + set); });

            if (set == "act4atk")
            {
                // parado na espiral: o Colosso ataca (varrida e tapa alternados); quem é atingido cai e volta ao C1
                Until("50_atk_telegraph", 20f, () => Boss().Attack != Wrath.Act4.ColossusBossController.AttackKind.None && Boss().Telegraph > 0.7f,
                      () => SimLog("waiting for the first attack"));
                Until("51_atk_after", 10f, () => Boss().Attack == Wrath.Act4.ColossusBossController.AttackKind.None);
                Until("52_atk_second", 20f, () => Boss().Attack != Wrath.Act4.ColossusBossController.AttackKind.None && Boss().Telegraph > 0.7f);
                Until("53_atk_second_after", 12f, () => Boss().Attack == Wrath.Act4.ColossusBossController.AttackKind.None && !Kill().Respawning);
                Add(null, 0.2f, () => SimLog("sim end: deaths=" + Kill().Deaths + " checkpoint=C" + Kill().Checkpoint));
            }
            else if (set == "act4hold")
            {
                // dentro do corredor, Shift segurado do começo ao fim: tem de sobreviver à volta inteira
                Add(null, 0.5f, () =>
                {
                    holdShift = true;
                    var rig = Wrath.Act4.ManifoldProceduralWorld.Instance.Corridor;
                    Vector3 at = rig.body.TransformPoint(new Vector3(0f, 0.1f, 0f));
                    WrathPlayer.Instance.Motor.Teleport(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(rig.body.forward, Vector3.up), Vector3.up));
                    SimLog("teleported into the corridor");
                });
                Until("40_corridor_warning", 5f, () => Hold().Current == Wrath.Act4.HoldToSurvive.Phase.Warning);
                Until("41_corridor_flip", 15f, () => Hold().Current == Wrath.Act4.HoldToSurvive.Phase.Flip && Mathf.Abs(Hold().FlipAngle) > 80f);
                Until("42_corridor_inverted", 10f, () => Hold().Current == Wrath.Act4.HoldToSurvive.Phase.InvertedShake);
                Until("43_corridor_done", 25f, () => Hold().Current == Wrath.Act4.HoldToSurvive.Phase.Done || Hold().Current == Wrath.Act4.HoldToSurvive.Phase.Failed);
                Add("43b_corridor_after", 2.5f, () => holdShift = false);
                Add(null, 0.2f, () => SimLog("sim end: corridor=" + Hold().Current + " deaths=" + Kill().Deaths + " checkpoint=C" + Kill().Checkpoint));
            }
            else
            {
                // no topo: a mão pousa, o jogador agarra o pelo do antebraço com Shift segurado e não larga mais
                Until("44_arm_offer", 14f, () => Boss().Current == Wrath.Act4.ColossusBossController.State.Offering);
                Add(null, 3f, () => holdShift = true);
                Add(null, 1f, () =>
                {
                    var body = Boss().Body;
                    Vector3 chest = WrathPlayer.Instance.transform.position + Vector3.up * 1.25f;
                    Vector3 point = body.FurCollider.ClosestPoint(chest);
                    Vector3 n = chest - point;
                    n = n.sqrMagnitude > 1e-4f ? n.normalized : body.Forearm(1).up;
                    Wrath.Act4.ColossusClimb.Instance.ForceGrip(body.FurCollider, point, n, false);
                    SimLog("forced grip on the forearm fur");
                });
                Add("45_arm_grip", 0.6f, null);
                Until("46_arm_invert_warning", 14f, () => Boss().Current == Wrath.Act4.ColossusBossController.State.Inverting);
                Add("47_arm_inverted", 3.2f, null);
                Until("48_arm_raised", 30f, () => Boss().Current == Wrath.Act4.ColossusBossController.State.Inspecting);
                Add(null, 0.2f, () => SimLog("sim end: onArm=" + Boss().OnArm + " raised=" + Boss().ArmRaised + " deaths=" + Kill().Deaths));
            }
        }

        static void GodMode()
        {
            var p = WrathPlayer.Instance;
            if (p != null && p.Health != null) p.Health.GodMode = true;
        }

        static void BuildSteps()
        {
            steps.Clear();
            void Add(string shot, float wait, Action act) => steps.Add(new Step { shot = shot, wait = wait, act = act });

            if (set == "act3")
            {
                Add("10_act3_start", 5.5f, null);
                Add("11_act3_hud", 1.4f, () =>
                {
                    GodMode();
                    var hud = Field<Wrath.Act3.ChaseHUD>(Find<Wrath.Act3.Act3Director>(), "hud");
                    hud.Hint("HOLD  [Q|RS]  TO LOOK BACK", 8f);
                    hud.Pop("SEAL", new Color(0.95f, 0.86f, 0.62f), 4f);
                    GameEvents.RaiseSubtitle("THE FIRST FALLEN", "Run... pilgrim! Run until your heart gives out!", 8f);
                });
                Add("12_act3_pause", 1.6f, () => Find<Wrath.Act3.Act3Director>().SetPaused(true));
                return;
            }
            if (set == "act4")
            {
                Add("20_act4_start", 6f, null);
                Add("21_act4_hud", 1.6f, () =>
                {
                    var hud = Field<Wrath.Act4.Act4HUD>(Find<Wrath.Act4.Act4Director>(), "hud");
                    hud.Pop("UP IS DOWN", 4f);
                    hud.Hint("UP ITS HAND  ·  HOLD  [SHIFT|RB]  ON THE FUR  ·  DON'T LET GO WHEN IT TURNS", 8f);
                    GameEvents.RaiseSubtitle(Wrath.Act4.Act4Director.AngelName, "Look at me. LOOK AT ME, little pilgrim.", 8f);
                });
                Add("22_act4_pause", 1.6f, () => Find<Wrath.Act4.Act4Director>().SetPaused(true));
                return;
            }
            if (set == "act4end")
            {
                // o fim inteiro, de ponta a ponta: QTE no braço erguido → salto → cravar → barra cheia → buraco negro → epílogo
                Wrath.Act4.SwordImpaleQTE Qte() => Wrath.Act4.SwordImpaleQTE.Instance;
                steps.Add(new Step { shot = "25_act4_qte", wait = 20f, until = () => Qte() != null && Qte().Current == Wrath.Act4.SwordImpaleQTE.Stage.Window && Qte().Window01 < 0.75f });
                steps.Add(new Step { shot = "26_act4_mash", wait = 8f, act = () => Call(Qte(), "StartLeap"),
                    until = () => Qte().Current == Wrath.Act4.SwordImpaleQTE.Stage.Mash && Qte().Mash01 > 0.05f });
                Add("27_act4_ending_a", 2.4f, () => typeof(Wrath.Act4.SwordImpaleQTE).GetProperty("Mash01").GetSetMethod(true).Invoke(Qte(), new object[] { 1.5f }));
                Add("28_act4_ending_b", 5f, null);
                Add("29_act4_ending_c", 4.6f, null);
                Add("29b_epilogue_wake", 9f, null);
                return;
            }
            if (set == "act4atk" || set == "act4hold" || set == "act4arm")
            {
                BuildAct4Sim(Add);
                return;
            }
            if (set == "act4b")
            {
                Add("23_act4_impale", 5f, null);
                Add("24_act4_impale_b", 2.5f, null);
                return;
            }
            if (set == "epilogue")
            {
                Add("30_credits_a", 7f, null);
                Add("31_credits_b", 1.2f, () => SetField(Find<Wrath.Epilogue.CreditsRoll>(), "time", 0.16f * Find<Wrath.Epilogue.CreditsRoll>().duration));
                Add("32_credits_c", 1.2f, () => SetField(Find<Wrath.Epilogue.CreditsRoll>(), "time", 0.55f * Find<Wrath.Epilogue.CreditsRoll>().duration));
                Add("33_credits_end", 6f, () => SetField(Find<Wrath.Epilogue.CreditsRoll>(), "time", Find<Wrath.Epilogue.CreditsRoll>().duration));
                Add("34_epilogue_pause", 1.6f, () => Find<Wrath.Epilogue.EpilogueDirector>().SetPaused(true));
                return;
            }

            Add("01_title", 7f, null);
            Add("01b_title_options", 0.8f, () => UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(
                Field<Dictionary<GameObject, Selectable>>(WrathMenu.Instance, "firstItem")[Field<GameObject>(WrathMenu.Instance, "mainScreen")].navigation.selectOnDown.gameObject));
            Add("02_settings", 1.6f, () => WrathMenu.Instance.OpenSettings());
            Add("02b_settings_row", 0.9f, () => FocusOption(0, 4));
            Add("03_settings_controls", 0.9f, () => FocusOption(2, 0));
            Add("03b_settings_audio", 0.9f, () => FocusOption(3, 1));
            Add("03c_settings_game", 0.9f, () => FocusOption(4, 0));
            Add(null, 0.6f, () => WrathMenu.Instance.Back());
            Add("04_hud", 5f, () => Call(Director, "StartFromTitle"));
            Add("05_textboxes", 2.6f, () =>
            {
                GameEvents.RaiseBigMessage("CIRCLE I", "LIMBO");
                GameEvents.RaiseSubtitle(VoiceLines.Guide, "Wake, pilgrim. You were not made to sleep here.", 12f);
                if (WrathPlayer.Instance != null) SwordTutorial.Show(WrathPlayer.Instance);
            });
            Add("06_combat", 2.2f, () =>
            {
                var s = StyleMeter.Instance;
                if (s != null) { s.AddStyle("SLASH", 220); s.AddStyle("PARRY", 260); s.AddStyle("AIR COMBO", 320); }
                WrathHUD.Instance?.ShowBossBar("THE FIRST FALLEN", () => 0.64f, () => false);
                var p = WrathPlayer.Instance;
                if (p != null) p.Health.TakeDamage(new DamageInfo(34f, p.Center, Vector3.forward, DamageType.Melee, null, false));
            });
            Add("07_pause", 1.8f, () => Director.SetPaused(true));
            Add("08_death", 9f, () =>
            {
                var d = Director;
                d.SetPaused(false);
                WrathHUD.Instance.ShowDeath(new DeathContext { act = DeathAct.Arena, cause = DeathCause.Feathers, deaths = 3 }, d);
            });
            Add("08b_death_choice", 7f, null);
            Add("09_end", 2.4f, () =>
            {
                WrathHUD.Instance.HideDeath();
                WrathHUD.Instance.ShowEnd(754f, 87, 48210, 4, 312f);
            });
        }

        // =====================================================================
        // Captura
        // =====================================================================

        struct CanvasState
        {
            public Canvas canvas;
            public CanvasScaler scaler;
            public CanvasScaler.ScaleMode mode;
            public float factor;
            public List<(Transform t, int layer)> layers;
        }

        static Camera SceneCamera()
        {
            Camera best = null;
            foreach (var c in Camera.allCameras)
            {
                if (c.targetTexture != null || !c.isActiveAndEnabled) continue;
                var data = c.GetUniversalAdditionalCameraData();
                if (data != null && data.renderType != CameraRenderType.Base) continue;
                if (best == null || c.depth > best.depth) best = c;
            }
            return best;
        }

        static Color32[] Read(RenderTexture rt, Texture2D tex)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
            tex.Apply(false, false);
            RenderTexture.active = prev;
            return tex.GetPixels32();
        }

        static void Capture(string name)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

            // 1) cena, como o jogador vê (pós-processamento, escala de render)
            Color32[] scene;
            var cam = SceneCamera();
            if (cam != null)
            {
                var prev = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prev;
                scene = Read(rt, tex);
            }
            else scene = new Color32[W * H];

            // 2) UI: canvases Overlay viram Screen Space - Camera numa câmera só de UI, por um instante
            var uiGo = new GameObject("[UICaptureCam]");
            var ui = uiGo.AddComponent<Camera>();
            ui.enabled = false;
            ui.cullingMask = 1 << UILayer;
            ui.clearFlags = CameraClearFlags.SolidColor;
            ui.nearClipPlane = 0.01f;
            ui.farClipPlane = 50f;
            ui.allowHDR = false;
            ui.allowMSAA = false;
            var uiData = ui.GetUniversalAdditionalCameraData();
            uiData.renderPostProcessing = false;
            uiData.renderShadows = false;
            uiData.antialiasing = AntialiasingMode.None;

            var changed = new List<CanvasState>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || !c.enabled || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                var st = new CanvasState { canvas = c, scaler = c.GetComponent<CanvasScaler>(), layers = new List<(Transform, int)>() };
                foreach (var t in c.GetComponentsInChildren<Transform>(true)) { st.layers.Add((t, t.gameObject.layer)); t.gameObject.layer = UILayer; }
                if (st.scaler != null)
                {
                    st.mode = st.scaler.uiScaleMode;
                    st.factor = st.scaler.scaleFactor;
                    st.scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    st.scaler.scaleFactor = W / 1920f;
                }
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = ui;
                c.planeDistance = 1f;
                changed.Add(st);
            }
            Canvas.ForceUpdateCanvases();

            var urp = UniversalRenderPipeline.asset;
            float scale = urp != null ? urp.renderScale : 1f;
            if (urp != null) urp.renderScale = 1f;   // a UI de verdade não pixeliza
            ui.targetTexture = rt;
            ui.backgroundColor = Color.black;
            ui.Render();
            var overBlack = Read(rt, tex);
            ui.backgroundColor = Color.white;
            ui.Render();
            var overWhite = Read(rt, tex);
            ui.targetTexture = null;
            if (urp != null) urp.renderScale = scale;

            foreach (var st in changed)
            {
                if (st.canvas == null) continue;
                st.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                st.canvas.worldCamera = null;
                if (st.scaler != null) { st.scaler.uiScaleMode = st.mode; st.scaler.scaleFactor = st.factor; }
                foreach (var (t, layer) in st.layers) if (t != null) t.gameObject.layer = layer;
            }
            Canvas.ForceUpdateCanvases();
            UnityEngine.Object.DestroyImmediate(uiGo);
            RenderTexture.ReleaseTemporary(rt);

            // 3) composição em espaço linear: Final = K + (Wt - K) * Cena
            var lin = new float[256];
            for (int i = 0; i < 256; i++) lin[i] = Mathf.GammaToLinearSpace(i / 255f);
            var outPx = new Color32[W * H];
            for (int i = 0; i < outPx.Length; i++)
            {
                Color32 k = overBlack[i], w = overWhite[i], s = scene[i];
                outPx[i] = new Color32(Mix(lin, k.r, w.r, s.r), Mix(lin, k.g, w.g, s.g), Mix(lin, k.b, w.b, s.b), 255);
            }
            tex.SetPixels32(outPx);
            tex.Apply(false, false);
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[UICapture] saved " + name);
        }

        static byte Mix(float[] lin, byte k, byte w, byte s)
        {
            float kl = lin[k], m = Mathf.Clamp01(lin[w] - kl);
            float v = Mathf.Clamp01(kl + m * lin[s]);
            return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(v) * 255f), 0, 255);
        }
    }
}
