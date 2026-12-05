using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Epilogue
{
    /// <summary>
    /// Lens flare de jogo do começo dos anos 2000 (referência 4): brilho grande do sol, núcleo, risco anamórfico,
    /// raios girando, halo de arco-íris e fantasmas hexagonais ao longo da linha sol → centro da tela → lado oposto.
    /// Quads aditivos presos à câmera, numa malha só (um draw call), com a textura gerada em código (atlas 2x2).
    ///
    /// Some atrás do relevo, dos troncos, das pedras e da cerca (raios no disco do sol) e passa pelas copas
    /// (esferas porosas do ValleyBuilder): por entre as folhas o sol pisca com a brisa.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class RetroLensFlare : MonoBehaviour
    {
        [Tooltip("Força geral do efeito.")]
        public float intensity = 1f;
        [Tooltip("Quão rápido o flare aparece/some quando o sol é tapado.")]
        public float occlusionSpeed = 9f;
        [Tooltip("Quanto uma copa tapa o sol (1 = folhagem fechada).")]
        [Range(0f, 1f)] public float leafDensity = 0.86f;

        /// <summary>Multiplicador para o diretor (o flare entra junto com o acordar).</summary>
        public float Fade { get; set; } = 1f;

        struct Element
        {
            public int cell;        // 0 brilho, 1 hexágono, 2 anel arco-íris, 3 raios
            public float t;         // 0 = no sol, 1 = no centro da tela, 2 = espelhado
            public float size;      // fração da altura da tela
            public float aspect;    // largura / altura
            public Color color;
            public bool spin;
        }

        static readonly Element[] Elements =
        {
            new Element { cell = 0, t = 0f, size = 0.95f, aspect = 1f, color = new Color(1f, 0.78f, 0.5f) * 0.55f },
            new Element { cell = 3, t = 0f, size = 0.6f, aspect = 1f, color = new Color(1f, 0.88f, 0.7f) * 0.4f, spin = true },
            new Element { cell = 0, t = 0f, size = 0.22f, aspect = 1f, color = new Color(1f, 0.95f, 0.85f) * 1.3f },
            new Element { cell = 0, t = 0f, size = 0.05f, aspect = 40f, color = new Color(1f, 0.72f, 0.42f) * 0.55f },
            new Element { cell = 2, t = 0f, size = 0.85f, aspect = 1f, color = Color.white * 0.16f },
            new Element { cell = 1, t = 0.42f, size = 0.07f, aspect = 1f, color = new Color(0.6f, 1f, 0.55f) * 0.18f },
            new Element { cell = 0, t = 0.62f, size = 0.04f, aspect = 1f, color = new Color(1f, 0.6f, 0.3f) * 0.3f },
            new Element { cell = 1, t = 0.9f, size = 0.13f, aspect = 1f, color = new Color(0.7f, 0.55f, 1f) * 0.1f },
            new Element { cell = 2, t = 1.25f, size = 0.24f, aspect = 1f, color = Color.white * 0.08f },
            new Element { cell = 1, t = 1.5f, size = 0.06f, aspect = 1f, color = new Color(0.4f, 0.9f, 1f) * 0.2f },
            new Element { cell = 0, t = 1.8f, size = 0.18f, aspect = 1f, color = new Color(1f, 0.7f, 0.35f) * 0.12f },
            new Element { cell = 1, t = 2.15f, size = 0.09f, aspect = 1f, color = new Color(1f, 0.5f, 0.75f) * 0.14f },
        };

        Camera cam;
        ValleyBuilder valley;
        Transform ignoreRoot;
        Mesh mesh;
        MeshRenderer meshRenderer;
        Material material;
        Texture2D atlas;
        readonly Vector3[] verts = new Vector3[Elements.Length * 4];
        readonly Color[] colors = new Color[Elements.Length * 4];
        readonly RaycastHit[] hits = new RaycastHit[8];
        float occlusion = 1f;

        /// <summary>Cria o flare como filho da câmera. ignoreRoot = o jogador (os raios não batem nele).</summary>
        public static RetroLensFlare Attach(Camera cam, ValleyBuilder valley, Transform ignoreRoot)
        {
            var go = new GameObject("RetroLensFlare");
            go.transform.SetParent(cam.transform, false);
            var f = go.AddComponent<RetroLensFlare>();
            f.cam = cam;
            f.valley = valley;
            f.ignoreRoot = ignoreRoot;
            f.Init();
            return f;
        }

        void Init()
        {
            atlas = MakeAtlas();
            material = WrathMaterials.Particles(Color.white, atlas, false);
            WrathMaterials.MakeTransparent(material, true);
            material.name = "Epilogue_LensFlare";
            material.renderQueue = 3500;

            mesh = new Mesh { name = "Epilogue_LensFlare" };
            mesh.MarkDynamic();
            var uvs = new Vector2[verts.Length];
            var tris = new int[Elements.Length * 6];
            for (int i = 0; i < Elements.Length; i++)
            {
                int c = Elements[i].cell;
                float u0 = (c % 2) * 0.5f + 0.004f, v0 = (c / 2) * 0.5f + 0.004f, u1 = u0 + 0.492f, v1 = v0 + 0.492f;
                uvs[i * 4] = new Vector2(u0, v0);
                uvs[i * 4 + 1] = new Vector2(u0, v1);
                uvs[i * 4 + 2] = new Vector2(u1, v1);
                uvs[i * 4 + 3] = new Vector2(u1, v0);
                tris[i * 6] = i * 4;
                tris[i * 6 + 1] = i * 4 + 1;
                tris[i * 6 + 2] = i * 4 + 2;
                tris[i * 6 + 3] = i * 4;
                tris[i * 6 + 4] = i * 4 + 2;
                tris[i * 6 + 5] = i * 4 + 3;
            }
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.forward, Vector3.one * 20f);

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshRenderer.enabled = false;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
            if (atlas != null) Destroy(atlas);
        }

        void LateUpdate()
        {
            if (cam == null || meshRenderer == null) return;
            Transform ct = cam.transform;
            Vector3 sun = valley != null ? valley.SunDirection : Vector3.forward;

            Vector3 vp = cam.WorldToViewportPoint(ct.position + sun * 1000f);
            Vector2 s = new Vector2(vp.x * 2f - 1f, vp.y * 2f - 1f);
            float edge = 1f - Smooth(0.9f, 1.35f, Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)));
            float facing = Smooth(0.25f, 0.85f, Vector3.Dot(ct.forward, sun));
            float target = vp.z > 0f ? edge * facing : 0f;
            float occ = target > 0.001f ? Occlusion(ct.position, sun) : 1f;
            occlusion = Mathf.Lerp(occlusion, occ, 1f - Mathf.Exp(-occlusionSpeed * Time.unscaledDeltaTime));
            float k = target * (1f - occlusion) * intensity * Mathf.Clamp01(Fade);
            meshRenderer.enabled = k > 0.002f;
            if (!meshRenderer.enabled) return;

            // quads num plano logo à frente do olho, em coordenadas da tela
            float d = Mathf.Max(cam.nearClipPlane * 5f, 0.05f);
            float halfH = d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * cam.aspect;
            float spin = Mathf.Atan2(s.y, s.x) + (ct.eulerAngles.y * 0.5f) * Mathf.Deg2Rad;
            for (int i = 0; i < Elements.Length; i++)
            {
                var e = Elements[i];
                Vector2 p = s * (1f - e.t);
                Vector3 center = new Vector3(p.x * halfW, p.y * halfH, d);
                float hy = e.size * halfH, hx = hy * e.aspect;
                Vector3 ax = new Vector3(hx, 0f, 0f), ay = new Vector3(0f, hy, 0f);
                if (e.spin)
                {
                    float cs = Mathf.Cos(spin), sn = Mathf.Sin(spin);
                    ax = new Vector3(cs * hx, sn * hx, 0f);
                    ay = new Vector3(-sn * hy, cs * hy, 0f);
                }
                verts[i * 4] = center - ax - ay;
                verts[i * 4 + 1] = center - ax + ay;
                verts[i * 4 + 2] = center + ax + ay;
                verts[i * 4 + 3] = center + ax - ay;
                // fantasmas mais fortes com o sol perto do meio da tela
                float ghost = e.t > 0f ? Mathf.Lerp(0.55f, 1f, 1f - Mathf.Clamp01(s.magnitude)) : 1f;
                Color c = e.color * ghost;          // aditivo: rgb x alfa (o alfa leva a força)
                c.a = Mathf.Clamp01(k * ghost);
                colors[i * 4] = colors[i * 4 + 1] = colors[i * 4 + 2] = colors[i * 4 + 3] = c;
            }
            mesh.vertices = verts;
            mesh.colors = colors;
        }

        /// <summary>0 = sol limpo, 1 = tapado. Raios no disco do sol (relevo, troncos, pedras, cerca) + copas porosas.</summary>
        float Occlusion(Vector3 eye, Vector3 dir)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right);
            const float Spread = 0.012f;
            float solid = 0f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 r = dir;
                if (i == 1) r += right * Spread;
                else if (i == 2) r -= right * Spread;
                else if (i == 3) r += up * Spread;
                else if (i == 4) r -= up * Spread;
                if (Blocked(eye, r.normalized)) solid += i == 0 ? 0.4f : 0.15f;
            }

            float leaves = 0f;
            if (valley != null)
            {
                var list = valley.Canopies;
                float time = Time.time;
                for (int i = 0; i < list.Count; i++)
                {
                    Vector4 c = list[i];
                    Vector3 oc = new Vector3(c.x, c.y, c.z) - eye;
                    float t = Vector3.Dot(oc, dir);
                    if (t <= 0f) continue;
                    float d2 = oc.sqrMagnitude - t * t;
                    if (d2 >= c.w * c.w) continue;
                    float cover = Smooth(c.w, c.w * 0.55f, Mathf.Sqrt(d2));
                    // frestas entre as folhas: o sol pisca com a brisa
                    float flicker = 0.5f + 0.5f * Mathf.Sin(time * 2.3f + i * 1.7f) * Mathf.Sin(time * 3.7f + i * 0.9f);
                    cover *= leafDensity * Mathf.Lerp(0.82f, 1f, flicker);
                    leaves = 1f - (1f - leaves) * (1f - cover);
                }
            }
            return Mathf.Clamp01(1f - (1f - Mathf.Clamp01(solid)) * (1f - leaves));
        }

        bool Blocked(Vector3 eye, Vector3 dir)
        {
            int n = Physics.RaycastNonAlloc(eye, dir, hits, 1500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (ignoreRoot == null || !hits[i].transform.IsChildOf(ignoreRoot)) return true;
            return false;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // =====================================================================
        // Atlas 2x2: brilho, hexágono, anel arco-íris, raios
        // =====================================================================

        static Texture2D MakeAtlas()
        {
            const int S = 256, H = S / 2;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true)
            {
                name = "Epilogue_LensFlareAtlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int cell = (x / H) + (y / H) * 2;
                    float u = ((x % H) + 0.5f) / H * 2f - 1f, v = ((y % H) + 0.5f) / H * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    Color c;
                    switch (cell)
                    {
                        case 0:   // brilho macio
                        {
                            float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                            c = new Color(1f, 1f, 1f, a);
                            break;
                        }
                        case 1:   // hexágono com a borda mais clara
                        {
                            float au = Mathf.Abs(u), av = Mathf.Abs(v);
                            float hex = Mathf.Max(av, au * 0.866f + av * 0.5f) / 0.86f;
                            float inside = Mathf.Clamp01((1f - hex) * 40f);
                            float rim = Mathf.Clamp01(1f - Mathf.Abs(hex - 0.93f) * 14f);
                            float a = inside * (0.45f + 0.55f * rim);
                            c = new Color(1f, 1f, 1f, a);
                            break;
                        }
                        case 2:   // anel arco-íris (vermelho por fora, violeta por dentro)
                        {
                            float k = Mathf.Clamp01((r - 0.62f) / 0.3f);
                            float band = Mathf.Exp(-Mathf.Pow((r - 0.77f) / 0.08f, 2f));
                            Color hue = Color.HSVToRGB(Mathf.Lerp(0.78f, 0f, k), 0.75f, 1f);
                            c = new Color(hue.r, hue.g, hue.b, band);
                            break;
                        }
                        default:  // raios finos
                        {
                            float ang = Mathf.Atan2(v, u);
                            float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 40f) + 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f + 0.26f)), 60f);
                            float a = Mathf.Clamp01(rays * Mathf.Pow(Mathf.Clamp01(1f - r), 1.4f) + Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 2f));
                            c = new Color(1f, 1f, 1f, a);
                            break;
                        }
                    }
                    px[y * S + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
