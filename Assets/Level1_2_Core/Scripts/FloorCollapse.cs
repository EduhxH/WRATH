using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Wrath.Levels
{
    /// <summary>
    /// Destruição do chão da arena (Ato 2 → Ato 3) com peças pré-fraturadas: cada azulejo, coluna, arco e estátua é uma peça.
    /// Collapse(): em efeito dominó do centro para as bordas, cada peça
    ///   1. racha: troca para o material rachado (rachas vermelhas brilhando) e treme no lugar;
    ///   2. flutua um pouco, girando devagar;
    ///   3. solta poeira e lascas, perde o collider e despenca girando (animado por código, sem Rigidbody).
    /// Quem estiver em cima cai quando a peça debaixo dele some.
    ///
    /// Desempenho: enquanto o chão está inteiro, as peças ficam combinadas em poucas malhas (CombineStatic), separadas
    /// em faixas de distância. Quando o dominó chega numa faixa, ela volta a ser peças soltas (sem sombra: estão caindo
    /// no abismo). Todas as peças são animadas por um único Update, sem uma corrotina por peça.
    /// </summary>
    public class FloorCollapse : MonoBehaviour
    {
        [Tooltip("Atraso do dominó: segundos por metro de distância do centro.")]
        public float delayPerMeter = 0.07f;
        public float crackTime = 0.45f;
        public float liftHeight = 0.35f;
        public float liftTime = 0.25f;
        public float fallGravity = 30f;
        public float fallLifetime = 4f;
        [Tooltip("Largura das faixas de distância em que as peças são combinadas.")]
        public float bandSize = 3f;
        /// <summary>Rajadas de poeira e de lascas (opcionais, criadas pelo Level12World).</summary>
        public ParticleSystem dust, chips;

        class Piece
        {
            public Transform t;
            public float distance, start, v, spin;
            public int band, stage;   // 0 esperando, 1 rachando, 2 flutuando, 3 caindo, 4 fim
            public Material cracked;
            public MeshRenderer[] renderers;
            public Collider[] colliders;
            public Vector3 basePos, axis;
            public Quaternion baseRot;
        }

        readonly List<Piece> pieces = new List<Piece>();
        readonly Dictionary<int, List<MeshRenderer>> combinedByBand = new Dictionary<int, List<MeshRenderer>>();
        readonly HashSet<int> openBands = new HashSet<int>();
        Vector3 center;
        float clock;

        public bool Collapsing { get; private set; }
        /// <summary>Segundos até a última peça começar a cair.</summary>
        public float Duration { get; private set; }
        public event Action Started;

        public void SetCenter(Vector3 worldCenter) => center = worldCenter;

        /// <summary>Registra uma peça. cracked = material rachado para trocar quando ela começar a quebrar (opcional).</summary>
        public void Add(Transform piece, Material cracked = null)
        {
            Vector3 d = piece.position - center;
            d.y = 0f;
            float dist = d.magnitude;
            pieces.Add(new Piece
            {
                t = piece,
                distance = dist,
                band = Mathf.FloorToInt(dist / Mathf.Max(0.5f, bandSize)),
                cracked = cracked,
                renderers = piece.GetComponentsInChildren<MeshRenderer>(true),
                colliders = piece.GetComponentsInChildren<Collider>(true),
            });
        }

        /// <summary>Junta as peças em poucas malhas (por material, sombra e faixa) enquanto o chão está inteiro.</summary>
        public void CombineStatic(Action<Object> track)
        {
            var bandOf = new Dictionary<MeshRenderer, int>();
            var all = new List<MeshRenderer>();
            foreach (var p in pieces)
                foreach (var r in p.renderers)
                {
                    bandOf[r] = p.band;
                    all.Add(r);
                }
            foreach (var (renderer, band) in MeshCombine.Combine(transform, all, false, track, r => bandOf[r]))
            {
                if (!combinedByBand.TryGetValue(band, out var list)) combinedByBand[band] = list = new List<MeshRenderer>();
                list.Add(renderer);
            }
        }

        public void Collapse()
        {
            if (Collapsing) return;
            Collapsing = true;
            enabled = true;
            Started?.Invoke();
            pieces.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var p in pieces)
            {
                p.start = p.distance * delayPerMeter + UnityEngine.Random.Range(0f, 0.08f);
                Duration = Mathf.Max(Duration, p.start + crackTime + liftTime);
            }
        }

        /// <summary>A faixa vira peças soltas: some a malha combinada e voltam os renderers das peças, sem sombra.</summary>
        void OpenBand(int band)
        {
            if (!openBands.Add(band)) return;
            if (combinedByBand.TryGetValue(band, out var list))
            {
                foreach (var r in list) if (r != null) Destroy(r.gameObject);
                combinedByBand.Remove(band);
            }
            foreach (var p in pieces)
            {
                if (p.band != band) continue;
                foreach (var r in p.renderers)
                {
                    if (r == null) continue;
                    r.enabled = true;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        void Update()
        {
            if (!Collapsing) return;
            float dt = Time.deltaTime;
            clock += dt;
            bool busy = false;
            foreach (var p in pieces)
            {
                if (p.stage >= 4 || p.t == null) continue;
                busy = true;
                float e = clock - p.start;
                if (p.stage == 0)
                {
                    if (e < 0f) continue;
                    OpenBand(p.band);
                    p.stage = 1;
                    p.basePos = p.t.position;
                    p.baseRot = p.t.rotation;
                    if (p.cracked != null) foreach (var r in p.renderers) if (r != null) r.sharedMaterial = p.cracked;
                }
                if (p.stage == 1)
                {
                    if (e < crackTime)
                    {
                        p.t.position = p.basePos + UnityEngine.Random.insideUnitSphere * (0.03f + 0.05f * e / crackTime);
                        continue;
                    }
                    p.stage = 2;
                    p.axis = UnityEngine.Random.onUnitSphere;
                    p.spin = UnityEngine.Random.Range(25f, 110f);
                }
                if (p.stage == 2)
                {
                    float le = e - crackTime;
                    if (le < liftTime)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, le / liftTime);
                        p.t.position = p.basePos + Vector3.up * (liftHeight * k);
                        p.t.rotation = p.baseRot * Quaternion.AngleAxis(p.spin * 0.1f * k, p.axis);
                        continue;
                    }
                    p.stage = 3;
                    Vector3 at = p.t.position;
                    LevelKit.Burst(dust, at, 3, new Color(0.42f, 0.3f, 0.28f, 0.22f), 0.4f, 1.6f, 0.9f, 1.4f, 1f, 0.2f);
                    LevelKit.Burst(chips, at, 4, new Color(0.55f, 0.7f, 0.7f, 1f), 2f, 5f, 0.12f, 1.4f, 1f, 0.5f);
                    foreach (var c in p.colliders) if (c != null) c.enabled = false;
                }
                if (p.stage == 3)
                {
                    p.v += fallGravity * dt;
                    p.t.position += Vector3.down * (p.v * dt);
                    p.t.Rotate(p.axis, p.spin * dt, Space.World);
                    if (e - crackTime - liftTime > fallLifetime)
                    {
                        p.stage = 4;
                        p.t.gameObject.SetActive(false);
                    }
                }
            }
            if (!busy) enabled = false;
        }
    }
}
