using System;
using UnityEngine;

namespace Wrath.Act4
{
    /// <summary>
    /// Todos os números do Ato 4 "Up is Down" (versão tinta P&B: espiral, corredor virado, braço, salto e cravar)
    /// num lugar só (o Act4Director guarda uma cópia serializada).
    /// Distâncias em metros, tempos em segundos de jogo (a câmera lenta estica os de jogo; os do QTE são reais).
    /// Para voltar aos padrões depois de mexer: no Inspector do Act4Director, botão direito no componente > Reset,
    /// ou aumente Version aqui (cenas salvas com versão antiga recebem os valores novos).
    /// </summary>
    [Serializable]
    public class Act4Tuning
    {
        public const int Version = 4;

        [Header("Mundo")]
        [Tooltip("Seed do cenário distante (megaestruturas) e dos enfeites das lajes.")]
        public int seed = 4404;

        [Header("Entrada")]
        [Tooltip("Altura da queda de entrada acima da laje inicial.")]
        public float introFallHeight = 46f;
        [Tooltip("Segundos depois do pouso até o Colosso despertar.")]
        public float awakenDelay = 1.2f;

        [Header("Morte por queda (AbyssKillZone) e checkpoints")]
        [Tooltip("Metros abaixo do último chão (ou da última pegada) em que a queda vira morte.")]
        public float killDrop = 12f;
        [Tooltip("Altura absoluta abaixo da qual sempre é morte.")]
        public float killFloor = -45f;
        [Tooltip("Fade para branco ao morrer (s reais).")]
        public float respawnFadeOut = 0.22f;
        [Tooltip("Tempo no branco antes de voltar (s reais).")]
        public float respawnHold = 0.18f;
        [Tooltip("Fade de volta (s reais).")]
        public float respawnFadeIn = 0.45f;
        [Tooltip("Sem ataques nestes segundos depois de voltar de um checkpoint.")]
        public float respawnGrace = 3f;

        [Header("Fase 1: golpes do Colosso na espiral")]
        public bool attacksEnabled = true;
        [Tooltip("Intervalo entre golpes (mínimo, máximo).")]
        public Vector2 attackInterval = new Vector2(4.5f, 7f);
        [Tooltip("Golpes só com o jogador acima desta altura (embaixo é a parte de aprender a correr).")]
        public float attackMinHeight = 3f;
        [Tooltip("Varrimento: a mão desce na frente do jogador e se prepara (aviso).")]
        public float sweepTelegraph = 1.3f;
        [Tooltip("Varrimento: tempo da passada (a mão vem de frente rente ao chão, ~35 m/s: pule na hora).")]
        public float sweepTime = 0.5f;
        [Tooltip("Comprimento da passada no caminho (metade na frente do jogador, metade atrás).")]
        public float sweepLength = 18f;
        [Tooltip("Altura da palma acima do topo da laje no varrimento (a faixa que derruba vai até +0,75 m acima dela).")]
        public float sweepHeight = 0.15f;
        [Tooltip("Golpe: a sombra segue o jogador por este tempo, depois trava.")]
        public float slamTrack = 1.1f;
        public float slamLock = 0.45f;
        public float slamDrop = 0.28f;
        [Tooltip("Raio do impacto do golpe (fora dele, nada).")]
        public float slamRadius = 4.5f;
        [Tooltip("Empurrão de quem é atingido: para fora e para cima.")]
        public float knockOut = 21f;
        public float knockUp = 10f;

        [Header("Fase 2: o corredor agarrado (HoldToSurvive)")]
        [Tooltip("Aviso SEGURE SHIFT antes da mão levantar o corredor.")]
        public float corridorWarning = 1.6f;
        [Tooltip("Ainda dá para agarrar nestes segundos depois do aviso.")]
        public float corridorGripGrace = 0.35f;
        public float corridorLift = 0.8f;
        public float corridorShake = 1.2f;
        public float corridorFlip = 1.1f;
        public float corridorInvertedShake = 1.4f;
        public float corridorFlipBack = 1f;
        public float corridorLower = 0.8f;
        [Tooltip("Quanto a mão levanta o corredor.")]
        public float corridorLiftHeight = 5f;
        [Tooltip("Amplitude do chacoalhar (m).")]
        public float corridorShakeAmp = 0.7f;

        [Header("Escalada (segurar Shift / RB)")]
        [Tooltip("Alcance para agarrar o pelo negro.")]
        public float grabReach = 2.6f;
        public float climbSpeed = 5.5f;
        [Tooltip("Distância dos olhos até a superfície agarrada (o pelo tem ~0,6 m: a câmera fica fora dele).")]
        public float gripDistance = 0.85f;
        [Tooltip("Raios da média da superfície (grade N×N).")]
        [Range(2, 5)] public int traceGrid = 3;
        [Tooltip("Espaço entre os raios da grade (m).")]
        public float traceSpacing = 0.45f;
        [Tooltip("Impulso agarrado (Espaço + direção): velocidade m/s por 0,26 s.")]
        public float hopUp = 9f;
        [Tooltip("Shift com o jogador correndo no chão (sem pelo por perto) = deslizar.")]
        public bool shiftSlides = true;
        [Tooltip("Correr contra um muro baixo pula por cima dele sozinho.")]
        public bool autoVault = true;

        [Header("Fase 3: o braço")]
        [Tooltip("Fração do pelo do antebraço (do pulso ao cotovelo) em que o Colosso vira o braço.")]
        [Range(0.1f, 0.9f)] public float inversionAt = 0.4f;
        [Tooltip("Ou depois de tantos segundos agarrado no antebraço.")]
        public float inversionAfter = 7f;
        [Tooltip("Aviso SEGURE antes de virar o braço.")]
        public float inversionWarning = 1.2f;
        public float inversionRoll = 1f;
        public float inversionShake = 1.6f;
        [Tooltip("Tempo para levar o braço até a frente do rosto.")]
        public float raiseTime = 2.2f;

        [Header("QTE (estilo God of War) e salto em câmera lenta")]
        [Tooltip("Escala do tempo durante o QTE.")]
        [Range(0.05f, 1f)] public float qteSlowmo = 0.2f;
        [Tooltip("Janela para apertar Espaço (segundos REAIS).")]
        public float qteWindow = 1.6f;
        [Tooltip("Espera antes do botão aparecer (segundos reais, com o tempo já lento).")]
        public float qteLead = 0.45f;
        [Tooltip("Duração do salto até a testa (segundos de jogo).")]
        public float warpTime = 0.75f;
        [Range(0.05f, 1f)] public float warpSlowmo = 0.35f;
        [Tooltip("Altura do arco do salto acima da reta.")]
        public float warpApex = 3f;

        [Header("Fase 4: cravar a espada (botão direito repetido)")]
        [Tooltip("Progresso por clique.")]
        public float mashPerPress = 0.085f;
        [Tooltip("Progresso perdido por segundo (o Colosso empurra a lâmina para fora).")]
        public float mashDecay = 0.1f;
        [Tooltip("Perda extra nos trancos da cabeça.")]
        public float mashStruggle = 0.06f;
    }
}
