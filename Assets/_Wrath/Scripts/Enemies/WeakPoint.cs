using System;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Enemies
{
    /// <summary>
    /// Ponto fraco de um inimigo: um collider extra que repassa o dano multiplicado para o EnemyHealth dono.
    /// Só conta tiro certeiro (hitscan e projéteis). Corpo a corpo e explosões acertam o corpo normalmente,
    /// assim um golpe não conta duas vezes. Pode seguir um ponto do modelo (ex.: a auréola do Anjo).
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class WeakPoint : MonoBehaviour, IDamageable
    {
        public EnemyHealth owner;
        public float multiplier = 2.5f;
        public string styleLabel = "WEAK POINT";
        public int stylePoints = 40;
        /// <summary>Se definido, o ponto fraco segue esta posição todo frame.</summary>
        public Func<Vector3> follow;

        float nextStyle;

        public bool IsDead => owner == null || owner.IsDead;

        public static WeakPoint Create(EnemyHealth owner, float radius, float multiplier, Func<Vector3> follow)
        {
            var go = new GameObject("WeakPoint");
            go.transform.SetParent(owner.transform, false);
            go.layer = owner.gameObject.layer;
            go.AddComponent<SphereCollider>().radius = radius;
            var w = go.AddComponent<WeakPoint>();
            w.owner = owner;
            w.multiplier = multiplier;
            w.follow = follow;
            if (follow != null) go.transform.position = follow();
            return w;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (owner == null || owner.IsDead || owner.Invulnerable) return;
            bool precise = info.Has(DamageType.Hitscan) || (info.Has(DamageType.Projectile) && !info.Has(DamageType.Explosion));
            if (!precise) return;
            info.Amount *= multiplier;
            owner.TakeDamage(info);
            if (info.FromPlayer && Time.time >= nextStyle)
            {
                nextStyle = Time.time + 0.6f;
                GameEvents.RaiseStyle(styleLabel, stylePoints);
            }
        }

        void LateUpdate()
        {
            if (follow != null) transform.position = follow();
        }
    }
}
