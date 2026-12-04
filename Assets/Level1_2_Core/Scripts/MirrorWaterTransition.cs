using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Levels
{
    /// <summary>
    /// Transição "Espelho d'Água" (Ato 1 → Ato 2), cerca de 5 segundos:
    ///   1. Olhar: o jogador vira e olha para baixo; a água do poço vira um espelho e ele vê o próprio reflexo
    ///      (um cavaleiro debruçado sobre o poço, emoldurado pela árvore e pelo buraco do teto).
    ///   2. Encarar: os olhos do reflexo acendem e ele estende o braço para cima, na direção do jogador.
    ///   3. Mão: uma mão pálida rompe a água (respingo e onda em anel), o braço saindo de dentro do poço.
    ///   4. Agarrar: os dedos se fecham sobre a câmera; a tela treme.
    ///   5. Puxão: a mão arrasta o jogador para dentro da água; a câmera gira 180°, o som abafa, bolhas, clarão.
    ///   6. Emergir: com a tela branca o jogador vai para o fundo da piscina do Ato 2 e sai de baixo para cima.
    ///
    /// Como funciona o espelho: uma segunda câmera fica embaixo d'água, no ponto espelhado da câmera do jogador,
    /// e desenha numa textura pequena (estilo PS1). O shader WRATH/MirrorWater põe essa imagem na água em espaço de
    /// tela. Essa câmera não é espelhada (só reposicionada), então a imagem sai invertida na horizontal e o shader
    /// desfaz isso: não é preciso inverter o culling. Um plano de corte oblíquo esconde o que está abaixo da água.
    /// O reflexo do jogador é um corpo que só a câmera do espelho vê (camada ReflectionLayer).
    /// </summary>
    public class MirrorWaterTransition : MonoBehaviour
    {
        [Header("Tempos (segundos)")]
        public float lookTime = 0.8f;
        public float stareTime = 0.9f;
        public float handRiseTime = 0.35f;
        public float grabTime = 0.4f;
        public float pullTime = 0.55f;
        public float holdTime = 0.3f;
        public float emergeTime = 1.8f;

        [Header("Visual")]
        public Color flashColor = new Color(0.8f, 1f, 1f);
        public Color underwaterColor = new Color(0.08f, 0.38f, 0.42f, 0.55f);
        [Tooltip("Inclinação da câmera olhando para a água (graus para baixo).")]
        public float lookPitch = 80f;
        public float muffledCutoff = 450f;
        [Tooltip("Largura da textura do reflexo (pixels): pequena de propósito, estilo PS1.")]
        public int mirrorResolution = 640;
        [Tooltip("Quanto a câmera abaixa ao se ajoelhar na beira do poço (o reflexo fica mais perto e maior).")]
        public float kneelDepth = 0.55f;

        /// <summary>Camadas usadas só durante a transição (sem nome no projeto: só precisam estar livres).</summary>
        public const int ReflectionLayer = 31, ViewmodelLayer = 30;

        public bool Running { get; private set; }
        public float Duration => lookTime + stareTime + handRiseTime + grabTime + pullTime + holdTime + emergeTime;

        Image flash;
        ParticleSystem bubbles, splash, drops, handDrips;

        // espelho
        Camera mirrorCam;
        RenderTexture mirrorRT;
        Material mirrorMat;
        Renderer water;
        Material waterOriginal;
        float waterY;
        Vector3 wellCenter;

        // reflexo do jogador e a mão
        Transform self, selfTorso, selfHead, selfArm, hand, forearm;
        Material eyeMat;
        Light eyeLight;
        readonly List<(Transform joint, float maxAngle)> fingerJoints = new List<(Transform, float)>();

        // estado aplicado no LateUpdate (depois do PlayerCamera, que posiciona a câmera)
        WrathPlayer player;
        Camera cam;
        bool active, handOn;
        float camDown, roll, reach, eyes, rise, grab, bulge;
        Vector3 emergePoint;
        int mainMask;
        readonly List<(GameObject go, int layer)> viewmodelLayers = new List<(GameObject, int)>();

        // =====================================================================
        // Montagem
        // =====================================================================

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
            SetFlash(flashColor, 0f);
        }

        /// <summary>Cria as partículas, o reflexo do jogador, a mão e a câmera do espelho (tudo desligado até Play).</summary>
        public void Init(LevelKit kit)
        {
            var circle = WrathMaterials.CircleTexture();
            bubbles = kit.Particles(transform, "Bubbles", Vector3.zero, new Vector3(2.5f, 0.5f, 2.5f), 200, 0f, new Vector2(0.8f, 1.6f), new Vector2(0.03f, 0.1f),
                                    new Color(0.8f, 1.2f, 1.3f, 0.9f), new Color(0.6f, 1f, 1.1f, 0.6f), new Vector3(0f, 2.5f, 0f), 0.8f, circle, false, false);
            splash = kit.BurstSystem(transform, "Splash", 400, 1.6f, null, true);
            drops = kit.Particles(transform, "CameraDrops", Vector3.zero, new Vector3(1.4f, 0.1f, 0.2f), 120, 0f, new Vector2(0.6f, 1.1f), new Vector2(0.015f, 0.035f),
                                  new Color(0.8f, 1.1f, 1.2f, 0.8f), new Color(0.6f, 0.9f, 1f, 0.5f), new Vector3(0f, -1.6f, 0f), 0.1f, null, true, false);
            BuildSelf(kit);
            BuildHand(kit);

            var shader = Resources.Load<Shader>("WRATH_MirrorWater");
            if (shader == null) shader = Shader.Find("WRATH/MirrorWater");
            if (shader != null)
            {
                mirrorMat = new Material(shader) { name = "MirrorWater (runtime)" };
                mirrorMat.SetTexture("_RippleTex", ProcTex.Water());
                kit.Track(mirrorMat);
            }

            var camGo = new GameObject("MirrorCamera");
            camGo.transform.SetParent(transform, false);
            mirrorCam = camGo.AddComponent<Camera>();
            mirrorCam.enabled = false;
            mirrorCam.allowHDR = false;
            mirrorCam.allowMSAA = false;
            mirrorCam.clearFlags = CameraClearFlags.SolidColor;
            var data = mirrorCam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.antialiasing = AntialiasingMode.None;
        }

        /// <summary>Água do poço que vira espelho (altura da superfície e centro do poço, no mundo).</summary>
        public void SetWell(Renderer waterRenderer, float surfaceY, Vector3 center)
        {
            water = waterRenderer;
            waterY = surfaceY;
            wellCenter = center;
        }

        /// <summary>O reflexo: um cavaleiro debruçado sobre o poço, que só a câmera do espelho vê.</summary>
        void BuildSelf(LevelKit kit)
        {
            var iron = kit.Lit(ProcTex.MossyStone(), new Color(0.32f, 0.32f, 0.34f), 0.5f);
            var cloth = kit.Lit(null, new Color(0.42f, 0.05f, 0.05f), 0.1f);
            var dark = kit.Glow(new Color(0.01f, 0.01f, 0.01f));
            var gold = kit.Lit(null, new Color(0.9f, 0.7f, 0.3f), 0.7f);
            eyeMat = kit.Glow(Color.black);
            eyeMat = new Material(eyeMat) { name = "MirrorEyes" };
            kit.Track(eyeMat);

            self = new GameObject("MirrorSelf").transform;
            self.SetParent(transform, false);
            Part(kit, self, "Hips", new Vector3(0f, 0.98f, 0f), new Vector3(0.36f, 0.22f, 0.22f), iron);
            Part(kit, self, "LegL", new Vector3(-0.1f, 0.46f, 0f), new Vector3(0.14f, 0.92f, 0.16f), iron);
            Part(kit, self, "LegR", new Vector3(0.1f, 0.46f, 0f), new Vector3(0.14f, 0.92f, 0.16f), iron);
            selfTorso = Pivot(self, "Torso", new Vector3(0f, 1.08f, 0f));
            Part(kit, selfTorso, "Chest", new Vector3(0f, 0.28f, 0f), new Vector3(0.42f, 0.56f, 0.26f), iron);
            Part(kit, selfTorso, "Tabard", new Vector3(0f, 0.2f, 0.14f), new Vector3(0.34f, 0.5f, 0.04f), cloth);
            Part(kit, selfTorso, "CrossV", new Vector3(0f, 0.26f, 0.165f), new Vector3(0.05f, 0.26f, 0.01f), gold);
            Part(kit, selfTorso, "CrossH", new Vector3(0f, 0.3f, 0.165f), new Vector3(0.18f, 0.05f, 0.01f), gold);
            Part(kit, selfTorso, "ShoulderL", new Vector3(-0.27f, 0.5f, 0f), new Vector3(0.16f, 0.12f, 0.24f), iron);
            Part(kit, selfTorso, "ShoulderR", new Vector3(0.27f, 0.5f, 0f), new Vector3(0.16f, 0.12f, 0.24f), iron);
            var armL = Pivot(selfTorso, "ArmL", new Vector3(-0.27f, 0.46f, 0f));
            Part(kit, armL, "Arm", new Vector3(0f, -0.28f, 0f), new Vector3(0.1f, 0.56f, 0.1f), iron);
            Part(kit, armL, "Blade", new Vector3(0f, -0.85f, 0.04f), new Vector3(0.04f, 0.7f, 0.09f), gold);
            selfArm = Pivot(selfTorso, "ArmR", new Vector3(0.27f, 0.46f, 0f));
            Part(kit, selfArm, "Arm", new Vector3(0f, -0.28f, 0f), new Vector3(0.1f, 0.56f, 0.1f), iron);
            Part(kit, selfArm, "Hand", new Vector3(0f, -0.6f, 0f), new Vector3(0.09f, 0.12f, 0.06f), iron);
            selfHead = Pivot(selfTorso, "Head", new Vector3(0f, 0.6f, 0f));
            Part(kit, selfHead, "Helm", new Vector3(0f, 0.14f, 0.02f), new Vector3(0.24f, 0.28f, 0.26f), iron);
            Part(kit, selfHead, "Crest", new Vector3(0f, 0.3f, 0f), new Vector3(0.04f, 0.06f, 0.26f), cloth);
            Part(kit, selfHead, "Visor", new Vector3(0f, 0.15f, 0.156f), new Vector3(0.2f, 0.045f, 0.012f), dark);   // na frente do elmo (que vai até z 0,15)
            Part(kit, selfHead, "EyeL", new Vector3(-0.055f, 0.15f, 0.165f), new Vector3(0.055f, 0.035f, 0.012f), eyeMat);
            Part(kit, selfHead, "EyeR", new Vector3(0.055f, 0.15f, 0.165f), new Vector3(0.055f, 0.035f, 0.012f), eyeMat);
            eyeLight = LevelKit.Point(selfHead, new Vector3(0f, 0.15f, 0.3f), new Color(1f, 0.15f, 0.08f), 2.5f, 0f);
            SetLayer(self, ReflectionLayer);
            self.gameObject.SetActive(false);
        }

        /// <summary>A mão: pálida, molhada, com veias; dedos em três falanges que se fecham. O braço sai da água.</summary>
        void BuildHand(LevelKit kit)
        {
            var skin = kit.Lit(ProcTex.Marble(false), new Color(0.86f, 0.96f, 0.93f), 0.8f);
            hand = new GameObject("MirrorHand").transform;
            hand.SetParent(transform, false);
            var palmRoot = Pivot(hand, "Scale", Vector3.zero);
            palmRoot.localScale = Vector3.one * 1.6f;
            Part(kit, palmRoot, "Palm", new Vector3(0f, 0f, 0.055f), new Vector3(0.1f, 0.032f, 0.11f), skin);
            Part(kit, palmRoot, "Wrist", new Vector3(0f, 0f, -0.01f), new Vector3(0.075f, 0.04f, 0.04f), skin);
            float[][] lengths =
            {
                new[] { 0.048f, 0.032f, 0.024f },
                new[] { 0.054f, 0.036f, 0.026f },
                new[] { 0.05f, 0.034f, 0.025f },
                new[] { 0.04f, 0.027f, 0.02f },
            };
            float[] maxCurl = { 60f, 80f, 60f };
            for (int f = 0; f < 4; f++)
            {
                var joint = Pivot(palmRoot, "Finger" + f, new Vector3(-0.0375f + f * 0.025f, 0f, 0.108f));
                joint.localRotation = Quaternion.Euler(0f, (f - 1.5f) * 7f, 0f);   // dedos abertos em leque
                for (int s = 0; s < 3; s++)
                {
                    float len = lengths[f][s];
                    Part(kit, joint, "Bone", new Vector3(0f, 0f, len * 0.5f), new Vector3(0.021f - s * 0.002f, 0.02f - s * 0.002f, len), skin);
                    fingerJoints.Add((joint, maxCurl[s]));
                    if (s < 2) joint = Pivot(joint, "Joint", new Vector3(0f, 0f, len));
                }
            }
            var thumb = Pivot(palmRoot, "Thumb", new Vector3(0.052f, -0.008f, 0.03f));
            thumb.localRotation = Quaternion.Euler(0f, 52f, -30f);
            Part(kit, thumb, "Bone", new Vector3(0f, 0f, 0.02f), new Vector3(0.024f, 0.022f, 0.04f), skin);
            fingerJoints.Add((thumb, 30f));
            var tip = Pivot(thumb, "Joint", new Vector3(0f, 0f, 0.04f));
            Part(kit, tip, "Bone", new Vector3(0f, 0f, 0.016f), new Vector3(0.02f, 0.019f, 0.032f), skin);
            fingerJoints.Add((tip, 50f));

            // braço: um cilindro esticado da água até o pulso (atualizado todo frame)
            forearm = kit.Cylinder(transform, "Forearm", Vector3.zero, 0.075f, 0.06f, 1f, skin, 2f, 10, 0, 0f, default, false).transform;
            handDrips = kit.Particles(hand, "Drips", Vector3.zero, new Vector3(0.15f, 0.05f, 0.15f), 80, 0f, new Vector2(0.5f, 0.9f), new Vector2(0.015f, 0.03f),
                                      new Color(0.8f, 1.1f, 1.2f, 0.9f), new Color(0.6f, 0.9f, 1f, 0.6f), new Vector3(0f, -2.5f, 0f), 0.2f, null, true, false);
            hand.gameObject.SetActive(false);
            forearm.gameObject.SetActive(false);
        }

        static Transform Pivot(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static void Part(LevelKit kit, Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var go = kit.Box(parent, name, pos, size, m, 1f, default, false, false);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        void SetFlash(Color c, float a)
        {
            flash.color = new Color(c.r, c.g, c.b, a);
            flash.enabled = a > 0.001f;
        }

        void SplashAt(Vector3 pos)
        {
            LevelKit.Burst(splash, pos, 70, new Color(0.7f, 1.2f, 1.3f, 0.9f), 3f, 8f, 0.07f, 0.9f, 0.7f, 1.2f);
            LevelKit.Burst(splash, pos, 10, new Color(0.5f, 0.8f, 0.9f, 0.18f), 0.5f, 1.5f, 0.6f, 1f, 1f, 0.3f);
        }

        static void Emit(ParticleSystem ps, Transform follow, Vector3 localOffset, float rate)
        {
            if (ps == null) return;
            ps.transform.SetParent(follow, false);
            ps.transform.localPosition = localOffset;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (!ps.isPlaying) ps.Play();
        }

        // =====================================================================
        // Sequência
        // =====================================================================

        /// <summary>
        /// Roda a transição. onSwap acontece com a tela toda branca, logo depois do teleporte (troque a atmosfera ali).
        /// onDone: o jogador já tem o controle de volta.
        /// </summary>
        public void Play(WrathPlayer p, Transform destination, Vector3 emergeImpulse, Action onSwap, Action onDone)
        {
            if (Running || p == null || destination == null) return;
            StartCoroutine(Run(p, destination, emergeImpulse, onSwap, onDone));
        }

        static float Ease(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));

        IEnumerator Run(WrathPlayer p, Transform destination, Vector3 emergeImpulse, Action onSwap, Action onDone)
        {
            Running = true;
            player = p;
            cam = p.Camera.Cam;
            WrathInput.GameplayEnabled = false;
            var lowPass = cam.GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.enabled = true;
            lowPass.cutoffFrequency = 22000f;

            // ---- 1. olhar: vira de lado no poço (a água fica bem embaixo) e olha para baixo ----
            float yaw0 = p.transform.eulerAngles.y, pitch0 = p.Camera.Pitch;
            Vector3 radial = p.transform.position - wellCenter; radial.y = 0f;
            Vector3 tangent = radial.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, radial.normalized) : p.transform.forward;
            if (Vector3.Dot(tangent, p.transform.forward) < 0f) tangent = -tangent;
            float yaw1 = Quaternion.LookRotation(tangent).eulerAngles.y;
            BeginMirror();
            reach = eyes = rise = grab = bulge = camDown = roll = 0f;
            active = true;
            var heart = Sfx.Play2D("player/heartbeat_loop", 0.8f, loop: true, pitchJitter: 0f, maxInstances: 1, priority: 5);
            for (float t = 0f; t < lookTime; t += Time.deltaTime)
            {
                float e = Ease(t / lookTime);
                p.Camera.SetLook(Mathf.LerpAngle(yaw0, yaw1, e), Mathf.Lerp(pitch0, lookPitch, e));
                camDown = kneelDepth * e;   // ajoelha na beira do poço
                lowPass.cutoffFrequency = Mathf.Lerp(22000f, 7000f, e);
                yield return null;
            }
            p.Camera.SetLook(yaw1, lookPitch);
            emergePoint = new Vector3(cam.transform.position.x, waterY, cam.transform.position.z) + Flat(cam.transform.up) * 0.12f;

            // ---- 2. encarar: os olhos do reflexo acendem e ele estende o braço ----
            Sfx.Play2D("boss/angel_voice", 0.7f, 0.55f, delay: 0.15f, pitchJitter: 0f, priority: 20);
            for (float t = 0f; t < stareTime; t += Time.deltaTime)
            {
                float k = t / stareTime;
                eyes = Ease(k * 2f);
                reach = Ease((k - 0.25f) / 0.75f);
                bulge = 0.35f * Ease((k - 0.6f) / 0.4f);
                yield return null;
            }
            p.Camera.AddTrauma(0.15f);

            // ---- 3. a mão rompe a água ----
            handOn = true;
            hand.gameObject.SetActive(true);
            forearm.gameObject.SetActive(true);
            Emit(handDrips, hand, Vector3.zero, 60f);
            SplashAt(emergePoint);
            Sfx.Play2D("gore/blood_spray", 0.8f, 1.45f, pitchJitter: 0f, priority: 10);
            Sfx.Play2D("player/land", 1f, 0.6f, pitchJitter: 0f, priority: 10);
            for (float t = 0f; t < handRiseTime; t += Time.deltaTime)
            {
                rise = t / handRiseTime;
                bulge = Mathf.Lerp(1f, 0.6f, rise);
                yield return null;
            }
            rise = 1f;

            // ---- 4. agarrar ----
            p.Camera.AddTrauma(0.55f);
            Sfx.Play2D("player/parry_punch", 0.9f, 0.75f, pitchJitter: 0f, priority: 10);
            for (float t = 0f; t < grabTime; t += Time.deltaTime)
            {
                grab = Ease(t / grabTime);
                bulge = Mathf.Lerp(0.6f, 0.3f, grab);
                SetFlash(Color.black, 0.3f * grab);
                yield return null;
            }
            grab = 1f;

            // ---- 5. puxão para dentro da água ----
            Sfx.Stop(heart, 0.2f);
            Sfx.Play2D("boss/angel_teleport", 0.9f, 0.7f, pitchJitter: 0f, priority: 10);
            bool splashed = false;
            for (float t = 0f; t < pullTime; t += Time.deltaTime)
            {
                float k = t / pullTime, e = k * k;
                camDown = Mathf.Lerp(kneelDepth, 1.45f, e);   // passa da água (0,5 m) sem atravessar o chão
                roll = 180f * Ease(k);
                if (!splashed && cam.transform.position.y < waterY + 0.1f)
                {
                    splashed = true;
                    SplashAt(emergePoint);
                    Emit(bubbles, cam.transform, new Vector3(0f, -0.8f, 0.6f), 160f);
                }
                float under = Mathf.Clamp01((k - 0.25f) / 0.3f), white = Mathf.Clamp01((k - 0.55f) / 0.45f);
                var col = Color.Lerp(underwaterColor, flashColor, white);
                SetFlash(col, Mathf.Lerp(Mathf.Max(0.3f * (1f - under), underwaterColor.a * under), 1f, white));
                lowPass.cutoffFrequency = Mathf.Lerp(7000f, muffledCutoff, Mathf.Sqrt(k));
                yield return null;
            }
            SetFlash(flashColor, 1f);
            lowPass.cutoffFrequency = muffledCutoff;
            Emit(bubbles, transform, Vector3.zero, 0f);
            EndMirror();

            // ---- 6. troca, escondida pelo clarão, e emergir de baixo para cima ----
            camDown = 0f;
            roll = 180f;
            p.Motor.Teleport(destination.position, destination.rotation);
            p.Camera.SetLook(destination.eulerAngles.y, -12f);   // olhando um pouco para cima ao sair da água
            onSwap?.Invoke();
            for (float t = 0f; t < holdTime; t += Time.deltaTime) yield return null;

            p.Motor.AddImpulse(emergeImpulse);
            SplashAt(destination.position + Vector3.up * 0.6f);
            Sfx.Play2D("player/jump", 1f, 0.8f, pitchJitter: 0f, priority: 20);
            Emit(drops, cam.transform, new Vector3(0f, 0.35f, 0.45f), 90f);
            for (float t = 0f; t < emergeTime; t += Time.deltaTime)
            {
                float k = t / emergeTime, e = Ease(k);
                camDown = 1.1f * (1f - Mathf.Clamp01(k * 3f));   // a câmera vem de baixo d'água
                roll = 180f + 180f * e;
                SetFlash(flashColor, 1f - e);
                lowPass.cutoffFrequency = Mathf.Lerp(muffledCutoff, 22000f, e * e);
                yield return null;
            }
            active = false;
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            SetFlash(flashColor, 0f);
            Emit(drops, transform, Vector3.zero, 0f);
            lowPass.enabled = false;
            WrathInput.GameplayEnabled = true;
            Running = false;
            onDone?.Invoke();
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        // =====================================================================
        // Espelho
        // =====================================================================

        void BeginMirror()
        {
            if (water == null || mirrorMat == null || mirrorCam == null) return;
            int w = Mathf.Max(64, mirrorResolution);
            int h = Mathf.Max(36, Mathf.RoundToInt(w / Mathf.Max(0.5f, cam.aspect)));
            mirrorRT = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "MirrorRT", filterMode = FilterMode.Point };
            mirrorCam.targetTexture = mirrorRT;
            mirrorCam.backgroundColor = cam.backgroundColor;
            mirrorCam.cullingMask = ~((1 << 2) | (1 << ViewmodelLayer));   // sem o jogador nem as armas na mão
            mirrorCam.depth = cam.depth - 1f;
            mirrorMat.SetTexture("_ReflectionTex", mirrorRT);
            waterOriginal = water.sharedMaterial;
            water.sharedMaterial = mirrorMat;

            // o jogador não vê o próprio corpo nem a arma na mão (ela fica com o reflexo); o espelho não vê a arma
            mainMask = cam.cullingMask;
            cam.cullingMask &= ~((1 << ReflectionLayer) | (1 << ViewmodelLayer));
            viewmodelLayers.Clear();
            foreach (var t in p_ViewmodelTransforms())
            {
                viewmodelLayers.Add((t.gameObject, t.gameObject.layer));
                t.gameObject.layer = ViewmodelLayer;
            }
            self.gameObject.SetActive(true);
            mirrorCam.enabled = true;
            RenderPipelineManager.beginContextRendering += PlaceMirrorCamera;
        }

        IEnumerable<Transform> p_ViewmodelTransforms()
        {
            var root = player != null ? player.Camera.ViewmodelRoot : null;
            if (root == null) yield break;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) yield return t;
        }

        void EndMirror()
        {
            RenderPipelineManager.beginContextRendering -= PlaceMirrorCamera;
            if (mirrorCam != null)
            {
                mirrorCam.enabled = false;
                mirrorCam.targetTexture = null;
            }
            if (mirrorRT != null)
            {
                mirrorRT.Release();
                Destroy(mirrorRT);
                mirrorRT = null;
            }
            if (water != null && waterOriginal != null) water.sharedMaterial = waterOriginal;
            if (cam != null) cam.cullingMask = mainMask;
            foreach (var (go, layer) in viewmodelLayers) if (go != null) go.layer = layer;
            viewmodelLayers.Clear();
            handOn = false;
            if (self != null) self.gameObject.SetActive(false);
            if (hand != null) hand.gameObject.SetActive(false);
            if (forearm != null) forearm.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (mirrorCam != null && mirrorCam.enabled) EndMirror();
        }

        /// <summary>
        /// Antes de desenhar o frame: a câmera do espelho vai para o ponto espelhado da câmera do jogador (abaixo da água),
        /// olhando na direção espelhada, com o plano de corte na superfície.
        /// </summary>
        void PlaceMirrorCamera(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (cam == null || mirrorCam == null) return;
            var ct = cam.transform;
            Vector3 p = ct.position, f = ct.forward, u = ct.up;
            mirrorCam.transform.SetPositionAndRotation(new Vector3(p.x, 2f * waterY - p.y, p.z),
                Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z), new Vector3(u.x, -u.y, u.z)));
            mirrorCam.fieldOfView = cam.fieldOfView;
            mirrorCam.aspect = cam.aspect;
            mirrorCam.nearClipPlane = 0.03f;
            mirrorCam.farClipPlane = 90f;
            mirrorCam.ResetProjectionMatrix();
            // plano de corte oblíquo na superfície: nada abaixo da água entra no reflexo
            Matrix4x4 view = mirrorCam.worldToCameraMatrix;
            Vector3 cpos = view.MultiplyPoint(new Vector3(0f, waterY + 0.02f, 0f));
            Vector3 cnormal = view.MultiplyVector(Vector3.up).normalized;
            mirrorCam.projectionMatrix = mirrorCam.CalculateObliqueMatrix(new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal)));
            if (mirrorMat != null)
            {
                mirrorMat.SetFloat("_Bulge", bulge);
                mirrorMat.SetVector("_BulgeCenter", emergePoint);
            }
        }

        // =====================================================================
        // Câmera, reflexo e mão (depois do PlayerCamera)
        // =====================================================================

        void LateUpdate()
        {
            if (!active || cam == null) return;
            var ct = cam.transform;
            var parent = ct.parent;
            ct.localPosition = parent != null ? parent.InverseTransformVector(Vector3.down * camDown) : Vector3.down * camDown;
            ct.localRotation = Quaternion.Euler(0f, 0f, roll);

            if (self.gameObject.activeSelf && player != null)
            {
                // debruçado sobre a água: o corpo fica um pouco atrás, a cabeça onde está a câmera
                Vector3 fwd = Flat(player.transform.forward);
                self.SetPositionAndRotation(player.transform.position - fwd * 0.32f + Vector3.down * camDown, Quaternion.LookRotation(fwd));
                selfTorso.localRotation = Quaternion.Euler(28f, 0f, 0f);
                selfHead.localRotation = Quaternion.Euler(52f, 0f, 0f);
                selfArm.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -80f, reach), 0f, Mathf.Lerp(0f, 12f, reach));
                eyeMat.SetColor("_BaseColor", Color.Lerp(Color.black, new Color(4f, 0.25f, 0.15f), eyes));
                eyeMat.SetColor("_Color", Color.Lerp(Color.black, new Color(4f, 0.25f, 0.15f), eyes));
                if (eyeLight != null) eyeLight.intensity = 3f * eyes;
            }

            if (handOn)
            {
                // a mão sobe da água até ficar diante dos olhos, palma para a câmera, e fecha sobre ela
                Vector3 camPos = ct.position, fwd = ct.forward, up = ct.up;
                Vector3 start = emergePoint - Vector3.up * 0.5f;
                Vector3 near = camPos + fwd * 0.5f - up * 0.06f;
                Vector3 close = camPos + fwd * 0.2f - up * 0.04f;
                float r = 1f - (1f - rise) * (1f - rise);
                Vector3 pos = grab > 0f ? Vector3.Lerp(near, close, grab) : Vector3.Lerp(start, near, r);
                Quaternion faceCam = Quaternion.LookRotation(up, fwd);   // dedos para cima da tela, palma para a câmera
                Quaternion fromWater = Quaternion.LookRotation(Vector3.up, -fwd);
                hand.SetPositionAndRotation(pos, Quaternion.Slerp(fromWater, faceCam, r));
                foreach (var (joint, maxAngle) in fingerJoints)
                {
                    var e = joint.localEulerAngles;
                    joint.localRotation = Quaternion.Euler(maxAngle * grab, e.y, e.z);
                }
                // braço: da água até o pulso
                Vector3 baseP = emergePoint - Vector3.up * 0.4f;
                Vector3 wrist = hand.TransformPoint(new Vector3(0f, 0f, -0.02f));
                Vector3 along = wrist - baseP;
                forearm.gameObject.SetActive(grab < 0.5f);
                forearm.position = baseP;
                forearm.rotation = Quaternion.FromToRotation(Vector3.up, along.normalized);
                forearm.localScale = new Vector3(1f, Mathf.Max(0.05f, along.magnitude), 1f);
            }
        }
    }
}
