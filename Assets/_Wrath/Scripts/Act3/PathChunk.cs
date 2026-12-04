using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Act3
{
    /// <summary>
    /// Um módulo de 24 m do caminho: 6 segmentos de 4 m × 3 faixas de laje, bordas, colunata, areia e ruínas.
    /// Vem de um template (TempleKit.BuildChunk) e vive num pool do ChunkSpawner: Place → jogo → volta ao pool.
    /// As peças (PathTile) nascem escondidas e voam de baixo para o lugar quando a "frente de montagem" passa por elas
    /// (bem à frente do jogador, dentro da névoa); atrás do anjo, desmoronam para dentro da fenda.
    /// </summary>
    public class PathChunk : MonoBehaviour
    {
        public ChunkStyle style;
        public int variant;
        public float length = 24f;
        [SerializeField, HideInInspector] PathTile[] tiles;
        [SerializeField, HideInInspector] Floater[] floaters;

        /// <summary>Obstáculos do padrão deste módulo (filhos do módulo enquanto ele está em uso).</summary>
        public readonly List<SummonedObstacle> obstacles = new List<SummonedObstacle>();
        /// <summary>Perigos novos do módulo (barreira, lasers, portais), também do pool do ChunkSpawner.</summary>
        public readonly List<ChaseHazard> hazards = new List<ChaseHazard>();

        public int Index { get; private set; }
        public ChaseBeat Beat { get; private set; }
        public float StartZ => transform.position.z;
        public float EndZ => transform.position.z + length;
        public IReadOnlyList<PathTile> Tiles => tiles;

        int assembleCursor;
        int pending;   // peças em animação (montando, brilhando, caindo)

        /// <summary>Uma peça começou a animar por fora (buraco abrindo, pulso do aviso): volta a atualizar as peças.</summary>
        public void Wake() => pending = Mathf.Max(pending, 1);

        /// <summary>Junta as peças, ordenadas pela borda de perto (chamado no template; os clones herdam).</summary>
        public void Collect()
        {
            tiles = GetComponentsInChildren<PathTile>(true);
            foreach (var t in tiles) t.Capture(transform);
            Array.Sort(tiles, (a, b) => a.NearZ.CompareTo(b.NearZ));
            floaters = GetComponentsInChildren<Floater>(true);
            foreach (var f in floaters) f.Capture();
        }

        public void Place(int index, Vector3 position, ChaseBeat beat)
        {
            Index = index;
            Beat = beat;
            name = "Chunk_" + index + "_" + style;
            transform.SetPositionAndRotation(position, Quaternion.identity);
            ResetChunk();
            gameObject.SetActive(true);
        }

        /// <summary>Volta ao estado do template: tudo escondido, esperando a frente de montagem.</summary>
        public void ResetChunk()
        {
            if (tiles == null) Collect();
            foreach (var t in tiles) if (t != null) t.ResetHidden();
            if (floaters != null) foreach (var f in floaters) if (f != null) f.ResetFloater();
            assembleCursor = 0;
            pending = 0;
        }

        /// <summary>
        /// Monta o que está entre zMin e zMax (mundo) e desmorona o que ficou atrás de collapseZ.
        /// O ChunkSpawner chama todo frame para os módulos ativos.
        /// </summary>
        public void Tick(float zMin, float zMax, float collapseZ, float dt)
        {
            float z0 = StartZ;
            if (float.IsNegativeInfinity(zMin))
            {
                // correndo: a frente só anda para a frente; as peças estão em ordem de z, então basta um cursor
                while (assembleCursor < tiles.Length && tiles[assembleCursor].NearZ + z0 < zMax)
                {
                    var t = tiles[assembleCursor++];
                    if (t.State == PathTile.Phase.Hidden) { t.BeginAssemble(); pending++; }
                }
            }
            else
            {
                // queda de entrada: a região cresce para os dois lados a partir do ponto de pouso
                foreach (var t in tiles)
                    if (t.State == PathTile.Phase.Hidden && t.NearZ + z0 < zMax && t.FarZ + z0 > zMin) { t.BeginAssemble(); pending++; }
            }
            foreach (var o in obstacles)
                if (o != null && o.NeedsAssembly && o.NearZ < zMax && o.FarZ > zMin) o.Assemble();

            // desmoronamento: tudo que terminou antes de collapseZ
            if (collapseZ > z0)
            {
                foreach (var t in tiles)
                    if (t.FarZ + z0 < collapseZ && t.CanCollapse) { t.Collapse(); pending++; }
                foreach (var o in obstacles)
                    if (o != null && o.FarZ < collapseZ) o.Collapse();
                foreach (var h in hazards)
                    if (h != null && h.isActiveAndEnabled && h.FarZ < collapseZ) h.Collapse();
            }

            if (pending > 0)
            {
                pending = 0;
                foreach (var t in tiles)
                    if (t.Animating) { t.Tick(dt); if (t.Animating) pending++; }
            }
        }

        /// <summary>Recomeço no checkpoint: o que está entre zMin e zMax já aparece montado (sem animação).</summary>
        public void SnapAssembled(float zMin, float zMax)
        {
            float z0 = StartZ;
            foreach (var t in tiles)
                if (t.State == PathTile.Phase.Hidden && t.NearZ + z0 < zMax && t.FarZ + z0 > zMin) t.SnapPlaced();
        }

        /// <summary>A laje da faixa no segmento (null se não houver: fim do templo).</summary>
        public PathTile LaneTile(int lane, int segment)
        {
            foreach (var t in tiles)
                if (t.kind == PathTile.Kind.Lane && t.lane == lane && t.segment == segment) return t;
            return null;
        }

        /// <summary>Aviso de obstáculo: as juntas das lajes perto de z (mundo) pulsam em vermelho (perigo).</summary>
        public void PulseNear(float worldZ, float duration)
        {
            float lz = worldZ - StartZ;
            foreach (var t in tiles)
                if (t.kind != PathTile.Kind.Prop && Mathf.Abs((t.NearZ + t.FarZ) * 0.5f - lz) < 5f) { t.Pulse(duration, true); pending++; }
        }

        /// <summary>Passou pelo selo: o portal e as runas do módulo brilham.</summary>
        public void Ignite()
        {
            foreach (var t in tiles) { t.Pulse(1.8f); pending++; }
        }
    }

    /// <summary>
    /// Peça do caminho (laje, borda, coluna, frontão...). Escondida até a frente de montagem passar; então sobe da fenda
    /// girando, encaixa com as juntas acesas em dourado e o brilho baixa até o resto de luz das juntas.
    /// Atrás do anjo, cai na fenda girando e some. As lajes das faixas mantêm a colisão ligada mesmo escondidas
    /// (se o jogador chegar antes da montagem, não cai), e desligam ao cair (buraco ou desmoronamento).
    /// </summary>
    public class PathTile : MonoBehaviour
    {
        public enum Kind { Lane, Edge, Prop }
        public enum Phase { Hidden, Assembling, Glowing, Placed, Dropping, Gone }

        public Kind kind;
        public int lane;
        public int segment = -1;
        [Tooltip("Atraso extra na montagem (s): telhado depois das colunas, etc.")]
        public float extraDelay;

        [SerializeField, HideInInspector] Vector3 home;
        [SerializeField, HideInInspector] Quaternion homeRot = Quaternion.identity;
        [SerializeField, HideInInspector] float nearZ, farZ;
        [SerializeField, HideInInspector] Renderer rend;
        [SerializeField, HideInInspector] Collider col;
        [SerializeField, HideInInspector] Light[] lights;
        [SerializeField, HideInInspector] ParticleSystem[] systems;
        [SerializeField, HideInInspector] float seed;
        [SerializeField, HideInInspector] PathChunk owner;

        static MaterialPropertyBlock mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => mpb = null;

        public Phase State { get; private set; } = Phase.Hidden;
        /// <summary>Borda de perto / de longe em z local do módulo.</summary>
        public float NearZ => nearZ;
        public float FarZ => farZ;
        public bool Animating => State == Phase.Assembling || State == Phase.Glowing || State == Phase.Dropping || pulseT > 0f;
        public bool CanCollapse => State != Phase.Dropping && State != Phase.Gone;
        public bool IsSolid => col != null && col.enabled;

        float t, delay, dur;
        Vector3 fromPos;
        Quaternion fromRot;
        Vector3 vel, spinAxis;
        float spin;
        float pulseT, pulseDur;
        bool danger;
        float lastGlow = -1f;

        /// <summary>Guarda a pose de casa (no template, antes de clonar).</summary>
        public void Capture(Transform chunk)
        {
            owner = chunk.GetComponent<PathChunk>();
            home = transform.localPosition;
            homeRot = transform.localRotation;
            rend = GetComponent<Renderer>();
            col = GetComponent<Collider>();
            lights = GetComponentsInChildren<Light>(true);
            systems = GetComponentsInChildren<ParticleSystem>(true);
            seed = Mathf.Abs(Mathf.Sin(home.x * 12.9898f + home.z * 78.233f + home.y * 3.7f) * 43758.5453f) % 1f;
            nearZ = home.z;
            farZ = home.z;
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                nearZ = float.MaxValue;
                farZ = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = home + homeRot * Vector3.Scale(c, transform.localScale);
                    nearZ = Mathf.Min(nearZ, p.z);
                    farZ = Mathf.Max(farZ, p.z);
                }
            }
        }

        float R(int salt) => Mathf.Abs(Mathf.Sin((seed + salt * 0.137f) * 9631.7f) * 1371.3f) % 1f;

        public void ResetHidden()
        {
            State = Phase.Hidden;
            transform.localPosition = home;
            transform.localRotation = homeRot;
            if (rend != null) rend.enabled = false;
            if (col != null) col.enabled = true;   // escondida também segura o jogador (se ele chegar antes da montagem)
            SetExtras(false);
            pulseT = 0f;
            SetGlow(0f);
        }

        public void BeginAssemble()
        {
            if (State != Phase.Hidden) return;
            State = Phase.Assembling;
            t = 0f;
            float stagger = kind == Kind.Lane ? R(1) * 0.22f : (kind == Kind.Edge ? 0.12f + R(1) * 0.2f : 0.2f + R(1) * 0.35f);
            delay = extraDelay + stagger;
            dur = kind == Kind.Prop ? 1.5f + R(2) * 0.4f : 1.15f + R(2) * 0.35f;
            float side = Mathf.Abs(home.x) > 0.5f ? Mathf.Sign(home.x) : (R(3) < 0.5f ? -1f : 1f);
            float depth = kind == Kind.Prop ? 22f + R(4) * 10f : 12f + R(4) * 8f;
            fromPos = home + new Vector3(side * (1f + R(5) * 4f), -depth, -2f - R(6) * 5f);
            fromRot = homeRot * Quaternion.Euler((R(7) - 0.5f) * 110f, (R(8) - 0.5f) * 80f, (R(9) - 0.5f) * 110f);
            transform.localPosition = fromPos;
            transform.localRotation = fromRot;
        }

        /// <summary>Já no lugar, sem animação (recomeço no checkpoint).</summary>
        public void SnapPlaced()
        {
            State = Phase.Placed;
            transform.localPosition = home;
            transform.localRotation = homeRot;
            if (rend != null) rend.enabled = true;
            if (col != null) col.enabled = true;
            SetExtras(true);
            SetGlow(0f);
        }

        /// <summary>Cai na fenda (desmoronamento atrás do anjo ou buraco aberto no chão).</summary>
        public void Collapse() => Drop(false);

        public void Drop(bool hole)
        {
            if (State == Phase.Dropping || State == Phase.Gone) return;
            bool wasVisible = State != Phase.Hidden;
            State = Phase.Dropping;
            t = 0f;
            delay = hole ? 0f : R(10) * 0.18f;
            if (col != null) col.enabled = false;
            if (!wasVisible)
            {
                State = Phase.Gone;
                if (rend != null) rend.enabled = false;
                SetExtras(false);
                return;
            }
            transform.localPosition = home;
            vel = new Vector3((R(11) - 0.5f) * 2f, hole ? -1.5f : (R(12) - 0.7f) * 2f, (R(13) - 0.5f) * 2f);
            spinAxis = new Vector3(R(14) - 0.5f, (R(15) - 0.5f) * 0.4f, R(16) - 0.5f).normalized;
            spin = (hole ? 40f : 60f) + R(17) * 140f;
            SetExtras(false, true);
            if (owner != null) owner.Wake();
        }

        /// <summary>Junta acesa por um instante: vermelha no aviso de obstáculo (danger), dourada no selo.</summary>
        public void Pulse(float duration, bool danger = false)
        {
            if (State != Phase.Placed && State != Phase.Glowing) return;
            if (this.danger != danger) lastGlow = -1f;
            this.danger = danger;
            pulseDur = Mathf.Max(0.1f, duration);
            pulseT = pulseDur;
            if (owner != null) owner.Wake();
        }

        /// <summary>Tremida (rachando antes de virar buraco).</summary>
        public void Shake(float amount)
        {
            if (State != Phase.Placed && State != Phase.Glowing) return;
            transform.localPosition = home + new Vector3((R(18) - 0.5f) * 0.02f, 0f, 0f) + UnityEngine.Random.insideUnitSphere * amount * 0.06f;
            transform.localRotation = homeRot * Quaternion.Euler(UnityEngine.Random.Range(-1f, 1f) * amount * 1.6f, 0f, UnityEngine.Random.Range(-1f, 1f) * amount * 1.6f);
        }

        public void Tick(float dt)
        {
            if (pulseT > 0f)
            {
                pulseT = Mathf.Max(0f, pulseT - dt);
                if (State == Phase.Placed)
                {
                    float k = pulseT / pulseDur;
                    SetGlow(0.3f + 0.7f * k * (0.6f + 0.4f * Mathf.Sin(Time.time * 18f)));
                    if (pulseT <= 0f) SetGlow(0f);
                }
            }
            switch (State)
            {
                case Phase.Assembling:
                {
                    t += dt;
                    if (t < delay) return;
                    if (rend != null && !rend.enabled) rend.enabled = true;
                    float k = Mathf.Clamp01((t - delay) / dur);
                    transform.localPosition = Vector3.LerpUnclamped(fromPos, home, EaseOutBack(k, 0.9f));
                    transform.localRotation = Quaternion.Slerp(fromRot, homeRot, 1f - Mathf.Pow(1f - k, 3f));
                    SetGlow(0.55f + 0.45f * k);
                    if (k >= 1f)
                    {
                        transform.localPosition = home;
                        transform.localRotation = homeRot;
                        if (col != null) col.enabled = true;
                        SetExtras(true);
                        State = Phase.Glowing;
                        t = 0f;
                    }
                    break;
                }
                case Phase.Glowing:
                {
                    t += dt;
                    float k = Mathf.Clamp01(t / 1.6f);
                    SetGlow(1f - k * k * (3f - 2f * k));
                    if (k >= 1f) { State = Phase.Placed; SetGlow(0f); }
                    break;
                }
                case Phase.Dropping:
                {
                    t += dt;
                    if (t < delay) return;
                    vel += Vector3.down * 22f * dt;
                    transform.localPosition += vel * dt;
                    transform.localRotation = Quaternion.AngleAxis(spin * dt, spinAxis) * transform.localRotation;
                    if (t > 2.6f || transform.localPosition.y < -42f)
                    {
                        State = Phase.Gone;
                        if (rend != null) rend.enabled = false;
                    }
                    break;
                }
            }
        }

        /// <summary>Luzes e partículas da peça (braseiro): só acesas com a peça no lugar.</summary>
        void SetExtras(bool on, bool keepFire = false)
        {
            if (lights != null) foreach (var l in lights) if (l != null) l.enabled = on;
            if (systems != null)
                foreach (var ps in systems)
                {
                    if (ps == null) continue;
                    if (on) { if (!ps.isPlaying) ps.Play(true); }
                    else if (!keepFire) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
        }

        /// <summary>
        /// Brilho das juntas (lajes) ou da pedra inteira (colunas, mais fraco). 0 = limpa o MaterialPropertyBlock
        /// (volta ao resto de luz do material e deixa o SRP Batcher agrupar de novo).
        /// </summary>
        void SetGlow(float k)
        {
            if (rend == null || Mathf.Abs(k - lastGlow) < 0.01f) return;
            lastGlow = k;
            if (k <= 0.001f)
            {
                rend.SetPropertyBlock(null);
                return;
            }
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.Clear();
            Color c = kind == Kind.Prop ? TempleKit.GoldGlow * 0.16f : (danger && pulseT > 0f ? TempleKit.CorruptSeam : TempleKit.SeamGlow);
            mpb.SetColor(EmissionId, Color.Lerp(kind == Kind.Prop ? Color.black : TempleKit.SeamIdle, c, k));
            rend.SetPropertyBlock(mpb);
        }

        static float EaseOutBack(float x, float s)
        {
            float u = x - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }
    }

    /// <summary>Zona Up is Down: esferas e tambores de coluna que sobem devagar, girando.</summary>
    public class Floater : MonoBehaviour
    {
        public float riseSpeed = 0.8f;
        public Vector3 spin;
        [SerializeField, HideInInspector] Vector3 home;
        [SerializeField, HideInInspector] Quaternion homeRot = Quaternion.identity;
        float t;

        public void Capture()
        {
            home = transform.localPosition;
            homeRot = transform.localRotation;
        }

        public void ResetFloater()
        {
            transform.localPosition = home;
            transform.localRotation = homeRot;
            t = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            t += dt;
            // começa devagar (como se a gravidade fosse desligando)
            float k = Mathf.Clamp01(t / 4f);
            transform.localPosition += Vector3.up * riseSpeed * k * dt;
            transform.Rotate(spin * dt, Space.Self);
        }
    }
}
