using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Levels
{
    /// <summary>
    /// Transição "Espelho d'Água" (Ato 1 → Ato 2), 3 segundos:
    ///   1. Mergulho (40%): respingo no poço; a câmera afunda, gira 0° → 180° e o som fica abafado (passa-baixa no
    ///      AudioListener); a tela fica verde-água (debaixo d'água), bolhas sobem em volta e um clarão branco/ciano cobre tudo.
    ///   2. Troca (10%): com a tela toda branca, o jogador vai para o fundo da piscina do Ato 2.
    ///   3. Emergir (50%): respingo na piscina e um impulso joga o jogador de baixo para cima para fora da água;
    ///      a câmera termina o giro (180° → 360°), o clarão some, gotas escorrem na frente da câmera e o som volta.
    /// Os dois atos estão na mesma cena, então não há carregamento: o clarão só esconde o teleporte.
    /// </summary>
    public class MirrorWaterTransition : MonoBehaviour
    {
        public float duration = 3f;
        public Color flashColor = new Color(0.8f, 1f, 1f);
        public Color underwaterColor = new Color(0.08f, 0.38f, 0.42f, 0.55f);
        public float diveDepth = 1.1f;
        public float muffledCutoff = 450f;

        public bool Running { get; private set; }

        Image flash;
        ParticleSystem bubbles, splash, drops;

        /// <summary>Cria as partículas da transição (bolhas, respingos, gotas na câmera).</summary>
        public void Init(LevelKit kit)
        {
            var circle = WrathMaterials.CircleTexture();
            bubbles = kit.Particles(transform, "Bubbles", Vector3.zero, new Vector3(2.5f, 0.5f, 2.5f), 200, 0f, new Vector2(0.8f, 1.6f), new Vector2(0.03f, 0.1f),
                                    new Color(0.8f, 1.2f, 1.3f, 0.9f), new Color(0.6f, 1f, 1.1f, 0.6f), new Vector3(0f, 2.5f, 0f), 0.8f, circle, false, false);
            splash = kit.BurstSystem(transform, "Splash", 400, 1.6f, null, true);
            drops = kit.Particles(transform, "CameraDrops", Vector3.zero, new Vector3(1.4f, 0.1f, 0.2f), 120, 0f, new Vector2(0.6f, 1.1f), new Vector2(0.015f, 0.035f),
                                  new Color(0.8f, 1.1f, 1.2f, 0.8f), new Color(0.6f, 0.9f, 1f, 0.5f), new Vector3(0f, -1.6f, 0f), 0.1f, null, true, false);
        }

        void SplashAt(Vector3 pos)
        {
            LevelKit.Burst(splash, pos, 70, new Color(0.7f, 1.2f, 1.3f, 0.9f), 3f, 8f, 0.07f, 0.9f, 0.7f, 1.2f);
            LevelKit.Burst(splash, pos, 14, new Color(0.6f, 0.9f, 1f, 0.35f), 0.5f, 1.5f, 0.9f, 1.2f, 1f, 0.3f);
        }

        void Emit(ParticleSystem ps, Transform follow, Vector3 localOffset, float rate)
        {
            if (ps == null) return;
            ps.transform.SetParent(follow, false);
            ps.transform.localPosition = localOffset;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (!ps.isPlaying) ps.Play();
        }

        void Awake()
        {
            var canvasGo = new GameObject("MirrorFlash");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;   // acima do HUD (100), abaixo dos menus (200)
            var imgGo = new GameObject("Flash");
            imgGo.transform.SetParent(canvasGo.transform, false);
            flash = imgGo.AddComponent<Image>();
            flash.raycastTarget = false;
            var rt = flash.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            SetFlash(0f);
        }

        void SetFlash(float a)
        {
            flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, a);
            flash.enabled = a > 0.001f;
        }

        /// <summary>
        /// Roda a transição. onSwap acontece com a tela toda branca, logo depois do teleporte (troque a atmosfera ali).
        /// onDone: o jogador já tem o controle de volta.
        /// </summary>
        public void Play(WrathPlayer player, Transform destination, Vector3 emergeImpulse, Action onSwap, Action onDone)
        {
            if (Running || player == null || destination == null) return;
            StartCoroutine(Run(player, destination, emergeImpulse, onSwap, onDone));
        }

        IEnumerator Run(WrathPlayer player, Transform destination, Vector3 emergeImpulse, Action onSwap, Action onDone)
        {
            Running = true;
            WrathInput.GameplayEnabled = false;
            var cam = player.Camera.Cam.transform;
            var lowPass = cam.GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.enabled = true;
            lowPass.cutoffFrequency = 22000f;

            float dive = duration * 0.4f, hold = duration * 0.1f, rise = duration * 0.5f;

            // 1. mergulho
            SplashAt(player.transform.position + Vector3.up * 0.5f);
            Emit(bubbles, cam, new Vector3(0f, -0.8f, 0.6f), 160f);
            for (float t = 0f; t < dive; t += Time.deltaTime)
            {
                float k = t / dive, e = Mathf.SmoothStep(0f, 1f, k);
                cam.localPosition = Vector3.down * (diveDepth * e);
                cam.localRotation = Quaternion.Euler(0f, 0f, 180f * e);
                // verde-água debaixo d'água, depois o clarão
                float under = Mathf.Clamp01(k / 0.3f), white = Mathf.Clamp01((k - 0.45f) / 0.55f);
                var col = Color.Lerp(underwaterColor, flashColor, white);
                flash.color = new Color(col.r, col.g, col.b, Mathf.Lerp(underwaterColor.a * under, 1f, white));
                flash.enabled = true;
                lowPass.cutoffFrequency = Mathf.Lerp(22000f, muffledCutoff, Mathf.Sqrt(e));
                yield return null;
            }
            Emit(bubbles, transform, Vector3.zero, 0f);
            SetFlash(1f);
            cam.localRotation = Quaternion.Euler(0f, 0f, 180f);
            lowPass.cutoffFrequency = muffledCutoff;

            // 2. troca, escondida pelo clarão
            player.Motor.Teleport(destination.position, destination.rotation);
            player.Camera.SetLook(destination.eulerAngles.y, -12f);   // olhando um pouco para cima ao sair da água
            onSwap?.Invoke();
            for (float t = 0f; t < hold; t += Time.deltaTime) yield return null;

            // 3. emergir de baixo para cima
            player.Motor.AddImpulse(emergeImpulse);
            SplashAt(destination.position + Vector3.up * 0.6f);
            Emit(drops, cam, new Vector3(0f, 0.35f, 0.45f), 90f);
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float k = t / rise, e = Mathf.SmoothStep(0f, 1f, k);
                cam.localPosition = Vector3.down * (diveDepth * (1f - Mathf.Clamp01(k * 3f)));
                cam.localRotation = Quaternion.Euler(0f, 0f, 180f + 180f * e);
                SetFlash(1f - e);
                lowPass.cutoffFrequency = Mathf.Lerp(muffledCutoff, 22000f, e * e);
                yield return null;
            }
            cam.localPosition = Vector3.zero;
            cam.localRotation = Quaternion.identity;
            SetFlash(0f);
            Emit(drops, transform, Vector3.zero, 0f);
            lowPass.enabled = false;
            WrathInput.GameplayEnabled = true;
            Running = false;
            onDone?.Invoke();
        }
    }
}
