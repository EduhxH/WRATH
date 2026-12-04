using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Wrath.Act3;
using Wrath.Core;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Menu WRATH no editor, Ato 3 "Run for Your Life":
    ///  - Criar Ato 3: monta a cena (noite com céu estrelado, lua, névoa prateada, pós-processamento da perseguição,
    ///    jogador, anjo perseguidor e o Act3Director) e salva em Assets/_Wrath/Scenes. O caminho em si é gerado em
    ///    runtime pelo ChunkSpawner (módulos em pool que se montam na frente do jogador), então a cena fica quase vazia.
    ///  - Jogar Ato 3: abre a cena (criando se precisar) e dá Play.
    /// Os materiais do caminho são salvos em Resources/Act3 (a build não perde variantes de shader).
    /// </summary>
    public static class Act3SceneBuilder
    {
        const string Root = "Assets/_Wrath";
        const string ScenePath = Act3Director.ScenePath;
        const string MaterialsFolder = Root + "/Resources/" + TempleKit.ResourcesFolder;
        const string ProfilePath = Root + "/Generated/WRATH_Act3_PostFX.asset";

        // =====================================================================
        // Menus
        // =====================================================================

        [MenuItem("WRATH/Criar Ato 3 (Run for Your Life)", false, 2)]
        public static void BuildAct3()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("WRATH", "Saia do Play Mode antes de montar o Ato 3.", "OK");
                return;
            }
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("WRATH: ADAPT OR DIE",
                    "A cena " + ScenePath + " já existe e será recriada do zero (mudanças feitas nela serão perdidas).", "Recriar", "Cancelar"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateScene();
        }

        /// <summary>Monta e salva a cena sem perguntar nada (também usado em batch mode).</summary>
        public static void CreateScene()
        {
            try
            {
                EditorUtility.DisplayProgressBar("WRATH", "Gerando materiais...", 0.1f);
                WrathArenaBuilder.GenerateMaterialAssets();
                GenerateAct3Materials();
                WrathArenaBuilder.EnsureFolder(Root + "/Scenes");
                WrathArenaBuilder.EnsureFolder(Root + "/Generated");
                var profile = GetOrCreatePostFxProfile();
                var tuning = new ChaseTuning();

                EditorUtility.DisplayProgressBar("WRATH", "Montando o Ato 3...", 0.4f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var moon = CreateMoon();
                SetupLighting(tuning, moon);

                var volume = new GameObject("PostFX").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;

                // Spawn_Start (contrato do LevelHandoff: a queda do Ato 2 chega aqui). O Act3Director ainda põe o jogador no céu
                // (queda de entrada) ou no selo do checkpoint ao começar; o Z do objeto aponta para onde se corre.
                var spawn = new GameObject(Wrath.Shared.LevelHandoff.SpawnName).transform;
                spawn.SetPositionAndRotation(new Vector3(0f, 0.05f, TempleKit.LandingZ), Quaternion.identity);
                var player = WrathArenaBuilder.InstantiatePlayerMaster(spawn.position, spawn.rotation);
                var cam = player.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.backgroundColor = tuning.fogColor;
                }
                WrathArenaBuilder.CreateGoreSystem();

                var angelGo = new GameObject("FallenAngel_Pursuer");
                angelGo.transform.position = new Vector3(0f, tuning.angelHeight, -30f);
                var angel = angelGo.AddComponent<BossPursuitAI>();   // monta o AngelVisual sozinho em runtime

                var directorGo = new GameObject("Act3Director");
                var retro = directorGo.AddComponent<RetroRenderSettings>();
                retro.fogColor = tuning.fogColor;
                retro.fogStart = tuning.fogStart;
                retro.fogEnd = tuning.fogEnd;
                var director = directorGo.AddComponent<Act3Director>();
                director.player = player;
                director.angel = angel;
                director.tuning = tuning;

                EditorUtility.DisplayProgressBar("WRATH", "Salvando...", 0.85f);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AppendToBuildSettings(ScenePath);
                Selection.activeGameObject = directorGo;
                Debug.Log("[WRATH] Ato 3 criado em " + ScenePath + ". Aperte Play (ou WRATH > Jogar Ato 3). " +
                          "No Act3Director: 'Skip Intro' começa já correndo; a seed muda o cenário e os padrões.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("WRATH/Jogar Ato 3", false, 3)]
        public static void PlayAct3()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath)) BuildAct3();
            else if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            if (SceneManager.GetActiveScene().path == ScenePath) EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Salva os materiais do caminho em Resources/Act3 (só os que faltam; apague um .mat para regerar).
        /// O TempleKit carrega esses assets; sem eles, cria na hora (funciona no editor).
        /// </summary>
        [MenuItem("WRATH/Utilitários/Gerar Materiais do Ato 3", false, 21)]
        public static void GenerateAct3Materials()
        {
            WrathArenaBuilder.EnsureFolder(MaterialsFolder + "/Textures");
            int created = 0;
            foreach (var name in TempleKit.AllMaterials)
            {
                string path = MaterialsFolder + "/" + name + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) continue;
                var m = TempleKit.CreateMaterial(name);
                if (m == null) continue;
                m.name = name;
                WrathArenaBuilder.PersistTextures(m, MaterialsFolder + "/Textures");
                AssetDatabase.CreateAsset(m, path);
                created++;
            }
            AssetDatabase.SaveAssets();
            if (created > 0) Debug.Log("[WRATH] " + created + " materiais do Ato 3 salvos em " + MaterialsFolder);
        }

        // =====================================================================
        // Cena
        // =====================================================================

        /// <summary>Lua: luz direcional fria vinda de trás do jogador (as sombras das ruínas apontam para o templo).</summary>
        static Light CreateMoon()
        {
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.LookRotation(-ChaseAtmosphere.MoonDir.normalized);
            moon.color = ChaseAtmosphere.MoonColor;
            moon.intensity = ChaseAtmosphere.MoonIntensity;
            moon.shadows = LightShadows.Hard;
            moon.shadowStrength = 0.8f;
            return moon;
        }

        /// <summary>
        /// Noite: céu WRATH/TempleNight (o horizonte tem a cor da névoa), ambiente trilight azul-prateado, névoa densa.
        /// O ChaseAtmosphere reaplica tudo em jogo (e anima com o perigo e com a luz do templo).
        /// </summary>
        static void SetupLighting(ChaseTuning t, Light moon)
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/" + TempleKit.Sky + ".mat");
            RenderSettings.skybox = sky != null ? sky : TempleKit.CreateMaterial(TempleKit.Sky);
            RenderSettings.sun = moon;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ChaseAtmosphere.AmbientSky;
            RenderSettings.ambientEquatorColor = ChaseAtmosphere.AmbientEquator;
            RenderSettings.ambientGroundColor = ChaseAtmosphere.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.fogColor;
            RenderSettings.fogStartDistance = t.fogStart;
            RenderSettings.fogEndDistance = t.fogEnd;
            RenderSettings.reflectionIntensity = 0.3f;
        }

        /// <summary>
        /// Quase monocromático (saturação −42), bloom para a luz divina (juntas acesas, templo), vinheta escura.
        /// Aberração cromática e distorção de lente entram baixas: o ChaseAtmosphere as move com o perigo.
        /// Se o perfil já existe (versão do corredor vermelho), os valores são reescritos.
        /// </summary>
        static VolumeProfile GetOrCreatePostFxProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "WRATH_Act3_PostFX";
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.35f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.94f, 0.82f));

            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.15f);
            color.contrast.Override(14f);
            color.saturation.Override(-42f);
            color.colorFilter.Override(new Color(0.93f, 0.96f, 1f));

            var vignette = Get<Vignette>(profile);
            vignette.color.Override(new Color(0.01f, 0.012f, 0.025f));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.55f);

            var chroma = Get<ChromaticAberration>(profile);
            chroma.intensity.Override(0.04f);

            var lens = Get<LensDistortion>(profile);
            lens.intensity.Override(0f);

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
        }
    }
}
