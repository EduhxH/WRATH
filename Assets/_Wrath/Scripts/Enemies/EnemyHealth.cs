using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Gore;

namespace Wrath.Enemies
{
    /// <summary>
    /// Vida de qualquer inimigo. Ao tomar dano: jorra sangue (que cura o jogador se ele estiver perto),
    /// pisca branco e dispara eventos (estilo, HUD). Ao morrer: explode em gibs (exceto chefes, que
    /// cuidam da própria morte).
    /// </summary>
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        public static readonly List<EnemyHealth> All = new List<EnemyHealth>();

        public string displayName = "HUSK";
        public float maxHealth = 60f;
        public int styleValue = 100;
        public bool isBoss;
        [Tooltip("Fração do dano que vira cura para o jogador (via sangue).")]
        public float healMultiplier = 0.45f;
        public int gibCount = 14;
        public float gibScale = 1f;
        public float aimHeight = 1.2f;
        public bool destroyOnDeath = true;
        [Tooltip("Pedra (estátuas): sem sangue, sem cura, quebra em poeira e lascas de pedra.")]
        public bool stone;

        public float Health { get; private set; }
        public bool IsDead { get; private set; }
        public bool Invulnerable { get; set; }
        public float DamageTakenMultiplier { get; set; } = 1f;
        public float LastDamageTime { get; private set; } = -10f;
        public Vector3 AimPoint => transform.position + Vector3.up * aimHeight;
        public float Normalized => maxHealth > 0f ? Health / maxHealth : 0f;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        Renderer[] flashRenderers;
        Material[][] originalMaterials;
        Coroutine flashRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void Awake()
        {
            Health = maxHealth;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>
        /// Troca a vida sem dano: sem sangue, flash nem eventos. Para a barra de chefe de um alvo composto
        /// (o Colosso do Ato 4: a vida é a soma dos Sigilos). 0 = morto.
        /// </summary>
        public void SetHealth(float value)
        {
            Health = Mathf.Clamp(value, 0f, maxHealth);
            IsDead = Health <= 0f;
            LastDamageTime = Time.time;
        }

        public void ResetHealth(float newMax)
        {
            maxHealth = newMax;
            Health = newMax;
            IsDead = false;
        }

        /// <summary>Recolhe os renderers para o flash de dano (chame de novo se o visual mudar).</summary>
        public void CacheRenderers()
        {
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
            flashRenderers = list.ToArray();
            originalMaterials = new Material[flashRenderers.Length][];
            for (int i = 0; i < flashRenderers.Length; i++) originalMaterials[i] = flashRenderers[i].sharedMaterials;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || Invulnerable) return;
            float amount = Mathf.Max(0f, info.Amount * DamageTakenMultiplier);
            if (amount <= 0f) return;
            info.Amount = amount;

            Health -= amount;
            LastDamageTime = Time.time;

            if (stone)
                GoreSystem.Sparks(info.Point, -info.Direction, Mathf.Clamp(Mathf.RoundToInt(amount / 4f), 4, 14), new Color(0.75f, 0.72f, 0.66f));
            else
            {
                float heal = info.FromPlayer ? amount * healMultiplier : 0f;
                Vector3 sprayDir = info.Direction + Vector3.up * 0.3f;
                GoreSystem.Blood(info.Point, sprayDir, amount, heal);
            }
            Flash();

            if (info.FromPlayer) GameEvents.RaiseHitConfirmed();
            GameEvents.RaiseEnemyDamaged(this, info);
            Damaged?.Invoke(info);

            if (Health <= 0f) Die(info);
        }

        public void Kill(DamageInfo info)
        {
            if (IsDead) return;
            info.Amount = Health + 1f;
            Invulnerable = false;
            TakeDamage(info);
        }

        void Die(DamageInfo info)
        {
            IsDead = true;
            Health = 0f;
            if (info.FromPlayer) GameEvents.RaiseKillConfirmed();
            GameEvents.RaiseEnemyKilled(this, info);
            Died?.Invoke(info);

            if (!isBoss)
            {
                if (stone) Crumble();
                else GoreSystem.Explode(AimPoint, gibScale, gibCount);
                if (destroyOnDeath) Destroy(gameObject);
            }
        }

        /// <summary>Estátua quebrando: poeira no chão, lascas de pedra e o estalo de pedra (nada de sangue).</summary>
        void Crumble()
        {
            Sfx.Play("weapons/impact_stone", AimPoint, 1f, 0.6f, 40f, maxInstances: 3, priority: 60);
            Sfx.Play("player/slam_impact", transform.position, 0.6f, 1.3f, 40f, maxInstances: 2, priority: 80);
            GoreSystem.Dust(transform.position, 1.2f * gibScale);
            for (int i = 0; i < 3; i++)
                GoreSystem.Sparks(AimPoint + UnityEngine.Random.insideUnitSphere * 0.4f, UnityEngine.Random.onUnitSphere + Vector3.up, 12, new Color(0.7f, 0.68f, 0.62f));
        }

        void Flash()
        {
            if (!isActiveAndEnabled) return;
            if (flashRenderers == null) CacheRenderers();
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine());
        }

        IEnumerator FlashRoutine()
        {
            var flash = WrathMaterials.Get(WrathMaterials.Flash);
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] == null) continue;
                var mats = new Material[originalMaterials[i].Length];
                for (int j = 0; j < mats.Length; j++) mats[j] = flash;
                flashRenderers[i].sharedMaterials = mats;
            }
            yield return new WaitForSecondsRealtime(0.06f);
            RestoreMaterials();
            flashRoutine = null;
        }

        void RestoreMaterials()
        {
            if (flashRenderers == null) return;
            for (int i = 0; i < flashRenderers.Length; i++)
                if (flashRenderers[i] != null) flashRenderers[i].sharedMaterials = originalMaterials[i];
        }

        void OnDestroy() => RestoreMaterials();
    }
}
