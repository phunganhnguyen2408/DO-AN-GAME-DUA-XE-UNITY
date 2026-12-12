#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexCircuitVR.Editor
{
    public static class ApexCircuitSceneBuilder
    {
        private const string MaterialsDir = "Assets/Materials";
        private const string GeneratedAssetsDir = "Assets/Materials/Generated";

        private const float TrackWidth = 14f;
        private const float TrackHeightY = 0.05f;
        private const float CurbWidth = 1.05f;
        private const float BarrierHeight = 1.2f;
        private const int SplineSamples = 260;

        private static bool isBuildingMap2 = false;

        // Map 1: Sleek elongated U-shaped racing circuit with sweeping hairpin & S-chicane
        private static readonly Vector3[] TrackControlPoints =
        {
            new Vector3( 46f, 0f, -35f), // 0: Main straight entry
            new Vector3( 46f, 0f,   5f), // 1: Start/Finish straight
            new Vector3( 46f, 0f,  48f), // 2: End of main straight
            new Vector3( 30f, 0f,  74f), // 3: North hairpin entry
            new Vector3( -4f, 0f,  78f), // 4: North apex
            new Vector3(-36f, 0f,  62f), // 5: North-West sweeping curve
            new Vector3(-44f, 0f,  30f), // 6: Waterfall cliff overlook
            new Vector3(-32f, 0f,   2f), // 7: Bridge_Arch straight
            new Vector3(-48f, 0f, -28f), // 8: West S-bend
            new Vector3(-44f, 0f, -62f), // 9: South-West hairpin
            new Vector3( -2f, 0f, -76f), // 10: Wide South U-turn apex
            new Vector3( 36f, 0f, -62f)  // 11: Final corner onto main straight
        };

        // Map 2: Mountain Pass technical circuit with high-speed chicanes & hairpins
        private static readonly Vector3[] Map2ControlPoints =
        {
            new Vector3( 52f, 0f, -45f),
            new Vector3( 52f, 0f,  15f),
            new Vector3( 44f, 0f,  68f),
            new Vector3( 10f, 0f,  84f),
            new Vector3(-18f, 0f,  52f),
            new Vector3(-48f, 0f,  65f),
            new Vector3(-68f, 0f,  28f),
            new Vector3(-38f, 0f,   0f),
            new Vector3(-66f, 0f, -34f),
            new Vector3(-42f, 0f, -74f),
            new Vector3(  4f, 0f, -82f),
            new Vector3( 42f, 0f, -68f)
        };

        private struct TrackSample
        {
            public Vector3 center;
            public Vector3 forward;
            public Vector3 right;
        }

        [MenuItem("Tools/ApexCircuitVR/Generate Complete Scene")]
        public static void GenerateCompleteSceneMenu()
        {
            isBuildingMap2 = false;
            BuildCompleteScene();
        }

        [MenuItem("ApexCircuitVR/Build Full Scene (Map 1)")]
        public static void BuildFullSceneMenu()
        {
            isBuildingMap2 = false;
            BuildCompleteScene();
        }

        [MenuItem("ApexCircuitVR/Build Both Maps (Map 1 & Map 2)")]
        public static void BuildBothMapsMenu()
        {
            isBuildingMap2 = false;
            BuildCompleteScene();
            Debug.Log("[ApexCircuitVR] Đã dựng xong Map 1 (Chuyển Ban Ngày / Ban Đêm trực tiếp trong game)!");
        }

        public static void BuildCompleteScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            EnsureFolders();
            EnsureTagsExist(new[] { "Road", "OffRoad", "OffRoad_Zone" });

            Vector3[] activePoints = isBuildingMap2 ? Map2ControlPoints : TrackControlPoints;
            List<TrackSample> samples = SampleClosedSpline(activePoints, SplineSamples);

            var mats = CreateAllURPMaterials();
#if UNITY_6000_0_OR_NEWER
            PhysicsMaterial roadPhysMat = CreateRoadPhysicsMaterial();
#else
            PhysicMaterial roadPhysMat = CreateRoadPhysicsMaterial();
#endif

            GameObject envRoot = new GameObject("Terrain_Environment");
            Terrain terrain = CreateProceduralTerrain(envRoot.transform, samples, mats);

            CreateTrackMeshObject(envRoot.transform, samples, mats.road, roadPhysMat);
            CreateCurbsAndBarriers(envRoot.transform, samples, mats);
            Transform startFinishGate = CreateStartFinishArch(envRoot.transform, samples[16], mats);
            CreateGrandstands(envRoot.transform, mats);
            List<Transform> checkpointGates = CreateCheckpoints(envRoot.transform, samples);

            CreateBridgeArch(envRoot.transform, samples[152], mats);
            var waterRefs = CreateWaterfallAndPonds(envRoot.transform, terrain, mats);
            var floraRefs = CreatePineTreesAndDeer(envRoot.transform, terrain, samples, mats);
            CreateOffRoadZones(envRoot.transform);
            CreatePitGarageAndShowcase(envRoot.transform, samples[16], mats);

            foreach (string extra in new[] { "AI_Bot_Cars", "AI_Waypoints", "Minimap Camera", "Apex_Mode_UI" })
            {
                GameObject old = GameObject.Find(extra);
                if (old != null) Object.DestroyImmediate(old);
            }

            List<Transform> aiWaypoints = CreateAIWaypoints(envRoot.transform, samples);

            GameObject managersRoot = new GameObject("Race_Managers");
            CheckpointManager checkpointMgr = managersRoot.AddComponent<CheckpointManager>();
            EnvironmentEffects envEffects = managersRoot.AddComponent<EnvironmentEffects>();
            RaceUIManager uiManager = managersRoot.AddComponent<RaceUIManager>();

            TrackSample startSample = samples[12];
            Vector3 carSpawnPos = startSample.center - startSample.right * 2.5f + Vector3.up * 0.35f;
            Quaternion carSpawnRot = Quaternion.LookRotation(startSample.forward, Vector3.up);

            CarController playerCar = CreatePlayerCar(carSpawnPos, carSpawnRot, mats, checkpointMgr);
            CameraAndVRRig camRig = CreateCameraAndVRRig(playerCar);

            GameObject botsRoot = new GameObject("AI_Bot_Cars");
            TrackSample row2Sample = samples[9];
            AIBotController bot1 = CreateAIBotCar(botsRoot.transform, "Bot_1_Blue", startSample.center + startSample.right * 2.5f + Vector3.up * 0.35f, carSpawnRot, new Color(0.12f, 0.36f, 0.90f), mats, aiWaypoints, checkpointMgr);
            AIBotController bot2 = CreateAIBotCar(botsRoot.transform, "Bot_2_Yellow", row2Sample.center - row2Sample.right * 2.5f + Vector3.up * 0.35f, Quaternion.LookRotation(row2Sample.forward, Vector3.up), new Color(0.95f, 0.82f, 0.12f), mats, aiWaypoints, checkpointMgr);
            AIBotController bot3 = CreateAIBotCar(botsRoot.transform, "Bot_3_Orange", row2Sample.center + row2Sample.right * 2.5f + Vector3.up * 0.35f, Quaternion.LookRotation(row2Sample.forward, Vector3.up), new Color(0.95f, 0.45f, 0.08f), mats, aiWaypoints, checkpointMgr);

            RaceModeAndGarageManager garageMgr = managersRoot.AddComponent<RaceModeAndGarageManager>();
            garageMgr.cars.Add(new RaceModeAndGarageManager.RaceCarEntry { label = "Player", carObject = playerCar.gameObject, paintColor = Color.red, isPlayer = true });
            garageMgr.cars.Add(new RaceModeAndGarageManager.RaceCarEntry { label = "Bot 1", carObject = bot1.gameObject, paintColor = new Color(0.12f, 0.36f, 0.90f), isPlayer = false });
            garageMgr.cars.Add(new RaceModeAndGarageManager.RaceCarEntry { label = "Bot 2", carObject = bot2.gameObject, paintColor = new Color(0.95f, 0.82f, 0.12f), isPlayer = false });
            garageMgr.cars.Add(new RaceModeAndGarageManager.RaceCarEntry { label = "Bot 3", carObject = bot3.gameObject, paintColor = new Color(0.95f, 0.45f, 0.08f), isPlayer = false });
            Transform chassisT = playerCar.transform.Find("Car_Visuals/Chassis_Main");
            if (chassisT != null) garageMgr.playerChassisRenderer = chassisT.GetComponent<Renderer>();
            garageMgr.playerCarController = playerCar;

            VRViewAndCockpitSwitcher vrSwitcher = managersRoot.AddComponent<VRViewAndCockpitSwitcher>();
            vrSwitcher.cameraAndVRRig = camRig;
            vrSwitcher.cockpitSeatAnchor = camRig.cockpitSeatAnchor;

            SetupMinimapCamera();

            checkpointMgr.totalLaps = 3;
            checkpointMgr.playerCar = playerCar;
            checkpointMgr.startFinishLine = startFinishGate;
            checkpointMgr.checkpoints = checkpointGates;
            checkpointMgr.aiBots = new List<AIBotController> { bot1, bot2, bot3 };

            envEffects.waterfallRenderer = waterRefs.waterfallRenderer;
            envEffects.waterfallSecondaryRenderer = waterRefs.waterfallSecondaryRenderer;
            envEffects.waterfallCrestRenderer = waterRefs.waterfallCrestRenderer;
            envEffects.waterfallFoamRingRenderer = waterRefs.foamRingRenderer;
            envEffects.waterfallSplashParticles = waterRefs.splashParticles;
            envEffects.waterfallMistParticles = waterRefs.mistParticles;
            envEffects.pondWaterRenderer = waterRefs.pondRenderer;
            envEffects.riverWaterRenderer = waterRefs.riverRenderer;
            envEffects.waterfallAudioSource = waterRefs.waterfallAudioSource;
            envEffects.deerAgents = floraRefs.deerAgents;
            envEffects.pineTreeCanopies = floraRefs.canopies;
            envEffects.playerCar = playerCar;

            uiManager.carController = playerCar;
            uiManager.checkpointManager = checkpointMgr;
            uiManager.cameraAndVRRig = camRig;
            uiManager.environmentEffects = envEffects;

            SetupSkyAndLighting(mats.skybox);
            FrameSceneViewCamera();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var activeScene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);

            string targetScenePath = "Assets/Scenes/SampleScene.unity";
            EditorSceneManager.SaveScene(activeScene, targetScenePath);

            var buildScenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(targetScenePath, true)
            };
            EditorBuildSettings.scenes = buildScenes.ToArray();

            Debug.Log($"[ApexCircuitVR] Scene generated and saved to {targetScenePath}!");
        }

        private static void EnsureFolders()
        {
            CreateFolderIfMissing("Assets", "_Scripts");
            CreateFolderIfMissing("Assets/_Scripts", "Editor");
            CreateFolderIfMissing("Assets", "Materials");
            CreateFolderIfMissing(MaterialsDir, "Generated");
            CreateFolderIfMissing("Assets", "Prefabs");
            CreateFolderIfMissing("Assets", "Scenes");
        }

        private static void CreateFolderIfMissing(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, folderName);
        }

        private static void EnsureTagsExist(string[] tags)
        {
            SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");

            foreach (string tag in tags)
            {
                bool found = false;
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                    tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tag;
                }
            }
            tagManager.ApplyModifiedProperties();
        }

        private struct MaterialSet
        {
            public Material skybox;
            public Material road;
            public Material curbRed;
            public Material curbWhite;
            public Material barrier;
            public Material barrierPost;
            public Material fenceB40;
            public Material carBody;
            public Material carAccent;
            public Material rim;
            public Material water;
            public Material grass;
            public Material rock;
            public Material wetRock;
            public Material wood;
            public Material waterfall;
            public Material waterfallFoam;
            public Material waterfallFoamRing;
            public Material particleSplash;
            public Material particleMist;
            public Material foliage;
            public Material foliageLight;
            public Material deer;
            public Material tire;
            public Material glass;
            public Material checkered;
            public Material grandstand;
            public Material seatRed;
            public Material seatBlue;
            public Material headlight;
            public Material taillight;
            public Texture2D texDirt;
            public Texture2D texGrass;
            public Texture2D texRock;
        }

        private static MaterialSet CreateAllURPMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");

            Shader urpParticle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpParticle == null) urpParticle = urpLit;

            var set = new MaterialSet();

            Texture2D roadTex = CreateRoadTexture();
            Texture2D waterfallTex = CreateWaterfallTexture();
            Texture2D waterfallFoamTex = CreateWaterfallFoamTexture();
            Texture2D foamRingTex = CreateFoamRingTexture();
            Texture2D waterSurfaceTex = CreateWaterSurfaceTexture();
            Texture2D waterNormalTex = CreateWaterNormalMap();
            Texture2D softParticleTex = CreateSoftParticleTexture();
            Texture2D b40FenceTex = CreateB40FenceTexture();
            Texture2D checkerTex = CreateCheckerTexture();
            set.texDirt = CreateMultiOctaveTexture("Tex_Dirt", new Color(0.32f, 0.27f, 0.21f), new Color(0.22f, 0.18f, 0.14f), 0.08f);
            set.texGrass = CreateMultiOctaveTexture("Tex_Grass", new Color(0.32f, 0.52f, 0.20f), new Color(0.44f, 0.64f, 0.27f), 0.08f);
            set.texRock = CreateMultiOctaveTexture("Tex_Rock", new Color(0.34f, 0.33f, 0.32f), new Color(0.50f, 0.48f, 0.45f), 0.14f);

            set.skybox = CreateProceduralSkyboxMaterial();
            set.road = CreateOrUpdateLitMat("Mat_Road", urpLit, Color.white, 0.18f, 0f, roadTex);
            set.curbRed = CreateOrUpdateLitMat("Mat_CurbRed", urpLit, new Color(0.84f, 0.12f, 0.10f), 0.28f, 0f, null);
            set.curbWhite = CreateOrUpdateLitMat("Mat_CurbWhite", urpLit, new Color(0.92f, 0.92f, 0.90f), 0.28f, 0f, null);
            set.barrier = CreateOrUpdateLitMat("Mat_Barrier", urpLit, new Color(0.70f, 0.71f, 0.72f), 0.15f, 0f, null);
            set.barrierPost = CreateOrUpdateLitMat("Mat_BarrierPost", urpLit, new Color(0.38f, 0.40f, 0.43f), 0.25f, 0.3f, null);
            set.fenceB40 = CreateCutoutLitMat("Mat_B40Fence", urpLit, new Color(0.78f, 0.80f, 0.82f, 1f), b40FenceTex);
            set.carBody = CreateOrUpdateLitMat("Mat_CarBody", urpLit, new Color(0.88f, 0.10f, 0.12f), 0.88f, 0.68f, null);
            set.carAccent = CreateOrUpdateLitMat("Mat_CarAccent", urpLit, new Color(0.10f, 0.11f, 0.13f), 0.65f, 0.45f, null);
            set.rim = CreateOrUpdateLitMat("Mat_Rim", urpLit, new Color(0.82f, 0.84f, 0.88f), 0.9f, 0.9f, null);
            set.grass = CreateOrUpdateLitMat("Mat_Grass", urpLit, new Color(0.24f, 0.48f, 0.17f), 0.04f, 0f, set.texGrass);
            set.rock = CreateOrUpdateLitMat("Mat_Rock", urpLit, new Color(0.46f, 0.44f, 0.41f), 0.10f, 0f, set.texRock);
            set.wetRock = CreateOrUpdateLitMat("Mat_WetRock", urpLit, new Color(0.24f, 0.25f, 0.26f), 0.72f, 0.06f, set.texRock);
            set.wood = CreateOrUpdateLitMat("Mat_Wood", urpLit, new Color(0.35f, 0.21f, 0.11f), 0.12f, 0f, null);
            set.foliage = CreateOrUpdateLitMat("Mat_Foliage", urpLit, new Color(0.09f, 0.28f, 0.11f), 0.08f, 0f, null);
            set.foliageLight = CreateOrUpdateLitMat("Mat_FoliageLight", urpLit, new Color(0.14f, 0.38f, 0.15f), 0.08f, 0f, null);
            set.deer = CreateOrUpdateLitMat("Mat_Deer", urpLit, new Color(0.58f, 0.36f, 0.19f), 0.18f, 0f, null);
            set.tire = CreateOrUpdateLitMat("Mat_Tire", urpLit, new Color(0.07f, 0.07f, 0.08f), 0.20f, 0f, null);
            set.glass = CreateOrUpdateLitMat("Mat_Glass", urpLit, new Color(0.08f, 0.14f, 0.22f), 0.95f, 0.2f, null);
            set.checkered = CreateOrUpdateLitMat("Mat_Checkered", urpLit, Color.white, 0.30f, 0f, checkerTex);
            set.grandstand = CreateOrUpdateLitMat("Mat_Grandstand", urpLit, new Color(0.45f, 0.47f, 0.50f), 0.22f, 0.15f, null);
            set.seatRed = CreateOrUpdateLitMat("Mat_SeatRed", urpLit, new Color(0.75f, 0.16f, 0.16f), 0.35f, 0f, null);
            set.seatBlue = CreateOrUpdateLitMat("Mat_SeatBlue", urpLit, new Color(0.16f, 0.38f, 0.78f), 0.35f, 0f, null);

            set.headlight = CreateEmissiveLitMat("Mat_Headlight", urpLit, Color.white, new Color(1f, 0.96f, 0.85f) * 2.2f);
            set.taillight = CreateEmissiveLitMat("Mat_Taillight", urpLit, Color.red, new Color(1f, 0.12f, 0.08f) * 2.5f);

            Shader waterShader = Shader.Find("ApexCircuitVR/URP_RealisticWater");
            if (waterShader != null)
            {
                set.water = CreateCustomWaterMat("Mat_Water", waterShader, waterSurfaceTex, waterNormalTex);
            }
            else
            {
                set.water = CreateTransparentLitMat("Mat_Water", urpLit, new Color(0.14f, 0.65f, 0.82f, 0.78f), 0.94f, waterSurfaceTex, waterNormalTex, 0.65f);
            }

            Shader waterfallShader = Shader.Find("ApexCircuitVR/URP_RealisticWaterfall");
            if (waterfallShader != null)
            {
                set.waterfall = CreateCustomWaterfallMat("Mat_Waterfall", waterfallShader, waterfallTex, waterfallFoamTex, waterNormalTex, 1.55f);
                set.waterfallFoam = CreateCustomWaterfallMat("Mat_WaterfallFoam", waterfallShader, waterfallFoamTex, waterfallFoamTex, waterNormalTex, 2.20f);
            }
            else
            {
                set.waterfall = CreateTransparentLitMat("Mat_Waterfall", urpLit, new Color(0.86f, 0.96f, 1f, 0.90f), 0.78f, waterfallTex, waterNormalTex, 0.35f);
                set.waterfall.SetFloat("_Cull", 0f);
                set.waterfallFoam = CreateTransparentLitMat("Mat_WaterfallFoam", urpLit, new Color(0.95f, 0.99f, 1f, 0.94f), 0.60f, waterfallFoamTex);
                set.waterfallFoam.SetFloat("_Cull", 0f);
            }
            set.waterfallFoamRing = CreateTransparentLitMat("Mat_WaterfallFoamRing", urpLit, new Color(0.94f, 0.98f, 1f, 0.86f), 0.50f, foamRingTex);
            set.particleSplash = CreateParticleUnlitMat("Mat_ParticleSplash", urpParticle, new Color(0.94f, 0.99f, 1f, 0.82f), softParticleTex);
            set.particleMist = CreateParticleUnlitMat("Mat_ParticleMist", urpParticle, new Color(0.92f, 0.97f, 1f, 0.34f), softParticleTex);

            return set;
        }

        private static Material CreateProceduralSkyboxMaterial()
        {
            string path = $"{MaterialsDir}/Mat_ApexSkybox.mat";
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null) return null;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(skyShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = skyShader;
            }

            mat.SetFloat("_SunSize", 0.045f);
            mat.SetFloat("_SunSizeConvergence", 6f);
            mat.SetFloat("_AtmosphereThickness", 0.85f);
            mat.SetColor("_SkyTint", new Color(0.42f, 0.65f, 0.95f));
            mat.SetColor("_GroundColor", new Color(0.28f, 0.35f, 0.25f));
            mat.SetFloat("_Exposure", 1.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateLitMat(string name, Shader shader, Color baseColor, float smoothness, float metallic, Texture2D mainTex)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateCutoutLitMat(string name, Shader shader, Color baseColor, Texture2D mainTex)
        {
            Material mat = CreateOrUpdateLitMat(name, shader, baseColor, 0.25f, 0.5f, mainTex);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.40f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveLitMat(string name, Shader shader, Color baseColor, Color emissionColor)
        {
            Material mat = CreateOrUpdateLitMat(name, shader, baseColor, 0.9f, 0.1f, null);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateCustomWaterMat(string name, Shader shader, Texture2D surfaceTex, Texture2D normalTex)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_ShallowColor", new Color(0.12f, 0.65f, 0.78f, 0.62f));
            mat.SetColor("_DeepColor", new Color(0.02f, 0.16f, 0.34f, 0.94f));
            mat.SetColor("_SkyReflectColor", new Color(0.65f, 0.85f, 1.0f, 1.0f));
            mat.SetColor("_FoamColor", new Color(0.95f, 0.99f, 1.0f, 0.92f));
            if (surfaceTex != null) mat.SetTexture("_BaseMap", surfaceTex);
            if (normalTex != null) mat.SetTexture("_BumpMap", normalTex);
            mat.SetFloat("_BumpScale", 0.85f);
            mat.SetFloat("_RippleSpeed", 0.12f);
            mat.SetFloat("_WaveAmp", 0.025f);
            mat.SetFloat("_FoamDistance", 1.25f);
            mat.SetFloat("_FresnelPower", 3.2f);
            mat.SetFloat("_Smoothness", 128f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateCustomWaterfallMat(string name, Shader shader, Texture2D baseTex, Texture2D foamTex, Texture2D normalTex, float speed)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_WaterColor", new Color(0.18f, 0.60f, 0.86f, 0.94f));
            mat.SetColor("_FoamColor", new Color(0.97f, 0.99f, 1.0f, 0.99f));
            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            if (foamTex != null) mat.SetTexture("_FoamMap", foamTex);
            if (normalTex != null) mat.SetTexture("_BumpMap", normalTex);
            mat.SetFloat("_ScrollSpeed", speed);
            mat.SetFloat("_WaveAmp", 0.07f);
            mat.SetFloat("_FresnelPower", 2.4f);
            mat.renderQueue = (int)RenderQueue.Transparent + 1;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTransparentLitMat(string name, Shader shader, Color baseColor, float smoothness,
            Texture2D mainTex = null, Texture2D normalTex = null, float bumpScale = 0.5f)
        {
            Material mat = CreateOrUpdateLitMat(name, shader, baseColor, smoothness, 0f, mainTex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (normalTex != null)
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateParticleUnlitMat(string name, Shader shader, Color baseColor, Texture2D mainTex = null)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", baseColor);
            if (mainTex != null)
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTexture("_MainTex", mainTex);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D SaveTextureAsset(string name, Texture2D tex)
        {
            string path = $"{GeneratedAssetsDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D SaveNormalMapAsset(string name, Texture2D tex)
        {
            string path = $"{GeneratedAssetsDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D CreateRoadTexture()
        {
            int w = 256, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float grain = Mathf.PerlinNoise(x * 0.35f, y * 0.35f) * 0.055f;
                    float grooveL = Mathf.Exp(-Mathf.Pow((u - 0.30f) * 9f, 2f)) * 0.035f;
                    float grooveR = Mathf.Exp(-Mathf.Pow((u - 0.70f) * 9f, 2f)) * 0.035f;
                    float baseVal = 0.17f + grain - grooveL - grooveR;
                    Color c = new Color(baseVal, baseVal + 0.005f, baseVal + 0.012f, 1f);

                    if (u < 0.04f || u > 0.96f)
                        c = new Color(0.92f, 0.92f, 0.92f, 1f);
                    else if (Mathf.Abs(u - 0.5f) < 0.012f && (y % 96) < 52)
                        c = new Color(0.95f, 0.78f, 0.20f, 1f);

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_Road", tex);
        }

        private static Texture2D CreateWaterfallTexture()
        {
            int w = 512, h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                float angle = v * Mathf.PI * 2f;
                float cy = Mathf.Cos(angle) * 2.5f;
                float sy = Mathf.Sin(angle) * 2.5f;

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float n1 = Mathf.PerlinNoise(u * 14f + 3.1f, cy + 12f + sy * 0.45f);
                    float n2 = Mathf.PerlinNoise(u * 32f + 17.3f, cy * 1.6f + 41f - sy * 0.7f);
                    float n3 = Mathf.PerlinNoise(u * 68f + 5.7f, cy * 2.8f + 77f + sy * 1.2f);
                    float combined = n1 * 0.50f + n2 * 0.34f + n3 * 0.16f;
                    float foam = Mathf.SmoothStep(0.32f, 0.78f, combined);

                    float edgeFade = Mathf.SmoothStep(0f, 0.14f, u) * Mathf.SmoothStep(1f, 0.86f, u);
                    Color deepWater = new Color(0.16f, 0.56f, 0.82f, 0.68f * edgeFade);
                    Color whiteFoam = new Color(0.96f, 0.99f, 1f, 0.96f * edgeFade);
                    Color c = Color.Lerp(deepWater, whiteFoam, foam);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_Waterfall", tex);
        }

        private static Texture2D CreateWaterfallFoamTexture()
        {
            int w = 512, h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                float angle = v * Mathf.PI * 2f;
                float cy = Mathf.Cos(angle) * 3.2f;
                float sy = Mathf.Sin(angle) * 3.2f;

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float streak = Mathf.PerlinNoise(u * 24f + 9.2f, cy + 20f + sy * 0.6f);
                    float fine = Mathf.PerlinNoise(u * 58f + 33.4f, cy * 2.2f + 60f - sy * 0.9f);
                    float mask = Mathf.SmoothStep(0.50f, 0.80f, streak * 0.65f + fine * 0.35f);
                    float edgeFade = Mathf.SmoothStep(0f, 0.18f, u) * Mathf.SmoothStep(1f, 0.82f, u);
                    Color c = new Color(0.97f, 0.99f, 1f, mask * edgeFade * 0.90f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_WaterfallFoam", tex);
        }

        private static Texture2D CreateFoamRingTexture()
        {
            int w = 256, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                float ny = ((float)y / (h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / (w - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float noise = Mathf.PerlinNoise(Mathf.Cos(ang) * 2.5f + 5f + r * 3f, Mathf.Sin(ang) * 2.5f + 5f + r * 3f);
                    float ring = Mathf.SmoothStep(1f, 0.18f, r) * Mathf.SmoothStep(0.35f, 0.78f, noise + (1f - r) * 0.45f);
                    tex.SetPixel(x, y, new Color(0.96f, 0.99f, 1f, Mathf.Clamp01(ring * 0.92f)));
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_FoamRing", tex);
        }

        private static Texture2D CreateWaterSurfaceTexture()
        {
            int w = 256, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n1 = Mathf.PerlinNoise(x * 0.055f + 2f, y * 0.055f + 2f);
                    float n2 = Mathf.PerlinNoise(x * 0.12f + 19f, y * 0.12f + 19f);
                    float caustic = Mathf.Pow(Mathf.Clamp01(n1 * 0.6f + n2 * 0.4f), 2.1f);
                    Color c = Color.Lerp(new Color(0.10f, 0.46f, 0.68f, 0.78f), new Color(0.45f, 0.82f, 0.95f, 0.88f), caustic);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_WaterSurface", tex);
        }

        private static Texture2D CreateWaterNormalMap()
        {
            int w = 256, h = 256;
            float[,] height = new float[w, h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float v = (float)y / h;
                    float w1 = Mathf.PerlinNoise(u * 10f + 4f, v * 10f + 4f);
                    float w2 = Mathf.PerlinNoise(u * 24f + 31f, v * 24f + 31f) * 0.5f;
                    height[x, y] = w1 + w2;
                }
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            float strength = 3.2f;
            for (int y = 0; y < h; y++)
            {
                int ym = (y - 1 + h) % h;
                int yp = (y + 1) % h;
                for (int x = 0; x < w; x++)
                {
                    int xm = (x - 1 + w) % w;
                    int xp = (x + 1) % w;
                    float dx = (height[xp, y] - height[xm, y]) * strength;
                    float dy = (height[x, yp] - height[x, ym]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
                }
            }
            tex.Apply();
            return SaveNormalMapAsset("Tex_WaterNormal", tex);
        }

        private static Texture2D CreateSoftParticleTexture()
        {
            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                float ny = ((float)y / (size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((float)x / (size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float cloud = Mathf.PerlinNoise(nx * 2.2f + 10f, ny * 2.2f + 10f);
                    float alpha = Mathf.SmoothStep(1f, 0.05f, dist) * Mathf.Lerp(0.55f, 1f, cloud);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_SoftParticle", tex);
        }

        private static Texture2D CreateB40FenceTexture()
        {
            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((float)x / size) * 4f;
                    float v = ((float)y / size) * 4f;
                    float d1 = Mathf.Abs((u + v) % 1f - 0.5f);
                    float d2 = Mathf.Abs((u - v + 4f) % 1f - 0.5f);
                    bool wire = d1 > 0.43f || d2 > 0.43f;
                    tex.SetPixel(x, y, wire ? new Color(0.75f, 0.78f, 0.80f, 1f) : new Color(0f, 0f, 0f, 0f));
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_B40Fence", tex);
        }

        private static Texture2D CreateCheckerTexture()
        {
            int w = 128, h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool white = ((x / 16) + (y / 16)) % 2 == 0;
                    tex.SetPixel(x, y, white ? Color.white : new Color(0.08f, 0.08f, 0.08f));
                }
            }
            tex.Apply();
            return SaveTextureAsset("Tex_Checkered", tex);
        }

        private static Texture2D CreateMultiOctaveTexture(string name, Color a, Color b, float scale)
        {
            int s = 256;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float n1 = Mathf.PerlinNoise(x * scale, y * scale);
                    float n2 = Mathf.PerlinNoise(x * scale * 2.5f + 31f, y * scale * 2.5f + 17f) * 0.5f;
                    float n = Mathf.Clamp01((n1 + n2) / 1.5f);
                    tex.SetPixel(x, y, Color.Lerp(a, b, n));
                }
            }
            tex.Apply();
            return SaveTextureAsset(name, tex);
        }

#if UNITY_6000_0_OR_NEWER
        private static PhysicsMaterial CreateRoadPhysicsMaterial()
        {
            string path = $"{MaterialsDir}/Road_PhysicMat.physicMaterial";
            PhysicsMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial("Road_PhysicMat");
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.dynamicFriction = 0.6f;
            mat.staticFriction = 0.6f;
            mat.bounciness = 0f;
            mat.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(mat);
            return mat;
        }
#else
        private static PhysicMaterial CreateRoadPhysicsMaterial()
        {
            string path = $"{MaterialsDir}/Road_PhysicMat.physicMaterial";
            PhysicMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicMaterial("Road_PhysicMat");
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.dynamicFriction = 0.6f;
            mat.staticFriction = 0.6f;
            mat.bounciness = 0f;
            mat.frictionCombine = PhysicMaterialCombine.Average;
            EditorUtility.SetDirty(mat);
            return mat;
        }
#endif

        private static List<TrackSample> SampleClosedSpline(Vector3[] pts, int totalSamples)
        {
            var list = new List<TrackSample>(totalSamples);
            int n = pts.Length;

            for (int i = 0; i < totalSamples; i++)
            {
                float tTotal = ((float)i / totalSamples) * n;
                int seg = Mathf.FloorToInt(tTotal) % n;
                float u = tTotal - Mathf.Floor(tTotal);

                Vector3 p0 = pts[(seg - 1 + n) % n];
                Vector3 p1 = pts[seg];
                Vector3 p2 = pts[(seg + 1) % n];
                Vector3 p3 = pts[(seg + 2) % n];

                Vector3 pos = CatmullRom(p0, p1, p2, p3, u);
                pos.y = TrackHeightY;

                Vector3 posNext = CatmullRom(p0, p1, p2, p3, u + 0.01f);
                posNext.y = TrackHeightY;

                Vector3 fwd = (posNext - pos).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                list.Add(new TrackSample { center = pos, forward = fwd, right = right });
            }

            return list;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        private static float DistanceToTrack(Vector3 worldPos, List<TrackSample> samples)
        {
            float minSq = float.MaxValue;
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < samples.Count; i += 2)
            {
                Vector2 c = new Vector2(samples[i].center.x, samples[i].center.z);
                float dSq = (p - c).sqrMagnitude;
                if (dSq < minSq) minSq = dSq;
            }
            return Mathf.Sqrt(minSq);
        }

        private static Terrain CreateProceduralTerrain(Transform parent, List<TrackSample> samples, MaterialSet mats)
        {
            string tdSuffix = isBuildingMap2 ? "Map2" : "Map1";
            string tdPath = $"{GeneratedAssetsDir}/TerrainData_ApexCircuit_{tdSuffix}.asset";
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, tdPath);
            }

            int res = 257;
            td.heightmapResolution = res;
            const float terrainBaseY = -10f;
            const float terrainMaxHeight = 70f;
            td.size = new Vector3(250f, terrainMaxHeight, 250f);

            TerrainLayer layerDirt = CreateTerrainLayer("TL_DirtEdge", mats.texDirt, new Vector2(8f, 8f));
            TerrainLayer layerGrass = CreateTerrainLayer("TL_Grass", mats.texGrass, new Vector2(14f, 14f));
            TerrainLayer layerRock = CreateTerrainLayer("TL_Rock", mats.texRock, new Vector2(12f, 12f));
            td.terrainLayers = new[] { layerDirt, layerGrass, layerRock };

            float[,] heights = new float[res, res];
            Vector3 cliffCenter = new Vector3(92f, 0f, 2f);

            for (int z = 0; z < res; z++)
            {
                float nz = (float)z / (res - 1);
                float worldZ = -125f + nz * 250f;

                for (int x = 0; x < res; x++)
                {
                    float nx = (float)x / (res - 1);
                    float worldX = -125f + nx * 250f;
                    Vector3 wp = new Vector3(worldX, 0f, worldZ);

                    float distTrack = DistanceToTrack(wp, samples);
                    float trackBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11.5f, 25f, distTrack));

                    float edgeFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(66f, 118f, new Vector2(worldX, worldZ).magnitude));
                    float hillNoise = Mathf.PerlinNoise((worldX + 220f) * 0.022f, (worldZ + 220f) * 0.022f);
                    float hillDetail = Mathf.PerlinNoise((worldX + 50f) * 0.07f, (worldZ + 50f) * 0.07f) * 0.25f;
                    float hillsMeters = edgeFactor * Mathf.Lerp(10f, 18f, Mathf.Clamp01(hillNoise + hillDetail));

                    float dxCliff = (worldX - cliffCenter.x) / 18f;
                    float dzCliff = (worldZ - cliffCenter.z) / 26f;
                    float cliffDist = Mathf.Sqrt(dxCliff * dxCliff + dzCliff * dzCliff);
                    float cliffMask = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1.15f, cliffDist));
                    if (worldX < 77f)
                        cliffMask *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(77f, 70f, worldX));

                    float cliffMeters = cliffMask * 22f;

                    float infieldKnoll = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(4f, 18f, Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(-4f, 10f)))) * 1.4f;

                    float shoreWave1 = Mathf.Sin(Mathf.Atan2(worldZ - 2f, worldX - 69.5f) * 4f) * 0.06f;
                    float dxL1 = (worldX - 69.5f) / 13.4f;
                    float dzL1 = (worldZ - 2f) / 21.8f;
                    float distL1 = Mathf.Sqrt(dxL1 * dxL1 + dzL1 * dzL1) + shoreWave1;
                    float lake1Depth = (1f - Mathf.SmoothStep(0.32f, 1.12f, distL1)) * 4.6f;

                    float shoreWave2 = Mathf.Sin(Mathf.Atan2(worldZ - 52f, worldX - 12f) * 5f) * 0.07f;
                    float dxL2 = (worldX - 12f) / 12.2f;
                    float dzL2 = (worldZ - 52f) / 10.6f;
                    float distL2 = Mathf.Sqrt(dxL2 * dxL2 + dzL2 * dzL2) + shoreWave2;
                    float lake2Depth = (1f - Mathf.SmoothStep(0.30f, 1.14f, distL2)) * 4.2f;

                    float maxLakeDepth = Mathf.Max(lake1Depth, lake2Depth) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9.5f, 12.8f, distTrack));
                    float surfaceMeters = (Mathf.Max(hillsMeters, cliffMeters) + infieldKnoll) * trackBlend;
                    if (maxLakeDepth > 0.01f)
                    {
                        float carveMask = Mathf.SmoothStep(0f, 1f, maxLakeDepth / 0.55f);
                        surfaceMeters = Mathf.Lerp(surfaceMeters, -maxLakeDepth, carveMask);
                    }

                    heights[z, x] = Mathf.Clamp01((surfaceMeters - terrainBaseY) / terrainMaxHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            int alphaRes = 256;
            td.alphamapResolution = alphaRes;
            float[,,] alpha = new float[alphaRes, alphaRes, 3];

            for (int z = 0; z < alphaRes; z++)
            {
                float nz = (float)z / (alphaRes - 1);
                float worldZ = -125f + nz * 250f;
                for (int x = 0; x < alphaRes; x++)
                {
                    float nx = (float)x / (alphaRes - 1);
                    float worldX = -125f + nx * 250f;

                    float steepness = td.GetSteepness(nx, nz);
                    float heightM = td.GetInterpolatedHeight(nx, nz) + terrainBaseY;
                    float distTrack = DistanceToTrack(new Vector3(worldX, 0f, worldZ), samples);

                    float shoreDirt = Mathf.InverseLerp(0.35f, -0.55f, heightM) * Mathf.InverseLerp(-2.2f, -0.35f, heightM);
                    float dirtWeight = Mathf.Max(Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(7.8f, 11.8f, distTrack)) * 0.85f, shoreDirt * 0.95f);
                    float lakeBankRock = Mathf.InverseLerp(-0.55f, -2.6f, heightM) * 0.95f;
                    float rockWeight = Mathf.Clamp01(Mathf.InverseLerp(18f, 34f, steepness) + Mathf.InverseLerp(15f, 20f, heightM) * 0.7f + lakeBankRock);
                    float grassWeight = Mathf.Max(0.05f, 1f - Mathf.Max(dirtWeight, rockWeight));

                    float sum = dirtWeight + grassWeight + rockWeight;
                    alpha[z, x, 0] = dirtWeight / sum;
                    alpha[z, x, 1] = grassWeight / sum;
                    alpha[z, x, 2] = rockWeight / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(td);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "Terrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(-125f, terrainBaseY, -125f);
            terrainGo.tag = "OffRoad";

            return terrainGo.GetComponent<Terrain>();
        }

        private static TerrainLayer CreateTerrainLayer(string name, Texture2D diffuse, Vector2 tileSize)
        {
            string path = $"{GeneratedAssetsDir}/{name}.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = diffuse;
            layer.tileSize = tileSize;
            layer.metallic = 0f;
            layer.smoothness = 0f;
            layer.specular = Color.black;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static GameObject CreateTrackMeshObject(Transform parent, List<TrackSample> samples, Material roadMat,
#if UNITY_6000_0_OR_NEWER
            PhysicsMaterial roadPhysMat)
#else
            PhysicMaterial roadPhysMat)
#endif
        {
            int count = samples.Count;
            int widthCols = 5;
            Vector3[] verts = new Vector3[(count + 1) * widthCols];
            Vector2[] uvs = new Vector2[(count + 1) * widthCols];

            float halfW = TrackWidth * 0.5f;
            float distAccum = 0f;

            for (int i = 0; i <= count; i++)
            {
                TrackSample s = samples[i % count];
                if (i > 0)
                    distAccum += Vector3.Distance(samples[(i - 1) % count].center, s.center);

                for (int c = 0; c < widthCols; c++)
                {
                    float u = (float)c / (widthCols - 1);
                    float offset = Mathf.Lerp(-halfW, halfW, u);
                    int idx = i * widthCols + c;
                    verts[idx] = s.center + s.right * offset;
                    uvs[idx] = new Vector2(u, distAccum * 0.08f);
                }
            }

            var pbFaces = new List<Face>(count * (widthCols - 1));
            for (int i = 0; i < count; i++)
            {
                for (int c = 0; c < widthCols - 1; c++)
                {
                    int bl = i * widthCols + c;
                    int br = bl + 1;
                    int tl = (i + 1) * widthCols + c;
                    int tr = tl + 1;

                    Face f = new Face(new[] { bl, tl, br, br, tl, tr });
                    f.manualUV = true;
                    pbFaces.Add(f);
                }
            }

            ProBuilderMesh pbMesh = ProBuilderMesh.Create(verts, pbFaces);
            foreach (Face face in pbMesh.faces)
                face.manualUV = true;

            var uvs4 = new List<Vector4>(uvs.Length);
            for (int uIdx = 0; uIdx < uvs.Length; uIdx++)
                uvs4.Add(new Vector4(uvs[uIdx].x, uvs[uIdx].y, 0f, 0f));
            pbMesh.SetUVs(0, uvs4);
            pbMesh.ToMesh();
            pbMesh.Refresh(RefreshMask.Normals | RefreshMask.Tangents | RefreshMask.Bounds);

            GameObject go = pbMesh.gameObject;
            go.name = "Track_ProBuilder";
            go.transform.SetParent(parent, false);
            go.tag = "Road";

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = roadMat;

            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            mc.sharedMaterial = roadPhysMat;

            return go;
        }

        private static void CreateCurbsAndBarriers(Transform parent, List<TrackSample> samples, MaterialSet mats)
        {
            GameObject curbsParent = new GameObject("Curbs_Parent");
            curbsParent.transform.SetParent(parent, false);

            BuildAlternatingCurbStrip(curbsParent.transform, "Curbs_Inner", samples, -TrackWidth * 0.5f - CurbWidth, -TrackWidth * 0.5f, mats.curbRed, mats.curbWhite);
            BuildAlternatingCurbStrip(curbsParent.transform, "Curbs_Outer", samples, TrackWidth * 0.5f, TrackWidth * 0.5f + CurbWidth, mats.curbRed, mats.curbWhite);

            GameObject barriersParent = new GameObject("Barriers_Parent");
            barriersParent.transform.SetParent(parent, false);

            BuildJerseyBarrierLoop(barriersParent.transform, "Barrier_Inner", samples, -TrackWidth * 0.5f - CurbWidth - 0.55f, mats.barrier, mats.barrierPost);
            BuildJerseyBarrierLoop(barriersParent.transform, "Barrier_Outer", samples, TrackWidth * 0.5f + CurbWidth + 0.55f, mats.barrier, mats.barrierPost);

            BuildB40FenceLoop(barriersParent.transform, "B40_Fence_Inner", samples, -TrackWidth * 0.5f - CurbWidth - 0.62f, mats.fenceB40, mats.barrierPost);
            BuildB40FenceLoop(barriersParent.transform, "B40_Fence_Outer", samples, TrackWidth * 0.5f + CurbWidth + 0.62f, mats.fenceB40, mats.barrierPost);
        }

        private static void BuildB40FenceLoop(Transform parent, string name, List<TrackSample> samples,
            float offset, Material fenceMat, Material postMat)
        {
            int count = samples.Count;
            var fenceVerts = new List<Vector3>();
            var fenceUvs = new List<Vector2>();
            var fenceTris = new List<int>();

            var postVerts = new List<Vector3>();
            var postUvs = new List<Vector2>();
            var postTris = new List<int>();

            float yBottom = BarrierHeight - 0.05f;
            float yTop = BarrierHeight + 1.35f;

            for (int i = 0; i < count; i++)
            {
                TrackSample a = samples[i];
                TrackSample b = samples[(i + 1) % count];

                Vector3 aBot = a.center + a.right * offset + Vector3.up * yBottom;
                Vector3 bBot = b.center + b.right * offset + Vector3.up * yBottom;
                Vector3 aTop = a.center + a.right * offset + Vector3.up * yTop;
                Vector3 bTop = b.center + b.right * offset + Vector3.up * yTop;

                int idx = fenceVerts.Count;
                fenceVerts.Add(aBot); fenceVerts.Add(bBot); fenceVerts.Add(bTop); fenceVerts.Add(aTop);
                float segLen = Vector3.Distance(a.center, b.center) * 0.6f;
                fenceUvs.Add(new Vector2(0f, 0f));
                fenceUvs.Add(new Vector2(segLen, 0f));
                fenceUvs.Add(new Vector2(segLen, 1f));
                fenceUvs.Add(new Vector2(0f, 1f));
                fenceTris.Add(idx + 0); fenceTris.Add(idx + 2); fenceTris.Add(idx + 1);
                fenceTris.Add(idx + 0); fenceTris.Add(idx + 3); fenceTris.Add(idx + 2);

                if (i % 4 == 0)
                {
                    Vector3 p0 = a.center + a.right * (offset - 0.04f) + Vector3.up * yBottom;
                    Vector3 p1 = a.center + a.right * (offset + 0.04f) + Vector3.up * yBottom;
                    Vector3 p2 = p1 + Vector3.up * 1.45f;
                    Vector3 p3 = p0 + Vector3.up * 1.45f;
                    AddQuad(postVerts, postUvs, postTris, p0, p1, p2, p3);
                }
            }

            Mesh fenceMesh = SaveMeshAsset($"Mesh_{name}", fenceVerts.ToArray(), fenceUvs.ToArray(), fenceTris.ToArray());
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = fenceMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = fenceMat;

            Mesh postMesh = SaveMeshAsset($"Mesh_{name}_Posts", postVerts.ToArray(), postUvs.ToArray(), postTris.ToArray());
            GameObject postGo = new GameObject($"{name}_Posts");
            postGo.transform.SetParent(go.transform, false);
            postGo.AddComponent<MeshFilter>().sharedMesh = postMesh;
            postGo.AddComponent<MeshRenderer>().sharedMaterial = postMat;
        }

        private static void BuildAlternatingCurbStrip(Transform parent, string name, List<TrackSample> samples,
            float offsetMin, float offsetMax, Material redMat, Material whiteMat)
        {
            int count = samples.Count;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var redTris = new List<int>();
            var whiteTris = new List<int>();

            for (int i = 0; i < count; i++)
            {
                TrackSample a = samples[i];
                TrackSample b = samples[(i + 1) % count];

                int vBase = verts.Count;
                Vector3 a0 = a.center + a.right * offsetMin + Vector3.up * 0.03f;
                Vector3 a1 = a.center + a.right * offsetMax + Vector3.up * 0.03f;
                Vector3 b0 = b.center + b.right * offsetMin + Vector3.up * 0.03f;
                Vector3 b1 = b.center + b.right * offsetMax + Vector3.up * 0.03f;

                verts.Add(a0); verts.Add(a1); verts.Add(b0); verts.Add(b1);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1));

                bool isRed = (i % 2) == 0;
                var targetTris = isRed ? redTris : whiteTris;
                targetTris.Add(vBase + 0); targetTris.Add(vBase + 2); targetTris.Add(vBase + 1);
                targetTris.Add(vBase + 1); targetTris.Add(vBase + 2); targetTris.Add(vBase + 3);
            }

            Mesh mesh = new Mesh { name = $"Mesh_{name}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(redTris, 0);
            mesh.SetTriangles(whiteTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = PersistMesh(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { redMat, whiteMat };
        }

        private static void BuildJerseyBarrierLoop(Transform parent, string name, List<TrackSample> samples,
            float offset, Material barrierMat, Material postMat)
        {
            int count = samples.Count;
            float baseHalf = 0.34f;
            float topHalf = 0.16f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var wallTris = new List<int>();
            var jointTris = new List<int>();

            for (int i = 0; i < count; i++)
            {
                TrackSample a = samples[i];
                TrackSample b = samples[(i + 1) % count];

                Vector3 aBaseIn = a.center + a.right * (offset - baseHalf) - Vector3.up * 0.05f;
                Vector3 aBaseOut = a.center + a.right * (offset + baseHalf) - Vector3.up * 0.05f;
                Vector3 bBaseIn = b.center + b.right * (offset - baseHalf) - Vector3.up * 0.05f;
                Vector3 bBaseOut = b.center + b.right * (offset + baseHalf) - Vector3.up * 0.05f;

                Vector3 aTopIn = a.center + a.right * (offset - topHalf) + Vector3.up * BarrierHeight;
                Vector3 aTopOut = a.center + a.right * (offset + topHalf) + Vector3.up * BarrierHeight;
                Vector3 bTopIn = b.center + b.right * (offset - topHalf) + Vector3.up * BarrierHeight;
                Vector3 bTopOut = b.center + b.right * (offset + topHalf) + Vector3.up * BarrierHeight;

                var target = (i % 4 == 0) ? jointTris : wallTris;
                AddQuad(verts, uvs, target, aBaseIn, bBaseIn, bTopIn, aTopIn);
                AddQuad(verts, uvs, target, bBaseOut, aBaseOut, aTopOut, bTopOut);
                AddQuad(verts, uvs, target, aTopIn, bTopIn, bTopOut, aTopOut);
            }

            Mesh mesh = new Mesh { name = $"Mesh_{name}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(wallTris, 0);
            mesh.SetTriangles(jointTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = PersistMesh(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { barrierMat, postMat };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static Transform CreateStartFinishArch(Transform parent, TrackSample sample, MaterialSet mats)
        {
            GameObject arch = new GameObject("StartFinishLine");
            arch.transform.SetParent(parent, false);
            arch.transform.position = sample.center;
            arch.transform.rotation = Quaternion.LookRotation(sample.forward, Vector3.up);

            float spanHalf = TrackWidth * 0.5f + 1.6f;

            // Chân đế bê tông + 4 trụ thép giàn không gian
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * spanHalf;
                CreatePrimitiveChild(arch.transform, $"BasePad_{side}", PrimitiveType.Cube, new Vector3(sx, 0.35f, 0f), new Vector3(1.1f, 0.7f, 1.6f), mats.barrier, true);
                CreatePrimitiveChild(arch.transform, $"Pillar_F_{side}", PrimitiveType.Cube, new Vector3(sx, 3.6f, -0.45f), new Vector3(0.32f, 7.2f, 0.32f), mats.barrierPost, true);
                CreatePrimitiveChild(arch.transform, $"Pillar_B_{side}", PrimitiveType.Cube, new Vector3(sx, 3.6f,  0.45f), new Vector3(0.32f, 7.2f, 0.32f), mats.barrierPost, true);

                for (int h = 1; h <= 5; h++)
                {
                    CreatePrimitiveChild(arch.transform, $"SideBrace_{side}_{h}", PrimitiveType.Cube,
                        new Vector3(sx, h * 1.2f, 0f), new Vector3(0.16f, 0.14f, 0.95f), mats.barrierPost, false);
                }
            }

            // Dầm giàn thép kép phía trên + dải cờ caro + bảng điện tử
            CreatePrimitiveChild(arch.transform, "Truss_Upper", PrimitiveType.Cube, new Vector3(0f, 7.05f, 0f), new Vector3(spanHalf * 2f + 1.2f, 0.35f, 1.25f), mats.barrierPost, false);
            CreatePrimitiveChild(arch.transform, "Truss_Lower", PrimitiveType.Cube, new Vector3(0f, 6.35f, 0f), new Vector3(spanHalf * 2f + 1.0f, 0.28f, 1.20f), mats.barrierPost, false);
            CreatePrimitiveChild(arch.transform, "Banner_Checker", PrimitiveType.Cube, new Vector3(0f, 6.70f, 0f), new Vector3(spanHalf * 2f - 0.5f, 0.55f, 1.08f), mats.checkered, false);
            CreatePrimitiveChild(arch.transform, "Banner_MainBoard", PrimitiveType.Cube, new Vector3(0f, 5.65f, 0f), new Vector3(spanHalf * 2f - 0.8f, 1.05f, 0.42f), mats.carAccent, false);
            CreatePrimitiveChild(arch.transform, "Banner_RedAccent", PrimitiveType.Cube, new Vector3(0f, 5.08f, 0f), new Vector3(spanHalf * 2f - 0.8f, 0.14f, 0.46f), mats.curbRed, false);

            // Hệ thống 5 cụm đèn xuất phát F1 treo dưới dầm
            for (int l = -2; l <= 2; l++)
            {
                float lx = l * 1.15f;
                CreatePrimitiveChild(arch.transform, $"LightPod_{l + 3}", PrimitiveType.Cube, new Vector3(lx, 4.65f, 0f), new Vector3(0.42f, 0.58f, 0.34f), mats.carAccent, false);
                CreatePrimitiveChild(arch.transform, $"LightLens_F_{l + 3}", PrimitiveType.Cylinder, new Vector3(lx, 4.65f, -0.18f), new Vector3(0.24f, 0.04f, 0.24f), mats.taillight, false, Quaternion.Euler(90f, 0f, 0f));
                CreatePrimitiveChild(arch.transform, $"LightLens_B_{l + 3}", PrimitiveType.Cylinder, new Vector3(lx, 4.65f,  0.18f), new Vector3(0.24f, 0.04f, 0.24f), mats.taillight, false, Quaternion.Euler(90f, 0f, 0f));
            }

            // Chữ START / FINISH ở cả 2 mặt bảng
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject sfTextObj = new GameObject(side < 0 ? "StartFinish_Text_Front" : "StartFinish_Text_Back");
                sfTextObj.transform.SetParent(arch.transform, false);
                sfTextObj.transform.localPosition = new Vector3(0f, 5.65f, side * 0.23f);
                if (side > 0) sfTextObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var sfTmp = sfTextObj.AddComponent<TMPro.TextMeshPro>();
                sfTmp.text = "START / FINISH";
                sfTmp.fontSize = 6.2f;
                sfTmp.fontStyle = TMPro.FontStyles.Bold;
                sfTmp.alignment = TMPro.TextAlignmentOptions.Center;
                sfTmp.color = Color.white;
            }

            // Vạch xuất phát & 4 ô Grid trên mặt đường
            CreatePrimitiveChild(arch.transform, "Line_Ground", PrimitiveType.Quad, new Vector3(0f, 0.02f, 0f), new Vector3(TrackWidth, 2.4f, 1f), mats.checkered, false, Quaternion.Euler(90f, 0f, 0f));

            float[] gridZ = { -7.5f, -14.5f };
            float[] gridX = { -2.5f, 2.5f };
            foreach (float gz in gridZ)
            {
                foreach (float gx in gridX)
                {
                    CreatePrimitiveChild(arch.transform, "GridLine_Front", PrimitiveType.Cube, new Vector3(gx, 0.015f, gz + 2.3f), new Vector3(2.4f, 0.02f, 0.16f), mats.curbWhite, false);
                    CreatePrimitiveChild(arch.transform, "GridLine_L", PrimitiveType.Cube, new Vector3(gx - 1.15f, 0.015f, gz + 1.4f), new Vector3(0.16f, 0.02f, 1.8f), mats.curbWhite, false);
                    CreatePrimitiveChild(arch.transform, "GridLine_R", PrimitiveType.Cube, new Vector3(gx + 1.15f, 0.015f, gz + 1.4f), new Vector3(0.16f, 0.02f, 1.8f), mats.curbWhite, false);
                }
            }

            BoxCollider trigger = arch.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2f, 0f);
            trigger.size = new Vector3(TrackWidth + 2f, 4.5f, 2.5f);

            return arch.transform;
        }

        private static void CreateGrandstands(Transform parent, MaterialSet mats)
        {
            GameObject standsRoot = new GameObject("Grandstands");
            standsRoot.transform.SetParent(parent, false);

            CreateSingleGrandstand(standsRoot.transform, "Grandstand_North", new Vector3(-64f, 0f, 32f), Quaternion.Euler(0f, 90f, 0f), mats);
            CreateSingleGrandstand(standsRoot.transform, "Grandstand_South", new Vector3(-64f, 0f,  4f), Quaternion.Euler(0f, 90f, 0f), mats);

            CreatePitStopArea(standsRoot.transform, mats);
        }

        private static void CreatePitStopArea(Transform parent, MaterialSet mats)
        {
            GameObject pitRoot = new GameObject("PitStop_Trucks_Tents");
            pitRoot.transform.SetParent(parent, false);

            Vector3[] truckPositions =
            {
                new Vector3(-79f, 0f, 38f),
                new Vector3(-81f, 0f, 24f),
                new Vector3(-80f, 0f, 10f)
            };
            for (int i = 0; i < truckPositions.Length; i++)
            {
                GameObject truck = new GameObject($"TechTruck_{i + 1:00}");
                truck.transform.SetParent(pitRoot.transform, false);
                truck.transform.SetPositionAndRotation(truckPositions[i], Quaternion.Euler(0f, 88f + i * 4f, 0f));

                Material bodyMat = (i % 2 == 0) ? mats.curbWhite : mats.grandstand;
                Material cabMat = (i == 1) ? mats.seatBlue : mats.carBody;
                CreatePrimitiveChild(truck.transform, "Trailer", PrimitiveType.Cube, new Vector3(0f, 1.55f, -0.8f), new Vector3(2.4f, 2.3f, 6.2f), bodyMat, true);
                CreatePrimitiveChild(truck.transform, "Cab", PrimitiveType.Cube, new Vector3(0f, 1.25f, 3.1f), new Vector3(2.25f, 1.85f, 2.1f), cabMat, true);
                CreatePrimitiveChild(truck.transform, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.55f, 4.12f), new Vector3(2.0f, 0.75f, 0.12f), mats.glass, false);

                float[] wheelZ = { -2.8f, -1.2f, 2.9f };
                foreach (float wz in wheelZ)
                {
                    CreatePrimitiveChild(truck.transform, "Wheel_L", PrimitiveType.Cylinder, new Vector3(-1.15f, 0.45f, wz), new Vector3(0.9f, 0.16f, 0.9f), mats.tire, false, Quaternion.Euler(0f, 0f, 90f));
                    CreatePrimitiveChild(truck.transform, "Wheel_R", PrimitiveType.Cylinder, new Vector3( 1.15f, 0.45f, wz), new Vector3(0.9f, 0.16f, 0.9f), mats.tire, false, Quaternion.Euler(0f, 0f, 90f));
                }
            }

            Vector3[] tentPositions =
            {
                new Vector3(-76f, 0f, -2f),
                new Vector3(-84f, 0f, -4f),
                new Vector3(-75f, 0f, 46f)
            };
            for (int i = 0; i < tentPositions.Length; i++)
            {
                GameObject tent = new GameObject($"PitTent_{i + 1:00}");
                tent.transform.SetParent(pitRoot.transform, false);
                tent.transform.SetPositionAndRotation(tentPositions[i], Quaternion.Euler(0f, 90f, 0f));

                Material roofMat = (i % 2 == 0) ? mats.seatBlue : mats.curbWhite;
                CreatePrimitiveChild(tent.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 2.5f, 0f), new Vector3(4.2f, 0.25f, 4.2f), roofMat, false);
                CreatePrimitiveChild(tent.transform, "Pole_FL", PrimitiveType.Cube, new Vector3(-1.9f, 1.25f,  1.9f), new Vector3(0.12f, 2.5f, 0.12f), mats.barrierPost, false);
                CreatePrimitiveChild(tent.transform, "Pole_FR", PrimitiveType.Cube, new Vector3( 1.9f, 1.25f,  1.9f), new Vector3(0.12f, 2.5f, 0.12f), mats.barrierPost, false);
                CreatePrimitiveChild(tent.transform, "Pole_RL", PrimitiveType.Cube, new Vector3(-1.9f, 1.25f, -1.9f), new Vector3(0.12f, 2.5f, 0.12f), mats.barrierPost, false);
                CreatePrimitiveChild(tent.transform, "Pole_RR", PrimitiveType.Cube, new Vector3( 1.9f, 1.25f, -1.9f), new Vector3(0.12f, 2.5f, 0.12f), mats.barrierPost, false);
            }
        }

        private static void CreateSingleGrandstand(Transform parent, string name, Vector3 pos, Quaternion rot, MaterialSet mats)
        {
            GameObject stand = new GameObject(name);
            stand.transform.SetParent(parent, false);
            stand.transform.SetPositionAndRotation(pos, rot);

            for (int tier = 0; tier < 6; tier++)
            {
                float y = 0.45f + tier * 0.85f;
                float z = -tier * 1.15f;
                CreatePrimitiveChild(stand.transform, $"Step_{tier}", PrimitiveType.Cube,
                    new Vector3(0f, y, z), new Vector3(24f, 0.85f, 1.25f), mats.grandstand, true);
                Material seatMat = (tier % 2 == 0) ? mats.seatRed : mats.seatBlue;
                CreatePrimitiveChild(stand.transform, $"Seats_{tier}", PrimitiveType.Cube,
                    new Vector3(0f, y + 0.48f, z), new Vector3(23.2f, 0.16f, 0.65f), seatMat, false);
            }

            CreatePrimitiveChild(stand.transform, "Column_L", PrimitiveType.Cube, new Vector3(-11f, 3.8f, -5.8f), new Vector3(0.45f, 7.6f, 0.45f), mats.barrierPost, false);
            CreatePrimitiveChild(stand.transform, "Column_M", PrimitiveType.Cube, new Vector3(0f, 3.8f, -5.8f), new Vector3(0.45f, 7.6f, 0.45f), mats.barrierPost, false);
            CreatePrimitiveChild(stand.transform, "Column_R", PrimitiveType.Cube, new Vector3(11f, 3.8f, -5.8f), new Vector3(0.45f, 7.6f, 0.45f), mats.barrierPost, false);

            bool isNorth = name.Contains("North");
            Material roofMat = CreateOrUpdateLitMat(isNorth ? "Mat_RoofYellow" : "Mat_RoofBlue", Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"),
                isNorth ? new Color(0.95f, 0.80f, 0.28f) : new Color(0.32f, 0.64f, 0.90f), 0.2f, 0f, null);
            CreatePrimitiveChild(stand.transform, "Roof", PrimitiveType.Cube, new Vector3(0f, 7.7f, -3.0f), new Vector3(24.6f, 0.35f, 7.5f), roofMat, false, Quaternion.Euler(9f, 0f, 0f));

            Material flagMat = isNorth ? mats.curbRed : mats.seatBlue;
            for (int f = -1; f <= 1; f++)
            {
                CreatePrimitiveChild(stand.transform, $"StandFlagPole_{f}", PrimitiveType.Cylinder, new Vector3(f * 8.5f, 8.9f, -4.5f), new Vector3(0.08f, 1.1f, 0.08f), mats.barrierPost, false);
                CreatePrimitiveChild(stand.transform, $"StandFlag_{f}", PrimitiveType.Cube, new Vector3(f * 8.5f + 0.45f, 9.7f, -4.5f), new Vector3(0.9f, 0.5f, 0.06f), flagMat, false);
            }
        }

        private static List<Transform> CreateCheckpoints(Transform parent, List<TrackSample> samples)
        {
            GameObject cpRoot = new GameObject("Checkpoints");
            cpRoot.transform.SetParent(parent, false);

            var gates = new List<Transform>();
            int gateCount = 8;
            int startSampleIdx = 16;

            for (int i = 1; i <= gateCount; i++)
            {
                int sampleIdx = (startSampleIdx + (i * samples.Count) / (gateCount + 1)) % samples.Count;
                TrackSample s = samples[sampleIdx];

                GameObject cp = new GameObject($"Checkpoint_{i:00}");
                cp.transform.SetParent(cpRoot.transform, false);
                cp.transform.position = s.center;
                cp.transform.rotation = Quaternion.LookRotation(s.forward, Vector3.up);

                BoxCollider bc = cp.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.center = new Vector3(0f, 2f, 0f);
                bc.size = new Vector3(TrackWidth + 3f, 4.5f, 3f);

                gates.Add(cp.transform);
            }
            return gates;
        }

        private static void CreateBridgeArch(Transform parent, TrackSample sample, MaterialSet mats)
        {
            GameObject bridge = new GameObject("Bridge_Arch");
            bridge.transform.SetParent(parent, false);
            bridge.transform.position = sample.center;
            bridge.transform.rotation = Quaternion.LookRotation(sample.forward, Vector3.up);

            float halfSpan = TrackWidth * 0.5f + 2.8f;
            CreatePrimitiveChild(bridge.transform, "Abutment_L", PrimitiveType.Cube, new Vector3(-halfSpan, 2.8f, 0f), new Vector3(2.8f, 5.6f, 5.8f), mats.rock, true);
            CreatePrimitiveChild(bridge.transform, "Abutment_R", PrimitiveType.Cube, new Vector3(halfSpan, 2.8f, 0f), new Vector3(2.8f, 5.6f, 5.8f), mats.rock, true);
            CreatePrimitiveChild(bridge.transform, "Deck", PrimitiveType.Cube, new Vector3(0f, 5.8f, 0f), new Vector3(halfSpan * 2f + 4.0f, 0.85f, 5.2f), mats.grandstand, true);
            CreatePrimitiveChild(bridge.transform, "Ramp_L", PrimitiveType.Cube, new Vector3(-halfSpan - 6.8f, 3.0f, 0f), new Vector3(11.5f, 0.8f, 5.0f), mats.grandstand, true, Quaternion.Euler(0f, 0f, 28f));
            CreatePrimitiveChild(bridge.transform, "Ramp_R", PrimitiveType.Cube, new Vector3(halfSpan + 6.8f, 3.0f, 0f), new Vector3(11.5f, 0.8f, 5.0f), mats.grandstand, true, Quaternion.Euler(0f, 0f, -28f));
            CreatePrimitiveChild(bridge.transform, "Parapet_Front", PrimitiveType.Cube, new Vector3(0f, 6.55f, -2.45f), new Vector3(halfSpan * 2f + 4.0f, 0.75f, 0.32f), mats.barrier, false);
            CreatePrimitiveChild(bridge.transform, "Parapet_Back", PrimitiveType.Cube, new Vector3(0f, 6.55f, 2.45f), new Vector3(halfSpan * 2f + 4.0f, 0.75f, 0.32f), mats.barrier, false);
        }

        private struct WaterRefs
        {
            public Renderer waterfallRenderer;
            public Renderer waterfallSecondaryRenderer;
            public Renderer waterfallCrestRenderer;
            public Renderer foamRingRenderer;
            public ParticleSystem splashParticles;
            public ParticleSystem mistParticles;
            public Renderer pondRenderer;
            public Renderer riverRenderer;
            public AudioSource waterfallAudioSource;
        }

        private static WaterRefs CreateWaterfallAndPonds(Transform parent, Terrain terrain, MaterialSet mats)
        {
            GameObject waterEnv = new GameObject("Spectator_Water_Environment");
            waterEnv.transform.SetParent(parent, false);

            Mesh cliffRockA = CreateOrganicRockMesh("Mesh_CliffRock_A", 2, 0.34f, 101);
            Mesh cliffRockB = CreateOrganicRockMesh("Mesh_CliffRock_B", 2, 0.38f, 207);
            Mesh shoreRockMesh = CreateOrganicRockMesh("Mesh_ShoreRock", 2, 0.28f, 319);

            Vector3[] cliffPositions =
            {
                new Vector3(82.0f, 10.5f, -6.5f), new Vector3(81.5f, 11.0f, 10.5f),
                new Vector3(77.0f,  4.2f, -7.2f), new Vector3(77.0f,  4.8f, 11.2f),
                new Vector3(85.5f, 17.5f, -4.5f), new Vector3(85.5f, 17.5f,  8.5f),
                new Vector3(73.0f,  0.8f, -8.5f), new Vector3(73.0f,  0.8f, 12.5f),
                new Vector3(88.0f, 20.5f,  2.0f),
                new Vector3(79.0f,  8.5f, -0.8f),
                new Vector3(79.7f, 13.8f,  5.6f)
            };
            Vector3[] cliffScales =
            {
                new Vector3(5.2f, 7.2f, 4.8f), new Vector3(5.0f, 7.5f, 5.0f),
                new Vector3(4.2f, 4.6f, 4.0f), new Vector3(4.2f, 4.8f, 4.0f),
                new Vector3(4.8f, 5.2f, 4.6f), new Vector3(4.8f, 5.2f, 4.6f),
                new Vector3(3.2f, 2.2f, 3.0f), new Vector3(3.2f, 2.2f, 3.0f),
                new Vector3(5.5f, 4.0f, 9.5f),
                new Vector3(2.1f, 1.8f, 2.2f),
                new Vector3(2.2f, 1.9f, 2.3f)
            };

            GameObject[] cliffRockPrefabs = LoadExternalPrefabs(ExternalNatureDir, "Rock_1.glb", "Rock_2.glb", "Rock_3.glb");
            for (int i = 0; i < cliffPositions.Length; i++)
            {
                bool isWet = i >= 6 || i == 2 || i == 3;
                if (cliffRockPrefabs.Length > 0 && i < 8)
                {
                    GameObject rockInst = (GameObject)PrefabUtility.InstantiatePrefab(cliffRockPrefabs[i % cliffRockPrefabs.Length], waterEnv.transform);
                    rockInst.name = $"CliffBoulder_{i}";
                    rockInst.transform.position = cliffPositions[i];
                    rockInst.transform.rotation = Quaternion.Euler(i * 19f, i * 41f, i * 13f);
                    rockInst.transform.localScale = cliffScales[i] * 0.9f;
                    foreach (var mf in rockInst.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh != null)
                        {
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                        }
                    }
                }
                else
                {
                    Mesh rockMesh = (i % 2 == 0) ? cliffRockA : cliffRockB;
                    CreateMeshChild(waterEnv.transform, $"CliffBoulder_{i}", rockMesh,
                        cliffPositions[i], cliffScales[i], isWet ? mats.wetRock : mats.rock,
                        true, Quaternion.Euler(i * 19f, i * 41f, i * 13f));
                }
            }

            Mesh mainWaterfallMesh = CreateCurvedWaterfallMesh("Mesh_Waterfall_Main", 16, 20, 0f, makeLowPolyFlat: false);
            GameObject waterfallGo = CreateMeshChild(waterEnv.transform, "Waterfall_22m", mainWaterfallMesh,
                Vector3.zero, Vector3.one, mats.waterfall, false);

            Mesh foamWaterfallMesh = CreateCurvedWaterfallMesh("Mesh_Waterfall_Foam", 14, 18, 0.18f, makeLowPolyFlat: false);
            GameObject waterfallFoamGo = CreateMeshChild(waterEnv.transform, "Waterfall_InnerFoam", foamWaterfallMesh,
                Vector3.zero, Vector3.one, mats.waterfallFoam, false);

            Mesh crestStreamMesh = CreateUpperCrestStreamMesh("Mesh_Waterfall_Crest");
            GameObject waterfallCrestGo = CreateMeshChild(waterEnv.transform, "Waterfall_UpperStream", crestStreamMesh,
                Vector3.zero, Vector3.one, mats.waterfall, false);

            AudioSource wfAudio = waterfallGo.AddComponent<AudioSource>();
            wfAudio.playOnAwake = true;
            wfAudio.loop = true;
            wfAudio.spatialBlend = 1f;

            Mesh lowPolyPondMesh = CreateLowPolyLakeDiskMesh("Mesh_LowPolyPond_Main", 11.6f, 19.2f, 12, 32);
            GameObject cliffPond = CreateMeshChild(waterEnv.transform, "Water_Scene", lowPolyPondMesh,
                new Vector3(69.5f, -0.45f, 2f), Vector3.one, mats.water, false);

            for (int r = 0; r < 36; r++)
            {
                float ang = (r / 36f) * Mathf.PI * 2f;
                float wobble = 1f + 0.06f * Mathf.Sin(ang * 4f) + 0.05f * Mathf.Cos(ang * 7f);
                float radX = 11.2f * wobble;
                float radZ = 18.8f * wobble;
                Vector3 rp = new Vector3(69.5f + Mathf.Cos(ang) * radX, -0.42f, 2f + Mathf.Sin(ang) * radZ);
                if (rp.x < 59.2f) continue;
                float rs = (r % 2 == 0) ? 1.45f : 0.92f;
                CreateMeshChild(waterEnv.transform, $"CliffShoreRock_{r}", (r % 2 == 0) ? shoreRockMesh : cliffRockA,
                    rp, new Vector3(rs * 1.45f, rs * 0.68f, rs * 1.15f),
                    (r % 3 == 0) ? mats.wetRock : mats.rock, false,
                    Quaternion.Euler(r * 17f, ang * 57f, r * 11f));
            }

            GameObject foamRingGo = new GameObject("Waterfall_BaseFoamRing");
            foamRingGo.transform.SetParent(waterEnv.transform, false);
            foamRingGo.transform.position = new Vector3(73.2f, -0.42f, 2f);
            foamRingGo.AddComponent<MeshRenderer>().enabled = false;

            Mesh lowPolySmallPondMesh = CreateLowPolyLakeDiskMesh("Mesh_LowPolyPond_Small", 10.2f, 8.8f, 12, 32);
            GameObject farPond = CreateMeshChild(waterEnv.transform, "Pond_Object", lowPolySmallPondMesh,
                new Vector3(12f, -0.45f, 52f), Vector3.one, mats.water, false);
            for (int r = 0; r < 32; r++)
            {
                float ang = (r / 32f) * Mathf.PI * 2f;
                float wobble = 1f + 0.07f * Mathf.Sin(ang * 5f) + 0.05f * Mathf.Cos(ang * 3f);
                float radX = 9.9f * wobble;
                float radZ = 8.5f * wobble;
                Vector3 rp = new Vector3(12f + Mathf.Cos(ang) * radX, -0.42f, 52f + Mathf.Sin(ang) * radZ);
                float rs = (r % 3 == 0) ? 1.35f : (r % 2 == 0 ? 0.95f : 0.70f);
                CreateMeshChild(waterEnv.transform, $"PondRock_{r}", (r % 2 == 0) ? shoreRockMesh : cliffRockB,
                    rp, new Vector3(rs * 1.4f, rs * 0.65f, rs * 1.1f),
                    (r % 2 == 0) ? mats.wetRock : mats.rock, false,
                    Quaternion.Euler(r * 15f, ang * 57f, r * 9f));
            }

            ParticleSystem splashPs = CreateWaterfallParticleSystem(
                waterEnv.transform, "Waterfall_SplashFX", new Vector3(73.2f, -0.40f, 2f),
                mats.particleSplash, rate: 120f, maxParticles: 450,
                lifetimeMin: 0.9f, lifetimeMax: 1.7f, speedMin: 2.8f, speedMax: 6.4f,
                sizeMin: 0.75f, sizeMax: 2.1f, gravity: 0.65f,
                boxScale: new Vector3(3.4f, 0.6f, 9.6f), startAlpha: 0.85f);

            ParticleSystem mistPs = CreateWaterfallParticleSystem(
                waterEnv.transform, "Waterfall_MistFX", new Vector3(72.2f, 0.35f, 2f),
                mats.particleMist, rate: 34f, maxParticles: 160,
                lifetimeMin: 2.4f, lifetimeMax: 4.2f, speedMin: 0.8f, speedMax: 2.1f,
                sizeMin: 3.2f, sizeMax: 6.8f, gravity: -0.06f,
                boxScale: new Vector3(5.2f, 1.4f, 11.2f), startAlpha: 0.36f);

            CreateWaterfallParticleSystem(
                waterEnv.transform, "Waterfall_CrestSprayFX", new Vector3(82.1f, 20.1f, 2f),
                mats.particleSplash, rate: 45f, maxParticles: 180,
                lifetimeMin: 0.6f, lifetimeMax: 1.2f, speedMin: 1.2f, speedMax: 2.8f,
                sizeMin: 0.55f, sizeMax: 1.45f, gravity: 0.85f,
                boxScale: new Vector3(1.2f, 0.4f, 7.2f), startAlpha: 0.65f);

            CreateWaterfallParticleSystem(
                waterEnv.transform, "Waterfall_DropletsFX", new Vector3(78.0f, 12.5f, 2f),
                mats.particleSplash, rate: 75f, maxParticles: 280,
                lifetimeMin: 1.0f, lifetimeMax: 1.5f, speedMin: 0.5f, speedMax: 1.8f,
                sizeMin: 0.25f, sizeMax: 0.65f, gravity: 1.25f,
                boxScale: new Vector3(2.2f, 6.0f, 8.2f), startAlpha: 0.72f);

            return new WaterRefs
            {
                waterfallRenderer = waterfallGo.GetComponent<Renderer>(),
                waterfallSecondaryRenderer = waterfallFoamGo.GetComponent<Renderer>(),
                waterfallCrestRenderer = waterfallCrestGo.GetComponent<Renderer>(),
                foamRingRenderer = foamRingGo.GetComponent<Renderer>(),
                splashParticles = splashPs,
                mistParticles = mistPs,
                pondRenderer = cliffPond.GetComponent<Renderer>(),
                riverRenderer = farPond.GetComponent<Renderer>(),
                waterfallAudioSource = wfAudio
            };
        }

        private static ParticleSystem CreateWaterfallParticleSystem(
            Transform parent, string name, Vector3 localPos, Material mat,
            float rate, int maxParticles, float lifetimeMin, float lifetimeMax,
            float speedMin, float speedMax, float sizeMin, float sizeMax,
            float gravity, Vector3 boxScale, float startAlpha)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new Color(0.95f, 0.99f, 1f, startAlpha);
            main.gravityModifier = gravity;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 1.45f)
            );
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.97f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = grad;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static Mesh CreateLowPolyLakeDiskMesh(string meshName, float radiusX, float radiusZ, int rings, int sectors)
        {
            var ringPts = new List<Vector3>[rings + 1];
            ringPts[0] = new List<Vector3> { Vector3.zero };

            for (int r = 1; r <= rings; r++)
            {
                float frac = (float)r / rings;
                ringPts[r] = new List<Vector3>(sectors);
                for (int s = 0; s < sectors; s++)
                {
                    float ang = (s / (float)sectors) * Mathf.PI * 2f;
                    float organic = 1f + 0.08f * Mathf.Sin(ang * 3f + 0.5f) + 0.06f * Mathf.Cos(ang * 5f - 0.3f);
                    float rx = radiusX * frac * organic;
                    float rz = radiusZ * frac * organic;
                    ringPts[r].Add(new Vector3(Mathf.Cos(ang) * rx, 0f, Mathf.Sin(ang) * rz));
                }
            }

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void AddFlatTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(c); verts.Add(b);
                uvs.Add(new Vector2(a.x / (radiusX * 2f) + 0.5f, a.z / (radiusZ * 2f) + 0.5f));
                uvs.Add(new Vector2(c.x / (radiusX * 2f) + 0.5f, c.z / (radiusZ * 2f) + 0.5f));
                uvs.Add(new Vector2(b.x / (radiusX * 2f) + 0.5f, b.z / (radiusZ * 2f) + 0.5f));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            for (int s = 0; s < sectors; s++)
            {
                AddFlatTri(ringPts[0][0], ringPts[1][s], ringPts[1][(s + 1) % sectors]);
            }

            for (int r = 1; r < rings; r++)
            {
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    Vector3 i0 = ringPts[r][s];
                    Vector3 i1 = ringPts[r][next];
                    Vector3 o0 = ringPts[r + 1][s];
                    Vector3 o1 = ringPts[r + 1][next];
                    AddFlatTri(i0, o0, o1);
                    AddFlatTri(i0, o1, i1);
                }
            }

            return SaveMeshAsset(meshName, verts.ToArray(), uvs.ToArray(), tris.ToArray());
        }

        private static Mesh CreateCurvedWaterfallMesh(string meshName, int segX, int segY, float normalOffset, bool makeLowPolyFlat = false)
        {
            int cols = segX + 1;
            int rows = segY + 1;
            Vector3[] verts = new Vector3[cols * rows];
            Vector2[] uvs = new Vector2[cols * rows];
            int[] tris = new int[segX * segY * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = (float)r / segY;
                float xBase = Mathf.Lerp(83.0f, 73.0f, Mathf.Pow(v, 0.72f));
                float yBase = Mathf.Lerp(20.6f, -0.85f, Mathf.Pow(v, 1.42f));
                float halfWidth = Mathf.Lerp(3.75f, 5.45f, Mathf.SmoothStep(0f, 1f, v));

                float vNext = Mathf.Min(1f, v + 0.02f);
                float xNext = Mathf.Lerp(83.0f, 73.0f, Mathf.Pow(vNext, 0.72f));
                float yNext = Mathf.Lerp(20.6f, -0.85f, Mathf.Pow(vNext, 1.42f));
                Vector2 tangent = new Vector2(xNext - xBase, yNext - yBase).normalized;
                Vector2 outNormal = new Vector2(tangent.y, -tangent.x);

                for (int c = 0; c < cols; c++)
                {
                    float u = (float)c / segX;
                    float zPos = Mathf.Lerp(2f - halfWidth, 2f + halfWidth, u);

                    float wave = Mathf.Sin(u * Mathf.PI * 5f) * 0.28f * Mathf.Sin(v * Mathf.PI);
                    float arch = Mathf.Sin(u * Mathf.PI) * 0.55f * (1f - v * 0.4f);
                    float offsetTotal = normalOffset + wave + arch;

                    int idx = r * cols + c;
                    verts[idx] = new Vector3(xBase + outNormal.x * offsetTotal, yBase + outNormal.y * offsetTotal, zPos);
                    uvs[idx] = new Vector2(u * 1.4f, 1f - v * 2.2f);
                }
            }

            int t = 0;
            for (int r = 0; r < segY; r++)
            {
                for (int c = 0; c < segX; c++)
                {
                    int i0 = r * cols + c;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * cols + c;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            if (makeLowPolyFlat)
            {
                Vector3[] flatVerts = new Vector3[tris.Length];
                Vector2[] flatUvs = new Vector2[tris.Length];
                int[] flatTris = new int[tris.Length];
                for (int i = 0; i < tris.Length; i++)
                {
                    flatVerts[i] = verts[tris[i]];
                    flatUvs[i] = uvs[tris[i]];
                    flatTris[i] = i;
                }
                return SaveMeshAsset(meshName, flatVerts, flatUvs, flatTris);
            }

            return SaveMeshAsset(meshName, verts, uvs, tris);
        }

        private static Mesh CreateUpperCrestStreamMesh(string meshName)
        {
            int segX = 14;
            int segY = 10;
            int cols = segX + 1;
            int rows = segY + 1;
            Vector3[] verts = new Vector3[cols * rows];
            Vector2[] uvs = new Vector2[cols * rows];
            int[] tris = new int[segX * segY * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = (float)r / segY;
                float x = Mathf.Lerp(92.5f, 82.8f, v);
                float y = Mathf.Lerp(21.4f, 20.55f, Mathf.Pow(v, 1.5f));
                float halfW = Mathf.Lerp(2.8f, 3.75f, v);
                for (int c = 0; c < cols; c++)
                {
                    float u = (float)c / segX;
                    float z = Mathf.Lerp(2f - halfW, 2f + halfW, u) + Mathf.Sin(v * Mathf.PI) * 0.6f;
                    int idx = r * cols + c;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(u, 1f - v * 1.5f);
                }
            }

            int t = 0;
            for (int r = 0; r < segY; r++)
            {
                for (int c = 0; c < segX; c++)
                {
                    int i0 = r * cols + c;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * cols + c;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            return SaveMeshAsset(meshName, verts, uvs, tris);
        }

        private static Mesh CreateOrganicRockMesh(string meshName, int subdivisions, float jaggedness, int seed)
        {
            int seg = subdivisions * 6;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (Vector3 localUp in dirs)
            {
                Vector3 axisA = new Vector3(localUp.y, localUp.z, localUp.x);
                Vector3 axisB = Vector3.Cross(localUp, axisA);
                int baseIdx = verts.Count;

                for (int y = 0; y <= seg; y++)
                {
                    for (int x = 0; x <= seg; x++)
                    {
                        Vector2 p = new Vector2((float)x / seg, (float)y / seg);
                        Vector3 pointOnCube = localUp + (p.x - 0.5f) * 2f * axisA + (p.y - 0.5f) * 2f * axisB;
                        Vector3 dir = pointOnCube.normalized;

                        float n1 = Mathf.PerlinNoise((dir.x + seed) * 1.8f, (dir.y + dir.z + seed) * 1.8f);
                        float n2 = Mathf.PerlinNoise((dir.z + seed * 1.7f) * 3.6f, (dir.x - dir.y + seed) * 3.6f) * 0.45f;
                        float strata = Mathf.Abs(Mathf.Sin(dir.y * 5.5f + seed)) * 0.14f;
                        float radius = 0.5f * (1f + (n1 + n2 - 0.7f) * jaggedness - strata * jaggedness);

                        verts.Add(dir * radius);
                        uvs.Add(p);
                    }
                }

                int stride = seg + 1;
                for (int y = 0; y < seg; y++)
                {
                    for (int x = 0; x < seg; x++)
                    {
                        int i0 = baseIdx + y * stride + x;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i1); tris.Add(i2);
                        tris.Add(i1); tris.Add(i3); tris.Add(i2);
                    }
                }
            }

            return SaveMeshAsset(meshName, verts.ToArray(), uvs.ToArray(), tris.ToArray());
        }

        private static GameObject CreateMeshChild(Transform parent, string name, Mesh mesh,
            Vector3 localPos, Vector3 localScale, Material mat, bool addCollider, Quaternion? localRot = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;

            if (addCollider)
            {
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            return go;
        }

        private struct FloraFaunaRefs
        {
            public List<EnvironmentEffects.DeerAgent> deerAgents;
            public List<Transform> canopies;
        }

        private const string ExternalNatureDir = "Assets/ExternalAssets/Quaternius/Nature";
        private const string ExternalAnimalsDir = "Assets/ExternalAssets/Quaternius/Animals";

        private static GameObject[] LoadExternalPrefabs(string folder, params string[] fileNames)
        {
            var list = new List<GameObject>();
            foreach (string file in fileNames)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{file}");
                if (asset != null) list.Add(asset);
            }
            return list.ToArray();
        }

        private static FloraFaunaRefs CreatePineTreesAndDeer(Transform parent, Terrain terrain, List<TrackSample> samples, MaterialSet mats)
        {
            GameObject faunaRoot = new GameObject("Fauna_Environment");
            faunaRoot.transform.SetParent(parent, false);

            GameObject[] pinePrefabs = LoadExternalPrefabs(ExternalNatureDir, "PineTree_1.glb", "PineTree_2.glb", "PineTree_3.glb");
            GameObject[] grassPrefabs = LoadExternalPrefabs(ExternalNatureDir, "Grass.glb", "Grass_2.glb", "Grass_Short.glb");
            GameObject[] bushPrefabs = LoadExternalPrefabs(ExternalNatureDir, "Bush_1.glb", "Bush_2.glb", "Flowers.glb");
            GameObject[] mossRockPrefabs = LoadExternalPrefabs(ExternalNatureDir, "Rock_Moss_1.glb", "Rock_Moss_2.glb", "Rock_Moss_3.glb");
            GameObject[] animalPrefabs = LoadExternalPrefabs(ExternalAnimalsDir, "Deer.glb", "Stag.glb", "Fox.glb");

            Mesh coneMesh = CreateConeMesh(1.0f, 2.2f, 10);
            var canopies = new List<Transform>();
            var deerList = new List<EnvironmentEffects.DeerAgent>();

            Vector2[] treeCoords =
            {
                new Vector2( 2f,  12f), new Vector2( 7f,  18f), new Vector2(-3f,  21f), new Vector2( 5f,  27f),
                new Vector2(-8f,  14f), new Vector2(10f,  23f), new Vector2(-12f, -32f), new Vector2(15f, -35f),
                new Vector2(-1f,  31f), new Vector2(13f,  14f), new Vector2(-12f,  25f), new Vector2(18f,  30f),
                new Vector2(-16f, -22f), new Vector2(18f, -12f), new Vector2(-6f,  -40f), new Vector2( 9f, -44f),
                new Vector2( 82f, 55f), new Vector2(86f, 38f), new Vector2(84f, 18f), new Vector2(86f, -4f),
                new Vector2( 84f, -26f), new Vector2(80f, -48f), new Vector2(74f, -68f),
                new Vector2( 94f, 48f), new Vector2(96f, 28f), new Vector2(95f,  8f), new Vector2(94f, -15f),
                new Vector2( 92f, -38f), new Vector2(88f, -58f), new Vector2(82f, -76f),
                new Vector2( 56f, 88f), new Vector2(36f, 96f), new Vector2(16f, 100f), new Vector2(-8f, 102f),
                new Vector2(-32f, 96f), new Vector2(-54f, 90f), new Vector2(-72f, 78f),
                new Vector2( 66f, 76f), new Vector2(46f, 92f), new Vector2(26f, 104f), new Vector2( 4f, 105f),
                new Vector2(-20f, 102f), new Vector2(-44f, 94f), new Vector2(-64f, 84f), new Vector2(-80f, 70f),
                new Vector2(-88f, 62f), new Vector2(-95f, 14f), new Vector2(-88f, -12f),
                new Vector2(-84f, -36f), new Vector2(-80f, -60f), new Vector2(-66f, -84f),
                new Vector2(-96f, 50f), new Vector2(-98f, 24f), new Vector2(-98f,  0f),
                new Vector2(-94f, -24f), new Vector2(-90f, -48f), new Vector2(-76f, -72f),
                new Vector2(-42f, -96f), new Vector2(-16f, -100f), new Vector2(12f, -98f),
                new Vector2(38f, -92f), new Vector2(58f, -82f),
                new Vector2(-54f, -90f), new Vector2(-28f, -102f), new Vector2(-2f, -104f),
                new Vector2(25f, -96f), new Vector2(48f, -88f), new Vector2(68f, -74f)
            };

            for (int i = 0; i < treeCoords.Length; i++)
            {
                Vector3 pos = new Vector3(treeCoords[i].x, 0f, treeCoords[i].y);
                if (DistanceToTrack(pos, samples) < 11.5f) continue;
                if (pos.x < -56f && pos.z > -15f && pos.z < 50f) continue;
                if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(69.5f, 2f)) < 24f && Mathf.Abs(pos.x - 69.5f) < 14f) continue;
                if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(12f, 52f)) < 13f) continue;

                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;
                if (pos.y < -0.15f) continue;
                float scale = 1.0f + ((i * 37) % 10) * 0.06f;

                if (pinePrefabs.Length > 0)
                {
                    GameObject prefab = pinePrefabs[i % pinePrefabs.Length];
                    GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, faunaRoot.transform);
                    tree.name = $"PineTree_{i:00}";
                    tree.transform.position = pos;
                    tree.transform.rotation = Quaternion.Euler(0f, (i * 53f) % 360f, 0f);
                    tree.transform.localScale = Vector3.one * (scale * 2.65f);
                    canopies.Add(tree.transform);
                }
                else
                {
                    Transform canopy = CreatePineTree(faunaRoot.transform, $"PineTree_{i:00}", pos, scale, coneMesh, mats, (i % 2 == 0));
                    canopies.Add(canopy);
                }
            }

            if (grassPrefabs.Length > 0 || bushPrefabs.Length > 0)
            {
                GameObject foliageGroup = new GameObject("Grass_And_Foliage");
                foliageGroup.transform.SetParent(faunaRoot.transform, false);

                Random.InitState(2026);
                for (int g = 0; g < 260; g++)
                {
                    float rx = Random.Range(-92f, 80f);
                    float rz = Random.Range(-92f, 92f);
                    Vector3 gPos = new Vector3(rx, 0f, rz);

                    if (DistanceToTrack(gPos, samples) < 10.5f) continue;
                    if (rx < -56f && rz > -14f && rz < 50f) continue;
                    if (Vector2.Distance(new Vector2(rx, rz), new Vector2(12f, 52f)) < 12.5f) continue;
                    if (Mathf.Abs(rx - 69.5f) < 14.0f && Mathf.Abs(rz - 2f) < 23.0f) continue;

                    gPos.y = terrain.SampleHeight(gPos) + terrain.transform.position.y;
                    if (gPos.y < -0.10f) continue;
                    bool spawnBush = (g % 5 == 0) && bushPrefabs.Length > 0;
                    GameObject[] pool = spawnBush ? bushPrefabs : grassPrefabs;
                    if (pool.Length == 0) continue;

                    GameObject prefab = pool[g % pool.Length];
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, foliageGroup.transform);
                    inst.name = spawnBush ? $"Bush_{g:000}" : $"Grass_{g:000}";
                    inst.transform.position = gPos;
                    inst.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    float s = spawnBush ? Random.Range(1.45f, 2.25f) : Random.Range(1.85f, 3.10f);
                    inst.transform.localScale = Vector3.one * s;
                }
            }

            if (mossRockPrefabs.Length > 0)
            {
                GameObject mossGroup = new GameObject("Mossy_ShoreRocks");
                mossGroup.transform.SetParent(faunaRoot.transform, false);
                Vector2[] rockSpots =
                {
                    new Vector2(58f, 12f), new Vector2(59f, -8f), new Vector2(77f, 19f),
                    new Vector2(77f, -15f), new Vector2(66f, -21f),
                    new Vector2(23f, 54f), new Vector2(1f, 50f), new Vector2(14f, 41f)
                };
                for (int r = 0; r < rockSpots.Length; r++)
                {
                    Vector3 rp = new Vector3(rockSpots[r].x, 0f, rockSpots[r].y);
                    rp.y = terrain.SampleHeight(rp) + terrain.transform.position.y;
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(mossRockPrefabs[r % mossRockPrefabs.Length], mossGroup.transform);
                    inst.name = $"MossRock_{r:00}";
                    inst.transform.position = rp;
                    inst.transform.rotation = Quaternion.Euler(0f, r * 47f, 0f);
                    inst.transform.localScale = Vector3.one * (1.2f + (r % 3) * 0.35f);
                }
            }

            Vector2[] deerCoords =
            {
                new Vector2(-7f, -16f), new Vector2(14f, -24f), new Vector2(4f, -34f),
                new Vector2(12f,  6f), new Vector2(-18f, 86f), new Vector2(74f, 68f)
            };

            for (int i = 0; i < deerCoords.Length; i++)
            {
                Vector3 pos = new Vector3(deerCoords[i].x, 0f, deerCoords[i].y);
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;

                if (animalPrefabs.Length > 0)
                {
                    GameObject prefab = animalPrefabs[i % animalPrefabs.Length];
                    GameObject animal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, faunaRoot.transform);
                    animal.name = $"{prefab.name}_{i:00}";
                    animal.transform.position = pos;
                    animal.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    float aScale = (prefab.name == "Fox") ? 0.75f : 0.92f;
                    animal.transform.localScale = Vector3.one * aScale;
                    deerList.Add(new EnvironmentEffects.DeerAgent { root = animal.transform, neckPivot = null });
                }
                else
                {
                    deerList.Add(CreateDeer(faunaRoot.transform, $"Deer_{i:00}", pos, mats));
                }
            }

            return new FloraFaunaRefs { deerAgents = deerList, canopies = canopies };
        }

        private static Transform CreatePineTree(Transform parent, string name, Vector3 pos, float scale, Mesh coneMesh, MaterialSet mats, bool lighter)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            CreatePrimitiveChild(tree.transform, "Trunk", PrimitiveType.Cylinder, new Vector3(0f, 1.3f, 0f), new Vector3(0.42f, 1.3f, 0.42f), mats.wood, true);

            GameObject canopy = new GameObject("Canopy");
            canopy.transform.SetParent(tree.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 1.9f, 0f);

            Material fMat = lighter ? mats.foliageLight : mats.foliage;
            CreateConeChild(canopy.transform, "Cone_Bottom", coneMesh, new Vector3(0f, 0.0f, 0f), new Vector3(2.2f, 1.4f, 2.2f), fMat);
            CreateConeChild(canopy.transform, "Cone_Mid", coneMesh, new Vector3(0f, 1.5f, 0f), new Vector3(1.65f, 1.25f, 1.65f), fMat);
            CreateConeChild(canopy.transform, "Cone_Top", coneMesh, new Vector3(0f, 2.8f, 0f), new Vector3(1.1f, 1.15f, 1.1f), fMat);

            return canopy.transform;
        }

        private static void CreateConeChild(Transform parent, string name, Mesh coneMesh, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Mesh CreateConeMesh(float radius, float height, int segments)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 tip = new Vector3(0f, height, 0f);
            Vector3 bottomCenter = Vector3.zero;

            for (int i = 0; i < segments; i++)
            {
                float a0 = ((float)i / segments) * Mathf.PI * 2f;
                float a1 = ((float)(i + 1) / segments) * Mathf.PI * 2f;

                Vector3 v0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 v1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);

                int b = verts.Count;
                verts.Add(v0); verts.Add(v1); verts.Add(tip);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0.5f, 1));
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);

                int c = verts.Count;
                verts.Add(bottomCenter); verts.Add(v0); verts.Add(v1);
                uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                tris.Add(c); tris.Add(c + 1); tris.Add(c + 2);
            }

            return SaveMeshAsset("Mesh_PineCone", verts.ToArray(), uvs.ToArray(), tris.ToArray());
        }

        private static EnvironmentEffects.DeerAgent CreateDeer(Transform parent, string name, Vector3 pos, MaterialSet mats)
        {
            GameObject deer = new GameObject(name);
            deer.transform.SetParent(parent, false);
            deer.transform.position = pos;
            deer.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            CreatePrimitiveChild(deer.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.48f, 0.65f, 0.48f), mats.deer, false, Quaternion.Euler(90f, 0f, 0f));
            CreatePrimitiveChild(deer.transform, "Leg_FL", PrimitiveType.Cube, new Vector3(-0.15f, 0.42f, 0.30f), new Vector3(0.09f, 0.84f, 0.09f), mats.deer, false);
            CreatePrimitiveChild(deer.transform, "Leg_FR", PrimitiveType.Cube, new Vector3( 0.15f, 0.42f, 0.30f), new Vector3(0.09f, 0.84f, 0.09f), mats.deer, false);
            CreatePrimitiveChild(deer.transform, "Leg_RL", PrimitiveType.Cube, new Vector3(-0.15f, 0.42f, -0.30f), new Vector3(0.09f, 0.84f, 0.09f), mats.deer, false);
            CreatePrimitiveChild(deer.transform, "Leg_RR", PrimitiveType.Cube, new Vector3( 0.15f, 0.42f, -0.30f), new Vector3(0.09f, 0.84f, 0.09f), mats.deer, false);

            GameObject neck = new GameObject("NeckPivot");
            neck.transform.SetParent(deer.transform, false);
            neck.transform.localPosition = new Vector3(0f, 1.1f, 0.42f);

            CreatePrimitiveChild(neck.transform, "Neck", PrimitiveType.Cube, new Vector3(0f, 0.28f, 0.08f), new Vector3(0.16f, 0.55f, 0.16f), mats.deer, false);
            CreatePrimitiveChild(neck.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 0.58f, 0.18f), new Vector3(0.18f, 0.20f, 0.34f), mats.deer, false);

            return new EnvironmentEffects.DeerAgent
            {
                root = deer.transform,
                neckPivot = neck.transform
            };
        }

        private static void CreateOffRoadZones(Transform parent)
        {
            GameObject offRoadRoot = new GameObject("OffRoad_Zones");
            offRoadRoot.transform.SetParent(parent, false);

            CreateOffRoadTrigger(offRoadRoot.transform, "OffRoad_Zone_Infield", new Vector3(2f, 0.5f, -2f), new Vector3(44f, 4f, 92f));
            CreateOffRoadTrigger(offRoadRoot.transform, "OffRoad_Zone_East", new Vector3(95f, 2f, 0f), new Vector3(50f, 20f, 220f));
            CreateOffRoadTrigger(offRoadRoot.transform, "OffRoad_Zone_West", new Vector3(-92f, 2f, 0f), new Vector3(55f, 30f, 220f));
            CreateOffRoadTrigger(offRoadRoot.transform, "OffRoad_Zone_North", new Vector3(0f, 2f, 102f), new Vector3(180f, 20f, 42f));
            CreateOffRoadTrigger(offRoadRoot.transform, "OffRoad_Zone_South", new Vector3(0f, 2f, -100f), new Vector3(180f, 20f, 42f));
        }

        private static void CreateOffRoadTrigger(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.tag = "OffRoad_Zone";

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
        }

        private static CarController CreatePlayerCar(Vector3 spawnPos, Quaternion spawnRot, MaterialSet mats, CheckpointManager cpMgr)
        {
            GameObject carGo = new GameObject("PlayerCar");
            carGo.transform.SetPositionAndRotation(spawnPos, spawnRot);

            Rigidbody rb = carGo.AddComponent<Rigidbody>();
            rb.mass = 1500f;
            rb.linearDamping = 0.04f;
            rb.angularDamping = 0.15f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            BoxCollider mainCol = carGo.AddComponent<BoxCollider>();
            mainCol.center = new Vector3(0f, 0.56f, 0f);
            mainCol.size = new Vector3(1.94f, 0.64f, 4.46f);

            GameObject visuals = new GameObject("Car_Visuals");
            visuals.transform.SetParent(carGo.transform, false);

            CreatePrimitiveChild(visuals.transform, "Underbody_Carbon", PrimitiveType.Cube, new Vector3(0f, 0.24f, 0f), new Vector3(1.94f, 0.10f, 4.48f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Chassis_Main", PrimitiveType.Cube, new Vector3(0f, 0.46f, -0.05f), new Vector3(1.86f, 0.36f, 4.25f), mats.carBody, false);

            CreatePrimitiveChild(visuals.transform, "Front_Nose", PrimitiveType.Cube, new Vector3(0f, 0.40f, 1.98f), new Vector3(1.78f, 0.24f, 0.62f), mats.carBody, false, Quaternion.Euler(12f, 0f, 0f));
            CreatePrimitiveChild(visuals.transform, "Splitter_Front", PrimitiveType.Cube, new Vector3(0f, 0.21f, 2.18f), new Vector3(1.98f, 0.06f, 0.42f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Front_Grille", PrimitiveType.Cube, new Vector3(0f, 0.33f, 2.24f), new Vector3(1.15f, 0.16f, 0.10f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Hood_Slope", PrimitiveType.Cube, new Vector3(0f, 0.62f, 1.28f), new Vector3(1.56f, 0.14f, 1.48f), mats.carBody, false, Quaternion.Euler(7f, 0f, 0f));
            CreatePrimitiveChild(visuals.transform, "Hood_Vent", PrimitiveType.Cube, new Vector3(0f, 0.68f, 1.38f), new Vector3(0.72f, 0.05f, 0.52f), mats.carAccent, false, Quaternion.Euler(7f, 0f, 0f));

            CreatePrimitiveChild(visuals.transform, "Fender_FL", PrimitiveType.Cube, new Vector3(-0.84f, 0.56f, 1.38f), new Vector3(0.32f, 0.28f, 1.15f), mats.carBody, false);
            CreatePrimitiveChild(visuals.transform, "Fender_FR", PrimitiveType.Cube, new Vector3( 0.84f, 0.56f, 1.38f), new Vector3(0.32f, 0.28f, 1.15f), mats.carBody, false);
            CreatePrimitiveChild(visuals.transform, "Fender_RL", PrimitiveType.Cube, new Vector3(-0.86f, 0.60f, -1.38f), new Vector3(0.36f, 0.32f, 1.25f), mats.carBody, false);
            CreatePrimitiveChild(visuals.transform, "Fender_RR", PrimitiveType.Cube, new Vector3( 0.86f, 0.60f, -1.38f), new Vector3(0.36f, 0.32f, 1.25f), mats.carBody, false);
            CreatePrimitiveChild(visuals.transform, "SideSkirt_L", PrimitiveType.Cube, new Vector3(-0.97f, 0.26f, 0f), new Vector3(0.12f, 0.12f, 2.25f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "SideSkirt_R", PrimitiveType.Cube, new Vector3( 0.97f, 0.26f, 0f), new Vector3(0.12f, 0.12f, 2.25f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "SideIntake_L", PrimitiveType.Cube, new Vector3(-0.92f, 0.52f, -0.58f), new Vector3(0.14f, 0.26f, 0.65f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "SideIntake_R", PrimitiveType.Cube, new Vector3( 0.92f, 0.52f, -0.58f), new Vector3(0.14f, 0.26f, 0.65f), mats.carAccent, false);

            CreatePrimitiveChild(visuals.transform, "Windshield_Front", PrimitiveType.Cube, new Vector3(0f, 0.88f, 0.45f), new Vector3(1.38f, 0.38f, 0.88f), mats.glass, false, Quaternion.Euler(28f, 0f, 0f));
            CreatePrimitiveChild(visuals.transform, "Cabin_Roof", PrimitiveType.Cube, new Vector3(0f, 0.96f, -0.25f), new Vector3(1.42f, 0.38f, 1.35f), mats.glass, false);
            CreatePrimitiveChild(visuals.transform, "Roof_Cap", PrimitiveType.Cube, new Vector3(0f, 1.15f, -0.25f), new Vector3(1.30f, 0.07f, 1.18f), mats.carBody, false);
            CreatePrimitiveChild(visuals.transform, "Rear_Deck", PrimitiveType.Cube, new Vector3(0f, 0.72f, -1.42f), new Vector3(1.62f, 0.20f, 1.25f), mats.carBody, false, Quaternion.Euler(-8f, 0f, 0f));
            CreatePrimitiveChild(visuals.transform, "Mirror_L", PrimitiveType.Cube, new Vector3(-0.98f, 0.76f, 0.48f), new Vector3(0.22f, 0.09f, 0.14f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Mirror_R", PrimitiveType.Cube, new Vector3( 0.98f, 0.76f, 0.48f), new Vector3(0.22f, 0.09f, 0.14f), mats.carAccent, false);

            CreatePrimitiveChild(visuals.transform, "Spoiler_Pylon_L", PrimitiveType.Cube, new Vector3(-0.56f, 0.88f, -1.96f), new Vector3(0.06f, 0.34f, 0.24f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Spoiler_Pylon_R", PrimitiveType.Cube, new Vector3( 0.56f, 0.88f, -1.96f), new Vector3(0.06f, 0.34f, 0.24f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Spoiler_Wing", PrimitiveType.Cube, new Vector3(0f, 1.06f, -2.02f), new Vector3(1.94f, 0.08f, 0.40f), mats.carAccent, false, Quaternion.Euler(9f, 0f, 0f));
            CreatePrimitiveChild(visuals.transform, "Rear_Diffuser", PrimitiveType.Cube, new Vector3(0f, 0.28f, -2.18f), new Vector3(1.65f, 0.18f, 0.24f), mats.carAccent, false);
            CreatePrimitiveChild(visuals.transform, "Exhaust_L", PrimitiveType.Cylinder, new Vector3(-0.42f, 0.30f, -2.24f), new Vector3(0.14f, 0.14f, 0.14f), mats.rim, false, Quaternion.Euler(90f, 0f, 0f));
            CreatePrimitiveChild(visuals.transform, "Exhaust_R", PrimitiveType.Cylinder, new Vector3( 0.42f, 0.30f, -2.24f), new Vector3(0.14f, 0.14f, 0.14f), mats.rim, false, Quaternion.Euler(90f, 0f, 0f));

            CreatePrimitiveChild(visuals.transform, "Headlight_L", PrimitiveType.Cube, new Vector3(-0.68f, 0.47f, 2.16f), new Vector3(0.38f, 0.09f, 0.12f), mats.headlight, false, Quaternion.Euler(10f, -12f, 0f));
            CreatePrimitiveChild(visuals.transform, "Headlight_R", PrimitiveType.Cube, new Vector3( 0.68f, 0.47f, 2.16f), new Vector3(0.38f, 0.09f, 0.12f), mats.headlight, false, Quaternion.Euler(10f,  12f, 0f));
            CreatePrimitiveChild(visuals.transform, "Taillight_Bar", PrimitiveType.Cube, new Vector3(0f, 0.56f, -2.18f), new Vector3(1.68f, 0.09f, 0.08f), mats.taillight, false);

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject spotGo = new GameObject(side < 0 ? "Headlight_Spot_L" : "Headlight_Spot_R");
                spotGo.transform.SetParent(visuals.transform, false);
                spotGo.transform.localPosition = new Vector3(side * 0.68f, 0.50f, 2.25f);
                spotGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                Light spot = spotGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 65f;
                spot.spotAngle = 62f;
                spot.intensity = 18f;
                spot.color = new Color(1f, 0.96f, 0.88f);
                spot.enabled = false;
            }

            GameObject seatAnchor = new GameObject("CockpitSeatAnchor");
            seatAnchor.transform.SetParent(carGo.transform, false);
            seatAnchor.transform.localPosition = new Vector3(-0.32f, 0.98f, -0.15f);

            GameObject hoodAnchor = new GameObject("HoodCameraAnchor");
            hoodAnchor.transform.SetParent(carGo.transform, false);
            hoodAnchor.transform.localPosition = new Vector3(0f, 1.05f, 0.85f);

            GameObject dustGo = new GameObject("OffRoadDustFX");
            dustGo.transform.SetParent(carGo.transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.2f, -2.1f);
            ParticleSystem dustPs = dustGo.AddComponent<ParticleSystem>();
            var dMain = dustPs.main;
            dMain.startLifetime = 0.8f;
            dMain.startSpeed = 2.5f;
            dMain.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            var dEm = dustPs.emission;
            dEm.rateOverTime = 24f;
            dEm.enabled = false;
            dustGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.particleSplash;

            GameObject colRoot = new GameObject("WheelColliders");
            colRoot.transform.SetParent(carGo.transform, false);
            GameObject meshRoot = new GameObject("WheelMeshes");
            meshRoot.transform.SetParent(carGo.transform, false);

            WheelCollider flCol = CreateWheelCollider(colRoot.transform, "FL_Col", new Vector3(-0.88f, 0.36f, 1.38f));
            WheelCollider frCol = CreateWheelCollider(colRoot.transform, "FR_Col", new Vector3( 0.88f, 0.36f, 1.38f));
            WheelCollider rlCol = CreateWheelCollider(colRoot.transform, "RL_Col", new Vector3(-0.88f, 0.36f, -1.38f));
            WheelCollider rrCol = CreateWheelCollider(colRoot.transform, "RR_Col", new Vector3( 0.88f, 0.36f, -1.38f));

            Transform flMesh = CreateWheelVisual(meshRoot.transform, "FL_Mesh", mats.tire, mats.rim);
            Transform frMesh = CreateWheelVisual(meshRoot.transform, "FR_Mesh", mats.tire, mats.rim);
            Transform rlMesh = CreateWheelVisual(meshRoot.transform, "RL_Mesh", mats.tire, mats.rim);
            Transform rrMesh = CreateWheelVisual(meshRoot.transform, "RR_Mesh", mats.tire, mats.rim);

            CarController cc = carGo.AddComponent<CarController>();
            cc.wheelFL = flCol; cc.wheelFR = frCol; cc.wheelRL = rlCol; cc.wheelRR = rrCol;
            cc.meshFL = flMesh; cc.meshFR = frMesh; cc.meshRL = rlMesh; cc.meshRR = rrMesh;
            cc.dustParticles = dustPs;
            cc.checkpointManager = cpMgr;

            return cc;
        }

        private static AIBotController CreateAIBotCar(
            Transform parent, string botName, Vector3 spawnPos, Quaternion spawnRot, Color bodyColor,
            MaterialSet mats, List<Transform> waypoints, CheckpointManager cpMgr)
        {
            CarController temp = CreatePlayerCar(spawnPos, spawnRot, mats, cpMgr);
            GameObject botGo = temp.gameObject;
            botGo.name = botName;
            botGo.transform.SetParent(parent, true);

            Material botMat = new Material(mats.carBody);
            botMat.SetColor("_BaseColor", bodyColor);
            botMat.color = bodyColor;
            foreach (var r in botGo.GetComponentsInChildren<Renderer>())
            {
                if (r.sharedMaterial == mats.carBody) r.sharedMaterial = botMat;
            }

            AIBotController ai = botGo.AddComponent<AIBotController>();
            ai.botName = botName;
            ai.wheelFL = temp.wheelFL; ai.wheelFR = temp.wheelFR;
            ai.wheelRL = temp.wheelRL; ai.wheelRR = temp.wheelRR;
            ai.meshFL = temp.meshFL; ai.meshFR = temp.meshFR;
            ai.meshRL = temp.meshRL; ai.meshRR = temp.meshRR;
            ai.waypoints = waypoints;
            ai.checkpointManager = cpMgr;

            Object.DestroyImmediate(temp);
            return ai;
        }

        private static List<Transform> CreateAIWaypoints(Transform parent, List<TrackSample> samples)
        {
            GameObject wpRoot = new GameObject("AI_Waypoints");
            var list = new List<Transform>();
            int step = Mathf.Max(1, samples.Count / 24);
            int idx = 0;
            for (int i = 16; i < samples.Count + 16; i += step)
            {
                int s = i % samples.Count;
                GameObject wp = new GameObject($"WP_{idx:00}");
                wp.transform.SetParent(wpRoot.transform, false);
                wp.transform.position = samples[s].center + Vector3.up * 0.4f;
                list.Add(wp.transform);
                idx++;
            }
            return list;
        }

        private static void CreatePitGarageAndShowcase(Transform parent, TrackSample startArchSample, MaterialSet mats)
        {
            GameObject garage = new GameObject("Pit_Garage");
            garage.transform.SetParent(parent, false);
            garage.transform.position = startArchSample.center - startArchSample.right * 17.2f - startArchSample.forward * 2.5f;
            garage.transform.rotation = Quaternion.LookRotation(startArchSample.forward, Vector3.up);

            // 1. Nền bê tông Pitlane & vạch dừng thay lốp
            CreatePrimitiveChild(garage.transform, "Pit_Apron", PrimitiveType.Cube, new Vector3(1.8f, 0.03f, 0f), new Vector3(15.2f, 0.06f, 35.5f), mats.grandstand, true);
            CreatePrimitiveChild(garage.transform, "Pit_SafetyStripe", PrimitiveType.Cube, new Vector3(6.8f, 0.065f, 0f), new Vector3(0.35f, 0.015f, 34.5f), mats.curbRed, false);

            float[] bayZ = { -10.6f, 0f, 10.6f };
            for (int b = 0; b < bayZ.Length; b++)
            {
                float zc = bayZ[b];
                string bayName = $"GarageBay_{b + 1}";

                // Ô dừng Pitbox kẻ vạch đỏ-trắng trước mỗi cửa gara
                CreatePrimitiveChild(garage.transform, $"{bayName}_PitBoxFrame", PrimitiveType.Cube, new Vector3(5.2f, 0.065f, zc), new Vector3(3.6f, 0.015f, 6.4f), mats.curbWhite, false);
                CreatePrimitiveChild(garage.transform, $"{bayName}_PitBoxInner", PrimitiveType.Cube, new Vector3(5.2f, 0.070f, zc), new Vector3(3.1f, 0.015f, 5.9f), mats.carAccent, false);

                // Tường hậu + vách ngăn kỹ thuật giữa các khoang
                CreatePrimitiveChild(garage.transform, $"{bayName}_BackWall", PrimitiveType.Cube, new Vector3(-3.8f, 2.25f, zc), new Vector3(0.45f, 4.5f, 10.0f), mats.grandstand, true);
                CreatePrimitiveChild(garage.transform, $"{bayName}_DividerL", PrimitiveType.Cube, new Vector3(-0.3f, 2.25f, zc - 4.85f), new Vector3(7.2f, 4.5f, 0.32f), mats.grandstand, true);
                CreatePrimitiveChild(garage.transform, $"{bayName}_DividerR", PrimitiveType.Cube, new Vector3(-0.3f, 2.25f, zc + 4.85f), new Vector3(7.2f, 4.5f, 0.32f), mats.grandstand, true);

                // Cột trụ thép chữ I mặt tiền + thanh giằng cảnh báo đỏ
                CreatePrimitiveChild(garage.transform, $"{bayName}_SteelColL", PrimitiveType.Cube, new Vector3(3.15f, 2.25f, zc - 4.65f), new Vector3(0.48f, 4.5f, 0.48f), mats.barrierPost, true);
                CreatePrimitiveChild(garage.transform, $"{bayName}_SteelColR", PrimitiveType.Cube, new Vector3(3.15f, 2.25f, zc + 4.65f), new Vector3(0.48f, 4.5f, 0.48f), mats.barrierPost, true);
                CreatePrimitiveChild(garage.transform, $"{bayName}_ColStripeL", PrimitiveType.Cube, new Vector3(3.40f, 1.1f, zc - 4.65f), new Vector3(0.06f, 0.45f, 0.50f), mats.curbRed, false);
                CreatePrimitiveChild(garage.transform, $"{bayName}_ColStripeR", PrimitiveType.Cube, new Vector3(3.40f, 1.1f, zc + 4.65f), new Vector3(0.06f, 0.45f, 0.50f), mats.curbRed, false);

                // Cửa cuốn kim loại xếp lớp phía trên cửa khoang
                for (int slat = 0; slat < 4; slat++)
                {
                    CreatePrimitiveChild(garage.transform, $"{bayName}_ShutterSlat_{slat}", PrimitiveType.Cube,
                        new Vector3(3.10f, 3.65f + slat * 0.22f, zc), new Vector3(0.18f, 0.18f, 8.8f), mats.barrier, false);
                }

                // Đèn trần LED đôi & tủ đồ nghề kỹ thuật bên trong gara
                CreatePrimitiveChild(garage.transform, $"{bayName}_LedBar_1", PrimitiveType.Cube, new Vector3(0.8f, 4.32f, zc - 1.6f), new Vector3(4.6f, 0.10f, 0.45f), mats.headlight, false);
                CreatePrimitiveChild(garage.transform, $"{bayName}_LedBar_2", PrimitiveType.Cube, new Vector3(0.8f, 4.32f, zc + 1.6f), new Vector3(4.6f, 0.10f, 0.45f), mats.headlight, false);

                CreatePrimitiveChild(garage.transform, $"{bayName}_ToolCabinet", PrimitiveType.Cube, new Vector3(-2.9f, 0.75f, zc - 2.6f), new Vector3(0.85f, 1.4f, 2.4f), mats.curbRed, false);
                CreatePrimitiveChild(garage.transform, $"{bayName}_WorkBench", PrimitiveType.Cube, new Vector3(-2.9f, 0.55f, zc + 2.4f), new Vector3(0.95f, 1.0f, 2.8f), mats.carAccent, false);

                // Bảng số hiệu khoang PIT 01 / 02 / 03 treo trên dầm
                CreatePrimitiveChild(garage.transform, $"{bayName}_NumberPlate", PrimitiveType.Cube, new Vector3(3.55f, 4.10f, zc), new Vector3(0.16f, 0.55f, 2.2f), mats.carAccent, false);
                GameObject bayNumObj = new GameObject($"{bayName}_NumberText");
                bayNumObj.transform.SetParent(garage.transform, false);
                bayNumObj.transform.localPosition = new Vector3(3.66f, 4.10f, zc);
                bayNumObj.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                var numTmp = bayNumObj.AddComponent<TMPro.TextMeshPro>();
                numTmp.text = $"PIT 0{b + 1}";
                numTmp.fontSize = 3.8f;
                numTmp.fontStyle = TMPro.FontStyles.Bold;
                numTmp.alignment = TMPro.TextAlignmentOptions.Center;
                numTmp.color = new Color(1f, 0.85f, 0.2f);
            }

            // 2. Tầng 2 VIP Lounge & Đài điều hành kính toàn cảnh có khung đố thép
            CreatePrimitiveChild(garage.transform, "VIP_Deck_Slab", PrimitiveType.Cube, new Vector3(0.4f, 4.62f, 0f), new Vector3(9.4f, 0.36f, 32.8f), mats.grandstand, true);
            CreatePrimitiveChild(garage.transform, "VIP_Fascia_Red", PrimitiveType.Cube, new Vector3(5.15f, 4.62f, 0f), new Vector3(0.22f, 0.42f, 33.0f), mats.curbRed, false);
            CreatePrimitiveChild(garage.transform, "VIP_Balcony_Rail", PrimitiveType.Cube, new Vector3(4.95f, 5.25f, 0f), new Vector3(0.10f, 0.85f, 32.4f), mats.barrierPost, false);

            CreatePrimitiveChild(garage.transform, "VIP_Glass_Front", PrimitiveType.Cube, new Vector3(3.35f, 5.95f, 0f), new Vector3(0.16f, 2.35f, 30.2f), mats.glass, false);
            CreatePrimitiveChild(garage.transform, "VIP_Back_Wall", PrimitiveType.Cube, new Vector3(-3.75f, 5.95f, 0f), new Vector3(0.45f, 2.4f, 31.2f), mats.curbWhite, true);
            CreatePrimitiveChild(garage.transform, "VIP_SideWall_L", PrimitiveType.Cube, new Vector3(-0.2f, 5.95f, -15.4f), new Vector3(7.4f, 2.4f, 0.35f), mats.grandstand, true);
            CreatePrimitiveChild(garage.transform, "VIP_SideWall_R", PrimitiveType.Cube, new Vector3(-0.2f, 5.95f,  15.4f), new Vector3(7.4f, 2.4f, 0.35f), mats.grandstand, true);

            // Khung đố thép chia ô kính tầng 2 cho sang trọng
            for (int m = -5; m <= 5; m++)
            {
                CreatePrimitiveChild(garage.transform, $"VIP_Mullion_{m}", PrimitiveType.Cube,
                    new Vector3(3.42f, 5.95f, m * 2.95f), new Vector3(0.22f, 2.42f, 0.16f), mats.barrierPost, false);
            }

            // Mái vòm đua hiện đại có xà gồ chịu lực & viền xanh-trắng
            CreatePrimitiveChild(garage.transform, "VIP_Canopy_Main", PrimitiveType.Cube, new Vector3(1.1f, 7.35f, 0f), new Vector3(10.8f, 0.34f, 34.0f), mats.curbWhite, false, Quaternion.Euler(0f, 0f, -4f));
            CreatePrimitiveChild(garage.transform, "VIP_Canopy_FasciaBlue", PrimitiveType.Cube, new Vector3(6.42f, 6.98f, 0f), new Vector3(0.26f, 0.44f, 34.2f), mats.seatBlue, false);
            for (int r = -3; r <= 3; r++)
            {
                CreatePrimitiveChild(garage.transform, $"Roof_Rib_{r}", PrimitiveType.Cube,
                    new Vector3(1.1f, 7.56f, r * 5.2f), new Vector3(10.6f, 0.18f, 0.24f), mats.barrierPost, false, Quaternion.Euler(0f, 0f, -4f));
            }

            // Tháp điều hành & Trạm Radar trên nóc trung tâm
            CreatePrimitiveChild(garage.transform, "Control_Penthouse", PrimitiveType.Cube, new Vector3(-1.4f, 8.25f, 0f), new Vector3(4.2f, 1.5f, 11.5f), mats.grandstand, true);
            CreatePrimitiveChild(garage.transform, "Control_PenthouseGlass", PrimitiveType.Cube, new Vector3(0.72f, 8.35f, 0f), new Vector3(0.14f, 0.95f, 10.2f), mats.glass, false);
            CreatePrimitiveChild(garage.transform, "Radar_Mast", PrimitiveType.Cylinder, new Vector3(-1.5f, 10.2f, -3.5f), new Vector3(0.14f, 1.3f, 0.14f), mats.barrierPost, false);
            CreatePrimitiveChild(garage.transform, "Radar_Dish", PrimitiveType.Cube, new Vector3(-1.5f, 11.2f, -3.5f), new Vector3(0.25f, 0.55f, 1.6f), mats.curbWhite, false, Quaternion.Euler(0f, 25f, 0f));

            // Bảng hiệu chính APEX PIT GARAGE trên mái
            CreatePrimitiveChild(garage.transform, "Sign_Board", PrimitiveType.Cube, new Vector3(4.8f, 8.15f, 0f), new Vector3(0.32f, 1.25f, 15.5f), mats.carAccent, false);
            CreatePrimitiveChild(garage.transform, "Sign_RedBorder", PrimitiveType.Cube, new Vector3(4.8f, 7.48f, 0f), new Vector3(0.36f, 0.14f, 15.7f), mats.curbRed, false);
            GameObject signTextObj = new GameObject("Garage_Sign_Text");
            signTextObj.transform.SetParent(garage.transform, false);
            signTextObj.transform.localPosition = new Vector3(5.0f, 8.15f, 0f);
            signTextObj.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            var signTmp = signTextObj.AddComponent<TMPro.TextMeshPro>();
            signTmp.text = "APEX PIT GARAGE";
            signTmp.fontSize = 7.6f;
            signTmp.fontStyle = TMPro.FontStyles.Bold;
            signTmp.alignment = TMPro.TextAlignmentOptions.Center;
            signTmp.color = Color.white;

            // Cầu nâng thủy lực ở khoang giữa (Bay 2) + Giá lốp dự phòng 2 đầu nhà xe
            CreatePrimitiveChild(garage.transform, "Hydraulic_Lift_Base", PrimitiveType.Cube, new Vector3(0.2f, 0.12f, 0f), new Vector3(2.4f, 0.12f, 4.4f), mats.curbRed, false);
            CreatePrimitiveChild(garage.transform, "Hydraulic_Lift_PostL", PrimitiveType.Cube, new Vector3(0.2f, 1.5f, -1.55f), new Vector3(0.35f, 2.9f, 0.35f), mats.barrierPost, false);
            CreatePrimitiveChild(garage.transform, "Hydraulic_Lift_PostR", PrimitiveType.Cube, new Vector3(0.2f, 1.5f,  1.55f), new Vector3(0.35f, 2.9f, 0.35f), mats.barrierPost, false);

            for (int end = -1; end <= 1; end += 2)
            {
                for (int t = 0; t < 2; t++)
                {
                    for (int h = 0; h < 3; h++)
                    {
                        CreatePrimitiveChild(garage.transform, $"TireStack_{end}_{t}_{h}", PrimitiveType.Cylinder,
                            new Vector3(2.2f + t * 0.85f, 0.25f + h * 0.34f, end * 15.8f), new Vector3(0.75f, 0.16f, 0.75f), mats.tire, false);
                    }
                }
            }

            // 2 Siêu xe trưng bày hoàn chỉnh trong khoang 1 & 3 (có cánh gió, kính, hốc gió, đèn)
            Color[] bayColors = { new Color(0.10f, 0.42f, 0.95f), new Color(0.92f, 0.12f, 0.14f) };
            for (int i = 0; i < 2; i++)
            {
                float zPos = (i == 0) ? -10.6f : 10.6f;
                GameObject showCar = new GameObject($"Pit_ShowcaseCar_{i + 1}");
                showCar.transform.SetParent(garage.transform, false);
                showCar.transform.localPosition = new Vector3(0.35f, 0.06f, zPos);
                showCar.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                Material m = new Material(mats.carBody);
                m.SetColor("_BaseColor", bayColors[i]);
                m.color = bayColors[i];

                CreatePrimitiveChild(showCar.transform, "Underbody", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(1.90f, 0.08f, 4.30f), mats.carAccent, false);
                CreatePrimitiveChild(showCar.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0.44f, 0f), new Vector3(1.82f, 0.34f, 4.10f), m, false);
                CreatePrimitiveChild(showCar.transform, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.58f, 1.25f), new Vector3(1.52f, 0.14f, 1.35f), m, false, Quaternion.Euler(7f, 0f, 0f));
                CreatePrimitiveChild(showCar.transform, "Cabin", PrimitiveType.Cube, new Vector3(0f, 0.84f, -0.15f), new Vector3(1.36f, 0.38f, 1.75f), mats.glass, false);
                CreatePrimitiveChild(showCar.transform, "RoofCap", PrimitiveType.Cube, new Vector3(0f, 1.04f, -0.20f), new Vector3(1.24f, 0.06f, 1.15f), m, false);
                CreatePrimitiveChild(showCar.transform, "WingPylonL", PrimitiveType.Cube, new Vector3(-0.55f, 0.80f, -1.85f), new Vector3(0.06f, 0.30f, 0.22f), mats.carAccent, false);
                CreatePrimitiveChild(showCar.transform, "WingPylonR", PrimitiveType.Cube, new Vector3( 0.55f, 0.80f, -1.85f), new Vector3(0.06f, 0.30f, 0.22f), mats.carAccent, false);
                CreatePrimitiveChild(showCar.transform, "Wing", PrimitiveType.Cube, new Vector3(0f, 0.96f, -1.88f), new Vector3(1.88f, 0.07f, 0.38f), mats.carAccent, false, Quaternion.Euler(8f, 0f, 0f));
                CreatePrimitiveChild(showCar.transform, "HeadlightBar", PrimitiveType.Cube, new Vector3(0f, 0.46f, 2.06f), new Vector3(1.55f, 0.08f, 0.08f), mats.headlight, false);

                float[] wx = { -0.88f, 0.88f };
                float[] wz = { 1.32f, -1.32f };
                foreach (float xw in wx)
                {
                    foreach (float zw in wz)
                    {
                        CreatePrimitiveChild(showCar.transform, "Wheel", PrimitiveType.Cylinder, new Vector3(xw, 0.34f, zw), new Vector3(0.68f, 0.14f, 0.68f), mats.tire, false, Quaternion.Euler(0f, 0f, 90f));
                        CreatePrimitiveChild(showCar.transform, "Rim", PrimitiveType.Cylinder, new Vector3(xw * 1.01f, 0.34f, zw), new Vector3(0.42f, 0.145f, 0.42f), mats.rim, false, Quaternion.Euler(0f, 0f, 90f));
                    }
                }
            }

            // Lều kỹ thuật VIP màu đỏ bên cạnh
            GameObject pavilion = new GameObject("Trackside_Red_Pavilion");
            pavilion.transform.SetParent(parent, false);
            pavilion.transform.position = startArchSample.center - startArchSample.right * 16.0f + startArchSample.forward * 21.0f;
            pavilion.transform.rotation = Quaternion.LookRotation(startArchSample.forward, Vector3.up);

            CreatePrimitiveChild(pavilion.transform, "Pavilion_Floor", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(5.6f, 0.08f, 6.2f), mats.grandstand, false);
            CreatePrimitiveChild(pavilion.transform, "Pavilion_Roof", PrimitiveType.Cube, new Vector3(0f, 3.1f, 0f), new Vector3(5.4f, 0.24f, 6.0f), mats.curbRed, false);
            CreatePrimitiveChild(pavilion.transform, "Pavilion_Trim", PrimitiveType.Cube, new Vector3(0f, 2.92f, 0f), new Vector3(5.5f, 0.14f, 6.1f), mats.curbWhite, false);
            for (int px = -1; px <= 1; px += 2)
            {
                for (int pz = -1; pz <= 1; pz += 2)
                {
                    CreatePrimitiveChild(pavilion.transform, $"Post_{px}_{pz}", PrimitiveType.Cylinder, new Vector3(px * 2.4f, 1.55f, pz * 2.6f), new Vector3(0.14f, 1.55f, 0.14f), mats.barrierPost, false);
                }
            }

            GameObject footbridge = new GameObject("Wooden_Footbridge");
            footbridge.transform.SetParent(parent, false);
            footbridge.transform.position = new Vector3(65.5f, 0.35f, 13.5f);
            footbridge.transform.rotation = Quaternion.Euler(0f, -25f, 0f);
            CreatePrimitiveChild(footbridge.transform, "Deck", PrimitiveType.Cube, Vector3.zero, new Vector3(2.4f, 0.22f, 6.2f), mats.wood, false);
            for (int side = -1; side <= 1; side += 2)
            {
                CreatePrimitiveChild(footbridge.transform, $"Rail_{side}", PrimitiveType.Cube, new Vector3(side * 1.1f, 0.55f, 0f), new Vector3(0.12f, 0.12f, 6.2f), mats.wood, false);
                for (int p = -1; p <= 1; p++)
                {
                    CreatePrimitiveChild(footbridge.transform, $"Post_{side}_{p}", PrimitiveType.Cube, new Vector3(side * 1.1f, 0.3f, p * 2.5f), new Vector3(0.14f, 0.7f, 0.14f), mats.wood, false);
                }
            }

            GameObject cloudsRoot = new GameObject("LowPoly_Clouds");
            cloudsRoot.transform.SetParent(parent, false);
            Vector3[] cloudPositions =
            {
                new Vector3(-95f, 52f, 130f),
                new Vector3(-130f, 48f, 115f),
                new Vector3(40f, 56f, 145f),
                new Vector3(95f, 54f, 125f),
                new Vector3(130f, 48f, 110f)
            };
            for (int c = 0; c < cloudPositions.Length; c++)
            {
                GameObject cloud = new GameObject($"Cloud_{c + 1}");
                cloud.transform.SetParent(cloudsRoot.transform, false);
                cloud.transform.position = cloudPositions[c];
                float s = (c % 2 == 0) ? 1.0f : 0.65f;
                CreatePrimitiveChild(cloud.transform, "Puff_Main", PrimitiveType.Sphere, Vector3.zero, new Vector3(18f * s, 6f * s, 10f * s), mats.curbWhite, false);
                CreatePrimitiveChild(cloud.transform, "Puff_L", PrimitiveType.Sphere, new Vector3(-7f * s, -0.8f * s, 0f), new Vector3(10f * s, 4.5f * s, 8f * s), mats.curbWhite, false);
                CreatePrimitiveChild(cloud.transform, "Puff_R", PrimitiveType.Sphere, new Vector3(7f * s, -0.8f * s, 0f), new Vector3(11f * s, 4.8f * s, 8f * s), mats.curbWhite, false);
            }
        }

        private static void SetupMinimapCamera()
        {
            GameObject mmObj = new GameObject("Minimap Camera");
            Camera mmCam = mmObj.AddComponent<Camera>();
            mmCam.orthographic = true;
            mmCam.orthographicSize = 105f;
            mmObj.transform.position = new Vector3(0f, 160f, 0f);
            mmObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            RenderTexture rt = new RenderTexture(256, 256, 16);
            rt.name = "MinimapRT_Map1";
            AssetDatabase.CreateAsset(rt, $"{GeneratedAssetsDir}/MinimapRT_Map1.renderTexture");
            mmCam.targetTexture = rt;
        }

        private static WheelCollider CreateWheelCollider(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            WheelCollider wc = go.AddComponent<WheelCollider>();
            wc.mass = 25f;
            wc.radius = 0.36f;
            wc.wheelDampingRate = 0.25f;
            wc.suspensionDistance = 0.22f;

            JointSpring spring = wc.suspensionSpring;
            spring.spring = 35000f;
            spring.damper = 4500f;
            spring.targetPosition = 0.5f;
            wc.suspensionSpring = spring;

            WheelFrictionCurve fwd = wc.forwardFriction;
            fwd.extremumSlip = 0.4f; fwd.extremumValue = 1.25f;
            fwd.asymptoteSlip = 0.8f; fwd.asymptoteValue = 0.85f;
            fwd.stiffness = 1.6f;
            wc.forwardFriction = fwd;

            WheelFrictionCurve side = wc.sidewaysFriction;
            side.extremumSlip = 0.25f; side.extremumValue = 1.35f;
            side.asymptoteSlip = 0.5f; side.asymptoteValue = 0.9f;
            side.stiffness = 1.75f;
            wc.sidewaysFriction = side;

            return wc;
        }

        private static Transform CreateWheelVisual(Transform parent, string name, Material tireMat, Material rimMat)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            CreatePrimitiveChild(pivot.transform, "Tire", PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(0.72f, 0.14f, 0.72f), tireMat, false, Quaternion.Euler(0f, 0f, 90f));
            CreatePrimitiveChild(pivot.transform, "Rim", PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(0.44f, 0.145f, 0.44f), rimMat, false, Quaternion.Euler(0f, 0f, 90f));
            return pivot.transform;
        }

        private static CameraAndVRRig CreateCameraAndVRRig(CarController car)
        {
            GameObject vrOrigin = new GameObject("VR_Origin");
            GameObject camOffset = new GameObject("CameraOffset");
            camOffset.transform.SetParent(vrOrigin.transform, false);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 600f;
            cam.allowHDR = true;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();

            CameraAndVRRig rig = camGo.AddComponent<CameraAndVRRig>();
            rig.carTarget = car.transform;
            rig.carController = car;
            rig.cockpitSeatAnchor = car.transform.Find("CockpitSeatAnchor");
            rig.hoodCameraAnchor = car.transform.Find("HoodCameraAnchor");
            rig.mainCamera = cam;
            rig.vrOrigin = vrOrigin.transform;
            rig.vrCameraOffset = camOffset.transform;

            return rig;
        }

        private static void SetupSkyAndLighting(Material skyboxMat)
        {
            if (skyboxMat != null)
            {
                skyboxMat.SetFloat("_Exposure", 1.35f);
                RenderSettings.skybox = skyboxMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.89f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.90f, 0.88f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.52f, 0.36f);
            RenderSettings.ambientIntensity = 1.35f;

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.98f, 0.92f);
            light.intensity = 2.45f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.90f, 0.98f);
            RenderSettings.fogStartDistance = 170f;
            RenderSettings.fogEndDistance = 420f;

            if (QualitySettings.names.Length > 0)
            {
                QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
            }
            UniversalRenderPipelineAsset qualityUrp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                "Assets/Settings/Project Configuration/Quality URP Config.asset");
            if (qualityUrp != null)
            {
                GraphicsSettings.defaultRenderPipeline = qualityUrp;
                QualitySettings.renderPipeline = qualityUrp;
            }

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urpAsset)
            {
                urpAsset.supportsCameraDepthTexture = true;
                urpAsset.supportsHDR = true;
                urpAsset.msaaSampleCount = 4;
                urpAsset.renderScale = 1.0f;
                urpAsset.shadowDistance = 200f;
                urpAsset.shadowCascadeCount = 4;
                urpAsset.mainLightShadowmapResolution = 2048;
                EditorUtility.SetDirty(urpAsset);
            }

            CreateGlobalPostProcessingVolume();
            DynamicGI.UpdateEnvironment();
        }

        private static void CreateGlobalPostProcessingVolume()
        {
            string profilePath = $"{GeneratedAssetsDir}/VolumeProfile_ApexCircuit.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            else
            {
                profile.components.Clear();
            }

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.42f);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(10f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.14f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
        }

        private static void FrameSceneViewCamera()
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                view.LookAt(new Vector3(0f, 4f, 0f), Quaternion.Euler(28f, 15f, 0f), 135f);
                view.Repaint();
            }
        }

        private static GameObject CreatePrimitiveChild(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;

            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            if (mat != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return go;
        }

        private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
        {
            int idx = verts.Count;
            verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
            uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
        }

        private static Mesh SaveMeshAsset(string name, Vector3[] verts, Vector2[] uvs, int[] tris)
        {
            Mesh mesh = new Mesh
            {
                name = name,
                vertices = verts,
                uv = uvs,
                triangles = tris
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return PersistMesh(mesh);
        }

        private static Mesh PersistMesh(Mesh mesh)
        {
            string path = $"{GeneratedAssetsDir}/{mesh.name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                AssetDatabase.DeleteAsset(path);

            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }
    }
}
#endif