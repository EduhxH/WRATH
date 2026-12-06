using System.Collections.Generic;
using UnityEngine;
using Wrath.Combat;
using Wrath.Core;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// Goblin guerreiro, servo do Anjo. Dois tipos com o mesmo modelo (goblin_warrior.glb, mostra uma arma):
    ///   ACÓLITO (cutelo): corre até o jogador, ergue o cutelo (olhos acendem = hora do parry) e corta com um passo à frente.
    ///     40 de vida, velocidade 10, corte 12.
    ///   LANCEIRO (lança): fica a 5–9 m rodeando o jogador. Perto: baixa a lança e estoca (15, alcance ~4 m, dá parry).
    ///     Longe (>10 m): arremessa a lança (12, dá para devolver com parry) e fica sem ela 1,5 s. 50 de vida, velocidade 8.
    /// Ao morrer deixa o lugar do cadáver em Corpses: o Turiferário ergue o Ossário com eles.
    /// Pode ser lançado ao ar pelo Air Combo (JuggleBody), como a Casca.
    /// </summary>
    public class GoblinWarrior : GoblinBase, IParryable
    {
        public enum Kind { Acolyte, Lancer }

        /// <summary>Onde morreram os guerreiros (o mago consome esses lugares no ritual).</summary>
        public static readonly List<Vector3> Corpses = new List<Vector3>();

        public Kind kind = Kind.Acolyte;
        public float moveSpeed = 10f;
        public float attackDamage = 12f;
        public float windupTime = 0.45f;
        public float lungeSpeed = 14f;
        public float lungeTime = 0.18f;
        public float recoverTime = 0.55f;
        [Header("Lanceiro")]
        public float keepMin = 5f, keepMax = 9f;
        public float throwDamage = 12f, throwSpeed = 26f, throwCooldown = 5f;

        enum S { Rising, Chase, Windup, Strike, Recover, Stagger, ThrowWindup }
        S state = S.Rising;
        float stateT, nextThrow, spearBackAt, strafeSign = 1f, nextChatter;
        Vector3 lungeDir;
        bool hit, spearOut = true;
        Transform spear;
        JuggleBody juggle;

        public static GoblinWarrior Spawn(Kind kind, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(kind == Kind.Lancer ? "Goblin Lancer" : "Goblin Acolyte");
            go.transform.SetPositionAndRotation(position, rotation);
            go.SetActive(false);
            var g = go.AddComponent<GoblinWarrior>();
            g.kind = kind;
            go.SetActive(true);
            return g;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCorpses() => Corpses.Clear();

        public bool Airborne => juggle != null && juggle.IsAirborne;
        public bool CanBeParried => !Airborne && ((state == S.Windup && stateT > WindupTime - 0.3f) || state == S.Strike);
        public Vector3 ParryPoint => transform.position + Vector3.up * 0.9f;
        public override float ChestHeight => 0.85f;
        float WindupTime => (kind == Kind.Lancer ? 0.6f : windupTime) * (Blessed ? 0.8f : 1f);

        protected override void Awake()
        {
            base.Awake();
            cc.height = 1.35f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.68f, 0f);
            cc.stepOffset = 0.3f;
            bool lancer = kind == Kind.Lancer;
            if (lancer) { moveSpeed = 8f; attackDamage = 15f; lungeSpeed = 18f; lungeTime = 0.22f; recoverTime = 0.7f; }
            SetupHealth(lancer ? "LANCER" : "ACOLYTE", lancer ? 50f : 40f, lancer ? 70 : 60, 0.8f, 10, 0.75f);
            rig = GoblinRig.Build(transform, "goblin_warrior", 1.3f);
            spear = rig.Find("Spear");
            var cleaver = rig.Find("Cleaver");
            if (spear != null) spear.gameObject.SetActive(lancer);
            if (cleaver != null) cleaver.gameObject.SetActive(!lancer);
            health.CacheRenderers();
            juggle = GetComponent<JuggleBody>();
            if (juggle == null) juggle = gameObject.AddComponent<JuggleBody>();
            juggle.gravity = gravity;
            juggle.LaunchBlocked = true;
            strafeSign = Random.value < 0.5f ? -1f : 1f;
            nextThrow = Time.time + Random.Range(2f, 4f);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            juggle.Launched += OnLaunched;
            juggle.Landed += OnLanded;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            juggle.Launched -= OnLaunched;
            juggle.Landed -= OnLanded;
        }

        void Start()
        {
            Sfx.Play("enemies/husk_growl", transform.position, 0.8f, 1.45f, 35f, follow: transform, maxInstances: 3, priority: 100);
            AngelFX.Flash(transform.position + Vector3.up * 0.3f, 1.4f, GoblinRig.Gold, 0.35f, 6f);
        }

        void OnDied(DamageInfo info)
        {
            Corpses.Add(transform.position);
            Sfx.Play("enemies/husk_death", transform.position + Vector3.up, 0.9f, 1.4f, 40f, maxInstances: 3, priority: 60);
        }

        void OnDamaged(DamageInfo info)
        {
            if (Airborne) return;
            Vector3 k = info.Direction; k.y = 0f;
            knock += k.normalized * info.Knockback * 1.2f;   // leves: voam mais que a Casca
            if (info.Knockback >= 10f && state != S.Stagger) SetState(S.Recover);
        }

        void OnLaunched()
        {
            SetState(S.Recover);
            knock = Vector3.zero;
            velocity = Vector3.zero;
            Sfx.Play("enemies/husk_growl", transform.position + Vector3.up, 0.8f, 1.7f, 35f, follow: transform, maxInstances: 2, priority: 90, minInterval: 0.3f);
        }

        void OnLanded(bool spiked)
        {
            if (health.IsDead) return;
            SetState(spiked ? S.Stagger : S.Recover);
            knock = Vector3.zero;
            velocity = Vector3.zero;
        }

        public void OnParried(GameObject parrier)
        {
            SetState(S.Stagger);
            Vector3 dir = transform.position - parrier.transform.position; dir.y = 0f;
            knock += dir.normalized * 16f;
            health.TakeDamage(new DamageInfo(30f, ParryPoint, dir, DamageType.Melee | DamageType.Parried, parrier, true, 0f, "parry"));
        }

        protected override float BaseDamageTaken() => state == S.Stagger ? 2f : 1f;

        void Update()
        {
            if (health.IsDead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Airborne) { knock = Vector3.zero; velocity = Vector3.zero; Animate(dt); return; }
            stateT += dt;
            if (!spearOut && Time.time >= spearBackAt) { spearOut = true; if (spear != null) spear.gameObject.SetActive(true); }

            var player = Target(out bool alive);
            float dist = 999f;
            Vector3 dir = transform.forward;
            if (alive) dir = FlatTo(player.transform.position, out dist);
            Vector3 move = Vector3.zero;

            switch (state)
            {
                case S.Rising:
                    if (Rise(stateT, 0.6f, 1.5f)) { juggle.LaunchBlocked = false; SetState(S.Chase); }
                    break;

                case S.Chase:
                    if (!alive) break;
                    Face(dir, 720f);
                    if (kind == Kind.Acolyte)
                    {
                        move = (dir + Separation()).normalized * moveSpeed * SpeedMul;
                        if (dist < 2.3f) SetState(S.Windup);
                    }
                    else
                    {
                        // lanceiro: mantém distância e rodeia
                        Vector3 tangent = Vector3.Cross(Vector3.up, dir) * strafeSign;
                        Vector3 want = dist > keepMax ? dir : dist < keepMin * 0.75f ? -dir : tangent;
                        move = (want + Separation()).normalized * moveSpeed * SpeedMul;
                        if (Random.value < dt * 0.25f) strafeSign = -strafeSign;
                        if (spearOut && dist < 4.6f) SetState(S.Windup);
                        else if (spearOut && dist > 10f && Time.time >= nextThrow) SetState(S.ThrowWindup);
                    }
                    if (Time.time >= nextChatter)
                    {
                        nextChatter = Time.time + Random.Range(3f, 6f);
                        Sfx.Play("enemies/husk_growl", transform.position, 0.6f, Random.Range(1.4f, 1.7f), 30f, follow: transform, maxInstances: 2, priority: 120, minInterval: 0.6f);
                    }
                    break;

                case S.Windup:
                    Face(dir, 400f);
                    if (stateT >= WindupTime) { lungeDir = dir; hit = false; SetState(S.Strike); }
                    break;

                case S.Strike:
                    move = lungeDir * lungeSpeed * SpeedMul;
                    if (!hit)
                    {
                        float reach = kind == Kind.Lancer ? 1.4f : 1.3f;
                        Vector3 tip = transform.position + Vector3.up * 0.9f + lungeDir * (kind == Kind.Lancer ? 1.8f : 0.9f);
                        hit = HitPlayer(tip, reach, attackDamage, lungeDir, kind == Kind.Lancer ? 8f : 6f, kind == Kind.Lancer ? "goblin_spear" : "goblin_cleaver");
                    }
                    if (stateT >= lungeTime) SetState(S.Recover);
                    break;

                case S.ThrowWindup:
                    Face(dir, 360f);
                    if (stateT >= 0.7f)
                    {
                        if (alive && spear != null)
                        {
                            Vector3 from = spear.position + Vector3.up * 0.4f;
                            Vector3 aim = (player.Center - from).normalized;
                            Projectile.Spawn(ProjectileKind.Feather, from, aim, throwSpeed, throwDamage * DamageMul, gameObject, false);
                            Sfx.Play("boss/angel_feather_volley", from, 0.6f, 1.6f, 40f, maxInstances: 2, priority: 80);
                            spear.gameObject.SetActive(false);
                            spearOut = false;
                            spearBackAt = Time.time + 1.5f;
                        }
                        nextThrow = Time.time + throwCooldown * Random.Range(0.8f, 1.2f);
                        SetState(S.Recover);
                    }
                    break;

                case S.Recover:
                    if (stateT >= recoverTime) SetState(S.Chase);
                    break;

                case S.Stagger:
                    if (stateT >= 1.2f) SetState(S.Chase);
                    break;
            }

            if (state != S.Rising) Move(move, dt);
            Animate(dt);
        }

        void SetState(S s)
        {
            state = s;
            stateT = 0f;
            if (s == S.Windup)
                Sfx.Play("enemies/husk_windup", transform.position, 0.8f, 1.35f, 40f, follow: transform, fitTo: WindupTime, pitchJitter: 0.02f, maxInstances: 3, priority: 25);
            else if (s == S.Strike)
                Sfx.Play("enemies/husk_lunge", transform.position, 0.8f, 1.4f, 35f, follow: transform, maxInstances: 3, priority: 40);
        }

        void Animate(float dt)
        {
            if (rig == null) return;
            float speed = HorizontalSpeed;
            walkPhase += dt * speed * 2.2f;
            rig.Walk(walkPhase, Mathf.Clamp01(speed / moveSpeed), 40f, 25f);
            float glow = Blessed ? 2.5f : 1f;
            float k = Mathf.Clamp01(stateT / Mathf.Max(0.01f, WindupTime));
            float armR = 0f, spine = 0f, spearPitch = 0f;
            bool lancer = kind == Kind.Lancer;

            if (Airborne)
            {
                float flail = Mathf.Sin(Time.time * 20f);
                GoblinRig.Pose(rig.ArmL, -140f + flail * 25f, 0f, 20f);
                GoblinRig.Pose(rig.ArmR, -140f - flail * 25f, 0f, -20f);
                GoblinRig.Pose(rig.Head, -30f);
                rig.SetEyes(juggle.IsSpiked ? 4f : 2f, GoblinRig.Gold);
                return;
            }
            switch (state)
            {
                case S.Windup:
                    if (lancer) { armR = -20f; spearPitch = 90f; spine = -10f * k; }
                    else { armR = Mathf.Lerp(0f, -160f, k); spine = -12f * k; }
                    glow = Mathf.Max(glow, 1f + 3f * k);
                    break;
                case S.Strike:
                    if (lancer) { armR = -45f; spearPitch = 90f; spine = 15f; }
                    else { armR = 30f; spine = 20f; }
                    glow = 4f;
                    break;
                case S.ThrowWindup:
                    armR = Mathf.Lerp(0f, -170f, Mathf.Clamp01(stateT / 0.5f));
                    spearPitch = 70f;
                    glow = Mathf.Max(glow, 2f);
                    break;
                case S.Stagger:
                    armR = 40f; spine = -20f;
                    break;
                case S.Chase:
                case S.Recover:
                    if (lancer) spearPitch = 60f;   // lança baixada, pronta
                    armR = rig.ArmR != null ? Mathf.Sin(walkPhase) * 15f : 0f;
                    break;
            }
            if (state != S.Chase && state != S.Recover) GoblinRig.Pose(rig.ArmR, armR, 0f, -6f);
            else if (!lancer) GoblinRig.Pose(rig.ArmR, -35f + armR, 0f, -6f);   // cutelo meio erguido
            if (rig.Spine != null) GoblinRig.Pose(rig.Spine, spine);
            if (rig.Head != null) GoblinRig.Pose(rig.Head, state == S.Stagger ? 35f : Mathf.Sin(Time.time * 8f) * 6f);
            // a lança gira na mão (pivô = mão): 0 = em pé, 90 = apontada para a frente
            if (lancer && spear != null && rig.ArmR != null)
                spear.rotation = transform.rotation * Quaternion.Euler(spearPitch, 0f, 0f);
            rig.SetEyes(glow, GoblinRig.Gold);
        }
    }
}
