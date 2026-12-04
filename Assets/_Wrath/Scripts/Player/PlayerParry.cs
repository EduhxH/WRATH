using System.Collections.Generic;
using UnityEngine;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Gore;

namespace Wrath.Player
{
    /// <summary>
    /// "Guarda do Éden" (F / botão do meio / RB): golpe rápido com a manopla, disponível com qualquer arma.
    /// - Projétil inimigo à frente: DEVOLVE (vai para onde a mira aponta, mais rápido, mais forte, explode).
    /// - Ataque corpo a corpo inimigo no momento certo (IParryable): interrompe e atordoa.
    /// - Nada para aparar: vira um soco que empurra.
    /// Parry cura e reduz o dano duro. Congela o tempo por um instante (o "momento" do parry).
    /// </summary>
    [RequireComponent(typeof(PlayerCamera))]
    public class PlayerParry : MonoBehaviour
    {
        public float cooldown = 0.32f;
        public float projectileRange = 4.5f;
        public float projectileAngle = 75f;
        public float meleeRange = 3.2f;
        public float healOnParry = 35f;
        public float hardDamageRestore = 40f;
        public float speedMultiplier = 2.2f;
        public float damageMultiplier = 3f;
        public float punchDamage = 12f;
        public float punchKnockback = 10f;
        public float parryHitstop = 0.14f;

        public float CooldownProgress => Mathf.Clamp01((Time.time - lastUse) / cooldown);

        WrathPlayer player;
        Transform fist;
        float lastUse = -10f;
        float punchT = 1f;

        static readonly Collider[] Overlap = new Collider[48];
        static readonly List<Projectile> Temp = new List<Projectile>();
        static readonly HashSet<IDamageable> Done = new HashSet<IDamageable>();
        static readonly HashSet<IParryable> DoneParry = new HashSet<IParryable>();

        void Start()
        {
            player = GetComponent<WrathPlayer>();
            BuildFist();
        }

        void BuildFist()
        {
            var cam = GetComponent<PlayerCamera>();
            var root = new GameObject("ParryFist").transform;
            root.SetParent(cam.ViewmodelRoot, false);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Gauntlet";
            go.transform.SetParent(root, false);
            go.transform.localScale = new Vector3(0.11f, 0.11f, 0.2f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.SwordBlade);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fist = root;
            fist.gameObject.SetActive(false);
        }

        void Update()
        {
            if (player == null || player.Health.IsDead || TimeController.Paused) return;

            if (WrathInput.ParryPressed && Time.time - lastUse >= cooldown)
                DoParry();

            // animação do soco
            if (punchT < 1f)
            {
                punchT = Mathf.Min(1f, punchT + Time.unscaledDeltaTime / 0.2f);
                float ext = Mathf.Sin(punchT * Mathf.PI);
                fist.localPosition = Vector3.Lerp(new Vector3(-0.3f, -0.35f, 0.2f), new Vector3(-0.08f, -0.18f, 0.75f), ext);
                fist.localRotation = Quaternion.Euler(0f, 10f * (1f - ext), 0f);
                if (punchT >= 1f) fist.gameObject.SetActive(false);
            }
        }

        void DoParry()
        {
            lastUse = Time.time;
            punchT = 0f;
            fist.gameObject.SetActive(true);

            Vector3 eye = player.EyePosition;
            Vector3 fwd = player.AimDirection;
            bool parried = false, stunned = false;
            Vector3 parryPoint = eye + fwd;

            // 1) projéteis
            Temp.Clear();
            Temp.AddRange(Projectile.Active);
            foreach (var p in Temp)
            {
                if (p == null || p.FromPlayer || !p.parryable) continue;
                Vector3 to = p.transform.position - eye;
                if (to.magnitude > projectileRange || Vector3.Angle(fwd, to) > projectileAngle) continue;
                Vector3 target = AssistedAimPoint();
                p.Parry(target - p.transform.position, gameObject, speedMultiplier, damageMultiplier);
                parried = true;
                parryPoint = p.transform.position;
            }

            // 2) ataques corpo a corpo inimigos
            int n = Physics.OverlapSphereNonAlloc(eye + fwd * meleeRange * 0.5f, meleeRange * 0.75f, Overlap, ~0, QueryTriggerInteraction.Ignore);
            Done.Clear();
            DoneParry.Clear();
            for (int i = 0; i < n; i++)
            {
                var pr = Overlap[i].GetComponentInParent<IParryable>();
                if (pr == null || !pr.CanBeParried || !DoneParry.Add(pr)) continue;
                Vector3 to = pr.ParryPoint - eye;
                if (to.magnitude > meleeRange + 2f || Vector3.Angle(fwd, to) > projectileAngle) continue;
                pr.OnParried(gameObject);
                parried = stunned = true;
                parryPoint = pr.ParryPoint;
            }

            if (parried)
            {
                Sfx.Play2D("player/parry_deflect", pitchJitter: 0.02f, priority: 0);
                if (stunned) Sfx.Play2D("player/parry_stun", delay: 0.06f, priority: 20);
                TimeController.Hitstop(parryHitstop);
                player.Health.Heal(healOnParry);
                player.Health.RestoreHardDamage(hardDamageRestore);
                player.Camera.AddTrauma(0.35f);
                player.Camera.Kick(-6f);
                GoreSystem.Sparks(parryPoint, -fwd, 25, new Color(1f, 0.85f, 0.4f));
                GameEvents.RaiseParried(parryPoint);
                return;
            }

            // 3) soco
            bool hit = false;
            for (int i = 0; i < n; i++)
            {
                var d = DamageUtil.Find(Overlap[i]);
                if (d == null || d.IsDead || d is PlayerHealth || Done.Contains(d)) continue;
                Vector3 p = Overlap[i].bounds.ClosestPoint(eye);
                if (Vector3.Distance(p, eye) > meleeRange) continue;
                Done.Add(d);
                d.TakeDamage(new DamageInfo(punchDamage, p, fwd + Vector3.up * 0.2f, DamageType.Melee, gameObject, true, punchKnockback, "punch"));
                hit = true;
            }
            if (hit)
            {
                Sfx.Play2D("player/parry_punch", priority: 30);
                TimeController.Hitstop(0.03f);
                player.Camera.AddTrauma(0.1f);
            }
            else Sfx.Play2D("weapons/sword_swing_01", 0.4f, 1.5f, priority: 160);   // soco no ar
        }

        /// <summary>Mira assistida: se algum inimigo estiver perto da mira, o projétil vai nele.</summary>
        Vector3 AssistedAimPoint()
        {
            Vector3 eye = player.EyePosition;
            Vector3 fwd = player.AimDirection;
            Vector3 best = player.AimPoint(400f);
            float bestAngle = 9f;
            foreach (var e in Enemies.EnemyHealth.All)
            {
                if (e == null || e.IsDead) continue;
                Vector3 c = e.AimPoint;
                float ang = Vector3.Angle(fwd, c - eye);
                if (ang < bestAngle) { bestAngle = ang; best = c; }
            }
            return best;
        }
    }
}
