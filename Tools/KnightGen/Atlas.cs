using System;

// Cor RGBA (0-1, sRGB).
struct C
{
    public float R, G, B, A;
    public C(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }
    public static C H(uint h) => new C(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
    public static C L(C a, C b, float t) => new C(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
}

// Retângulo de UV a partir de pixels do atlas (y para baixo, como na imagem). At(s, t): s esquerda→direita, t topo→base.
struct Rc
{
    public float U0, U1, VT, VB;
    public Rc(int x0, int y0, int x1, int y1)
    {
        U0 = (x0 + 0.5f) / Atlas.S; U1 = (x1 - 0.5f) / Atlas.S;
        VT = 1f - (y0 + 0.5f) / Atlas.S; VB = 1f - (y1 - 0.5f) / Atlas.S;
    }
    public (float, float) At(float s, float t) => (U0 + (U1 - U0) * s, VT + (VB - VT) * t);
}

// Textura 256x256 em pixel art (estilo PS1: aço branco com luz "pintada", sujeira e sangue). Layout (pixels):
//   placa A 0,0-64,64 | placa B 64,0-128,64 | lâminas 128,0-192,64 | couro 192,0-256,32 | correia 192,32-256,48
//   latão/madeira/preto/aço escuro 192,48-256,64 | crânio do elmo 0,64-128,112 | viseira 0,112-128,144
//   topo do elmo 128,64-160,96 | luva 160,64-192,96 | bolsa 128,96-192,128 | peitoral 0,144-128,208 | saia de pano 192,64-256,192
static class Atlas
{
    public const int S = 256;
    public static readonly byte[] Px = new byte[S * S * 4];

    public static readonly Rc PlateA = new Rc(0, 0, 64, 64), PlateB = new Rc(64, 0, 128, 64), Lames = new Rc(128, 0, 192, 64),
        Leather = new Rc(192, 0, 256, 32), Strap = new Rc(192, 32, 256, 48), Brass = new Rc(192, 48, 208, 64), Wood = new Rc(208, 48, 224, 64),
        Black = new Rc(224, 48, 240, 64), DarkSteel = new Rc(240, 48, 256, 64), Skull = new Rc(0, 64, 128, 112), Visor = new Rc(0, 112, 128, 144),
        HelmTop = new Rc(128, 64, 160, 96), Glove = new Rc(160, 64, 192, 96), Satchel = new Rc(128, 96, 192, 128), SatchelSide = new Rc(192, 0, 224, 32),
        Breast = new Rc(0, 144, 128, 208), Skirt = new Rc(192, 64, 256, 192), Fur = new Rc(192, 192, 256, 256), Lames3 = new Rc(128, 0, 192, 38), VisorFront = new Rc(32, 112, 96, 144);

    static C H(uint h) => C.H(h);
    static readonly C[] SteelR = { H(0x16171A), H(0x2C2E33), H(0x4A4E55), H(0x70767E), H(0x989FA7), H(0xBFC5CB), H(0xDDE1E5), H(0xF4F6F7) };
    static readonly C[] LeatherR = { H(0x1C1209), H(0x311E0F), H(0x4A2E18), H(0x664023), H(0x84552F), H(0xA06B3C) };
    static readonly C[] ClothR = { H(0x2B251D), H(0x4A4237), H(0x716756), H(0x998E78), H(0xBDB298), H(0xD9D0B9) };
    static readonly C[] RedR = { H(0x260606), H(0x520F0E), H(0x7B1615), H(0xA22120), H(0xC43731) };
    static readonly C[] BrassR = { H(0x38290B), H(0x6A521F), H(0x987832), H(0xC4A24C), H(0xE9CF80) };
    static readonly C[] WoodR = { H(0x1D1109), H(0x372213), H(0x54351F) };
    static readonly C[] WoolR = { H(0x4A453D), H(0x7D776B), H(0xADA697), H(0xD3CEC2), H(0xEDEAE2), H(0xFAF8F2) };
    static readonly C Grime = H(0x3A3024), Blood = H(0x4E100C), BloodDark = H(0x2E0806);

    public static void Set(int x, int y, C c)
    {
        if ((uint)x >= S || (uint)y >= S) return;
        int i = (y * S + x) * 4;
        Px[i] = B(c.R); Px[i + 1] = B(c.G); Px[i + 2] = B(c.B); Px[i + 3] = B(c.A);
    }
    static byte B(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);
    public static C Get(int x, int y) { int i = (y * S + x) * 4; return new C(Px[i] / 255f, Px[i + 1] / 255f, Px[i + 2] / 255f, Px[i + 3] / 255f); }
    static C Shade(C c, float a) => a >= 0 ? C.L(c, new C(1, 1, 1, c.A), a) : C.L(c, new C(0, 0, 0, c.A), -a);
    static void ShadeAt(int x, int y, float a) { if ((uint)x < S && (uint)y < S) Set(x, y, Shade(Get(x, y), a)); }
    static void Fill(int x0, int y0, int w, int h, Func<int, int, C> f) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Set(x0 + x, y0 + y, f(x, y)); }

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }
    static float Noise(float x, float y, int s)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }

    static readonly float[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    static C Ramp(C[] ramp, float l, int x, int y, float dither = 0.8f)
    {
        float d = ((Bayer[((y & 3) << 2) | (x & 3)] + 0.5f) / 16f - 0.5f) * dither;
        int i = (int)MathF.Floor(Math.Clamp(l, 0f, 0.9999f) * ramp.Length + d);
        return ramp[Math.Clamp(i, 0, ramp.Length - 1)];
    }

    // Cruz do Éden: cruz latina com botões (trevo) nas pontas.
    static bool CrossIn(float x, float y, float cx, float top, float bottom, float armY, float armHalf, float bar, float bud)
    {
        if (MathF.Abs(x - cx) <= bar && y >= top && y <= bottom) return true;
        if (MathF.Abs(y - armY) <= bar && MathF.Abs(x - cx) <= armHalf) return true;
        bool Circle(float px, float py, float r) => (x - px) * (x - px) + (y - py) * (y - py) <= r * r;
        bool Bud(float ex, float ey, float ux, float uy)
        {
            float px = -uy, py = ux;
            return Circle(ex + ux * bud * 0.9f, ey + uy * bud * 0.9f, bud) ||
                   Circle(ex + px * bud * 1.15f - ux * bud * 0.15f, ey + py * bud * 1.15f - uy * bud * 0.15f, bud * 0.85f) ||
                   Circle(ex - px * bud * 1.15f - ux * bud * 0.15f, ey - py * bud * 1.15f - uy * bud * 0.15f, bud * 0.85f);
        }
        return Bud(cx, top, 0, -1) || Bud(cx, bottom, 0, 1) || Bud(cx - armHalf, armY, -1, 0) || Bud(cx + armHalf, armY, 1, 0);
    }
    static int CrossMask(int x, int y, Func<float, float, bool> inside)
    {
        if (inside(x + 0.5f, y + 0.5f)) return 1;
        for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (inside(x + dx + 0.5f, y + dy + 0.5f)) return 2;
        return 0;
    }

    // Placa de aço branco com luz pintada: brilho na borda de cima, corpo escurecendo, lábio escuro embaixo (por faixa).
    static void Plate(int x0, int y0, int w, int h, int seed, int bands = 1, float bias = 0f)
    {
        float bh = h / (float)bands;
        Fill(x0, y0, w, h, (x, y) =>
        {
            float fy = (y % bh) / bh;
            float l = 0.76f - 0.46f * fy * fy;
            if (fy < 1.5f / bh) l += 0.16f;
            if (fy > 1f - 1.5f / bh) l = 0.16f;
            l += bias + 0.12f * (Noise(x / 5f, y / 5f, seed) - 0.5f) + 0.05f * (Noise(x / 1.6f, y / 1.6f, seed + 3) - 0.5f);
            var c = Ramp(SteelR, l, x, y, 0.85f);
            float dirt = Noise(x / 8f, y / 8f, seed + 7) * 0.7f + fy * 0.45f;
            if (dirt > 0.7f) c = C.L(c, Grime, Math.Min(0.8f, (dirt - 0.7f) * 2.4f));
            return c;
        });
        Drips(x0, y0, w, h, seed, bh);
        Wear(x0, y0, w, h, seed, w * h / 110);
        Splatter(x0, y0, w, h, seed, w * h / 1600);
    }

    // escorridos de sujeira (às vezes sangue) descendo da borda de cima de cada faixa
    static void Drips(int x0, int y0, int w, int h, int seed, float bh)
    {
        var r = new Random(seed * 7 + 11);
        int n = w * h / 160;
        for (int i = 0; i < n; i++)
        {
            int x = r.Next(w), top = (int)(MathF.Floor(r.Next(h) / bh) * bh) + 1 + r.Next(2), len = 3 + r.Next((int)MathF.Max(4f, bh * 0.8f));
            var col = r.Next(5) == 0 ? Blood : Grime; float k = 0.45f + 0.3f * (float)r.NextDouble();
            for (int j = 0; j < len && top + j < h; j++)
            {
                float a = k * (1f - j / (float)len);
                Set(x0 + x, y0 + top + j, C.L(Get(x0 + x, y0 + top + j), col, a));
                if (j < len / 2 && x + 1 < w) Set(x0 + x + 1, y0 + top + j, C.L(Get(x0 + x + 1, y0 + top + j), col, a * 0.5f));
            }
        }
    }

    static void Wear(int x0, int y0, int w, int h, int seed, int n)
    {
        var r = new Random(seed * 31 + 7);
        for (int i = 0; i < n; i++)
        {
            int x = r.Next(w), y = r.Next(h), k = r.Next(12);
            if (k < 7)
            {
                int len = 2 + r.Next(5), dx = r.Next(2) * 2 - 1, slope = r.Next(3);
                for (int j = 0; j < len; j++)
                {
                    int px = x + j * dx, py = y + (slope == 0 ? 0 : j / (slope + 1));
                    if (px < 0 || px >= w || py < 0 || py >= h) break;
                    ShadeAt(x0 + px, y0 + py, -0.28f);
                    if (py > 0) ShadeAt(x0 + px, y0 + py - 1, 0.18f);
                }
            }
            else if (k < 11)
            {
                int rad = 1 + r.Next(2);
                for (int yy = -rad; yy <= rad; yy++)
                    for (int xx = -rad; xx <= rad; xx++)
                    {
                        if (xx * xx + yy * yy > rad * rad) continue;
                        int px = x + xx, py = y + yy;
                        if (px < 0 || px >= w || py < 0 || py >= h) continue;
                        ShadeAt(x0 + px, y0 + py, xx + yy < 0 ? -0.32f : 0.12f);
                    }
            }
            else
            {
                for (int j = 0; j < 5; j++)
                {
                    int px = x + r.Next(3) - 1, py = y + r.Next(3) - 1;
                    if (px < 0 || px >= w || py < 0 || py >= h) continue;
                    Set(x0 + px, y0 + py, C.L(Get(x0 + px, y0 + py), H(0x6B3F24), 0.6f));
                }
            }
        }
    }

    // respingos de sangue (manchas pequenas com gotas)
    static void Splatter(int x0, int y0, int w, int h, int seed, int n)
    {
        var r = new Random(seed * 17 + 3);
        for (int i = 0; i < n; i++)
        {
            int cx = r.Next(w), cy = r.Next(h), drops = 3 + r.Next(6);
            for (int j = 0; j < drops; j++)
            {
                int px = cx + r.Next(7) - 3, py = cy + r.Next(5) - 2 + (j > drops / 2 ? r.Next(4) : 0);
                if (px < 0 || px >= w || py < 0 || py >= h) continue;
                var c = Get(x0 + px, y0 + py);
                if (c.A == 0) continue;
                Set(x0 + px, y0 + py, C.L(c, r.Next(3) == 0 ? BloodDark : Blood, 0.8f));
            }
        }
    }

    static void Rivet(int x, int y) { ShadeAt(x, y, 0.5f); ShadeAt(x + 1, y + 1, -0.5f); ShadeAt(x + 1, y, 0.1f); ShadeAt(x, y + 1, -0.25f); }

    static void LeatherArea(int x0, int y0, int w, int h, int seed, float bias = 0f)
    {
        Fill(x0, y0, w, h, (x, y) =>
        {
            float l = 0.52f + bias + 0.22f * (Noise(x / 3f, y / 3f, seed) - 0.5f) + 0.12f * (Noise(x / 9f, y / 9f, seed + 1) - 0.5f) - 0.15f * (y / (float)h);
            var c = Ramp(LeatherR, l, x, y, 0.7f);
            if (Noise(x / 6f, y / 6f, seed + 2) > 0.74f) c = C.L(c, LeatherR[0], 0.35f);   // desgaste escuro
            return c;
        });
    }

    public static void PaintAll()
    {
        Plate(0, 0, 64, 64, 1, 1, 0.02f);
        Plate(64, 0, 64, 64, 2, 1, -0.02f);
        Plate(128, 0, 64, 64, 3, 5, 0f);
        for (int y = 6; y < 64; y += 13) for (int x = 4; x < 64; x += 10) Rivet(128 + x, y);

        LeatherArea(192, 0, 64, 32, 4);
        for (int x = 0; x < 64; x += 3) { Set(192 + x, 2, H(0x9A7B52)); Set(192 + x, 29, H(0x9A7B52)); }
        // correia: u = comprimento, costura nas duas bordas
        LeatherArea(192, 32, 64, 16, 5, 0.05f);
        for (int x = 0; x < 64; x++)
        {
            ShadeAt(192 + x, 32, -0.4f); ShadeAt(192 + x, 47, -0.45f);
            if (x % 3 == 0) { Set(192 + x, 34, H(0xA88B5E)); Set(192 + x, 45, H(0xA88B5E)); }
        }
        Fill(192, 48, 16, 16, (x, y) => Ramp(BrassR, 0.8f - y / 32f + 0.15f * (Noise(x / 3f, y / 3f, 6) - 0.5f), x, y));
        Fill(208, 48, 16, 16, (x, y) => Ramp(WoodR, 0.55f + 0.15f * MathF.Sin(x * 1.3f + Noise(x / 2f, y / 6f, 7) * 3f), x, y));
        Fill(224, 48, 16, 16, (x, y) => new C(0.02f, 0.02f, 0.025f));
        Fill(240, 48, 16, 16, (x, y) => SteelR[1]);

        // crânio do elmo (u: 0 costas, 0.25 direita, 0.5 frente, 0.75 esquerda); faixa preta atrás da fenda da viseira
        Plate(0, 64, 128, 48, 11, 1, 0.06f);
        for (int y = 0; y < 48; y++)
        {
            ShadeAt(64, 64 + y, 0.35f); ShadeAt(65, 64 + y, -0.3f);
            ShadeAt(0, 64 + y, 0.3f); ShadeAt(127, 64 + y, -0.25f);
        }
        for (int y = 14; y <= 19; y++) for (int x = 50; x <= 78; x++) Set(x, 64 + y, new C(0.02f, 0.02f, 0.02f));
        for (int x = 4; x < 128; x += 8) Rivet(x, 64 + 44);
        Rivet(31, 64 + 15); Rivet(32, 64 + 16); Rivet(95, 64 + 15); Rivet(96, 64 + 16);   // pinos da viseira

        // viseira: topo escuro (fenda dos olhos), quina do bico na frente, respiros em cruz do lado direito
        Plate(0, 112, 128, 32, 12, 1, 0.1f);
        for (int x = 30; x < 98; x++) { ShadeAt(x, 112, 0.45f); ShadeAt(x, 113, 0.2f); ShadeAt(x, 115, -0.25f); }
        for (int y = 2; y < 32; y++) { ShadeAt(64, 112 + y, 0.4f); ShadeAt(65, 112 + y, -0.35f); }
        void Hole(int x, int y)
        {
            for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++) Set(x + dx, 112 + y + dy, new C(0.02f, 0.02f, 0.02f));
            ShadeAt(x, 114 + y, 0.35f); ShadeAt(x + 1, 114 + y, 0.35f);
        }
        for (int y = 5; y <= 25; y += 4) Hole(46, y);                                  // respiros em cruz no lado direito
        foreach (int x in new[] { 34, 38, 42, 50, 54, 58 }) Hole(x, 13);
        for (int y = 17; y <= 25; y += 4) for (int x = 72; x <= 88; x += 4) Hole(x, y);   // grade de respiros no lado esquerdo

        // topo do elmo: crista de frente a trás (linha do meio)
        Plate(128, 64, 32, 32, 13, 1, 0.1f);
        for (int x = 0; x < 32; x++) { ShadeAt(128 + x, 64 + 15, 0.35f); ShadeAt(128 + x, 64 + 16, 0.2f); ShadeAt(128 + x, 64 + 17, -0.35f); }

        // luva de couro: dedos com vincos
        LeatherArea(160, 64, 32, 32, 14, 0.04f);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            if (x % 8 == 0) ShadeAt(160 + x, 64 + y, -0.35f);
            if (y % 10 == 9) ShadeAt(160 + x, 64 + y, -0.3f);
            if (y % 10 == 0) ShadeAt(160 + x, 64 + y, 0.15f);
        }

        // bolsa de relíquias: aba com borda e a cruz do Éden em latão
        LeatherArea(128, 96, 64, 32, 15, 0.02f);
        for (int x = 0; x < 64; x++) { ShadeAt(128 + x, 96 + 17, 0.18f); ShadeAt(128 + x, 96 + 18, -0.5f); ShadeAt(128 + x, 96 + 19, -0.3f); }
        Func<float, float, bool> relic = (px, py) => CrossIn(px, py, 32, 3, 15, 7.5f, 7, 1.4f, 1.4f);
        for (int y = 0; y < 18; y++) for (int x = 0; x < 64; x++)
        {
            int m = CrossMask(x, y, relic);
            if (m == 1) Set(128 + x, 96 + y, Ramp(BrassR, 0.85f - y / 30f, x, y));
            else if (m == 2) ShadeAt(128 + x, 96 + y, -0.4f);
        }
        Fill(128 + 29, 96 + 19, 6, 11, (x, y) => Ramp(LeatherR, 0.4f, x, y));
        Fill(128 + 29, 96 + 24, 6, 3, (x, y) => Ramp(BrassR, 0.8f, x, y));

        // peitoral (u: 0 costas, 0.5 frente): brilho no centro, quina, placa de baixo em V, cruz do Éden pequena em vermelho
        Plate(0, 144, 128, 64, 21, 1, 0.04f);
        Func<float, float, bool> eden = (px, py) => CrossIn(px, py, 64, 7, 29, 14, 8, 2.0f, 1.9f);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 128; x++)
            {
                int px = x, py = 144 + y;
                float side = MathF.Abs(x - 64) / 32f;
                if (x > 32 && x < 96) ShadeAt(px, py, 0.16f * (1f - side * side));
                else ShadeAt(px, py, -0.12f);
                if (x == 64) ShadeAt(px, py, 0.3f);
                if (x == 65) ShadeAt(px, py, -0.2f);
                float vLine = 36 + MathF.Abs(x - 64) * 0.55f;   // borda da placa de baixo (V apontando para cima)
                if (x > 26 && x < 102)
                {
                    if (MathF.Abs(y - vLine) < 0.6f) ShadeAt(px, py, -0.6f);
                    else if (y > vLine && y < vLine + 2) ShadeAt(px, py, 0.3f);
                }
                int m = CrossMask(x, y, eden);
                if (m == 1) Set(px, py, Ramp(RedR, 0.72f - y / 80f, x, y, 0.6f));
                else if (m == 2) Set(px, py, C.L(RedR[0], Get(px, py), 0.2f));
            }
        for (int x = 0; x < 128; x++) { ShadeAt(x, 144, 0.3f); ShadeAt(x, 207, -0.5f); ShadeAt(x, 206, -0.3f); }

        // saia de pano sujo, rasgada em tiras na barra
        var rnd = new Random(31);
        var edge = new int[64];
        for (int x = 0; x < 64; x++) edge[x] = 118 - (int)(14 * Noise(x / 2f, 0.5f, 33));
        for (int t = 0; t < 7; t++)
        {
            int cx = 2 + rnd.Next(60), depth = 14 + rnd.Next(26), half = 1 + rnd.Next(2);
            for (int x = cx - half; x <= cx + half; x++)
                if (x >= 0 && x < 64) edge[x] = Math.Min(edge[x], 122 - (int)(depth * (1f - MathF.Abs(x - cx) / (half + 1f))));
        }
        Fill(192, 64, 64, 128, (x, y) =>
        {
            float fold = 0.08f * MathF.Sin(x * 0.6f + 2f * Noise(x / 8f, y / 20f, 34));
            float grime = 0.45f * MathF.Max(0f, (y / 128f - 0.35f) / 0.65f) + 0.14f * (Noise(x / 6f, y / 6f, 35) - 0.5f);
            var c = Ramp(ClothR, 0.82f + fold - grime + 0.05f * (Noise(x / 1.7f, y / 1.7f, 36) - 0.5f), x, y, 0.7f);
            if (y >= edge[x] - 3) c = C.L(c, ClothR[0], 0.5f);
            c.A = y > edge[x] ? 0f : 1f;
            return c;
        });
        Splatter(192, 64, 64, 128, 37, 14);

        // pele de carneiro: lã branca em cachos, um pouco suja
        Fill(192, 192, 64, 64, (x, y) =>
        {
            float curl = Noise(x / 2.2f, y / 2.2f, 41) * 0.6f + Noise(x / 5f, y / 5f, 42) * 0.4f;
            var c = Ramp(WoolR, 0.22f + curl * 0.95f - 0.1f * (y / 64f), x, y, 0.6f);
            if (Noise(x / 9f, y / 9f, 43) > 0.74f) c = C.L(c, Grime, 0.35f);
            return c;
        });
        Splatter(192, 192, 64, 64, 44, 3);
    }
}
