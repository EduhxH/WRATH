using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// TURIFERÁRIO, o mago goblin. NUNCA ataca o jogador: só fortalece os outros. 90 de vida, foge (velocidade 9).
    ///   • Bênção do Turíbulo (a cada ~6 s): ergue a mão 1,2 s (raio dourado até os alvos) e abençoa os 2 guerreiros mais
    ///     perto do jogador (ou o Ossário): +35% velocidade, +50% dano, -40% dano recebido por 6 s.
    ///     Levar 15+ de dano enquanto ergue a mão interrompe a bênção e o atordoa.
    ///   • Ritual (uma vez): quando todos os guerreiros morreram e há 2+ cadáveres, ergue os braços 3 s, os cadáveres
    ///     brilham e se juntam, e o OSSÁRIO sobe do chão. Matar o mago antes = sem Ossário.
    ///   • Corrente dourada: enquanto o mago vive, o Ossário é invulnerável (a corrente liga o turíbulo ao peito dele).
    ///   • Foge do jogador sem sair da arena; encurralado (jogador a menos de 3,5 m por 0,8 s) se teleporta para o outro
    ///     lado (recarga 6 s).
    /// </summary>
    public class GoblinThurifer : GoblinBase
    {
        public float moveSpeed = 9f;
        public float blessInterval = 6f, blessChannel = 1.2f, blessDuration = 6f;
        public float ritualTime = 3f;
        public float teleportCooldown = 6f;
        [Tooltip("Centro e raio da arena: ele foge sem sair daqui (o ServantsTrial preenche).")]
        public Vector3 arenaCenter;
        public float arenaRadius = 15f;

        enum S { Rising, Kite, Bless, Ritual, Stagger }
        S state = S.Rising;
        float stateT, nextBless, closeTime, nextTeleport, channelDamage;
        bool raised;
        readonly List<GoblinBase> blessTargets = new List<GoblinBase>();
        readonly List<Vector3> ritualCorpses = new List<Vector3>();
        Transform censer, palm;
        LineRenderer beam, chainLine;
        GoblinOssuary bound;

        public GoblinOssuary Bound => bound;
        public override float ChestHeight => 0.85f;

        public static GoblinThurifer Spawn(Vector3 position, Quaternion rotation, Vector3 arenaCenter, float arenaRadius)
        {
            var go = new GameObject("Goblin Thurifer");
            go.transform.SetPositionAndRotation(position, rotation);
            var g = go.AddComponent<GoblinThurifer>();
            g.arenaCenter = arenaCenter;
            g.arenaRadius = arenaRadius;
            return g;
        }

        protected override void Awake()
        {
            base.Awake();
            cc.height = 1.4f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.7f, 0f);
            cc.stepOffset = 0.3f;
            SetupHealth("THURIFER", 90f, 150, 0.9f, 12, 0.8f);
            rig = GoblinRig.Build(transform, "goblin_thurifer", 1.35f);
            censer = rig.Find("Censer");
            palm = rig.Find("Palm");
            health.CacheRenderers();
            arenaCenter = transform.position;
            beam = MakeLine("BlessBeam", 0.06f);
            chainLine = MakeLine("BindingChain", 0.09f);
            nextBless = Time.time + 2.5f;
        }

        LineRenderer MakeLine(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = WrathMaterials.Get(WrathMaterials.Trail);
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            lr.startColor = new Color(1f, 0.85f, 0.45f, 1f);
            lr.endColor = new Color(1f, 0.6f, 0.15f, 0.8f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.useWorldSpace = true;
            lr.enabled = false;
            return lr;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void Start()
        {
            AngelFX.Flash(transform.position + Vector3.up * 0.5f, 2f, GoblinRig.Gold, 0.5f, 10f);
            Sfx.Play("boss/angel_summon", transform.position, 0.7f, 1.3f, 50f, follow: transform, maxInstances: 2, priority: 60);
        }

        void OnDied(DamageInfo info)
        {
            Sfx.Play("enemies/husk_death", transform.position + Vector3.up, 1f, 1.1f, 40f, maxInstances: 3, priority: 50);
            if (bound != null && !bound.IsDead) bound.Unbind();
            beam.enabled = false;
            chainLine.enabled = false;
        }

        void OnDamaged(DamageInfo info)
        {
            Vector3 k = info.Direction; k.y = 0f;
            knock += k.normalized * info.Knockback;
            if (state == S.Bless)
            {
                channelDamage += info.Amount;
                if (channelDamage >= 15f)
                {
                    GameEvents.RaiseStyle("INTERRUPTED", 60);
                    SetState(S.Stagger);
                }
            }
        }

        protected override float BaseDamageTaken() => state == S.Stagger ? 1.5f : 1f;

        void Update()
        {
            if (health.IsDead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            stateT += dt;
            var player = Target(out bool alive);
            float dist = 999f;
            Vector3 toPlayer = transform.forward;
            if (alive) toPlayer = FlatTo(player.transform.position, out dist);
            Vector3 move = Vector3.zero;

            switch (state)
            {
                case S.Rising:
                    if (Rise(stateT, 0.9f, 1.6f)) SetState(S.Kite);
                    break;

                case S.Kite:
                    move = KiteDirection(toPlayer, dist) * moveSpeed * SpeedMul;
                    Face(alive ? toPlayer : transform.forward, 360f);   // olha para o jogador enquanto recua
                    closeTime = dist < 3.5f ? closeTime + dt : 0f;
                    if (closeTime > 0.8f && Time.time >= nextTeleport) { Teleport(alive ? player.transform.position : transform.position); break; }
                    if (!raised && CanRaise()) { BeginRitual(); break; }
                    if (Time.time >= nextBless && PickBlessTargets()) SetState(S.Bless);
                    break;

                case S.Bless:
                    move = KiteDirection(toPlayer, dist) * moveSpeed * 0.3f;
                    Face(toPlayer, 240f);
                    DrawBlessBeam();
                    if (stateT >= blessChannel)
                    {
                        foreach (var g in blessTargets) if (g != null && !g.IsDead) g.Bless(blessDuration);
                        nextBless = Time.time + blessInterval;
                        SetState(S.Kite);
                    }
                    break;

                case S.Ritual:
                    foreach (var c in ritualCorpses)
                        if (Random.value < dt * 6f) AngelFX.Burst(c + Vector3.up * 0.2f, Vector3.up, 3, GoblinRig.Gold, 1f, 4f, 0.5f, 0.05f, 0.15f, 0.3f, 0.7f, 0.4f);
                    if (stateT >= ritualTime) FinishRitual();
                    break;

                case S.Stagger:
                    if (stateT >= 0.9f) SetState(S.Kite);
                    break;
            }

            if (state != S.Rising) Move(move, dt);
            UpdateChain();
            Animate(dt);
        }

        // ------------------------------------------------------------- movimento
        Vector3 KiteDirection(Vector3 toPlayer, float dist)
        {
            Vector3 away = -toPlayer;
            if (dist > 12f) away = Vector3.Cross(Vector3.up, toPlayer);   // longe: só rodeia
            Vector3 fromCenter = transform.position - arenaCenter; fromCenter.y = 0f;
            float edge = fromCenter.magnitude / Mathf.Max(1f, arenaRadius);
            if (edge > 0.8f) away += -fromCenter.normalized * (edge - 0.8f) * 6f;   // perto da borda: volta para dentro
            Vector3 d = away + Separation(2f);
            d.y = 0f;
            return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.zero;
        }

        void Teleport(Vector3 playerPos)
        {
            nextTeleport = Time.time + teleportCooldown;
            closeTime = 0f;
            Vector3 side = arenaCenter - playerPos; side.y = 0f;
            if (side.sqrMagnitude < 1f) side = -transform.forward;
            Vector3 target = arenaCenter + side.normalized * arenaRadius * 0.65f;
            target.y = transform.position.y;
            AngelFX.Flash(transform.position + Vector3.up * 0.7f, 2f, GoblinRig.Gold, 0.3f, 8f);
            Sfx.Play("boss/angel_teleport", transform.position, 0.8f, 1.4f, 45f, maxInstances: 2, priority: 70);
            cc.enabled = false;
            transform.position = target;
            cc.enabled = true;
            AngelFX.Flash(transform.position + Vector3.up * 0.7f, 2f, GoblinRig.Gold, 0.3f, 8f);
        }

        // ------------------------------------------------------------- bênção
        bool PickBlessTargets()
        {
            blessTargets.Clear();
            var player = Target(out bool alive);
            Vector3 p = alive ? player.transform.position : transform.position;
            var pool = new List<GoblinBase>();
            foreach (var g in All)
                if (g != null && g != this && !g.IsDead && !g.Blessed && Vector3.Distance(g.transform.position, transform.position) < 30f)
                    pool.Add(g);
            pool.Sort((a, b) => Vector3.Distance(a.transform.position, p).CompareTo(Vector3.Distance(b.transform.position, p)));
            for (int i = 0; i < pool.Count && i < 2; i++) blessTargets.Add(pool[i]);
            return blessTargets.Count > 0;
        }

        void DrawBlessBeam()
        {
            if (blessTargets.Count == 0 || palm == null) { beam.enabled = false; return; }
            beam.enabled = true;
            beam.positionCount = blessTargets.Count * 2;
            int i = 0;
            foreach (var g in blessTargets)
            {
                Vector3 to = g != null ? g.transform.position + Vector3.up * g.ChestHeight : palm.position;
                beam.SetPosition(i++, palm.position);
                beam.SetPosition(i++, to);
            }
            float w = 0.04f + 0.05f * Mathf.Clamp01(stateT / blessChannel);
            beam.startWidth = w; beam.endWidth = w * 0.6f;
        }

        // ------------------------------------------------------------- ritual
        bool CanRaise()
        {
            foreach (var g in All) if (g is GoblinWarrior && !g.IsDead) return false;
            return GoblinWarrior.Corpses.Count >= 2;
        }

        void BeginRitual()
        {
            ritualCorpses.Clear();
            ritualCorpses.AddRange(GoblinWarrior.Corpses);
            GoblinWarrior.Corpses.Clear();
            SetState(S.Ritual);
            GameEvents.RaiseBigMessage("", "THE THURIFER RAISES THE DEAD");
            VoiceLines.Say("guide_golem");   // "Watch closely, pilgrim... the golem awakens." 
            Sfx.Play("boss/angel_judgement_charge", transform.position, 0.9f, 0.8f, 60f, follow: transform, fitTo: ritualTime, maxInstances: 1, priority: 30);
            foreach (var c in ritualCorpses) AngelFX.Flash(c + Vector3.up * 0.3f, 1.5f, GoblinRig.Gold, 0.6f, 6f);
        }

        void FinishRitual()
        {
            raised = true;
            Vector3 at = Vector3.zero;
            foreach (var c in ritualCorpses) at += c;
            at /= Mathf.Max(1, ritualCorpses.Count);
            // não nasce em cima do jogador
            var player = Target(out bool alive);
            if (alive && Vector3.Distance(at, player.transform.position) < 5f)
            {
                Vector3 d = at - player.transform.position; d.y = 0f;
                at = player.transform.position + (d.sqrMagnitude > 0.1f ? d.normalized : -player.transform.forward) * 6f;
            }
            Vector3 look = alive ? player.transform.position - at : Vector3.forward; look.y = 0f;
            bound = GoblinOssuary.Spawn(at, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward), this, ritualCorpses.ToArray());
            ritualCorpses.Clear();
            nextBless = Time.time + 3f;
            SetState(S.Kite);
        }

        void UpdateChain()
        {
            bool on = bound != null && !bound.IsDead && censer != null;
            chainLine.enabled = on;
            if (!on) return;
            Vector3 a = censer.position + Vector3.down * 0.3f, b = bound.ChainPoint;   // do turíbulo ao coração aberto dele
            chainLine.positionCount = 8;
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.8f;
                p += Vector3.up * Mathf.Sin(Time.time * 6f + i) * 0.05f;
                chainLine.SetPosition(i, p);
            }
        }

        void SetState(S s)
        {
            state = s;
            stateT = 0f;
            channelDamage = 0f;
            beam.enabled = false;
            if (s == S.Bless)
                Sfx.Play("boss/angel_pillar_charge", transform.position, 0.6f, 1.5f, 40f, follow: transform, fitTo: blessChannel, maxInstances: 2, priority: 60);
            else if (s == S.Stagger)
                Sfx.Play("enemies/husk_growl", transform.position, 0.9f, 1.2f, 35f, follow: transform, maxInstances: 2, priority: 60);
        }

        // ------------------------------------------------------------- animação
        void Animate(float dt)
        {
            if (rig == null) return;
            float speed = HorizontalSpeed;
            walkPhase += dt * speed * 2f;
            float amt = Mathf.Clamp01(speed / moveSpeed);
            GoblinRig.Pose(rig.LegL, Mathf.Sin(walkPhase) * amt * 25f);
            GoblinRig.Pose(rig.LegR, -Mathf.Sin(walkPhase) * amt * 25f);
            float armL = -20f + Mathf.Sin(Time.time * 2f) * 5f, armR = Mathf.Sin(walkPhase) * amt * 15f, spine = 0f, glow = 1f;
            switch (state)
            {
                case S.Bless:
                    armR = Mathf.Lerp(0f, -120f, Mathf.Clamp01(stateT / 0.3f));
                    glow = 2f + 2f * Mathf.Clamp01(stateT / blessChannel);
                    break;
                case S.Ritual:
                    armL = -160f; armR = -160f; spine = -15f;
                    glow = 3f + Mathf.Sin(Time.time * 14f);
                    break;
                case S.Stagger:
                    armL = 30f; armR = 30f; spine = 20f;
                    break;
            }
            GoblinRig.Pose(rig.ArmL, armL, 0f, 10f);
            GoblinRig.Pose(rig.ArmR, armR, 0f, -10f);
            GoblinRig.Pose(rig.Spine, spine);
            GoblinRig.Pose(rig.Head, Mathf.Sin(Time.time * 3f) * 5f);
            // o turíbulo balança sempre, mais forte quando abençoa
            if (censer != null)
            {
                float swing = state == S.Bless || state == S.Ritual ? 45f : 20f;
                censer.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 4f) * swing, 0f, Mathf.Cos(Time.time * 4f) * swing * 0.3f);
            }
            if (palm != null) palm.localScale = Vector3.one * (state == S.Bless ? 1.5f + Mathf.Sin(Time.time * 20f) * 0.3f : 1f);
            rig.SetEyes(glow, GoblinRig.Gold);
        }
    }
}
