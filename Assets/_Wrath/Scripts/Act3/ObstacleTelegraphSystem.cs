using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Act3
{
    /// <summary>
    /// Decide quando cada obstáculo avisa e acontece, pelo TEMPO até o jogador chegar (não pela distância):
    ///   avisa quando ttr = (z_obstáculo − z_frente_do_jogador) / v ≤ T_aviso(tier)   (~4 s ≈ 55 m)
    ///   e já está pronto (caiu, subiu, abriu) quando ttr = T_pronto(tier)            (~2 s ≈ 30 m)
    /// Se o jogador ganha tempo (dash), o obstáculo acontece mais cedo. Se já é tarde demais para ficar pronto a tempo,
    /// ele nem aparece: nada nasce na cara do jogador. No aviso: as juntas do caminho em volta pulsam, a pedra ronca e o
    /// anjo faz o gesto de invocação.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class ObstacleTelegraphSystem : MonoBehaviour
    {
        public event Action<SummonedObstacle> Telegraphed;
        public event Action<SummonedObstacle> EmergedNear;

        readonly List<SummonedObstacle> waiting = new List<SummonedObstacle>();
        readonly List<SummonedObstacle> live = new List<SummonedObstacle>();
        ChaseTuning tuning;
        ChaseRunner runner;
        BossPursuitAI angel;
        float lastRumble = -10f;

        public void Init(ChaseTuning t, ChaseRunner r, BossPursuitAI a)
        {
            tuning = t;
            runner = r;
            angel = a;
        }

        public void Register(SummonedObstacle o)
        {
            if (o != null && !waiting.Contains(o)) waiting.Add(o);
        }

        public void Unregister(SummonedObstacle o)
        {
            waiting.Remove(o);
            live.Remove(o);
        }

        void OnEnable() => SummonedObstacle.Emerged += OnEmerged;
        void OnDisable() => SummonedObstacle.Emerged -= OnEmerged;

        void Update()
        {
            if (runner == null || tuning == null || Time.deltaTime <= 0f || !runner.Running) return;
            float v = Mathf.Max(runner.ForwardSpeed, 0.75f * tuning.runSpeedStart);
            float front = runner.FrontZ;

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var o = waiting[i];
                if (o == null || (o.State != ObstacleState.Dormant && o.State != ObstacleState.Standing)) { waiting.RemoveAt(i); continue; }
                float ttr = (o.NearZ - front) / v;
                float ready = tuning.ReadyLead(o.Tier);
                if (ttr < Mathf.Max(tuning.minLead, 0.6f * ready + o.EmergeTime))
                {
                    // tarde demais (checkpoint, dash): fica como está — escondido, ou a coluna de pé na beira
                    waiting.RemoveAt(i);
                    continue;
                }
                if (ttr > tuning.TelegraphLead(o.Tier)) continue;

                float tel = Mathf.Max(0.3f, ttr - ready - o.EmergeTime);
                o.BeginTelegraph(tel);
                waiting.RemoveAt(i);
                live.Add(o);
                if (o.Chunk != null) o.Chunk.PulseNear(o.Center.z, tel + 0.4f);
                if (Time.time - lastRumble > 0.15f)
                {
                    lastRumble = Time.time;
                    ChaseAudio.At(ChaseSfx.Rumble, o.SurfacePoint, 1f, UnityEngine.Random.Range(0.75f, 1f));
                }
                if (angel != null) angel.OnSummon(o);
                Telegraphed?.Invoke(o);
            }

            for (int i = live.Count - 1; i >= 0; i--)
            {
                var o = live[i];
                if (o == null || o.State == ObstacleState.Dormant || o.State == ObstacleState.Broken || o.State == ObstacleState.Collapsed) { live.RemoveAt(i); continue; }
                if (o.State == ObstacleState.Telegraph)
                {
                    // o jogador chegou mais rápido que o previsto: acontece agora, ainda a tempo de ficar pronto
                    float ttr = (o.NearZ - front) / v;
                    if (ttr < tuning.ReadyLead(o.Tier) * 0.85f + o.EmergeTime) o.Emerge();
                }
                else if (o.FarZ < front - 20f) live.RemoveAt(i);
            }
        }

        void OnEmerged(SummonedObstacle o)
        {
            if (runner == null) return;
            float d = Vector3.Distance(o.Center, runner.transform.position);
            float trauma = (o.FallsOver ? 0.4f : 0.3f) * (1f - d / 45f);
            if (trauma > 0f) runner.AddTrauma(trauma);
            EmergedNear?.Invoke(o);
        }
    }
}
