using UnityEngine;
using Wrath.Core;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// OSSÁRIO: o goblin grande que o Turiferário ergue dos cadáveres dos guerreiros. 600 de vida (o Anjo tem 3500),
    /// velocidade 13 (o jogador corre a 16: dá para fugir, mas não para relaxar). Pesado: não é lançado ao ar.
    ///   • Invulnerável enquanto o mago vive (corrente dourada do turíbulo até o peito). Mate o mago primeiro.
    ///   • Golpe por cima: ergue os dois punhos 1 s (bem visível), bate no chão: 30 de dano na frente e uma onda
    ///     de choque rente ao chão (15, pule por cima). Aparar no fim do golpe o atordoa 2,5 s (dano em dobro).
    ///   • Investida: agacha 0,6 s e corre em linha reta 0,6 s (25 de dano), a 6–14 m do jogador.
    ///   • Pontos fracos: as armas dos guerreiros cravadas nele (Stuck_1..3), x2,5 para tiros certeiros.
    ///   • Ao morrer desmancha em pedaços (gibs).
    /// </summary>
    public class GoblinOssuary : GoblinBase, IParryable
    {
        public float moveSpeed = 13f;
        public float slamDamage = 30f, waveDamage = 15f, chargeDamage = 25f;
        public float slamWindup = 1f, chargeWindup = 0.6f, chargeSpeed = 24f, chargeTime = 0.6f;

        enum S { Rising, Chase, SlamWindup, Slam, ChargeWindup, Charge, Recover, Stagger }
        S state = S.Rising;
        float stateT, nextCharge;
        bool hit;
        Vector3 chargeDir;
        GoblinThurifer binder;
        Transform halo;
        System.Collections.Generic.IReadOnlyList<Vector3> corpses;
        OssuaryAssembly assembly;

        public bool Bound => binder != null && !binder.IsDead;
        public override float ChestHeight => 1.9f;
        /// <summary>A caixa torácica aberta com a luz do Anjo (onde chega a corrente do mago).</summary>
        public Vector3 ChainPoint => transform.TransformPoint(new Vector3(0f, 1.83f, 0.72f));
        public bool CanBeParried => state == S.SlamWindup && stateT > slamWindup - 0.25f;
        public Vector3 ParryPoint => transform.position + transform.forward * 1.2f + Vector3.up * 1.6f;

        /// <param name="corpses">Onde estavam os cadáveres: as partes do corpo saem dali (null = em volta).</param>
        public static GoblinOssuary Spawn(Vector3 position, Quaternion rotation, GoblinThurifer binder, System.Collections.Generic.IReadOnlyList<Vector3> corpses = null)
        {
            var go = new GameObject("Goblin Ossuary");
            go.transform.SetPositionAndRotation(position, rotation);
            var g = go.AddComponent<GoblinOssuary>();
            g.binder = binder;
            g.corpses = corpses;
            return g;
        }

        protected override void Awake()
        {
            base.Awake();
            cc.height = 3.1f;
            cc.radius = 0.85f;
            cc.center = new Vector3(0f, 1.55f, 0f);
            cc.stepOffset = 0.5f;
            SetupHealth("OSSUARY", 600f, 400, 1.9f, 30, 2.2f);
            health.healMultiplier = 0.35f;
            rig = GoblinRig.Build(transform, "goblin_ossuary", 3.1f);
            halo = rig.Find("Halo");
            health.CacheRenderers();
            for (int i = 1; i <= 3; i++)
            {
                var node = rig.Find("Stuck_" + i);
                if (node == null) continue;
                var w = WeakPoint.Create(health, 0.35f, 2.5f, () => node.position);
                w.styleLabel = "BURIED STEEL";
            }
            nextCharge = Time.time + 4f;
        }

        void Start()
        {
            assembly = new OssuaryAssembly(transform, rig, halo, corpses);   // a mensagem "OSSUARY" sai na ignição
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            health.Died += OnDied;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            health.Died -= OnDied;
        }

        void OnDied(DamageInfo info)
        {
            Sfx.Play("boss/angel_death", transform.position + Vector3.up * 2f, 0.8f, 1.4f, 70f, maxInstances: 1, priority: 30);
            GameEvents.RaiseStyle("OSSUARY BROKEN", 400);
        }

        /// <summary>O mago morreu: a corrente quebra e ele pode ser ferido.</summary>
        public void Unbind()
        {
            binder = null;
            GameEvents.RaiseBigMessage("", "THE CHAIN BREAKS");
            VoiceLines.Say("guide_unbound");   // "Now. It can bleed." 
            GameEvents.RaiseStyle("UNBOUND", 100);
            Sfx.Play("boss/angel_halo_cracks", transform.position + Vector3.up * 2.5f, 1f, 1f, 70f, maxInstances: 1, priority: 30);
            AngelFX.Flash(transform.position + Vector3.up * ChestHeight, 3f, GoblinRig.Gold, 0.4f, 12f);
        }

        public void OnParried(GameObject parrier)
        {
            SetState(S.Stagger);
            health.TakeDamage(new DamageInfo(40f, ParryPoint, transform.forward * -1f, DamageType.Melee | DamageType.Parried, parrier, true, 0f, "parry"));
        }

        protected override float BaseDamageTaken() => state == S.Stagger ? 2f : 1f;

        protected override void LateUpdate()
        {
            base.LateUpdate();
            health.Invulnerable = Bound;
        }

        void Update()
        {
            if (health.IsDead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            stateT += dt;
            var player = Target(out bool alive);
            float dist = 999f;
            Vector3 dir = transform.forward;
            if (alive) dir = FlatTo(player.transform.position, out dist);
            Vector3 move = Vector3.zero;
            knock = Vector3.zero;   // pesado demais para ser empurrado

            switch (state)
            {
                case S.Rising:
                    if (assembly == null || assembly.Tick(dt))
                    {
                        SetState(S.Chase);
                        if (Bound) VoiceLines.Say("guide_chain", false);   // "Cut down the one who holds it."
                    }
                    break;

                case S.Chase:
                    if (!alive) break;
                    Face(dir, 150f);
                    move = (dir + Separation(2.5f) * 0.5f).normalized * moveSpeed * SpeedMul;
                    if (dist < 3.6f) SetState(S.SlamWindup);
                    else if (dist > 6f && dist < 14f && Time.time >= nextCharge) SetState(S.ChargeWindup);
                    break;

                case S.SlamWindup:
                    Face(dir, 90f);
                    if (stateT >= slamWindup)
                    {
                        Vector3 ground = transform.position + transform.forward * 1.8f;
                        HitPlayer(ground + Vector3.up, 2.6f, slamDamage, transform.forward, 14f, "ossuary_slam");
                        NovaRing.Spawn(ground, 12f, 10f, 0.8f, waveDamage * DamageMul, gameObject, AngelPalette.Holy);
                        AngelFX.Flash(ground, 3f, GoblinRig.Gold, 0.25f, 10f);
                        Sfx.Play("boss/angel_shockwave", ground, 1f, 0.7f, 60f, maxInstances: 2, priority: 30);
                        SetState(S.Slam);
                    }
                    break;

                case S.Slam:
                    if (stateT >= 0.25f) SetState(S.Recover);
                    break;

                case S.ChargeWindup:
                    Face(dir, 200f);
                    if (stateT >= chargeWindup) { chargeDir = dir; hit = false; SetState(S.Charge); }
                    break;

                case S.Charge:
                    move = chargeDir * chargeSpeed * SpeedMul;
                    if (!hit) hit = HitPlayer(transform.position + Vector3.up * 1.5f + chargeDir * 1.2f, 1.9f, chargeDamage, chargeDir, 18f, "ossuary_charge");
                    if (stateT >= chargeTime || (cc.collisionFlags & CollisionFlags.Sides) != 0)
                    {
                        nextCharge = Time.time + Random.Range(5f, 8f);
                        SetState(S.Recover);
                    }
                    break;

                case S.Recover:
                    if (stateT >= 1f) SetState(S.Chase);
                    break;

                case S.Stagger:
                    if (stateT >= 2.5f) SetState(S.Chase);
                    break;
            }

            if (state != S.Rising) Move(move, dt);
            Animate(dt);
            if (state == S.Rising) assembly?.Apply();
        }

        void SetState(S s)
        {
            state = s;
            stateT = 0f;
            if (s == S.SlamWindup)
                Sfx.Play("boss/angel_halo_nova_charge", transform.position, 0.8f, 0.7f, 50f, follow: transform, fitTo: slamWindup, maxInstances: 1, priority: 30);
            else if (s == S.ChargeWindup)
                Sfx.Play("enemies/husk_growl", transform.position, 1f, 0.55f, 50f, follow: transform, maxInstances: 2, priority: 40);
            else if (s == S.Charge)
                Sfx.Play("boss/angel_dash_fire", transform.position, 0.8f, 0.6f, 50f, follow: transform, maxInstances: 1, priority: 40);
            else if (s == S.Stagger)
                GameEvents.RaiseStyle("STAGGERED", 80);
        }

        void Animate(float dt)
        {
            if (rig == null) return;
            float speed = HorizontalSpeed;
            walkPhase += dt * speed * 0.9f;
            float amt = Mathf.Clamp01(speed / moveSpeed);
            GoblinRig.Pose(rig.LegL, Mathf.Sin(walkPhase) * amt * 28f);
            GoblinRig.Pose(rig.LegR, -Mathf.Sin(walkPhase) * amt * 28f);
            float arms = Mathf.Sin(walkPhase) * amt * 18f, spine = 8f, sway = Mathf.Sin(walkPhase) * amt * 6f, glow = Bound ? 2f : 1f;
            float armL = -arms, armR = arms;
            switch (state)
            {
                case S.SlamWindup:
                    float k = Mathf.Clamp01(stateT / slamWindup);
                    armL = armR = Mathf.Lerp(0f, -170f, k); spine = Mathf.Lerp(8f, -15f, k); glow = 1f + 3f * k;
                    break;
                case S.Slam:
                    armL = armR = -40f; spine = 35f; glow = 4f;
                    break;
                case S.ChargeWindup:
                    armL = armR = 35f; spine = 30f; glow = 3f;
                    break;
                case S.Charge:
                    armL = armR = 50f; spine = 35f; glow = 4f;
                    break;
                case S.Stagger:
                    armL = armR = 20f; spine = -25f; sway = Mathf.Sin(Time.time * 6f) * 10f;
                    break;
            }
            GoblinRig.Pose(rig.ArmL, armL, 0f, 8f);
            GoblinRig.Pose(rig.ArmR, armR, 0f, -8f);
            GoblinRig.Pose(rig.Spine, spine, 0f, sway);
            GoblinRig.Pose(rig.Head, state == S.Stagger ? 30f : Mathf.Sin(Time.time * 2f) * 6f);
            if (halo != null) halo.localRotation = Quaternion.Euler(0f, Time.time * (Bound ? 90f : 25f), 0f);
            rig.SetEyes(glow, GoblinRig.Gold);
        }
    }
}
