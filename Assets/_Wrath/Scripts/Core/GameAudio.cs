using UnityEngine;
using Wrath.Style;

namespace Wrath.Core
{
    /// <summary>
    /// Sons globais da partida: hitmarker, morte de inimigo, subida de rank do estilo, cartelas (títulos grandes),
    /// o ambiente de Limbo (loop), o fogo dos braseiros e o eco de salão de pedra da arena (AudioReverbZone).
    /// Criado pelo GameDirector, como a música.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [Range(0f, 2f)] public float ambienceVolume = 1f;
        [Tooltip("Eco da arena. Dá para trocar ao vivo no objeto \"Arena Reverb\" durante o Play.")]
        public AudioReverbPreset reverbPreset = AudioReverbPreset.StoneCorridor;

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

            CreateArenaReverb();

            // braseiros da arena (Brazier_N > Light com LightFlicker, que pulsa a chama "Fire")
            foreach (var f in FindObjectsByType<LightFlicker>())
                if (f.pulseTarget != null && f.transform.parent != null && f.transform.parent.name.StartsWith("Brazier"))
                    Sfx.Attach(f.pulseTarget.gameObject, "ambience/fire_crackle", 1f, 16f);
        }

        /// <summary>Eco em toda a arena (centro e raio vêm do anjo). UI, ambiente, música e o coração ficam secos.</summary>
        void CreateArenaReverb()
        {
            var boss = FindAnyObjectByType<Enemies.FallenAngelBoss>();
            Vector3 center = boss != null && boss.arenaCenter != null ? boss.arenaCenter.position : Vector3.zero;
            float radius = boss != null ? boss.arenaRadius : 30f;
            var zone = new GameObject("Arena Reverb").AddComponent<AudioReverbZone>();
            zone.transform.SetParent(transform, false);
            zone.transform.position = center;
            zone.reverbPreset = reverbPreset;
            zone.minDistance = radius + 6f;    // eco cheio dentro da arena
            zone.maxDistance = radius + 30f;   // some aos poucos fora dela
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
