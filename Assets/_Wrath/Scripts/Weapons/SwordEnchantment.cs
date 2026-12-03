using System;
using UnityEngine;

namespace Wrath.Weapons
{
    public enum EnchantEffect
    {
        None,
        RadiantWave,   // golpe final do combo dispara uma onda de luz que atravessa inimigos
        Bloodthirst,   // cura extra ao acertar com a espada
        Wrathfire,     // estocada explode no impacto
    }

    /// <summary>
    /// Relíquia deixada por cada anjo caído. Encanta a Espada do Éden (9 no total, uma por círculo).
    /// No chefe final, as 9 juntas deixam a espada forte o bastante para matar a criatura de 3 cabeças.
    /// </summary>
    [Serializable]
    public class SwordEnchantment
    {
        public string name = "RELIC";
        [TextArea] public string description;
        public Color color = new Color(1f, 0.8f, 0.3f);
        public float damageMultiplier = 1.15f;
        public EnchantEffect effect = EnchantEffect.None;
        [Tooltip("Qual dos 9 círculos (0-8). Usado para acender o slot certo na HUD.")]
        public int circle;

        /// <summary>A relíquia de um círculo (0-8), ou null se ainda não existe. Usado para restaurar saves.</summary>
        public static SwordEnchantment ForCircle(int circle)
        {
            switch (circle)
            {
                case 0: return HaloFragment();
                default: return null;
            }
        }

        /// <summary>Relíquia do anjo do 1º círculo (boss da demo).</summary>
        public static SwordEnchantment HaloFragment() => new SwordEnchantment
        {
            name = "HALO FRAGMENT",
            description = "The last strike of a combo releases a wave of severed light.",
            color = new Color(1f, 0.78f, 0.3f),
            damageMultiplier = 1.15f,
            effect = EnchantEffect.RadiantWave,
            circle = 0,
        };
    }
}
