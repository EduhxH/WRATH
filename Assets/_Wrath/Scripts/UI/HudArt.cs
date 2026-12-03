using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wrath.Core;
using Wrath.Weapons;

namespace Wrath.UI
{
    /// <summary>Tela de pixels para desenhar arte pixelada por código (molduras, ornamentos).</summary>
    public class PixelCanvas
    {
        public readonly int W, H;
        readonly Color[] px;
        readonly bool[] filled;

        public PixelCanvas(int w, int h)
        {
            W = w; H = h;
            px = new Color[w * h];
            filled = new bool[w * h];
        }

        public bool Filled(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && filled[y * W + x];

        public void Set(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            px[y * W + x] = c;
            filled[y * W + x] = true;
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Func<int, int, Color> col)
        {
            for (int y = Mathf.FloorToInt(cy - ry); y <= Mathf.CeilToInt(cy + ry); y++)
                for (int x = Mathf.FloorToInt(cx - rx); x <= Mathf.CeilToInt(cx + rx); x++)
                {
                    float dx = (x - cx) / rx, dy = (y - cy) / ry;
                    if (dx * dx + dy * dy <= 1f) Set(x, y, col(x, y));
                }
        }

        public void Rect(int x0, int y0, int x1, int y1, Func<int, int, Color> col)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) Set(x, y, col(x, y));
        }

        /// <summary>Traço grosso ao longo de uma curva (t 0..1), espessura que afina.</summary>
        public void Stroke(Func<float, Vector2> curve, float thick0, float thick1, Func<int, int, float, Color> col, int samples = 40)
        {
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector2 p = curve(t);
                float r = Mathf.Lerp(thick0, thick1, t) * 0.5f;
                for (int y = Mathf.FloorToInt(p.y - r); y <= Mathf.CeilToInt(p.y + r); y++)
                    for (int x = Mathf.FloorToInt(p.x - r); x <= Mathf.CeilToInt(p.x + r); x++)
                        if ((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y) <= r * r + 0.25f) Set(x, y, col(x, y, t));
            }
        }

        /// <summary>Contorno de 1 px em volta de tudo que foi desenhado.</summary>
        public void Outline(Color c)
        {
            var add = new List<int>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (!filled[y * W + x] && (Filled(x - 1, y) || Filled(x + 1, y) || Filled(x, y - 1) || Filled(x, y + 1))) add.Add(y * W + x);
            foreach (int i in add) { px[i] = c; filled[i] = true; }
        }

        public Texture2D ToTexture(string name)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }
    }

    /// <summary>
    /// Arte da HUD gerada por código: molduras pixeladas da barra do chefe (fase 1 sagrada, fase 2 caveiras com chifres)
    /// e ícones das armas (silhueta do modelo 3D vista de lado, estilo ULTRAKILL).
    /// </summary>
    public static class HudArt
    {
        // geometria da moldura (pixels de arte)
        public const int FrameW = 320, FrameH = 58;
        public static readonly RectInt Interior = new RectInt(27, 19, 266, 12);   // onde a vida aparece

        struct Pal { public Color o, d, m, l, accent, bd, bm, bl; }

        static readonly Pal Holy = new Pal
        {
            o = new Color(0.09f, 0.07f, 0.07f), d = new Color(0.42f, 0.38f, 0.36f), m = new Color(0.66f, 0.62f, 0.58f), l = new Color(0.9f, 0.87f, 0.82f),
            accent = new Color(0.95f, 0.7f, 0.32f), bd = new Color(0.5f, 0.46f, 0.42f), bm = new Color(0.74f, 0.7f, 0.64f), bl = new Color(0.95f, 0.93f, 0.88f),
        };

        static readonly Pal Fallen = new Pal
        {
            o = new Color(0.04f, 0.015f, 0.02f), d = new Color(0.2f, 0.16f, 0.18f), m = new Color(0.36f, 0.32f, 0.34f), l = new Color(0.56f, 0.52f, 0.54f),
            accent = new Color(1f, 0.16f, 0.08f), bd = new Color(0.3f, 0.27f, 0.25f), bm = new Color(0.52f, 0.48f, 0.44f), bl = new Color(0.74f, 0.7f, 0.64f),
        };

        static Sprite holyFrame, fallenFrame, fillSprite;

        /// <summary>Escurece a cor mantendo o alfa em 1 (Color * float também mexeria no alfa).</summary>
        static Color K(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { holyFrame = fallenFrame = fillSprite = null; }

        public static Sprite BossFrame(bool fallen)
        {
            if (fallen) { if (fallenFrame == null) fallenFrame = BuildFrame(true); return fallenFrame; }
            if (holyFrame == null) holyFrame = BuildFrame(false);
            return holyFrame;
        }

        /// <summary>Onde ficam os olhos das caveiras (fase 2) ou as gemas/auréola (fase 1), em pixels de arte.</summary>
        public static List<Vector2> GlowPoints(bool fallen)
        {
            int cx = FrameW / 2, yt = Interior.yMax;
            var pts = new List<Vector2>();
            if (fallen)
            {
                foreach (var c in new[] { new Vector2(13f, 25f), new Vector2(FrameW - 14f, 25f), new Vector2(cx, yt + 9f) })
                {
                    pts.Add(c + new Vector2(-3f, 1.5f));
                    pts.Add(c + new Vector2(4f, 1.5f));
                }
            }
            else
            {
                pts.Add(new Vector2(14.5f, 25.5f));
                pts.Add(new Vector2(FrameW - 14.5f, 25.5f));
                pts.Add(new Vector2(cx + 0.5f, yt + 14f));
            }
            return pts;
        }

        /// <summary>Degradê vertical vermelho pixelado para o preenchimento da vida.</summary>
        public static Sprite FillSprite
        {
            get
            {
                if (fillSprite != null) return fillSprite;
                var c = new PixelCanvas(1, 12);
                Color[] rows = {
                    new Color(0.35f, 0.02f, 0.03f), new Color(0.45f, 0.03f, 0.03f), new Color(0.55f, 0.04f, 0.04f), new Color(0.62f, 0.05f, 0.05f),
                    new Color(0.7f, 0.06f, 0.05f), new Color(0.76f, 0.07f, 0.06f), new Color(0.82f, 0.09f, 0.07f), new Color(0.88f, 0.12f, 0.08f),
                    new Color(0.94f, 0.2f, 0.12f), new Color(1f, 0.34f, 0.22f), new Color(1f, 0.55f, 0.42f), new Color(0.7f, 0.1f, 0.08f) };
                for (int y = 0; y < 12; y++) c.Set(0, y, rows[y]);
                var tex = c.ToTexture("WRATH_BossFill");
                fillSprite = Sprite.Create(tex, new Rect(0, 0, 1, 12), new Vector2(0.5f, 0.5f), 100f);
                return fillSprite;
            }
        }

        static Sprite BuildFrame(bool fallen)
        {
            var p = fallen ? Fallen : Holy;
            var c = new PixelCanvas(FrameW, FrameH);
            int x0 = Interior.xMin - 3, x1 = Interior.xMax + 2;
            int yb = Interior.yMin - 3, yt = Interior.yMax;

            // trilhos (3 linhas: escura, média, clara) e postes nas pontas
            Color Rail(int x, int y, int baseY) => y == baseY ? p.d : y == baseY + 1 ? p.m : p.l;
            c.Rect(x0, yb, x1, yb + 2, (x, y) => Rail(x, y, yb));
            c.Rect(x0, yt, x1, yt + 2, (x, y) => Rail(x, y, yt));
            c.Rect(x0, yb, x0 + 2, yt + 2, (x, y) => x == x0 ? p.d : x == x0 + 1 ? p.m : p.l);
            c.Rect(x1 - 2, yb, x1, yt + 2, (x, y) => x == x1 ? p.d : x == x1 - 1 ? p.m : p.l);

            // filigrana / espinhos ao longo dos trilhos
            int cx = FrameW / 2;
            for (int x = x0 + 12; x < x1 - 10; x += 13)
            {
                if (Mathf.Abs(x - cx) < 20) continue;
                if (fallen)
                {
                    c.Set(x, yt + 3, p.m); c.Set(x, yt + 4, p.l); c.Set(x + 1, yt + 5, p.l);           // espinho para cima
                    c.Set(x + 5, yt + 3, p.d); c.Set(x + 6, yt + 4, p.m); c.Set(x + 7, yt + 4, p.m); c.Set(x + 8, yt + 3, p.d);   // galho
                    c.Set(x + 3, yb - 1, p.m); c.Set(x + 3, yb - 2, p.d);                              // espinho para baixo
                }
                else
                {
                    c.Set(x, yt + 3, p.m); c.Set(x + 1, yt + 4, p.l); c.Set(x + 2, yt + 4, p.l); c.Set(x + 3, yt + 3, p.m);   // arco
                    c.Set(x + 7, yt + 3, p.l);
                    c.Set(x + 4, yb - 1, p.m); c.Set(x + 5, yb - 2, p.l);
                }
            }

            if (fallen)
            {
                Skull(c, 13, 25, p, true, false);
                Skull(c, FrameW - 14, 25, p, true, false);
                Skull(c, cx, yt + 9, p, true, true);
                // presa embaixo do centro
                c.Rect(cx - 1, yb - 4, cx + 1, yb - 1, (x, y) => p.m);
                c.Set(cx, yb - 5, p.l);
            }
            else
            {
                WingCap(c, 14, 25, -1, p);
                WingCap(c, FrameW - 15, 25, 1, p);
                Halo(c, cx, yt + 8, p);
                // gota de cristal embaixo do centro
                c.Rect(cx - 1, yb - 3, cx + 1, yb - 1, (x, y) => p.accent);
                c.Set(cx, yb - 4, p.accent);
            }
            c.Outline(p.o);

            var tex = c.ToTexture(fallen ? "WRATH_BossFrameFallen" : "WRATH_BossFrameHoly");
            return Sprite.Create(tex, new Rect(0, 0, FrameW, FrameH), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Caveira de frente com chifres curvos. big = a do centro (chifres maiores).</summary>
        static void Skull(PixelCanvas c, int cx, int cy, Pal p, bool glowEyes, bool big)
        {
            float hs = big ? 1.25f : 1f;
            for (int side = -1; side <= 1; side += 2)
            {
                int s = side;
                c.Stroke(t => new Vector2(cx + s * (5f + 8f * t * hs + 2f * t * t), cy + 5f + 9f * t * hs - 3f * t * t * t),
                    3.6f, 1f, (x, y, t) => (y > cy + 5f + 9f * t * hs - 3f * t * t * t) ? p.l : t < 0.5f ? p.d : p.m);
            }
            c.Ellipse(cx, cy + 2, 7.5f, 7f, (x, y) =>
            {
                float v = ((cx - x) * 0.45f + (y - cy) * 0.8f) / 7f;
                return v > 0.55f ? p.bl : v > -0.2f ? p.bm : p.bd;
            });
            c.Rect(cx - 5, cy - 7, cx + 5, cy - 3, (x, y) => y == cy - 3 ? p.bd : p.bm);
            for (int x = cx - 4; x <= cx + 4; x++) c.Set(x, cy - 5, (x - cx) % 2 == 0 ? p.bl : p.o);
            c.Ellipse(cx - 3.5f, cy + 1f, 2.3f, 2f, (x, y) => p.o);
            c.Ellipse(cx + 3.5f, cy + 1f, 2.3f, 2f, (x, y) => p.o);
            if (glowEyes)
            {
                c.Set(cx - 3, cy + 1, p.accent); c.Set(cx - 4, cy + 1, K(p.accent, 0.7f));
                c.Set(cx + 4, cy + 1, p.accent); c.Set(cx + 3, cy + 1, K(p.accent, 0.7f));
            }
            c.Set(cx, cy - 1, p.o); c.Set(cx - 1, cy - 2, p.o); c.Set(cx + 1, cy - 2, p.o);
        }

        /// <summary>Ponta da fase 1: losango de cristal com penas abrindo para fora.</summary>
        static void WingCap(PixelCanvas c, int cx, int cy, int dir, Pal p)
        {
            for (int i = 0; i < 4; i++)
            {
                float ang = (-50f + i * 33f) * Mathf.Deg2Rad;
                float len = 12f - Mathf.Abs(i - 1.5f) * 2f;
                int k = i;
                c.Stroke(t => new Vector2(cx + dir * (3f + Mathf.Cos(ang) * len * t), cy + Mathf.Sin(ang) * len * t), 3f, 1f,
                    (x, y, t) => t > 0.65f ? p.l : k % 2 == 0 ? p.m : p.d);
            }
            for (int y = -5; y <= 5; y++)
                for (int x = -5; x <= 5; x++)
                    if (Mathf.Abs(x) + Mathf.Abs(y) <= 5) c.Set(cx + x, cy + y, Mathf.Abs(x) + Mathf.Abs(y) <= 2 ? p.l : (x + y < 0 ? p.accent : K(p.accent, 0.75f)));
        }

        /// <summary>Centro da fase 1: auréola com asas.</summary>
        static void Halo(PixelCanvas c, int cx, int cy, Pal p)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    float ang = (15f + i * 22f) * Mathf.Deg2Rad;
                    float len = 16f - i * 2.5f;
                    int s = side, k = i;
                    c.Stroke(t => new Vector2(cx + s * (4f + Mathf.Cos(ang) * len * t), cy - 3f + Mathf.Sin(ang) * len * t * 0.8f), 3f, 1f,
                        (x, y, t) => t > 0.6f ? p.l : k % 2 == 0 ? p.m : p.d);
                }
            for (int a = 0; a < 64; a++)
            {
                float r = a / 64f * Mathf.PI * 2f;
                int x = Mathf.RoundToInt(cx + Mathf.Cos(r) * 8f), y = Mathf.RoundToInt(cy + 6f + Mathf.Sin(r) * 3f);
                c.Set(x, y, Mathf.Sin(r) > 0f ? p.accent : K(p.accent, 0.8f));
            }
            c.Rect(cx - 2, cy - 5, cx + 2, cy, (x, y) => p.l);
            c.Set(cx, cy - 6, p.accent);
            c.Set(cx, cy - 3, p.accent);
        }

        // =====================================================================
        // Ícones das armas
        // =====================================================================

        const int IconLayer = 31;

        /// <summary>
        /// Silhueta branca do modelo da arma vista de lado (cano para a direita), com fundo transparente.
        /// Copia só as malhas para longe do mapa, fotografa com uma câmera ortográfica e apaga tudo.
        /// </summary>
        public static Texture2D WeaponIcon(Weapon w, int width = 512, int height = 256)
        {
            if (w == null || w.model == null) return null;
            var rig = new GameObject("[WeaponIconRig]");
            rig.transform.position = new Vector3(0f, -3000f, 0f);
            var mat = WrathMaterials.Get(WrathMaterials.Flash);
            var tempMeshes = new List<Mesh>();
            Bounds bounds = default;
            bool any = false;

            foreach (var r in w.model.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr)
                {
                    mesh = new Mesh();
                    smr.BakeMesh(mesh);
                    tempMeshes.Add(mesh);
                }
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                if (mesh == null) continue;

                var go = new GameObject("Part") { layer = IconLayer };
                go.transform.SetParent(rig.transform, false);
                Matrix4x4 rel = w.model.worldToLocalMatrix * r.transform.localToWorldMatrix;
                go.transform.localPosition = rel.GetColumn(3);
                go.transform.localRotation = rel.rotation;
                go.transform.localScale = rel.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                if (!any) { bounds = mr.bounds; any = true; }
                else bounds.Encapsulate(mr.bounds);
            }
            if (!any) { UnityEngine.Object.DestroyImmediate(rig); return null; }

            var camGo = new GameObject("IconCam");
            camGo.transform.SetParent(rig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            float aspect = width / (float)height;
            cam.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.z / aspect) * 1.12f;
            cam.transform.position = bounds.center + Vector3.right * (bounds.extents.magnitude + 2f);
            cam.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = bounds.extents.magnitude * 2f + 5f;
            cam.cullingMask = 1 << IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.allowHDR = false;
            cam.allowMSAA = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "WRATH_Icon_" + w.weaponId };
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);

            // a silhueta é branca sobre preto: a luminância vira o alfa (funciona mesmo se o alfa do render se perder)
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                byte a = (byte)Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b));
                px[i] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.filterMode = FilterMode.Point;
            tex.Apply(false, false);

            UnityEngine.Object.DestroyImmediate(rig);
            foreach (var m in tempMeshes) UnityEngine.Object.DestroyImmediate(m);
            return tex;
        }
    }
}
