using System.IO;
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

            // Player & weapon materials
            Material playerBodyMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_DeadlockProxyBody.mat", new Color(0.22f, 0.26f, 0.32f), null, Vector2.one, 0.2f);
            Material playerHeadMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_DeadlockProxyHead.mat", new Color(0.10f, 0.72f, 0.86f), null, Vector2.one, 0.3f);
            Material gunDarkMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_GunDarkMetal.mat", new Color(0.13f, 0.14f, 0.17f), null, Vector2.one, 0.45f);
            Material gunSteelMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_GunSteel.mat", new Color(0.26f, 0.28f, 0.32f), null, Vector2.one, 0.55f);
            Material vandalCrimsonMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_VandalCrimson.mat", new Color(0.56f, 0.12f, 0.15f), null, Vector2.one, 0.4f);
            Material akWoodMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_AkWood.mat", new Color(0.46f, 0.25f, 0.12f), null, Vector2.one, 0.28f);
            Material dlBrassMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_DeadlockBrass.mat", new Color(0.72f, 0.55f, 0.24f), null, Vector2.one, 0.55f);
            Material flashOrangeMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_MuzzleFlashOrange.mat", new Color(1f, 0.55f, 0.15f), null, Vector2.one, 0.1f, emissive: new Color(1.8f, 0.75f, 0.18f));
            Material flashCyanMat = CreateOrUpdateUrpMat(MaterialsDir + "/Mat_MuzzleFlashCyan.mat", new Color(0.2f, 0.92f, 1f), null, Vector2.one, 0.1f, emissive: new Color(0.3f, 1.4f, 1.7f));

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
            fpSocket.transform.localPosition = new Vector3(0.24f, -0.22f, 0.44f);
            fpSocket.transform.localRotation = Quaternion.Euler(0f, -2.5f, 0f);

            var (vandalRoot, valMuzzle, valFlash) = BuildVandalViewmodel(fpSocket.transform, gunDarkMat, gunSteelMat, vandalCrimsonMat, flashOrangeMat);
            var (akRoot, akMuzzle, akFlash) = BuildAk47Viewmodel(fpSocket.transform, gunDarkMat, gunSteelMat, akWoodMat, flashOrangeMat);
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
                TargetLayerIndex);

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
            Debug.Log("[RangeSceneBuilder] Built M2 Range scene cleanly at " + RangeScenePath);
        }

        /// <summary>
        /// Stylized Valorant Vandal silhouette (dark receiver, crimson accent shroud, barrel, slanted mag, iron rail).
        /// </summary>
        private static (GameObject root, Transform muzzle, GameObject flash) BuildVandalViewmodel(
            Transform parent, Material darkMat, Material steelMat, Material crimsonMat, Material flashMat)
        {
            var root = new GameObject("VM_Valorant_Vandal");
            root.transform.SetParent(parent, false);

            // Main receiver & rear stock
            CreatePrimitiveNoCollider("Receiver", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, -0.02f), new Vector3(0.068f, 0.088f, 0.36f), darkMat);
            CreatePrimitiveNoCollider("CrimsonShroud", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.015f, 0.05f), new Vector3(0.074f, 0.048f, 0.24f), crimsonMat);
            CreatePrimitiveNoCollider("TopRail", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.052f, 0.02f), new Vector3(0.036f, 0.018f, 0.32f), steelMat);
            CreatePrimitiveNoCollider("FrontSight", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.068f, 0.24f), new Vector3(0.016f, 0.032f, 0.02f), darkMat);

            // Long barrel + muzzle brake
            var barrel = CreatePrimitiveNoCollider("Barrel", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.015f, 0.30f), new Vector3(0.028f, 0.18f, 0.028f), steelMat);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitiveNoCollider("MuzzleBrake", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.015f, 0.48f), new Vector3(0.038f, 0.042f, 0.075f), darkMat);

            // Slanted magazine & grip
            var mag = CreatePrimitiveNoCollider("Magazine", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.105f, 0.06f), new Vector3(0.038f, 0.16f, 0.065f), crimsonMat);
            mag.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            var grip = CreatePrimitiveNoCollider("Grip", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.085f, -0.13f), new Vector3(0.042f, 0.11f, 0.052f), darkMat);
            grip.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.015f, 0.53f);

            var flash = CreatePrimitiveNoCollider("MuzzleFlash", PrimitiveType.Sphere, muzzleGo.transform, Vector3.zero, new Vector3(0.09f, 0.09f, 0.16f), flashMat);
            flash.SetActive(false);

            return (root, muzzleGo.transform, flash);
        }

        /// <summary>
        /// Stylized CS2 AK-47 silhouette (dark steel receiver, warm wood handguard, iconic curved banana magazine, gas tube).
        /// </summary>
        private static (GameObject root, Transform muzzle, GameObject flash) BuildAk47Viewmodel(
            Transform parent, Material darkMat, Material steelMat, Material woodMat, Material flashMat)
        {
            var root = new GameObject("VM_CS2_AK47");
            root.transform.SetParent(parent, false);

            // Steel receiver & dust cover
            CreatePrimitiveNoCollider("Receiver", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, -0.04f), new Vector3(0.062f, 0.082f, 0.30f), darkMat);
            CreatePrimitiveNoCollider("DustCover", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.046f, -0.05f), new Vector3(0.052f, 0.022f, 0.24f), steelMat);

            // Iconic wood handguard & rear stock start
            CreatePrimitiveNoCollider("WoodHandguard", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.008f, 0.20f), new Vector3(0.060f, 0.064f, 0.22f), woodMat);
            CreatePrimitiveNoCollider("WoodStockStart", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.02f, -0.26f), new Vector3(0.054f, 0.086f, 0.18f), woodMat);

            // Gas tube, barrel & front sight post
            var gasTube = CreatePrimitiveNoCollider("GasTube", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.042f, 0.26f), new Vector3(0.024f, 0.12f, 0.024f), steelMat);
            gasTube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var barrel = CreatePrimitiveNoCollider("Barrel", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.012f, 0.38f), new Vector3(0.024f, 0.17f, 0.024f), darkMat);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitiveNoCollider("FrontSightPost", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.055f, 0.47f), new Vector3(0.014f, 0.065f, 0.022f), darkMat);

            // Iconic curved banana magazine (2 angled segments)
            var magTop = CreatePrimitiveNoCollider("MagTop", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.085f, 0.055f), new Vector3(0.036f, 0.11f, 0.064f), darkMat);
            magTop.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            var magBot = CreatePrimitiveNoCollider("MagBot", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.175f, 0.095f), new Vector3(0.034f, 0.11f, 0.060f), darkMat);
            magBot.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.012f, 0.56f);

            var flash = CreatePrimitiveNoCollider("MuzzleFlash", PrimitiveType.Sphere, muzzleGo.transform, Vector3.zero, new Vector3(0.10f, 0.10f, 0.17f), flashMat);
            flash.SetActive(false);

            return (root, muzzleGo.transform, flash);
        }

        /// <summary>
        /// Stylized Deadlock third-person brass & gunmetal carbine held on the character's right arm.
        /// </summary>
        private static (GameObject root, Transform muzzle, GameObject flash) BuildDeadlockCarbine(
            Transform parent, Material darkMat, Material brassMat, Material flashMat)
        {
            var root = new GameObject("TP_Deadlock_Carbine");
            root.transform.SetParent(parent, false);

            CreatePrimitiveNoCollider("Receiver", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.08f), new Vector3(0.09f, 0.10f, 0.42f), darkMat);
            CreatePrimitiveNoCollider("BrassShroud", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.02f, 0.22f), new Vector3(0.10f, 0.055f, 0.24f), brassMat);
            var barrel = CreatePrimitiveNoCollider("Barrel", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.01f, 0.42f), new Vector3(0.042f, 0.18f, 0.042f), brassMat);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(root.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.01f, 0.62f);

            var flash = CreatePrimitiveNoCollider("MuzzleFlash", PrimitiveType.Sphere, muzzleGo.transform, Vector3.zero, new Vector3(0.13f, 0.13f, 0.20f), flashMat);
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

        [MenuItem("AimLock/Build/Build Windows x64 (M2 Range)")]
        public static void BuildWindowsPlayer()
        {
            BuildRangeScene();

            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "AimLock_M2"));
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

            Debug.Log($"[RangeSceneBuilder] Windows x64 M2 build succeeded: {exePath} ({report.summary.totalSize / (1024 * 1024)} MB)");
        }
    }
}
