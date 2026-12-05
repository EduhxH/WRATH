using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;

namespace Wrath.UI
{
    /// <summary>Em que parte do jogo o jogador morreu (escolhe as falas).</summary>
    public enum DeathAct { Arena, Chase, Abyss, Other }

    /// <summary>O que matou o jogador (tirado do último dano da PlayerHealth).</summary>
    public enum DeathCause
    {
        Unknown, Angel, Feathers, Pillars, Dash, Orbs, Fire, Judgement, Rings, Blade, Husk, Self, Fall,
        Caught, Stumble, Colossus,
    }

    /// <summary>Contexto da morte: ato, causa e quantas mortes o save já tem.</summary>
    public struct DeathContext
    {
        public DeathAct act;
        public DeathCause cause;
        public int deaths;

        /// <summary>Monta o contexto lendo o último dano do jogador. Chame depois de contar a morte no save.</summary>
        public static DeathContext For(WrathPlayer player, DeathAct act)
        {
            var c = new DeathContext { act = act, deaths = SaveSystem.Active != null ? SaveSystem.Active.deaths : 0 };
            var h = player != null ? player.Health : null;
            c.cause = h == null ? DeathCause.Unknown : CauseOf(h, act);
            return c;
        }

        static DeathCause CauseOf(PlayerHealth h, DeathAct act)
        {
            switch (h.LastHitKind)
            {
                case PlayerHealth.HitKind.Instant: return act == DeathAct.Chase ? DeathCause.Caught : DeathCause.Unknown;
                case PlayerHealth.HitKind.Direct: return act == DeathAct.Chase ? DeathCause.Stumble : DeathCause.Fall;
            }
            if (h.LastDamageFromPlayer) return DeathCause.Self;
            var src = h.LastDamageSource;
            if (src == null && (h.LastDamageType & DamageType.Environment) != 0) return DeathCause.Fall;
            switch (h.LastDamageId)
            {
                case "feather": return DeathCause.Feathers;
                case "pillar_of_light": return DeathCause.Pillars;
                case "celestial_dash":
                case "dash_impact": return DeathCause.Dash;
                case "holy_orb": return DeathCause.Orbs;
                case "holy_fire": return DeathCause.Fire;
                case "divine_judgement": return DeathCause.Judgement;
                case "halo_nova":
                case "shockwave": return DeathCause.Rings;
                case "husk": return DeathCause.Husk;
                case "colossus_gust":
                case "colossus_volley": return DeathCause.Colossus;
            }
            if (h.LastDamageId != null && h.LastDamageId.StartsWith("flaming_blade")) return DeathCause.Blade;
            if (src != null)
            {
                if (src.GetComponentInParent<HuskEnemy>() != null) return DeathCause.Husk;
                if (src.GetComponentInParent<FallenAngelBoss>() != null) return DeathCause.Angel;
            }
            return act == DeathAct.Abyss ? DeathCause.Colossus : act == DeathAct.Arena ? DeathCause.Angel : DeathCause.Unknown;
        }
    }

    /// <summary>
    /// Falas da tela de morte, na voz do WRATH (a luz-guia falando com quem caiu). Cada morte mostra uma ou duas
    /// falas (pela causa e pelo ato, depois uma geral ou a contagem de mortes) e termina sempre no lema,
    /// digitado devagar. Para mudar o texto, edite as listas abaixo; {0} = número de mortes no save.
    /// </summary>
    public static class DeathLines
    {
        public const string Motto = "ADAPT... OR DIE.";

        static readonly string[] General =
        {
            "The ember is not out. Not yet.",
            "Hell keeps everything that falls. Do not let it keep you.",
            "Ash remembers the shape of the fire.",
            "You were not carried this far to rest here.",
            "The sword is still warm. Pick it up.",
            "Nine circles. Nine angels. You have barely started counting.",
            "Every death down here is a lesson. Learn faster than it teaches.",
            "The pit opened its mouth. Climb back out.",
        };

        static readonly string[] Counted =
        {
            "That is {0} times now. The ember still glows.",
            "Death number {0}. The pit is keeping count.",
            "{0} falls. Each one taught you something.",
        };

        static readonly Dictionary<DeathCause, string[]> ByCause = new Dictionary<DeathCause, string[]>
        {
            { DeathCause.Angel, new[] {
                "It flies because you let it. Strike the halo.",
                "The First Fallen sings over your ashes. Silence it.",
                "Blood heals the bold. Fight closer." } },
            { DeathCause.Feathers, new[] {
                "Golden feathers cut both ways. Parry them back.",
                "A feather is only a blade until you turn it around." } },
            { DeathCause.Pillars, new[] {
                "When the circle glows beneath you, the sky is taking aim. Move." } },
            { DeathCause.Dash, new[] {
                "When it points the blade, it has chosen a line. Parry the charge." } },
            { DeathCause.Orbs, new[] {
                "When its light gathers, put stone between you and it." } },
            { DeathCause.Fire, new[] {
                "Its trail still burns. Do not stand in what it leaves behind." } },
            { DeathCause.Judgement, new[] {
                "Stand in the shadow of the pillars, or break the crystals." } },
            { DeathCause.Rings, new[] {
                "The rings run along the floor. Leave the floor." } },
            { DeathCause.Blade, new[] {
                "Three cuts and a fall of fire. Parry the wind-up." } },
            { DeathCause.Husk, new[] {
                "The husks were pilgrims once. Do not join them." } },
            { DeathCause.Self, new[] {
                "Your own fire. Hell finds that very funny.",
                "The rocket knew whose hand fired it. It did not care." } },
            { DeathCause.Fall, new[] {
                "The abyss is patient. Be faster." } },
            { DeathCause.Caught, new[] {
                "It caught your heel. It will not catch your soul.",
                "It is always right behind you. That is why you never stop." } },
            { DeathCause.Stumble, new[] {
                "Stone does not forgive. Jump, slide, live.",
                "It builds its walls out of your hesitation." } },
            { DeathCause.Colossus, new[] {
                "Its wings throw storms. Hold the runes and wait it out.",
                "Turn the sword's light into its eyes. Then climb." } },
        };

        static readonly Dictionary<DeathAct, string[]> ByAct = new Dictionary<DeathAct, string[]>
        {
            { DeathAct.Arena, new[] {
                "The sanctuary drinks your blood. Make it drink theirs.",
                "It fell from heaven once. It can fall again." } },
            { DeathAct.Chase, new[] {
                "The temple door is still open. Run.",
                "The path breaks behind it. Never look back for long." } },
            { DeathAct.Abyss, new[] {
                "Up is down here. And down is not the end.",
                "Three sigils. Three hearts of light. Find them.",
                "The sky builds a floor for those who keep moving." } },
        };

        static readonly Queue<string> recent = new Queue<string>();
        static readonly List<string> pool = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => recent.Clear();

        /// <summary>
        /// Falas desta morte (sem o lema). full = duas falas (primeira morte da sessão); senão, uma só.
        /// </summary>
        public static List<string> Pick(DeathContext c, bool full)
        {
            var lines = new List<string>(3);
            // 1) pela causa; se não houver, pelo ato
            string first = null;
            if (ByCause.TryGetValue(c.cause, out var cause)) first = Choose(cause);
            if (first == null && ByAct.TryGetValue(c.act, out var act)) first = Choose(act);
            if (first == null) first = Choose(General);
            lines.Add(first);
            if (!full) return lines;

            // 2) a contagem de mortes (de vez em quando, a partir da 3ª) ou uma do ato / geral
            if (c.deaths >= 3 && Random.value < 0.4f) lines.Add(string.Format(Choose(Counted), c.deaths));
            else
            {
                string second = Random.value < 0.5f && ByAct.TryGetValue(c.act, out var act2) ? Choose(act2) : null;
                lines.Add(second ?? Choose(General));
            }
            return lines;
        }

        /// <summary>Sorteia uma fala evitando as últimas mostradas.</summary>
        static string Choose(string[] options)
        {
            if (options == null || options.Length == 0) return null;
            pool.Clear();
            foreach (var o in options) if (!recent.Contains(o)) pool.Add(o);
            if (pool.Count == 0) pool.AddRange(options);
            string pick = pool[Random.Range(0, pool.Count)];
            recent.Enqueue(pick);
            while (recent.Count > 8) recent.Dequeue();
            return pick;
        }
    }
}
