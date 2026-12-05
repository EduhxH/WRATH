using System.Collections;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Levels
{
    /// <summary>
    /// A voz da luz-guia no Ato 1 (VoiceLines): só uma fala de motivação quando o título some ("Wake, pilgrim...").
    /// As teclas já aparecem na tela (painel da espada, pausa); a luz mostra o caminho sem falar.
    /// A segunda fala ("There it is. A fallen one...") fica no Level12Flow (BossIntro).
    /// </summary>
    public class GuideVoice : MonoBehaviour
    {
        [Tooltip("Segundos depois do título até a fala (a câmera ainda está voando até os olhos).")]
        public float wakeDelay = 2.5f;

        GameDirector director;

        public static GuideVoice Attach(GameObject host, GameDirector director, Level12World world, Transform player)
        {
            var v = host.AddComponent<GuideVoice>();
            v.director = director;
            return v;
        }

        IEnumerator Start()
        {
            while (director != null && director.InMenu) yield return null;
            yield return new WaitForSeconds(wakeDelay);
            VoiceLines.Say("guide_wake");
        }
    }
}
