using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wrath.Core;
using Wrath.Enemies;

namespace Wrath.UI
{
    /// <summary>
    /// Câmera do menu principal, viva e interativa:
    /// - gira devagar pela arena, com o anjo flutuando acima do selo e brasas subindo no ar;
    /// - segue o mouse de leve (paralaxe) e a cabeça do anjo olha para o cursor;
    /// - clicar na arena faz um Pilar de Luz cair ali (com relâmpago); o anjo reage ao botão em foco.
    /// Ao jogar, o anjo some num clarão e a câmera voa até os olhos do jogador.
    /// </summary>
    public class MenuCamera : MonoBehaviour
    {
        public static MenuCamera Instance { get; private set; }

        public float radius = 13f;
        public float height = 4.2f;
        public float orbitSpeed = 4f;
        [Tooltip("Gira a câmera para a esquerda: o anjo fica no terço direito da tela, longe do texto do menu.")]
        public float yawOffset = 20f;
        public float parallaxYaw = 5f;
        public float parallaxPitch = 3f;

        Camera cam;
        Vector3 center;
        float angle = 200f;
        bool transitioning;
        GameObject showcase;
        AngelVisual angel;
        Vector2 parallax;
        float shake;
        float nextClick;
        float reactUntil;

        public Camera Cam => cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public static MenuCamera Create(Vector3 arenaCenter, bool withAngel)
        {
            var go = new GameObject("[MenuCamera]");
            var m = go.AddComponent<MenuCamera>();
            Instance = m;
            m.center = arenaCenter;
            m.cam = go.AddComponent<Camera>();
            m.cam.fieldOfView = 58f;
            m.cam.nearClipPlane = 0.1f;
            m.cam.farClipPlane = 400f;
            m.cam.depth = 10f;
            m.cam.clearFlags = CameraClearFlags.Skybox;
            m.cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (withAngel) m.SpawnAngel();
            m.SpawnEmbers();
            // luz de preenchimento quente no chão da arena (só no menu)
            var fill = new GameObject("MenuFillLight");
            fill.transform.position = arenaCenter + Vector3.up * 3f;
            var fl = fill.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1f, 0.38f, 0.22f);
            fl.range = 34f;
            fl.intensity = 5f;
            fl.shadows = LightShadows.None;
            m.fillLight = fill;
            m.Place(0f);
            return m;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void SpawnAngel()
        {
            showcase = new GameObject("MenuAngel");
            showcase.transform.position = center + Vector3.up * 6.8f;
            angel = showcase.AddComponent<AngelVisual>();
            angel.SetPose(AngelVisual.Pose.Idle, 60f);
            // luz de destaque no anjo (só no menu): branco quente, do lado da câmera
            var lg = new GameObject("AngelKeyLight");
            lg.transform.SetParent(showcase.transform, false);
            keyLight = lg.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(1f, 0.82f, 0.7f);
            keyLight.range = 14f;
            keyLight.intensity = 9f;
            keyLight.shadows = LightShadows.None;
        }

        Light keyLight;
        GameObject fillLight;

        /// <summary>Brasas que sobem devagar pela arena inteira (já cheias quando o menu abre).</summary>
        void SpawnEmbers()
        {
            var go = new GameObject("MenuEmbers");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = center + Vector3.up * 0.3f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.16f);
            main.gravityModifier = -0.04f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(2.2f, 0.7f, 0.18f), new Color(1.6f, 0.18f, 0.06f));
            var em = ps.emission;
            em.rateOverTime = 70f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 1f, 44f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.3f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyFire);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            embersGo = go;
        }

        GameObject embersGo;

        void Update()
        {
            if (transitioning) return;
            float dt = Time.unscaledDeltaTime;
            angle += orbitSpeed * dt;

            // paralaxe: o mouse puxa a câmera de leve
            var mouse = Mouse.current;
            Vector2 target = Vector2.zero;
            if (mouse != null && Screen.width > 0)
            {
                Vector2 p = mouse.position.ReadValue();
                target = new Vector2(p.x / Screen.width * 2f - 1f, p.y / Screen.height * 2f - 1f);
                target = Vector2.ClampMagnitude(target, 1.4f);
            }
            parallax = Vector2.Lerp(parallax, target, 1f - Mathf.Exp(-3f * dt));
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
            Place(Time.unscaledTime);

            if (mouse != null)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                if (angel != null)
                {
                    float d = Vector3.Distance(cam.transform.position, showcase.transform.position);
                    angel.LookAtPoint = ray.GetPoint(d * 0.8f);
                }
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (mouse.leftButton.wasPressedThisFrame && !overUi && Time.unscaledTime >= nextClick) StrikeAt(ray);
            }
            if (angel != null && reactUntil > 0f && Time.unscaledTime > reactUntil) { reactUntil = 0f; angel.SetFireBoost(0f); }
        }

        /// <summary>Clique na arena: um Pilar de Luz cai onde o raio acertar, com relâmpago e tremida.</summary>
        void StrikeAt(Ray ray)
        {
            if (!Physics.Raycast(ray, out RaycastHit hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            nextClick = Time.unscaledTime + 0.35f;
            JudgementPillar.Spawn(hit.point, 1.8f, 0.4f, 0f, null, AngelPalette.Holy);
            if (HellSky.Instance != null) HellSky.Instance.Strike(0.7f);
            StartCoroutine(ShakeLater(0.4f));
            if (angel != null)
            {
                angel.SetPose(AngelVisual.Pose.Cast, 14f);
                angel.SetFireBoost(1.5f);
                angel.Flash(0.15f);
                reactUntil = Time.unscaledTime + 0.8f;
            }
        }

        IEnumerator ShakeLater(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            shake = 1f;
        }

        /// <summary>O anjo reage ao item em foco no menu.</summary>
        public void React(AngelVisual.Pose pose, float halo, float fire)
        {
            if (angel == null) return;
            angel.SetPose(pose, 7f);
            angel.SetHaloBoost(halo);
            angel.SetFireBoost(fire);
            reactUntil = 0f;
        }

        void Place(float t)
        {
            float a = angle * Mathf.Deg2Rad;
            Vector3 pos = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius + Vector3.up * (height + Mathf.Sin(t * 0.35f) * 0.6f);
            Vector3 look = center + Vector3.up * (showcase != null ? 7.4f : 3f);
            Quaternion rot = Quaternion.LookRotation(look - pos) * Quaternion.Euler(-parallax.y * parallaxPitch, -yawOffset + parallax.x * parallaxYaw, 0f);
            if (shake > 0f)
            {
                float s = shake * shake;
                pos += new Vector3(Mathf.PerlinNoise(t * 25f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 25f) - 0.5f, 0f) * 0.5f * s;
                rot *= Quaternion.Euler((Mathf.PerlinNoise(t * 30f, 5f) - 0.5f) * 3f * s, (Mathf.PerlinNoise(5f, t * 30f) - 0.5f) * 3f * s, 0f);
            }
            transform.SetPositionAndRotation(pos, rot);

            // o sol eclipsado fica atrás da cena, à esquerda do anjo e acima das paredes
            if (HellSky.Instance != null)
            {
                Vector3 f = look - pos; f.y = 0f;
                f = Quaternion.Euler(0f, -yawOffset - 16f, 0f) * f.normalized;
                HellSky.Instance.SetSunDirection(f * Mathf.Cos(27f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(27f * Mathf.Deg2Rad));
            }
            if (keyLight != null && showcase != null)
            {
                Vector3 toCam = pos - showcase.transform.position;
                keyLight.transform.position = showcase.transform.position + toCam.normalized * 4f + Vector3.up * 2.5f;
            }
            if (showcase != null)
            {
                Vector3 d = pos - showcase.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                    showcase.transform.rotation = Quaternion.Slerp(showcase.transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-1.5f * Time.unscaledDeltaTime));
            }
        }

        /// <summary>O anjo some num clarão e a câmera voa até a câmera do jogador. onDone é chamado ao chegar.</summary>
        public void FlyTo(Camera target, float duration, Action onDone)
        {
            if (transitioning) return;
            StartCoroutine(Fly(target, duration, onDone));
        }

        IEnumerator Fly(Camera target, float duration, Action onDone)
        {
            transitioning = true;
            if (showcase != null)
            {
                var pal = AngelPalette.Holy;
                AngelFX.Flash(showcase.transform.position, 4f, pal.Core, 0.4f, 14f);
                AngelFX.Burst(showcase.transform.position, Vector3.up, 60, pal.Glow, 3f, 14f, 1f, 0.1f, 0.35f, 0.4f, 1.1f, 1.2f);
                Destroy(showcase);
                showcase = null;
                angel = null;
            }
            if (HellSky.Instance != null) HellSky.Instance.Strike(1f);
            if (fillLight != null) Destroy(fillLight);
            if (embersGo != null)
            {
                var ps = embersGo.GetComponent<ParticleSystem>();
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(embersGo, 12f);
            }
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            float f0 = cam.fieldOfView;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (target != null)
                {
                    transform.SetPositionAndRotation(Vector3.Lerp(p0, target.transform.position, k), Quaternion.Slerp(r0, target.transform.rotation, k));
                    cam.fieldOfView = Mathf.Lerp(f0, target.fieldOfView, k);
                }
                yield return null;
            }
            onDone?.Invoke();
            Destroy(gameObject);
        }
    }
}
