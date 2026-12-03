using System;
using UnityEngine;

namespace Wrath.Core
{
    [Flags]
    public enum DamageType
    {
        None = 0,
        Melee = 1 << 0,
        Hitscan = 1 << 1,
        Projectile = 1 << 2,
        Explosion = 1 << 3,
        Parried = 1 << 4,     // projétil/ataque devolvido com parry
        Slam = 1 << 5,
        Thrust = 1 << 6,      // estocada da Espada do Éden
        Environment = 1 << 7,
    }

    public struct DamageInfo
    {
        public float Amount;
        public Vector3 Point;
        public Vector3 Direction;   // direção do golpe (do atacante para a vítima)
        public float Knockback;
        public DamageType Type;
        public GameObject Source;
        public bool FromPlayer;
        public string WeaponId;

        public DamageInfo(float amount, Vector3 point, Vector3 direction, DamageType type, GameObject source, bool fromPlayer, float knockback = 0f, string weaponId = null)
        {
            Amount = amount;
            Point = point;
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            Type = type;
            Source = source;
            FromPlayer = fromPlayer;
            Knockback = knockback;
            WeaponId = weaponId;
        }

        public bool Has(DamageType t) => (Type & t) != 0;
    }

    public interface IDamageable
    {
        void TakeDamage(DamageInfo info);
        bool IsDead { get; }
    }

    /// <summary>Algo que pode ser interrompido por um parry (ataques corpo a corpo dos inimigos).</summary>
    public interface IParryable
    {
        bool CanBeParried { get; }
        Vector3 ParryPoint { get; }
        void OnParried(GameObject parrier);
    }

    public static class DamageUtil
    {
        static readonly Collider[] OverlapBuffer = new Collider[64];

        /// <summary>Busca o IDamageable dono de um collider (procura nos pais).</summary>
        public static IDamageable Find(Collider c)
        {
            if (c == null) return null;
            return c.GetComponentInParent<IDamageable>();
        }

        /// <summary>
        /// OverlapSphere que retorna cada IDamageable uma única vez (vários colliders do mesmo inimigo contam como um).
        /// </summary>
        public static int OverlapDamageables(Vector3 center, float radius, IDamageable[] results, int layerMask = ~0)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, OverlapBuffer, layerMask, QueryTriggerInteraction.Ignore);
            int count = 0;
            for (int i = 0; i < n && count < results.Length; i++)
            {
                var d = Find(OverlapBuffer[i]);
                if (d == null) continue;
                bool dup = false;
                for (int j = 0; j < count; j++)
                    if (ReferenceEquals(results[j], d)) { dup = true; break; }
                if (!dup) results[count++] = d;
            }
            return count;
        }

        public static Vector3 PositionOf(IDamageable d)
        {
            var mb = d as Component;
            return mb != null ? mb.transform.position : Vector3.zero;
        }
    }
}
