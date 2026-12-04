using System;
using UnityEngine;

namespace Wrath.Shared
{
    /// <summary>
    /// CONTRATO ENTRE OS NÍVEIS (Atos 1-2 ↔ Ato 3). Eventos públicos que os dois lados podem ouvir.
    /// Quem assina deve cancelar no OnDisable. Os eventos são zerados ao entrar em Play Mode
    /// (o projeto está com Domain Reload desligado).
    ///
    /// Ordem no jogo:
    ///   1. OnLevel1WaterEntered       — o jogador entrou na água do poço do lobby (Ato 1 → Ato 2).
    ///   2. OnBossPhase1Defeated       — o Anjo perdeu a 1ª barra de vida na arena (Ato 2): o chão começa a cair
    ///                                   e a cena do Ato 3 começa a carregar em segundo plano.
    ///   3. OnTriggerLevel3Transition  — o jogador caiu no Trigger_To_Level3: a cena do Ato 3 é ativada.
    ///   4. OnLevel3Spawned            — o jogador já está no Spawn_Start do Ato 3, correndo para a frente.
    /// </summary>
    public static class LevelEvents
    {
        public static event Action OnLevel1WaterEntered;
        public static event Action OnBossPhase1Defeated;
        public static event Action OnTriggerLevel3Transition;
        /// <summary>Recebe o Transform do Spawn_Start usado.</summary>
        public static event Action<Transform> OnLevel3Spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnLevel1WaterEntered = null;
            OnBossPhase1Defeated = null;
            OnTriggerLevel3Transition = null;
            OnLevel3Spawned = null;
        }

        public static void RaiseLevel1WaterEntered() => OnLevel1WaterEntered?.Invoke();
        public static void RaiseBossPhase1Defeated() => OnBossPhase1Defeated?.Invoke();
        public static void RaiseTriggerLevel3Transition() => OnTriggerLevel3Transition?.Invoke();
        public static void RaiseLevel3Spawned(Transform spawn) => OnLevel3Spawned?.Invoke(spawn);
    }
}
