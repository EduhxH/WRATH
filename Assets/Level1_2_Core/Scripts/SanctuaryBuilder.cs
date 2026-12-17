using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Levels
{
    /// <summary>
    /// ATO 2 — Santuário: a arena do Anjo, um falso santuário etéreo (estilo PS1/liminar). Montado em código.
    ///  - Chão de azulejos vidrados em peças de 2,5 m (cada peça cai no FloorCollapse), com faixa de mármore escuro
    ///    e um contorno de mármore claro em volta da piscina.
    ///  - Piscina rasa no centro (o jogador sai dela), com borda, urnas nos cantos e água animada.
    ///  - Colunata: 8 colunas caneladas com base e capitel; entre elas, arcos de verdade com arquivolta e
    ///    pedra de fecho; em cima, entablamento com friso entalhado, cornija e querubins.
    ///  - Cortina de água em volta (duas camadas animadas, bruma e respingos na base, canal com água): também é a parede.
    ///  - Embaixo, o abismo (desligado até o chão cair): camadas de névoa vermelha, brasas subindo e o Trigger_To_Level3.
    /// </summary>
    public static class SanctuaryBuilder
    {
        public struct Result
        {
            public Transform arenaCenter, emergePoint, arenaSpawn;
            public Transform[] coverAnchors;
            public BoxCollider level3Trigger;
            public Light abyssLight;
            public GameObject abyssFx;
            public UVScroll curtain;
            public ReflectionProbe probe;
        }

        const float Tile = 2.5f, PoolHalf = 5f, ColR = 13f, CurtainR = 20.8f;

        public static Result Build(LevelKit kit, Transform root, FloorCollapse floor)
        {
            // ---------------- materiais (cada um com a versão rachada para a quebra do chão) ----------------
            var cracks = ProcTex.CracksGlow();
            var crackGlow = new Color(3f, 0.7f, 0.35f);
            var tile = kit.Lit(ProcTex.GlazedTiles(false), Color.white, 0.55f);
            var tileCracked = kit.Lit(ProcTex.GlazedTiles(true), Color.white, 0.5f, cracks, crackGlow);
            var marble = kit.Lit(ProcTex.Marble(false), Color.white, 0.45f);
            var marbleCracked = kit.Lit(ProcTex.Marble(false), Color.white, 0.45f, cracks, crackGlow);
            var marbleDark = kit.Lit(ProcTex.Marble(true), Color.white, 0.5f);
            var marbleDarkCracked = kit.Lit(ProcTex.Marble(true), Color.white, 0.5f, cracks, crackGlow);
            var carve = kit.Lit(ProcTex.Carving(true), Color.white, 0.4f);
            var statue = kit.Lit(ProcTex.Marble(false), new Color(1.08f, 1.1f, 1.08f), 0.35f);
            var feather = kit.Cutout(ProcTex.Feathers(), new Color(0.95f, 1f, 0.98f));
            var poolWater = kit.Transparent(ProcTex.Water(), new Color(0.3f, 0.78f, 0.82f, 0.6f), false, true);
            var channelWater = kit.Transparent(ProcTex.Water(), new Color(0.25f, 0.62f, 0.68f, 0.65f), false, true);
            var fallInner = kit.Transparent(ProcTex.Waterfall(), new Color(0.55f, 0.9f, 0.95f, 0.6f), false, true);
            var fallOuter = kit.Transparent(ProcTex.Waterfall(), new Color(0.4f, 0.8f, 0.9f, 0.4f), true, true);
            fallInner.SetTextureScale("_BaseMap", new Vector2(2f, 10f));
            fallOuter.SetTextureScale("_BaseMap", new Vector2(3f, 8f));
            var crackOf = new Dictionary<Material, Material> { { tile, tileCracked }, { marble, marbleCracked }, { marbleDark, marbleDarkCracked } };

            // peça do chão: racha (troca para o material rachado) antes de cair
            void FloorPiece(GameObject go)
            {
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
                floor.Add(go.transform, r != null && crackOf.TryGetValue(r.sharedMaterial, out var c) ? c : null);
            }
            // peça pequena ou transparente: cai junto, mas não projeta sombra
            void SmallPiece(GameObject go)
            {
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                floor.Add(go.transform);
            }
            // estrutura (colunas, arcos, estátuas, borda): cai inteira, sem rachas
            void Piece(GameObject go) => floor.Add(go.transform);

            // ---------------- chão em peças ----------------
            float reach = CurtainR - 1.6f;
            int n = Mathf.CeilToInt(reach / Tile);
            for (int ix = -n; ix < n; ix++)
                for (int iz = -n; iz < n; iz++)
                {
                    var c = new Vector3((ix + 0.5f) * Tile, 0f, (iz + 0.5f) * Tile);
                    float r = c.magnitude;
                    if (r > reach) continue;
                    if (Mathf.Abs(c.x) < PoolHalf && Mathf.Abs(c.z) < PoolHalf) continue;   // piscina
                    Material m = r < 7.6f ? marble : (r > 9f && r < 11.2f ? marbleDark : tile);
                    FloorPiece(kit.Box(root, "Tile_" + ix + "_" + iz, c + Vector3.down * 0.5f, new Vector3(Tile - 0.03f, 1f, Tile - 0.03f), m, m == tile ? 2.5f : 3f));
                }

            // ---------------- piscina ----------------
            FloorPiece(kit.Box(root, "PoolFloor", new Vector3(0f, -1.3f, 0f), new Vector3(2f * PoolHalf, 1f, 2f * PoolHalf), marbleDark, 3f));
            var water = kit.Box(root, "PoolWater", new Vector3(0f, -0.2f, 0f), new Vector3(2f * PoolHalf, 0.02f, 2f * PoolHalf), poolWater, 3f, default, false);
            SmallPiece(water);
            AddScroll(water, poolWater, new Vector2(0.03f, 0.02f));
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                Vector3 dir = rot * Vector3.forward;
                SmallPiece(kit.Box(root, "PoolWall", dir * (PoolHalf - 0.1f) + Vector3.down * 0.4f, new Vector3(2f * PoolHalf, 0.8f, 0.2f), marble, 3f, rot));
                SmallPiece(kit.Box(root, "PoolCurb", dir * (PoolHalf + 0.2f) + Vector3.up * 0.15f, new Vector3(2f * PoolHalf + 1f, 0.3f, 0.6f), carve, 1.4f, rot));
                Vector3 corner = (rot * new Vector3(1f, 0f, 1f)) * (PoolHalf + 0.2f);
                SmallPiece(kit.Box(root, "CurbPost", corner + Vector3.up * 0.35f, new Vector3(0.8f, 0.7f, 0.8f), marble, 3f));
                SmallPiece(kit.Cylinder(root, "Urn", corner + Vector3.up * 0.7f, 0.22f, 0.38f, 0.5f, carve, 1.4f, 10));
                SmallPiece(kit.Cylinder(root, "UrnLip", corner + Vector3.up * 1.2f, 0.38f, 0.3f, 0.12f, carve, 1.4f, 10, 0, 0f, default, false));
            }
            LevelKit.Point(root, new Vector3(0f, -0.35f, 0f), new Color(0.4f, 0.9f, 1f), 10f, 5f);

            // ---------------- colunata, arcos, entablamento ----------------
            float chord = 2f * ColR * Mathf.Sin(22.5f * Mathf.Deg2Rad);
            float apo = ColR * Mathf.Cos(22.5f * Mathf.Deg2Rad);
            const float abacus = 2.1f, spring = 8.6f;
            float archR = (chord - abacus) * 0.5f, archTop = archR + 1.3f;
            var anchors = new List<Transform>();
            for (int k = 0; k < 8; k++)
            {
                float a = 22.5f + k * 45f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var rot = Quaternion.LookRotation(dir);
                var c = dir * ColR;
                Piece(kit.Box(root, "ColPlinth", c + Vector3.up * 0.2f, new Vector3(2f, 0.4f, 2f), marble, 3f, rot));
                Piece(kit.Cylinder(root, "ColTorus", c + Vector3.up * 0.4f, 0.95f, 0.9f, 0.25f, carve, 1.4f, 16));
                Piece(kit.Cylinder(root, "ColTorus2", c + Vector3.up * 0.65f, 0.86f, 0.8f, 0.2f, marble, 3f, 16));
                Piece(kit.Cylinder(root, "ColShaft", c + Vector3.up * 0.85f, 0.72f, 0.66f, 7f, marble, 3f, 24, 12, 0.14f));
                Piece(kit.Cylinder(root, "ColEchinus", c + Vector3.up * 7.85f, 0.68f, 0.95f, 0.4f, carve, 1.4f, 16));
                Piece(kit.Box(root, "ColAbacus", c + Vector3.up * 8.42f, new Vector3(abacus, 0.35f, abacus), carve, 1.4f, rot));
                Vector3 tangent = Quaternion.Euler(0f, 90f, 0f) * dir;
                foreach (float side in new[] { -0.78f, 0.78f })
                    SmallPiece(kit.Cylinder(root, "Volute", c + dir * side + Vector3.up * 8.05f - tangent * 1.0f, 0.2f, 0.2f, 2f, carve, 1.4f, 10, 0, 0f, Quaternion.FromToRotation(Vector3.up, tangent), false));
                var anchor = new GameObject("AngelAnchor_" + k).transform;
                anchor.SetParent(root, false);
                anchor.localPosition = dir * (ColR + 2.8f) + Vector3.up * 6.5f;
                anchors.Add(anchor);

                // arco entre esta coluna e a próxima
                var mid = Quaternion.Euler(0f, (k + 1) * 45f, 0f) * Vector3.forward;
                var mrot = Quaternion.LookRotation(mid);
                Vector3 mpos = mid * apo + Vector3.up * spring;
                Piece(kit.Arch(root, "Arch", mpos, mrot, chord + 0.3f, archTop, archR, 1.4f, marble, 3f));
                Piece(kit.ArchRing(root, "Archivolt", mpos, mrot, archR - 0.02f, archR + 0.45f, 1.7f, carve, 1.4f));
                SmallPiece(kit.Box(root, "Keystone", mpos + Vector3.up * (archR + 0.35f), new Vector3(0.6f, 0.9f, 1.85f), carve, 1.4f, mrot));
                Vector3 epos = mid * apo + Vector3.up * (spring + archTop);
                Piece(kit.Box(root, "Frieze", epos + Vector3.up * 0.5f, new Vector3(chord + 0.9f, 1f, 1.8f), carve, 1.4f, mrot));
                Piece(kit.Box(root, "Cornice", epos + Vector3.up * 1.17f, new Vector3(chord + 1.5f, 0.35f, 2.3f), marble, 3f, mrot));
                NoStandingSlope(root, mid, epos.y + 1.345f, apo - 1.15f, chord + 1.6f, mrot);
                Cherub(kit, root, epos + Vector3.up * 1.35f, Quaternion.LookRotation(-mid), statue, feather, SmallPiece);
            }

            // ---------------- cortina de água ----------------
            var curtainRoot = new GameObject("WaterCurtain").transform;
            curtainRoot.SetParent(root, false);
            const int panels = 24;
            float step = 360f / panels;
            kit.BeginBatch(curtainRoot);   // as 48 faixas da cascata viram 2 malhas
            for (int k = 0; k < panels; k++)
            {
                var rot = Quaternion.Euler(0f, k * step, 0f);
                Vector3 dir = rot * Vector3.forward;
                float w = 2f * CurtainR * Mathf.Tan(Mathf.PI / panels) + 0.15f;
                kit.Quad(curtainRoot, "FallInner", dir * CurtainR + Vector3.up * 19f, rot, new Vector2(w, 44f), fallInner);
                kit.Quad(curtainRoot, "FallOuter", dir * (CurtainR + 0.5f) + Vector3.up * 19f, rot, new Vector2(w + 0.2f, 44f), fallOuter);
                var wallGo = new GameObject("CurtainWall");
                wallGo.transform.SetParent(curtainRoot, false);
                wallGo.transform.localPosition = dir * (CurtainR + 0.3f) + Vector3.up * 10f;
                wallGo.transform.localRotation = rot;
                wallGo.AddComponent<BoxCollider>().size = new Vector3(w, 24f, 0.6f);
                wallGo.AddComponent<Wrath.Gore.NoDecals>();   // invisível: sem manchas de sangue "no ar"
                // canal de água na base (cai junto com o chão)
                FloorPiece(kit.Box(root, "Channel", dir * (CurtainR - 0.6f) + Vector3.down * 0.9f, new Vector3(w + 0.4f, 0.6f, 2.8f), marbleDark, 3f, rot));
                SmallPiece(kit.Box(root, "ChannelWater", dir * (CurtainR - 0.6f) + Vector3.down * 0.3f, new Vector3(w + 0.4f, 0.02f, 2.8f), channelWater, 3f, rot, false));
            }
            kit.EndBatch();
            var curtain = curtainRoot.gameObject.AddComponent<UVScroll>();
            curtain.materials = new[] { fallInner, fallOuter };
            curtain.speed = new Vector2(0f, 1.1f);
            AddScroll(curtainRoot.gameObject, channelWater, new Vector2(0.06f, 0f));

            var mist = kit.Particles(root, "CurtainMist", new Vector3(0f, 0.3f, 0f), Vector3.one, 160, 22f, new Vector2(3f, 5f), new Vector2(1.5f, 3f),
                                     new Color(0.6f, 0.9f, 0.95f, 0.16f), new Color(0.4f, 0.75f, 0.85f, 0.08f), new Vector3(0f, 0.35f, 0f), 0.4f, ProcTex.Puff(), false, true, false);
            RingShape(mist, CurtainR - 0.4f, 0.04f);
            var splash = kit.Particles(root, "CurtainSplash", new Vector3(0f, 0f, 0f), Vector3.one, 240, 70f, new Vector2(0.4f, 0.8f), new Vector2(0.04f, 0.08f),
                                       new Color(0.8f, 1.3f, 1.4f, 0.8f), new Color(0.5f, 0.9f, 1f, 0.5f), new Vector3(0f, 2.2f, 0f), 1.5f, null);
            RingShape(splash, CurtainR - 0.1f, 0.03f);
            var rain = kit.Particles(root, "FallingDrops", new Vector3(0f, 22f, 0f), Vector3.one, 900, 360f, new Vector2(1.4f, 1.6f), new Vector2(0.04f, 0.08f),
                                     new Color(0.8f, 1.4f, 1.5f, 0.6f), new Color(0.6f, 1f, 1.1f, 0.4f), new Vector3(0f, -15f, 0f), 0f, null, true);
            RingShape(rain, CurtainR - 0.2f, 0.06f);
            kit.Particles(root, "Sparkles", new Vector3(0f, 8f, 0f), new Vector3(34f, 14f, 34f), 180, 14f, new Vector2(6f, 10f), new Vector2(0.03f, 0.07f),
                          new Color(0.6f, 1.5f, 1.7f, 0.9f), new Color(0.4f, 0.9f, 1.1f, 0.5f), new Vector3(0f, 0.25f, 0f), 0.3f, null);

            var skyM = kit.Transparent(ProcTex.Cloud(), new Color(0.3f, 0.7f, 0.75f, 0.5f), true, true);
            skyM.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            AddScroll(kit.Quad(root, "SkyMist", new Vector3(0f, 30f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(48f, 48f), skyM), skyM, new Vector2(0.008f, 0.004f));
            var skyM2 = kit.Transparent(ProcTex.Cloud(), new Color(0.2f, 0.5f, 0.55f, 0.35f), true, true);
            skyM2.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
            AddScroll(kit.Quad(root, "SkyMist2", new Vector3(0f, 36f, 0f), Quaternion.Euler(90f, 40f, 0f), new Vector2(60f, 60f), skyM2), skyM2, new Vector2(-0.005f, 0.007f));

            // ---------------- luz ----------------
            LevelKit.Spot(root, new Vector3(0f, 26f, 0f), Vector3.down, new Color(0.7f, 0.95f, 1f), 42f, 70f, 22f);
            for (int k = 1; k < 8; k += 2)
            {
                var d = Quaternion.Euler(0f, 22.5f + k * 45f, 0f) * Vector3.forward;
                LevelKit.Point(root, d * (ColR - 1.6f) + Vector3.up * 1.2f, new Color(0.45f, 0.85f, 1f), 9f, 2.2f);
            }
            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.localPosition = new Vector3(0f, 4f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(44f, 22f, 44f);
            probe.resolution = 128;
            probe.intensity = 0.8f;

            // ---------------- abismo (liga quando o chão cai) ----------------
            // vazio escuro e estrelado com luz dourada pálida subindo do fundo: o mesmo céu do Ato 3 (Run for Your Life)
            var abyss = new GameObject("AbyssFx");
            abyss.transform.SetParent(root, false);
            float[] layers = { -6f, -12f, -19f, -26f };
            for (int i = 0; i < layers.Length; i++)
            {
                var fogM = kit.Transparent(ProcTex.Cloud(), new Color(0.32f, 0.36f, 0.55f, 0.16f - i * 0.03f), true, true);
                fogM.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
                var q = kit.Quad(abyss.transform, "VoidMist", new Vector3(0f, layers[i], 0f), Quaternion.Euler(90f, i * 37f, 0f), new Vector2(80f, 80f), fogM);
                AddScroll(q, fogM, new Vector2(0.02f * (i % 2 == 0 ? 1f : -1f), 0.015f));
            }
            kit.Particles(abyss.transform, "AbyssStars", new Vector3(0f, -60f, 0f), new Vector3(170f, 50f, 170f), 700, 60f, new Vector2(12f, 12f), new Vector2(0.08f, 0.22f),
                          new Color(1.6f, 1.6f, 1.9f, 1f), new Color(0.9f, 0.95f, 1.3f, 1f), Vector3.zero, 0f, null, false, true);
            kit.Particles(abyss.transform, "AbyssMotes", new Vector3(0f, -28f, 0f), new Vector3(50f, 2f, 50f), 450, 110f, new Vector2(3f, 5f), new Vector2(0.06f, 0.16f),
                          new Color(2.2f, 1.9f, 1.2f, 1f), new Color(1.4f, 1.2f, 0.8f, 1f), new Vector3(0f, 9f, 0f), 1f, null, true, false);
            var shaftM = kit.Transparent(ProcTex.Shaft(), new Color(1.5f, 1.3f, 0.9f, 0.35f), true, true);
            for (int i = 0; i < 5; i++)   // feixes de luz dourada pálida subindo do vazio
            {
                float a = i * 72f + 20f, r = 12f + (i % 3) * 7f;
                kit.Quad(abyss.transform, "GoldShaft", new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * r, -45f, Mathf.Cos(a * Mathf.Deg2Rad) * r), Quaternion.Euler(0f, a, 0f), new Vector2(3f + (i % 2) * 2f, 60f), shaftM);
            }
            abyss.SetActive(false);
            var abyssLight = LevelKit.Point(root, new Vector3(0f, -22f, 0f), new Color(1f, 0.86f, 0.62f), 70f, 14f);
            abyssLight.enabled = false;
            var trig = new GameObject("Trigger_To_Level3");
            trig.transform.SetParent(root, false);
            trig.transform.localPosition = new Vector3(0f, -30f, 0f);
            var box = trig.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(70f, 8f, 70f);

            floor.CombineStatic(kit.Track);

            var center = new GameObject("ArenaCenter").transform;
            center.SetParent(root, false);
            var emerge = new GameObject("EmergePoint").transform;
            emerge.SetParent(root, false);
            emerge.localPosition = new Vector3(0f, -0.75f, 0f);
            var spawn = new GameObject("ArenaSpawn").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(0f, 0.05f, -9f);

            return new Result
            {
                arenaCenter = center,
                emergePoint = emerge,
                arenaSpawn = spawn,
                coverAnchors = anchors.ToArray(),
                level3Trigger = box,
                abyssLight = abyssLight,
                abyssFx = abyss,
                curtain = curtain,
                probe = probe,
            };
        }

        static void AddScroll(GameObject go, Material m, Vector2 speed)
        {
            var s = go.AddComponent<UVScroll>();
            s.materials = new[] { m };
            s.speed = speed;
        }

        static void RingShape(ParticleSystem ps, float radius, float thickness)
        {
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            sh.radiusThickness = thickness;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            sh.scale = Vector3.one;
            ps.Clear();
            ps.Simulate(4f, true, true);
            ps.Play();
        }

        /// <summary>Querubim de mármore sobre a cornija: pedestal, corpo, cabeça e asas de penas, olhando para o centro.</summary>
        /// <summary>
        /// Rampa invisível de 70° sobre o topo do entablamento (borda de dentro até 6 m acima da borda de fora): o
        /// jogador subia lá com pulos na parede e andava em cima das arcadas. O PlayerMotor só fica de pé até 55°,
        /// então ele escorrega de volta para a arena. Ninguém vê a rampa: NoDecals para o sangue não ficar no ar.
        /// </summary>
        static void NoStandingSlope(Transform root, Vector3 mid, float topY, float innerR, float width, Quaternion mrot)
        {
            const float angle = 70f, length = 7f;
            var go = new GameObject("NoStandingSlope");
            go.transform.SetParent(root, false);
            // a face de cima passa pela borda de dentro do topo e sobe para fora
            Quaternion rot = mrot * Quaternion.Euler(-angle, 0f, 0f);
            Vector3 edge = mid * innerR + Vector3.up * topY;
            Vector3 along = rot * Vector3.forward;   // direção da rampa (para fora e para cima)
            Vector3 down = rot * Vector3.down;      // para dentro da rampa
            go.transform.localPosition = edge + along * (length * 0.5f) + down * 0.2f;
            go.transform.localRotation = rot;
            go.AddComponent<BoxCollider>().size = new Vector3(width, 0.4f, length);
            go.AddComponent<Wrath.Gore.NoDecals>();
        }

        static void Cherub(LevelKit kit, Transform parent, Vector3 pos, Quaternion facing, Material m, Material feather, System.Action<GameObject> piece)
        {
            var root = new GameObject("Cherub").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = facing;
            kit.Box(root, "Pedestal", new Vector3(0f, 0.2f, 0f), new Vector3(0.8f, 0.4f, 0.8f), m, 2f, default, false);
            kit.Box(root, "Body", new Vector3(0f, 0.78f, 0f), new Vector3(0.48f, 0.75f, 0.38f), m, 2f, default, false);
            kit.Cylinder(root, "Head", new Vector3(0f, 1.18f, 0.02f), 0.2f, 0.18f, 0.36f, m, 2f, 8, 0, 0f, default, false);
            kit.Box(root, "Arms", new Vector3(0f, 0.9f, 0.18f), new Vector3(0.56f, 0.16f, 0.2f), m, 2f, Quaternion.Euler(-30f, 0f, 0f), false);
            foreach (float side in new[] { -1f, 1f })
                kit.Quad(root, "Wing", new Vector3(side * 0.55f, 1f, -0.15f), Quaternion.Euler(0f, side * -35f, side * -20f), new Vector2(1.1f * side, 0.6f), feather, true);
            piece(root.gameObject);
        }
    }
}
