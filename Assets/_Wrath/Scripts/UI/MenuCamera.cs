using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Wrath.Enemies;

namespace Wrath.UI
{
    /// <summary>
    /// Câmera do menu principal: gira devagar pela arena olhando o selo, com o anjo flutuando acima dele.
    /// Ao jogar, voa até os olhos do jogador e devolve a câmera para ele.
    /// </summary>
    public class MenuCamera : MonoBehaviour
    {
        public float radius = 15f;
        [Tooltip("Gira a câmera para a esquerda: o anjo fica no terço direito da tela, longe do texto do menu.")]
        public float yawOffset = 26f;
        public float height = 5.5f;
        public float orbitSpeed = 4f;     // graus por segundo

        Camera cam;
        Vector3 center;
        float angle = 200f;
        bool transitioning;
        GameObject showcase;
        AngelVisual angel;

        public Camera Cam => cam;

        public static MenuCamera Create(Vector3 arenaCenter, bool withAngel)
        {
            var go = new GameObject("[MenuCamera]");
            var m = go.AddComponent<MenuCamera>();
            m.center = arenaCenter;
            m.cam = go.AddComponent<Camera>();
            m.cam.fieldOfView = 58f;
            m.cam.nearClipPlane = 0.1f;
            m.cam.farClipPlane = 400f;
            m.cam.depth = 10f;
            m.cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (withAngel) m.SpawnAngel();
            m.Place(0f);
            return m;
        }

        void SpawnAngel()
        {
            showcase = new GameObject("MenuAngel");
            showcase.transform.position = center + Vector3.up * 6.8f;
            angel = showcase.AddComponent<AngelVisual>();
            angel.SetPose(AngelVisual.Pose.Idle, 60f);
        }

        void Update()
        {
            if (transitioning) return;
            angle += orbitSpeed * Time.unscaledDeltaTime;
            Place(Time.unscaledTime);
        }

        void Place(float t)
        {
            float a = angle * Mathf.Deg2Rad;
            Vector3 pos = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius + Vector3.up * (height + Mathf.Sin(t * 0.35f) * 0.6f);
            Vector3 look = center + Vector3.up * (showcase != null ? 5.8f : 2f);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos) * Quaternion.Euler(0f, -yawOffset, 0f));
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
