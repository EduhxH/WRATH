using UnityEngine;
using Wrath.Style;

namespace Wrath.Core
{
    /// <summary>
    /// Sons globais da partida: hitmarker, morte de inimigo, subida de rank do estilo, cartelas (títulos grandes),
    /// o ambiente de Limbo (loop) e o fogo dos braseiros da arena. Criado pelo GameDirector, como a música.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [Range(0f, 2f)] public float ambienceVolume = 1f;

        StyleMeter style;
        int lastRank = -1;
        SfxHandle ambience;

        public static GameAudio Create() => new GameObject("WRATH Game Audio").AddComponent<GameAudio>();

        void OnEnable()
        {
            GameEvents.HitConfirmed += OnHit;
            GameEvents.KillConfirmed += OnKill;
            GameEvents.BigMessage += OnBigMessage;
        }

        void OnDisable()
        {
            GameEvents.HitConfirmed -= OnHit;
            GameEvents.KillConfirmed -= OnKill;
            GameEvents.BigMessage -= OnBigMessage;
        }

        void Start()
        {
            style = StyleMeter.Instance;
            if (style != null) style.RankChanged += OnRankChanged;

            // vento, órgão distante e gemidos: continua na pausa e no menu
            ambience = Sfx.Play2D("ambience/limbo_ambience", ambienceVolume, loop: true, pitchJitter: 0f, maxInstances: 1, priority: 5, ignorePause: true);

            // braseiros da arena (Brazier_N > Light com LightFlicker, que pulsa a chama "Fire")
            foreach (var f in FindObjectsByType<LightFlicker>())
                if (f.pulseTarget != null && f.transform.parent != null && f.transform.parent.name.StartsWith("Brazier"))
                    Sfx.Attach(f.pulseTarget.gameObject, "ambience/fire_crackle", 1f, 16f);
        }

        void OnDestroy()
        {
            if (style != null) style.RankChanged -= OnRankChanged;
            Sfx.Stop(ambience, 0f);
        }

        void OnHit() => Sfx.Play2D("ui/ui_hitmarker", pitchJitter: 0.05f, maxInstances: 2, priority: 100, minInterval: 0.05f);

        void OnKill() => Sfx.Play2D("ui/ui_kill", maxInstances: 2, priority: 40);

        void OnBigMessage(string title, string subtitle)
        {
            // só as cartelas com título (WRATH, CIRCLE I, o nome do anjo, DIVINE JUDGEMENT, RELIC); as frases soltas têm som próprio
            if (!string.IsNullOrEmpty(title))
                Sfx.Play2D("ui/ui_title_card", pitchJitter: 0f, maxInstances: 1, priority: 10, minInterval: 1f);
        }

        void OnRankChanged(int rank)
        {
            if (rank > lastRank && rank >= 1)   // de C para cima; o tom sobe com o rank
                Sfx.Play2D("ui/ui_rank_up", 1f, 1f + 0.05f * rank, pitchJitter: 0f, priority: 30);
            lastRank = rank;
        }
    }
}
