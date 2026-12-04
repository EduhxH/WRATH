using System.Collections.Generic;
using System.Globalization;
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
using Wrath.Player;
using Wrath.Quake;
using Wrath.Weapons;

namespace Wrath.EditorTools
{
    /// <summary>
    /// Menu WRATH no editor:
    ///  - Criar Arena Demo: monta do zero a cena da demo (Círculo I — Limbo): arena octogonal, luzes, névoa,
    ///    pós-processamento, jogador com câmera e armas, o boss e o GameDirector. Salva em Assets/_Wrath/Scenes.
    ///  - Jogar Demo: abre a cena (criando se precisar) e dá Play.
    ///  - Gerar Materiais em Resources: salva os materiais do jogo como assets (necessário para builds).
    /// Tudo é placeholder procedural: troque malhas/materiais pelos modelos da equipe quando estiverem prontos.
    /// Se os .mdl do LibreQuake estiverem em ThirdParty/LibreQuake/progs, as armas e os gibs usam esses modelos.
    /// </summary>
    public static class WrathArenaBuilder
    {
        const string Root = "Assets/_Wrath";
        const string ScenePath = Root + "/Scenes/WRATH_Demo_Arena.unity";
        const string MaterialsFolder = Root + "/Resources/" + WrathMaterials.ResourcesFolder;
        const string GeneratedFolder = Root + "/Generated";
        const string EnvFolder = GeneratedFolder + "/Environment";
        const string ProfilePath = GeneratedFolder + "/WRATH_PostFX.asset";
        const string MeshesPath = GeneratedFolder + "/WRATH_ArenaMeshes.asset";
        const string LibreQuakeProgs = Root + "/ThirdParty/LibreQuake/progs";

        const float ArenaApothem = 32f;    // distância do centro até a face interna das paredes
        const float WallHeight = 18f;
        const float WallThickness = 2f;

        static readonly Color FogColor = new Color(0.09f, 0.015f, 0.01f);
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        struct EnvMats
        {
            public Material floor, wall, pillar, trim, fire, seal;
        }

        // =====================================================================
        // Menus
        // =====================================================================

        [MenuItem("WRATH/Criar Arena Demo", false, 0)]
        public static void BuildDemoArena()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("WRATH", "Saia do Play Mode antes de montar a arena.", "OK");
                return;
            }
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("WRATH: ADAPT OR DIE",
                    "A cena " + ScenePath + " já existe e será recriada do zero (mudanças feitas nela serão perdidas).", "Recriar", "Cancelar"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                EditorUtility.DisplayProgressBar("WRATH", "Gerando materiais...", 0.1f);
                GenerateMaterialAssets();
                EnsureFolder(Root + "/Scenes");
                EnsureFolder(EnvFolder);
                Meshes.Clear();
                var env = CreateEnvironmentMaterials();
                var profile = GetOrCreatePostFxProfile();

                EditorUtility.DisplayProgressBar("WRATH", "Montando a arena...", 0.4f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SetupLighting();
                var center = BuildArena(env);

                var volume = new GameObject("PostFX").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;

                var spawn = new GameObject("PlayerSpawn").transform;
                spawn.SetPositionAndRotation(new Vector3(0f, 0.05f, -22f), Quaternion.identity);
                var player = CreatePlayer(spawn);
                var boss = CreateBoss(center);
                CreateGoreSystem();

                var directorGo = new GameObject("GameDirector");
                var director = directorGo.AddComponent<GameDirector>();
                director.player = player;
                director.boss = boss;
                director.playerSpawn = spawn;
                directorGo.AddComponent<RetroRenderSettings>();

                EditorUtility.DisplayProgressBar("WRATH", "Salvando...", 0.85f);
                SaveMeshes();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddToBuildSettings(ScenePath);
                Selection.activeGameObject = directorGo;
                Debug.Log("[WRATH] Arena da demo criada em " + ScenePath + ". Aperte Play (ou WRATH > Jogar Demo).");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("WRATH/Jogar Demo", false, 1)]
        public static void PlayDemo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath)) BuildDemoArena();
            else if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            if (SceneManager.GetActiveScene().path == ScenePath) EditorApplication.EnterPlaymode();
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
        // Cena
        // =====================================================================

        static void SetupLighting()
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
            var sunGo = new GameObject("Hell Light");
            sunGo.transform.SetParent(group, false);
            sunGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.42f, 0.28f);
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;
        }

        static Transform BuildArena(EnvMats m)
        {
            var root = new GameObject("Arena").transform;
            var center = new GameObject("ArenaCenter").transform;
            center.SetParent(root, false);

            const float R = ArenaApothem, T = WallThickness, H = WallHeight;
            float tan = Mathf.Tan(22.5f * Mathf.Deg2Rad);
            float cornerDist = R / Mathf.Cos(22.5f * Mathf.Deg2Rad);

            // chão octogonal (fora das paredes é o vazio: quem escapar cai e volta pelo kill plane)
            var floor = new GameObject("Floor");
            floor.transform.SetParent(root, false);
            var floorMesh = OctagonPrism(R + T, 0f, -2f, 4f);
            floor.AddComponent<MeshFilter>().sharedMesh = floorMesh;
            floor.AddComponent<MeshRenderer>().sharedMaterial = m.floor;
            floor.AddComponent<MeshCollider>().sharedMesh = floorMesh;
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);

            // paredes, rodapé e cornija
            var walls = Group(root, "Walls");
            for (int k = 0; k < 8; k++)
            {
                Vector3 dir = Dir(k * 45f);
                Quaternion face = Quaternion.LookRotation(-dir);
                Box("Wall_" + k, walls, dir * (R + T * 0.5f) + Vector3.up * (H * 0.5f - 1f), face,
                    new Vector3(2f * (R + T) * tan + 0.2f, H, T), m.wall, 4f);
                Box("WallBase_" + k, walls, dir * (R - 0.2f) + Vector3.up * 0.6f, face,
                    new Vector3(2f * R * tan - 1f, 1.2f, 0.8f), m.trim, 2f);
                Box("Cornice_" + k, walls, dir * (R - 0.3f) + Vector3.up * (H - 2.2f), face,
                    new Vector3(2f * R * tan - 1f, 0.8f, 1.2f), m.trim, 2f);
            }

            // pilares nos cantos + braseiros
            var braziers = Group(root, "Braziers");
            for (int k = 0; k < 8; k++)
            {
                float a = 22.5f + k * 45f;
                Vector3 dir = Dir(a);
                Box("CornerPillar_" + k, walls, dir * (cornerDist - 0.6f) + Vector3.up * (H * 0.5f - 1f), Quaternion.LookRotation(-dir),
                    new Vector3(3f, H + 2f, 3f), m.pillar, 3f);
                Brazier(braziers, dir * (cornerDist - 4f), m, k);
            }

            // diagonais: pilar quebrado (cobertura) + rampa + plataforma elevada
            var props = Group(root, "Cover");
            float[] pillarHeights = { 2f, 4.5f, 3f, 6.5f };
            for (int k = 0; k < 4; k++)
            {
                float a = 45f + k * 90f;
                Vector3 dir = Dir(a);
                Quaternion face = Quaternion.LookRotation(dir);
                Vector3 side = face * Vector3.right;

                float h = pillarHeights[k];
                Quaternion pr = Quaternion.Euler(0f, a + 45f, 0f);
                Box("BrokenPillar_" + k, props, dir * 12f + Vector3.up * (h * 0.5f), pr, new Vector3(2.6f, h, 2.6f), m.pillar, 3f);
                Box("PillarCap_" + k, props, dir * 12f + Vector3.up * (h + 0.2f), pr, new Vector3(3.2f, 0.4f, 3.2f), m.trim, 2f);

                const float top = 4f;
                Box("Platform_" + k, props, dir * 25f + Vector3.up * (top - 0.5f), face, new Vector3(9f, 1f, 6f), m.trim, 2f);
                Box("PlatformLegA_" + k, props, dir * 26f + side * 3.5f + Vector3.up * ((top - 1f) * 0.5f), face, new Vector3(1f, top - 1f, 1f), m.pillar, 3f);
                Box("PlatformLegB_" + k, props, dir * 26f - side * 3.5f + Vector3.up * ((top - 1f) * 0.5f), face, new Vector3(1f, top - 1f, 1f), m.pillar, 3f);

                Vector3 bottom = dir * 16f, high = dir * 22.2f + Vector3.up * top;
                Vector3 along = high - bottom;
                Quaternion rr = Quaternion.LookRotation(along.normalized, Vector3.up);
                const float thick = 0.5f;
                Vector3 mid = (bottom + high) * 0.5f - (rr * Vector3.up) * (thick * 0.5f);
                Box("Ramp_" + k, props, mid, rr, new Vector3(4f, thick, along.magnitude + 0.4f), m.floor, 4f);
            }

            // altares baixos nos eixos (cobertura para slide), menos atrás do spawn
            float[] altarAngles = { 0f, 90f, 270f };
            for (int i = 0; i < altarAngles.Length; i++)
            {
                Vector3 dir = Dir(altarAngles[i]);
                Quaternion face = Quaternion.LookRotation(dir);
                Box("Altar_" + i, props, dir * 19f + Vector3.up * 0.55f, face, new Vector3(3.2f, 1.1f, 1.6f), m.pillar, 2f);
                Box("AltarTop_" + i, props, dir * 19f + Vector3.up * 1.22f, face, new Vector3(3.6f, 0.25f, 2f), m.trim, 2f);
            }

            // selo de 9 pontas no centro (9 círculos) + luz vermelha
            var seal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            seal.name = "Seal";
            Object.DestroyImmediate(seal.GetComponent<Collider>());
            seal.transform.SetParent(root, false);
            seal.transform.SetPositionAndRotation(new Vector3(0f, 0.015f, 0f), Quaternion.Euler(90f, 0f, 0f));
            seal.transform.localScale = new Vector3(16f, 16f, 1f);
            var sealRenderer = seal.GetComponent<MeshRenderer>();
            sealRenderer.sharedMaterial = m.seal;
            sealRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var sealLightGo = new GameObject("SealLight");
            sealLightGo.transform.SetParent(root, false);
            sealLightGo.transform.position = new Vector3(0f, 3f, 0f);
            var sealLight = sealLightGo.AddComponent<Light>();
            sealLight.type = LightType.Point;
            sealLight.color = new Color(1f, 0.12f, 0.06f);
            sealLight.range = 24f;
            sealLight.intensity = 16f;
            sealLight.shadows = LightShadows.None;
            var flicker = sealLightGo.AddComponent<LightFlicker>();
            flicker.amount = 0.12f;
            flicker.speed = 1.5f;

            return center;
        }

        static void Brazier(Transform parent, Vector3 pos, EnvMats m, int index)
        {
            var root = new GameObject("Brazier_" + index).transform;
            root.SetParent(parent, false);
            root.position = pos;
            Box("Base", root, pos + Vector3.up * 0.7f, Quaternion.identity, new Vector3(1.1f, 1.4f, 1.1f), m.trim, 2f);
            Box("Bowl", root, pos + Vector3.up * 1.5f, Quaternion.Euler(0f, 45f, 0f), new Vector3(1.4f, 0.25f, 1.4f), m.trim, 2f);
            var fire = Box("Fire", root, pos + Vector3.up * 1.95f, Quaternion.Euler(35f, 45f, 30f), new Vector3(0.65f, 0.65f, 0.65f), m.fire, 1f, false);
            fire.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(fire, 0);   // a chama pulsa: não pode ser estática

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = pos + Vector3.up * 2.8f;
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.5f, 0.18f);
            l.range = 20f;
            l.intensity = 14f;
            l.shadows = LightShadows.None;
            var flicker = lightGo.AddComponent<LightFlicker>();
            flicker.pulseTarget = fire.transform;
        }

        internal static WrathPlayer CreatePlayer(Transform spawn)
        {
            var go = new GameObject("Player");
            go.tag = "Player";
            go.layer = 2;   // Ignore Raycast: tiros/decalques do próprio jogador não batem nele
            go.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            var player = go.AddComponent<WrathPlayer>();   // RequireComponent adiciona motor, câmera, vida, armas e parry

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

            // Armas na cena (ordem = slots 1-4). Para trocar o modelo: arraste o prefab para o campo "model" da arma.
            var viewmodel = Child(camGo.transform, "Viewmodel", Vector3.zero);
            Child(viewmodel, "1_SwordOfEden", Vector3.zero).gameObject.AddComponent<SwordOfEden>();   // o modelo 3D (Resources/Models/sword_of_eden.glb) é montado em runtime
            // Modelos do LibreQuake, se estiverem no projeto. Frames no padrão do Quake: 0 = repouso, 1..N = tiro.
            // (No Quake, v_rock2 é o lança-foguetes; v_rock é o lança-granadas.)
            UseQuakeViewmodel(AddGun(viewmodel, "2_Shotgun", GunWeapon.Preset.Shotgun), "v_shot.mdl", 1, 6);
            UseQuakeViewmodel(AddGun(viewmodel, "3_Nailgun", GunWeapon.Preset.Nailgun), "v_nail.mdl", 1, 8);
            UseQuakeViewmodel(AddGun(viewmodel, "4_RocketLauncher", GunWeapon.Preset.RocketLauncher), "v_rock2.mdl", 1, 6);
            return player;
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

        static FallenAngelBoss CreateBoss(Transform center)
        {
            var go = new GameObject("FallenAngel_Boss");
            go.transform.SetPositionAndRotation(center.position + Vector3.up * 35f, Quaternion.Euler(0f, 180f, 0f));
            var boss = go.AddComponent<FallenAngelBoss>();   // EnemyHealth vem junto (RequireComponent)
            boss.arenaCenter = center;
            boss.arenaRadius = 26f;
            return boss;
        }

        static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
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

        static Material EnvMaterial(string name, System.Func<Material> create)
        {
            string path = EnvFolder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = create();
            m.name = name;
            PersistTextures(m, EnvFolder);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static EnvMats CreateEnvironmentMaterials()
        {
            var mats = new EnvMats
            {
                floor = EnvMaterial("Env_Floor", () => WrathMaterials.Lit(Color.white, 0.18f, Color.black, FloorTexture())),
                wall = EnvMaterial("Env_Wall", () => WrathMaterials.Lit(Color.white, 0.08f, Color.black, BrickTexture())),
                pillar = EnvMaterial("Env_Pillar", () => WrathMaterials.Lit(Color.white, 0.12f, Color.black, PillarTexture())),
                trim = EnvMaterial("Env_Trim", () => WrathMaterials.Lit(Color.white, 0.45f, Color.black, TrimTexture())),
                fire = EnvMaterial("Env_Fire", () => WrathMaterials.Unlit(new Color(4f, 1.5f, 0.35f))),
                seal = EnvMaterial("Env_Seal", () => WrathMaterials.UnlitCutout(new Color(2.4f, 0.12f, 0.05f), SealTexture())),
            };
            AssetDatabase.SaveAssets();
            return mats;
        }

        static VolumeProfile GetOrCreatePostFxProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;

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

        static void SaveMeshes()
        {
            if (AssetDatabase.LoadMainAssetAtPath(MeshesPath) != null) AssetDatabase.DeleteAsset(MeshesPath);
            Mesh main = null;
            foreach (var mesh in Meshes.Values)
            {
                if (mesh == null) continue;
                if (main == null)
                {
                    main = mesh;
                    AssetDatabase.CreateAsset(mesh, MeshesPath);
                }
                else AssetDatabase.AddObjectToAsset(mesh, main);
            }
            AssetDatabase.SaveAssets();
        }

        // =====================================================================
        // Geometria
        // =====================================================================

        static Vector3 Dir(float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 size, Material mat, float texWorldSize, bool collider = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, texWorldSize);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        /// <summary>Caixa com UV em escala de mundo (a textura não estica em paredes compridas).</summary>
        static Mesh BoxMesh(Vector3 size, float texWorldSize)
        {
            string key = string.Format(CultureInfo.InvariantCulture, "Box_{0:0.##}x{1:0.##}x{2:0.##}_uv{3:0.##}", size.x, size.y, size.z, texWorldSize);
            if (Meshes.TryGetValue(key, out var cached) && cached != null) return cached;

            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);
            float s = 1f / Mathf.Max(0.01f, texWorldSize);
            Vector3 h = size * 0.5f;

            // Cross(v, u) == n  =>  ordem horária vista de fora (face da frente no Unity)
            void Face(Vector3 n, Vector3 u, Vector3 v, float hn, float hu, float hv)
            {
                int i = verts.Count;
                Vector3 c = n * hn, du = u * hu, dv = v * hv;
                verts.Add(c - du - dv); verts.Add(c - du + dv); verts.Add(c + du + dv); verts.Add(c + du - dv);
                for (int k = 0; k < 4; k++) norms.Add(n);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 2f * hv * s)); uvs.Add(new Vector2(2f * hu * s, 2f * hv * s)); uvs.Add(new Vector2(2f * hu * s, 0f));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            Face(Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y);
            Face(Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y);
            Face(Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y);
            Face(Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z);
            Face(Vector3.down, Vector3.left, Vector3.forward, h.y, h.x, h.z);

            var mesh = new Mesh { name = key };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Meshes[key] = mesh;
            return mesh;
        }

        /// <summary>Prisma octogonal (chão da arena). As arestas ficam alinhadas às paredes (normais em k*45°).</summary>
        static Mesh OctagonPrism(float apothem, float yTop, float yBottom, float texWorldSize)
        {
            float cornerR = apothem / Mathf.Cos(22.5f * Mathf.Deg2Rad);
            float s = 1f / texWorldSize;
            var corners = new Vector3[8];
            for (int k = 0; k < 8; k++) corners[k] = Dir(22.5f + k * 45f) * cornerR;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // topo
            int top = verts.Count;
            verts.Add(new Vector3(0f, yTop, 0f));
            for (int k = 0; k < 8; k++) verts.Add(corners[k] + Vector3.up * yTop);
            for (int k = 0; k < 9; k++) { norms.Add(Vector3.up); uvs.Add(new Vector2(verts[top + k].x, verts[top + k].z) * s); }
            for (int k = 0; k < 8; k++) { tris.Add(top); tris.Add(top + 1 + k); tris.Add(top + 1 + (k + 1) % 8); }

            // base
            int bottom = verts.Count;
            verts.Add(new Vector3(0f, yBottom, 0f));
            for (int k = 0; k < 8; k++) verts.Add(corners[k] + Vector3.up * yBottom);
            for (int k = 0; k < 9; k++) { norms.Add(Vector3.down); uvs.Add(new Vector2(verts[bottom + k].x, verts[bottom + k].z) * s); }
            for (int k = 0; k < 8; k++) { tris.Add(bottom); tris.Add(bottom + 1 + (k + 1) % 8); tris.Add(bottom + 1 + k); }

            // laterais
            float edge = Vector3.Distance(corners[0], corners[1]);
            for (int k = 0; k < 8; k++)
            {
                Vector3 a = corners[k], b = corners[(k + 1) % 8];
                Vector3 n = Dir(45f + k * 45f);
                int i = verts.Count;
                verts.Add(b + Vector3.up * yBottom); verts.Add(b + Vector3.up * yTop); verts.Add(a + Vector3.up * yTop); verts.Add(a + Vector3.up * yBottom);
                for (int j = 0; j < 4; j++) norms.Add(n);
                uvs.Add(new Vector2(0f, yBottom * s)); uvs.Add(new Vector2(0f, yTop * s)); uvs.Add(new Vector2(edge * s, yTop * s)); uvs.Add(new Vector2(edge * s, yBottom * s));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            var mesh = new Mesh { name = "ArenaFloor_Octagon" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Meshes[mesh.name] = mesh;
            return mesh;
        }

        // =====================================================================
        // Texturas procedurais (pixeladas, filtro "nearest")
        // =====================================================================

        static Texture2D MakeTexture(string name, int w, int h, System.Func<int, int, Color> pixel, bool mips = true, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mips) { name = name, filterMode = FilterMode.Point, wrapMode = wrap, anisoLevel = 0 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x, y);
            t.SetPixels(px);
            t.Apply(mips, false);
            return t;
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        /// <summary>Value noise que repete a cada "size" pixels (textura sem emenda).</summary>
        static float TileNoise(int x, int y, int size, int cell, int seed)
        {
            int cells = Mathf.Max(1, size / cell);
            float fx = (float)x / cell, fy = (float)y / cell;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Hash(Mod(x0, cells), Mod(y0, cells), seed), b = Hash(Mod(x0 + 1, cells), Mod(y0, cells), seed);
            float c = Hash(Mod(x0, cells), Mod(y0 + 1, cells), seed), d = Hash(Mod(x0 + 1, cells), Mod(y0 + 1, cells), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static Texture2D FloorTexture()
        {
            const int S = 64;
            return MakeTexture("Tex_Floor", S, S, (x, y) =>
            {
                int tx = x / 32, ty = y / 32, lx = x % 32, ly = y % 32;
                if (lx < 2 || ly < 2) return new Color(0.055f, 0.04f, 0.04f);
                float slab = Hash(tx, ty, 11);
                Color c = Color.Lerp(new Color(0.19f, 0.16f, 0.15f), new Color(0.29f, 0.24f, 0.21f), slab);
                c *= 0.78f + 0.3f * Hash(x, y, 12) + 0.25f * (TileNoise(x, y, S, 8, 13) - 0.5f);
                if (lx == 2 || ly == 2) c *= 1.25f;
                if (lx == 31 || ly == 31) c *= 0.7f;
                float stain = TileNoise(x, y, S, 16, 14);   // sangue seco
                if (stain > 0.68f) c = Color.Lerp(c, new Color(0.22f, 0.03f, 0.025f), Mathf.Clamp01((stain - 0.68f) * 6f));
                c.a = 1f;
                return c;
            });
        }

        static Texture2D BrickTexture()
        {
            const int S = 64;
            return MakeTexture("Tex_Wall", S, S, (x, y) =>
            {
                int row = y / 16;
                int shifted = Mod(x + (row % 2) * 16, S);
                int lx = shifted % 32, ly = y % 16;
                if (lx < 2 || ly < 2) return new Color(0.05f, 0.03f, 0.03f);
                Color c = Color.Lerp(new Color(0.2f, 0.075f, 0.06f), new Color(0.33f, 0.13f, 0.095f), Hash(shifted / 32, row, 21));
                c *= 0.75f + 0.35f * Hash(x, y, 22);
                if (ly == 15) c *= 1.2f;
                if (ly == 2 || lx == 31) c *= 0.7f;
                c.a = 1f;
                return c;
            });
        }

        static Texture2D PillarTexture()
        {
            const int S = 64;
            return MakeTexture("Tex_Pillar", S, S, (x, y) =>
            {
                float flute = Mathf.Abs(Mathf.Sin((x + 0.5f) / S * Mathf.PI * 4f));
                Color c = new Color(0.34f, 0.31f, 0.28f) * (0.55f + 0.45f * flute) * (0.85f + 0.25f * Hash(x, y, 31));
                int band = y % 32;
                if (band < 3) c *= 0.55f;
                else if (band == 3) c *= 1.2f;
                if (TileNoise(x, y, S, 8, 32) > 0.78f) c *= 0.6f;
                c.a = 1f;
                return c;
            });
        }

        static Texture2D TrimTexture()
        {
            const int S = 64;
            return MakeTexture("Tex_Trim", S, S, (x, y) =>
            {
                int lx = x % 32, ly = y % 32;
                Color c = Color.Lerp(new Color(0.16f, 0.1f, 0.06f), new Color(0.3f, 0.2f, 0.1f), TileNoise(x, y, S, 16, 42)) * (0.8f + 0.3f * Hash(x, y, 41));
                if (lx == 0 || ly == 0) c *= 0.4f;
                else if (lx == 1 || ly == 1) c *= 1.35f;
                bool rivetX = (lx >= 4 && lx <= 5) || (lx >= 26 && lx <= 27);
                bool rivetY = (ly >= 4 && ly <= 5) || (ly >= 26 && ly <= 27);
                if (rivetX && rivetY) c = new Color(0.55f, 0.42f, 0.25f);
                c.a = 1f;
                return c;
            });
        }

        /// <summary>Selo: anéis, runas e uma estrela de 9 pontas (os 9 círculos).</summary>
        static Texture2D SealTexture()
        {
            const int S = 128;
            return MakeTexture("Tex_Seal", S, S, (x, y) =>
            {
                float u = (x + 0.5f) / S - 0.5f, v = (y + 0.5f) / S - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v);
                bool on = Mathf.Abs(r - 0.47f) < 0.012f || Mathf.Abs(r - 0.43f) < 0.006f || Mathf.Abs(r - 0.3f) < 0.008f;
                if (!on && r > 0.325f && r < 0.415f)
                {
                    float ang = Mathf.Atan2(v, u) / (Mathf.PI * 2f) + 0.5f;
                    int sector = Mathf.FloorToInt(ang * 27f);
                    float inSector = ang * 27f - sector;
                    int gx = Mathf.FloorToInt(inSector * 3f);
                    int gy = Mathf.FloorToInt((r - 0.325f) / 0.09f * 4f);
                    on = inSector > 0.15f && inSector < 0.85f && Hash(sector * 7 + gx, gy, 51) > 0.45f;
                }
                if (!on && r < 0.3f) on = StarDistance(u, v, 0.295f, 9, 4) < 0.007f;
                return on ? Color.white : new Color(1f, 1f, 1f, 0f);
            }, false, TextureWrapMode.Clamp);
        }

        static float StarDistance(float px, float py, float radius, int points, int step)
        {
            float best = float.MaxValue;
            var p = new Vector2(px, py);
            for (int i = 0; i < points; i++)
            {
                float a0 = Mathf.PI * 0.5f + i * Mathf.PI * 2f / points;
                float a1 = Mathf.PI * 0.5f + ((i + step) % points) * Mathf.PI * 2f / points;
                var a = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
                var b = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
