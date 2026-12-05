using UnityEngine;
using UnityEngine.SceneManagement;
using Wrath.Player;

namespace Wrath.Shared
{
    /// <summary>
    /// CONTRATO ENTRE OS NÍVEIS: passagem do jogador do Ato 2 (arena do Anjo) para o Ato 3 (cena do parceiro).
    ///
    /// 1. PreloadLevel3(): chamado quando o Anjo perde a 1ª barra. Carrega a cena do Ato 3 em segundo plano,
    ///    sem ativar (o chão caindo e o nevoeiro vermelho escondem o carregamento).
    /// 2. EnterLevel3(player): chamado pelo Trigger_To_Level3. Guarda o estado do jogador (vida, arma na mão) e ativa a cena.
    /// 3. Na cena nova: acha o objeto "Spawn_Start", põe o Player_Master dessa cena lá, olhando para a frente
    ///    (um pouco inclinado para baixo, como quem corre), devolve a vida e a arma e dá a velocidade inicial de corrida.
    ///
    /// O que a cena do Ato 3 precisa ter: uma instância do prefab Shared/Prefabs/Player_Master, um GameObject
    /// chamado "Spawn_Start" (a seta azul/Z dele aponta para onde o jogador vai correr) e estar no Build Profile
    /// com o nome "WRATH_Act3_RunForYourLife" (Ato 3: Run for Your Life; o nome antigo "Level3_Backrooms" ainda é aceito).
    /// Enquanto nenhuma existir, o jogo usa a cena de teste "Level3_Stub".
    /// </summary>
    public static class LevelHandoff
    {
        public const string Level3Scene = "WRATH_Act3_RunForYourLife";
        /// <summary>Nome do contrato original (aceito se alguém criar uma cena com ele).</summary>
        public const string Level3LegacyScene = "Level3_Backrooms";
        public const string Level3StubScene = "Level3_Stub";
        public const string SpawnName = "Spawn_Start";
        /// <summary>Inclinação da câmera ao chegar (graus para baixo).</summary>
        public const float ArrivalPitch = 8f;

        struct PlayerState
        {
            public float health, hardDamage;
            public bool armed;
        }

        static AsyncOperation pending;
        static PlayerState? carried;
        static PlayerState? stashed;
        static bool activating;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pending = null;
            carried = null;
            stashed = null;
            activating = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // ---- Ato 3 → Ato 4 (troca de cena direta, sem o Spawn_Start): só a vida passa; a arma o Ato 4 decide ----

        /// <summary>Guarda a vida e o dano duro antes de trocar de cena (fim do Ato 3, porta do templo).</summary>
        public static void StashPlayer(WrathPlayer player)
        {
            if (player == null || player.Health == null) return;
            stashed = new PlayerState { health = player.Health.Health, hardDamage = player.Health.HardDamage, armed = player.Weapons != null && player.Weapons.IsArmed };
        }

        /// <summary>Entrega (uma vez só) o que StashPlayer guardou. false = nada guardado (cena aberta direto no editor).</summary>
        public static bool TakeStashedPlayer(out float health, out float hardDamage)
        {
            health = 0f;
            hardDamage = 0f;
            if (!stashed.HasValue) return false;
            health = stashed.Value.health;
            hardDamage = stashed.Value.hardDamage;
            stashed = null;
            return true;
        }

        /// <summary>A cena do Ato 3 se estiver no Build Profile; senão a cena de teste.</summary>
        public static string Level3SceneName =>
            Application.CanStreamedLevelBeLoaded(Level3Scene) ? Level3Scene :
            Application.CanStreamedLevelBeLoaded(Level3LegacyScene) ? Level3LegacyScene : Level3StubScene;

        /// <summary>Começa a carregar o Ato 3 em segundo plano, sem trocar de cena ainda.</summary>
        public static void PreloadLevel3()
        {
            if (pending != null) return;
            string scene = Level3SceneName;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[WRATH] Nenhuma cena do Ato 3 no Build Profile (" + Level3Scene + " ou " + Level3StubScene + ").");
                return;
            }
            pending = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            if (pending != null) pending.allowSceneActivation = false;
        }

        /// <summary>Leva o jogador para o Spawn_Start do Ato 3 (ativa a cena pré-carregada). Devolve false se não deu.</summary>
        public static bool EnterLevel3(WrathPlayer player)
        {
            if (activating) return true;
            if (pending == null) PreloadLevel3();
            if (pending == null) return false;
            activating = true;
            if (player != null)
                carried = new PlayerState
                {
                    health = player.Health.Health,
                    hardDamage = player.Health.HardDamage,
                    armed = player.Weapons.IsArmed,
                };
            SceneManager.sceneLoaded += OnSceneLoaded;
            pending.allowSceneActivation = true;
            return true;
        }

        // Roda depois do Awake/OnEnable da cena nova e antes do Start: dá para mexer no jogador antes dele começar.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            pending = null;
            activating = false;
            var state = carried;
            carried = null;

            Transform spawn = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                spawn = root.name == SpawnName ? root.transform : FindDeep(root.transform, SpawnName);
                if (spawn != null) break;
            }
            if (spawn == null) Debug.LogWarning("[WRATH] A cena " + scene.name + " não tem um objeto \"" + SpawnName + "\".");

            var player = WrathPlayer.Instance;
            if (player == null)
            {
                Debug.LogError("[WRATH] A cena " + scene.name + " não tem o Player_Master.");
                return;
            }
            if (spawn != null)
            {
                player.Motor.Teleport(spawn.position, spawn.rotation);
                player.Camera.SetLook(spawn.eulerAngles.y, ArrivalPitch);
            }
            if (state.HasValue)
            {
                player.Health.SetHealth(state.Value.health, state.Value.hardDamage);
                player.Weapons.startArmed = state.Value.armed;   // o PlayerWeapons.Start ainda não rodou
            }
            Vector3 fwd = spawn != null ? spawn.forward : player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f) player.Motor.AddImpulse(fwd.normalized * player.Motor.runSpeed);
            LevelEvents.RaiseLevel3Spawned(spawn);
        }

        static Transform FindDeep(Transform t, string name)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.name == name) return c;
                var found = FindDeep(c, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
