using System.Collections;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Levels
{
    /// <summary>
    /// A voz da luz-guia no Ato 1 (VoiceLines, falas guide_*): acorda o jogador quando o título some, chama quando ele
    /// fica para trás, mostra as relíquias no altar, comenta a espada, manda para o poço e fala no mergulho.
    /// A fala do Ato 2 ("There it is. A fallen one...") fica no Level12Flow (BossIntro).
    /// </summary>
    public class GuideVoice : MonoBehaviour
    {
        [Tooltip("Segundos depois do título até a primeira fala (a câmera ainda está voando até os olhos).")]
        public float wakeDelay = 2.5f;
        [Tooltip("Segundos com a luz esperando antes de chamar o jogador.")]
        public float lagCall = 5f;
        [Tooltip("Intervalo mínimo entre dois chamados.")]
        public float lagCooldown = 25f;

        GameDirector director;
        Level12World world;
        Transform player;
        bool awake, relicsSaid, wellDone;

        public static GuideVoice Attach(GameObject host, GameDirector director, Level12World world, Transform player)
        {
            var v = host.AddComponent<GuideVoice>();
            v.director = director;
            v.world = world;
            v.player = player;
            world.Altar.Taken += v.OnWeaponsTaken;
            world.WellEntered += v.OnWellEntered;
            return v;
        }

        IEnumerator Start()
        {
            while (director != null && director.InMenu) yield return null;
            yield return new WaitForSeconds(wakeDelay);
            if (wellDone) yield break;
            VoiceLines.Say("guide_wake");
            awake = true;
        }

        void Update()
        {
            if (!awake || wellDone || director.IsPaused) return;
            var g = world.Guide;
            if (g == null || !g.isActiveAndEnabled || player == null) return;

            if (g.WaitingTime > lagCall) VoiceLines.SayOneOf(false, lagCooldown, "guide_stay_close", "guide_this_way");

            // primeiro caminho (até o altar): fala quando o jogador chega perto da luz rodeando as armas
            if (!relicsSaid && g.PathIndex == 1 && g.AtGoal && Vector3.Distance(player.position, g.transform.position) < 9f)
                relicsSaid = VoiceLines.Say("guide_relics", false) > 0f;
        }

        void OnWeaponsTaken()
        {
            relicsSaid = true;
            if (wellDone) return;
            StartCoroutine(BladeThenWell());
        }

        IEnumerator BladeThenWell()
        {
            float d = VoiceLines.Say("guide_blade");
            yield return new WaitForSeconds(d + 1.2f);
            if (!wellDone) VoiceLines.Say("guide_well", false);
        }

        void OnWellEntered()
        {
            wellDone = true;
            StopAllCoroutines();
            VoiceLines.Say("guide_breathe");
        }

        void OnDestroy()
        {
            if (world == null) return;
            if (world.Altar != null) world.Altar.Taken -= OnWeaponsTaken;
            world.WellEntered -= OnWellEntered;
        }
    }
}
