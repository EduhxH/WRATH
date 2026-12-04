using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;

namespace Wrath.Act3
{
    /// <summary>
    /// O Anjo Corrompido perseguindo o jogador pelo caminho (modelo e poses do AngelVisual, escala 0,62).
    /// Rubber band (controlador proporcional com limite de frenagem), na posição lógica PursuitZ:
    ///   G(d) = lerp(11, 4,5, d) × escala da dificuldade     (0 quando "preso" ou "condenado")
    ///   v = v_base + K·(gap − G),  limitada a [0,5; 1,75]·v_base e a v_jogador + √(2·a·(gap − G)),  aceleração ≤ 28 m/s²
    /// Fica colado atrás (a pressão vem dele, não do chão) e só alcança (gap &lt; 1,8 m) quando o jogador está preso ou
    /// condenado: um erro só nunca mata. O caminho desmorona logo atrás dele.
    /// De tempos em tempos passa voando pelo lado, por fora do caminho, e chega a ficar à frente do jogador no canto da
    /// tela (a posição lógica não muda: é só o corpo). Quebra os obstáculos por onde passa e faz o gesto de invocação.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class BossPursuitAI : MonoBehaviour
    {
        public enum Mode { Hidden, Diving, Chase, Repelled, Catching, Holding }

        public AngelVisual visual;

        public Mode State { get; private set; } = Mode.Hidden;
        public float Gap { get; private set; } = 99f;
        public float Speed { get; private set; }
        /// <summary>z lógico da perseguição (o rubber band e o desmoronamento usam este, não o corpo).</summary>
        public float PursuitZ { get; private set; }
        /// <summary>Proximidade para HUD e som: 1 − gap/16.</summary>
        public float Closeness => State == Mode.Hidden || State == Mode.Diving ? 0f : Mathf.Clamp01(1f - Gap / 16f);
        public bool Visible => State != Mode.Hidden;
        /// <summary>Já está perseguindo (o caminho atrás dele desmorona).</summary>
        public bool Pursuing => State == Mode.Chase || State == Mode.Repelled || State == Mode.Catching || State == Mode.Holding;
        /// <summary>Passando pelo lado (0..1).</summary>
        public float Flank { get; private set; }

        public event Action Landed;
        public event Action Struck;

        ChaseTuning tuning;
        ChaseRunner runner;
        ChunkSpawner spawner;
        Light glow;
        float x, xVel;
        float smashTimer;
        float modeUntil;
        float castUntil;
        float flankTimer, flankT = -1f;
        int flankSide = 1;
        bool initialized;

        class Streak
        {
            public LineRenderer line;
            public Vector3 from, ctrl, to, normal;
            public float t;
            public bool arrived;
        }

        const int StreakPoints = 12;
        readonly List<Streak> streaks = new List<Streak>();
        Transform streakRoot;
        static readonly Color StreakColor = new Color(1f, 0.16f, 0.09f, 1f);

        public void Init(ChaseTuning t, ChaseRunner r, ChunkSpawner s)
        {
            tuning = t;
            runner = r;
            spawner = s;
            if (visual == null) visual = GetComponentInChildren<AngelVisual>(true);
            if (visual == null)
            {
                var go = new GameObject("Visual");
                go.transform.SetParent(transform, false);
                visual = go.AddComponent<AngelVisual>();
            }
            visual.transform.localScale = Vector3.one * t.angelScale;
            visual.EnsureBuilt();
            // a luz vermelha dele no mármore branco: dá para sentir que ele está perto sem olhar para trás
            if (glow == null) glow = AngelFX.PointLight(transform, new Vector3(0f, 0.6f, 0f), new Color(1f, 0.18f, 0.12f), 18f, 2f);
            streakRoot = new GameObject("[AngelStreaks]").transform;
            flankTimer = t.flankInterval;
            initialized = true;
            Hide();
        }

        public void Hide()
        {
            State = Mode.Hidden;
            if (visual != null) visual.gameObject.SetActive(false);
            if (glow != null) glow.enabled = false;
        }

        void Show()
        {
            if (visual == null) return;
            visual.gameObject.SetActive(true);
            visual.SetCorrupted();
            if (glow != null) glow.enabled = true;
        }

        // =====================================================================
        // Entradas em cena
        // =====================================================================

        /// <summary>Apresentação: o anjo mergulha do céu, pousa atrás do jogador e grita.</summary>
        public void Dive(Vector3 from, Vector3 to, float duration) => StartCoroutine(DiveRoutine(from, to, duration));

        IEnumerator DiveRoutine(Vector3 from, Vector3 to, float duration)
        {
            State = Mode.Diving;
            Show();
            visual.SetPose(AngelVisual.Pose.Dash, 20f);
            visual.SetFireBoost(1.5f);
            Quaternion down = Quaternion.LookRotation((to - from).normalized, Vector3.forward);
            transform.SetPositionAndRotation(from, down);
            ChaseAudio.At(ChaseSfx.Scream, Vector3.Lerp(from, to, 0.5f), 1f, 0.9f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                transform.position = Vector3.Lerp(from, to, k * k);   // acelera na queda
                transform.rotation = Quaternion.Slerp(down, Quaternion.identity, Mathf.Clamp01((k - 0.65f) / 0.35f));
                AngelFX.Burst(visual.ChestPosition, Vector3.up, 2, visual.Palette.Fire, 2f, 6f, 0.5f, 0.1f, 0.3f, 0.2f, 0.5f, 0.6f);
                yield return null;
            }
            transform.SetPositionAndRotation(to, Quaternion.identity);
            x = to.x;
            PursuitZ = to.z;
            LandImpact(to);
            State = Mode.Chase;
            Speed = runner != null ? runner.BaseSpeed : 14f;
            Landed?.Invoke();
        }

        void LandImpact(Vector3 at)
        {
            Vector3 floor = new Vector3(at.x, 0.05f, at.z);
            var pal = visual.Palette;
            AngelFX.RingBurst(floor, 1.5f, 70, pal.Glow, 1.5f, 9f, 0.25f, 0.6f);
            AngelFX.Flash(at, 3f, pal.Core, 0.3f, 12f);
            Gore.GoreSystem.Dust(floor, 2.5f);
            ChaseFx.Shards(floor, Vector3.up, 24, 9f, TempleKit.ShardColor, 0.2f, new Vector3(1.5f, 0f, 1.5f));
            ChaseFx.Dust(floor, Vector3.up, 28, TempleKit.DustColor, 5f, 1f, 1.1f);
            ChaseAudio.At(ChaseSfx.Thud, at, 1f, 0.55f);
            ChaseAudio.At(ChaseSfx.Scream, at, 1f, 1f);
            if (runner != null)
            {
                float d = Vector3.Distance(at, runner.transform.position);
                runner.AddTrauma(0.6f * Mathf.Clamp01(1f - d / 40f));
            }
            visual.Flash(0.2f);
        }

        /// <summary>Começa já perseguindo (recomeço no selo do checkpoint).</summary>
        public void Appear(Vector3 at)
        {
            Show();
            transform.SetPositionAndRotation(at, Quaternion.identity);
            x = at.x;
            PursuitZ = at.z;
            State = Mode.Chase;
            Speed = runner != null ? runner.BaseSpeed : 14f;
            visual.SetPose(AngelVisual.Pose.Dash, 10f);
            AngelFX.Flash(at, 2.5f, visual.Palette.Glow, 0.3f, 8f);
        }

        /// <summary>Selo: o anjo recua por um instante.</summary>
        public void Repel()
        {
            if (State != Mode.Chase && State != Mode.Repelled) return;
            State = Mode.Repelled;
            modeUntil = Time.time + 1.4f;
            visual.SetPose(AngelVisual.Pose.Stagger, 18f);
            visual.Flash(0.25f);
            AngelFX.Burst(visual.ChestPosition, Vector3.back, 30, AngelPalette.Holy.Glow, 3f, 10f);
            ChaseAudio.At(ChaseSfx.Scream, transform.position, 0.8f, 1.25f);
        }

        /// <summary>O jogador entrou no templo: o anjo para antes da escadaria e grita.</summary>
        public void StopAt(float z)
        {
            if (State == Mode.Hidden) return;
            State = Mode.Holding;
            StopAllCoroutines();
            flankT = -1f;
            PursuitZ = Mathf.Min(PursuitZ, z);
            transform.SetPositionAndRotation(new Vector3(transform.position.x * 0.5f, tuning.angelHeight + 1f, Mathf.Min(transform.position.z, z)), Quaternion.identity);
            visual.SetPose(AngelVisual.Pose.WingsSpread, 8f);
            ChaseAudio.At(ChaseSfx.Scream, transform.position, 1f, 0.8f);
        }

        // =====================================================================
        // Loop
        // =====================================================================

        void Update()
        {
            if (!initialized) return;
            float dt = Time.deltaTime;
            TickStreaks(dt);
            if (dt <= 0f || State == Mode.Hidden) return;

            switch (State)
            {
                case Mode.Chase:
                case Mode.Repelled:
                    if (State == Mode.Repelled && Time.time > modeUntil)
                    {
                        State = Mode.Chase;
                        visual.SetPose(AngelVisual.Pose.Dash, 10f);
                    }
                    TickChase(dt);
                    Smash(dt);
                    break;
                case Mode.Holding:
                    transform.position += Vector3.up * Mathf.Sin(Time.time * 2f) * 0.1f * dt;
                    break;
            }

            if (castUntil > 0f && Time.time > castUntil && State == Mode.Chase)
            {
                castUntil = 0f;
                visual.SetPose(AngelVisual.Pose.Dash, 10f);
            }

            float c = Closeness;
            visual.SetHaloBoost(c);
            visual.SetFireBoost(0.5f + c);
            if (glow != null) glow.intensity = 2f + 4f * c;
        }

        void TickChase(float dt)
        {
            if (runner == null) return;
            Vector3 p = runner.transform.position;
            float vRef = Mathf.Max(1f, runner.BaseSpeed);
            float vPlayer = Mathf.Max(0f, runner.ForwardSpeed);
            bool canCatch = runner.Doomed || runner.IsStuck;
            float G = canCatch ? 0f : tuning.GapTarget(runner.Danger) + (State == Mode.Repelled ? 8f : 0f);

            float z = PursuitZ;
            Gap = p.z - z;
            float target = vRef + tuning.BandGain * (Gap - G);
            target = Mathf.Clamp(target, tuning.angelMinSpeed * vRef, tuning.angelMaxSpeed * vRef);
            // limite de frenagem: nunca chega rápido demais para parar em G
            target = Mathf.Min(target, vPlayer + Mathf.Sqrt(2f * tuning.angelAccel * Mathf.Max(0f, Gap - G)) + (canCatch ? 3f : 0f));
            Speed = Mathf.MoveTowards(Speed, target, tuning.angelAccel * dt);
            z += Speed * dt;

            // sem estar preso/condenado, nunca encosta (rede de segurança)
            float floor = tuning.gapCatch + 0.6f;
            if (!canCatch && p.z - z < floor)
            {
                z = p.z - floor;
                Speed = Mathf.Min(Speed, vPlayer);
            }
            PursuitZ = z;
            Gap = p.z - z;

            x = Mathf.SmoothDamp(x, p.x * 0.75f, ref xVel, 0.35f);
            float y = tuning.angelHeight + Mathf.Sin(Time.time * 2.1f) * 0.12f;
            Vector3 pos = new Vector3(x, y, z);
            Quaternion rot = Quaternion.identity;

            // passada pelo lado: sai do caminho, emparelha e passa à frente do jogador, depois volta para trás dele
            TickFlank(dt, canCatch, p, ref pos, ref rot);
            transform.SetPositionAndRotation(pos, rot);

            if (canCatch && Gap < tuning.gapCatch && !runner.Caught && !runner.Health.IsDead) Catch();
        }

        void TickFlank(float dt, bool canCatch, Vector3 player, ref Vector3 pos, ref Quaternion rot)
        {
            bool allowed = State == Mode.Chase && !canCatch && !runner.Caught && spawner != null && player.z < spawner.DoorZ - 70f;
            if (flankT < 0f)
            {
                Flank = 0f;
                if (!allowed) return;
                flankTimer -= dt * Mathf.Lerp(1f, 1.6f, runner.Danger);
                if (flankTimer > 0f) return;
                flankTimer = tuning.flankInterval * UnityEngine.Random.Range(0.85f, 1.2f);
                flankT = 0f;
                flankSide = player.x > 0.5f ? -1 : (player.x < -0.5f ? 1 : (UnityEngine.Random.value < 0.5f ? -1 : 1));
                ChaseAudio.At(ChaseSfx.Scream, pos, 0.75f, UnityEngine.Random.Range(1.05f, 1.2f));
                ChaseAudio.At(ChaseSfx.Whoosh, pos + Vector3.right * flankSide * 4f, 1f, 0.7f);
                visual.SetPose(AngelVisual.Pose.Dash, 14f);
            }
            if (!allowed && flankT < 0.5f) flankT = Mathf.Max(flankT, 1f - flankT);   // interrompido: volta pelo mesmo arco

            flankT += dt / Mathf.Max(0.5f, tuning.flankDuration);
            if (flankT >= 1f)
            {
                flankT = -1f;
                Flank = 0f;
                return;
            }
            float s = Mathf.Sin(Mathf.PI * flankT);
            float ahead = s * s;
            Flank = s;
            pos.x = Mathf.Lerp(pos.x, flankSide * tuning.flankSide, s);
            pos.z = Mathf.Lerp(pos.z, player.z + tuning.flankAhead, ahead);
            pos.y += 1.4f * s;
            float bank = -flankSide * 28f * Mathf.Cos(Mathf.PI * flankT);
            rot = Quaternion.Euler(0f, flankSide * -12f * s, bank * s);
        }

        void Smash(float dt)
        {
            smashTimer -= dt;
            if (smashTimer > 0f || spawner == null) return;
            smashTimer = 0.08f;
            spawner.ShatterAround(new Vector3(x, transform.position.y, PursuitZ), 1.4f);
        }

        // =====================================================================
        // Captura
        // =====================================================================

        void Catch()
        {
            State = Mode.Catching;
            flankT = -1f;
            runner.BeginCaught();
            TimeController.SlowMotion(0.4f, 1.3f);
            StartCoroutine(CatchRoutine());
        }

        IEnumerator CatchRoutine()
        {
            visual.SetPose(AngelVisual.Pose.SlashWindupR, 18f);
            visual.SetFireBoost(3f);
            ChaseAudio.At(ChaseSfx.Scream, transform.position, 1f, 1.1f);
            Vector3 start = transform.position;
            float t = 0f;
            while (t < 0.32f)
            {
                t += Time.deltaTime;
                Vector3 p = runner.transform.position;
                Vector3 target = new Vector3(p.x, 1.9f, p.z - 1.3f);
                transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / 0.32f));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.identity, t / 0.32f);
                yield return null;
            }
            visual.SetPose(AngelVisual.Pose.SlashR, 40f);
            yield return new WaitForSeconds(0.08f);
            AngelFX.Burst(visual.SwordTip, Vector3.up, 40, visual.Palette.Fire, 4f, 14f);
            ChaseAudio.At(ChaseSfx.Thud, runner.transform.position, 1f, 0.6f);
            runner.KillByAngel();
            Struck?.Invoke();
            yield return new WaitForSeconds(0.6f);
            State = Mode.Holding;
            visual.SetPose(AngelVisual.Pose.Idle, 6f);
        }

        // =====================================================================
        // Gesto de invocação
        // =====================================================================

        /// <summary>Um obstáculo começou a avisar: o anjo ergue a mão e um risco vermelho voa em arco até ele.</summary>
        public void OnSummon(SummonedObstacle o)
        {
            if (State != Mode.Chase && State != Mode.Repelled) return;
            if (castUntil <= 0f) visual.SetPose(AngelVisual.Pose.Cast, 16f);
            castUntil = Time.time + 0.45f;
            Vector3 hand = visual.HandPosition;
            AngelFX.Burst(hand, Vector3.forward, 6, visual.Palette.Glow, 2f, 6f);
            var s = GetStreak();
            s.from = hand;
            s.to = o.SurfacePoint;
            s.normal = o.SurfaceNormal;
            // arco alto (Bézier): passa por cima do jogador, longe dos olhos
            float dist = Vector3.Distance(hand, s.to);
            s.ctrl = new Vector3((hand.x + s.to.x) * 0.5f, Mathf.Max(hand.y, s.to.y) + 5f + dist * 0.12f, (hand.z + s.to.z) * 0.5f);
            s.t = 0f;
            s.arrived = false;
            s.line.enabled = true;
        }

        Streak GetStreak()
        {
            foreach (var s in streaks) if (!s.line.enabled) return s;
            var go = new GameObject("Streak");
            go.transform.SetParent(streakRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = StreakPoints;
            lr.sharedMaterial = WrathMaterials.Get(WrathMaterials.Trail);
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(1f, 0.16f));
            lr.startColor = StreakColor;
            lr.endColor = StreakColor;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 0;
            var st = new Streak { line = lr };
            streaks.Add(st);
            return st;
        }

        void TickStreaks(float dt)
        {
            const float fly = 0.3f, tail = 0.1f;
            foreach (var s in streaks)
            {
                if (!s.line.enabled) continue;
                s.t += dt;
                float head = Mathf.Clamp01(s.t / fly), back = Mathf.Clamp01((s.t - tail) / fly);
                for (int i = 0; i < StreakPoints; i++)
                {
                    float u = Mathf.Lerp(back, head, i / (StreakPoints - 1f)), w = 1f - u;
                    s.line.SetPosition(i, w * w * s.from + 2f * w * u * s.ctrl + u * u * s.to);
                }
                if (!s.arrived && s.t >= fly)
                {
                    s.arrived = true;
                    AngelFX.Burst(s.to, s.normal, 10, AngelPalette.Wrath.Glow, 2f, 7f);
                }
                if (s.t > fly + tail + 0.02f) s.line.enabled = false;
            }
        }

        void OnDestroy()
        {
            if (streakRoot != null) Destroy(streakRoot.gameObject);
        }
    }
}
