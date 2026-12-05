using System;
using UnityEngine;

namespace Wrath.Act4
{
    /// <summary>
    /// Todos os números do Ato 4 "Up is Down" num lugar só (o Act4Director guarda uma cópia serializada).
    /// Distâncias em metros, tempos em segundos, velocidades em m/s.
    /// Para voltar aos padrões depois de mexer: no Inspector do Act4Director, botão direito no componente > Reset,
    /// ou aumente Version aqui (cenas salvas com versão antiga recebem os valores novos).
    /// </summary>
    [Serializable]
    public class Act4Tuning
    {
        public const int Version = 3;

        [Header("Mundo (ilhas que se montam)")]
        [Tooltip("Seed das ilhas, das pontes e do cenário distante.")]
        public int seed = 4404;
        [Tooltip("Uma ilha se monta quando o jogador chega a esta distância dela.")]
        public float assembleRadius = 72f;
        [Tooltip("Lado da praça central (onde o jogador cai no começo).")]
        public float plazaSize = 24f;
        [Tooltip("Tempo de montagem de cada bloco (a onda de dominó soma atrasos por distância).")]
        public float blockAssembleTime = 0.42f;
        [Tooltip("Atraso da onda de montagem por metro de distância do ponto de origem.")]
        public float waveDelayPerMeter = 0.018f;

        [Header("Rede de segurança: cair = plataforma abaixo")]
        [Tooltip("Metros abaixo do último chão em que a ilha de resgate aparece.")]
        public float catchDrop = 9f;
        [Tooltip("Ou depois de cair por este tempo (o que vier primeiro).")]
        public float catchFallTime = 1.2f;
        [Tooltip("Profundidade mínima da ilha de resgate abaixo do jogador.")]
        public float catchMinDepth = 6f;
        [Tooltip("Profundidade extra por m/s de queda (cai rápido = ilha mais funda, tempo de montar).")]
        public float catchVelocityLead = 0.45f;
        [Tooltip("Lado da ilha de resgate.")]
        public float catchSize = 9f;
        [Tooltip("Tempo da montagem visual (o colisor invisível já está lá no primeiro quadro).")]
        public float catchAssembleTime = 0.3f;
        [Tooltip("Tempo que a ilha leva para subir de volta à altura da luta.")]
        public float catchRiseTime = 3.6f;
        [Tooltip("Altura para onde a ilha de resgate sobe.")]
        public float combatHeight = 0f;
        [Tooltip("Quantas ilhas de resgate ficam no mundo (as mais antigas se desmontam).")]
        public int maxCatchIslands = 3;

        [Header("Ponte do olhar (olhar para o vazio constrói o caminho)")]
        [Tooltip("Segundos olhando para o vazio (da borda de uma ilha) até a ponte se desdobrar.")]
        public float gazeTime = 0.7f;
        public float gazeMinLength = 20f;
        public float gazeMaxLength = 34f;
        [Tooltip("Pontes do olhar ao mesmo tempo (as mais antigas se desmontam).")]
        public int maxBridges = 8;
        public float bridgeCooldown = 2.2f;
        [Tooltip("Velocidade do dominó da ponte (m/s). Maior que a corrida (16) para a ponte chegar antes do jogador.")]
        public float bridgeSpeed = 30f;

        [Header("Ritmo (apresentação de 5 minutos)")]
        [Tooltip("Segundos depois da queda até a dica da ponte do olhar.")]
        public float bridgeHintDelay = 1.5f;
        [Tooltip("Segundos depois da dica da ponte até o anjo chegar.")]
        public float angelDelay = 3f;
        [Tooltip("Duração da transformação do Anjo em Colosso (blocos voando até o corpo).")]
        public float transformTime = 7f;
        [Tooltip("Segundos depois da transformação até a dica do reflexo nos olhos.")]
        public float glareHintDelay = 1.5f;

        [Header("Colosso: voo")]
        public float circleRadius = 90f;
        public float circleHeight = 30f;
        public float circleSpeed = 12f;
        [Tooltip("Velocidade passeando com o jogador em cima.")]
        public float roamSpeed = 5f;
        [Tooltip("Inclinação máxima nas curvas (graus) com o jogador em cima.")]
        public float maxBank = 8f;
        [Tooltip("Raio do passeio em volta do centro com o jogador em cima.")]
        public float roamRadius = 55f;

        [Header("Colosso: acesso (luz nos olhos → mergulho → rampa)")]
        [Tooltip("Segundos de luz refletida nos olhos até ele se irritar e mergulhar.")]
        public float glareToProvoke = 0.7f;
        [Tooltip("Cone (graus) da mira da espada em volta dos olhos que conta como reflexo.")]
        public float glareCone = 11f;
        [Tooltip("Tempo com a asa/mão apoiada na ilha (rampa).")]
        public float plantTime = 6f;
        [Tooltip("Tempo extra máximo enquanto o jogador está na rampa ou subindo.")]
        public float plantExtendMax = 12f;
        public float diveTime = 2.6f;
        public float liftTime = 2.6f;

        [Header("Colosso: tremores e ataques")]
        public float shakeTelegraph = 1.4f;
        public float shakeTime = 1.6f;
        [Tooltip("Intervalo entre tremores com o jogador em cima (Sigilos I e II).")]
        public Vector2 roamShakeInterval = new Vector2(16f, 24f);
        [Tooltip("Sigilo III (coroa): tremores constantes.")]
        public Vector2 finalShakeInterval = new Vector2(9f, 13f);
        public float finalShakeTime = 2f;
        [Tooltip("Chance de tremer logo depois de uma estocada.")]
        [Range(0f, 1f)] public float reactiveShakeChance = 0.1f;
        [Tooltip("Ataques quando o jogador não está em cima (rajada da asa / chuva de blocos).")]
        public Vector2 attackInterval = new Vector2(14f, 20f);
        public float volleyDamage = 14f;
        public float gustDamage = 6f;
        public float staggerTime = 2f;

        [Header("Escalada e estamina")]
        public float maxStamina = 100f;
        [Tooltip("Gasto por segundo agarrado.")]
        public float gripDrain = 2.5f;
        [Tooltip("Multiplicador do gasto durante o tremor.")]
        public float shakeDrainMultiplier = 2f;
        [Tooltip("Recuperação por segundo: plataforma de descanso no corpo / ilha / outras partes do corpo.")]
        public float regenRest = 60f;
        public float regenIsland = 80f;
        public float regenBody = 30f;
        [Tooltip("Alcance para agarrar uma superfície com runas.")]
        public float grabReach = 2f;
        public float climbSpeed = 5f;
        [Tooltip("Custo do salto agarrado (subir de uma vez / pular para trás).")]
        public float leapCost = 6f;
        [Tooltip("Em pé sobre o Colosso durante o tremor: segundos até ser arremessado.")]
        public float flingGrace = 1.2f;
        [Tooltip("Ligado = segurar Shift/RB para ficar agarrado (como no Shadow of the Colossus). Desligado = o botão alterna: aperta para agarrar, aperta de novo para soltar.")]
        public bool holdToGrip = false;
        [Tooltip("Agarra sozinho ao andar ou pular contra as runas douradas (e na runa mais perto quando o tremor vem).")]
        public bool autoGrab = true;
        [Tooltip("Em pé numa placa creme de descanso o tremor não arremessa.")]
        public bool restIsSafe = true;
        [Tooltip("Caiu do Colosso com ele voando: volta para a última placa de descanso em que pisou.")]
        public bool returnToBody = true;
        [Tooltip("Metros abaixo do último apoio no Colosso até o resgate.")]
        public float returnDrop = 6f;

        [Header("Espada: bússola de luz e estocada")]
        public float chargeTime = 0.7f;
        public float plungeTime = 0.18f;
        [Tooltip("Dano da estocada carregada no Sigilo (100 de vida: 2 estocadas cheias).")]
        public float stabDamage = 55f;
        public float stabRange = 3.4f;
        public float stabRadius = 0.35f;
        public float sigilHealth = 100f;
        [Tooltip("Cura do jogador a cada estocada que acerta / por Sigilo destruído.")]
        public float stabHeal = 6f;
        public float sigilHeal = 35f;
    }
}
