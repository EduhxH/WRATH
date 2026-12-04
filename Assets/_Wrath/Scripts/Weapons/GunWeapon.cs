using System.Collections.Generic;
using UnityEngine;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Weapons
{
    /// <summary>
    /// Arma de fogo configurável (hitscan ou projétil). Os presets reproduzem o arsenal clássico do Quake:
    /// Escopeta (hitscan com chumbo), Pregadora (pregos automáticos), Lança-Foguetes (explosão + rocket jump).
    /// Para usar um .mdl do LibreQuake: ponha o modelo importado como filho da arma, arraste para "model" e zere
    /// holdPosition/holdEuler. O MdlAnimator é achado sozinho; o tiro toca os frames fireFrameStart..(padrão do Quake: 1..N).
    /// O menu WRATH > Criar Arena Demo já faz isso quando os .mdl estão em ThirdParty/LibreQuake.
    /// </summary>
    public class GunWeapon : Weapon
    {
        public enum Preset { Shotgun, Nailgun, RocketLauncher }

        [Header("Disparo")]
        public bool hitscan = true;
        public bool automatic;
        public float fireInterval = 0.8f;
        public int pellets = 1;
        public float spreadDegrees;
        public float damage = 10f;
        public float range = 250f;
        public float knockback = 2f;

        [Header("Projétil (se não for hitscan)")]
        public ProjectileKind projectileKind = ProjectileKind.Nail;
        public float projectileSpeed = 90f;
        public float explosionRadius;
        public float explosionDamage;

        [Header("Sensação")]
        public float recoilDegrees = 3f;
        public float kickBack = 0.1f;
        public float screenShake = 0.08f;
        public Color flashColor = new Color(1f, 0.7f, 0.3f);
        public Preset placeholderShape = Preset.Shotgun;

        [Header("Som")]
        [Tooltip("Som do tiro (Resources/Audio/...). Vazio = weapons/<weaponId>_fire.")]
        public string fireSound = "";

        [Header("Quake MDL (opcional)")]
        public Quake.MdlAnimator mdlAnimator;
        [Tooltip("Nome de uma clip de tiro. Vazio = usa a faixa de frames abaixo.")]
        public string fireAnimation = "";
        [Tooltip("Primeiro frame do tiro. Nas armas do Quake: 0 = repouso, 1..N = tiro.")]
        public int fireFrameStart = 1;
        [Tooltip("Quantos frames tem o tiro. 0 = até o último frame do modelo.")]
        public int fireFrameCount = 0;
        [Tooltip("Velocidade da animação de tiro (o Quake usa 10 fps). Armas automáticas avançam 1 frame por tiro.")]
        public float fireAnimationFps = 10f;

        Transform muzzle;
        bool fireLoop;
        MuzzleFlash flash;
        float nextFire;
        float kick;
        Transform spinner;
        float spin;
        string fireKey;

        readonly Dictionary<IDamageable, float> pelletDamage = new Dictionary<IDamageable, float>();
        readonly Dictionary<IDamageable, Vector3> pelletPoint = new Dictionary<IDamageable, Vector3>();

        public static void ApplyPreset(GunWeapon g, Preset p)
        {
            g.placeholderShape = p;
            switch (p)
            {
                case Preset.Shotgun:
                    g.weaponId = "shotgun"; g.displayName = "SHOTGUN";
                    g.hitscan = true; g.automatic = false; g.fireInterval = 0.85f;
                    g.pellets = 12; g.spreadDegrees = 6.5f; g.damage = 7.5f; g.knockback = 1.2f;
                    g.recoilDegrees = 5f; g.kickBack = 0.16f; g.screenShake = 0.16f;
                    g.flashColor = new Color(1f, 0.7f, 0.3f);
                    g.holdPosition = new Vector3(0.26f, -0.3f, 0.5f);
                    break;
                case Preset.Nailgun:
                    g.weaponId = "nailgun"; g.displayName = "NAILGUN";
                    g.hitscan = false; g.automatic = true; g.fireInterval = 0.07f;
                    g.pellets = 1; g.spreadDegrees = 1.8f; g.damage = 7f; g.knockback = 0.3f;
                    g.projectileKind = ProjectileKind.Nail; g.projectileSpeed = 110f;
                    g.recoilDegrees = 0.6f; g.kickBack = 0.03f; g.screenShake = 0.02f;
                    g.flashColor = new Color(1f, 0.5f, 0.2f);
                    g.holdPosition = new Vector3(0.26f, -0.3f, 0.48f);
                    break;
                case Preset.RocketLauncher:
                    g.weaponId = "rocket"; g.displayName = "ROCKET LAUNCHER";
                    g.hitscan = false; g.automatic = false; g.fireInterval = 0.9f;
                    g.pellets = 1; g.spreadDegrees = 0f; g.damage = 45f; g.knockback = 4f;
                    g.projectileKind = ProjectileKind.Rocket; g.projectileSpeed = 48f;
                    g.explosionRadius = 4.5f; g.explosionDamage = 55f;
                    g.recoilDegrees = 4f; g.kickBack = 0.18f; g.screenShake = 0.14f;
                    g.flashColor = new Color(1f, 0.45f, 0.15f);
                    g.holdPosition = new Vector3(0.3f, -0.34f, 0.45f);
                    break;
            }
        }

        protected override Transform BuildPlaceholder(Transform parent)
        {
            var root = new GameObject("GunModel").transform;
            root.SetParent(parent, false);
            switch (placeholderShape)
            {
                case Preset.Shotgun:
                    Part(root, PrimitiveType.Cylinder, WrathMaterials.Gun, new Vector3(-0.035f, 0.02f, 0.28f), new Vector3(90f, 0f, 0f), new Vector3(0.06f, 0.28f, 0.06f), "BarrelL");
                    Part(root, PrimitiveType.Cylinder, WrathMaterials.Gun, new Vector3(0.035f, 0.02f, 0.28f), new Vector3(90f, 0f, 0f), new Vector3(0.06f, 0.28f, 0.06f), "BarrelR");
                    Part(root, PrimitiveType.Cube, WrathMaterials.SwordHilt, new Vector3(0f, -0.03f, 0.05f), Vector3.zero, new Vector3(0.14f, 0.1f, 0.3f), "Receiver");
                    Part(root, PrimitiveType.Cube, WrathMaterials.SwordHilt, new Vector3(0f, -0.09f, -0.15f), new Vector3(-15f, 0f, 0f), new Vector3(0.1f, 0.12f, 0.24f), "Stock");
                    muzzle = Empty(root, "Muzzle", new Vector3(0f, 0.02f, 0.58f));
                    break;
                case Preset.Nailgun:
                    spinner = Empty(root, "Spinner", new Vector3(0f, 0.02f, 0.2f));
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f;
                        Part(spinner, PrimitiveType.Cylinder, WrathMaterials.Gun, new Vector3(Mathf.Cos(a) * 0.035f, Mathf.Sin(a) * 0.035f, 0.1f), new Vector3(90f, 0f, 0f), new Vector3(0.03f, 0.22f, 0.03f), "Barrel" + i);
                    }
                    Part(root, PrimitiveType.Cube, WrathMaterials.Gun, new Vector3(0f, -0.02f, 0f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.3f), "Body");
                    Part(root, PrimitiveType.Cylinder, WrathMaterials.Rocket, new Vector3(0f, -0.02f, 0.05f), new Vector3(90f, 0f, 0f), new Vector3(0.15f, 0.04f, 0.15f), "Coil");
                    muzzle = Empty(root, "Muzzle", new Vector3(0f, 0.02f, 0.55f));
                    break;
                case Preset.RocketLauncher:
                    Part(root, PrimitiveType.Cylinder, WrathMaterials.Gun, new Vector3(0f, 0.03f, 0.15f), new Vector3(90f, 0f, 0f), new Vector3(0.16f, 0.42f, 0.16f), "Tube");
                    Part(root, PrimitiveType.Cylinder, WrathMaterials.Rocket, new Vector3(0f, 0.03f, 0.5f), new Vector3(90f, 0f, 0f), new Vector3(0.19f, 0.04f, 0.19f), "Ring");
                    Part(root, PrimitiveType.Cube, WrathMaterials.SwordHilt, new Vector3(0f, -0.1f, 0.0f), new Vector3(15f, 0f, 0f), new Vector3(0.06f, 0.14f, 0.07f), "Grip");
                    muzzle = Empty(root, "Muzzle", new Vector3(0f, 0.03f, 0.6f));
                    break;
            }
            return root;
        }

        protected override void OnInitialized()
        {
            if (mdlAnimator == null && model != null) mdlAnimator = model.GetComponentInChildren<Quake.MdlAnimator>(true);
            if (muzzle == null)
            {
                muzzle = model.Find("Muzzle");
                if (muzzle == null) muzzle = Empty(model, "Muzzle", new Vector3(0f, 0f, 0.5f));
            }
            flash = MuzzleFlash.Create(muzzle, flashColor);
            fireKey = string.IsNullOrEmpty(fireSound) ? "weapons/" + weaponId + "_fire" : fireSound;
        }

        public override void Tick()
        {
            bool trigger = automatic ? WrathInput.FireHeld : WrathInput.FirePressed;
            if (trigger && Time.time >= nextFire) Fire();
            if (fireLoop && !trigger) StopFireLoop();
        }

        public override void OnUnequip()
        {
            StopFireLoop();
            base.OnUnequip();
        }

        void PlayFireAnimation()
        {
            if (mdlAnimator == null) return;
            if (automatic)
            {
                // automática: a animação gira em loop enquanto o gatilho está apertado (1 frame por tiro)
                if (fireLoop && mdlAnimator.IsPlaying) return;
                fireLoop = StartFireClip(true, 1f / Mathf.Max(0.01f, fireInterval));
            }
            else StartFireClip(false, fireAnimationFps);
        }

        bool StartFireClip(bool loop, float fps)
        {
            if (!string.IsNullOrEmpty(fireAnimation) && mdlAnimator.Play(fireAnimation, loop, fps)) return true;
            return mdlAnimator.PlayFrames(fireFrameStart, fireFrameCount, loop, fps);
        }

        void StopFireLoop()
        {
            if (!fireLoop) return;
            fireLoop = false;
            if (mdlAnimator != null) mdlAnimator.StopAndIdle();
        }

        /// <summary>
        /// Posição do cano no mundo em escala real. O viewmodel é encolhido em volta do olho (PlayerWeapons.viewmodelScale)
        /// para não atravessar paredes; projéteis e traçantes saem de onde o cano estaria sem esse encolhimento.
        /// </summary>
        Vector3 MuzzleWorld(Vector3 eye)
        {
            float s = player.Weapons != null ? player.Weapons.ViewmodelScale : 1f;
            return eye + (muzzle.position - eye) / Mathf.Max(0.05f, s);
        }

        void Fire()
        {
            nextFire = Time.time + fireInterval;
            Vector3 origin = player.EyePosition;
            Vector3 aim = player.AimDirection;

            if (hitscan) FireHitscan(origin, aim);
            else FireProjectile(origin, aim);

            kick = 1f;
            player.Camera.AddRecoil(recoilDegrees);
            player.Camera.AddTrauma(screenShake);
            if (flash != null) flash.Fire();
            Sfx.Play2D(fireKey, pitchJitter: automatic ? 0.06f : 0.03f, maxInstances: automatic ? 4 : 2, priority: 40, minInterval: 0f);
            PlayFireAnimation();
        }

        void FireHitscan(Vector3 origin, Vector3 aim)
        {
            pelletDamage.Clear();
            pelletPoint.Clear();
            int wallSounds = 0;   // poucas batidas por tiro: 12 chumbos = 12 sons embolados
            for (int i = 0; i < pellets; i++)
            {
                Vector3 dir = Spread(aim, spreadDegrees);
                Vector3 end = origin + dir * range;
                if (Physics.Raycast(origin, dir, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var d = DamageUtil.Find(hit.collider);
                    if (d != null && !d.IsDead)
                    {
                        pelletDamage.TryGetValue(d, out float acc);
                        pelletDamage[d] = acc + damage;
                        if (!pelletPoint.ContainsKey(d)) pelletPoint[d] = hit.point;
                    }
                    else
                    {
                        GoreSystem.Sparks(hit.point, hit.normal, 3);
                        if (wallSounds < 3 && (pellets == 1 || Random.value < 0.5f))
                        {
                            ImpactAudio.Surface(hit.point, 0.8f, 1f, 0.015f * wallSounds);
                            wallSounds++;
                        }
                    }
                }
                TracerFX.Spawn(MuzzleWorld(origin), end,pellets > 1 ? 0.035f : 0.06f);
            }
            // agrupa o dano por alvo (um evento de dano por tiro em vez de 12)
            foreach (var kv in pelletDamage)
            {
                if (kv.Key.IsDead) continue;
                Vector3 p = pelletPoint[kv.Key];
                ImpactAudio.Target(kv.Key, p, kv.Value);
                kv.Key.TakeDamage(new DamageInfo(kv.Value, p, aim, DamageType.Hitscan, player.gameObject, true, knockback * (kv.Value / damage), weaponId));
            }
        }

        void FireProjectile(Vector3 origin, Vector3 aim)
        {
            // projéteis saem do cano mas convergem para onde a mira aponta
            Vector3 target = player.AimPoint(400f);
            Vector3 spawn = MuzzleWorld(origin);
            // se o cano estiver dentro de uma parede, nasce na câmera
            if (Physics.Linecast(origin, spawn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) spawn = origin;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 dir = Spread((target - spawn).normalized, spreadDegrees);
                var p = Projectile.Spawn(projectileKind, spawn, dir, projectileSpeed, damage, player.gameObject, true);
                p.knockback = knockback;
                p.explosionRadius = explosionRadius;
                p.explosionDamage = explosionDamage;
                p.weaponId = weaponId;
                p.lifetime = Mathf.Max(2f, range / Mathf.Max(projectileSpeed, 1f));
            }
        }

        static Vector3 Spread(Vector3 dir, float degrees)
        {
            if (degrees <= 0f) return dir;
            Vector2 r = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
            Quaternion q = Quaternion.LookRotation(dir);
            return (dir + q * new Vector3(r.x, r.y, 0f)).normalized;
        }

        void LateUpdate()
        {
            if (pivot == null) return;
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * (automatic ? 12f : 5f));
            float k = kick * kick;
            pivot.localPosition = holdPosition + new Vector3(0f, 0.02f * k, -kickBack * k);
            pivot.localRotation = Quaternion.Euler(holdEuler + new Vector3(-recoilDegrees * 3f * k, 0f, 0f));

            if (spinner != null)
            {
                bool firing = automatic && WrathInput.FireHeld && IsEquipped;
                spin = Mathf.MoveTowards(spin, firing ? 1500f : 0f, Time.deltaTime * 3000f);
                spinner.Rotate(0f, 0f, spin * Time.deltaTime, Space.Self);
            }
        }
    }
}
