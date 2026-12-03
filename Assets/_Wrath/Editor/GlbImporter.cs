using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Importa .glb (glTF 2.0 binário) direto no Unity, sem pacote extra. Cada arquivo vira um prefab com a hierarquia
    /// de nós, as malhas, materiais URP/Lit (ou URP/Unlit) e as texturas embutidas. Feito para os modelos estáticos do
    /// jogo exportados do Blender (ex.: Resources/Models/sword_of_eden.glb). A leitura do formato fica em GlbModel.cs.
    /// Não lê esqueleto nem animação: para personagens animados, exportem .fbx (o Unity importa sozinho).
    /// Se um dia instalarem o pacote glTFast, apaguem este arquivo: os dois disputam a extensão .glb.
    /// </summary>
    // Versão do importador: subam sempre que mudar o resultado da importação, e o Unity reimporta todos os .glb.
    // 2: shader URP carregado pelo caminho, com dependência (refaz imports antigos que ficaram com o Standard magenta).
    [ScriptedImporter(2, "glb")]
    public class GlbImporter : ScriptedImporter
    {
        [Tooltip("Multiplica o tamanho do modelo (o glTF já vem em metros).")]
        public float scale = 1f;
        [Tooltip("Filtro Point em todas as texturas (pixels nítidos, visual PS1). Desligado: usa o filtro gravado no arquivo.")]
        public bool pointFilter = true;
        [Tooltip("Gera mipmaps. Desligado combina com o visual PS1 (o sampler do arquivo também é respeitado).")]
        public bool mipmaps = false;
        public bool castShadows = true;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string baseName = Path.GetFileNameWithoutExtension(ctx.assetPath);
            GlbModel glb;
            try
            {
                glb = GlbModel.Parse(File.ReadAllBytes(ctx.assetPath));
            }
            catch (System.Exception e) when (e is InvalidDataException || e is IOException)
            {
                ctx.LogImportError(baseName + ".glb: " + e.Message);
                return;
            }

            // ---- texturas ----
            var textures = new Texture2D[glb.Textures.Count];
            for (int i = 0; i < textures.Length; i++) textures[i] = CreateTexture(ctx, glb, i, baseName);

            // ---- materiais ----
            var shaders = new UrpShaders(ctx, baseName + ".glb");
            var materials = new Material[glb.Materials.Count];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = CreateMaterial(glb.Materials[i], textures, baseName + "_mat" + i, shaders);
                ctx.AddObjectToAsset("mat_" + i, materials[i]);
            }
            Material fallback = null;

            // ---- malhas ----
            var meshes = new Mesh[glb.Meshes.Count];
            var meshMaterials = new Material[glb.Meshes.Count][];
            for (int i = 0; i < meshes.Length; i++)
            {
                GlbModel.UnityMeshData data;
                try
                {
                    data = glb.BuildMesh(i);
                }
                catch (InvalidDataException e)
                {
                    ctx.LogImportError(baseName + ".glb: " + e.Message);
                    continue;
                }
                if (data.VertexCount == 0) continue;
                string meshName = string.IsNullOrEmpty(glb.Meshes[i].Name) ? baseName + "_mesh" + i : glb.Meshes[i].Name;
                meshes[i] = ToMesh(data, meshName);
                ctx.AddObjectToAsset("mesh_" + i, meshes[i]);

                var mats = new Material[data.SubMeshes.Count];
                for (int s = 0; s < mats.Length; s++)
                {
                    int mi = data.SubMeshMaterials[s];
                    if (mi >= 0 && mi < materials.Length) mats[s] = materials[mi];
                    else
                    {
                        if (fallback == null)
                        {
                            fallback = CreateMaterial(new GlbModel.MaterialDef { Name = baseName + "_default", Metallic = 0f, Roughness = 0.8f }, textures, baseName + "_default", shaders);
                            ctx.AddObjectToAsset("mat_default", fallback);
                        }
                        mats[s] = fallback;
                    }
                }
                meshMaterials[i] = mats;
            }

            // ---- hierarquia ----
            GameObject root;
            var roots = glb.SceneRoots;
            if (roots.Length == 1 && glb.Nodes[roots[0]].IsIdentity)
                root = BuildNode(glb, roots[0], null, meshes, meshMaterials, new HashSet<int>());
            else
            {
                root = new GameObject(baseName);
                foreach (int r in roots) BuildNode(glb, r, root.transform, meshes, meshMaterials, new HashSet<int>());
            }
            if (!Mathf.Approximately(scale, 1f)) root.transform.localScale *= scale;

            ctx.AddObjectToAsset("root", root);
            ctx.SetMainObject(root);

            foreach (var w in glb.Warnings) ctx.LogImportWarning(baseName + ".glb: " + w);
        }

        GameObject BuildNode(GlbModel glb, int index, Transform parent, Mesh[] meshes, Material[][] meshMaterials, HashSet<int> path)
        {
            var node = glb.Nodes[index];
            var go = new GameObject(string.IsNullOrEmpty(node.Name) ? "Node_" + index : node.Name);
            if (parent != null) go.transform.SetParent(parent, false);

            glb.GetUnityTrs(index, out var t, out var r, out var s);
            go.transform.localPosition = new Vector3(t[0], t[1], t[2]);
            var q = new Quaternion(r[0], r[1], r[2], r[3]);
            go.transform.localRotation = q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : Quaternion.Normalize(q);
            go.transform.localScale = new Vector3(s[0], s[1], s[2]);

            if (node.Mesh >= 0 && meshes[node.Mesh] != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = meshes[node.Mesh];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = meshMaterials[node.Mesh];
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            path.Add(index);
            foreach (int c in node.Children)
                if (!path.Contains(c)) BuildNode(glb, c, go.transform, meshes, meshMaterials, path);   // ignora ciclos (arquivo inválido)
            path.Remove(index);
            return go;
        }

        static Mesh ToMesh(GlbModel.UnityMeshData d, string name)
        {
            var mesh = new Mesh { name = name };
            if (d.VertexCount > 65535) mesh.indexFormat = IndexFormat.UInt32;
            int n = d.VertexCount;
            var v = new Vector3[n];
            for (int i = 0; i < n; i++) v[i] = new Vector3(d.Positions[i * 3], d.Positions[i * 3 + 1], d.Positions[i * 3 + 2]);
            mesh.SetVertices(v);
            if (d.Normals != null && !d.NormalsIncomplete)
            {
                var nr = new Vector3[n];
                for (int i = 0; i < n; i++) nr[i] = new Vector3(d.Normals[i * 3], d.Normals[i * 3 + 1], d.Normals[i * 3 + 2]);
                mesh.SetNormals(nr);
            }
            if (d.UV0 != null)
            {
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++) uv[i] = new Vector2(d.UV0[i * 2], d.UV0[i * 2 + 1]);
                mesh.SetUVs(0, uv);
            }
            if (d.Colors != null)
            {
                var c = new Color[n];
                for (int i = 0; i < n; i++) c[i] = new Color(d.Colors[i * 4], d.Colors[i * 4 + 1], d.Colors[i * 4 + 2], d.Colors[i * 4 + 3]);
                mesh.SetColors(c);
            }
            mesh.subMeshCount = d.SubMeshes.Count;
            for (int s = 0; s < d.SubMeshes.Count; s++) mesh.SetTriangles(d.SubMeshes[s], s, false);
            mesh.RecalculateBounds();
            if (d.Normals == null || d.NormalsIncomplete) mesh.RecalculateNormals();
            return mesh;
        }

        Texture2D CreateTexture(AssetImportContext ctx, GlbModel glb, int index, string baseName)
        {
            var td = glb.Textures[index];
            if (td.Source < 0 || td.Source >= glb.Images.Count) return null;
            var img = glb.Images[td.Source];
            if (img.Bytes == null || img.Bytes.Length == 0) return null;
            var sampler = td.Sampler >= 0 && td.Sampler < glb.Samplers.Count ? glb.Samplers[td.Sampler] : null;

            bool point = pointFilter || (sampler != null && sampler.MagFilter == GlbModel.SamplerDef.Nearest);
            bool samplerWantsMips = sampler == null || sampler.MinFilter < 0 || sampler.MinFilter >= 9984;   // 9984+ = filtros com mipmap
            bool mips = mipmaps && samplerWantsMips;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mips, false);
            if (!tex.LoadImage(img.Bytes, false))
            {
                ctx.LogImportWarning(baseName + ".glb: a textura " + index + " (" + img.MimeType + ") não pôde ser lida; use PNG ou JPG");
                Object.DestroyImmediate(tex);
                return null;
            }
            tex.name = string.IsNullOrEmpty(img.Name) ? baseName + "_tex" + index : img.Name;
            tex.filterMode = point ? FilterMode.Point : (mips ? FilterMode.Trilinear : FilterMode.Bilinear);
            tex.wrapModeU = Wrap(sampler != null ? sampler.WrapS : GlbModel.SamplerDef.Repeat);
            tex.wrapModeV = Wrap(sampler != null ? sampler.WrapT : GlbModel.SamplerDef.Repeat);
            tex.anisoLevel = point ? 0 : 1;
            tex.Apply(mips, false);
            ctx.AddObjectToAsset("tex_" + index, tex);
            return tex;
        }

        static TextureWrapMode Wrap(int glMode)
        {
            switch (glMode)
            {
                case GlbModel.SamplerDef.ClampToEdge: return TextureWrapMode.Clamp;
                case GlbModel.SamplerDef.MirroredRepeat: return TextureWrapMode.Mirror;
                default: return TextureWrapMode.Repeat;
            }
        }

        static Material CreateMaterial(GlbModel.MaterialDef md, Texture2D[] textures, string fallbackName, UrpShaders shaders)
        {
            bool unlit = md.Unlit;
            var mat = new Material(shaders.Get(unlit)) { name = string.IsNullOrEmpty(md.Name) ? fallbackName : md.Name };

            // fatores do glTF são lineares; SetColor espera sRGB
            var baseColor = new Color(md.BaseColor[0], md.BaseColor[1], md.BaseColor[2], md.BaseColor[3]).gamma;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            var baseTex = Pick(textures, md.BaseColorTexture);
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTexture("_MainTex", baseTex);
            }

            if (!unlit)
            {
                mat.SetFloat("_Metallic", md.Metallic);
                mat.SetFloat("_Smoothness", 1f - md.Roughness);
                mat.SetFloat("_Glossiness", 1f - md.Roughness);
                var emission = new Color(md.Emissive[0], md.Emissive[1], md.Emissive[2]);
                var emissionTex = Pick(textures, md.EmissiveTexture);
                if (emission.maxColorComponent > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.gamma);
                    if (emissionTex != null) mat.SetTexture("_EmissionMap", emissionTex);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
            }

            if (md.AlphaMode == "MASK")
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", md.AlphaCutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else if (md.AlphaMode == "BLEND")
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            if (md.DoubleSided)
            {
                mat.SetFloat("_Cull", (float)CullMode.Off);
                mat.doubleSidedGI = true;
            }
            return mat;
        }

        static Texture2D Pick(Texture2D[] textures, int index) => index >= 0 && index < textures.Length ? textures[index] : null;

        /// <summary>
        /// Acha os shaders URP/Lit e URP/Unlit para uma importação. Num clone novo o Unity pode importar o .glb antes de
        /// carregar os shaders do URP: aí Shader.Find devolve null, e o fallback antigo (Standard) ficava gravado no import
        /// e aparecia magenta no jogo até alguém dar Reimport. Por isso o shader é carregado pelo caminho do arquivo no
        /// pacote, com dependência declarada: quando o shader é importado (ou muda), o Unity reimporta o .glb sozinho.
        /// </summary>
        sealed class UrpShaders
        {
            const string LitPath = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";
            const string UnlitPath = "Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader";

            readonly AssetImportContext ctx;
            readonly string fileName;
            Shader lit, unlit;

            public UrpShaders(AssetImportContext ctx, string fileName)
            {
                this.ctx = ctx;
                this.fileName = fileName;
            }

            public Shader Get(bool wantUnlit)
            {
                if (wantUnlit)
                {
                    if (unlit == null) unlit = Resolve(UnlitPath, "Universal Render Pipeline/Unlit", "Unlit/Texture");
                    return unlit;
                }
                if (lit == null) lit = Resolve(LitPath, "Universal Render Pipeline/Lit", "Standard");
                return lit;
            }

            Shader Resolve(string path, string urpName, string builtInName)
            {
                // a dependência é declarada antes de ler o shader e fica registrada mesmo se ele ainda não existir,
                // para o .glb ser refeito quando ele aparecer
                ctx.DependsOnArtifact(path);
                var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) shader = Shader.Find(urpName);
                if (shader != null) return shader;

                // sem URP: usa o shader do pipeline antigo só para não quebrar a importação, mas avisa (fica magenta)
                ctx.LogImportWarning(fileName + ": shader '" + urpName + "' não encontrado (" + path + "); os materiais "
                    + "ficaram com '" + builtInName + "' e vão aparecer magenta. O arquivo é reimportado sozinho quando o "
                    + "shader carregar; se continuar magenta, confira o pacote URP e clique com o direito no .glb > Reimport.");
                shader = Shader.Find(builtInName);
                if (shader == null) shader = Shader.Find("Hidden/InternalErrorShader");
                return shader;
            }
        }
    }
}
