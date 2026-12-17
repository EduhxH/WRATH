using System.Collections;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Enemies.Goblins;
using Wrath.Player;
using Wrath.Shared;

namespace Wrath.Levels
{
    /// <summary>
    /// Fluxo dos Atos 1 e 2 (fica no mesmo objeto do GameDirector, que deve estar com autoStart desligado):
    ///   1. Título por cima do lobby (sem menu): qualquer tecla → a câmera voa até os olhos do jogador.
    ///   2. Ato 1: o jogador começa desarmado, pega as armas no altar (o poço acende) e entra na água do poço.
    ///      → LevelEvents.OnLevel1WaterEntered → transição Espelho d'Água (3 s) → sai da piscina do santuário.
    ///   3. Ato 2: "CIRCLE I / LIMBO" e o Anjo desce. Aos 50% (LevelEvents.OnBossPhase1Defeated) o chão cai em dominó,
    ///      a névoa fica vermelha e a cena do Ato 3 começa a carregar em segundo plano.
    ///   4. O jogador cai no Trigger_To_Level3 → LevelEvents.OnTriggerLevel3Transition → LevelHandoff leva ele ao
    ///      Spawn_Start do Ato 3, correndo para a frente.
    /// Reiniciar (R) depois de entrar na arena recomeça direto na arena, já armado; antes disso, no lobby.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    [RequireComponent(typeof(GameDirector))]
    public class Level12Flow : MonoBehaviour
    {
        public FallenAngelBoss boss;
        [Tooltip("Testes: começa direto na arena do Ato 2, já armado (sem título, lobby nem transição).")]
        public bool startInArena;
        [Tooltip("Segundos entre sair da piscina e o Anjo descer.")]
        public float bossIntroDelay = 2.5f;
        [Tooltip("Impulso ao emergir da piscina do santuário (para cima e para a frente).")]
        public float emergeUp = 16f;
        public float emergeForward = 9f;
        [Tooltip("Segundos entre o grito do Anjo e o chão começar a cair.")]
        public float collapseDelay = 0.8f;
        [Tooltip("Fase dos servos antes do Anjo: 3 ondas de goblins quebram os 3 selos (Scripts/Enemies/Goblins/ServantsTrial).")]
        public bool servantsTrial = true;

        static bool restartAtArena;

        GameDirector director;
        WrathPlayer player;
        Level12World world;
        SwordTutorial tutorial;
        bool inArena, viaWell;

        public Level12World World => world;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => restartAtArena = false;

        void Awake()
        {
            director = GetComponent<GameDirector>();
            director.autoStart = false;
            player = director.player != null ? director.player : FindAnyObjectByType<WrathPlayer>();
            if (boss == null) boss = FindAnyObjectByType<FallenAngelBoss>();

            world = Level12World.Build(player != null ? player.transform : null);
            world.WellEntered += OnWellEntered;
            world.Level3TriggerReached += OnLevel3Trigger;

            if (boss != null)
            {
                boss.arenaCenter = world.ArenaCenter;
                boss.arenaRadius = world.ArenaRadius;
                boss.coverAnchors = world.CoverAnchors;
                boss.endAfterPhase1 = true;
                boss.canTeleport = false;   // 1ª luta: sem teleporte, ele só se move voando (mais fácil de acompanhar)
                boss.transform.position = world.ArenaCenter.position + Vector3.up * 35f;
            }
            if (player != null) player.Weapons.startArmed = false;   // as armas vêm do altar
            GameDirector.Reloading += OnReloading;
        }

        void OnDestroy() => GameDirector.Reloading -= OnReloading;
        void OnEnable() => LevelEvents.OnBossPhase1Defeated += OnPhase1Defeated;
        void OnDisable() => LevelEvents.OnBossPhase1Defeated -= OnPhase1Defeated;

        void OnReloading(bool restart)
        {
            restartAtArena = restart && inArena;
            if (!restart) ServantsTrial.Cleared = false;   // voltar ao título: os servos voltam
        }

        void Start()
        {
            if (player == null) return;
            bool atArena = restartAtArena || startInArena;
            restartAtArena = false;
            if (atArena)
            {
                world.Altar.Take(player);   // já pegou as armas antes
                director.BeginRun();
                EnterArena();
                return;
            }
            MovePlayer(world.LobbySpawn);
            world.Enter(Area.Lobby, Cam);
            // ao pegar a espada no altar: painel com as habilidades dela
            world.Altar.Taken += () => tutorial = SwordTutorial.Show(player);
            GuideVoice.Attach(gameObject, director, world, player.transform);   // a luz fala (VoiceLines guide_*)
            MusicPlayer.Instance?.PlayMenu();   // faixas no componente MusicPlayer ("WRATH Music")
            if (director.StartedFromRestart) director.BeginRun();
            else director.ShowTitle(world.MenuCameraPosition, world.MenuCameraTarget, c => world.Enter(Area.Lobby, Cam, c));
        }

        Camera Cam => player != null ? player.Camera.Cam : null;

        void MovePlayer(Transform spawn)
        {
            player.Motor.Teleport(spawn.position, spawn.rotation);
            player.Camera.SetLook(spawn.eulerAngles.y, 0f);
            director.Respawn = spawn;
        }

        // =====================================================================
        // Ato 1 → Ato 2
        // =====================================================================

        void OnWellEntered()
        {
            if (player.Health.IsDead || director.IsPaused) return;
            LevelEvents.RaiseLevel1WaterEntered();
            viaWell = true;
            director.PauseBlocked = true;
            if (tutorial != null) tutorial.Hide();
            Vector3 impulse = world.EmergePoint.forward * emergeForward + Vector3.up * emergeUp;
            world.Mirror.Play(player, world.EmergePoint, impulse,
                () =>
                {
                    inArena = true;
                    world.Enter(Area.Sanctuary, Cam);
                    director.Respawn = world.ArenaSpawn;
                    MusicPlayer.Instance?.PlayFight(boss);
                },
                () =>
                {
                    director.PauseBlocked = false;
                    StartCoroutine(BossIntro());
                });
        }

        /// <summary>Recomeço direto na arena (sem lobby nem transição).</summary>
        void EnterArena()
        {
            inArena = true;
            MovePlayer(world.ArenaSpawn);
            world.Enter(Area.Sanctuary, Cam);
            MusicPlayer.Instance?.PlayFight(boss);
            StartCoroutine(BossIntro());
        }

        IEnumerator BossIntro()
        {
            director.MarkFightStart();
            GameEvents.RaiseBigMessage("CIRCLE I", "LIMBO");
            bool firstTime = viaWell;
            viaWell = false;
            yield return new WaitForSeconds(bossIntroDelay);
            // fase dos servos: o Anjo observa do alto até os 3 selos quebrarem (pulada ao reiniciar depois de vencê-la)
            if (servantsTrial && boss != null && !ServantsTrial.Cleared && !player.Health.IsDead)
                yield return ServantsTrial.Create(boss, world.ArenaCenter, world.ArenaRadius).Run();
            if (boss != null && !player.Health.IsDead)
            {
                boss.Begin();
                if (firstTime) StartCoroutine(GuideSeesTheAngel());   // agora sim: o Anjo desce depois dos servos
            }
        }

        /// <summary>A luz aponta o Anjo quando ele desce (só na primeira vez, vindo do poço).</summary>
        IEnumerator GuideSeesTheAngel()
        {
            yield return new WaitForSeconds(1.4f);
            if (!player.Health.IsDead) VoiceLines.Say("guide_fallen");
        }

        // =====================================================================
        // Ato 2 → Ato 3
        // =====================================================================

        void OnPhase1Defeated()
        {
            director.PauseBlocked = true;     // não dá para pausar/reiniciar com a cena do Ato 3 carregando
            director.KillPlaneEnabled = false;
            LevelHandoff.PreloadLevel3();
            MusicPlayer.Instance?.ScratchStop();   // disco arranhado
            StartCoroutine(Collapse());
        }

        IEnumerator Collapse()
        {
            yield return new WaitForSeconds(collapseDelay);
            world.Enter(Area.Abyss, Cam);
            world.Floor.Collapse();
        }

        void OnLevel3Trigger()
        {
            LevelEvents.RaiseTriggerLevel3Transition();
            director.FlushPlayTime();
            if (LevelHandoff.EnterLevel3(player)) return;
            // sem cena do Ato 3 no Build Profile: avisa e deixa morrer na queda
            GameEvents.RaiseBigMessage("", "ACT III NOT FOUND");
            director.PauseBlocked = false;
            director.KillPlaneEnabled = true;
        }
    }
}
