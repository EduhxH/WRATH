using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Levels
{
    public enum Area { Lobby, Sanctuary, Abyss }

    /// <summary>
    /// Mundo dos Atos 1 e 2, montado em código quando a cena abre (LobbyBuilder e SanctuaryBuilder, com o LevelKit).
    /// Aqui ficam a atmosfera de cada área (névoa, luz ambiente, sol), os gatilhos (água do poço, Trigger_To_Level3)
    /// e os efeitos que ligam na hora certa (poço acendendo, abismo vermelho, rastros da queda).
    /// </summary>
    public class Level12World : MonoBehaviour
    {
        static readonly Vector3 LobbyOrigin = new Vector3(1000f, 0f, 0f);
        static readonly Vector3 SanctuaryOrigin = new Vector3(2000f, 0f, 0f);

        /// <summary>O jogador, já armado, entrou na água do poço do lobby.</summary>
        public event Action WellEntered;
        /// <summary>O jogador caiu no Trigger_To_Level3, embaixo da arena.</summary>
        public event Action Level3TriggerReached;

        public Area Current { get; private set; } = Area.Lobby;
        public Transform LobbySpawn { get; private set; }
        /// <summary>Onde o jogador aparece ao recomeçar direto na arena.</summary>
        public Transform ArenaSpawn { get; private set; }
        /// <summary>Fundo da piscina do santuário: a transição põe o jogador aqui e o joga para cima.</summary>
        public Transform EmergePoint { get; private set; }
        public Transform ArenaCenter { get; private set; }
        public float ArenaRadius => 18f;
        /// <summary>Pontos ao lado das colunas para onde o Anjo se teleporta.</summary>
        public Transform[] CoverAnchors { get; private set; }
        public Vector3 MenuCameraPosition { get; private set; }
        public Vector3 MenuCameraTarget { get; private set; }
        public WeaponAltar Altar { get; private set; }
        /// <summary>Luz-guia do Ato 1: leva o jogador até o altar e depois até o poço.</summary>
        public GuideWisp Guide { get; private set; }
        public FloorCollapse Floor { get; private set; }
        public MirrorWaterTransition Mirror { get; private set; }

        struct Atmosphere
        {
            public Color fog, ambientSky, ambientEquator, ambientGround, sun;
            public float fogStart, fogEnd, sunIntensity;
            public Vector3 sunEuler;
        }

        Atmosphere lobbyAtmo, sanctuaryAtmo, abyssAtmo, current;
        Coroutine blend;
        LevelKit kit;
        Transform lobbyRoot, sanctRoot;
        Transform player;
        Light sun;
        LobbyBuilder.Result lobby;
        SanctuaryBuilder.Result sanctuary;
        bool wellAwake, wellUsed, level3Fired, probeRendered;
        Vector3[] toWell;
        ParticleSystem fallStreaks;

        public static Level12World Build(Transform player)
        {
            var w = new GameObject("[Level12World]").AddComponent<Level12World>();
            w.player = player;
            w.kit = new LevelKit();
            w.FindSun();
            w.DefineAtmospheres();

            var lobbyRoot = w.lobbyRoot = w.Root("Act1_Lobby", LobbyOrigin);
            w.lobby = LobbyBuilder.Build(w.kit, lobbyRoot, Quaternion.Euler(w.lobbyAtmo.sunEuler) * Vector3.forward);
            w.LobbySpawn = w.lobby.spawn;
            w.Altar = w.lobby.altar;
            w.Altar.Taken += w.AwakenWell;
            w.MenuCameraPosition = w.lobby.menuCamPos;
            w.MenuCameraTarget = w.lobby.menuCamTarget;

            var sanctRoot = w.sanctRoot = w.Root("Act2_Sanctuary", SanctuaryOrigin);
            w.Floor = sanctRoot.gameObject.AddComponent<FloorCollapse>();
            w.Floor.SetCenter(SanctuaryOrigin);
            w.sanctuary = SanctuaryBuilder.Build(w.kit, sanctRoot, w.Floor);
            w.Floor.dust = w.kit.BurstSystem(sanctRoot, "CollapseDust", 1500, -0.05f, ProcTex.Puff(), false);
            w.Floor.chips = w.kit.BurstSystem(sanctRoot, "CollapseChips", 1500, 1.4f, null, false);
            w.ArenaCenter = w.sanctuary.arenaCenter;
            w.EmergePoint = w.sanctuary.emergePoint;
            w.ArenaSpawn = w.sanctuary.arenaSpawn;
            w.CoverAnchors = w.sanctuary.coverAnchors;

            w.Mirror = w.gameObject.AddComponent<MirrorWaterTransition>();
            w.Mirror.Init(w.kit);
            w.Mirror.SetWell(w.lobby.wellWaterRenderer, w.lobby.waterY, w.lobby.wellCenter);

            // luz-guia: do canto do spawn, pelo corredor sul e pela escada, até o altar
            Vector3 L(float x, float y, float z) => lobbyRoot.TransformPoint(new Vector3(x, y, z));
            w.Guide = GuideWisp.Create(w.kit, lobbyRoot, player, L(-13f, 1.8f, -13f));
            w.Guide.SetPath(L(-13f, 1.8f, -13f), L(-4f, 1.8f, -16f), L(5.5f, 1.8f, -14.5f), L(8f, 2.6f, -14f), L(12.5f, 4f, -14f),
                            L(16f, 4.1f, -10f), L(16f, 4.1f, 4f), L(16.5f, 4.6f, 12.8f));
            w.toWell = new[] { L(15.5f, 4.3f, 9f), L(11.5f, 3.4f, 6f), L(2f, 2f, 5f), L(-1.2f, 1.6f, 2f), L(-1.3f, 1.2f, 0f) };
            w.WellEntered += () => w.Guide.Dive(L(-1.3f, 0.5f, 0f));
            sanctRoot.gameObject.SetActive(false);   // só liga quando o jogador chega lá (Enter)
            return w;
        }

        void OnDestroy() => kit?.Dispose();

        void Update()
        {
            if (player == null) return;
            Vector3 p = player.position;
            if (Current == Area.Lobby && wellAwake && !wellUsed && InWell(p))
            {
                wellUsed = true;
                WellEntered?.Invoke();
            }
            else if (Current == Area.Abyss && !level3Fired && sanctuary.level3Trigger != null && sanctuary.level3Trigger.bounds.Contains(p))
            {
                level3Fired = true;
                Level3TriggerReached?.Invoke();
            }
            if (Current == Area.Abyss && sanctuary.abyssLight != null)
                sanctuary.abyssLight.intensity = Mathf.MoveTowards(sanctuary.abyssLight.intensity, 26f, Time.deltaTime * 10f);
        }

        bool InWell(Vector3 p)
        {
            if (p.y > lobby.wellCenter.y + 0.5f) return false;   // em cima da borda não conta
            Vector3 d = p - lobby.wellCenter;
            d.y = 0f;
            float r = d.magnitude;
            return r > lobby.wellInner && r < lobby.wellOuter;
        }

        /// <summary>Acende o poço (luz, água brilhando e faíscas subindo): chamado quando o jogador pega as armas.</summary>
        public void AwakenWell()
        {
            wellAwake = true;
            if (Guide != null && toWell != null) Guide.SetPath(toWell);   // a luz agora leva ao poço
            if (lobby.wellLight != null) lobby.wellLight.intensity = 9f;
            if (lobby.wellWater != null) lobby.wellWater.SetColor("_BaseColor", new Color(0.55f, 1.5f, 1.7f, 0.8f));
            if (lobby.wellSparkles != null) lobby.wellSparkles.Play();
        }

        // =====================================================================
        // Atmosfera de cada área
        // =====================================================================

        /// <summary>
        /// Troca névoa, luz ambiente, sol e fundo das câmeras (fora não há céu: o fundo é a cor da névoa).
        /// No abismo a troca é gradual (2,5 s): o santuário fica turquesa enquanto racha e vai afundando no vermelho.
        /// </summary>
        public void Enter(Area area, params Camera[] cams)
        {
            Current = area;
            var a = area == Area.Lobby ? lobbyAtmo : area == Area.Sanctuary ? sanctuaryAtmo : abyssAtmo;
            // só a área atual fica ligada: a outra não gasta nada (partículas, luzes, renderers, colisões)
            if (lobbyRoot != null) lobbyRoot.gameObject.SetActive(area == Area.Lobby);
            if (sanctRoot != null) sanctRoot.gameObject.SetActive(area != Area.Lobby);
            if (blend != null) StopCoroutine(blend);
            blend = null;
            if (area == Area.Abyss) blend = StartCoroutine(Blend(current, a, 2.5f, cams));
            else Apply(a, cams);

            if (area == Area.Sanctuary && !probeRendered && sanctuary.probe != null)
            {
                probeRendered = true;   // reflexo do santuário no chão vidrado, renderizado uma vez com a luz certa
                sanctuary.probe.RenderProbe();
            }
            if (area == Area.Abyss) StartAbyss();
        }

        IEnumerator Blend(Atmosphere from, Atmosphere to, float seconds, Camera[] cams)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Apply(Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)), cams);
                yield return null;
            }
            Apply(to, cams);
            blend = null;
        }

        static Atmosphere Lerp(Atmosphere a, Atmosphere b, float k) => new Atmosphere
        {
            fog = Color.Lerp(a.fog, b.fog, k),
            ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, k),
            ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, k),
            ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, k),
            sun = Color.Lerp(a.sun, b.sun, k),
            fogStart = Mathf.Lerp(a.fogStart, b.fogStart, k),
            fogEnd = Mathf.Lerp(a.fogEnd, b.fogEnd, k),
            sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, k),
            sunEuler = (Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), k)).eulerAngles,
        };

        void Apply(Atmosphere a, Camera[] cams)
        {
            current = a;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = a.ambientSky;
            RenderSettings.ambientEquatorColor = a.ambientEquator;
            RenderSettings.ambientGroundColor = a.ambientGround;
            if (sun != null)
            {
                sun.color = a.sun;
                sun.intensity = a.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(a.sunEuler);
            }
            var retro = FindAnyObjectByType<RetroRenderSettings>();
            if (retro != null) retro.SetFog(a.fog, a.fogStart, a.fogEnd);
            else
            {
                RenderSettings.fogColor = a.fog;
                RenderSettings.fogStartDistance = a.fogStart;
                RenderSettings.fogEndDistance = a.fogEnd;
            }
            foreach (var c in cams)
            {
                if (c == null) continue;
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = a.fog;
            }
        }

        void StartAbyss()
        {
            if (sanctuary.abyssFx != null) sanctuary.abyssFx.SetActive(true);
            if (sanctuary.abyssLight != null) sanctuary.abyssLight.enabled = true;
            if (sanctuary.curtain != null) sanctuary.curtain.FadeTo(new Color(1.1f, 0.95f, 0.7f), 2.5f);   // a cascata vira luz
            // rastros subindo em volta do jogador: dá a sensação de queda
            var cam = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (cam != null && fallStreaks == null)
            {
                fallStreaks = kit.Particles(cam.transform, "FallStreaks", new Vector3(0f, -4f, 6f), new Vector3(14f, 2f, 14f), 250, 100f, new Vector2(0.4f, 0.7f),
                                            new Vector2(0.03f, 0.06f), new Color(1.6f, 1.45f, 1.1f, 0.6f), new Color(0.9f, 0.85f, 0.75f, 0.4f), new Vector3(0f, 28f, 0f), 0f, null, true, false);
            }
        }

        void FindSun()
        {
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
        }

        void DefineAtmospheres()
        {
            lobbyAtmo = new Atmosphere
            {
                fog = new Color(0.1f, 0.12f, 0.11f), fogStart = 8f, fogEnd = 58f,
                ambientSky = new Color(0.32f, 0.36f, 0.33f),
                ambientEquator = new Color(0.19f, 0.21f, 0.19f),
                ambientGround = new Color(0.08f, 0.09f, 0.08f),
                sun = new Color(1f, 0.96f, 0.85f), sunIntensity = 1.9f,
                sunEuler = new Vector3(48f, 70f, 0f),   // vem do oeste: entra pelas janelas e pelos buracos do teto
            };
            sanctuaryAtmo = new Atmosphere
            {
                fog = new Color(0.02f, 0.07f, 0.08f), fogStart = 14f, fogEnd = 62f,
                ambientSky = new Color(0.26f, 0.45f, 0.48f),
                ambientEquator = new Color(0.13f, 0.24f, 0.26f),
                ambientGround = new Color(0.04f, 0.08f, 0.09f),
                sun = new Color(0.75f, 0.95f, 1f), sunIntensity = 1f,
                sunEuler = new Vector3(62f, 25f, 0f),
            };
            abyssAtmo = new Atmosphere
            {
                fog = new Color(0.012f, 0.015f, 0.03f), fogStart = 20f, fogEnd = 150f,   // noite do Ato 3 (antes: névoa vermelha)
                ambientSky = new Color(0.1f, 0.11f, 0.16f),
                ambientEquator = new Color(0.07f, 0.07f, 0.1f),
                ambientGround = new Color(0.45f, 0.38f, 0.25f),   // luz dourada vindo de baixo
                sun = new Color(0.55f, 0.6f, 0.8f), sunIntensity = 0.35f,
                sunEuler = new Vector3(62f, 25f, 0f),
            };
        }

        Transform Root(string name, Vector3 origin)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            t.position = origin;
            return t;
        }
    }
}
