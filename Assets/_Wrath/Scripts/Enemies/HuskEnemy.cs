using UnityEngine;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Enemies
{
    /// <summary>
    /// "Casca" — inimigo básico (bucha de canhão). Corre até o jogador, prepara (olhos brilham = hora do parry)
    /// e dá um bote. Usado pelo anjo na fase 2 e reaproveitável nos níveis.
    /// Pode ser lançado ao ar pelo Air Combo (JuggleBody, adicionado sozinho): no ar ele não anda nem ataca, e ao cair
    /// se recupera (ou fica atordoado, se veio cravado pelo Aerial Slam).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(EnemyHealth))]
    public class HuskEnemy : MonoBehaviour, IParryable
    {
        public float moveSpeed = 8f;
        public float attackRange = 3.4f;
        public float windupTime = 0.55f;
        public float lungeSpeed = 22f;
        public float lungeTime = 0.22f;
        public float recoverTime = 0.6f;
        public float attackDamage = 20f;
        public float gravity = 30f;
        [Tooltip("Saco de pancada para testes (menu WRATH → Testes): não anda nem ataca, só encara o jogador.")]
        public bool trainingDummy;

        enum S { Spawning, Chase, Windup, Lunge, Recover, Stagger }
        S state = S.Spawning;
        float stateT;
        CharacterController cc;
        EnemyHealth health;
        JuggleBody juggle;
        Transform visual, armL, armR, legL, legR, head;
        Renderer[] eyes;
        Vector3 velocity;
        Vector3 knock;
        Vector3 lungeDir;
        bool hitPlayer;
        float walkPhase;
        float nextGrowl;
        MaterialPropertyBlock mpb;

        /// <summary>Cria uma Casca em runtime (sem prefab).</summary>
        public static HuskEnemy Spawn(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Husk");
            go.transform.SetPositionAndRotation(position, rotation);
            return go.AddComponent<HuskEnemy>();
        }

        public bool CanBeParried => !Airborne && ((state == S.Windup && stateT > windupTime - 0.3f) || state == S.Lunge);
        /// <summary>No ar pelo Air Combo (o JuggleBody move o corpo).</summary>
        public bool Airborne => juggle != null && juggle.IsAirborne;
        public Vector3 ParryPoint => transform.position + Vector3.up * 1.3f;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.45f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.stepOffset = 0.4f;
            health = GetComponent<EnemyHealth>();
            if (health.displayName == "HUSK" || string.IsNullOrEmpty(health.displayName))
            {
                health.displayName = "HUSK";
                health.ResetHealth(55f);
                health.styleValue = 80;
            }
            mpb = new MaterialPropertyBlock();
            visual = transform.Find("Visual");
            if (visual == null) BuildVisual();
            health.CacheRenderers();
            juggle = GetComponent<JuggleBody>();
            if (juggle == null) juggle = gameObject.AddComponent<JuggleBody>();
            juggle.gravity = gravity;
            juggle.LaunchBlocked = true;   // só depois de sair do chão
        }

        void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            juggle.Launched += OnLaunched;
            juggle.Landed += OnLanded;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            juggle.Launched -= OnLaunched;
            juggle.Landed -= OnLanded;
        }

        void Start()
        {
            // sai do chão rosnando
            Sfx.Play("enemies/husk_growl", transform.position, range: 35f, follow: transform, maxInstances: 3, priority: 90);
            nextGrowl = Time.time + Random.Range(2.5f, 5f);
        }

        void OnDied(DamageInfo info) =>
            Sfx.Play("enemies/husk_death", transform.position + Vector3.up, range: 40f, maxInstances: 3, priority: 60);

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var torso = Part(visual, PrimitiveType.Capsule, WrathMaterials.HuskFlesh, new Vector3(0f, 1.15f, 0f), new Vector3(15f, 0f, 0f), new Vector3(0.75f, 0.55f, 0.5f));
            head = Part(visual, PrimitiveType.Sphere, WrathMaterials.HuskFlesh, new Vector3(0f, 1.72f, 0.18f), Vector3.zero, new Vector3(0.42f, 0.48f, 0.42f));
            var eyeL = Part(head, PrimitiveType.Sphere, WrathMaterials.EyeGlow, new Vector3(-0.2f, 0.08f, 0.42f), Vector3.zero, Vector3.one * 0.18f);
            var eyeR = Part(head, PrimitiveType.Sphere, WrathMaterials.EyeGlow, new Vector3(0.2f, 0.08f, 0.42f), Vector3.zero, Vector3.one * 0.18f);
            eyes = new[] { eyeL.GetComponent<Renderer>(), eyeR.GetComponent<Renderer>() };
            armL = Pivot(visual, new Vector3(-0.48f, 1.5f, 0f));
            armR = Pivot(visual, new Vector3(0.48f, 1.5f, 0f));
            Part(armL, PrimitiveType.Cube, WrathMaterials.HuskFlesh, new Vector3(0f, -0.5f, 0.05f), Vector3.zero, new Vector3(0.16f, 1.0f, 0.16f));
            Part(armR, PrimitiveType.Cube, WrathMaterials.HuskFlesh, new Vector3(0f, -0.5f, 0.05f), Vector3.zero, new Vector3(0.16f, 1.0f, 0.16f));
            // garras
            Part(armL, PrimitiveType.Cube, WrathMaterials.Bone, new Vector3(0f, -1.05f, 0.1f), new Vector3(20f, 0f, 0f), new Vector3(0.05f, 0.25f, 0.05f));
            Part(armR, PrimitiveType.Cube, WrathMaterials.Bone, new Vector3(0f, -1.05f, 0.1f), new Vector3(20f, 0f, 0f), new Vector3(0.05f, 0.25f, 0.05f));
            legL = Pivot(visual, new Vector3(-0.2f, 0.8f, 0f));
            legR = Pivot(visual, new Vector3(0.2f, 0.8f, 0f));
            Part(legL, PrimitiveType.Cube, WrathMaterials.HuskFlesh, new Vector3(0f, -0.4f, 0f), Vector3.zero, new Vector3(0.2f, 0.8f, 0.2f));
            Part(legR, PrimitiveType.Cube, WrathMaterials.HuskFlesh, new Vector3(0f, -0.4f, 0f), Vector3.zero, new Vector3(0.2f, 0.8f, 0.2f));
            // costelas expostas
            for (int i = 0; i < 3; i++)
                Part(torso, PrimitiveType.Cube, WrathMaterials.Bone, new Vector3(0f, 0.2f - i * 0.25f, 0.45f), Vector3.zero, new Vector3(0.9f, 0.06f, 0.1f));
        }

        static Transform Pivot(Transform parent, Vector3 pos)
        {
            var t = new GameObject("Pivot").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static Transform Part(Transform parent, PrimitiveType type, string mat, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = WrathMaterials.Get(mat);
            return go.transform;
        }

        void OnDamaged(DamageInfo info)
        {
            if (Airborne) return;   // no ar o JuggleBody cuida do empurrão
            Vector3 k = info.Direction; k.y = 0f;
            knock += k.normalized * info.Knockback;
            if (info.Knockback >= 10f && state != S.Stagger) { state = S.Recover; stateT = 0f; }
        }

        /// <summary>Lançado: o bote é cancelado e ele grita.</summary>
        void OnLaunched()
        {
            state = S.Recover;
            stateT = 0f;
            knock = Vector3.zero;
            velocity = Vector3.zero;
            Sfx.Play("enemies/husk_growl", transform.position + Vector3.up, pitch: 1.35f, range: 35f, follow: transform, maxInstances: 2, priority: 90, minInterval: 0.3f);
        }

        /// <summary>De volta ao chão: levanta (Recover) ou, cravado pelo Aerial Slam, fica atordoado (Stagger: dano em dobro).</summary>
        void OnLanded(bool spiked)
        {
            if (health.IsDead) return;
            SetState(spiked ? S.Stagger : S.Recover);
            knock = Vector3.zero;
            velocity = Vector3.zero;
        }

        public void OnParried(GameObject parrier)
        {
            state = S.Stagger;
            stateT = 0f;
            Vector3 dir = transform.position - parrier.transform.position; dir.y = 0f;
            knock += dir.normalized * 14f;
            health.TakeDamage(new DamageInfo(30f, ParryPoint, dir, DamageType.Melee | DamageType.Parried, parrier, true, 0f, "parry"));
        }

        void Update()
        {
            if (health.IsDead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // no ar (Air Combo): o JuggleBody move o corpo; aqui só a pose de quem foi arremessado
            if (Airborne)
            {
                knock = Vector3.zero;
                velocity = Vector3.zero;
                Animate(dt);
                return;
            }
            stateT += dt;

            var player = WrathPlayer.Instance;
            bool hasTarget = player != null && !player.Health.IsDead;
            Vector3 toPlayer = hasTarget ? player.transform.position - transform.position : transform.forward;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dirToPlayer = dist > 0.01f ? toPlayer / dist : transform.forward;

            Vector3 move = Vector3.zero;
            health.DamageTakenMultiplier = state == S.Stagger ? 2f : 1f;

            switch (state)
            {
                case S.Spawning:
                    visual.localPosition = new Vector3(0f, Mathf.Lerp(-2f, 0f, Mathf.Clamp01(stateT / 0.6f)), 0f);
                    if (stateT >= 0.6f) { juggle.LaunchBlocked = false; SetState(S.Chase); }
                    break;

                case S.Chase:
                    if (!hasTarget) break;
                    if (trainingDummy) { Face(dirToPlayer, 360f); break; }
                    move = (dirToPlayer + Separation()).normalized * moveSpeed;
                    Face(dirToPlayer, 720f);
                    if (dist < attackRange) SetState(S.Windup);
                    else if (Time.time >= nextGrowl)
                    {
                        nextGrowl = Time.time + Random.Range(3f, 6f);
                        Sfx.Play("enemies/husk_growl", transform.position, range: 35f, follow: transform, maxInstances: 2, priority: 110, minInterval: 0.6f);
                    }
                    break;

                case S.Windup:
                    Face(dirToPlayer, 360f);
                    if (stateT >= windupTime)
                    {
                        lungeDir = dirToPlayer;
                        hitPlayer = false;
                        SetState(S.Lunge);
                    }
                    break;

                case S.Lunge:
                    move = lungeDir * lungeSpeed;
                    if (!hitPlayer && hasTarget && Vector3.Distance(player.Center, transform.position + Vector3.up) < 1.7f)
                    {
                        hitPlayer = true;
                        player.Health.TakeDamage(new DamageInfo(attackDamage, player.Center, lungeDir, DamageType.Melee, gameObject, false, 10f, "husk"));
                    }
                    if (stateT >= lungeTime) SetState(S.Recover);
                    break;

                case S.Recover:
                    if (stateT >= recoverTime) SetState(S.Chase);
                    break;

                case S.Stagger:
                    if (stateT >= 1.2f) SetState(S.Chase);
                    break;
            }

            // gravidade + knockback
            velocity.x = move.x + knock.x;
            velocity.z = move.z + knock.z;
            velocity.y = cc.isGrounded ? -2f : velocity.y - gravity * dt;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 40f * dt);
            if (state != S.Spawning) cc.Move(velocity * dt);

            Animate(dt);
        }

        void SetState(S s)
        {
            state = s;
            stateT = 0f;
            // o aviso do bote (hora do parry) cresce e termina junto com a preparação
            if (s == S.Windup)
                Sfx.Play("enemies/husk_windup", transform.position, range: 40f, follow: transform, fitTo: windupTime, pitchJitter: 0.02f, maxInstances: 3, priority: 25);
            else if (s == S.Lunge)
                Sfx.Play("enemies/husk_lunge", transform.position, range: 35f, follow: transform, maxInstances: 3, priority: 40);
        }

        void Face(Vector3 dir, float degPerSec)
        {
            if (dir.sqrMagnitude < 0.001f) return;
            var target = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degPerSec * Time.deltaTime);
        }

        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            foreach (var e in EnemyHealth.All)
            {
                if (e == null || e == health || e.IsDead) continue;
                Vector3 d = transform.position - e.transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m < 2f && m > 0.01f) push += d / m * (2f - m) * 0.6f;
            }
            return push;
        }

        void Animate(float dt)
        {
            if (armL == null) return;
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            walkPhase += dt * speed * 1.4f;
            float swing = Mathf.Sin(walkPhase) * Mathf.Clamp01(speed / moveSpeed) * 35f;
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            float armPitch = -swing * 0.6f;
            float glow = 1f;
            if (Airborne)
            {
                // arremessado: braços para cima se debatendo, pernas soltas, cabeça para trás
                float flail = Mathf.Sin(Time.time * 18f);
                armL.localRotation = Quaternion.Euler(-140f + flail * 20f, 0f, 25f);
                armR.localRotation = Quaternion.Euler(-140f - flail * 20f, 0f, -25f);
                legL.localRotation = Quaternion.Euler(25f + flail * 15f, 0f, 0f);
                legR.localRotation = Quaternion.Euler(-10f - flail * 15f, 0f, 0f);
                if (head != null) head.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                SetEyeGlow(juggle.IsSpiked ? 4f : 2f);
                return;
            }
            switch (state)
            {
                case S.Windup:
                    armPitch = Mathf.Lerp(0f, -150f, Mathf.Clamp01(stateT / windupTime));
                    glow = 1f + 3f * Mathf.Clamp01(stateT / windupTime);
                    break;
                case S.Lunge: armPitch = -70f; glow = 4f; break;
                case S.Stagger: armPitch = 40f; break;
            }
            armL.localRotation = Quaternion.Euler(armPitch, 0f, 8f);
            armR.localRotation = Quaternion.Euler(armPitch, 0f, -8f);
            if (head != null) head.localRotation = Quaternion.Euler(state == S.Stagger ? 35f : Mathf.Sin(Time.time * 7f) * 6f, 0f, 0f);

            SetEyeGlow(glow);
        }

        void SetEyeGlow(float glow)
        {
            if (eyes == null) return;
            mpb.SetColor("_BaseColor", new Color(1f, 0.1f, 0.05f) * 5f * glow);
            foreach (var e in eyes) if (e != null) e.SetPropertyBlock(mpb);
        }
    }
}
