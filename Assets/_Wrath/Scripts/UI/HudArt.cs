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
    /// Arte da HUD gerada por código: ícones das armas (silhueta do modelo 3D vista de lado, estilo ULTRAKILL).
    /// (As molduras pixeladas antigas da barra do chefe saíram: a barra agora segue o estilo inclinado da HUD.)
    /// </summary>
    public static class HudArt
    {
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
