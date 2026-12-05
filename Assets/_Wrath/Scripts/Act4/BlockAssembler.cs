using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Act4
{
    /// <summary>Como um bloco chega ao lugar.</summary>
    public enum AssembleStyle
    {
        /// <summary>Cresce de 0 com sobra (easeOutBack), vindo de um deslocamento e girando até encaixar.</summary>
        Grow,
        /// <summary>Dominó: o bloco nasce em pé sobre a aresta de trás e tomba para a frente até deitar (pontes).</summary>
        Unfold,
        /// <summary>Voa de um ponto por uma curva (o Anjo absorvendo os blocos).</summary>
        Fly,
        /// <summary>Encolhe até sumir (desmontar).</summary>
        Shrink,
    }

    /// <summary>
    /// Anima a montagem de blocos do Ato 4 sem um componente por bloco: uma lista de trabalhos atualizada aqui.
    /// O bloco já deve estar na pose FINAL (local) quando é agendado; o montador guarda essa pose e anima até ela.
    /// - Antes do atraso o bloco fica invisível; o colisor só liga quando ele encaixa (não se pisa em bloco no ar).
    /// - Ao encaixar: um clarão rápido (_Flash do WRATH/AbyssBlock por MaterialPropertyBlock, depois o bloco volta
    ///   ao SRP Batcher) e uma nota da escala pentatônica (AbyssAudio.Chime, com limite de notas por segundo).
    /// Ordem de execução -75: roda antes do mundo (-70) e do jogador; Physics.SyncTransforms no fim, se algo encaixou.
    /// </summary>
    [DefaultExecutionOrder(-75)]
    public class BlockAssembler : MonoBehaviour
    {
        public static BlockAssembler Instance { get; private set; }

        class Job
        {
            public Transform t;
            public Renderer r;
            public Collider col;
            public AssembleStyle style;
            public Vector3 pos, scale;
            public Quaternion rot;
            public Vector3 from, control, hinge;
            public Quaternion fromRot;
            public float start, duration;
            public int note;
            public bool flash, started, restoreCollider, destroyAtEnd;
            public Action<Transform> done;
        }

        struct FlashEntry
        {
            public Renderer r;
            public float t0, strength;
        }

        readonly List<Job> jobs = new List<Job>(512);
        readonly Stack<Job> pool = new Stack<Job>();
        readonly List<FlashEntry> flashes = new List<FlashEntry>(256);
        MaterialPropertyBlock mpb;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        System.Random rng = new System.Random(77);

        /// <summary>Blocos ainda animando (o diretor espera a praça terminar, por exemplo).</summary>
        public int ActiveJobs => jobs.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public static BlockAssembler Get()
        {
            if (Instance == null) Instance = new GameObject("[BlockAssembler]").AddComponent<BlockAssembler>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            mpb = new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Cresce até a pose atual. fromOffset = de onde vem (local, relativo à pose final).</summary>
        public void Grow(Transform t, float delay, float duration, Vector3 fromOffset, int note = -1, bool flash = true, Action<Transform> done = null)
        {
            var j = Make(t, AssembleStyle.Grow, delay, duration, note, flash, done);
            if (j == null) return;
            j.from = fromOffset;
            // encaixe girando: começa 90° fora em um eixo sorteado
            int axis = rng.Next(3);
            float sign = rng.Next(2) == 0 ? -1f : 1f;
            Vector3 ax = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            j.fromRot = j.rot * Quaternion.AngleAxis(90f * sign, ax);
            Hide(j);
        }

        /// <summary>
        /// Dominó: tomba sobre a aresta de trás-embaixo (no espaço do bloco: z = −0,5, y = −0,5) até deitar.
        /// O "para a frente" é o +Z local do bloco: alinhe o bloco com a direção da ponte.
        /// </summary>
        public void Unfold(Transform t, float delay, float duration, int note = -1, bool flash = true, Action<Transform> done = null)
        {
            var j = Make(t, AssembleStyle.Unfold, delay, duration, note, flash, done);
            if (j == null) return;
            j.hinge = new Vector3(0f, -0.5f, -0.5f);
            Hide(j);
        }

        /// <summary>Voa de 'fromLocal' (no espaço do pai) até a pose atual, por uma curva que sobe 'arc' metros.</summary>
        public void Fly(Transform t, float delay, float duration, Vector3 fromLocal, float arc, int note = -1, bool flash = true, Action<Transform> done = null)
        {
            var j = Make(t, AssembleStyle.Fly, delay, duration, note, flash, done);
            if (j == null) return;
            j.from = fromLocal;
            Vector3 mid = (fromLocal + j.pos) * 0.5f;
            Vector3 side = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * arc;
            j.control = mid + Vector3.up * arc + side;
            j.fromRot = Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);
            Hide(j);
        }

        /// <summary>Encolhe até sumir; depois desativa (ou destrói) o objeto.</summary>
        public void Shrink(Transform t, float delay, float duration, bool destroy, Action<Transform> done = null)
        {
            if (t == null) return;
            Cancel(t);
            var j = Make(t, AssembleStyle.Shrink, delay, duration, -1, false, done);
            if (j == null) return;
            j.destroyAtEnd = destroy;
            j.started = true;   // continua visível até começar
            if (j.col != null) j.col.enabled = false;
        }

        /// <summary>Tira o bloco da fila; se ele estava se montando, vai direto para a pose final.</summary>
        public void Cancel(Transform t)
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i];
                if (j.t != t) continue;
                if (j.style != AssembleStyle.Shrink)
                {
                    t.localPosition = j.pos;
                    t.localRotation = j.rot;
                    t.localScale = j.scale;
                    if (j.r != null) j.r.enabled = true;
                    if (j.col != null && j.restoreCollider) j.col.enabled = true;
                }
                RemoveAt(i);
            }
        }

        /// <summary>Termina na hora todos os trabalhos (checkpoint: a praça já pronta).</summary>
        public void FinishAll()
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i];
                if (j.t != null) Finish(j, false);
                RemoveAt(i);
            }
            Physics.SyncTransforms();
        }

        Job Make(Transform t, AssembleStyle style, float delay, float duration, int note, bool flash, Action<Transform> done)
        {
            if (t == null) return null;
            var j = pool.Count > 0 ? pool.Pop() : new Job();
            j.t = t;
            j.r = t.GetComponent<Renderer>();
            j.col = t.GetComponent<Collider>();
            j.style = style;
            j.pos = t.localPosition;
            j.rot = t.localRotation;
            j.scale = t.localScale;
            j.start = Time.time + Mathf.Max(0f, delay);
            j.duration = Mathf.Max(0.01f, duration);
            j.note = note;
            j.flash = flash && j.r != null && AbyssKit.IsBlockMaterial(j.r.sharedMaterial);
            j.started = false;
            j.destroyAtEnd = false;
            j.done = done;
            j.restoreCollider = j.col != null && j.col.enabled && style != AssembleStyle.Shrink;
            jobs.Add(j);
            return j;
        }

        static void Hide(Job j)
        {
            if (j.r != null) j.r.enabled = false;
            if (j.col != null) j.col.enabled = false;
            j.t.localScale = Vector3.zero;
        }

        void RemoveAt(int i)
        {
            var j = jobs[i];
            int last = jobs.Count - 1;
            jobs[i] = jobs[last];
            jobs.RemoveAt(last);
            j.t = null;
            j.r = null;
            j.col = null;
            j.done = null;
            pool.Push(j);
        }

        // =====================================================================
        // Animação
        // =====================================================================

        void Update()
        {
            float now = Time.time;
            bool landed = false;
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i];
                if (j.t == null) { RemoveAt(i); continue; }
                if (now < j.start) continue;
                if (!j.started)
                {
                    j.started = true;
                    if (j.r != null) j.r.enabled = true;
                }
                float k = (now - j.start) / j.duration;
                if (k >= 1f)
                {
                    Finish(j, true);
                    landed = true;
                    RemoveAt(i);
                    continue;
                }
                Pose(j, k);
            }
            if (landed) Physics.SyncTransforms();
            UpdateFlashes(now);
        }

        void Pose(Job j, float k)
        {
            var t = j.t;
            switch (j.style)
            {
                case AssembleStyle.Grow:
                {
                    float s = Mathf.Max(0.0001f, AbyssKit.EaseOutBack(k, 2.2f));
                    t.localScale = j.scale * s;
                    t.localPosition = j.pos + j.from * (1f - AbyssKit.EaseOutCubic(k));
                    t.localRotation = Quaternion.SlerpUnclamped(j.fromRot, j.rot, AbyssKit.EaseOutBack(Mathf.Clamp01(k * 1.25f), 1.4f));
                    break;
                }
                case AssembleStyle.Unfold:
                {
                    // em pé (−90° no X local) → deitado, com um quique no fim
                    float e = AbyssKit.EaseOutBack(k, 1.3f);
                    Quaternion q = j.rot * Quaternion.AngleAxis(-90f * (1f - e), Vector3.right);
                    Vector3 hingeLocal = Vector3.Scale(j.scale, j.hinge);
                    Vector3 hinge = j.pos + j.rot * hingeLocal;
                    float s = Mathf.Lerp(0.25f, 1f, AbyssKit.EaseOutCubic(Mathf.Clamp01(k * 2.5f)));
                    Vector3 scale = new Vector3(j.scale.x, j.scale.y, j.scale.z * s);
                    t.localScale = scale;
                    t.localRotation = q;
                    t.localPosition = hinge - q * Vector3.Scale(scale, j.hinge);
                    break;
                }
                case AssembleStyle.Fly:
                {
                    float e = AbyssKit.EaseInOut(k);
                    Vector3 a = Vector3.Lerp(j.from, j.control, e);
                    Vector3 b = Vector3.Lerp(j.control, j.pos, e);
                    t.localPosition = Vector3.Lerp(a, b, e);
                    t.localRotation = Quaternion.Slerp(j.fromRot, j.rot, AbyssKit.EaseOutCubic(k));
                    t.localScale = j.scale * Mathf.Lerp(0.55f, 1f, e);
                    break;
                }
                case AssembleStyle.Shrink:
                {
                    float e = k * k;
                    t.localScale = j.scale * Mathf.Max(0.0001f, 1f - e);
                    t.localPosition = j.pos + Vector3.up * (0.6f * e);
                    break;
                }
            }
        }

        void Finish(Job j, bool effects)
        {
            var t = j.t;
            if (j.style == AssembleStyle.Shrink)
            {
                j.done?.Invoke(t);
                if (j.destroyAtEnd) Destroy(t.gameObject);
                else
                {
                    t.gameObject.SetActive(false);
                    t.localScale = j.scale;
                    t.localPosition = j.pos;
                }
                return;
            }
            t.localPosition = j.pos;
            t.localRotation = j.rot;
            t.localScale = j.scale;
            if (j.r != null) j.r.enabled = true;
            if (j.col != null && j.restoreCollider) j.col.enabled = true;
            if (effects)
            {
                if (j.flash) flashes.Add(new FlashEntry { r = j.r, t0 = Time.time, strength = 0.9f });
                if (j.note >= 0) AbyssAudio.Chime(t.position, j.note, 0.5f);
            }
            j.done?.Invoke(t);
        }

        void UpdateFlashes(float now)
        {
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var f = flashes[i];
                float k = (now - f.t0) / 0.4f;
                if (f.r == null || k >= 1f)
                {
                    if (f.r != null) f.r.SetPropertyBlock(null);   // volta ao SRP Batcher
                    flashes[i] = flashes[flashes.Count - 1];
                    flashes.RemoveAt(flashes.Count - 1);
                    continue;
                }
                float v = f.strength * (1f - k) * (1f - k);
                mpb.Clear();
                mpb.SetFloat(FlashId, v);
                f.r.SetPropertyBlock(mpb);
            }
        }
    }
}
