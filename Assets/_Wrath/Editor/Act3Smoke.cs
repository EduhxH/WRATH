using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using Wrath.Act3;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.EditorTools
{
    /// <summary>
    /// TEMPORÁRIO: teste automático do Ato 3 em batch mode (sem janela). Fases (-smokePhases A,B,D,C):
    ///  A: sem input, dificuldade do save (tropeça, é condenado, o anjo pega).
    ///  B: bot com controle virtual, PENITENT, seed 666 (só reage ao que já foi telegrafado há 0,2 s).
    ///  D: bot, PENITENT, seed 1234, sem a queda.
    ///  C: módulo 31 em god mode (Up is Down, templo, luz branca).
    /// Salva PNGs da câmera (frente, olhando para trás e uma vista de cima/de lado) e um log em -smokeOut.
    /// </summary>
    public static class Act3Smoke
    {
        struct Phase
        {
            public char id;
            public bool bot, god, skipIntro;
            public int startChunk, seed, difficulty;   // difficulty -1 = a do save
            public float timeout;
        }

        static readonly Dictionary<char, Phase> Table = new Dictionary<char, Phase>
        {
            { 'A', new Phase { id = 'A', startChunk = -1, seed = 666, difficulty = -1, timeout = 75f } },
            { 'B', new Phase { id = 'B', bot = true, startChunk = -1, seed = 666, difficulty = 1, timeout = 120f } },
            { 'D', new Phase { id = 'D', bot = true, skipIntro = true, startChunk = -1, seed = 1234, difficulty = 1, timeout = 120f } },
            { 'C', new Phase { id = 'C', bot = true, god = true, startChunk = 31, seed = 666, difficulty = -1, timeout = 40f } },
        };

        const int W = 960, H = 540;
        static string outDir;
        static readonly List<Phase> plan = new List<Phase>();
        static int planIndex = -1;
        static Phase cur;
        static bool waitingPlay, waitingStop, hooked;
        static double hardStart, waitSince;
        static float phaseT0 = -1f, nextLog, nextShot, nextLookBack, nextOverview;
        static int shotIndex, originalDifficulty, originalSeed;
        const int Fwd = 0, Back = 1, Over = 2;   // vista da captura: câmera do jogador, virada para trás, de fora (alta, à direita)
        static readonly List<(float at, string name, int view, bool ui, bool realtime)> pending = new List<(float, string, int, bool, bool)>();
        static readonly HashSet<string> once = new HashSet<string>();
        static readonly Dictionary<SummonedObstacle, float> seenAt = new Dictionary<SummonedObstacle, float>();
        static float landedAt = -1f, deathReal = -1f, exitAt = -1f;
        static int stumbles, nearMisses, vaults, slides, telegraphs, emerges, errors;
        static bool reachedExit, skipEnding;
        static Gamepad pad;
        static readonly List<InputDevice> disabled = new List<InputDevice>();
        static InputSettings.BackgroundBehavior prevBackground;
        static InputSettings.EditorInputBehaviorInPlayMode prevEditorInput;
        // bot
        static float botRowZ = float.MinValue, jumpedAt = float.MinValue, slideStartZ;
        static int jumpHold, jumps;

        public static void Run()
        {
            outDir = Arg("-smokeOut") ?? Path.GetFullPath("Temp/Act3Smoke");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(LogPath, "Act3Smoke " + DateTime.Now + "\n");
            Application.logMessageReceived += OnUnityLog;
            hardStart = EditorApplication.timeSinceStartup;
            foreach (var part in (Arg("-smokePhases") ?? "A,B,C").Split(','))
                if (part.Length > 0 && Table.TryGetValue(char.ToUpperInvariant(part.Trim()[0]), out var ph)) plan.Add(ph);
            try
            {
                if (!File.Exists(Act3Director.ScenePath) || Arg("-smokeRebuild") != null) Act3SceneBuilder.CreateScene();
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != Act3Director.ScenePath)
                    EditorSceneManager.OpenScene(Act3Director.ScenePath, OpenSceneMode.Single);
                Log("scene: " + Act3Director.ScenePath + "  buildIndex=" + UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(Act3Director.ScenePath));
                var s = InputSystem.settings;
                prevBackground = s.backgroundBehavior;
                prevEditorInput = s.editorInputBehaviorInPlayMode;
                s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                originalDifficulty = GameSettings.Current.difficulty;
                var director = UnityEngine.Object.FindAnyObjectByType<Act3Director>();
                originalSeed = director != null ? director.seed : 666;
                string devices = "";
                foreach (var d in InputSystem.devices) devices += d.name + "(" + d.GetType().Name + (d.enabled ? "" : ",off") + ") ";
                Log("devices: " + devices + " | saved difficulty=" + originalDifficulty);
            }
            catch (Exception e)
            {
                Log("SETUP FAILED " + e);
                EditorApplication.Exit(3);
                return;
            }
            EditorApplication.update += Tick;
            NextPhase();
        }

        static string LogPath => Path.Combine(outDir, "smoke_log.txt");

        static void Log(string line)
        {
            string t = phaseT0 >= 0f && EditorApplication.isPlaying ? (Time.time - phaseT0).ToString("00.00") : "--.--";
            File.AppendAllText(LogPath, "[" + (planIndex >= 0 && planIndex < plan.Count ? cur.id : '-') + " " + t + "] " + line + "\n");
        }

        static void OnUnityLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            if (type == LogType.Warning && errors > 40) return;
            if (type != LogType.Warning) errors++;
            string first = stack != null ? stack.Split('\n')[0] : "";
            Log(type.ToString().ToUpper() + ": " + msg + (type == LogType.Warning ? "" : "  @ " + first));
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == name) return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "";
            return null;
        }

        // =====================================================================
        // Fases
        // =====================================================================

        static void NextPhase()
        {
            planIndex++;
            while (planIndex < plan.Count && plan[planIndex].id == 'C' && skipEnding) planIndex++;
            if (planIndex >= plan.Count) { Finish(0); return; }
            cur = plan[planIndex];
            hooked = false;
            phaseT0 = -1f;
            pending.Clear();
            once.Clear();
            seenAt.Clear();
            landedAt = deathReal = exitAt = -1f;
            reachedExit = false;
            botRowZ = jumpedAt = float.MinValue;
            stumbles = nearMisses = vaults = slides = telegraphs = emerges = jumps = 0;
            GameSettings.Current.difficulty = cur.difficulty >= 0 ? cur.difficulty : originalDifficulty;
            var director = UnityEngine.Object.FindAnyObjectByType<Act3Director>();
            if (director != null)
            {
                director.debugStartChunk = cur.startChunk;
                director.skipIntro = cur.skipIntro;
                director.seed = cur.seed;
                EditorUtility.SetDirty(director);
            }
            Log(string.Format("=== phase {0}: bot={1} god={2} start={3} seed={4} difficulty={5} skipIntro={6}",
                cur.id, cur.bot, cur.god, cur.startChunk, cur.seed, GameSettings.Current.difficulty, cur.skipIntro));
            waitingPlay = true;
            waitSince = EditorApplication.timeSinceStartup;
            EditorApplication.EnterPlaymode();
        }

        static void EndPhase()
        {
            Log(string.Format("phase end: stumbles={0} nearMisses={1} vaults={2} jumps={3} slides={4} telegraphs={5} emerges={6} reachedExit={7}",
                stumbles, nearMisses, vaults, jumps, slides, telegraphs, emerges, reachedExit));
            if (cur.bot && reachedExit) skipEnding = true;
            if (pad != null) SendPad(Vector2.zero, false, false);
            SummonedObstacle.Emerged -= OnEmerged;
            GameEvents.PlayerDied -= OnDied;
            waitingStop = true;
            EditorApplication.ExitPlaymode();
        }

        static void Finish(int code)
        {
            var s = InputSystem.settings;
            s.backgroundBehavior = prevBackground;
            s.editorInputBehaviorInPlayMode = prevEditorInput;
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            foreach (var d in disabled) if (d.added) InputSystem.EnableDevice(d);
            GameSettings.Current.difficulty = originalDifficulty;
            var director = UnityEngine.Object.FindAnyObjectByType<Act3Director>();
            if (director != null)
            {
                director.debugStartChunk = -1;
                director.skipIntro = false;
                director.seed = originalSeed;
            }
            Log("FINISH code=" + code + " errors=" + errors);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup - hardStart > 900) { Log("HARD TIMEOUT"); Finish(2); return; }
            if (waitingStop)
            {
                if (EditorApplication.isPlaying) return;
                waitingStop = false;
                NextPhase();
                return;
            }
            if (waitingPlay)
            {
                if (!EditorApplication.isPlaying)
                {
                    if (EditorApplication.timeSinceStartup - waitSince > 90) { Log("PLAY MODE NEVER STARTED"); Finish(4); }
                    return;
                }
                waitingPlay = false;
            }
            if (!EditorApplication.isPlaying) return;

            var runner = ChaseRunner.Instance;
            var player = WrathPlayer.Instance;
            var spawner = UnityEngine.Object.FindAnyObjectByType<ChunkSpawner>();
            var angel = UnityEngine.Object.FindAnyObjectByType<BossPursuitAI>();
            if (runner == null || player == null || spawner == null || runner.Tuning == null) return;
            if (!hooked) Hook(runner, player, angel);
            float t = Time.time - phaseT0;
            Vector3 p = player.transform.position;

            if (cur.god) player.Health.GodMode = true;

            if (t >= nextLog)
            {
                nextLog = t + 1f;
                int live = 0;
                foreach (var c in spawner.Active) foreach (var o in c.obstacles) if (o != null && o.IsLive) live++;
                Vector3 ap = angel != null ? angel.transform.position : Vector3.zero;
                Log(string.Format("z={0:0.0} x={1:0.00} y={2:0.00} v={3:0.0} base={4:0.0} hp={5:0} danger={6:0.00} doomed={7} angel={8} gap={9:0.0} adz={10:0.0} ax={11:0.0} asm=+{12:0} collapse=-{13:0} chunks={14} live={15} grav={16:0.00}",
                    p.z, p.x, p.y, runner.ForwardSpeed, runner.BaseSpeed, player.Health.Health, runner.Danger, runner.Doomed,
                    angel != null ? angel.State.ToString() : "-", angel != null ? angel.Gap : -1f, ap.z - p.z, ap.x,
                    float.IsInfinity(spawner.AssemblyFront) ? -1f : spawner.AssemblyFront - p.z,
                    float.IsInfinity(spawner.CollapseZ) ? -1f : p.z - spawner.CollapseZ,
                    spawner.Active.Count, live, player.Motor.GravityScale));
            }

            if (landedAt < 0f && runner.Running)
            {
                landedAt = t;
                Schedule(t + 0.2f, "landing"); Schedule(t + 1.0f, "run"); Schedule(t + 1.05f, "run", Over);
                Log("RUNNING x=" + p.x.ToString("0.00"));
            }
            if (runner.Caught && once.Add("caught")) { Schedule(t + 0.25f, "caught"); Schedule(t + 0.4f, "caught", Over); Schedule(t + 0.6f, "caught2"); Log("CAUGHT"); }
            float doorZ = spawner.DoorZ;
            if (p.z > doorZ - 70f && once.Add("temple_far")) { Schedule(t + 0.1f, "temple_far"); Schedule(t + 0.15f, "temple_far", Over); }
            if (p.z > doorZ - 50f && once.Add("updown")) Schedule(t + 0.8f, "updown");
            if (p.z > doorZ - 20f && once.Add("door")) { Schedule(t + 0.2f, "temple_door"); Schedule(t + 0.25f, "temple_door", Over); }
            if (p.z > doorZ + 0.6f && exitAt < 0f)
            {
                exitAt = t;
                reachedExit = true;
                Log("EXIT passed");
                Schedule(t + 0.5f, "light1"); Schedule(t + 1.5f, "light2"); Schedule(t + 2.7f, "light3");
                Schedule(t + 5.4f, "act4", Fwd, true);
            }
            if (Act3Director.PendingCheckpoint >= 0 && once.Add("seal" + Act3Director.PendingCheckpoint))
            { Log("SEAL checkpoint=" + Act3Director.PendingCheckpoint); Schedule(t + 0.15f, "seal_" + Act3Director.PendingCheckpoint); }

            if (landedAt >= 0f && deathReal < 0f && exitAt < 0f)
            {
                if (t >= nextShot) { nextShot = t + (cur.bot ? 4f : 2.5f); Schedule(t, "p"); }
                if (t >= nextLookBack) { nextLookBack = t + (cur.bot ? 8f : 4f); Schedule(t, "back", Back); }
                if (t >= nextOverview) { nextOverview = t + (cur.bot ? 7f : 5f); Schedule(t + 0.05f, "over", Over); }
            }
            else if (landedAt < 0f && once.Add("fall")) { Schedule(t + 0.5f, "fall1"); Schedule(t + 1.6f, "fall2"); Schedule(t + 2.6f, "fall3"); }

            if (cur.bot && runner.Running && !runner.Caught && deathReal < 0f && exitAt < 0f) Bot(runner, player, spawner);

            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var s = pending[i];
                bool due = s.realtime ? Time.realtimeSinceStartup >= s.at : t >= s.at;
                if (!due) continue;
                pending.RemoveAt(i);
                Capture(player, s.name, s.view, s.ui);
            }

            bool deadDone = deathReal >= 0f && Time.realtimeSinceStartup > deathReal + 2.6f;
            bool exitDone = exitAt >= 0f && t > exitAt + 6.2f;
            bool timeout = t > cur.timeout;
            if (deadDone || exitDone || timeout)
            {
                if (timeout) Log("phase timeout");
                EndPhase();
            }
        }

        static string Diag(ChaseRunner runner)
        {
            var g = Gamepad.current;
            return string.Format("h={0:0.00} sliding={1} grounded={2} slideHeld={3} pad={4} east={5}",
                runner.Height, runner.Motor.IsSliding, runner.Motor.IsGrounded, WrathInput.SlideHeld,
                g != null ? g.name : "null", g != null && g.buttonEast.isPressed);
        }

        static void Hook(ChaseRunner runner, WrathPlayer player, BossPursuitAI angel)
        {
            hooked = true;
            phaseT0 = Time.time;
            nextLog = 0f; nextShot = 0f; nextLookBack = 0f; nextOverview = 0f;
            var cam = player.Camera != null ? player.Camera.Cam : null;
            if (cam != null) cam.aspect = W / (float)H;
            Log("hooked: screen " + Screen.width + "x" + Screen.height + " difficulty=" + Difficulty.Level + " autoVault=" + ChaseTuning.AutoVault);
            runner.Stumbled += (o, doomed) =>
            {
                stumbles++;
                string ob = "?";
                if (o != null)
                {
                    var b = o.WorldBounds;
                    ob = o.kind + " x=" + o.transform.position.x.ToString("0.0") + " z=" + o.NearZ.ToString("0.0") + " y=[" + b.min.y.ToString("0.00") + "," + b.max.y.ToString("0.00") + "] " + o.State;
                }
                Log("STUMBLE " + ob + " doomed=" + doomed + " hp=" + player.Health.Health.ToString("0") + " feetY=" + player.transform.position.y.ToString("0.00") + " " + Diag(runner));
                if (stumbles <= 2) Schedule(Time.time - phaseT0 + 0.08f, "stumble" + stumbles);
            };
            runner.NearMissed += o => { nearMisses++; Log("NEAR MISS " + (o != null ? o.kind.ToString() : "?")); };
            runner.Vaulted += o =>
            {
                vaults++;
                Log("VAULT " + (o != null ? o.kind.ToString() : "?"));
                if (vaults == 1) Schedule(Time.time - phaseT0 + 0.12f, "vault");
            };
            runner.SlideChanged += on =>
            {
                float z = player.transform.position.z;
                if (on) { slides++; slideStartZ = z; }
                Log((on ? "SLIDE ON z=" : "SLIDE OFF z=") + z.ToString("0.0") + (on ? "" : " len=" + (z - slideStartZ).ToString("0.0")) + " " + Diag(runner));
                if (on && slides == 1) Schedule(Time.time - phaseT0 + 0.15f, "slide");
            };
            var tel = UnityEngine.Object.FindAnyObjectByType<ObstacleTelegraphSystem>();
            if (tel != null)
                tel.Telegraphed += o =>
                {
                    telegraphs++;
                    seenAt[o] = Time.time;
                    float ttr = (o.NearZ - runner.FrontZ) / Mathf.Max(1f, runner.ForwardSpeed);
                    Log("TELEGRAPH " + o.kind + " x=" + o.transform.position.x.ToString("0.0") + " z=" + o.NearZ.ToString("0.0") + " ttr=" + ttr.ToString("0.00") + " tel=" + o.TelegraphTime.ToString("0.00"));
                    if (once.Add("tel_" + o.kind)) Schedule(Time.time - phaseT0 + Mathf.Min(0.45f, o.TelegraphTime * 0.6f), "telegraph_" + o.kind);
                };
            SummonedObstacle.Emerged += OnEmerged;
            if (angel != null)
            {
                angel.Landed += () =>
                {
                    Log("ANGEL LANDED");
                    Schedule(Time.time - phaseT0 + 0.3f, "angel_landed", Back);
                    Schedule(Time.time - phaseT0 + 0.35f, "angel_landed", Over);
                };
                angel.Struck += () => Log("ANGEL STRUCK");
            }
            GameEvents.PlayerDied += OnDied;
        }

        static void OnEmerged(SummonedObstacle o)
        {
            if (!EditorApplication.isPlaying || phaseT0 < 0f) return;
            emerges++;
            if (!seenAt.ContainsKey(o)) seenAt[o] = Time.time;
            if (once.Add("em_" + o.kind)) Schedule(Time.time - phaseT0 + 0.12f, "emerged_" + o.kind);
        }

        static void OnDied()
        {
            if (deathReal >= 0f) return;
            deathReal = Time.realtimeSinceStartup;
            Log("PLAYER DIED");
            pending.Add((Time.realtimeSinceStartup + 1.9f, "death_screen", Fwd, true, true));
            GameEvents.PlayerDied -= OnDied;
            SummonedObstacle.Emerged -= OnEmerged;
        }

        static void Schedule(float at, string name, int view = Fwd, bool ui = false) => pending.Add((at, name, view, ui, false));

        // =====================================================================
        // Bot: só reage ao que já foi telegrafado há 0,2 s
        // =====================================================================

        static void Bot(ChaseRunner runner, WrathPlayer player, ChunkSpawner spawner)
        {
            if (pad == null || !pad.added)
            {
                pad = InputSystem.AddDevice<Gamepad>("Act3Bot");
                // outros controles/joysticks conectados roubariam o Gamepad.current
                foreach (var dev in InputSystem.devices)
                    if (dev != pad && dev.enabled && (dev is Gamepad || dev is Joystick)) { InputSystem.DisableDevice(dev); disabled.Add(dev); Log("disabled device " + dev.name); }
                Log("bot pad added");
            }
            pad.MakeCurrent();
            var tu = runner.Tuning;
            Vector3 p = player.transform.position;
            float front = runner.FrontZ, v = Mathf.Max(runner.ForwardSpeed, 6f);

            // a fileira mais próxima (uma por módulo: tudo até 4 m depois da primeira peça conta como a mesma fileira)
            float rowZ = float.MaxValue;
            foreach (var c in spawner.Active)
                foreach (var o in c.obstacles)
                    if (Relevant(o, p, runner) && o.NearZ < rowZ) rowZ = o.NearZ;

            int curLane = Mathf.Clamp(Mathf.RoundToInt(p.x / tu.laneWidth), -1, 1);
            int best = curLane;
            int[] need = new int[3];   // 0 livre, 1 pular (coluna caída, degrau, buraco), 3 bloqueado (coluna em pé)
            float[] laneNear = { float.MaxValue, float.MaxValue, float.MaxValue };
            bool[] laneHole = new bool[3];
            if (rowZ < float.MaxValue)
            {
                foreach (var c in spawner.Active)
                    foreach (var o in c.obstacles)
                    {
                        if (!Relevant(o, p, runner) || o.NearZ > rowZ + 4f) continue;
                        Bounds b = o.EmergedBounds;
                        int req = o.IsHole || o.IsVaultable ? 1 : 3;
                        for (int l = -1; l <= 1; l++)
                        {
                            float lx = tu.LaneX(l);
                            if (b.min.x >= lx + 0.55f || b.max.x <= lx - 0.55f) continue;
                            need[l + 1] = Mathf.Max(need[l + 1], req);
                            if (o.NearZ < laneNear[l + 1]) { laneNear[l + 1] = o.NearZ; laneHole[l + 1] = o.IsHole; }
                        }
                    }
                float bestCost = float.MaxValue;
                for (int l = -1; l <= 1; l++)
                {
                    float cost = (need[l + 1] == 0 ? 0f : need[l + 1] == 3 ? 100f : 1f) + Mathf.Abs(l - curLane) * 0.6f;
                    if (cost < bestCost) { bestCost = cost; best = l; }
                }
                if (Mathf.Abs(rowZ - botRowZ) > 0.6f)
                {
                    botRowZ = rowZ;
                    Log(string.Format("BOT row z={0:0.0} d={1:0.0} lanes[{2},{3},{4}] cur={5} -> {6}", rowZ, rowZ - front, need[0], need[1], need[2], curLane, best));
                }
            }

            float targetX = tu.LaneX(best);
            float dx = targetX - p.x;
            float stick = Mathf.Abs(dx) < 0.12f ? 0f : Mathf.Clamp(dx * 1.4f, -1f, 1f);
            bool south = false;
            if (jumpHold > 0) { jumpHold--; south = true; }
            else if (need[best + 1] == 1 && Mathf.Abs(jumpedAt - laneNear[best + 1]) > 0.3f && Mathf.Abs(dx) < 0.7f && player.Motor.IsGrounded)
            {
                // buraco: pula na beirada (o salto cobre ~8 m, o buraco tem 4); coluna caída / degrau: um pouco antes
                float d = laneNear[best + 1] - front;
                float early = laneHole[best + 1] ? 1.4f : Mathf.Max(2.4f, v * 0.2f);
                if (d < early && d > -0.3f)
                {
                    jumpedAt = laneNear[best + 1];
                    jumpHold = 2;
                    jumps++;
                    south = true;
                    Log("BOT jump d=" + d.ToString("0.0") + (laneHole[best + 1] ? " (hole)" : ""));
                }
            }
            SendPad(new Vector2(stick, 0f), south, false);
        }

        static bool Relevant(SummonedObstacle o, Vector3 p, ChaseRunner runner)
        {
            if (o == null || !o.gameObject.activeInHierarchy || o.Vaulted) return false;
            if (o.State == ObstacleState.Dormant || o.State == ObstacleState.Broken) return false;
            if (!seenAt.TryGetValue(o, out float seen) || Time.time - seen < 0.2f) return false;
            return o.FarZ > p.z - runner.Radius - 0.05f;
        }

        static void SendPad(Vector2 stick, bool south, bool east)
        {
            if (pad == null || !pad.added) return;
            var st = new GamepadState { leftStick = stick };
            if (south) st = st.WithButton(GamepadButton.South);
            if (east) st = st.WithButton(GamepadButton.East);
            InputSystem.QueueStateEvent(pad, st);
        }

        // =====================================================================
        // Captura (câmera do jogador num RenderTexture; UI opcional via Screen Space Camera)
        // =====================================================================

        static void Capture(WrathPlayer player, string name, int view, bool ui)
        {
            var cam = player.Camera != null ? player.Camera.Cam : null;
            if (cam == null) return;
            string file = string.Format("{0}{1:00}_{2}{3}.png", char.ToLowerInvariant(cur.id), ++shotIndex, name,
                view == Back ? "_back" : view == Over ? "_over" : "");
            try
            {
                var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var tr = cam.transform;
                Quaternion rot = tr.rotation;
                Vector3 pos = tr.position;
                if (view == Back) tr.rotation = Quaternion.LookRotation(new Vector3(0f, -0.08f, -1f));
                else if (view == Over)
                {
                    // de fora: alto, à direita e atrás (mostra o anjo, o caminho se montando lá na frente e as ruínas)
                    Vector3 f = player.transform.position;
                    tr.position = f + new Vector3(11f, 7f, -22f);
                    tr.rotation = Quaternion.LookRotation(f + new Vector3(0f, 1f, 10f) - tr.position);
                }
                var canvases = new List<(Canvas c, RenderMode m, Camera wc, float pd)>();
                if (ui)
                {
                    foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>())
                    {
                        if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay || !c.enabled) continue;
                        canvases.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = cam;
                        c.planeDistance = cam.nearClipPlane + 0.05f + 0.001f * (200 - c.sortingOrder);
                    }
                    Canvas.ForceUpdateCanvases();
                }
                cam.aspect = W / (float)H;
                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
                else
                {
                    var prev = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = prev;
                }
                tr.SetPositionAndRotation(pos, rot);
                foreach (var (c, m, wc, pd) in canvases)
                {
                    c.renderMode = m;
                    c.worldCamera = wc;
                    c.planeDistance = pd;
                }
                var active = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = active;
                File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                RenderTexture.ReleaseTemporary(rt);
                Log("SHOT " + file);
            }
            catch (Exception e)
            {
                Log("SHOT FAILED " + file + ": " + e.Message);
            }
        }
    }
}
