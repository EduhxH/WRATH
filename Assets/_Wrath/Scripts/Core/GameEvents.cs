using System;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>
    /// Eventos globais de gameplay. Quem assina deve cancelar no OnDisable.
    /// (O projeto está com "Domain Reload" desligado, por isso o reset estático abaixo.)
    /// </summary>
    public static class GameEvents
    {
        public static event Action<Enemies.EnemyHealth, DamageInfo> EnemyDamaged;
        public static event Action<Enemies.EnemyHealth, DamageInfo> EnemyKilled;
        public static event Action<float> PlayerDamaged;
        public static event Action<float> PlayerHealed;
        public static event Action PlayerDied;
        public static event Action<Vector3> Parried;
        public static event Action<string, int> StyleBonus;     // rótulo, pontos
        public static event Action<string, string, float> Subtitle; // quem fala, texto, duração
        public static event Action<string, string> BigMessage;  // título, subtítulo
        public static event Action<Enemies.EnemyHealth> BossStarted;
        public static event Action<Enemies.EnemyHealth> BossDefeated;
        public static event Action<Weapons.SwordEnchantment> EnchantmentGained;
        public static event Action HitConfirmed;                 // para o hitmarker
        public static event Action KillConfirmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            EnemyDamaged = null; EnemyKilled = null; PlayerDamaged = null; PlayerHealed = null;
            PlayerDied = null; Parried = null; StyleBonus = null; Subtitle = null; BigMessage = null;
            BossStarted = null; BossDefeated = null; EnchantmentGained = null; HitConfirmed = null; KillConfirmed = null;
        }

        public static void RaiseEnemyDamaged(Enemies.EnemyHealth e, DamageInfo d) => EnemyDamaged?.Invoke(e, d);
        public static void RaiseEnemyKilled(Enemies.EnemyHealth e, DamageInfo d) => EnemyKilled?.Invoke(e, d);
        public static void RaisePlayerDamaged(float amount) => PlayerDamaged?.Invoke(amount);
        public static void RaisePlayerHealed(float amount) => PlayerHealed?.Invoke(amount);
        public static void RaisePlayerDied() => PlayerDied?.Invoke();
        public static void RaiseParried(Vector3 point) => Parried?.Invoke(point);
        public static void RaiseStyle(string label, int points) => StyleBonus?.Invoke(label, points);
        public static void RaiseSubtitle(string speaker, string text, float duration) => Subtitle?.Invoke(speaker, text, duration);
        public static void RaiseBigMessage(string title, string subtitle) => BigMessage?.Invoke(title, subtitle);
        public static void RaiseBossStarted(Enemies.EnemyHealth boss) => BossStarted?.Invoke(boss);
        public static void RaiseBossDefeated(Enemies.EnemyHealth boss) => BossDefeated?.Invoke(boss);
        public static void RaiseEnchantmentGained(Weapons.SwordEnchantment e) => EnchantmentGained?.Invoke(e);
        public static void RaiseHitConfirmed() => HitConfirmed?.Invoke();
        public static void RaiseKillConfirmed() => KillConfirmed?.Invoke();
    }
}
