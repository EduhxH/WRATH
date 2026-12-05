using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.UI;

namespace Wrath.Act4
{
    /// <summary>
    /// O fim do Ato 4, depois de a espada entrar inteira na testa do Colosso (tempos em segundos reais):
    ///  A (1,8 s)  câmera lenta: o corpo treme e se debate, os olhos estouram de branco, o jogador solta a espada e flutua.
    ///  B (2,2 s)  IMPLOSÃO: o corpo se desfaz em peças que se afastam girando; o peito vira uma esfera preta (horizonte)
    ///             com o anel de luz branca (WRATH/BlackHoleDisk) e a lente gravitacional (WRATH/BlackHoleLens,
    ///             lê a _CameraOpaqueTexture: a câmera liga "Opaque Texture" só agora). O sopro empurra o jogador para longe.
    ///  C (5,5 s)  SUCÇÃO: ilhas, pontes, megaestruturas, espirais e os blocos do Colosso espiralam para dentro do buraco;
    ///             o jogador é puxado numa espiral até perto do horizonte; o FOV estica, a câmera gira, o céu escurece,
    ///             o som passa por um passa-baixa que fecha e uma distorção que abre até o silêncio.
    ///  D          clarão branco → preto em silêncio → ativa o epílogo (carregado em segundo plano desde o começo).
    /// Sem o epílogo na build: "THE END" e volta ao título.
    /// </summary>
    public class BlackHoleEndingSequence : MonoBehaviour
    {
        [Tooltip("Raio do horizonte de eventos (m) logo depois da implosão.")]
        public float horizonRadius = 3.2f;
        [Tooltip("Raio do horizonte no fim da sucção (o buraco cresce comendo o mundo).")]
        public float finalHorizonRadius = 5.5f;
        [Tooltip("Diâmetro do disco de acreção (m).")]
        public float diskDiameter = 52f;
        [Tooltip("Raio de Einstein da lente, em raios do horizonte.")]
        public float einstein = 1.6f;
        [Tooltip("FOV extra (graus) no fim da puxada.")]
        public float fovStretch = 62f;

        public bool Running { get; private set; }

        Act4Director director;
        Transform holeRoot;
        MeshRenderer horizon, disk, lens;
        Material diskMat, lensMat;
        Vector3 hole;
        readonly List<Debris> debris = new List<Debris>(1024);

        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int RadiusId = Shader.PropertyToID("_Radius");
        static readonly int EinsteinId = Shader.PropertyToID("_Einstein");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        static readonly int InnerColorId = Shader.PropertyToID("_InnerColor");
        static readonly int OuterColorId = Shader.PropertyToID("_OuterColor");

        class Debris
        {
            public Transform t;
            public Vector3 vel, spin, scale, suckFrom;
            public Quaternion suckRot;
            public float suckDelay, suckStart = -1f;
        }

        public void Begin(Act4Director d)
        {
            if (Running || d == null) return;
            director = d;
            Running = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            var player = director.Player;
            var boss = director.Boss;
            var world = director.World;
            var climb = director.Climb;
            var qte = director.Qte;
            var warp = director.Warp;
            var hud = director.Hud;
            var audio = director.Audio;
            var atmo = director.Atmosphere;
            var cam = player.Camera;
            var motor = player.Motor;

            // o epílogo carrega enquanto tudo acontece; só ativa no preto
            var load = Act4Director.LoadEpilogueAsync();
            if (load != null) load.allowSceneActivation = false;

            // ---------------- A: o último golpe, em câmera lenta ----------------
            player.Health.GodMode = true;
            WrathInput.GameplayEnabled = false;
            boss.Freeze();
            boss.enabled = false;   // daqui em diante a pose do corpo é desta sequência
            if (warp != null) warp.Stop(false);
            if (qte != null) qte.Finish();
            climb.Suspended = true;
            var whud = WrathHUD.Instance;
            if (whud != null)
            {
                whud.SetPlayerPanelVisible(false);
                whud.SetCrosshairVisible(false);
            }
            hole = boss.Body.CorePoint.position;
            TimeController.SlowMotion(0.2f, 1.8f);
            AbyssAudio.Play2D(AbyssSfx.Groan, 1f, 0.55f);
            AbyssAudio.Play2D(AbyssSfx.Roar, 0.8f, 0.6f);
            cam.AddTrauma(0.5f);
            yield return null;   // a escalada solta a mão neste quadro
            climb.ResetState();
            climb.enabled = false;
            motor.ExternalControl = true;

            Vector3 p0 = player.transform.position;
            float t = 0f;
            const float TA = 1.8f;
            while (t < TA)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float k = Mathf.Clamp01(t / TA);
                boss.Body.Shake = 0.4f + 0.6f * k;
                boss.Body.Thrash = 1f;
                boss.Body.EyeGlow = Mathf.Lerp(3f, 9f, k);
                boss.Body.Flash(k);
                boss.Body.Animate(Time.deltaTime);
                if (Random.value < 0.25f)
                    AbyssKit.InkBurst(boss.Body.Forehead.position, Random.onUnitSphere, 10, 4f, 12f, 0.6f, 0.1f, 0.4f, 1f);
                player.transform.position = p0 + Vector3.up * (0.8f * AbyssKit.EaseInOut(k));
                LookTowards(cam, player.EyePosition, hole, 2.5f, dt);
                cam.AddTrauma(dt * 0.6f);
                Physics.SyncTransforms();
                yield return null;
            }

            // ---------------- B: implosão ----------------
            AbyssAudio.Play2D(AbyssSfx.Implode, 1f, 1f);
            AngelFX.Flash(hole, 30f, AbyssKit.WhiteGlow, 0.5f, 40f);
            AngelFX.Burst(hole, Vector3.up, 160, AbyssKit.WhiteGlow, 8f, 40f, 1f, 0.1f, 0.5f, 0.6f, 1.6f, 2f);
            AbyssKit.InkBurst(hole, Vector3.up, 220, 10f, 45f, 1f, 0.3f, 1.2f, 2.2f);
            cam.AddTrauma(0.9f);
            cam.Kick(18f);
            BreakBody(boss);
            BuildHole(cam);
            if (audio != null) audio.AttachHum(holeRoot);
            boss.gameObject.SetActive(false);   // o que sobrou (ossos vazios, colisores) some no clarão
            if (atmo != null) atmo.HolePosition = hole;

            Vector3 away = p0 - hole;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
            Vector3 pb = player.transform.position;
            t = 0f;
            const float TB = 2.2f;
            while (t < TB)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float k = Mathf.Clamp01(t / TB);
                SetHole(horizonRadius * AbyssKit.EaseOutBack(k, 1.2f), diskDiameter * AbyssKit.EaseOutCubic(k), k, k, 1.1f + 0.6f * k);
                if (atmo != null) atmo.HoleAmount = 0.4f * k;
                // o sopro empurra o jogador para longe e para cima
                player.transform.position = pb + away * (18f * AbyssKit.EaseOutCubic(k)) + Vector3.up * (5f * AbyssKit.EaseOutCubic(k));
                LookTowards(cam, player.EyePosition, hole, 4f, dt);
                TickDebris(Time.deltaTime);
                if (audio != null)
                {
                    audio.SetListenerFilter(Mathf.Lerp(22000f, 7000f, k), 0.12f * k);
                    audio.RumbleLevel = k;
                    audio.WindLevel = Mathf.Lerp(0.4f, 0.9f, k);
                    audio.HumLevel = 1f;
                    audio.HumPitch = Mathf.Lerp(1f, 0.6f, k);
                }
                cam.AddTrauma(dt * 0.4f);
                Physics.SyncTransforms();
                yield return null;
            }

            // ---------------- C: sucção ----------------
            if (world != null) world.BeginSuction(hole);
            foreach (var d in debris) d.suckDelay = Random.Range(0f, 1.4f) + Vector3.Distance(d.t.position, hole) / 45f;
            Vector3 pc = player.transform.position;
            float r0 = Mathf.Max(1f, Vector3.Distance(pc, hole));
            float rEnd = finalHorizonRadius * 2.4f;
            float roll0 = cam.ExtraRoll, fov0 = cam.ExtraFov;
            float volume0 = AudioListener.volume;
            bool whiteStarted = false;
            t = 0f;
            const float TC = 5.5f;
            while (t < TC)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float k = Mathf.Clamp01(t / TC);
                float e = Mathf.Pow(k, 2.2f);
                SetHole(Mathf.Lerp(horizonRadius, finalHorizonRadius, k), diskDiameter * Mathf.Lerp(1f, 1.25f, k), 1f, 1f, 1.7f + 3.5f * k);
                if (atmo != null) atmo.HoleAmount = Mathf.Lerp(0.4f, 1f, k);

                // o jogador espirala para dentro (sem atravessar o horizonte antes do clarão)
                Vector3 rel = pc - hole;
                Quaternion q = Quaternion.AngleAxis(e * 220f, Vector3.up);
                float radius = Mathf.Lerp(r0, rEnd, e);
                Vector3 dir = rel.sqrMagnitude > 0.0001f ? rel.normalized : Vector3.back;
                Vector3 pos = hole + q * (dir * radius);
                pos.y = Mathf.Lerp(pc.y, hole.y + 1.2f, e);
                player.transform.position = pos;
                LookTowards(cam, player.EyePosition, hole, Mathf.Lerp(4f, 14f, k), dt);
                cam.ExtraFov = Mathf.Lerp(fov0, fovStretch, Mathf.Pow(k, 1.5f));
                cam.ExtraRoll = roll0 + Mathf.Sin(t * 1.7f) * 12f * k + 140f * k * k * k;
                cam.AddTrauma(dt * (0.3f + 0.9f * k));
                TickDebris(Time.deltaTime);

                if (audio != null)
                {
                    audio.SetListenerFilter(Mathf.Lerp(7000f, 220f, Mathf.Pow(k, 0.7f)), Mathf.Lerp(0.12f, 0.9f, k));
                    audio.WindLevel = 1f;
                    audio.WindPitch = Mathf.Lerp(1f, 1.6f, k);
                    audio.HumPitch = Mathf.Lerp(0.6f, 0.35f, k);
                }
                // o som some nos últimos 30% (distorce até o silêncio)
                AudioListener.volume = volume0 * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, k)));
                if (!whiteStarted && k > 0.86f)
                {
                    whiteStarted = true;
                    hud.FadeTo(0.85f, TC * 0.14f, Act4Director.White);
                }
                Physics.SyncTransforms();
                yield return null;
            }

            // ---------------- D: clarão, preto, silêncio ----------------
            AudioListener.volume = 0f;
            hud.FadeTo(1f, 0.08f, Act4Director.White);
            yield return new WaitForSecondsRealtime(0.7f);
            hud.FadeTo(1f, 1.3f, Color.black);
            yield return new WaitForSecondsRealtime(1.9f);
            if (audio != null) audio.ClearListenerFilter();
            cam.ExtraFov = 0f;
            cam.ExtraRoll = 0f;

            director.FlushPlayTime();
            Time.timeScale = 1f;
            TimeController.Paused = false;
            WrathInput.GameplayEnabled = true;
            if (load != null)
            {
                while (load.progress < 0.89f) yield return null;
                load.allowSceneActivation = true;   // o EpilogueDirector reaplica o volume (GameSettings.Apply)
                yield break;
            }

            // sem epílogo na build: fim simples
            AudioListener.volume = volume0;
            GameEvents.RaiseBigMessage("", "THE END");
            yield return new WaitForSecondsRealtime(5f);
            director.ReturnToMenu();
        }

        // =====================================================================
        // Corpo em pedaços
        // =====================================================================

        void BreakBody(ColossusBossController boss)
        {
            var blocks = boss.Body.DetachParts(transform);
            foreach (var b in blocks)
            {
                if (b == null) continue;
                Vector3 from = b.position - hole;
                Vector3 dir = from.sqrMagnitude > 0.01f ? from.normalized : Random.onUnitSphere;
                debris.Add(new Debris
                {
                    t = b,
                    vel = dir * Random.Range(3f, 11f) + Random.insideUnitSphere * 2.5f,
                    spin = Random.onUnitSphere * Random.Range(40f, 200f),
                    scale = b.localScale,
                    suckDelay = float.MaxValue,
                });
            }
        }

        void TickDebris(float dt)
        {
            float now = Time.time;
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                if (d.t == null) { debris.RemoveAt(i); continue; }
                if (d.suckStart < 0f)
                {
                    // flutuando para fora, freando
                    d.t.position += d.vel * dt;
                    d.vel *= Mathf.Exp(-0.9f * dt);
                    d.t.rotation = Quaternion.Euler(d.spin * dt) * d.t.rotation;
                    if (d.suckDelay < float.MaxValue)
                    {
                        d.suckDelay -= dt;
                        if (d.suckDelay <= 0f)
                        {
                            d.suckStart = now;
                            d.suckFrom = d.t.position;
                            d.suckRot = d.t.rotation;
                        }
                    }
                    continue;
                }
                float k = Mathf.Clamp01((now - d.suckStart) / 2.8f);
                if (k >= 1f)
                {
                    d.t.gameObject.SetActive(false);
                    debris.RemoveAt(i);
                    continue;
                }
                Vector3 rel = d.suckFrom - hole;
                float e = k * k;
                d.t.position = hole + Quaternion.AngleAxis(e * 1.3f * 360f, Vector3.up) * rel * Mathf.Pow(1f - k, 1.6f);
                d.t.rotation = Quaternion.Euler(d.spin * (k * k * 1.5f)) * d.suckRot;
                d.t.localScale = d.scale * Mathf.Max(0.001f, 1f - k * k * k);
            }
        }

        // =====================================================================
        // O buraco: horizonte, disco e lente
        // =====================================================================

        void BuildHole(PlayerCamera cam)
        {
            holeRoot = new GameObject("BlackHole").transform;
            holeRoot.SetParent(transform, false);
            holeRoot.position = hole;
            // disco levemente inclinado para a câmera: a lente dobra o lado de trás num arco por cima do buraco
            Vector3 toCam = cam.Cam != null ? (cam.Cam.transform.position - hole).normalized : Vector3.back;
            holeRoot.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, toCam, 0.14f));

            horizon = AbyssKit.GlowObject(holeRoot, "EventHorizon", AngelFX.Sphere, Vector3.zero, Vector3.one * 0.01f, Color.black, AbyssKit.HoleCore);

            diskMat = new Material(AbyssKit.Mat(AbyssKit.HoleDisk));
            // tinta e papel: anel de luz branca (sem o dourado do disco)
            diskMat.SetColor(InnerColorId, new Color(6f, 6f, 6f, 1f));
            diskMat.SetColor(OuterColorId, new Color(2.2f, 2.2f, 2.2f, 1f));
            disk = MakeRenderer("AccretionDisk", AbyssKit.QuadXZ, diskMat);
            disk.transform.localScale = Vector3.one * 0.01f;

            lensMat = new Material(AbyssKit.Mat(AbyssKit.HoleLens));
            lensMat.SetFloat(EinsteinId, einstein);
            lens = MakeRenderer("GravitationalLens", AbyssKit.QuadXY, lensMat);

            // a lente lê a imagem opaca da cena
            if (cam.Cam != null)
            {
                var data = cam.Cam.GetUniversalAdditionalCameraData();
                if (data != null) data.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.On;
            }
        }

        MeshRenderer MakeRenderer(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(holeRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }

        void SetHole(float radius, float diskSize, float diskFade, float lensStrength, float spin)
        {
            if (horizon != null) horizon.transform.localScale = Vector3.one * Mathf.Max(0.01f, radius);
            if (disk != null)
            {
                disk.transform.localScale = new Vector3(Mathf.Max(0.01f, diskSize), 1f, Mathf.Max(0.01f, diskSize));
                diskMat.SetFloat(FadeId, Mathf.Clamp01(diskFade));
                diskMat.SetFloat(SpinId, spin);
            }
            if (lens != null)
            {
                lensMat.SetFloat(RadiusId, Mathf.Max(0.01f, radius));
                lensMat.SetFloat(StrengthId, Mathf.Clamp01(lensStrength));
                // o quad da lente é montado no shader; o transform só acerta os limites para o culling
                var c = Camera.main;
                if (c != null) lens.transform.rotation = Quaternion.LookRotation(hole - c.transform.position);
                lens.transform.localScale = Vector3.one * Mathf.Max(0.01f, radius * 7f * 2f);
            }
        }

        static void LookTowards(PlayerCamera cam, Vector3 eye, Vector3 target, float sharpness, float dt)
        {
            Vector3 d = target - eye;
            if (d.sqrMagnitude < 1e-4f) return;
            d.Normalize();
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
            float k = 1f - Mathf.Exp(-sharpness * dt);
            cam.SetLook(Mathf.LerpAngle(cam.Yaw, yaw, k), Mathf.Lerp(cam.Pitch, pitch, k));
        }

        void OnDestroy()
        {
            if (diskMat != null) Destroy(diskMat);
            if (lensMat != null) Destroy(lensMat);
        }
    }
}
