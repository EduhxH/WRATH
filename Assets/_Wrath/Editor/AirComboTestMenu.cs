using UnityEditor;
using UnityEngine;
using Wrath.Enemies;
using Wrath.Player;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Menu WRATH → Testes (só no Play Mode): cria Husks 6 m à frente do jogador para testar o Air Combo em qualquer
    /// cena (a arena do Ato 2 com "Start In Arena", ou o lobby do Ato 1 depois de pegar a espada no altar).
    /// Nada é salvo na cena: os Husks somem ao sair do Play Mode.
    /// </summary>
    public static class AirComboTestMenu
    {
        const string SpawnHuskItem = "WRATH/Testes/Spawnar Husk (Play Mode)";
        const string SpawnDummyItem = "WRATH/Testes/Spawnar Husk de treino, 400 HP e parado (Play Mode)";

        [MenuItem(SpawnHuskItem, false, 30)]
        static void SpawnHusk() => Spawn(0f, false);

        [MenuItem(SpawnDummyItem, false, 31)]
        static void SpawnDummy() => Spawn(400f, true);

        [MenuItem(SpawnHuskItem, true)]
        [MenuItem(SpawnDummyItem, true)]
        static bool CanSpawn() => Application.isPlaying && WrathPlayer.Instance != null;

        static void Spawn(float health, bool dummy)
        {
            var player = WrathPlayer.Instance;
            if (player == null) return;
            Vector3 fwd = player.AimDirection;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : player.transform.forward;
            Vector3 pos = player.transform.position + fwd * 6f;
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pos = hit.point;

            var husk = HuskEnemy.Spawn(pos, Quaternion.LookRotation(-fwd));
            husk.trainingDummy = dummy;
            if (health > 0f) husk.GetComponent<EnemyHealth>().ResetHealth(health);
        }
    }
}
