using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Levels
{
    /// <summary>
    /// Luz-guia do Ato 1 (como Virgílio guiando Dante): um fogo-fátuo que voa na frente do jogador pelo caminho
    /// até o objetivo. Anda só enquanto o jogador está perto; se ele ficar para trás, espera e pulsa mais forte.
    /// No fim do caminho fica rodeando o objetivo. SetPath troca o caminho (altar → poço); Dive mergulha no poço.
    /// </summary>
    public class GuideWisp : MonoBehaviour
    {
        public float speed = 5.5f;
        [Tooltip("Anda enquanto o jogador estiver a menos desta distância.")]
        public float leadDistance = 8f;
        public Color color = new Color(1f, 0.92f, 0.7f);

        Transform player;
        Vector3[] path;
        int next;
        Vector3 pos;
        Light glowLight;
        Transform core, halo;
        ParticleSystem trail;
        float baseIntensity, waitPulse, diveT = -1f;

        /// <summary>Há quantos segundos a luz está parada esperando o jogador (0 = andando).</summary>
        public float WaitingTime { get; private set; }
        /// <summary>Chegou ao fim do caminho e está rodeando o objetivo.</summary>
        public bool AtGoal { get; private set; }
        /// <summary>Muda a cada SetPath (para a voz saber que o caminho é novo).</summary>
        public int PathIndex { get; private set; }
        Vector3 diveFrom, diveTo;

        public static GuideWisp Create(LevelKit kit, Transform parent, Transform player, Vector3 start)
        {
            var go = new GameObject("GuideWisp");
            go.transform.SetParent(parent, false);
            go.transform.position = start;
            var w = go.AddComponent<GuideWisp>();
            w.player = player;
            w.pos = start;
            w.Build(kit);
            return w;
        }

        void Build(LevelKit kit)
        {
            // núcleo: um losango que gira (visual PS1) + halo suave que sempre encara a câmera
            var coreGo = kit.Box(transform, "Core", Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f), kit.Glow(new Color(3f, 2.8f, 2.2f)), 1f, Quaternion.Euler(45f, 0f, 45f), false, false);
            core = coreGo.transform;
            var haloGo = kit.Quad(transform, "Halo", Vector3.zero, Quaternion.identity, new Vector2(1.1f, 1.1f), kit.Transparent(ProcTex.Puff(), new Color(1f, 0.85f, 0.55f, 0.55f), true));
            halo = haloGo.transform;
            glowLight = LevelKit.Point(transform, Vector3.zero, color, 7f, 3.2f);
            baseIntensity = glowLight.intensity;
            trail = kit.Particles(transform, "Trail", Vector3.zero, new Vector3(0.15f, 0.15f, 0.15f), 120, 40f, new Vector2(0.6f, 1.2f), new Vector2(0.03f, 0.07f),
                                  new Color(2.2f, 1.9f, 1.2f, 1f), new Color(1.4f, 1f, 0.5f, 0.8f), new Vector3(0f, -0.15f, 0f), 0.4f, null, false, false);
        }

        /// <summary>Novo caminho (posições no mundo). O último ponto é o objetivo.</summary>
        public void SetPath(params Vector3[] points)
        {
            path = points;
            next = 0;
            diveT = -1f;
            AtGoal = false;
            WaitingTime = 0f;
            PathIndex++;
            gameObject.SetActive(true);
        }

        /// <summary>Mergulha na água (início da transição) e some.</summary>
        public void Dive(Vector3 waterPoint)
        {
            diveT = 0f;
            diveFrom = pos;
            diveTo = waterPoint;
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            if (diveT >= 0f)
            {
                diveT += dt / 0.7f;
                float k = Mathf.Clamp01(diveT);
                pos = Vector3.Lerp(diveFrom, diveTo, k * k);
                transform.position = pos;
                glowLight.intensity = baseIntensity * (1f + 2f * k);
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, k);
                if (diveT >= 1f) gameObject.SetActive(false);
                return;
            }

            bool waiting = false;
            if (path != null && path.Length > 0 && player != null)
            {
                Vector3 goal = path[Mathf.Min(next, path.Length - 1)];
                bool atEnd = next >= path.Length - 1 && Vector3.Distance(pos, goal) < 0.3f;
                float toPlayer = Vector3.Distance(pos, player.position + Vector3.up * 1.2f);
                if (atEnd)
                {
                    // rodeando o objetivo
                    float a = t * 1.6f;
                    Vector3 orbit = goal + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.6f;
                    pos = Vector3.Lerp(pos, orbit, 1f - Mathf.Exp(-4f * dt));
                }
                else if (toPlayer < leadDistance || next == 0)
                {
                    pos = Vector3.MoveTowards(pos, goal, speed * dt);
                    if (Vector3.Distance(pos, goal) < 0.25f && next < path.Length - 1) next++;
                }
                else waiting = true;
                AtGoal = atEnd;
            }
            WaitingTime = waiting ? WaitingTime + dt : 0f;

            waitPulse = Mathf.MoveTowards(waitPulse, waiting ? 1f : 0f, dt * 2f);
            float bob = Mathf.Sin(t * 2.3f) * 0.12f;
            transform.position = pos + Vector3.up * bob;
            core.Rotate(0f, 160f * dt, 0f, Space.World);
            var cam = Camera.main;
            if (cam != null) halo.rotation = Quaternion.LookRotation(halo.position - cam.transform.position);
            float pulse = 1f + 0.12f * Mathf.Sin(t * 5f) + waitPulse * (0.6f + 0.6f * Mathf.Sin(t * 7f));
            glowLight.intensity = baseIntensity * pulse;
            halo.localScale = Vector3.one * (1.1f * (0.9f + 0.25f * pulse));
        }
    }
}
