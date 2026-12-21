using System.IO;
using AimLock.Bots;
using AimLock.Input;
using AimLock.Player;
using AimLock.Scenarios;
using AimLock.UI;
using AimLock.Weapons;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AimLock.Tools
{
    /// <summary>
    /// Builds the complete, ready-to-play Range scene (M1 + M2):
    /// - Aim Lab-inspired matte greybox arena + Calibration360 laser line
    /// - PlayerRig with RawMouseInput, LookController, 128Hz MovementController, FP/TP CameraRig
    /// - Stylized FP Vandal (Valorant), FP AK-47 (CS2), and TP Carbine (Deadlock) viewmodels + BulletTracerPool
    /// - Pooled RangeDrillManager + UI Toolkit HUD with Crosshairs, Movement Strip, and Shooting Error Graph
    /// </summary>
    public static class RangeSceneBuilder
    {
        private const string RangeScenePath = "Assets/_Project/Scenes/Range.unity";
        private const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string UiDir = "Assets/_Project/UI";
        private const int TargetLayerIndex = 6;
        private const string TargetLayerName = "Target";

        [MenuItem("AimLock/Setup/Build M2 Range Scene")]
        public static void BuildRangeScene()
        {
            EnsureFolder("Assets/_Project/Scenes");
            EnsureFolder(MaterialsDir);
            EnsureFolder(UiDir);

            EnsureTargetLayer();

            // Arena & target materials
            Texture2D gridTex = CreateOrLoadGridTexture(MaterialsDir + "/GreyboxGrid.png");
            Material floorMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_ArenaFloor.mat", new Color(0.14f, 0.16f, 0.20f), gridTex, new Vector2(15f, 15f), 0.12f);
            Material wallMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_ArenaWall.mat", new Color(0.19f, 0.22f, 0.27f), gridTex, new Vector2(12f, 4f), 0.08f);
            Material accentTrimMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_ArenaTrim.mat", new Color(0.09f, 0.11f, 0.14f), null, Vector2.one, 0.2f);
            Material ballMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_TargetBall.mat", new Color(0.02f, 0.85f, 0.98f), null, Vector2.one, 0.25f, emissive: new Color(0.0f, 0.35f, 0.45f));
            Material trackMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_TargetTracking.mat", new Color(1.0f, 0.52f, 0.08f), null, Vector2.one, 0.25f, emissive: new Color(0.4f, 0.18f, 0.02f));
            Material highlightMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_TargetHighlight.mat", new Color(0.95f, 1.0f, 0.55f), null, Vector2.one, 0.15f, emissive: new Color(0.55f, 0.6f, 0.2f));
            Material calLineMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_CalibrationLine.mat", new Color(0.05f, 1.0f, 0.42f), null, Vector2.one, 0.1f, emissive: new Color(0.05f, 0.85f, 0.35f));

            // Player & detailed weapon materials
            Material playerBodyMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_DeadlockProxyBody.mat", new Color(0.22f, 0.26f, 0.32f), null, Vector2.one, 0.2f);
            Material playerHeadMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_DeadlockProxyHead.mat", new Color(0.10f, 0.72f, 0.86f), null, Vector2.one, 0.3f);
            Material gunDarkMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_GunDarkMetal.mat", new Color(0.11f, 0.12f, 0.15f), null, Vector2.one, 0.55f);
            Material gunSteelMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_GunSteel.mat", new Color(0.38f, 0.41f, 0.46f), null, Vector2.one, 0.72f);
            Material vandalCrimsonMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_VandalCrimson.mat", new Color(0.48f, 0.08f, 0.11f), null, Vector2.one, 0.62f);
            Material vandalGlowMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_VandalAccentGlow.mat", new Color(0.85f, 0.18f, 0.16f), null, Vector2.one, 0.3f, emissive: new Color(0.55f, 0.08f, 0.06f));
            Material skinToneMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_AgentHand.mat", new Color(0.76f, 0.59f, 0.47f), null, Vector2.one, 0.18f);
            Material gloveDarkMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_TacticalGlove.mat", new Color(0.16f, 0.17f, 0.20f), null, Vector2.one, 0.22f);
            Material buddyBlueMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_GunBuddyAccent.mat", new Color(0.15f, 0.75f, 0.95f), null, Vector2.one, 0.65f, emissive: new Color(0.05f, 0.28f, 0.38f));
            Material akWoodMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_AkWood.mat", new Color(0.46f, 0.24f, 0.11f), null, Vector2.one, 0.32f);
            Material dlBrassMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_DeadlockBrass.mat", new Color(0.74f, 0.57f, 0.25f), null, Vector2.one, 0.68f);
            Material flashOrangeMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_MuzzleFlashOrange.mat", new Color(1f, 0.62f, 0.22f), null, Vector2.one, 0.1f, emissive: new Color(1.4f, 0.55f, 0.14f));
            Material flashCyanMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_MuzzleFlashCyan.mat", new Color(0.25f, 0.92f, 1f), null, Vector2.one, 0.1f, emissive: new Color(0.25f, 1.1f, 1.4f));

            PanelSettings panelSettings = CreateOrLoadPanelSettings();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Crisp, shadow-free readability
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.47f, 0.54f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.31f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.18f, 0.22f);

            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.96f, 0.98f, 1.0f);
            dirLight.intensity = 1.2f;
            dirLight.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(48f, -25f, 0f);

            // --- ARENA GEOMETRY ---
            var arenaRoot = new GameObject("Arena_Range");
            CreateBox("Floor", arenaRoot.transform, new Vector3(0f, -0.25f, 4f), new Vector3(28f, 0.5f, 28f), floorMat);
            CreateBox("FrontWall", arenaRoot.transform, new Vector3(0f, 4.5f, 14.5f), new Vector3(28f, 9f, 0.5f), wallMat);
            CreateBox("BackWall", arenaRoot.transform, new Vector3(0f, 4.5f, -9.5f), new Vector3(28f, 9f, 0.5f), wallMat);
            CreateBox("LeftWall", arenaRoot.transform, new Vector3(-13.5f, 4.5f, 2.5f), new Vector3(0.5f, 9f, 24.5f), wallMat);
            CreateBox("RightWall", arenaRoot.transform, new Vector3(13.5f, 4.5f, 2.5f), new Vector3(0.5f, 9f, 24.5f), wallMat);
            CreateBox("Ceiling", arenaRoot.transform, new Vector3(0f, 9.25f, 2.5f), new Vector3(28f, 0.5f, 24.5f), accentTrimMat);

            // Shooting lane frame on front wall
            CreateBox("LaneFrame_Top", arenaRoot.transform, new Vector3(0f, 4.8f, 14.15f), new Vector3(9.6f, 0.18f, 0.2f), accentTrimMat);
            CreateBox("LaneFrame_Bottom", arenaRoot.transform, new Vector3(0f, 0.35f, 14.15f), new Vector3(9.6f, 0.18f, 0.2f), accentTrimMat);
            CreateBox("LaneFrame_Left", arenaRoot.transform, new Vector3(-4.75f, 2.58f, 14.15f), new Vector3(0.18f, 4.6f, 0.2f), accentTrimMat);
            CreateBox("LaneFrame_Right", arenaRoot.transform, new Vector3(4.75f, 2.58f, 14.15f), new Vector3(0.18f, 4.6f, 0.2f), accentTrimMat);

            // Center vertical laser landmark for Calibration360
            GameObject calLine = CreateBox("Calibration_CenterLine", arenaRoot.transform, new Vector3(0f, 2.4f, 14.12f), new Vector3(0.035f, 4.6f, 0.06f), calLineMat);
            Object.DestroyImmediate(calLine.GetComponent<Collider>());
            calLine.SetActive(false);

            // --- PLAYER RIG ---
            var playerRoot = new GameObject("PlayerRig");
            playerRoot.transform.position = Vector3.zero;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.10f, 0.13f);
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 250f;
            cam.fieldOfView = 70.5328f;
            camGo.AddComponent<AudioListener>();

            // --- FIRST-PERSON VIEWMODEL SOCKET (Valorant Vandal + CS2 AK-47) ---
            var fpSocket = new GameObject("FP_WeaponSocket");
            fpSocket.transform.SetParent(camGo.transform, false);
            fpSocket.transform.localPosition = new Vector3(0.245f, -0.225f, 0.42f);
            fpSocket.transform.localRotation = Quaternion.Euler(1.2f, -4.5f, 1.2f);

            var (vandalRoot, valMuzzle, valFlash) = BuildVandalViewmodel(
                fpSocket.transform, gunDarkMat, gunSteelMat, vandalCrimsonMat, vandalGlowMat, skinToneMat, gloveDarkMat, buddyBlueMat, flashOrangeMat);
            var (akRoot, akMuzzle, akFlash) = BuildAk47Viewmodel(
                fpSocket.transform, gunDarkMat, gunSteelMat, akWoodMat, gloveDarkMat, flashOrangeMat);
            akRoot.SetActive(false);

            // --- THIRD-PERSON BODY + DEADLOCK CARBINE ---
            var tpVisual = new GameObject("ThirdPersonBody_Deadlock");
            tpVisual.transform.SetParent(playerRoot.transform, false);
            CreatePrimitiveNoCollider("Torso", PrimitiveType.Capsule, tpVisual.transform, new Vector3(0f, 0.92f, 0f), new Vector3(0.46f, 0.62f, 0.34f), playerBodyMat);
            CreatePrimitiveNoCollider("Shoulders", PrimitiveType.Cube, tpVisual.transform, new Vector3(0f, 1.32f, 0f), new Vector3(0.62f, 0.18f, 0.28f), playerBodyMat);
            CreatePrimitiveNoCollider("Head", PrimitiveType.Sphere, tpVisual.transform, new Vector3(0f, 1.66f, 0f), new Vector3(0.24f, 0.26f, 0.24f), playerHeadMat);
            CreatePrimitiveNoCollider("CoatTail", PrimitiveType.Cube, tpVisual.transform, new Vector3(0f, 0.58f, -0.05f), new Vector3(0.42f, 0.44f, 0.22f), accentTrimMat);

            var tpWeaponRoot = new GameObject("TP_DeadlockWeaponRoot");
            tpWeaponRoot.transform.SetParent(tpVisual.transform, false);
            tpWeaponRoot.transform.localPosition = new Vector3(0.32f, 1.24f, 0.24f);
            var (dlGunRoot, dlMuzzle, dlFlash) = BuildDeadlockCarbine(tpWeaponRoot.transform, gunDarkMat, dlBrassMat, flashCyanMat);
            tpVisual.SetActive(false);

            // Core player components
            var rawInput = playerRoot.AddComponent<RawMouseInput>();
            var lookController = playerRoot.AddComponent<LookController>();
            lookController.SetRawInput(rawInput);

            var movementController = playerRoot.AddComponent<MovementController>();
            movementController.WireReferences(rawInput, lookController);

            var cameraRig = playerRoot.AddComponent<CameraRig>();
            LayerMask worldMask = 1 << 0;
            LayerMask targetMask = 1 << TargetLayerIndex;
            cameraRig.WireReferences(lookController, movementController, cam, tpVisual.transform, worldMask);

            var weaponRig = playerRoot.AddComponent<WeaponViewmodelRig>();
            weaponRig.WireReferences(
                cameraRig, movementController,
                fpSocket.transform, tpWeaponRoot.transform,
                vandalRoot, valMuzzle, valFlash,
                akRoot, akMuzzle, akFlash,
                dlGunRoot, dlMuzzle, dlFlash);

            var tracerPoolGo = new GameObject("BulletTracerPool");
            var tracerPool = tracerPoolGo.AddComponent<BulletTracerPool>();

            var hitAudio = playerRoot.AddComponent<ProceduralHitAudio>();
            var shooter = playerRoot.AddComponent<HitscanShooter>();
            shooter.WireReferences(rawInput, cameraRig, movementController, weaponRig, tracerPool, hitAudio, targetMask, worldMask);

            var calController = playerRoot.AddComponent<Calibration360Controller>();
            calController.SetLookController(lookController);

            // --- M3 TACTICAL PEEK ARENA (offset at X = 60 for 0ms drill switching!) ---
            Vector3 peekOrigin = new Vector3(60f, 0f, 0f);
            Material headTrimMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_HeadLevelTrim.mat", new Color(0.88f, 0.56f, 0.16f), null, Vector2.one, 0.15f);
            Material cornerEdgeMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_CornerEdge.mat", new Color(0.32f, 0.36f, 0.42f), gridTex, new Vector2(2f, 4f), 0.12f);
            BuildPeekArenaGeometry(peekOrigin, floorMat, wallMat, accentTrimMat, cornerEdgeMat, headTrimMat);

            var botProfile = TargetProfile.LoadStandard();
            BotController peekBotA = CreatePeekBotInstance("PeekBot_A", botProfile, worldMask, TargetLayerIndex);
            BotController peekBotB = CreatePeekBotInstance("PeekBot_B", botProfile, worldMask, TargetLayerIndex);

            // --- DRILL MANAGER ---
            var managerGo = new GameObject("RangeDrillManager");
            var drillManager = managerGo.AddComponent<RangeDrillManager>();
            drillManager.WireReferences(
                rawInput,
                lookController,
                movementController,
                cameraRig,
                shooter,
                calController,
                calLine,
                ballMat,
                trackMat,
                highlightMat,
                TargetLayerIndex,
                peekBotA,
                peekBotB,
                peekOrigin);

            // --- UI TOOLKIT HUD ---
            var uiGo = new GameObject("RangeHUD");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var uiDocSo = new SerializedObject(uiDoc);
            uiDocSo.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            uiDocSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(uiDoc);

            uiGo.AddComponent<PanelInputConfiguration>();

            var hudController = uiGo.AddComponent<RangeHudController>();
            hudController.WireReferences(
                uiDoc,
                panelSettings,
                rawInput,
                lookController,
                movementController,
                cameraRig,
                weaponRig,
                shooter,
                calController,
                drillManager);
            EditorUtility.SetDirty(hudController);

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, RangeScenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(RangeScenePath, true),
                new EditorBuildSettingsScene(BootScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RangeSceneBuilder] Built M3 Range + Tactical Peek Arena cleanly at " + RangeScenePath);
        }

        private static void BuildPeekArenaGeometry(
            Vector3 origin,
            Material floorMat,
            Material wallMat,
            Material trimMat,
            Material cornerMat,
            Material headTrimMat)
        {
            var root = new GameObject("Arena_TacticalPeeks");
            root.transform.position = origin;

            // Floor & enclosing walls (24m x 28m, clean matte readability)
            CreateBox("PeekFloor",     root.transform, new Vector3(0f, -0.25f, -6.5f), new Vector3(24f, 0.5f, 28f), floorMat);
            CreateBox("PeekBackWall",  root.transform, new Vector3(0f, 3.0f, 6.5f),    new Vector3(24f, 6f, 0.5f), wallMat);
            CreateBox("PeekRearWall",  root.transform, new Vector3(0f, 3.0f, -20.5f),  new Vector3(24f, 6f, 0.5f), wallMat);
            CreateBox("PeekLeftWall",  root.transform, new Vector3(-11.8f, 3.0f, -7f), new Vector3(0.5f, 6f, 28f), wallMat);
            CreateBox("PeekRightWall", root.transform, new Vector3(11.8f, 3.0f, -7f),  new Vector3(0.5f, 6f, 28f), wallMat);
            CreateBox("PeekCeiling",   root.transform, new Vector3(0f, 6.25f, -7f),    new Vector3(24f, 0.5f, 28f), trimMat);

            // Station A: Left Corner Wall (sharp corner edge at local X = -5.0, Z = 1.0)
            CreateBox("StationA_CornerWall", root.transform, new Vector3(-8.4f, 2.1f, 1.0f), new Vector3(6.8f, 4.2f, 0.65f), cornerMat);
            // Head-level pre-aim reference stripe at Y = 1.675m (matches 1.80m bot head center!)
            GameObject stripeA = CreateBox("StationA_HeadStripe", root.transform, new Vector3(-8.4f, 1.675f, 0.66f), new Vector3(6.8f, 0.06f, 0.04f), headTrimMat);
            Object.DestroyImmediate(stripeA.GetComponent<Collider>());

            // Station B: Center Pillar (X in [-1.15, +1.15], Z in [1.0, 2.4]) for Left/Right/Double Peek
            CreateBox("StationB_CenterPillar", root.transform, new Vector3(0f, 2.1f, 1.7f), new Vector3(2.3f, 4.2f, 1.4f), cornerMat);
            GameObject stripeB = CreateBox("StationB_HeadStripe", root.transform, new Vector3(0f, 1.675f, 0.99f), new Vector3(2.3f, 0.06f, 0.04f), headTrimMat);
            Object.DestroyImmediate(stripeB.GetComponent<Collider>());

            // Station C: Mid Door Gap (gap X in [4.9, 6.7], Z = 1.0) for Jump Spot & tight jiggles
            CreateBox("StationC_DoorWallL", root.transform, new Vector3(3.6f, 2.1f, 1.0f), new Vector3(2.6f, 4.2f, 0.55f), cornerMat);
            CreateBox("StationC_DoorWallR", root.transform, new Vector3(9.2f, 2.1f, 1.0f), new Vector3(5.0f, 4.2f, 0.55f), cornerMat);
            GameObject stripeCL = CreateBox("StationC_HeadStripeL", root.transform, new Vector3(3.6f, 1.675f, 0.71f), new Vector3(2.6f, 0.06f, 0.04f), headTrimMat);
            GameObject stripeCR = CreateBox("StationC_HeadStripeR", root.transform, new Vector3(9.2f, 1.675f, 0.71f), new Vector3(5.0f, 0.06f, 0.04f), headTrimMat);
            Object.DestroyImmediate(stripeCL.GetComponent<Collider>());
            Object.DestroyImmediate(stripeCR.GetComponent<Collider>());

            // Head-level wall marker along far back wall too
            GameObject stripeBack = CreateBox("BackWall_HeadStripe", root.transform, new Vector3(0f, 1.675f, 6.23f), new Vector3(23.2f, 0.05f, 0.04f), headTrimMat);
            Object.DestroyImmediate(stripeBack.GetComponent<Collider>());

            // Painted floor distance reference markers (6m Close, 11m Mid, 18m Long)
            foreach (float z in new[] { -5.0f, -10.0f, -17.0f })
            {
                GameObject marker = CreateBox($"LaneLine_{Mathf.Abs((int)z)}m", root.transform, new Vector3(0f, 0.005f, z), new Vector3(22f, 0.01f, 0.07f), headTrimMat);
                Object.DestroyImmediate(marker.GetComponent<Collider>());
            }
        }

        private static BotController CreatePeekBotInstance(string objName, TargetProfile profile, LayerMask worldMask, int targetLayer)
        {
            var botGo = new GameObject(objName);
            var rig = botGo.AddComponent<BotVisualRig>();

            const string glbPath = "Assets/_Project/Models/Bots/AimLock_TrainingBot.glb";
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (botPrefab != null)
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab, botGo.transform);
                if (visual == null) visual = Object.Instantiate(botPrefab, botGo.transform);
                visual.name = "Model_AimLockBot";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                // Keep visual meshes off Target hit layer so shots hit ONLY our standardized precision hitboxes
                SetLayerRecursive(visual.transform, 2); // Ignore Raycast
                rig.BindHierarchy(visual.transform);
            }
            else
            {
                Debug.LogWarning($"[RangeSceneBuilder] Blender GLB not found at {glbPath}; using capsule fallback.");
                var fb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fb.transform.SetParent(botGo.transform, false);
                fb.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                fb.transform.localScale = new Vector3(0.55f, 0.90f, 0.35f);
                Object.DestroyImmediate(fb.GetComponent<Collider>());
                rig.BindHierarchy(fb.transform);
            }

            var controller = botGo.AddComponent<BotController>();
            controller.Initialize(rig, profile, worldMask, targetLayer);
            botGo.SetActive(false);
            return controller;
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        /// <summary>
        /// Detailed Valorant Vandal silhouette inspired by the reference screenshot:
        /// dark obsidian receiver, metallic crimson upper shroud, silver-titanium edge bevels & vents,
        /// ribbed top rail, iron sights, support hand + forearm, side gun-buddy charm, and compact flash.
        /// </summary>
        private static (GameObject root, Transform muzzle, GameObject flash) BuildVandalViewmodel(
            Transform parent,
            Material darkMat,
            Material steelMat,
            Material crimsonMat,
            Material glowMat,
            Material skinMat,
            Material gloveMat,
            Material buddyMat,
            Material flashMat)
        {
            var root = new GameObject("VM_Valorant_Vandal");
            root.transform.SetParent(parent, false);

            // Core lower receiver & rear stock housing
            CreatePrimitiveNoCollider("LowerReceiver", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.012f, -0.03f), new Vector3(0.056f, 0.068f, 0.34f), darkMat);
            CreatePrimitiveNoCollider("RearStockBody", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.016f, -0.27f), new Vector3(0.050f, 0.074f, 0.18f), crimsonMat);
            CreatePrimitiveNoCollider("StockCheekTrim", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.024f, -0.25f), new Vector3(0.044f, 0.016f, 0.16f), steelMat);

            // Sculpted metallic crimson upper shroud (tapered multi-section)
            CreatePrimitiveNoCollider("UpperShroudMain", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.022f, 0.02f), new Vector3(0.066f, 0.050f, 0.30f), crimsonMat);
            var bevelLeft = CreatePrimitiveNoCollider("BevelEdge_L", PrimitiveType.Cube, root.transform, new Vector3(-0.033f, 0.042f, 0.04f), new Vector3(0.014f, 0.016f, 0.34f), steelMat);
            bevelLeft.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            var bevelRight = CreatePrimitiveNoCollider("BevelEdge_R", PrimitiveType.Cube, root.transform, new Vector3(0.033f, 0.042f, 0.04f), new Vector3(0.014f, 0.016f, 0.34f), steelMat);
            bevelRight.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);

            // Subtle glowing crimson core vein on left side (visible from FP angle like reference skin)
            CreatePrimitiveNoCollider("SideGlowVein", PrimitiveType.Cube, root.transform, new Vector3(-0.034f, 0.012f, -0.02f), new Vector3(0.005f, 0.014f, 0.19f), glowMat);

            // Ventilated tactical handguard with cooling ribs
            CreatePrimitiveNoCollider("HandguardCore", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.012f, 0.24f), new Vector3(0.054f, 0.054f, 0.22f), darkMat);
            for (int i = 0; i < 5; i++)
            {
                float z = 0.15f + i * 0.042f;
                CreatePrimitiveNoCollider($"VentRib_{i}", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.018f, z), new Vector3(0.064f, 0.036f, 0.016f), steelMat);
            }

            // Picatinny top rail + notches + rear & front iron sights
            CreatePrimitiveNoCollider("TopRailBase", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.052f, 0.05f), new Vector3(0.028f, 0.012f, 0.36f), darkMat);
            for (int i = 0; i < 6; i++)
            {
                float z = -0.09f + i * 0.048f;
                CreatePrimitiveNoCollider($"RailNotch_{i}", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.060f, z), new Vector3(0.030f, 0.006f, 0.018f), steelMat);
            }
            CreatePrimitiveNoCollider("RearSight_L", PrimitiveType.Cube, root.transform, new Vector3(-0.014f, 0.068f, -0.10f), new Vector3(0.007f, 0.024f, 0.024f), steelMat);
            CreatePrimitiveNoCollider("RearSight_R", PrimitiveType.Cube, root.transform, new Vector3(0.014f, 0.068f, -0.10f), new Vector3(0.007f, 0.024f, 0.024f), steelMat);
            CreatePrimitiveNoCollider("FrontSightHood", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.064f, 0.34f), new Vector3(0.018f, 0.028f, 0.022f), steelMat);
            CreatePrimitiveNoCollider("FrontSightTip", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.072f, 0.34f), new Vector3(0.005f, 0.014f, 0.008f), glowMat);

            // Charging handle on left side
            CreatePrimitiveNoCollider("ChargingHandle", PrimitiveType.Cube, root.transform, new Vector3(-0.044f, 0.028f, 0.09f), new Vector3(0.026f, 0.010f, 0.018f), steelMat);

            // Tapered barrel + slotted muzzle compensator
            var barrel = CreatePrimitiveNoCollider("Barrel", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.016f, 0.42f), new Vector3(0.024f, 0.14f, 0.024f), steelMat);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitiveNoCollider("Compensator", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.016f, 0.56f), new Vector3(0.032f, 0.036f, 0.072f), darkMat);
            CreatePrimitiveNoCollider("CompTipRing", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.016f, 0.595f), new Vector3(0.036f, 0.040f, 0.012f), steelMat);

            // Angled magazine with steel baseplate + pistol grip + trigger guard
            var mag = CreatePrimitiveNoCollider("Magazine", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.11f, 0.055f), new Vector3(0.034f, 0.16f, 0.062f), darkMat);
            mag.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            var magTrim = CreatePrimitiveNoCollider("MagazineSpine", PrimitiveType.Cube, root.transform, new Vector3(-0.018f, -0.105f, 0.055f), new Vector3(0.006f, 0.13f, 0.026f), crimsonMat);
            magTrim.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            var magBase = CreatePrimitiveNoCollider("MagBaseplate", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.188f, 0.074f), new Vector3(0.040f, 0.018f, 0.072f), steelMat);
            magBase.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            var grip = CreatePrimitiveNoCollider("PistolGrip", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.088f, -0.125f), new Vector3(0.038f, 0.115f, 0.048f), darkMat);
            grip.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            CreatePrimitiveNoCollider("TriggerGuard", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.054f, -0.045f), new Vector3(0.016f, 0.008f, 0.075f), steelMat);

            // Side Gun Buddy Charm (hanging cleanly on left receiver rail, like reference screenshot!)
            CreatePrimitiveNoCollider("BuddyMount", PrimitiveType.Cube, root.transform, new Vector3(-0.036f, -0.014f, 0.11f), new Vector3(0.012f, 0.012f, 0.014f), steelMat);
            var buddyDrop = CreatePrimitiveNoCollider("BuddyCharm", PrimitiveType.Capsule, root.transform, new Vector3(-0.044f, -0.046f, 0.11f), new Vector3(0.018f, 0.026f, 0.018f), buddyMat);
            buddyDrop.transform.localRotation = Quaternion.Euler(0f, 0f, -8f);

            // Stylized left support hand & forearm cradling the handguard (matches Valorant framing)
            var supportForearm = CreatePrimitiveNoCollider("SupportForearm", PrimitiveType.Capsule, root.transform, new Vector3(-0.075f, -0.105f, 0.08f), new Vector3(0.056f, 0.14f, 0.056f), skinMat);
            supportForearm.transform.localRotation = Quaternion.Euler(64f, 28f, -15f);
            var supportWrist = CreatePrimitiveNoCollider("SupportCuff", PrimitiveType.Cylinder, root.transform, new Vector3(-0.045f, -0.052f, 0.17f), new Vector3(0.058f, 0.026f, 0.058f), gloveMat);
            supportWrist.transform.localRotation = Quaternion.Euler(70f, 25f, 0f);
            var supportPalm = CreatePrimitiveNoCollider("SupportHand", PrimitiveType.Cube, root.transform, new Vector3(-0.018f, -0.028f, 0.22f), new Vector3(0.052f, 0.046f, 0.068f), skinMat);
            supportPalm.transform.localRotation = Quaternion.Euler(8f, 12f, -10f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.016f, 0.61f);

            // Compact, crisp tactical flash
            var flash = CreatePrimitiveNoCollider("MuzzleFlash", PrimitiveType.Sphere, muzzleGo.transform, Vector3.zero, new Vector3(0.048f, 0.048f, 0.085f), flashMat);
            flash.SetActive(false);

            return (root, muzzleGo.transform, flash);
        }

        /// <summary>
        /// Detailed CS2 AK-47 silhouette: stamped steel receiver, ribbed dust cover, warm walnut wood handguards,
        /// gas block + under-barrel cleaning rod, slant brake, 3-segment banana mag, and gloved support hand.
        /// </summary>
        private static (GameObject root, Transform muzzle, GameObject flash) BuildAk47Viewmodel(
            Transform parent, Material darkMat, Material steelMat, Material woodMat, Material gloveMat, Material flashMat)
        {
            var root = new GameObject("VM_CS2_AK47");
            root.transform.SetParent(parent, false);

            // Stamped steel receiver + ribbed top dust cover + fire selector
            CreatePrimitiveNoCollider("Receiver", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.005f, -0.04f), new Vector3(0.054f, 0.072f, 0.30f), darkMat);
            CreatePrimitiveNoCollider("DustCover", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.036f, -0.055f), new Vector3(0.046f, 0.024f, 0.24f), steelMat);
            for (int i = 0; i < 3; i++)
            {
                CreatePrimitiveNoCollider($"DustRib_{i}", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.049f, -0.11f + i * 0.05f), new Vector3(0.048f, 0.005f, 0.010f), darkMat);
            }
            CreatePrimitiveNoCollider("RearSightBlock", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.044f, 0.095f), new Vector3(0.036f, 0.026f, 0.055f), darkMat);

            // Warm walnut wood stock, grip, and dual upper/lower handguards
            CreatePrimitiveNoCollider("WoodStock", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.022f, -0.27f), new Vector3(0.048f, 0.078f, 0.19f), woodMat);
            var woodGrip = CreatePrimitiveNoCollider("WoodGrip", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.085f, -0.135f), new Vector3(0.036f, 0.105f, 0.046f), woodMat);
            woodGrip.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            CreatePrimitiveNoCollider("WoodHandguardLower", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.004f, 0.21f), new Vector3(0.054f, 0.040f, 0.20f), woodMat);
            CreatePrimitiveNoCollider("WoodHandguardUpper", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.026f, 0.205f), new Vector3(0.046f, 0.030f, 0.17f), woodMat);
            CreatePrimitiveNoCollider("HandguardBand", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.008f, 0.305f), new Vector3(0.056f, 0.046f, 0.018f), steelMat);

            // Gas tube, gas block, barrel, under-barrel cleaning rod, slant brake, and front sight post
            var gasTube = CreatePrimitiveNoCollider("GasTube", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.034f, 0.27f), new Vector3(0.020f, 0.11f, 0.020f), steelMat);
            gasTube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitiveNoCollider("GasBlock", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.022f, 0.375f), new Vector3(0.026f, 0.044f, 0.032f), darkMat);
            var barrel = CreatePrimitiveNoCollider("Barrel", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.006f, 0.43f), new Vector3(0.020f, 0.15f, 0.020f), darkMat);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var cleanRod = CreatePrimitiveNoCollider("CleaningRod", PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.012f, 0.42f), new Vector3(0.007f, 0.12f, 0.007f), steelMat);
            cleanRod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitiveNoCollider("FrontSightBase", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.036f, 0.525f), new Vector3(0.018f, 0.054f, 0.024f), darkMat);
            CreatePrimitiveNoCollider("SlantBrake", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.006f, 0.585f), new Vector3(0.024f, 0.024f, 0.038f), steelMat);

            // 3-segment iconic curved banana magazine
            var mag1 = CreatePrimitiveNoCollider("MagSeg1", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.075f, 0.05f), new Vector3(0.032f, 0.085f, 0.058f), darkMat);
            mag1.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            var mag2 = CreatePrimitiveNoCollider("MagSeg2", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.145f, 0.075f), new Vector3(0.031f, 0.082f, 0.055f), steelMat);
            mag2.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
            var mag3 = CreatePrimitiveNoCollider("MagSeg3", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.205f, 0.115f), new Vector3(0.030f, 0.075f, 0.052f), darkMat);
            mag3.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);

            // Gloved support hand
            var gloveArm = CreatePrimitiveNoCollider("SupportArm", PrimitiveType.Capsule, root.transform, new Vector3(-0.072f, -0.10f, 0.08f), new Vector3(0.055f, 0.14f, 0.055f), gloveMat);
            gloveArm.transform.localRotation = Quaternion.Euler(65f, 26f, -12f);
            var gloveHand = CreatePrimitiveNoCollider("SupportHand", PrimitiveType.Cube, root.transform, new Vector3(-0.016f, -0.032f, 0.21f), new Vector3(0.052f, 0.044f, 0.068f), gloveMat);
            gloveHand.transform.localRotation = Quaternion.Euler(6f, 10f, -8f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.006f, 0.61f);

            var flash = CreatePrimitiveNoCollider("MuzzleFlash", PrimitiveType.Sphere, muzzleGo.transform, Vector3.zero, new Vector3(0.052f, 0.052f, 0.09f), flashMat);
            flash.SetActive(false);

            return (root, muzzleGo.transform, flash);
        }

        /// <summary>
        /// Detailed Deadlock third-person brass & gunmetal steampunk carbine mounted on the character's right arm.
        /// </summary>
        private static (GameObject root, Transform muzzle, GameObject flash) BuildDeadlockCarbine(
            Transform parent, Material darkMat, Material brassMat, Material flashMat)
        {
            var root = new GameObject("TP_Deadlock_Carbine");
            root.transform.SetParent(parent, false);

            CreatePrimitiveNoCollider("Receiver", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.06f), new Vector3(0.085f, 0.095f, 0.42f), darkMat);
            CreatePrimitiveNoCollider("BrassTopShroud", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.035f, 0.18f), new Vector3(0.092f, 0.042f, 0.28f), brassMat);
            CreatePrimitiveNoCollider("SightRing", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.075f, 0.06f), new Vector3(0.045f, 0.018f, 0.045f), brassMat);
            var barrel = CreatePrimitiveNoCollider("Barrel", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.01f, 0.44f), new Vector3(0.038f, 0.19f, 0.038f), darkMat);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                var ring = CreatePrimitiveNoCollider($"BrassRing_{i}", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.01f, 0.34f + i * 0.085f), new Vector3(0.056f, 0.012f, 0.056f), brassMat);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var drum = CreatePrimitiveNoCollider("SideDrumMag", PrimitiveType.Cylinder, root.transform, new Vector3(0.06f, -0.02f, 0.14f), new Vector3(0.09f, 0.04f, 0.09f), brassMat);
            drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.01f, 0.64f);

            var flash = CreatePrimitiveNoCollider("MuzzleFlash", PrimitiveType.Sphere, muzzleGo.transform, Vector3.zero, new Vector3(0.08f, 0.08f, 0.12f), flashMat);
            flash.SetActive(false);

            return (root, muzzleGo.transform, flash);
        }

        private static void EnsureTargetLayer()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp != null && layersProp.arraySize > TargetLayerIndex)
            {
                SerializedProperty sp = layersProp.GetArrayElementAtIndex(TargetLayerIndex);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = TargetLayerName;
                    tagManager.ApplyModifiedProperties();
                }
            }
        }

        private static PanelSettings CreateOrLoadPanelSettings()
        {
            string path = UiDir + "/AimLockPanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                ps.sortingOrder = 10;

                string[] themeGuids = AssetDatabase.FindAssets("UnityDefaultRuntimeTheme t:ThemeStyleSheet");
                if (themeGuids.Length > 0)
                {
                    ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(themeGuids[0]));
                }

                AssetDatabase.CreateAsset(ps, path);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            }
            return ps;
        }

        private static Texture2D CreateOrLoadGridTexture(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                const int size = 256;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
                Color bg = new Color(0.84f, 0.87f, 0.90f, 1f);
                Color major = new Color(0.62f, 0.67f, 0.74f, 1f);
                Color minor = new Color(0.75f, 0.79f, 0.83f, 1f);

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool isMajor = x < 3 || y < 3 || x >= size - 2 || y >= size - 2;
                        bool isMinor = !isMajor && (Mathf.Abs(x - size / 2) <= 1 || Mathf.Abs(y - size / 2) <= 1);
                        tex.SetPixel(x, y, isMajor ? major : (isMinor ? minor : bg));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdateUrpMat(
            string assetPath,
            Color baseColor,
            Texture2D mainTex,
            Vector2 tiling,
            float smoothness,
            Color? emissive = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            if (mainTex != null)
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTextureScale("_BaseMap", tiling);
            }

            if (emissive.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissive.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.isStatic = true;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreatePrimitiveNoCollider(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (!Directory.Exists(assetPath))
            {
                Directory.CreateDirectory(assetPath);
            }
        }

        [MenuItem("AimLock/Build/Build Windows x64 (M3 Peek Arena)")]
        public static void BuildWindowsPlayer()
        {
            BuildRangeScene();

            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "AimLock_M3"));
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "AIM_LOCK.exe");

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { RangeScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"Windows build failed: {report.summary.result} (errors: {report.summary.totalErrors})");
            }

            Debug.Log($"[RangeSceneBuilder] Windows x64 M3 build succeeded: {exePath} ({report.summary.totalSize / (1024 * 1024)} MB)");
        }
    }
}
