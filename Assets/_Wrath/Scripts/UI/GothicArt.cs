using UnityEngine;

namespace Wrath.UI
{
    /// <summary>
    /// Arte gótica da interface, pintada por código (sem arquivos), na linha das HUDs de ação estilosa:
    /// metal escuro com bisel, filetes de bronze, pontas de lâmina, uma gema vermelha facetada e garras.
    /// - Emblem: cruz de ferro com orbes nas pontas, quatro garras de bronze nas diagonais, anel com rebites
    ///   e a gema no meio (a HUD do jogador, a barra do chefe e o pé da faixa dos menus usam).
    /// - Rail (9-slice na horizontal): o tubo de metal onde ficam as células das barras e o fundo dos botões.
    /// - Blade: ponta de lâmina que fecha as barras (espelhe com escala x = -1 para a ponta da esquerda).
    /// - CellSlot / CellFill: o encaixe escuro e o preenchimento com brilho de vidro (branco: tinja com a cor).
    /// - Claw / Flame: as garras da fileira de relíquias e a chama que acende dentro delas.
    /// - Gem: a gema sozinha (contador de estilo, marcador dos botões).
    /// - Frame (9-slice): moldura de ferro com filete de bronze e cantos com rebite (painéis dos menus).
    /// - Trim (9-slice na vertical): faixa de ferro para as bordas da faixa dos menus.
    /// - Seal (+ Disc atrás): selo de ferro com espinhos e anel de rebites, miolo vazado (os avisos grandes do Ato 4).
    /// - Ring: anel de ferro com filete de bronze e rebites (o QTE).
    /// - BossFrame / BossLiquid / BossGlass: a barra do chefe em pixel art (crânio de carneiro dentro de um chifre
    ///   enrolado, bulbo de vidro vermelho, luva amarrada com gavinhas, tubo de vidro longo e tampa escura). O miolo
    ///   do tubo é transparente: o líquido (BossLiquid) e o vidro vazio (BossGlass) ficam por baixo da moldura.
    /// </summary>
    public static class GothicArt
    {
        static Sprite emblem, rail, blade, cellSlot, cellFill, claw, flame, gem, frame, trim, bossFrame, bossLiquid, bossGlass, seal, disc, ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            emblem = rail = blade = cellSlot = cellFill = claw = flame = gem = frame = trim = null;
            bossFrame = bossLiquid = bossGlass = null;
            seal = disc = ring = null;
        }

        public static Sprite Emblem => emblem != null ? emblem : (emblem = BuildEmblem());
        public static Sprite Rail => rail != null ? rail : (rail = BuildRail());
        public static Sprite Blade => blade != null ? blade : (blade = BuildBlade());
        public static Sprite CellSlot => cellSlot != null ? cellSlot : (cellSlot = BuildCellSlot());
        public static Sprite CellFill => cellFill != null ? cellFill : (cellFill = BuildCellFill());
        public static Sprite Claw => claw != null ? claw : (claw = BuildClaw());
        public static Sprite Flame => flame != null ? flame : (flame = BuildFlame());
        public static Sprite Gem => gem != null ? gem : (gem = BuildGem());
        public static Sprite Frame => frame != null ? frame : (frame = BuildFrame());
        public static Sprite Trim => trim != null ? trim : (trim = BuildTrim());
        public static Sprite Seal => seal != null ? seal : (seal = BuildSeal());
        public static Sprite Disc => disc != null ? disc : (disc = BuildDisc());
        public static Sprite Ring => ring != null ? ring : (ring = BuildRing());
        public static Sprite BossFrame => bossFrame != null ? bossFrame : (bossFrame = BuildBossFrame());
        public static Sprite BossLiquid => bossLiquid != null ? bossLiquid : (bossLiquid = BuildBossColumn(true));
        public static Sprite BossGlass => bossGlass != null ? bossGlass : (bossGlass = BuildBossColumn(false));

        /// <summary>Tamanho da arte da barra do chefe (pixels de arte; a UI mostra em escala inteira).</summary>
        public const int BossW = 288, BossH = 48;
        /// <summary>Miolo do tubo, onde o líquido aparece (pixels de arte, origem embaixo à esquerda).</summary>
        public static readonly RectInt BossTube = new RectInt(100, 19, 168, 10);
        /// <summary>Centro do bulbo e do olho do crânio (para os brilhos).</summary>
        public static readonly Vector2 BossBulb = new Vector2(51f, 24f), BossEye = new Vector2(30f, 27f);

        // paleta do metal
        static readonly Color Iron = new Color(0.27f, 0.26f, 0.28f);
        static readonly Color IronDark = new Color(0.07f, 0.06f, 0.07f);
        static readonly Color Bronze = new Color(0.62f, 0.46f, 0.24f);
        static readonly Color Steel = new Color(0.78f, 0.8f, 0.85f);
        static readonly Color Ink = new Color(0.03f, 0.02f, 0.02f);

        // =====================================================================
        // Ferramentas de pintura
        // =====================================================================

        /// <summary>Cobertura (0..1) a partir da distância com sinal (negativa dentro), antisserrilhado de 1 px.</summary>
        static float Cov(float d) => Mathf.Clamp01(0.5f - d);

        /// <summary>Pinta c por cima com alfa a (operação "over").</summary>
        static void Over(Color[] px, int i, Color c, float a)
        {
            a *= c.a;
            if (a <= 0f) return;
            var d = px[i];
            float oa = a + d.a * (1f - a);
            if (oa <= 0.0001f) return;
            px[i] = new Color((c.r * a + d.r * d.a * (1f - a)) / oa, (c.g * a + d.g * d.a * (1f - a)) / oa, (c.b * a + d.b * d.a * (1f - a)) / oa, oa);
        }

        static Color Shade(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

        static Sprite Make(Color[] px, int w, int h, string name, Vector4 border = default, FilterMode filter = FilterMode.Bilinear)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = filter };
            tex.SetPixels(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static float WrapAngle(float a)
        {
            while (a > Mathf.PI) a -= 2f * Mathf.PI;
            while (a < -Mathf.PI) a += 2f * Mathf.PI;
            return a;
        }

        /// <summary>Gema facetada (elipse rx × ry em cx, cy) com engaste de bronze.</summary>
        static void DrawGem(Color[] px, int W, int H, float cx, float cy, float rx, float ry, bool setting)
        {
            Vector3 L = new Vector3(-0.55f, 0.65f, 0.52f).normalized;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float e = Mathf.Sqrt((dx / rx) * (dx / rx) + (dy / ry) * (dy / ry));
                    float m = Mathf.Min(rx, ry);
                    int i = y * W + x;
                    if (setting)
                    {
                        // engaste: anel de bronze em volta, com quatro garras
                        float ds = Mathf.Abs(e - 1.08f) * m - 2.2f * (1f + 0.6f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.Atan2(dy, dx) * 2f)), 8f));
                        float k = 0.75f + 0.45f * (dy / m) - 0.2f * (dx / m);
                        Over(px, i, Shade(Bronze, k), Cov(ds));
                    }
                    float d = (e - 1f) * m;
                    float cov = Cov(d);
                    if (cov <= 0f) continue;
                    float nx = dx / rx, ny = dy / ry, nz = Mathf.Sqrt(Mathf.Max(0f, 1f - e * e));
                    float facet = Mathf.Abs(nx) + Mathf.Abs(ny);
                    // facetas: mesa no meio, coroa em losangos alternados
                    float band = facet < 0.42f ? 0.25f : (Mathf.Sign(nx * ny) > 0f ? 0.1f : -0.12f) + (facet > 0.85f ? -0.15f : 0f);
                    float lit = Mathf.Clamp01(Vector3.Dot(new Vector3(nx, ny, nz + 0.4f).normalized, L));
                    Color c = Color.Lerp(new Color(0.32f, 0.0f, 0.03f), new Color(0.95f, 0.08f, 0.12f), Mathf.Clamp01(lit + band));
                    // brilho especular e reflexo de baixo
                    float spec = Mathf.Pow(Mathf.Clamp01(1f - ((nx + 0.38f) * (nx + 0.38f) + (ny - 0.42f) * (ny - 0.42f)) * 9f), 2f);
                    float under = Mathf.Clamp01(1f - ((nx - 0.2f) * (nx - 0.2f) + (ny + 0.55f) * (ny + 0.55f)) * 6f) * 0.5f;
                    c = Color.Lerp(c, new Color(1f, 0.55f, 0.55f), under);
                    c = Color.Lerp(c, Color.white, spec);
                    c = Color.Lerp(c, new Color(0.12f, 0f, 0.01f), Mathf.Clamp01((e - 0.82f) * 4f) * 0.6f);   // borda escura
                    Over(px, i, c, cov);
                }
        }

        // =====================================================================
        // Emblema
        // =====================================================================

        static Sprite BuildEmblem()
        {
            const int S = 256;
            var px = new Color[S * S];
            float c0 = S * 0.5f;
            Vector2 L = new Vector2(-0.6f, 0.8f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int i = y * S + x;
                    Vector2 p = new Vector2(x + 0.5f - c0, y + 0.5f - c0);
                    float r = p.magnitude, ang = Mathf.Atan2(p.y, p.x);

                    // garras de bronze nas diagonais, curvando no sentido horário
                    for (int k = 0; k < 4; k++)
                    {
                        float t = (r - 66f) / 58f;
                        if (t < 0f || t > 1f) continue;
                        float th = (45f + 90f * k) * Mathf.Deg2Rad - 0.42f * Mathf.Pow(t, 1.6f);
                        float da = WrapAngle(ang - th);
                        float w = 15f * Mathf.Pow(1f - t, 0.85f) + 0.6f;
                        float d = Mathf.Abs(da) * r - w;
                        float cov = Cov(d) * Cov((r - 124f));
                        if (cov <= 0f) continue;
                        float side = da > 0f ? 1.15f : 0.7f;
                        float edge = Mathf.Clamp01(-d / 3f);
                        Color col = Color.Lerp(Ink, Shade(Bronze, side * (0.75f + 0.35f * (1f - t))), edge);
                        Over(px, i, col, cov);
                    }

                    // cruz de ferro com as pontas alargadas
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * 90f * Mathf.Deg2Rad;
                        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nrm = new Vector2(-dir.y, dir.x);
                        float u = Vector2.Dot(p, dir), v = Vector2.Dot(p, nrm);
                        if (u < 40f) continue;
                        float w = 9f + 15f * Mathf.Pow(Mathf.Clamp01((u - 58f) / 58f), 2f);
                        float tip = 118f - Mathf.Abs(v) * 0.55f;
                        float d = Mathf.Max(Mathf.Abs(v) - w, u - tip);
                        float cov = Cov(d);
                        if (cov <= 0f) continue;
                        float bevel = Vector2.Dot(v > 0f ? nrm : -nrm, L);
                        float edge = Mathf.Clamp01(-d / 2.5f);
                        Color col = Color.Lerp(Ink, Shade(Iron, 1f + 0.45f * bevel * Mathf.Clamp01(Mathf.Abs(v) / w)), edge);
                        if (Mathf.Abs(v) < 2f && u > 62f) col = Shade(col, 0.6f);   // sulco no meio do braço
                        Over(px, i, col, cov);
                        // orbe vermelho na ponta do braço
                        Vector2 orb = dir * 104f;
                        float od = (p - orb).magnitude - 7f;
                        if (od < 1f)
                        {
                            Vector2 q = (p - orb) / 7f;
                            float lit = Mathf.Clamp01(0.55f + 0.5f * Vector2.Dot(q, L));
                            Color oc = Color.Lerp(new Color(0.35f, 0f, 0.02f), new Color(1f, 0.2f, 0.2f), lit);
                            if ((q - new Vector2(-0.35f, 0.4f)).sqrMagnitude < 0.08f) oc = Color.Lerp(oc, Color.white, 0.8f);
                            Over(px, i, oc, Cov(od));
                        }
                    }

                    // anel de ferro com bisel, filetes de bronze e rebites
                    {
                        float d = Mathf.Max(r - 80f, 58f - r);
                        float cov = Cov(d);
                        if (cov > 0f)
                        {
                            Vector2 n = r > 0.01f ? p / r : Vector2.up;
                            float face = r > 69f ? 1f : -1f;
                            float lit = Vector2.Dot(n * face, L);
                            Color col = Shade(Iron, 0.85f + 0.55f * lit);
                            if (Mathf.Abs(r - 60f) < 1.4f || Mathf.Abs(r - 78f) < 1.4f) col = Shade(Bronze, 1f + 0.3f * lit);
                            if (Mathf.Abs(d) < 1f) col = Ink;
                            for (int k = 0; k < 8; k++)
                            {
                                float ra = (22.5f + 45f * k) * Mathf.Deg2Rad;
                                Vector2 rv = new Vector2(Mathf.Cos(ra), Mathf.Sin(ra)) * 69f;
                                float rd = (p - rv).magnitude;
                                if (rd < 3.6f) col = Shade(Steel, 0.7f + 0.5f * Vector2.Dot((p - rv) / 3.6f, L));
                            }
                            Over(px, i, col, cov);
                        }
                    }

                    // fundo escuro dentro do anel
                    if (r < 59f) Over(px, i, Color.Lerp(new Color(0.1f, 0.03f, 0.035f), new Color(0.02f, 0.01f, 0.01f), r / 59f), Cov(r - 58.5f));
                }
            DrawGem(px, S, S, c0, c0 + 2f, 27f, 38f, true);
            return Make(px, S, S, "WRATH_GothicEmblem");
        }

        // =====================================================================
        // Barras
        // =====================================================================

        /// <summary>Tubo de metal 64×48: bisel claro em cima, filete de bronze, canal escuro no meio (as células ficam ali).</summary>
        static Sprite BuildRail()
        {
            const int W = 64, H = 48;
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = y / (float)(H - 1);
                    Color c;
                    if (y <= 1 || y >= H - 2) c = Ink;
                    else if (y == H - 4 || y == H - 5) c = Shade(Bronze, 1.1f);
                    else if (y >= 9 && y <= 38)
                    {
                        float inner = (y - 9) / 29f;
                        c = Color.Lerp(new Color(0.015f, 0.01f, 0.01f), new Color(0.06f, 0.04f, 0.045f), inner);
                        if (y == 38) c = Ink;
                        if (y == 9) c = Shade(Iron, 1.3f);
                    }
                    else c = Shade(Iron, 0.6f + 0.9f * v);
                    // pontas arredondadas com um rebite
                    float edgeX = Mathf.Min(x, W - 1 - x);
                    float cap = edgeX < 6f ? Mathf.Clamp01((edgeX + 0.5f) / 6f) : 1f;
                    float a = Mathf.Clamp01(Mathf.Sqrt(cap) * 1.4f);
                    if (edgeX < 1f) c = Ink;
                    px[y * W + x] = new Color(c.r, c.g, c.b, a);
                }
            return Make(px, W, H, "WRATH_GothicRail", new Vector4(20f, 0f, 20f, 0f));
        }

        /// <summary>Ponta de lâmina 96×48: colar de bronze à esquerda, aço claro em cima, escuro embaixo, filete vermelho.</summary>
        static Sprite BuildBlade()
        {
            const int W = 96, H = 48;
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float t = x / (float)(W - 1);
                    float top = Mathf.Lerp(42f, 27f, Mathf.Pow(t, 1.7f));
                    float bot = Mathf.Lerp(6f, 27f, Mathf.Pow(t, 0.65f));
                    float fy = y + 0.5f;
                    float d = Mathf.Max(fy - top, bot - fy);
                    float cov = Cov(d) * Cov(x - (W - 1.5f));
                    if (cov <= 0f) continue;
                    float k = Mathf.InverseLerp(bot, top, fy);
                    Color c = Color.Lerp(Shade(Steel, 0.42f), Steel, k * k);
                    if (Mathf.Abs(fy - Mathf.Lerp(24f, 27f, t)) < 0.9f && t < 0.8f) c = new Color(0.75f, 0.08f, 0.06f);   // filete vermelho
                    if (x < 12)
                    {
                        c = Shade(Bronze, 0.7f + 0.6f * k);
                        if ((new Vector2(x - 6f, fy - 24f)).sqrMagnitude < 9f) c = Shade(Steel, 1f);
                    }
                    if (d > -1.2f) c = Ink;
                    Over(px, y * W + x, c, cov);
                }
            return Make(px, W, H, "WRATH_GothicBlade");
        }

        /// <summary>Encaixe da célula: recesso escuro com sombra em cima e um fio claro embaixo.</summary>
        static Sprite BuildCellSlot()
        {
            const int S = 32;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool edge = x == 0 || y == 0 || x == S - 1 || y == S - 1;
                    float v = y / (float)(S - 1);
                    Color c = edge ? Ink : Color.Lerp(new Color(0.06f, 0.05f, 0.05f), new Color(0.01f, 0.01f, 0.01f), v);
                    if (y == 1 && !edge) c = new Color(0.32f, 0.3f, 0.3f);
                    px[y * S + x] = c;
                }
            return Make(px, S, S, "WRATH_GothicCellSlot", new Vector4(4f, 4f, 4f, 4f));
        }

        /// <summary>Preenchimento branco com brilho de vidro (faixa clara em cima): tinja com a cor da barra.</summary>
        static Sprite BuildCellFill()
        {
            const int S = 32;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float v = y / (float)(S - 1);
                    float k = v > 0.7f ? 1f : Mathf.Lerp(0.45f, 0.8f, v / 0.7f);
                    if (y == S - 2) k = 1.25f;
                    if (y == 0 || y == S - 1 || x == 0 || x == S - 1) k = 0.25f;
                    px[y * S + x] = new Color(Mathf.Clamp01(k), Mathf.Clamp01(k), Mathf.Clamp01(k), 1f);
                }
            return Make(px, S, S, "WRATH_GothicCellFill");
        }

        // =====================================================================
        // Garras, chama e gema
        // =====================================================================

        /// <summary>Garra 40×60: chifre curvo de ferro, aberto em cima (a chama acende ali) e pontudo embaixo.</summary>
        static Sprite BuildClaw()
        {
            const int W = 40, H = 60;
            var px = new Color[W * H];
            const int N = 32;
            var cl = new Vector2[N + 1];
            var cw = new float[N + 1];
            for (int s = 0; s <= N; s++)
            {
                float t = s / (float)N;
                cl[s] = new Vector2(13f + 15f * Mathf.Pow(t, 1.7f), 55f - 51f * t);
                cw[s] = 11f * Mathf.Pow(1f - t, 0.75f) + 0.6f;
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float best = 999f, bt = 0f;
                    for (int s = 0; s <= N; s++)
                    {
                        float d = (p - cl[s]).magnitude - cw[s];
                        if (d < best) { best = d; bt = s / (float)N; }
                    }
                    float cov = Cov(best);
                    if (cov <= 0f) continue;
                    float side = (p.x - Mathf.Lerp(13f, 28f, Mathf.Pow(bt, 1.7f)));
                    float k = side < 0f ? 1.25f : 0.75f;
                    Color c = Color.Lerp(Ink, Shade(Iron, k * (0.8f + 0.4f * (1f - bt))), Mathf.Clamp01(-best / 2.5f));
                    // boca escura em cima (a chama fica dentro)
                    float mouth = (p - new Vector2(13f, 50f)).magnitude;
                    if (mouth < 7f && bt < 0.3f) c = Color.Lerp(new Color(0.02f, 0.01f, 0.01f), c, Mathf.Clamp01(mouth - 5.5f));
                    Over(px, y * W + x, c, cov);
                }
            return Make(px, W, H, "WRATH_GothicClaw");
        }

        /// <summary>Chama em gota 24×36: miolo branco, borda colorida pela tinta (alfa macio).</summary>
        static Sprite BuildFlame()
        {
            const int W = 24, H = 36;
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = (x + 0.5f - 12f) / 10f, fy = (y + 0.5f - 12f) / 10f;
                    // gota: círculo embaixo que afina para cima
                    float w = fy < 0f ? 1f : Mathf.Max(0f, 1f - fy / 2.2f);
                    float d = fy < 0f ? Mathf.Sqrt(fx * fx + fy * fy) : Mathf.Abs(fx) / Mathf.Max(0.05f, w);
                    float a = Mathf.Clamp01(1.15f - d);
                    if (fy > 2.3f) a = 0f;
                    float core = Mathf.Clamp01(1f - d * 1.6f);
                    px[y * W + x] = new Color(1f, Mathf.Lerp(0.75f, 1f, core), Mathf.Lerp(0.55f, 1f, core), a * a);
                }
            return Make(px, W, H, "WRATH_GothicFlame");
        }

        static Sprite BuildGem()
        {
            const int W = 48, H = 64;
            var px = new Color[W * H];
            DrawGem(px, W, H, W * 0.5f, H * 0.5f, 16f, 24f, true);
            return Make(px, W, H, "WRATH_GothicGem");
        }

        // =====================================================================
        // Molduras dos menus
        // =====================================================================

        /// <summary>Moldura 96×96: ferro com bisel, filete de bronze por dentro, rebites nos cantos, miolo escuro.</summary>
        static Sprite BuildFrame()
        {
            const int S = 96;
            const float B = 12f;
            var px = new Color[S * S];
            Vector2 L = new Vector2(-0.6f, 0.8f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float ex = Mathf.Min(x + 0.5f, S - x - 0.5f), ey = Mathf.Min(y + 0.5f, S - y - 0.5f);
                    float e = Mathf.Min(ex, ey);
                    // cantos chanfrados
                    float cut = ex + ey - 9f;
                    if (cut < 0f) continue;
                    Color c;
                    if (e < 1.2f || cut < 1.2f) c = Ink;
                    else if (e < B)
                    {
                        // bisel: o lado que encara a luz clareia
                        Vector2 n = ex < ey ? new Vector2(x < S / 2 ? -1f : 1f, 0f) : new Vector2(0f, y < S / 2 ? -1f : 1f);
                        c = Shade(Iron, 0.85f + 0.55f * Vector2.Dot(n, L));
                        if (e > B - 3f && e < B - 1.6f) c = Shade(Bronze, 1.05f);
                        if (e >= B - 1.6f) c = Ink;
                    }
                    else c = new Color(0.05f, 0.025f, 0.03f, 0.93f);
                    // rebites nos cantos
                    foreach (var rv in new[] { new Vector2(8f, 8f), new Vector2(S - 8f, 8f), new Vector2(8f, S - 8f), new Vector2(S - 8f, S - 8f) })
                    {
                        float rd = (new Vector2(x + 0.5f, y + 0.5f) - rv).magnitude;
                        if (rd < 3.2f) c = Shade(Steel, 0.75f + 0.45f * Vector2.Dot((new Vector2(x + 0.5f, y + 0.5f) - rv) / 3.2f, L));
                    }
                    px[y * S + x] = c;
                }
            return Make(px, S, S, "WRATH_GothicFrame", new Vector4(20f, 20f, 20f, 20f));
        }

        // =====================================================================
        // Selo, disco e anel
        // =====================================================================

        /// <summary>Anel de ferro (r0..r1 em px) com bisel, filetes de bronze e 'rivets' rebites.</summary>
        static void IronRing(Color[] px, int S, float r0, float r1, int rivets)
        {
            Vector2 L = new Vector2(-0.6f, 0.8f);
            float c0 = S * 0.5f, mid = (r0 + r1) * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - c0, y + 0.5f - c0);
                    float r = p.magnitude;
                    float d = Mathf.Max(r - r1, r0 - r);
                    float cov = Cov(d);
                    if (cov <= 0f) continue;
                    Vector2 n = r > 0.01f ? p / r : Vector2.up;
                    float lit = Vector2.Dot(n * (r > mid ? 1f : -1f), L);
                    Color col = Shade(Iron, 0.85f + 0.55f * lit);
                    if (Mathf.Abs(r - (r0 + 2.5f)) < 1.3f || Mathf.Abs(r - (r1 - 2.5f)) < 1.3f) col = Shade(Bronze, 1f + 0.3f * lit);
                    if (Mathf.Abs(d) < 1f) col = Ink;
                    for (int k = 0; k < rivets; k++)
                    {
                        float ra = (180f / rivets + 360f * k / rivets) * Mathf.Deg2Rad;
                        Vector2 rv = new Vector2(Mathf.Cos(ra), Mathf.Sin(ra)) * mid;
                        if ((p - rv).magnitude < (r1 - r0) * 0.2f) col = Shade(Steel, 0.7f + 0.5f * Vector2.Dot((p - rv).normalized, L));
                    }
                    Over(px, y * S + x, col, cov);
                }
        }

        /// <summary>Selo 256×256: doze espinhos de ferro (alternando longos e curtos) e o anel; miolo transparente.</summary>
        static Sprite BuildSeal()
        {
            const int S = 256;
            var px = new Color[S * S];
            float c0 = S * 0.5f;
            Vector2 L = new Vector2(-0.6f, 0.8f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - c0, y + 0.5f - c0);
                    float r = p.magnitude, ang = Mathf.Atan2(p.y, p.x);
                    for (int k = 0; k < 12; k++)
                    {
                        float th = (k * 30f + 15f) * Mathf.Deg2Rad;
                        float len = k % 2 == 0 ? 124f : 108f;
                        float t = (r - 84f) / (len - 84f);
                        if (t < -0.1f || t > 1f) continue;
                        float da = WrapAngle(ang - th);
                        float w = 15f * (1f - Mathf.Clamp01(t)) + 0.5f;
                        float d = Mathf.Abs(da) * r - w;
                        float cov = Cov(d) * Cov(r - len);
                        if (cov <= 0f) continue;
                        float side = da > 0f ? 1.2f : 0.7f;
                        Color col = Color.Lerp(Ink, Shade(Iron, side * (0.9f + 0.3f * (1f - Mathf.Clamp01(t)))), Mathf.Clamp01(-d / 2.5f));
                        Over(px, y * S + x, col, cov);
                    }
                }
            IronRing(px, S, 70f, 94f, 8);
            return Make(px, S, S, "WRATH_GothicSeal");
        }

        /// <summary>Disco branco 128×128 com sombra suave na borda (tingido: miolo do selo).</summary>
        static Sprite BuildDisc()
        {
            const int S = 128;
            var px = new Color[S * S];
            float c0 = S * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float r = new Vector2(x + 0.5f - c0, y + 0.5f - c0).magnitude / c0;
                    float k = Mathf.Lerp(1f, 0.6f, Mathf.Clamp01((r - 0.55f) / 0.45f));
                    px[y * S + x] = new Color(k, k, k, Cov((r - 0.99f) * c0));
                }
            return Make(px, S, S, "WRATH_GothicDisc");
        }

        /// <summary>Anel 192×192 de ferro com rebites (o anel do QTE; tingir escurece o metal).</summary>
        static Sprite BuildRing()
        {
            const int S = 192;
            var px = new Color[S * S];
            IronRing(px, S, 78f, 95f, 12);
            return Make(px, S, S, "WRATH_GothicRing");
        }

        // =====================================================================
        // Barra do chefe (pixel art)
        // =====================================================================

        static readonly Color PxInk = new Color(0.06f, 0.03f, 0.04f);
        static readonly Color[] PxBone = { new Color(0.36f, 0.35f, 0.38f), new Color(0.56f, 0.55f, 0.57f), new Color(0.74f, 0.74f, 0.74f), new Color(0.88f, 0.88f, 0.86f) };
        static readonly Color[] PxHorn = { new Color(0.16f, 0.15f, 0.18f), new Color(0.27f, 0.26f, 0.29f), new Color(0.38f, 0.37f, 0.4f), new Color(0.5f, 0.49f, 0.52f) };
        static readonly Color[] PxRed =
        {
            new Color(0.25f, 0f, 0.03f), new Color(0.45f, 0.02f, 0.07f), new Color(0.7f, 0.05f, 0.12f),
            new Color(0.88f, 0.1f, 0.17f), new Color(0.98f, 0.24f, 0.3f), new Color(1f, 0.6f, 0.64f),
        };

        /// <summary>Degradê de vidro vermelho numa faixa y0..y1 (claro em cima, escuro embaixo).</summary>
        static Color GlassRow(int y, int y0, int y1)
        {
            float t = (y - y0) / (float)Mathf.Max(1, y1 - y0);
            if (t > 0.78f) return t < 0.92f ? PxRed[5] : PxRed[3];
            if (t > 0.55f) return PxRed[4];
            if (t > 0.3f) return PxRed[3];
            if (t > 0.12f) return PxRed[2];
            return PxRed[1];
        }

        static Color Bone(int y, float cy, float ry)
        {
            float t = (y - cy) / ry;
            return t > 0.3f ? PxBone[3] : t > -0.2f ? PxBone[2] : t > -0.6f ? PxBone[1] : PxBone[0];
        }

        static Sprite BuildBossFrame()
        {
            var c = new PixelCanvas(BossW, BossH);

            // chifre de carneiro enrolado em C em volta do crânio, com anéis; a ponta volta para a direita embaixo
            const float hx = 24f, hy = 26f;
            c.Stroke(t =>
            {
                float a = Mathf.Lerp(62f, 298f, t) * Mathf.Deg2Rad, r = Mathf.Lerp(15.5f, 10.5f, t);
                return new Vector2(hx + r * Mathf.Cos(a), hy + r * Mathf.Sin(a));
            }, 7.5f, 1.6f, (x, y, t) => Mathf.Repeat(t * 13f, 1f) < 0.22f ? PxHorn[3] : ((x - hx) * -0.5f + (y - hy) * 0.8f > 4f ? PxHorn[2] : PxHorn[1]), 90);

            // luva de vidro mais grossa entre o bulbo e o tubo
            for (int x = 58; x <= 100; x++)
            {
                int bulge = x >= 63 && x <= 95 ? 1 : 0;
                int y0 = 16 - bulge, y1 = 31 + bulge;
                for (int y = y0; y <= y1; y++) c.Set(x, y, GlassRow(y, y0, y1));
            }
            // gavinhas penduradas embaixo da luva
            c.Stroke(t => new Vector2(Mathf.Lerp(62f, 86f, t), 15f - 6f * Mathf.Sin(t * Mathf.PI)), 2f, 1f, (x, y, t) => PxHorn[1]);
            c.Stroke(t => new Vector2(Mathf.Lerp(78f, 99f, t), 15f - 4f * Mathf.Sin(t * Mathf.PI * 1.2f)), 2f, 1f, (x, y, t) => PxHorn[1]);
            // amarras: faixas diagonais escuras e um fio que serpenteia por cima delas
            for (int k = 0; k < 4; k++)
            {
                float x0 = 66f + k * 9.5f;
                c.Stroke(t => new Vector2(Mathf.Lerp(x0 + 4f, x0 - 3f, t), Mathf.Lerp(33f, 14.5f, t)), 2.2f, 2.2f, (x, y, t) => t < 0.35f ? PxHorn[2] : PxHorn[1]);
            }
            c.Stroke(t => new Vector2(Mathf.Lerp(56f, 99f, t), 24f + 6f * Mathf.Sin(t * Mathf.PI * 2.2f)), 2f, 2f,
                (x, y, t) => Mathf.Cos(t * Mathf.PI * 2.2f) > 0f ? PxHorn[2] : PxHorn[1], 120);

            // bulbo de vidro vermelho com reflexo
            Vector2 b = BossBulb;
            const float br = 9.6f;
            c.Ellipse(b.x, b.y, br, br, (x, y) =>
            {
                float nx = (x - b.x) / br, ny = (y - b.y) / br;
                float lit = Mathf.Clamp01(0.5f + 0.65f * (-0.55f * nx + 0.8f * ny));
                Color col = PxRed[Mathf.Min(5, (int)(lit * 5.99f))];
                if ((x - (b.x - 3.5f)) * (x - (b.x - 3.5f)) + (y - (b.y + 3.5f)) * (y - (b.y + 3.5f)) <= 2.6f) col = new Color(1f, 0.96f, 0.96f);
                return col;
            });
            // chifre de trás: espinho escuro que sai do crânio e cai por cima do bulbo
            c.Stroke(t => new Vector2(Mathf.Lerp(40f, 57f, t), 31f + 7f * Mathf.Sin(t * Mathf.PI * 0.75f)), 4.2f, 1.2f, (x, y, t) => t < 0.4f ? PxHorn[2] : PxHorn[1]);

            // crânio de carneiro de lado, olhando para a esquerda
            c.Ellipse(34f, 26f, 10f, 9f, (x, y) => Bone(y, 26f, 9f));
            c.Ellipse(24.5f, 24f, 7.5f, 5.6f, (x, y) => Bone(y, 24f, 5.6f));
            for (int x = 18; x <= 30; x++)
            {
                c.Set(x, 18, x % 2 == 1 ? PxBone[0] : PxBone[1]);
                c.Set(x, 19, x % 2 == 1 ? PxBone[1] : PxBone[2]);
            }
            for (int x = 19; x <= 29; x++) c.Set(x, 20, x % 2 == 0 ? PxInk : PxBone[1]);   // dentes
            Vector2 e = BossEye;
            c.Ellipse(e.x, e.y, 2.7f, 2.3f, (x, y) => PxInk);
            c.Set(29, 28, new Color(0.25f, 0.02f, 0.04f));
            c.Set(18, 25, PxInk); c.Set(19, 25, PxInk); c.Set(18, 24, PxInk);              // narina
            c.Set(38, 21, PxBone[0]); c.Set(39, 22, PxBone[0]); c.Set(39, 23, PxBone[0]); c.Set(40, 24, PxBone[0]);   // rachadura
            c.Set(34, 31, PxBone[3]); c.Set(35, 32, PxBone[3]);

            // tampa da ponta direita
            for (int x = 268; x < 284; x++)
                for (int y = 16; y < 32; y++)
                {
                    bool inside = x <= 276 || (x - 276) * (x - 276) + (y - 23.5f) * (y - 23.5f) <= 7.5f * 7.5f;
                    if (!inside) continue;
                    Color col = y > 27 ? PxHorn[2] : y > 20 ? PxHorn[1] : PxHorn[0];
                    if (x == 268 || x == 269) col = y > 24 ? PxHorn[3] : PxHorn[2];
                    if (x >= 273 && x <= 279 && y >= 19 && y <= 28 && (x - 276) * (x - 276) + (y - 23.5f) * (y - 23.5f) <= 4.2f * 4.2f) col = new Color(0.05f, 0f, 0.02f);
                    c.Set(x, y, col);
                }
            c.Outline(PxInk);

            // tubo: contorno em cima e embaixo; o miolo fica transparente (o líquido e o vidro aparecem por baixo)
            var tube = BossTube;
            for (int x = tube.xMin; x <= 268; x++)
            {
                c.Set(x, tube.yMax, PxInk);
                c.Set(x, tube.yMin - 1, PxInk);
                c.Set(x, tube.yMin - 2, new Color(0f, 0f, 0f, 0.35f));
                if (!((x < 110 || x > 255) && x % 3 == 0))
                {
                    c.Set(x, 26, new Color(1f, 0.86f, 0.88f, 0.55f));   // reflexo do vidro
                    c.Set(x, 27, new Color(1f, 0.75f, 0.8f, 0.25f));
                }
                c.Set(x, tube.yMin, new Color(0f, 0f, 0f, 0.3f));      // sombra embaixo
            }
            var tex = c.ToTexture("WRATH_BossFrame");
            return Sprite.Create(tex, new Rect(0, 0, BossW, BossH), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Coluna 1×10 do miolo do tubo: líquido vermelho com reflexo, ou vidro vazio escuro.</summary>
        static Sprite BuildBossColumn(bool liquid)
        {
            Color[] rows = liquid
                ? new[] { PxRed[0], PxRed[1], PxRed[2], PxRed[2], PxRed[3], PxRed[3], PxRed[4], PxRed[5], PxRed[4], PxRed[2] }
                : new[]
                {
                    new Color(0.08f, 0.02f, 0.03f), new Color(0.08f, 0.02f, 0.03f), new Color(0.08f, 0.02f, 0.03f), new Color(0.08f, 0.02f, 0.03f),
                    new Color(0.08f, 0.02f, 0.03f), new Color(0.08f, 0.02f, 0.03f), new Color(0.08f, 0.02f, 0.03f),
                    new Color(0.2f, 0.07f, 0.09f), new Color(0.12f, 0.03f, 0.05f), new Color(0.08f, 0.02f, 0.03f),
                };
            var tex = new Texture2D(1, rows.Length, TextureFormat.RGBA32, false) { name = liquid ? "WRATH_BossLiquid" : "WRATH_BossGlass", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(rows);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, 1, rows.Length), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Faixa vertical 16×64 de ferro com filete de bronze no meio (bordas da faixa dos menus).</summary>
        static Sprite BuildTrim()
        {
            const int W = 16, H = 64;
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1);
                    Color c = x == 0 || x == W - 1 ? Ink : Shade(Iron, 0.6f + 0.8f * (1f - Mathf.Abs(u - 0.35f) * 2f));
                    if (x == 7 || x == 8) c = Shade(Bronze, x == 7 ? 1.15f : 0.8f);
                    px[y * W + x] = c;
                }
            return Make(px, W, H, "WRATH_GothicTrim", new Vector4(0f, 8f, 0f, 8f));
        }
    }
}
