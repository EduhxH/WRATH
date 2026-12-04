using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Act3
{
    /// <summary>
    /// Perigos novos do Ato 3, além dos obstáculos do chão. Entram aos poucos (ChunkPatterns.HazardScript):
    /// 0–30% barreiras com orbe (atirar correndo); 30–70% viga de mármore e lasers (deslizar/pular) + meteoros;
    /// 70–100% bolhas de gravidade baixa sobre vãos e o portal da inversão (o resto da fuga de cabeça para baixo).
    /// </summary>
    public enum HazardKind { Barrier, StoneBeam, LaserLow, LaserHigh, SweepLaser, LowGravity, Invert }

    /// <summary>Um perigo novo no módulo (z local). param varia por tipo: altura do laser que varre, faixas das rochas.</summary>
    public struct HazardSpec
    {
        public HazardKind kind;
        public float z;
        public int param;
    }

    /// <summary>
    /// Base dos perigos novos. Vivem num módulo (pool do ChunkSpawner, voltam com ele), acordam pelo TEMPO até o
    /// jogador chegar (como o ObstacleTelegraphSystem: nada nasce na cara dele) e testam o jogador com caixas
    /// alinhadas ao caminho. Uma batida chama runner.HitObstacle(null, ponto): o mesmo tropeço dos obstáculos do chão
    /// (perde velocidade e vida, nunca morre direto; o anjo se aproxima).
    /// </summary>
    public abstract class ChaseHazard : MonoBehaviour
    {
        public HazardKind kind;

        /// <summary>O perigo acordou (aviso). O Act3Director mostra a dica do controle certo na primeira vez.</summary>
        public static event Action<ChaseHazard> Woke;
        /// <summary>O jogador ativou o perigo: orbe quebrado, entrou na gravidade baixa, passou pelo portal da inversão.</summary>
        public static event Action<ChaseHazard> Triggered;
        /// <summary>Perigos postos no caminho agora (os meteoros não caem perto deles).</summary>
        public static readonly List<ChaseHazard> Live = new List<ChaseHazard>();

        public PathChunk Chunk { get; private set; }
        public int Tier { get; private set; }
        public int Param { get; private set; }
        public bool IsAwake { get; private set; }
        protected bool hitDone;

        static MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Live.Clear();
            Woke = null;
            Triggered = null;
            mpb = null;
        }

        /// <summary>z (mundo) onde o perigo começa e termina.</summary>
        public virtual float NearZ => transform.position.z - 1f;
        public virtual float FarZ => transform.position.z + 1f;

        /// <summary>Segundos de aviso (até a frente do jogador chegar em NearZ).</summary>
        protected virtual float WakeLead => 4.5f;

        public void Place(PathChunk chunk, Vector3 localPos, int tier, int param)
        {
            Chunk = chunk;
            Tier = tier;
            Param = param;
            transform.SetParent(chunk.transform, false);
            transform.localPosition = localPos;
            transform.localRotation = Quaternion.identity;
            IsAwake = false;
            hitDone = false;
            ResetHazard();
            gameObject.SetActive(true);
            if (!Live.Contains(this)) Live.Add(this);
        }

        public void Recycle()
        {
            Live.Remove(this);
            ResetHazard();
            Chunk = null;
            gameObject.SetActive(false);
        }

        /// <summary>O caminho desmoronou embaixo (já ficou para trás): some.</summary>
        public virtual void Collapse()
        {
            Live.Remove(this);
            gameObject.SetActive(false);
        }

        protected abstract void ResetHazard();
        protected abstract void Wake();
        protected abstract void Tick(float dt, ChaseRunner r);

        protected virtual void Update()
        {
            var r = Runner;
            float dt = Time.deltaTime;
            if (r == null || dt <= 0f) return;
            if (!IsAwake)
            {
                if (!r.Running || TimeTo(NearZ) > WakeLead) return;
                IsAwake = true;
                Wake();
                Woke?.Invoke(this);
            }
            Tick(dt, r);
        }

        protected static ChaseRunner Runner => ChaseRunner.Instance;
        protected static float HalfWidth => SummonedObstacle.CorridorHalfWidth;

        /// <summary>Segundos até a frente do jogador chegar em z (mundo).</summary>
        protected static float TimeTo(float z)
        {
            var r = Runner;
            if (r == null) return float.MaxValue;
            float v = Mathf.Max(r.ForwardSpeed, r.Tuning != null ? 0.75f * r.Tuning.runSpeedStart : 10f);
            return (z - r.FrontZ) / v;
        }

        /// <summary>Já passou longe (não testa mais nada).</summary>
        protected bool Behind(ChaseRunner r) => FarZ < r.FrontZ - 30f;

        /// <summary>Altura do jogador cruza a faixa [y0, y1]?</summary>
        protected static bool YOverlap(ChaseRunner r, float y0, float y1)
        {
            float f = r.FeetPosition.y;
            return f < y1 && f + r.Height > y0;
        }

        protected void RaiseTriggered() => Triggered?.Invoke(this);

        protected void HitPlayer(ChaseRunner r, Vector3 point)
        {
            if (hitDone || !r.Running || r.Caught) return;
            hitDone = true;
            r.HitObstacle(null, point);
        }

        /// <summary>Cor por renderer sem criar material (alfa = intensidade nos aditivos).</summary>
        protected static void SetColor(Renderer rend, Color c)
        {
            if (rend == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(BaseColorId, c);
            rend.SetPropertyBlock(mpb);
        }

        protected static float EaseOut(float k) => 1f - (1f - k) * (1f - k) * (1f - k);
    }
}
