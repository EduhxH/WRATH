using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Quake;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Importa modelos .mdl do Quake 1 (ex.: LibreQuake/lq1/progs/v_shot.mdl) direto no Unity:
    /// malha + textura (com a paleta do Quake) + mapa de emissão dos pixels "fullbright" + animações por vértice.
    /// Cada .mdl vira um prefab com MdlAnimator. As clips são agrupadas pelo nome dos frames, e a clip "all" tem todos.
    /// A leitura do formato fica em QuakeMdl.cs (testável fora do Unity).
    ///
    /// Precisa de um palette.lmp (lq1/gfx/palette.lmp). O importador procura na pasta do .mdl, nas pastas acima
    /// e em pastas "gfx" irmãs. Sem paleta, a textura sai em tons de cinza.
    /// </summary>
    // 3: shader URP carregado pelo caminho, com dependência (refaz imports antigos que ficaram com o Standard magenta).
    [ScriptedImporter(3, "mdl")]
    public class QuakeMdlImporter : ScriptedImporter
    {
        [Tooltip("Unidades do Quake para metros. 1/32 deixa o jogador do Quake com ~1,75 m.")]
        public float unitScale = 1f / 32f;
        [Tooltip("Quake: ordem usada pelo motor original (correta para modelos normais). Use Flip se o modelo aparecer 'do avesso'.")]
        public QuakeMdl.Winding winding = QuakeMdl.Winding.Quake;
        public bool pointFilter = true;
        [Tooltip("Pixels fullbright da paleta (índices 224-254) viram emissão.")]
        public bool fullbrightEmission = true;
        [Tooltip("Clip tocada em loop ao iniciar (ex.: 'stand'). Vazio = parado no frame de repouso (0).")]
        public string defaultClip = "";
        [Tooltip("Caminho opcional para o palette.lmp (relativo ao projeto).")]
        public string palettePath = "";

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string baseName = Path.GetFileNameWithoutExtension(ctx.assetPath);
            QuakeMdl mdl;
            try
            {
                mdl = QuakeMdl.Parse(File.ReadAllBytes(ctx.assetPath));
            }
            catch (System.Exception e) when (e is InvalidDataException || e is IOException)
            {
                ctx.LogImportError(baseName + ".mdl: " + e.Message);
                return;
            }

            var data = mdl.BuildMesh(unitScale, winding);
            int vc = data.VertexCount, fc = data.FrameCount;
            var positions = ToVectors(data.Positions);
            var normals = ToVectors(data.Normals);
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(data.BoundsMin[0], data.BoundsMin[1], data.BoundsMin[2]),
                             new Vector3(data.BoundsMax[0], data.BoundsMax[1], data.BoundsMax[2]));

            // ---- malha (frame 0) ----
            var mesh = new Mesh { name = baseName };
            if (vc > 65535) mesh.indexFormat = IndexFormat.UInt32;
            var v0 = new Vector3[vc];
            var n0 = new Vector3[vc];
            var uv = new Vector2[vc];
            System.Array.Copy(positions, v0, vc);
            System.Array.Copy(normals, n0, vc);
            for (int i = 0; i < vc; i++) uv[i] = new Vector2(data.UVs[i * 2], data.UVs[i * 2 + 1]);
            mesh.vertices = v0;
            mesh.normals = n0;
            mesh.uv = uv;
            mesh.triangles = data.Indices;
            mesh.bounds = bounds;   // cobre todos os frames: o modelo animado não some por culling
            ctx.AddObjectToAsset("mesh", mesh);

            // ---- textura ----
            byte[] palette = LoadPalette(ctx);
            Texture2D skin = null, glow = null;
            if (mdl.Skin != null)
            {
                var rgba = QuakeMdl.SkinToRgba(mdl.Skin, mdl.SkinWidth, mdl.SkinHeight, palette, out var fullbright, out bool hasFullbright);
                skin = MakeTexture(baseName + "_skin", mdl.SkinWidth, mdl.SkinHeight, rgba);
                ctx.AddObjectToAsset("skin", skin);
                if (fullbrightEmission && hasFullbright)
                {
                    glow = MakeTexture(baseName + "_fullbright", mdl.SkinWidth, mdl.SkinHeight, fullbright);
                    ctx.AddObjectToAsset("fullbright", glow);
                }
            }

            // Num clone novo o .mdl pode ser importado antes dos shaders do URP: o Shader.Find falhava e o Standard
            // (magenta no URP) ficava gravado. Carrega pelo caminho e declara a dependência, como o GlbImporter.
            const string litPath = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";
            ctx.DependsOnArtifact(litPath);
            var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(litPath);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                ctx.LogImportWarning(baseName + ".mdl: shader URP/Lit não encontrado; o material ficou com Standard (magenta). Ele é reimportado sozinho quando o shader carregar.");
                shader = Shader.Find("Standard");
            }
            var mat = new Material(shader) { name = baseName + "_mat" };
            if (skin != null)
            {
                mat.SetTexture("_BaseMap", skin);
                mat.SetTexture("_MainTex", skin);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.15f);
            if (glow != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", glow);
                mat.SetColor("_EmissionColor", Color.white * 1.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            ctx.AddObjectToAsset("material", mat);

            // ---- animações ----
            var set = ScriptableObject.CreateInstance<MdlAnimationSet>();
            set.name = baseName + "_anim";
            set.vertexCount = vc;
            set.frameCount = fc;
            set.frameNames = mdl.FrameNames.ToArray();
            set.positions = positions;
            set.normals = normals;
            set.bounds = bounds;
            var ranges = QuakeMdl.GroupClips(mdl.FrameNames);
            set.clips = new MdlAnimationSet.Clip[ranges.Count + 1];
            for (int i = 0; i < ranges.Count; i++)
                set.clips[i] = new MdlAnimationSet.Clip { name = ranges[i].Name, start = ranges[i].Start, length = ranges[i].Length };
            set.clips[ranges.Count] = new MdlAnimationSet.Clip { name = "all", start = 0, length = fc };
            ctx.AddObjectToAsset("animation", set);

            // ---- prefab ----
            var go = new GameObject(baseName);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var anim = go.AddComponent<MdlAnimator>();
            anim.animationSet = set;
            anim.defaultClip = defaultClip;
            anim.playDefaultOnStart = !string.IsNullOrEmpty(defaultClip);
            ctx.AddObjectToAsset("root", go);
            ctx.SetMainObject(go);

            if (palette == null)
                ctx.LogImportWarning(baseName + ".mdl: palette.lmp não encontrado, textura em tons de cinza. Copie lq1/gfx/palette.lmp para o projeto e reimporte.");
        }

        static Vector3[] ToVectors(float[] f)
        {
            var v = new Vector3[f.Length / 3];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]);
            return v;
        }

        Texture2D MakeTexture(string name, int w, int h, byte[] rgba)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                filterMode = pointFilter ? FilterMode.Point : FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 0,
            };
            t.SetPixelData(rgba, 0);
            t.Apply(true, false);
            return t;
        }

        byte[] LoadPalette(AssetImportContext ctx)
        {
            string path = FindPalette(ctx.assetPath);
            if (string.IsNullOrEmpty(path)) return null;
            string unityPath = path.Replace('\\', '/');
            if (unityPath.StartsWith("Assets/")) ctx.DependsOnSourceAsset(unityPath);
            var bytes = File.ReadAllBytes(path);
            return bytes.Length >= 768 ? bytes : null;
        }

        string FindPalette(string assetPath)
        {
            if (!string.IsNullOrEmpty(palettePath) && File.Exists(palettePath)) return palettePath;
            string dir = Path.GetDirectoryName(assetPath);
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string a = Path.Combine(dir, "palette.lmp");
                if (File.Exists(a)) return a;
                string b = Path.Combine(dir, "gfx", "palette.lmp");
                if (File.Exists(b)) return b;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }
    }
}
