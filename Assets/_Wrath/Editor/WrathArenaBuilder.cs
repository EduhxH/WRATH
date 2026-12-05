using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Gore;
using Wrath.Levels;
using Wrath.Player;
using Wrath.Quake;
using Wrath.Shared;
using Wrath.Weapons;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Menu WRATH no editor:
    ///  - Criar Cena dos Atos 1-2: monta do zero Level1_2_Core/Scenes/Level1_2.unity: luz, pós-processamento,
    ///    o Player_Master, o Anjo, o GameDirector + Level12Flow. O lobby e o santuário são montados em runtime
    ///    (Level12World), então a cena em si quase não tem nada.
    ///  - Jogar: abre a cena dos Atos 1-2 (criando se precisar) e dá Play.
    ///  - Gerar Player_Master (prefab): Shared/Prefabs/Player_Master.prefab, o jogador partilhado pelos dois níveis.
    ///  - Criar Cena de Teste do Ato 3: um corredor simples com Spawn_Start, usado enquanto a cena do parceiro
    ///    (Level3_Backrooms) não está no projeto.
    ///  - Gerar Materiais em Resources: salva os materiais do jogo como assets (necessário para builds).
    /// Linha de comando (monta tudo): Unity -batchmode -quit -executeMethod Wrath.EditorTools.WrathArenaBuilder.BatchBuildAll
    /// </summary>
    public static class WrathArenaBuilder
    {
        const string Root = "Assets/_Wrath";
        const string ScenePath = "Assets/Level1_2_Core/Scenes/Level1_2.unity";
        const string Level3StubPath = "Assets/Level1_2_Core/Scenes/" + LevelHandoff.Level3StubScene + ".unity";
        const string PlayerMasterPath = "Assets/Shared/Prefabs/Player_Master.prefab";
        const string MaterialsFolder = Root + "/Resources/" + WrathMaterials.ResourcesFolder;
        const string ProfilePath = Root + "/Generated/WRATH_PostFX.asset";
        const string LibreQuakeProgs = Root + "/ThirdParty/LibreQuake/progs";

        static readonly Color FogColor = new Color(0.09f, 0.015f, 0.01f);

        // =====================================================================
        // Menus
        // =====================================================================

        [MenuItem("WRATH/Criar Cena dos Atos 1-2", false, 0)]
        public static void BuildActs12Menu()
        {
            if (!CanEditScenes()) return;
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("WRATH: ADAPT OR DIE",
                    "A cena " + ScenePath + " já existe e será recriada do zero (mudanças feitas nela serão perdidas).", "Recriar", "Cancelar"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildActs12Scene();
        }

        [MenuItem("WRATH/Jogar", false, 1)]
        public static void PlayDemo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath)) BuildActs12Menu();
            else if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            if (SceneManager.GetActiveScene().path == ScenePath) EditorApplication.EnterPlaymode();
        }

        [MenuItem("WRATH/Gerar Player_Master (prefab)", false, 10)]
        public static void BuildPlayerMasterMenu()
        {
            if (!CanEditScenes()) return;
            if (File.Exists(PlayerMasterPath) && !EditorUtility.DisplayDialog("WRATH",
                    PlayerMasterPath + " já existe e será gerado de novo (mudanças feitas à mão nele serão perdidas).", "Gerar", "Cancelar"))
                return;
            BuildPlayerMaster();
        }

        [MenuItem("WRATH/Criar Cena de Teste do Ato 3", false, 11)]
        public static void BuildLevel3StubMenu()
        {
            if (!CanEditScenes()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildLevel3Stub();
        }

        /// <summary>Monta tudo sem perguntar nada (linha de comando / CI).</summary>
        public static void BatchBuildAll()
        {
            GenerateMaterialAssets();
            BuildPlayerMaster();
            BuildLevel3Stub();
            BuildActs12Scene();
            Debug.Log("[WRATH] Prefab, cena dos Atos 1-2 e cena de teste do Ato 3 montados.");
        }

        static bool CanEditScenes()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return true;
            EditorUtility.DisplayDialog("WRATH", "Saia do Play Mode antes.", "OK");
            return false;
        }

        /// <summary>
        /// Salva cada material de WrathMaterials em Resources/WrathMaterials (só cria os que faltam; apague um .mat para regerar).
        /// Em runtime o jogo carrega esses assets; sem eles, cria os materiais na hora (funciona no editor, mas a build
        /// pode perder variantes de shader).
        /// </summary>
        [MenuItem("WRATH/Utilitários/Gerar Materiais em Resources", false, 20)]
        public static void GenerateMaterialAssets()
        {
            EnsureFolder(MaterialsFolder + "/Textures");
            int created = 0;
            foreach (var name in WrathMaterials.All)
            {
                string path = MaterialsFolder + "/" + name + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) continue;
                var m = WrathMaterials.Create(name);
                PersistTextures(m, MaterialsFolder + "/Textures");
                AssetDatabase.CreateAsset(m, path);
                created++;
            }
            AssetDatabase.SaveAssets();
            if (created > 0) Debug.Log("[WRATH] " + created + " materiais salvos em " + MaterialsFolder);
        }

        // =====================================================================
        // Cenas
        // =====================================================================

        static void BuildActs12Scene()
        {
            try
            {
                EditorUtility.DisplayProgressBar("WRATH", "Montando a cena dos Atos 1-2...", 0.3f);
                GenerateMaterialAssets();
                EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerMasterPath);
                if (prefab == null) prefab = BuildPlayerMaster();
                var profile = GetOrCreatePostFxProfile();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SetupLighting(0.9f, new Color(1f, 0.42f, 0.28f));
                AddPostFx(profile);

                var player = InstantiatePlayer(prefab, Vector3.zero, Quaternion.identity);
                var boss = CreateBoss();
                CreateGoreSystem();

                var directorGo = new GameObject("GameDirector");
                var director = directorGo.AddComponent<GameDirector>();
                director.player = player;
                director.autoStart = false;   // o Level12Flow mostra o título e começa a partida
                var flow = directorGo.AddComponent<Level12Flow>();
                flow.boss = boss;
                directorGo.AddComponent<RetroRenderSettings>();

                EditorSceneManager.SaveScene(scene, ScenePath);
                SetBuildScene(ScenePath, 0);
                Selection.activeGameObject = directorGo;
                Debug.Log("[WRATH] Cena dos Atos 1-2 criada em " + ScenePath + ". Aperte Play (ou WRATH > Jogar).");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// Cena de teste do Ato 3: corredor vermelho reto com o Spawn_Start no começo. Serve para testar a queda da arena
        /// até a cena do parceiro existir (o LevelHandoff usa esta cena quando Level3_Backrooms não está no Build Profile).
        /// </summary>
        static void BuildLevel3Stub()
        {
            EnsureFolder(Path.GetDirectoryName(Level3StubPath).Replace('\\', '/'));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerMasterPath);
            if (prefab == null) prefab = BuildPlayerMaster();
            var profile = GetOrCreatePostFxProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting(0.25f, new Color(1f, 0.3f, 0.25f));
            RenderSettings.ambientSkyColor = new Color(0.35f, 0.08f, 0.07f);
            RenderSettings.ambientEquatorColor = new Color(0.25f, 0.05f, 0.05f);
            AddPostFx(profile);

            const float length = 160f, width = 6f, height = 4f;
            var corridor = new GameObject("Corridor_STUB").transform;
            Cube(corridor, "Floor", new Vector3(0f, -0.5f, length * 0.5f - 5f), new Vector3(width, 1f, length));
            Cube(corridor, "Ceiling", new Vector3(0f, height + 0.5f, length * 0.5f - 5f), new Vector3(width, 1f, length));
            Cube(corridor, "Wall_L", new Vector3(-width * 0.5f - 0.5f, height * 0.5f, length * 0.5f - 5f), new Vector3(1f, height, length));
            Cube(corridor, "Wall_R", new Vector3(width * 0.5f + 0.5f, height * 0.5f, length * 0.5f - 5f), new Vector3(1f, height, length));
            Cube(corridor, "Wall_Back", new Vector3(0f, height * 0.5f, -5.5f), new Vector3(width, height, 1f));
            for (int i = 0; i < 8; i++)
            {
                var l = new GameObject("RedLight_" + i).AddComponent<Light>();
                l.transform.SetParent(corridor, false);
                l.transform.localPosition = new Vector3(0f, height - 0.4f, i * 20f);
                l.type = LightType.Point;
                l.color = new Color(1f, 0.15f, 0.1f);
                l.range = 18f;
                l.intensity = 6f;
            }

            var spawn = new GameObject(LevelHandoff.SpawnName).transform;
            spawn.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            var player = InstantiatePlayer(prefab, spawn.position, spawn.rotation);

            var directorGo = new GameObject("GameDirector");
            var director = directorGo.AddComponent<GameDirector>();
            director.player = player;
            director.autoStart = true;
            var retro = directorGo.AddComponent<RetroRenderSettings>();
            retro.fogColor = new Color(0.25f, 0.02f, 0.02f);
            retro.fogStart = 5f;
            retro.fogEnd = 60f;

            EditorSceneManager.SaveScene(scene, Level3StubPath);
            SetBuildScene(Level3StubPath, 1);
            Debug.Log("[WRATH] Cena de teste do Ato 3 criada em " + Level3StubPath + ".");
        }

        static void SetupLighting(float sunIntensity, Color sunColor)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.11f, 0.09f);
            RenderSettings.ambientEquatorColor = new Color(0.17f, 0.06f, 0.045f);
            RenderSettings.ambientGroundColor = new Color(0.07f, 0.025f, 0.02f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 85f;
            RenderSettings.reflectionIntensity = 0.25f;

            var group = new GameObject("Lighting").transform;
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(group, false);
            sunGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;
        }

        static void AddPostFx(VolumeProfile profile)
        {
            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            return go;
        }

        // =====================================================================
        // Player_Master
        // =====================================================================

        /// <summary>Gera (ou regera) o prefab do jogador partilhado: Shared/Prefabs/Player_Master.prefab.</summary>
        internal static GameObject BuildPlayerMaster()
        {
            EnsureFolder(Path.GetDirectoryName(PlayerMasterPath).Replace('\\', '/'));
            var go = CreatePlayer(Vector3.zero, Quaternion.identity);
            go.name = "Player_Master";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PlayerMasterPath);
            Object.DestroyImmediate(go);
            Debug.Log("[WRATH] Prefab do jogador salvo em " + PlayerMasterPath);
            return prefab;
        }

        static WrathPlayer InstantiatePlayer(GameObject prefab, Vector3 pos, Quaternion rot)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(pos, rot);
            return go.GetComponent<WrathPlayer>();
        }

        /// <summary>Instância do Player_Master na cena aberta (gera o prefab se faltar). Usado pelo construtor do Ato 3.</summary>
        internal static WrathPlayer InstantiatePlayerMaster(Vector3 pos, Quaternion rot)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerMasterPath);
            if (prefab == null) prefab = BuildPlayerMaster();
            return InstantiatePlayer(prefab, pos, rot);
        }

        static GameObject CreatePlayer(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Player");
            go.tag = "Player";
            go.layer = 2;   // Ignore Raycast: tiros/decalques do próprio jogador não batem nele
            go.transform.SetPositionAndRotation(pos, rot);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            go.AddComponent<WrathPlayer>();   // RequireComponent adiciona motor, câmera, vida, armas e parry
            go.AddComponent<AerialCombat>();  // Air Combo da espada: salvo no prefab para os números ficarem no Inspector

            var cameraRoot = Child(go.transform, "CameraRoot", new Vector3(0f, 1.65f, 0f));
            var shake = Child(cameraRoot, "Shake", Vector3.zero);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(shake, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = FogColor;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 80f;   // vertical; o PlayerCamera ajusta para 105° horizontais em runtime
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;

            // Armas (ordem = slots 1-4). Para trocar o modelo: arraste o prefab para o campo "model" da arma.
            var viewmodel = Child(camGo.transform, "Viewmodel", Vector3.zero);
            Child(viewmodel, "1_SwordOfEden", Vector3.zero).gameObject.AddComponent<SwordOfEden>();   // o modelo 3D (Resources/Models/sword_of_eden.glb) é montado em runtime
            // Modelos do LibreQuake, se estiverem no projeto. Frames no padrão do Quake: 0 = repouso, 1..N = tiro.
            // (No Quake, v_rock2 é o lança-foguetes; v_rock é o lança-granadas.)
            UseQuakeViewmodel(AddGun(viewmodel, "2_Shotgun", GunWeapon.Preset.Shotgun), "v_shot.mdl", 1, 6);
            UseQuakeViewmodel(AddGun(viewmodel, "3_Nailgun", GunWeapon.Preset.Nailgun), "v_nail.mdl", 1, 8);
            UseQuakeViewmodel(AddGun(viewmodel, "4_RocketLauncher", GunWeapon.Preset.RocketLauncher), "v_rock2.mdl", 1, 6);
            return go;
        }

        static GunWeapon AddGun(Transform viewmodel, string name, GunWeapon.Preset preset)
        {
            var gun = Child(viewmodel, name, Vector3.zero).gameObject.AddComponent<GunWeapon>();
            GunWeapon.ApplyPreset(gun, preset);
            return gun;
        }

        /// <summary>Troca o placeholder da arma pelo viewmodel .mdl importado (se existir).</summary>
        static void UseQuakeViewmodel(GunWeapon gun, string mdlFile, int fireStart, int fireCount)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(LibreQuakeProgs + "/" + mdlFile);
            if (asset == null) return;   // sem o .mdl: a arma usa o placeholder gerado em runtime

            var pivot = Child(gun.transform, "Pivot", Vector3.zero);
            var instance = PrefabUtility.InstantiatePrefab(asset, pivot) as GameObject;
            if (instance == null) instance = Object.Instantiate(asset, pivot);
            instance.name = asset.name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            gun.model = instance.transform;
            gun.holdPosition = Vector3.zero;   // o viewmodel do Quake já vem posicionado em relação ao olho
            gun.holdEuler = Vector3.zero;
            gun.kickBack *= 0.4f;              // o modelo já tem o próprio coice nos frames de tiro
            gun.mdlAnimator = instance.GetComponent<MdlAnimator>();
            gun.fireAnimation = "";
            gun.fireFrameStart = fireStart;
            gun.fireFrameCount = fireCount;

            // cano: média dos vértices mais à frente no frame de repouso
            var set = gun.mdlAnimator != null ? gun.mdlAnimator.animationSet : null;
            if (set == null || set.positions == null || set.positions.Length < set.vertexCount || set.vertexCount <= 0) return;
            float tipZ = float.MinValue;
            for (int i = 0; i < set.vertexCount; i++) tipZ = Mathf.Max(tipZ, set.positions[i].z);
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int i = 0; i < set.vertexCount; i++)
            {
                if (set.positions[i].z <= tipZ - 0.03f) continue;
                sum += set.positions[i];
                n++;
            }
            Child(instance.transform, "Muzzle", sum / Mathf.Max(1, n));
        }

        /// <summary>Se os gibs do LibreQuake estiverem no projeto, põe um GoreSystem na cena usando essas malhas.</summary>
        internal static void CreateGoreSystem()
        {
            var meshes = new List<Mesh>();
            var mats = new List<Material>();
            foreach (var file in new[] { "gib1.mdl", "gib2.mdl", "gib3.mdl" })
            {
                Mesh mesh = null;
                Material mat = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(LibreQuakeProgs + "/" + file))
                {
                    if (mesh == null && o is Mesh m) mesh = m;
                    else if (mat == null && o is Material mm) mat = mm;
                }
                if (mesh == null) continue;
                meshes.Add(mesh);
                mats.Add(mat);
            }
            if (meshes.Count == 0) return;   // sem os .mdl o GoreSystem é criado sozinho em runtime, só com primitivas
            var gore = new GameObject("[GoreSystem]").AddComponent<GoreSystem>();
            gore.extraGibMeshes = meshes.ToArray();
            gore.extraGibMaterials = mats.ToArray();
        }

        /// <summary>O Anjo. A arena (centro, raio, colunas) é passada em runtime pelo Level12Flow.</summary>
        static FallenAngelBoss CreateBoss()
        {
            var go = new GameObject("FallenAngel_Boss");
            go.transform.SetPositionAndRotation(Vector3.up * 35f, Quaternion.Euler(0f, 180f, 0f));
            var boss = go.AddComponent<FallenAngelBoss>();   // EnemyHealth vem junto (RequireComponent)
            boss.endAfterPhase1 = true;
            boss.arenaRadius = 19f;
            return boss;
        }

        /// <summary>Põe a cena na posição indicada da lista do Build Profile (índice 0 = a primeira a abrir).</summary>
        static void SetBuildScene(string path, int index)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path || !File.Exists(s.path));
            list.Insert(Mathf.Clamp(index, 0, list.Count), new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // =====================================================================
        // Assets
        // =====================================================================

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Texturas criadas em código precisam virar assets antes do material, senão a referência se perde.</summary>
        internal static void PersistTextures(Material m, string folder)
        {
            foreach (var prop in m.GetTexturePropertyNames())
            {
                var tex = m.GetTexture(prop) as Texture2D;
                if (tex == null || AssetDatabase.Contains(tex)) continue;
                string texName = string.IsNullOrEmpty(tex.name) ? m.name + prop : tex.name;
                string path = folder + "/" + texName + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(tex, path);
                    existing = tex;
                }
                m.SetTexture(prop, existing);
            }
        }

        static VolumeProfile GetOrCreatePostFxProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;

            EnsureFolder(Path.GetDirectoryName(ProfilePath).Replace('\\', '/'));
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "WRATH_PostFX";
            AssetDatabase.CreateAsset(profile, ProfilePath);

            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.82f, 0.75f));

            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);

            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(0.15f);
            color.contrast.Override(18f);
            color.saturation.Override(12f);
            color.colorFilter.Override(new Color(1f, 0.93f, 0.9f));

            var vignette = profile.Add<Vignette>();
            vignette.color.Override(new Color(0.12f, 0f, 0f));
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.45f);

            foreach (var c in profile.components)
            {
                c.name = c.GetType().Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }
    }
}
