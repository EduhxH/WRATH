using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;

namespace Wrath.Levels
{
    /// <summary>
    /// ATO 1 — Lobby: ruínas da entrada do Inferno (selva escura de Dante). Montado em código, com o LevelKit.
    ///  - Salão de pedra aparelhada com rodapé musgoso, cornija entalhada e pilastras; teto de lajes sobre vigas de pedra,
    ///    desabado no meio e sobre o altar: a luz do sol entra pelos buracos (feixes de luz + manchas de luz no chão).
    ///  - Parede oeste com três janelas em arco, grades de ferro e luz forte lá fora.
    ///  - Seis pilares em tambores com capitel entalhado; um quebrado, com tambores caídos no chão.
    ///  - Árvore seca com raízes por cima da borda do poço octogonal; galhos sobem pelo buraco do teto.
    ///  - Passarela alta com escada; no fim, o altar com a Espada do Éden entre dois braseiros.
    ///  - Estátuas de penitentes ajoelhados (alvos de treino), estandartes rasgados, hera, trepadeiras, capim,
    ///    folhas secas, poças, entulho e poeira no ar.
    /// </summary>
    public static class LobbyBuilder
    {
        public struct Result
        {
            public Transform spawn;
            public WeaponAltar altar;
            public Vector3 wellCenter;
            public float wellInner, wellOuter;
            public Light wellLight;
            public Material wellWater;
            public Renderer wellWaterRenderer;
            /// <summary>Altura da superfície da água do poço (mundo).</summary>
            public float waterY;
            public ParticleSystem wellSparkles;
            public Vector3 menuCamPos, menuCamTarget;
        }

        const float Half = 20f, WallH = 14f, WallT = 1.5f, WalkTop = 2.55f;
        const float BeamBottom = 12.9f, SlabY = 14f;

        public static Result Build(LevelKit kit, Transform root, Vector3 sunDir)
        {
            var rnd = new System.Random(1312);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            var stat = new GameObject("Static").transform;
            stat.SetParent(root, false);
            var dyn = new GameObject("Dynamic").transform;
            dyn.SetParent(root, false);
            kit.BeginBatch(stat);   // tudo em "Static" vira poucas malhas no fim (sem um GameObject por peça)

            // ---------------- materiais ----------------
            var wall = kit.Lit(ProcTex.Ashlar(), Color.white, 0.12f);
            var plinth = kit.Lit(ProcTex.MossyStone(), new Color(0.78f, 0.84f, 0.74f), 0.1f);
            var floor = kit.Lit(ProcTex.Flagstones(), Color.white, 0.18f);
            var stone = kit.Lit(ProcTex.MossyStone(), Color.white, 0.1f);
            var carve = kit.Lit(ProcTex.Carving(false), Color.white, 0.15f);
            var beam = kit.Lit(ProcTex.MossyStone(), new Color(0.72f, 0.7f, 0.64f), 0.08f);
            var slab = kit.Lit(ProcTex.Ashlar(), new Color(0.72f, 0.72f, 0.68f), 0.08f);
            var bark = kit.Lit(ProcTex.Bark(), Color.white, 0.05f);
            var pale = kit.Lit(ProcTex.MossyStone(), new Color(1.35f, 1.32f, 1.24f), 0.15f);
            var iron = kit.Lit(null, new Color(0.11f, 0.1f, 0.09f), 0.45f);
            var sky = kit.Glow(new Color(1.15f, 1.55f, 1.45f));
            var gold = kit.Glow(new Color(2.4f, 1.9f, 0.9f));
            var flame = kit.Glow(new Color(4f, 1.6f, 0.4f));
            var wellDark = kit.Lit(null, new Color(0.04f, 0.06f, 0.06f), 0.6f);
            var leaves = kit.Cutout(ProcTex.Leaves(), new Color(1.7f, 1.7f, 1.45f));
            var grass = kit.Cutout(ProcTex.Grass(), Color.white);
            var vine = kit.Cutout(ProcTex.Vine(), new Color(1.5f, 1.5f, 1.3f));
            var deadLeaves = kit.Cutout(ProcTex.DeadLeaves(), Color.white);
            var moss = kit.Cutout(ProcTex.MossPatch(), Color.white);
            var banner = kit.Cutout(ProcTex.Banner(), Color.white);
            var puddle = kit.Transparent(ProcTex.Water(), new Color(0.2f, 0.3f, 0.3f, 0.5f), false);
            var wellWater = kit.Transparent(ProcTex.Water(), new Color(0.18f, 0.4f, 0.45f, 0.75f), false, true);
            var shaftColor = new Color(0.8f, 0.9f, 0.78f, 0.17f);

            // ---------------- chão e paredes ----------------
            kit.Box(stat, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(2f * Half, 1f, 2f * Half), floor, 5f, default, true, false);
            kit.Box(stat, "Wall_N", new Vector3(0f, WallH * 0.5f, Half + WallT * 0.5f), new Vector3(2f * (Half + WallT), WallH, WallT), wall, 4f);
            kit.Box(stat, "Wall_S", new Vector3(0f, WallH * 0.5f, -Half - WallT * 0.5f), new Vector3(2f * (Half + WallT), WallH, WallT), wall, 4f);
            kit.Box(stat, "Wall_E", new Vector3(Half + WallT * 0.5f, WallH * 0.5f, 0f), new Vector3(WallT, WallH, 2f * Half), wall, 4f);
            BuildWestWall(kit, stat, wall, stone, iron, sky, sunDir, shaftColor);

            // rodapé musgoso e cornija entalhada em volta
            const float plH = 1f, plD = 0.35f, coH = 0.6f, coD = 0.5f;
            kit.Box(stat, "Plinth_N", new Vector3(0f, plH * 0.5f, Half - plD * 0.5f), new Vector3(2f * Half, plH, plD), plinth, 2f);
            kit.Box(stat, "Plinth_S", new Vector3(0f, plH * 0.5f, -Half + plD * 0.5f), new Vector3(2f * Half, plH, plD), plinth, 2f);
            kit.Box(stat, "Plinth_W", new Vector3(-Half + plD * 0.5f, plH * 0.5f, 0f), new Vector3(plD, plH, 2f * Half), plinth, 2f);
            kit.Box(stat, "Cornice_N", new Vector3(0f, SlabY - coH * 0.5f, Half - coD * 0.5f), new Vector3(2f * Half, coH, coD), carve, 1.6f, default, true, false);
            kit.Box(stat, "Cornice_S", new Vector3(0f, SlabY - coH * 0.5f, -Half + coD * 0.5f), new Vector3(2f * Half, coH, coD), carve, 1.6f, default, true, false);
            kit.Box(stat, "Cornice_E", new Vector3(Half - coD * 0.5f, SlabY - coH * 0.5f, 0f), new Vector3(coD, coH, 2f * Half), carve, 1.6f, default, true, false);
            kit.Box(stat, "Cornice_W", new Vector3(-Half + coD * 0.5f, SlabY - coH * 0.5f, 0f), new Vector3(coD, coH, 2f * Half), carve, 1.6f, default, true, false);

            // pilastras nas paredes norte/sul (seguram as vigas), mísulas nas paredes leste/oeste
            foreach (float x in new[] { -11f, 4f })
                foreach (float side in new[] { -1f, 1f })
                {
                    float z = side * (Half - 0.3f);
                    kit.Box(stat, "Pilaster", new Vector3(x, (BeamBottom - 0.6f) * 0.5f, z), new Vector3(1.8f, BeamBottom - 0.6f, 0.6f), stone, 2.5f);
                    kit.Box(stat, "PilasterCap", new Vector3(x, BeamBottom - 0.3f, z), new Vector3(2.2f, 0.6f, 0.9f), carve, 1.6f);
                }
            foreach (float z in new[] { -12f, 0f, 12f })
                foreach (float side in new[] { -1f, 1f })
                    kit.Box(stat, "Corbel", new Vector3(side * (Half - 0.5f), BeamBottom - 0.4f, z), new Vector3(1f, 0.8f, 1.6f), carve, 1.6f, default, true, false);

            // ---------------- pilares ----------------
            float[] px = { -11f, 4f }, pz = { -12f, 0f, 12f };
            foreach (float x in px)
                foreach (float z in pz)
                {
                    bool broken = x > 0f && Mathf.Approximately(z, 0f);
                    Pillar(kit, stat, new Vector3(x, 0f, z), stone, carve, plinth, broken, rnd);
                    for (int g = 0; g < 4; g++)
                        kit.Plant(stat, new Vector3(x + R(-1.6f, 1.6f), 0f, z + R(-1.6f, 1.6f)), R(0.4f, 0.8f), R(0.7f, 1.1f), grass, R(0f, 180f));
                    kit.Decal(stat, new Vector3(x + R(-1f, 1f), 0f, z + R(-1f, 1f)), R(2f, 3.2f), moss, R(0f, 360f));
                }
            // tambores e capitel do pilar quebrado, caídos
            kit.Cylinder(stat, "FallenDrum_A", new Vector3(6.8f, 0.95f, 2.2f), 0.95f, 0.95f, 3.6f, stone, 2.5f, 14, 0, 0f, Quaternion.Euler(0f, 30f, 90f));
            kit.Cylinder(stat, "FallenDrum_B", new Vector3(8.6f, 0.92f, -2.4f), 0.92f, 0.92f, 3.4f, stone, 2.5f, 14, 0, 0f, Quaternion.Euler(0f, -55f, 90f));
            kit.Box(stat, "FallenCapital", new Vector3(6f, 0.45f, -3.2f), new Vector3(2.4f, 0.65f, 2.4f), carve, 1.6f, Quaternion.Euler(8f, 22f, -14f));

            // ---------------- vigas e teto ----------------
            float beamY = BeamBottom + 0.55f;
            kit.Box(stat, "Beam_X_S", new Vector3(0f, beamY, -12f), new Vector3(2f * Half, 1.1f, 1.2f), beam, 2f);
            kit.Box(stat, "Beam_X_N", new Vector3(0f, beamY, 12f), new Vector3(2f * Half, 1.1f, 1.2f), beam, 2f);
            kit.Box(stat, "Beam_X_MidW", new Vector3(-15.75f, beamY, 0f), new Vector3(8.5f, 1.1f, 1.2f), beam, 2f);
            kit.Box(stat, "Beam_X_MidE", new Vector3(12.25f, beamY, 0f), new Vector3(15.5f, 1.1f, 1.2f), beam, 2f);
            kit.Box(stat, "Beam_Z_W", new Vector3(-11f, beamY, 0f), new Vector3(1.2f, 1.1f, 2f * Half), beam, 2f);
            kit.Box(stat, "Beam_Z_E", new Vector3(4f, beamY, 0f), new Vector3(1.2f, 1.1f, 2f * Half), beam, 2f);
            // pedaço da viga do meio caído, apoiado no entulho
            kit.Box(stat, "FallenBeam", new Vector3(-8.2f, 0.9f, 6.2f), new Vector3(6.5f, 1.1f, 1.2f), beam, 2f, Quaternion.Euler(0f, 28f, 9f));

            var holes = new HashSet<int>();
            void Hole(int ix, int iz) => holes.Add(ix * 16 + iz);
            for (int ix = 2; ix <= 5; ix++) for (int iz = 3; iz <= 6; iz++) Hole(ix, iz);   // grande buraco sobre a árvore
            holes.Remove(2 * 16 + 3);
            holes.Remove(5 * 16 + 6);
            Hole(9, 8); Hole(9, 9); Hole(8, 8);                                             // sobre o altar
            Hole(1, 1); Hole(2, 1);                                                         // sudoeste
            Hole(6, 8);                                                                     // nordeste
            const float cell = 4f;
            for (int ix = 0; ix < 10; ix++)
                for (int iz = 0; iz < 10; iz++)
                {
                    var c = new Vector3(-Half + (ix + 0.5f) * cell, SlabY + 0.5f, -Half + (iz + 0.5f) * cell);
                    if (holes.Contains(ix * 16 + iz))
                    {
                        // feixe de luz por buracos alternados (não precisa de um por buraco)
                        if ((ix + iz) % 2 == 0)
                            kit.Shaft(stat, new Vector3(c.x, SlabY, c.z), sunDir, SlabY / Mathf.Max(0.2f, -sunDir.y), 3.4f, shaftColor);
                        continue;
                    }
                    kit.Box(stat, "Slab", c, new Vector3(cell + 0.02f, 1f, cell + 0.02f), slab, 4f);
                    // pedaços quebrados pendurados na beira dos buracos
                    bool edge = holes.Contains((ix + 1) * 16 + iz) || holes.Contains((ix - 1) * 16 + iz) || holes.Contains(ix * 16 + iz + 1) || holes.Contains(ix * 16 + iz - 1);
                    if (edge && rnd.NextDouble() < 0.6)
                        kit.Box(stat, "HangingChunk", c + new Vector3(R(-1.2f, 1.2f), -0.7f, R(-1.2f, 1.2f)), new Vector3(R(0.8f, 1.6f), 0.5f, R(0.6f, 1.2f)), slab, 4f,
                                Quaternion.Euler(R(-35f, 35f), R(0f, 90f), R(-35f, 35f)), false, false);
                }
            kit.Box(stat, "SkyGlow", new Vector3(0f, 22f, 0f), new Vector3(70f, 0.2f, 70f), sky, 10f, default, false, false);   // sem sombra: senão tapa o sol
            // lajes caídas no chão
            kit.Box(stat, "FallenSlab_A", new Vector3(-9.5f, 0.3f, -6.5f), new Vector3(3.6f, 0.8f, 3f), slab, 4f, Quaternion.Euler(10f, 32f, 7f));
            kit.Box(stat, "FallenSlab_B", new Vector3(2.2f, 0.35f, 7.4f), new Vector3(3.2f, 0.7f, 2.6f), slab, 4f, Quaternion.Euler(-8f, -18f, 12f));
            kit.Box(stat, "FallenSlab_C", new Vector3(18.4f, WalkTop + 0.25f, 18.6f), new Vector3(1.6f, 0.5f, 1.2f), slab, 4f, Quaternion.Euler(14f, 40f, -9f), true, false);

            // ---------------- árvore seca sobre o poço ----------------
            var tree = new Vector3(-3.5f, 0f, 0f);
            var well = BuildWell(kit, stat, dyn, tree, stone, carve, wellDark, wellWater, grass, moss, rnd);
            BuildTree(kit, stat, tree, bark, vine, rnd);

            // ---------------- passarela, escada e altar ----------------
            kit.Box(stat, "Walkway", new Vector3(16.5f, (WalkTop - 0.1f) * 0.5f, 0f), new Vector3(7f, WalkTop - 0.1f, 2f * Half), wall, 4f);
            kit.Box(stat, "WalkwayTop", new Vector3(16.5f, WalkTop - 0.05f, 0f), new Vector3(7f, 0.1f, 2f * Half), floor, 5f);
            kit.Box(stat, "WalkwayCoping", new Vector3(13.2f, WalkTop + 0.06f, 1f), new Vector3(0.45f, 0.12f, 2f * Half - 2f), carve, 1.6f, default, true, false);
            BuildStairs(kit, stat, floor, plinth);
            for (int i = 0; i < 6; i++)
                kit.Quad(stat, "WalkwayIvy", new Vector3(12.97f, R(0.6f, 1.8f), R(-18f, 18f)), Quaternion.Euler(0f, 90f, 0f), new Vector2(R(1.5f, 3f), R(1.2f, 2.2f)), leaves);

            var altar = BuildAltar(kit, stat, dyn, new Vector3(16.5f, WalkTop, 14f), stone, carve, pale, iron, gold, flame, bark);

            // ---------------- estátuas, estandartes, hera, trepadeiras ----------------
            Penitent(kit, dyn, new Vector3(8f, 0f, 6f), 200f, pale);
            Penitent(kit, dyn, new Vector3(6.5f, 0f, 15f), 160f, pale);
            Penitent(kit, dyn, new Vector3(-13f, 0f, 7f), 110f, pale);

            foreach (float bx in new[] { -15.5f, 9.5f })
            {
                kit.Cylinder(stat, "BannerPole", new Vector3(bx - 1f, 12.55f, Half - 0.45f), 0.05f, 0.05f, 2f, iron, 1f, 6, 0, 0f, Quaternion.Euler(0f, 0f, -90f), false, false, false);
                kit.Quad(stat, "Banner", new Vector3(bx, 10.4f, Half - 0.42f), Quaternion.Euler(0f, 180f, R(-2f, 2f)), new Vector2(1.7f, 4.2f), banner);
            }
            for (int i = 0; i < 18; i++)
            {
                int side = i % 4;
                float along = R(-17f, 17f), y = R(1.2f, 11f);
                Vector3 p; Quaternion q;
                if (side == 0) { p = new Vector3(along, y, Half - 0.02f); q = Quaternion.Euler(0f, 180f, 0f); }
                else if (side == 1) { p = new Vector3(along, y, -Half + 0.02f); q = Quaternion.identity; }
                else if (side == 2) { p = new Vector3(Half - 0.02f, y, along); q = Quaternion.Euler(0f, -90f, 0f); if (along > -2f && along < 20f && y < 3f) continue; }
                else { p = new Vector3(-Half + 0.02f, y, along); q = Quaternion.Euler(0f, 90f, 0f); if (Mathf.Abs(Mathf.Abs(along) - 8f) < 2.2f || Mathf.Abs(along) < 2.2f) continue; }
                kit.Quad(stat, "Ivy", p, q, new Vector2(R(2f, 4.5f), R(2f, 4f)), leaves);
            }
            for (int i = 0; i < 26; i++)
            {
                // trepadeiras penduradas nas vigas e na beira do buraco
                Vector3 top = i % 3 == 0 ? new Vector3(-11f + R(-0.4f, 0.4f), BeamBottom, R(-18f, 18f))
                            : i % 3 == 1 ? new Vector3(4f + R(-0.4f, 0.4f), BeamBottom, R(-18f, 18f))
                            : new Vector3(R(-18f, 18f), BeamBottom, (i % 2 == 0 ? -12f : 12f) + R(-0.4f, 0.4f));
                float len = R(2.5f, 6.5f);
                kit.Quad(stat, "Vine", top + Vector3.down * (len * 0.5f), Quaternion.Euler(0f, R(0f, 180f), 0f), new Vector2(0.55f, len), vine);
            }

            // ---------------- chão: entulho, folhas, musgo, poças, capim ----------------
            for (int i = 0; i < 70; i++)
            {
                var p = new Vector3(R(-19f, 12f), 0f, R(-19f, 19f));
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), tree) < 4.4f) continue;
                float s = R(0.15f, 0.55f);
                kit.Box(stat, "Rubble", p + Vector3.up * (s * 0.35f), new Vector3(s * R(0.8f, 1.6f), s * R(0.5f, 0.9f), s), stone, 1.5f, Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)), s > 0.45f, false);
            }
            for (int i = 0; i < 80; i++)
            {
                var p = new Vector3(R(-19f, 19.5f), 0f, R(-19f, 19f));
                if (p.x > 13f) p.y = WalkTop;
                kit.Decal(stat, p, R(0.7f, 1.5f), deadLeaves, R(0f, 360f), 0.015f + i * 0.0002f);
            }
            for (int i = 0; i < 22; i++)
                kit.Decal(stat, new Vector3(R(-19f, 12f), 0f, R(-19f, 19f)), R(1.4f, 3f), moss, R(0f, 360f), 0.01f + i * 0.0002f);
            foreach (var p in new[] { new Vector3(-9f, 0f, -3f), new Vector3(0.5f, 0f, 4.5f), new Vector3(-6.5f, 0f, 5.5f), new Vector3(-17f, 0f, -14f) })
                kit.Decal(stat, p, R(2f, 3.2f), puddle, R(0f, 360f), 0.02f);
            for (int i = 0; i < 80; i++)
            {
                // capim junto às paredes e nas frestas
                Vector3 p;
                int side = i % 5;
                if (side == 0) p = new Vector3(R(-19.3f, 12f), 0f, Half - R(0.4f, 1.2f));
                else if (side == 1) p = new Vector3(R(-19.3f, 12f), 0f, -Half + R(0.4f, 1.2f));
                else if (side == 2) p = new Vector3(-Half + R(0.4f, 1.2f), 0f, R(-19f, 19f));
                else if (side == 3) p = new Vector3(12.6f - R(0f, 0.8f), 0f, R(-11f, 19f));
                else p = new Vector3(R(-19f, 12f), 0f, R(-19f, 19f));
                kit.Plant(stat, p, R(0.35f, 0.9f), R(0.6f, 1.2f), grass, R(0f, 180f));
            }

            // ---------------- luz e ar ----------------
            kit.Particles(dyn, "Dust", new Vector3(0f, 6f, 0f), new Vector3(38f, 12f, 38f), 350, 26f, new Vector2(10f, 16f), new Vector2(0.03f, 0.08f),
                          new Color(1f, 0.95f, 0.8f, 0.55f), new Color(0.8f, 0.8f, 0.7f, 0.3f), new Vector3(0.05f, -0.02f, 0.03f), 0.25f, null);
            kit.Particles(dyn, "FallingLeaves", new Vector3(-3.5f, 13f, 0f), new Vector3(12f, 1f, 12f), 40, 2f, new Vector2(8f, 12f), new Vector2(0.12f, 0.22f),
                          new Color(0.45f, 0.3f, 0.12f, 1f), new Color(0.3f, 0.2f, 0.08f, 1f), new Vector3(0.2f, -1.1f, 0.1f), 0.8f, ProcTex.DeadLeaves(), false, true, false);
            LevelKit.Point(dyn, new Vector3(0f, 7f, -6f), new Color(0.55f, 0.62f, 0.55f), 32f, 2.2f);
            LevelKit.Point(dyn, new Vector3(-12f, 5f, 10f), new Color(0.5f, 0.58f, 0.52f), 22f, 1.4f);

            var spawn = new GameObject("LobbySpawn").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(-15f, 0.05f, -15f);
            var look = tree - spawn.localPosition; look.y = 0f;
            spawn.localRotation = Quaternion.LookRotation(look);

            // tudo que não se mexe vira poucas malhas (uma por material e sombra): poucos desenhos por frame
            kit.EndBatch();

            return new Result
            {
                spawn = spawn,
                altar = altar,
                wellCenter = root.position + tree,
                wellInner = well.inner,
                wellOuter = well.outer,
                wellLight = well.light,
                wellWater = wellWater,
                wellWaterRenderer = well.water,
                waterY = root.position.y + 0.52f,
                wellSparkles = well.sparkles,
                menuCamPos = root.position + new Vector3(17f, 6f, -15f),
                menuCamTarget = root.position + tree + Vector3.up * 4.5f,
            };
        }

        // =====================================================================

        static void BuildWestWall(LevelKit kit, Transform stat, Material wall, Material stone, Material iron, Material sky, Vector3 sunDir, Color shaftColor)
        {
            const float x = -Half - WallT * 0.5f, open = 3.2f, sill = 1.2f, spring = 4.6f;
            float[] windows = { -8f, 0f, 8f };
            float prev = -Half;
            foreach (float wz in windows)
            {
                float a = wz - open * 0.5f, b = wz + open * 0.5f;
                kit.Box(stat, "Wall_W", new Vector3(x, WallH * 0.5f, (prev + a) * 0.5f), new Vector3(WallT, WallH, a - prev), wall, 4f);
                kit.Box(stat, "Sill", new Vector3(x, sill * 0.5f, wz), new Vector3(WallT, sill, open), wall, 4f);
                kit.Box(stat, "SillLedge", new Vector3(x + 0.55f, sill + 0.06f, wz), new Vector3(0.6f, 0.12f, open + 0.3f), stone, 2f);
                kit.Arch(stat, "WindowArch", new Vector3(x, spring, wz), Quaternion.Euler(0f, 90f, 0f), open + 0.4f, WallH - spring, open * 0.5f, WallT, wall, 4f);
                // grade de ferro e colisor invisível (não dá para pular a janela)
                for (int i = -1; i <= 1; i++)
                    kit.Cylinder(stat, "Bar", new Vector3(x + 0.35f, sill, wz + i * 0.8f), 0.05f, 0.05f, spring + open * 0.5f - sill, iron, 1f, 6, 0, 0f, default, false);
                foreach (float by in new[] { 2.6f, 4.2f })
                    kit.Cylinder(stat, "BarH", new Vector3(x + 0.35f, by, wz - open * 0.5f), 0.04f, 0.04f, open, iron, 1f, 6, 0, 0f, Quaternion.Euler(90f, 0f, 0f), false);
                var block = new GameObject("WindowBlocker");
                block.transform.SetParent(stat, false);
                block.transform.localPosition = new Vector3(x, (sill + spring + open * 0.5f) * 0.5f, wz);
                block.AddComponent<BoxCollider>().size = new Vector3(WallT, spring + open * 0.5f - sill, open);
                block.AddComponent<Wrath.Gore.NoDecals>();   // invisível: sem manchas de sangue na janela aberta
                // luz de fora
                LevelKit.Point(stat, new Vector3(-Half + 2f, 3.6f, wz), new Color(0.85f, 0.95f, 1f), 11f, 4f);
                kit.Shaft(stat, new Vector3(x + 0.5f, spring, wz), sunDir, 7f, 2.6f, shaftColor);
                prev = b;
            }
            kit.Box(stat, "Wall_W", new Vector3(x, WallH * 0.5f, (prev + Half) * 0.5f), new Vector3(WallT, WallH, Half - prev), wall, 4f);
            kit.Box(stat, "OutsideGlow", new Vector3(-Half - 6f, 7f, 0f), new Vector3(0.3f, 16f, 34f), sky, 10f, default, false, false);
            kit.Box(stat, "OutsideGround", new Vector3(-Half - 3.5f, 0.2f, 0f), new Vector3(5f, 0.2f, 34f), sky, 10f, default, false, false);
        }

        static void Pillar(LevelKit kit, Transform parent, Vector3 b, Material stone, Material carve, Material plinth, bool broken, System.Random rnd)
        {
            float R(float a, float c) => a + (float)rnd.NextDouble() * (c - a);
            kit.Box(parent, "PillarPlinth", b + Vector3.up * 0.3f, new Vector3(2.8f, 0.6f, 2.8f), plinth, 2f);
            kit.Cylinder(parent, "PillarTorus", b + Vector3.up * 0.6f, 1.18f, 1.05f, 0.35f, carve, 1.6f, 16);
            float y = 0.95f, drumH = (BeamBottom - 0.95f - 0.95f) / 3f;
            int drums = broken ? 1 : 3;
            for (int i = 0; i < drums; i++)
            {
                float r0 = 0.97f - i * 0.02f;
                kit.Cylinder(parent, "Drum", b + new Vector3(R(-0.03f, 0.03f), y, R(-0.03f, 0.03f)), r0, r0 - 0.02f, drumH - 0.02f, stone, 2.5f, 14, 0, 0f, Quaternion.Euler(0f, R(0f, 360f), 0f));
                y += drumH;
            }
            if (broken)
            {
                for (int i = 0; i < 3; i++)
                    kit.Box(parent, "BrokenTop", b + new Vector3(R(-0.4f, 0.4f), y + R(0.05f, 0.25f), R(-0.4f, 0.4f)), new Vector3(R(0.5f, 0.9f), R(0.3f, 0.6f), R(0.5f, 0.8f)), stone, 2.5f,
                            Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)), false);
                return;
            }
            kit.Cylinder(parent, "CapitalBand", b + Vector3.up * y, 1.02f, 1.12f, 0.3f, carve, 1.6f, 16);
            kit.Box(parent, "Abacus", b + Vector3.up * (y + 0.3f + 0.325f), new Vector3(2.4f, 0.65f, 2.4f), carve, 1.6f);
        }

        struct WellInfo { public float inner, outer; public Light light; public ParticleSystem sparkles; public Renderer water; }

        static WellInfo BuildWell(LevelKit kit, Transform stat, Transform dyn, Vector3 c, Material stone, Material carve, Material dark, Material water, Material grass, Material moss, System.Random rnd)
        {
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            const float apothem = 3.4f, wallT = 0.45f, h = 0.75f;
            float tan = Mathf.Tan(22.5f * Mathf.Deg2Rad);
            for (int k = 0; k < 8; k++)
            {
                var dir = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                var rot = Quaternion.Euler(0f, k * 45f, 0f);
                kit.Box(stat, "WellWall", c + dir * (apothem + wallT * 0.5f) + Vector3.up * (h * 0.5f), new Vector3(2f * (apothem + wallT) * tan + 0.04f, h, wallT), stone, 1.6f, rot);
                if (k == 5) continue;   // uma pedra da borda caiu
                kit.Box(stat, "WellCoping", c + dir * (apothem + wallT * 0.5f) + Vector3.up * (h + 0.07f), new Vector3(2f * (apothem + wallT) * tan + 0.2f, 0.14f, wallT + 0.3f), carve, 1.6f, rot);
            }
            var fallenDir = Quaternion.Euler(0f, 5f * 45f, 0f) * Vector3.forward;
            kit.Box(stat, "FallenCoping", c + fallenDir * (apothem + 1.6f) + Vector3.up * 0.12f, new Vector3(2.8f, 0.14f, 0.75f), carve, 1.6f, Quaternion.Euler(4f, 5f * 45f + 18f, -6f));
            float corner = apothem / Mathf.Cos(22.5f * Mathf.Deg2Rad);
            kit.Cylinder(stat, "WellFloor", c + Vector3.up * 0.005f, corner, corner, 0.02f, dark, 3f, 8, 0, 0f, Quaternion.Euler(0f, 22.5f, 0f), false, false, false);
            var w = kit.Cylinder(dyn, "WellWater", c + Vector3.up * 0.5f, corner, corner, 0.02f, water, 3f, 8, 0, 0f, Quaternion.Euler(0f, 22.5f, 0f), false);
            var scroll = w.AddComponent<UVScroll>();
            scroll.materials = new[] { water };
            scroll.speed = new Vector2(0.025f, 0.015f);
            for (int i = 0; i < 10; i++)
            {
                float a = R(0f, 360f) * Mathf.Deg2Rad;
                kit.Plant(stat, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(4f, 4.8f), R(0.3f, 0.7f), R(0.6f, 1f), grass, R(0f, 180f));
            }
            kit.Decal(stat, c + new Vector3(4.6f, 0f, -1.5f), 2.4f, moss, 40f);
            var light = LevelKit.Point(dyn, c + Vector3.up * 1.3f, new Color(0.5f, 0.95f, 1f), 12f, 0f);
            var sparkles = kit.Particles(dyn, "WellSparkles", c + Vector3.up * 0.6f, new Vector3(5.5f, 0.2f, 5.5f), 160, 22f, new Vector2(2f, 4f), new Vector2(0.04f, 0.09f),
                                         new Color(0.6f, 1.6f, 1.8f, 1f), new Color(0.4f, 1f, 1.2f, 0.7f), new Vector3(0f, 0.6f, 0f), 0.3f, null, false, false);
            sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = sparkles.main;
            sm.playOnAwake = false;
            return new WellInfo { inner = 1.2f + 0.35f, outer = apothem, light = light, sparkles = sparkles, water = w.GetComponent<Renderer>() };
        }

        static void BuildTree(LevelKit kit, Transform parent, Vector3 basePos, Material bark, Material vine, System.Random rnd)
        {
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // tronco: segmentos que afinam e entortam um pouco
            float[] radii = { 1.2f, 1.0f, 0.84f, 0.68f, 0.52f, 0.38f };
            float[] heights = { 2.6f, 2.5f, 2.4f, 2.2f, 2f };
            Vector3 p = basePos;
            Quaternion rot = Quaternion.identity;
            var forks = new List<(Vector3 pos, Quaternion rot, float r)>();
            for (int i = 0; i < heights.Length; i++)
            {
                var seg = kit.Cylinder(parent, "Trunk", p, radii[i], radii[i + 1], heights[i] + 0.15f, bark, 1.5f, 10, 0, 0f, rot, i < 3);
                p += rot * Vector3.up * heights[i];
                rot = rot * Quaternion.Euler(R(-7f, 7f), R(0f, 90f), R(-7f, 7f));
                if (i >= 2) forks.Add((p, rot, radii[i + 1]));
            }
            // raízes por cima da borda do poço
            for (int k = 0; k < 7; k++)
            {
                float yaw = k * (360f / 7f) + R(-12f, 12f);
                var dir = Quaternion.Euler(0f, yaw, 0f);
                Vector3 start = basePos + dir * Vector3.forward * 0.55f + Vector3.up * 0.75f;
                var r1 = dir * Quaternion.Euler(R(64f, 74f), 0f, 0f);
                kit.Cylinder(parent, "Root", start, 0.48f, 0.26f, 3.4f, bark, 1.5f, 8, 0, 0f, r1, false);
                Vector3 end = start + r1 * Vector3.up * 3.3f;
                var r2 = dir * Quaternion.Euler(R(118f, 135f), 0f, 0f);
                kit.Cylinder(parent, "RootTip", end, 0.27f, 0.08f, R(1.6f, 2.2f), bark, 1.5f, 8, 0, 0f, r2, false);
            }
            // galhos (2 níveis) subindo pelo buraco do teto, com musgo pendurado
            foreach (var f in forks)
            {
                int n = f.r < 0.5f ? 3 : 2;
                for (int b = 0; b < n; b++)
                {
                    var br = Quaternion.Euler(0f, R(0f, 360f), 0f) * Quaternion.Euler(R(32f, 62f), 0f, 0f);
                    float len = R(3f, 5f), r0 = Mathf.Min(f.r * 0.7f, 0.38f);
                    kit.Cylinder(parent, "Branch", f.pos, r0, r0 * 0.4f, len, bark, 1.5f, 7, 0, 0f, br, false);
                    Vector3 tip = f.pos + br * Vector3.up * len;
                    for (int s = 0; s < 2; s++)
                    {
                        var sr = br * Quaternion.Euler(R(20f, 45f), R(0f, 360f), 0f);
                        float sl = R(1.5f, 2.6f);
                        Vector3 sp = f.pos + br * Vector3.up * (len * R(0.55f, 0.9f));
                        kit.Cylinder(parent, "Twig", sp, r0 * 0.4f, 0.03f, sl, bark, 1.5f, 6, 0, 0f, sr, false);
                    }
                    if (rnd.NextDouble() < 0.7)
                    {
                        float hang = R(1.5f, 3.2f);
                        kit.Quad(parent, "HangingMoss", tip + Vector3.down * (hang * 0.5f), Quaternion.Euler(0f, R(0f, 180f), 0f), new Vector2(0.5f, hang), vine);
                    }
                }
            }
        }

        static void BuildStairs(LevelKit kit, Transform parent, Material floor, Material side)
        {
            // degraus de verdade (visual) + rampa invisível (movimento suave)
            const int steps = 10;
            const float x0 = 7f, x1 = 13f, z = -14f, width = 4f;
            float run = (x1 - x0) / steps, rise = WalkTop / steps;
            for (int i = 0; i < steps; i++)
            {
                float h = rise * (i + 1);
                kit.Box(parent, "Step", new Vector3(x0 + run * (i + 0.5f), h * 0.5f, z), new Vector3(run + 0.02f, h, width), i % 2 == 0 ? floor : side, 2f, default, false);
            }
            Vector3 low = new Vector3(x0, 0f, z), high = new Vector3(x1, WalkTop, z);
            Vector3 along = high - low;
            var rot = Quaternion.LookRotation(along.normalized, Vector3.up);
            var ramp = new GameObject("StairRamp");
            ramp.transform.SetParent(parent, false);
            ramp.transform.localPosition = (low + high) * 0.5f - rot * Vector3.up * 0.25f;
            ramp.transform.localRotation = rot;
            ramp.AddComponent<BoxCollider>().size = new Vector3(width, 0.5f, along.magnitude + 0.4f);
        }

        static WeaponAltar BuildAltar(LevelKit kit, Transform stat, Transform dyn, Vector3 at, Material stone, Material carve, Material pale, Material iron, Material gold, Material flame, Material bark)
        {
            var root = new GameObject("WeaponAltar").transform;
            root.SetParent(dyn, false);
            root.localPosition = at;
            kit.Box(stat, "AltarDais1", at + new Vector3(0f, 0.125f, 0f), new Vector3(3.8f, 0.25f, 3f), stone, 2f);
            kit.Box(stat, "AltarDais2", at + new Vector3(0f, 0.375f, 0f), new Vector3(3.2f, 0.25f, 2.4f), stone, 2f);
            kit.Box(stat, "AltarBlock", at + new Vector3(0f, 1f, 0f), new Vector3(1.8f, 1f, 1f), carve, 1f);
            kit.Box(stat, "AltarSlab", at + new Vector3(0f, 1.6f, 0f), new Vector3(2.1f, 0.2f, 1.3f), pale, 2f);
            for (int i = -1; i <= 1; i += 2)
            {
                var cpos = at + new Vector3(i * 0.8f, 1.7f, 0.35f);
                kit.Cylinder(stat, "Candle", cpos, 0.05f, 0.05f, 0.22f, pale, 1f, 6, 0, 0f, default, false, false, false);
                kit.Box(dyn, "CandleFlame", cpos + Vector3.up * 0.28f, new Vector3(0.05f, 0.1f, 0.05f), flame, 1f, Quaternion.Euler(0f, 45f, 0f), false);
            }

            var sword = new GameObject("SwordProp");
            sword.transform.SetParent(root, false);
            sword.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            sword.transform.localRotation = Quaternion.Euler(0f, 20f, 8f);
            kit.Box(sword.transform, "Blade", Vector3.zero, new Vector3(0.1f, 1.3f, 0.28f), gold, 1f, default, false);
            kit.Box(sword.transform, "Guard", new Vector3(0f, 0.62f, 0f), new Vector3(0.6f, 0.1f, 0.14f), gold, 1f, default, false);
            kit.Box(sword.transform, "Grip", new Vector3(0f, 0.85f, 0f), new Vector3(0.08f, 0.4f, 0.08f), bark, 1f, default, false);
            kit.Box(sword.transform, "Pommel", new Vector3(0f, 1.08f, 0f), new Vector3(0.14f, 0.14f, 0.14f), gold, 1f, Quaternion.Euler(45f, 0f, 45f), false);

            // braseiros dos dois lados
            foreach (float bx in new[] { -2.3f, 2.3f })
            {
                var bp = at + new Vector3(bx, 0f, -0.2f);
                kit.Cylinder(stat, "BrazierStand", bp, 0.22f, 0.18f, 1.1f, stone, 1.5f, 8);
                kit.Cylinder(stat, "BrazierBowl", bp + Vector3.up * 1.1f, 0.35f, 0.55f, 0.28f, iron, 1f, 10);
                var f = kit.Box(dyn, "BrazierFire", bp + Vector3.up * 1.55f, new Vector3(0.45f, 0.45f, 0.45f), flame, 1f, Quaternion.Euler(35f, 45f, 30f), false);
                var l = LevelKit.Point(dyn, bp + Vector3.up * 2f, new Color(1f, 0.55f, 0.22f), 9f, 5f);
                l.gameObject.AddComponent<LightFlicker>().pulseTarget = f.transform;
                kit.Particles(dyn, "Embers", bp + Vector3.up * 1.5f, new Vector3(0.4f, 0.1f, 0.4f), 60, 10f, new Vector2(1f, 2f), new Vector2(0.03f, 0.06f),
                              new Color(2.5f, 0.9f, 0.2f, 1f), new Color(1.8f, 0.4f, 0.1f, 1f), new Vector3(0f, 1.2f, 0f), 0.5f, null);
            }

            var altar = root.gameObject.AddComponent<WeaponAltar>();
            altar.swordProp = sword;
            altar.glow = LevelKit.Point(root, new Vector3(0f, 3.2f, 0.8f), new Color(1f, 0.85f, 0.55f), 10f, 6f);
            return altar;
        }

        /// <summary>Estátua de penitente ajoelhado: alvo de treino de pedra (lascas e poeira, sem sangue nem cura).</summary>
        static void Penitent(LevelKit kit, Transform parent, Vector3 pos, float yaw, Material m)
        {
            var root = new GameObject("Penitent");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = root.transform;
            kit.Box(t, "Base", new Vector3(0f, 0.1f, 0f), new Vector3(1f, 0.2f, 1.2f), m, 1.5f, default, false);
            kit.Box(t, "Legs", new Vector3(0f, 0.42f, -0.18f), new Vector3(0.75f, 0.45f, 0.85f), m, 1.5f, default, false);
            kit.Box(t, "Torso", new Vector3(0f, 1.05f, 0.02f), new Vector3(0.7f, 0.85f, 0.45f), m, 1.5f, Quaternion.Euler(18f, 0f, 0f), false);
            kit.Box(t, "Hood", new Vector3(0f, 1.58f, 0.2f), new Vector3(0.42f, 0.42f, 0.42f), m, 1.5f, Quaternion.Euler(32f, 0f, 0f), false);
            kit.Box(t, "Arms", new Vector3(0f, 1.12f, 0.3f), new Vector3(0.62f, 0.22f, 0.3f), m, 1.5f, Quaternion.Euler(-20f, 0f, 0f), false);
            root.AddComponent<BoxCollider>().center = new Vector3(0f, 0.85f, 0f);
            root.GetComponent<BoxCollider>().size = new Vector3(0.9f, 1.7f, 1.2f);
            var h = root.AddComponent<EnemyHealth>();
            h.displayName = "PENITENT";
            h.stone = true;
            h.styleValue = 50;
            h.gibCount = 10;
            h.aimHeight = 1f;
            h.ResetHealth(40f);
            h.CacheRenderers();
        }
    }
}
