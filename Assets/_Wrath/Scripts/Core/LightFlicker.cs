using UnityEngine;

namespace Wrath.Core
{
    /// <summary>Faz uma luz tremular (braseiros, selo do chão). Opcionalmente pulsa a escala de um objeto (a chama).</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float amount = 0.25f;
        public float speed = 9f;
        public Transform pulseTarget;
        public float pulseAmount = 0.15f;

        Light lightComp;
        float baseIntensity;
        Vector3 baseScale;
        float seed;

        void Awake()
        {
            lightComp = GetComponent<Light>();
            baseIntensity = lightComp.intensity;
            if (pulseTarget != null) baseScale = pulseTarget.localScale;
            seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed) - 0.5f;
            lightComp.intensity = baseIntensity * (1f + n * 2f * amount);
            if (pulseTarget != null) pulseTarget.localScale = baseScale * (1f + n * 2f * pulseAmount);
        }
    }
}
