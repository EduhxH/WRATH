using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wrath.UI
{
    /// <summary>
    /// Por trás dos menus o mundo vira uma imagem vermelha e preta (preto-e-branco tingido de vermelho, contraste
    /// alto e vinheta), como a arte em duotom dos menus dos jogos de ação. É um Volume global de prioridade alta cujo
    /// peso entra e sai com o menu (tempo sem escala: funciona com o jogo pausado). Sem menu o objeto fica desligado,
    /// e os scripts que mexem no Volume da cena (GameSettings, atos) pulam este (IsMenuVolume).
    /// </summary>
    public class MenuGrade : MonoBehaviour
    {
        static MenuGrade instance;
        Volume volume;
        float weight, target, speed = 3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        /// <summary>Este Volume é o do menu (os outros scripts não devem mexer nele).</summary>
        public static bool IsMenuVolume(Volume v) => v != null && v.GetComponent<MenuGrade>() != null;

        /// <summary>Liga ou desliga o filtro do menu; seconds = duração da transição.</summary>
        public static void Set(bool on, float seconds = 0.35f)
        {
            if (instance == null)
            {
                if (!on) return;
                instance = new GameObject("[MenuGrade]").AddComponent<MenuGrade>();
            }
            instance.target = on ? 1f : 0f;
            instance.speed = 1f / Mathf.Max(0.01f, seconds);
            if (on) instance.gameObject.SetActive(true);
            if (on && seconds <= 0.011f) instance.weight = 1f;
        }

        void Awake()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 500f;
            volume.weight = 0f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.name = "WRATH_MenuGrade";
            // preto-e-branco já tingido: cada canal de saída recebe a luminância (pesos de Rec.601) vezes a tinta.
            // (No URP o filtro de cor e a mistura de canais vêm antes da saturação: saturação -100 apagaria o tom.)
            var c = prof.Add<ColorAdjustments>(false);
            c.active = true;
            c.contrast.Override(34f);
            c.postExposure.Override(0.15f);
            // neutraliza o que a cena já faz (o Ato 4 tira toda a cor com saturação −100, que apagaria o vermelho)
            c.saturation.Override(0f);
            c.colorFilter.Override(Color.white);
            c.hueShift.Override(0f);
            var mix = prof.Add<ChannelMixer>(false);
            mix.active = true;
            Vector3 luma = new Vector3(30f, 59f, 11f);
            Vector3 tint = new Vector3(2.05f, 0.36f, 0.34f);
            mix.redOutRedIn.Override(luma.x * tint.x); mix.redOutGreenIn.Override(luma.y * tint.x); mix.redOutBlueIn.Override(luma.z * tint.x);
            mix.greenOutRedIn.Override(luma.x * tint.y); mix.greenOutGreenIn.Override(luma.y * tint.y); mix.greenOutBlueIn.Override(luma.z * tint.y);
            mix.blueOutRedIn.Override(luma.x * tint.z); mix.blueOutGreenIn.Override(luma.y * tint.z); mix.blueOutBlueIn.Override(luma.z * tint.z);
            var v = prof.Add<Vignette>(false);
            v.active = true;
            v.color.Override(Color.black);
            v.intensity.Override(0.42f);
            v.smoothness.Override(0.55f);
            volume.sharedProfile = prof;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (volume != null && volume.sharedProfile != null) Destroy(volume.sharedProfile);
        }

        void Update()
        {
            weight = Mathf.MoveTowards(weight, target, Time.unscaledDeltaTime * speed);
            float k = weight * weight * (3f - 2f * weight);
            volume.weight = k;
            if (weight <= 0f && target <= 0f) gameObject.SetActive(false);
        }
    }
}
