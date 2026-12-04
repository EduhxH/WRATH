using System;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;

namespace Wrath.Style
{
    /// <summary>
    /// Medidor de estilo. Matar com variedade, no ar, com parry, perto da morte... enche a barra e sobe o rank.
    /// O rank máximo é WRATH: o humano consumido pela ira (presságio do final do jogo).
    /// Tomar dano derruba a barra. Trocar de arma entre as mortes dá "ADAPTED" (ADAPT OR DIE).
    /// </summary>
    public class StyleMeter : MonoBehaviour
    {
        [Serializable]
        public struct Rank
        {
            public string letter;
            public string word;
            public Color color;
            public float pointsToFill;
            public float decayPerSecond;   // fração da barra por segundo
            public float multiplier;
        }

        public struct FeedEntry
        {
            public string label;
            public int points;
            public int count;
            public float time;
        }

        public static StyleMeter Instance { get; private set; }

        public Rank[] ranks =
        {
            new Rank { letter = "D", word = "DAMNED",       color = new Color(0.55f, 0.55f, 0.6f),  pointsToFill = 150, decayPerSecond = 0.07f, multiplier = 1f },
            new Rank { letter = "C", word = "CRUEL",        color = new Color(0.4f, 0.7f, 1f),      pointsToFill = 250, decayPerSecond = 0.10f, multiplier = 1.1f },
            new Rank { letter = "B", word = "BLASPHEMOUS",  color = new Color(0.4f, 1f, 0.5f),      pointsToFill = 350, decayPerSecond = 0.13f, multiplier = 1.25f },
            new Rank { letter = "A", word = "APOSTATE",     color = new Color(1f, 0.85f, 0.25f),    pointsToFill = 450, decayPerSecond = 0.17f, multiplier = 1.4f },
            new Rank { letter = "S", word = "SACRILEGIOUS", color = new Color(1f, 0.5f, 0.15f),     pointsToFill = 600, decayPerSecond = 0.21f, multiplier = 1.6f },
            new Rank { letter = "W", word = "WRATH",        color = new Color(1f, 0.08f, 0.05f),    pointsToFill = 800, decayPerSecond = 0.26f, multiplier = 2f },
        };

        public float damagePenaltyPerHp = 0.025f;
        public float multikillWindow = 0.6f;

        public int RankIndex { get; private set; } = -1;
        public float Fill { get; private set; }
        public int TotalScore { get; private set; }
        public int HighestRank { get; private set; } = -1;
        public int Kills { get; private set; }
        public float DamageTaken { get; private set; }
        public readonly List<FeedEntry> Feed = new List<FeedEntry>();
        public Rank CurrentRank => RankIndex >= 0 ? ranks[RankIndex] : default;
        public float Multiplier => RankIndex >= 0 ? ranks[RankIndex].multiplier : 1f;
        public event Action<int> RankChanged;

        float lastKillTime = -10f;
        int multikill;
        string lastKillWeapon;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.EnemyDamaged += OnEnemyDamaged;
            GameEvents.Parried += OnParried;
            GameEvents.StyleBonus += OnStyleBonus;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
        }

        void OnDisable()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.EnemyDamaged -= OnEnemyDamaged;
            GameEvents.Parried -= OnParried;
            GameEvents.StyleBonus -= OnStyleBonus;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
        }

        void Update()
        {
            if (RankIndex >= 0)
            {
                Fill -= ranks[RankIndex].decayPerSecond * Time.deltaTime;
                if (Fill < 0f) RankDown();
            }
            for (int i = Feed.Count - 1; i >= 0; i--)
                if (Time.time - Feed[i].time > 3.5f) Feed.RemoveAt(i);
        }

        // =====================================================================

        public void AddStyle(string label, int points)
        {
            if (points <= 0) return;
            TotalScore += Mathf.RoundToInt(points * Multiplier);

            if (RankIndex < 0) { SetRank(0); Fill = 0f; }
            Fill += points / Mathf.Max(1f, ranks[RankIndex].pointsToFill);
            while (Fill >= 1f && RankIndex < ranks.Length - 1)
            {
                float overflow = (Fill - 1f) * ranks[RankIndex].pointsToFill;
                SetRank(RankIndex + 1);
                Fill = overflow / ranks[RankIndex].pointsToFill;
            }
            if (RankIndex == ranks.Length - 1) Fill = Mathf.Min(Fill, 1f);

            if (!string.IsNullOrEmpty(label)) PushFeed(label, points);
        }

        void PushFeed(string label, int points)
        {
            for (int i = 0; i < Feed.Count; i++)
            {
                if (Feed[i].label == label && Time.time - Feed[i].time < 1.2f)
                {
                    var e = Feed[i];
                    e.count++;
                    e.points += points;
                    e.time = Time.time;
                    Feed[i] = e;
                    return;
                }
            }
            Feed.Add(new FeedEntry { label = label, points = points, count = 1, time = Time.time });
            if (Feed.Count > 8) Feed.RemoveAt(0);
        }

        void SetRank(int index)
        {
            RankIndex = index;
            if (index > HighestRank) HighestRank = index;
            RankChanged?.Invoke(index);
        }

        void RankDown()
        {
            if (RankIndex > 0) { SetRank(RankIndex - 1); Fill = 0.85f; }
            else { RankIndex = -1; Fill = 0f; RankChanged?.Invoke(-1); }
        }

        // =====================================================================
        // Eventos
        // =====================================================================

        void OnEnemyKilled(EnemyHealth e, DamageInfo info)
        {
            if (!info.FromPlayer) return;
            Kills++;
            if (e.isBoss) { AddStyle(null, e.styleValue); return; }

            string label;
            int bonus = 0;
            if (info.Has(DamageType.Parried)) { label = "DIVINE RETURN"; bonus = 100; }
            else if (info.Has(DamageType.Thrust)) { label = "IMPALED"; bonus = 80; }
            else if (info.Has(DamageType.Slam)) { label = "FALL FROM GRACE"; bonus = 80; }
            else if (info.Has(DamageType.Explosion)) { label = "HELLFIRE"; bonus = 40; }
            else if (info.Has(DamageType.Melee)) { label = "EXECUTION"; bonus = 40; }
            else label = "SMITE";
            AddStyle(label, e.styleValue + bonus);

            var p = WrathPlayer.Instance;
            if (p != null)
            {
                if (!p.Motor.IsGrounded) AddStyle("ASCENDED", 60);
                if (p.Health.Health < 25f) AddStyle("LAST RITES", 100);
                if (Vector3.Distance(p.Center, e.AimPoint) > 30f) AddStyle("HEAVEN SENT", 60);
            }

            if (!string.IsNullOrEmpty(lastKillWeapon) && info.WeaponId != lastKillWeapon) { AddStyle("ADAPTED", 50); Sfx.Play2D("ui/ui_adapted", priority: 20); }
            lastKillWeapon = info.WeaponId;

            if (Time.time - lastKillTime < multikillWindow)
            {
                multikill++;
                AddStyle(multikill >= 3 ? "MASSACRE" : "DOUBLE KILL", 80 * multikill);
            }
            else multikill = 0;
            lastKillTime = Time.time;
        }

        void OnEnemyDamaged(EnemyHealth e, DamageInfo info)
        {
            if (!info.FromPlayer) return;
            AddStyle(null, Mathf.RoundToInt(info.Amount * 0.4f));
            if (e.isBoss && info.Has(DamageType.Parried)) AddStyle("ABSOLUTION", 150);
            else if (e.isBoss && info.Has(DamageType.Thrust)) AddStyle("PIERCED", 60);
        }

        void OnParried(Vector3 point) => AddStyle("RETRIBUTION", 120);

        void OnStyleBonus(string label, int points) => AddStyle(label, points);

        void OnPlayerDamaged(float amount)
        {
            DamageTaken += amount;
            if (RankIndex < 0) return;
            Fill -= amount * damagePenaltyPerHp;
            while (Fill < 0f && RankIndex >= 0)
            {
                float deficit = -Fill;
                RankDown();
                if (RankIndex < 0) break;
                Fill -= deficit;
            }
        }
    }
}
