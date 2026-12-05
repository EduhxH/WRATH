using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Wrath.Act4;
using Wrath.Core;
using Wrath.Epilogue;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Menu WRATH no editor, Ato 4 "Up is Down" e o epílogo no vale:
    ///  - Criar Ato 4: céu de papel infinito (AbyssAtmosphere + sol), pós-processamento em tinta (saturação −100), jogador
    ///    e o Act4Director. A espiral, o Serafim Colosso, a escalada e o QTE da espada são montados em runtime pelo diretor.
    ///    Se o epílogo ainda não existe, ele é criado junto (o fim do Ato 4 carrega o vale em segundo plano).
    ///  - Criar Epílogo: o vale ao entardecer (ValleyBuilder gera em runtime; a luz, o céu e a névoa ficam salvos na
    ///    cena), jogador sem armas no ponto de acordar e o EpilogueDirector.
    ///  - Jogar Ato 4 / Jogar Epílogo: abre a cena (criando se precisar) e dá Play.
    /// Os materiais vão para Resources/Act4 e Resources/Epilogue (a build não perde variantes de shader).
    /// </summary>
    public static class Act4SceneBuilder
    {
        const string Root = "Assets/_Wrath";
        const string Act4Path = Act4Director.ScenePath;
        const string EpiloguePath = EpilogueDirector.ScenePath;
        const string Act4Materials = Root + "/Resources/" + AbyssKit.ResourcesFolder;
        const string EpilogueMaterials = Root + "/Resources/" + ValleyKit.ResourcesFolder;
        const string Act4ProfilePath = Root + "/Generated/WRATH_Act4_PostFX.asset";
        const string EpilogueProfilePath = Root + "/Generated/WRATH_Epilogue_PostFX.asset";

        // =====================================================================
        // Menus
        // =====================================================================

        [MenuItem("WRATH/Criar Ato 4 (Up is Down)", false, 4)]
        public static void BuildAct4()
        {
            if (!ReadyToBuild(Act4Path)) return;
            CreateAct4Scene();
            if (!File.Exists(EpiloguePath))
            {
                CreateEpilogueScene();
                EditorSceneManager.OpenScene(Act4Path, OpenSceneMode.Single);
            }
        }

        [MenuItem("WRATH/Jogar Ato 4", false, 5)]
        public static void PlayAct4() => Play(Act4Path, BuildAct4);

        [MenuItem("WRATH/Criar Epílogo (Vale)", false, 6)]
        public static void BuildEpilogue()
        {
            if (!ReadyToBuild(EpiloguePath)) return;
            CreateEpilogueScene();
        }

        [MenuItem("WRATH/Jogar Epílogo", false, 7)]
        public static void PlayEpilogue() => Play(EpiloguePath, BuildEpilogue);

        /// <summary>Salva os materiais do Ato 4 em Resources/Act4 (só os que faltam; apague um .mat para regerar).</summary>
        [MenuItem("WRATH/Utilitários/Gerar Materiais do Ato 4", false, 22)]
        public static void GenerateAct4Materials() => GenerateMaterials(AbyssKit.AllMaterials, AbyssKit.CreateMaterial, Act4Materials, "Ato 4");

        /// <summary>Salva os materiais do vale em Resources/Epilogue (só os que faltam; apague um .mat para regerar).</summary>
        [MenuItem("WRATH/Utilitários/Gerar Materiais do Epílogo", false, 23)]
        public static void GenerateEpilogueMaterials()
        {
            GenerateMaterials(ValleyKit.AllMaterials, ValleyKit.CreateMaterial, EpilogueMaterials, "Epílogo");
            ValleyKit.ClearCache();   // daqui em diante o ValleyKit usa os assets, não as cópias em memória
        }

        static bool ReadyToBuild(string path)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("WRATH", "Saia do Play Mode antes de montar a cena.", "OK");
                return false;
            }
            if (File.Exists(path) && !EditorUtility.DisplayDialog("WRATH: ADAPT OR DIE",
                    "A cena " + path + " já existe e será recriada do zero (mudanças feitas nela serão perdidas).", "Recriar", "Cancelar"))
                return false;
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        static void Play(string path, Action build)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(path)) build();
            else if (SceneManager.GetActiveScene().path != path)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }
            if (SceneManager.GetActiveScene().path == path) EditorApplication.EnterPlaymode();
        }

        static void GenerateMaterials(string[] names, Func<string, Material> create, string folder, string label)
        {
            WrathArenaBuilder.EnsureFolder(folder + "/Textures");
            int created = 0;
            foreach (var name in names)
            {
                string path = folder + "/" + name + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) continue;
                var m = create(name);
                if (m == null) continue;
                m.name = name;
                WrathArenaBuilder.PersistTextures(m, folder + "/Textures");
                AssetDatabase.CreateAsset(m, path);
                created++;
            }
            AssetDatabase.SaveAssets();
            if (created > 0) Debug.Log("[WRATH] " + created + " materiais do " + label + " salvos em " + folder);
        }

        // =====================================================================
        // Ato 4
        // =====================================================================

        /// <summary>Monta e salva a cena do Ato 4 sem perguntar nada (também usado em batch mode).</summary>
        public static void CreateAct4Scene()
        {
            try
            {
                EditorUtility.DisplayProgressBar("WRATH", "Gerando materiais do Ato 4...", 0.1f);
                WrathArenaBuilder.GenerateMaterialAssets();
                GenerateAct4Materials();
                WrathArenaBuilder.EnsureFolder(Root + "/Scenes");
                WrathArenaBuilder.EnsureFolder(Root + "/Generated");
                var profile = Act4PostFx();

                EditorUtility.DisplayProgressBar("WRATH", "Montando o Ato 4...", 0.4f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                // sol + céu de papel (o AbyssAtmosphere reaplica tudo em jogo e escreve as globais dos shaders)
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.55f;
                var atmo = new GameObject("AbyssAtmosphere").AddComponent<AbyssAtmosphere>();
                atmo.sun = sun;
                atmo.Apply();
                var sky = AssetDatabase.LoadAssetAtPath<Material>(Act4Materials + "/" + AbyssKit.Sky + ".mat");
                RenderSettings.skybox = sky != null ? sky : AbyssKit.CreateMaterial(AbyssKit.Sky);
                RenderSettings.sun = sun;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = atmo.ambientSky;
                RenderSettings.ambientEquatorColor = Color.Lerp(atmo.ambientSky, atmo.horizon, 0.5f) * 0.8f;
                RenderSettings.ambientGroundColor = atmo.ambientGround;
                RenderSettings.fog = false;   // a névoa do Ato 4 é a do shader (cor do céu)

                var volume = new GameObject("PostFX").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;

                // Spawn_Start (contrato do LevelHandoff: a porta do templo do Ato 3 chega aqui). O Act4Director põe o
                // jogador no céu (queda de entrada) ou na praça (checkpoint); o Z aponta para onde o Anjo aparece.
                var spawn = new GameObject(Wrath.Shared.LevelHandoff.SpawnName).transform;
                spawn.SetPositionAndRotation(new Vector3(0f, 0.05f, -4f), Quaternion.identity);
                var player = WrathArenaBuilder.InstantiatePlayerMaster(spawn.position, spawn.rotation);
                var cam = player.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.backgroundColor = atmo.horizon;
                    cam.farClipPlane = 2400f;
                }
                WrathArenaBuilder.CreateGoreSystem();

                var directorGo = new GameObject("Act4Director");
                // a névoa do Unity fica desligada; se as Configurações ligarem, usa a cor e a distância do céu
                var retro = directorGo.AddComponent<RetroRenderSettings>();
                retro.applyFog = false;
                retro.fogColor = atmo.horizon;
                retro.fogStart = atmo.fogStart;
                retro.fogEnd = atmo.fogEnd;
                var director = directorGo.AddComponent<Act4Director>();
                director.player = player;
                director.atmosphere = atmo;

                EditorUtility.DisplayProgressBar("WRATH", "Salvando...", 0.85f);
                EditorSceneManager.SaveScene(scene, Act4Path);
                AppendToBuildSettings(Act4Path);
                Selection.activeGameObject = directorGo;
                Debug.Log("[WRATH] Ato 4 criado em " + Act4Path + ". Aperte Play (ou WRATH > Jogar Ato 4). No Act4Director: " +
                          "'Skip Intro' começa já em pé na laje de partida e 'Debug Start' começa num ponto do ato " +
                          "(checkpoints C0-C4, C5 no braço erguido, Impale com a espada já cravada, Ending direto no buraco negro).");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// Tinta e papel: bloom largo nos brancos que brilham (olhos, anel do buraco negro), tonemapping neutro (não
        /// amarela o branco), toda a cor tirada (saturação −100) e contraste alto, vinheta preta, aberração mínima.
        /// Os mesmos valores que o Act4Director.ApplyInkGrade força em jogo.
        /// </summary>
        static VolumeProfile Act4PostFx()
        {
            var profile = LoadOrCreateProfile(Act4ProfilePath, "WRATH_Act4_PostFX");
            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(Color.white);
            Get<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(22f);
            color.saturation.Override(-100f);
            color.colorFilter.Override(Color.white);
            var vignette = Get<Vignette>(profile);
            vignette.color.Override(Color.black);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.6f);
            Get<ChromaticAberration>(profile).intensity.Override(0.03f);
            Get<LensDistortion>(profile).intensity.Override(0f);
            return SaveProfile(profile);
        }

        // =====================================================================
        // Epílogo
        // =====================================================================

        /// <summary>Monta e salva a cena do epílogo sem perguntar nada (também usado em batch mode).</summary>
        public static void CreateEpilogueScene()
        {
            try
            {
                EditorUtility.DisplayProgressBar("WRATH", "Gerando materiais do vale...", 0.1f);
                WrathArenaBuilder.GenerateMaterialAssets();
                GenerateEpilogueMaterials();
                WrathArenaBuilder.EnsureFolder(Root + "/Scenes");
                WrathArenaBuilder.EnsureFolder(Root + "/Generated");
                var profile = EpiloguePostFx();

                EditorUtility.DisplayProgressBar("WRATH", "Montando o vale...", 0.4f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                // o vale é gerado em jogo (mesma seed = mesmo vale); aqui ficam salvos o sol, o céu, o ambiente e a névoa
                var valley = new GameObject("[Valley]").AddComponent<ValleyBuilder>();
                valley.ApplyLighting();
                var sky = AssetDatabase.LoadAssetAtPath<Material>(EpilogueMaterials + "/" + ValleyKit.Sky + ".mat");
                if (sky != null)
                {
                    Vector3 sd = valley.SunDirection;
                    sky.SetVector("_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f));
                    EditorUtility.SetDirty(sky);
                    RenderSettings.skybox = sky;
                }

                var volume = new GameObject("PostFX").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;

                valley.ComputeWakePoint();
                var spawn = new GameObject(Wrath.Shared.LevelHandoff.SpawnName).transform;
                spawn.SetPositionAndRotation(valley.WakePoint + Vector3.up * 0.1f, Quaternion.LookRotation(valley.WakeForward));
                var player = WrathArenaBuilder.InstantiatePlayerMaster(spawn.position, spawn.rotation);
                var cam = player.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.backgroundColor = valley.fogColor;
                    cam.farClipPlane = 1500f;
                }

                var directorGo = new GameObject("EpilogueDirector");
                var retro = directorGo.AddComponent<RetroRenderSettings>();
                retro.fogColor = valley.fogColor;
                retro.fogStart = valley.fogStart;
                retro.fogEnd = valley.fogEnd;
                var director = directorGo.AddComponent<EpilogueDirector>();
                director.player = player;
                director.valley = valley;

                EditorUtility.DisplayProgressBar("WRATH", "Salvando...", 0.85f);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scene, EpiloguePath);
                AppendToBuildSettings(EpiloguePath);
                Selection.activeGameObject = valley.gameObject;
                Debug.Log("[WRATH] Epílogo criado em " + EpiloguePath + ". Aperte Play (ou WRATH > Jogar Epílogo). " +
                          "No [Valley]: botão direito no componente > 'Construir prévia' mostra o vale sem salvar na cena; " +
                          "no EpilogueDirector, 'Skip Wake Up' começa já em pé.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// Hora dourada (referências 3-4): bloom quente e largo (sol, contraluz das folhas, faíscas na água),
        /// cor um pouco mais saturada e quente, vinheta marrom suave, aberração cromática leve de lente antiga.
        /// </summary>
        static VolumeProfile EpiloguePostFx()
        {
            var profile = LoadOrCreateProfile(EpilogueProfilePath, "WRATH_Epilogue_PostFX");
            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.75f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.75f));
            Get<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.1f);
            color.contrast.Override(10f);
            color.saturation.Override(12f);
            color.colorFilter.Override(new Color(1f, 0.96f, 0.9f));
            var vignette = Get<Vignette>(profile);
            vignette.color.Override(new Color(0.12f, 0.07f, 0.04f));
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.5f);
            Get<ChromaticAberration>(profile).intensity.Override(0.06f);
            Get<LensDistortion>(profile).intensity.Override(0f);
            return SaveProfile(profile);
        }

        // =====================================================================
        // Comum
        // =====================================================================

        static VolumeProfile LoadOrCreateProfile(string path, string name)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = name;
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        static VolumeProfile SaveProfile(VolumeProfile profile)
        {
            foreach (var c in profile.components)
            {
                if (AssetDatabase.Contains(c)) { EditorUtility.SetDirty(c); continue; }
                c.name = c.GetType().Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T c)) c = profile.Add<T>();
            return c;
        }

        /// <summary>Põe a cena no fim da lista (a arena com o menu principal continua sendo a primeira).</summary>
        static void AppendToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            // grava o EditorBuildSettings.asset agora: sem isso a lista nova fica só na memória até alguém salvar o projeto
            // (o epílogo, criado por último, ficava de fora do arquivo)
            AssetDatabase.SaveAssets();
        }
    }
}
