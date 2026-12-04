using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wrath.Core;

namespace Wrath.UI
{
    /// <summary>
    /// Câmera do menu principal: mostra o lobby (ruínas do templo) da passarela alta, balançando devagar de um lado
    /// para o outro, com poeira no ar e uma leve paralaxe que segue o mouse.
    /// Ao jogar, voa até os olhos do jogador (que já está no lobby).
    /// </summary>
    public class MenuCamera : MonoBehaviour
    {
        public static MenuCamera Instance { get; private set; }

        [Tooltip("Quanto a câmera anda para cada lado, em metros.")]
        public float swayDistance = 3f;
        [Tooltip("Segundos para ir e voltar.")]
        public float swayPeriod = 40f;
        public float parallaxYaw = 4f;
        public float parallaxPitch = 2.5f;

        Camera cam;
        Vector3 basePos, target;
        Vector2 parallax;
        bool transitioning;
        GameObject dust;

        public Camera Cam => cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public static MenuCamera Create(Vector3 position, Vector3 lookAt)
        {
            var go = new GameObject("[MenuCamera]");
            var m = go.AddComponent<MenuCamera>();
            Instance = m;
            m.basePos = position;
            m.target = lookAt;
            m.cam = go.AddComponent<Camera>();
            m.cam.fieldOfView = 58f;
            m.cam.nearClipPlane = 0.1f;
            m.cam.farClipPlane = 400f;
            m.cam.depth = 10f;
            m.cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            m.SpawnDust();
            m.Place(0f);
            return m;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Poeira clara flutuando entre a câmera e a árvore (já cheia quando o menu abre).</summary>
        void SpawnDust()
        {
            dust = new GameObject("MenuDust");
            dust.transform.position = Vector3.Lerp(basePos, target, 0.5f);
            var ps = dust.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.gravityModifier = 0.002f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.3f, 1.3f, 1.15f, 0.7f), new Color(0.8f, 0.85f, 0.75f, 0.5f));
            var em = ps.emission;
            em.rateOverTime = 45f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 10f, 30f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.2f;
            noise.scrollSpeed = 0.1f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = dust.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyFire);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        void Update()
        {
            if (transitioning) return;
            float dt = Time.unscaledDeltaTime;
            var mouse = Mouse.current;
            Vector2 aim = Vector2.zero;
            if (mouse != null && Screen.width > 0)
            {
                Vector2 p = mouse.position.ReadValue();
                aim = Vector2.ClampMagnitude(new Vector2(p.x / Screen.width * 2f - 1f, p.y / Screen.height * 2f - 1f), 1.4f);
            }
            parallax = Vector2.Lerp(parallax, aim, 1f - Mathf.Exp(-3f * dt));
            Place(Time.unscaledTime);
        }

        void Place(float t)
        {
            Vector3 toTarget = target - basePos;
            Vector3 side = Vector3.Cross(Vector3.up, toTarget).normalized;
            float s = Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(1f, swayPeriod));
            Vector3 pos = basePos + side * (s * swayDistance) + Vector3.up * (Mathf.Sin(t * 0.3f) * 0.25f);
            Quaternion rot = Quaternion.LookRotation(target - pos) * Quaternion.Euler(-parallax.y * parallaxPitch, parallax.x * parallaxYaw, 0f);
            transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>A câmera voa até a câmera do jogador. onDone é chamado ao chegar.</summary>
        public void FlyTo(Camera destination, float duration, Action onDone)
        {
            if (transitioning) return;
            StartCoroutine(Fly(destination, duration, onDone));
        }

        IEnumerator Fly(Camera destination, float duration, Action onDone)
        {
            transitioning = true;
            if (dust != null)
            {
                var ps = dust.GetComponent<ParticleSystem>();
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(dust, 12f);
            }
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            float f0 = cam.fieldOfView;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (destination != null)
                {
                    transform.SetPositionAndRotation(Vector3.Lerp(p0, destination.transform.position, k), Quaternion.Slerp(r0, destination.transform.rotation, k));
                    cam.fieldOfView = Mathf.Lerp(f0, destination.fieldOfView, k);
                }
                yield return null;
            }
            onDone?.Invoke();
            Destroy(gameObject);
        }
    }
}
