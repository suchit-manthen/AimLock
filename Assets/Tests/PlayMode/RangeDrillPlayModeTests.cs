using System.Collections;
using AimLock.Bots;
using AimLock.Core;
using AimLock.Input;
using AimLock.Player;
using AimLock.UI;
using AimLock.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AimLock.Tests.PlayMode
{
    public class RangeDrillPlayModeTests
    {
        [UnityTest]
        public IEnumerator LookController_ExactCountsPer360_RotatesExact360DegreesForAllGames()
        {
            var go = new GameObject("TestLookRig");
            var look = go.AddComponent<LookController>();

            var profiles = GameProfileRepository.LoadAll();
            double[] testSens = { 0.4, 1.2727272727, 0.6363636364 };
            string[] ids = { "valorant", "cs2", "deadlock" };

            for (int i = 0; i < ids.Length; i++)
            {
                GameProfile profile = GameProfileRepository.FindById(profiles, ids[i]);
                look.Configure(profile, testSens[i], 800.0);
                look.SetOrientation(0.0, 0.0);
                look.ResetCalibrationCounters();

                double counts360 = look.CurrentCountsPer360;
                // Feed in 10 chunks just like real mouse frames
                for (int step = 0; step < 10; step++)
                {
                    look.ApplyRawCounts(counts360 / 10.0, 0.0);
                }

                Assert.AreEqual(360.0, look.UnwrappedYawDeg, 1e-6, $"Failed 360 unwrapped turn for {ids[i]}");
                Assert.AreEqual(0.0, SensMath.DeltaAngleDeg(0.0, look.YawDeg), 1e-6, $"Failed return to 0 deg for {ids[i]}");
            }

            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CameraRig_SwitchesBetweenFirstPersonAndDeadlockThirdPerson_AndHitscanHitsTarget()
        {
            var rigGo = new GameObject("TestPlayerRig");
            var camGo = new GameObject("TestCam");
            camGo.transform.SetParent(rigGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            var tpVisual = new GameObject("TestTpVisual");
            tpVisual.transform.SetParent(rigGo.transform, false);

            var input = rigGo.AddComponent<RawMouseInput>();
            var look = rigGo.AddComponent<LookController>();
            var rig = rigGo.AddComponent<CameraRig>();
            var shooter = rigGo.AddComponent<HitscanShooter>();

            const int targetLayer = 6;
            rig.WireReferences(look, cam, tpVisual.transform, 1 << 0);
            shooter.WireReferences(input, rig, null, 1 << targetLayer, 1 << 0);

            var profiles = GameProfileRepository.LoadAll();
            var val = GameProfileRepository.FindById(profiles, "valorant");
            var deadlock = GameProfileRepository.FindById(profiles, "deadlock");

            // 1. Valorant First-Person
            look.Configure(val, 0.4, 800.0);
            look.SetOrientation(0.0, 0.0);
            rig.ApplyProfile(val, 90.0);
            Assert.IsFalse(rig.IsThirdPerson);
            Assert.IsFalse(tpVisual.activeSelf);
            Assert.AreEqual(70.5328f, cam.fieldOfView, 0.05f);

            // 2. Deadlock Third-Person Shoulder
            look.Configure(deadlock, 0.64, 800.0);
            rig.ApplyProfile(deadlock, 90.0);
            Assert.IsTrue(rig.IsThirdPerson);
            Assert.IsTrue(tpVisual.activeSelf);
            Assert.Less(cam.transform.localPosition.z, -1.0f, "Deadlock shoulder camera should sit behind player");
            Assert.Greater(cam.transform.localPosition.x, 0.3f, "Deadlock shoulder camera should offset right");

            // 3. Hitscan hits a target placed along CameraRig.GetAimRay()
            Ray aimRay = rig.GetAimRay();
            var targetGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            targetGo.layer = targetLayer;
            targetGo.transform.position = aimRay.origin + aimRay.direction * 10f;
            targetGo.AddComponent<AimTarget>();

            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();

            ShotResult shot = shooter.FireSingleHitscan();
            Assert.IsTrue(shot.HitTarget, "Hitscan raycast from Deadlock shoulder camera must hit crosshair target");
            Assert.AreEqual(targetGo, shot.HitObject);

            Object.Destroy(targetGo);
            Object.Destroy(rigGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RangeScene_HasValidPanelSettings_RendersCrosshair_AndTogglesMenu()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Range", LoadSceneMode.Single);
            Assert.IsNotNull(load, "Range scene must be in EditorBuildSettings.");
            while (!load.isDone) yield return null;
            yield return null; // Allow Start() and UI layout to run

            var hud = Object.FindFirstObjectByType<RangeHudController>();
            Assert.IsNotNull(hud, "RangeHudController not found in Range scene.");

            var uiDoc = hud.GetComponent<UIDocument>();
            Assert.IsNotNull(uiDoc, "UIDocument missing on RangeHUD.");
            Assert.IsNotNull(uiDoc.panelSettings, "UIDocument.panelSettings must not be null!");
            Assert.IsNotNull(uiDoc.rootVisualElement, "UIDocument.rootVisualElement must not be null!");
            Assert.IsNotNull(uiDoc.rootVisualElement.panel, "UIDocument root must be attached to a live rendering panel!");

            var crosshair = uiDoc.rootVisualElement.Q("main-crosshair");
            var chTop = uiDoc.rootVisualElement.Q("ch-top");
            var chDot = uiDoc.rootVisualElement.Q("ch-dot");
            var topBar = uiDoc.rootVisualElement.Q("hud-topbar");
            var menu = uiDoc.rootVisualElement.Q("menu-overlay");
            Assert.IsNotNull(crosshair, "main-crosshair element was not created.");
            Assert.IsNotNull(chTop, "ch-top crosshair line was not created.");
            Assert.IsNotNull(chDot, "ch-dot crosshair element was not created.");
            Assert.IsNotNull(topBar, "hud-topbar element was not created.");
            Assert.IsNotNull(menu, "menu-overlay element was not created.");

            // Wait two frames for UI Toolkit layout pass to compute worldBound
            yield return null;
            yield return null;

            // Initially in gameplay: active crosshair part (line OR dot, depending on user's saved preset) & HUD visible
            Assert.AreEqual(DisplayStyle.Flex, crosshair.style.display.value);
            Assert.AreEqual(DisplayStyle.None, menu.style.display.value);
            bool hasVisibleCrosshair = (chTop.worldBound.width > 0f && chTop.worldBound.height > 0f)
                                    || (chDot.worldBound.width > 0f && chDot.worldBound.height > 0f);
            Assert.IsTrue(hasVisibleCrosshair, "Active crosshair (line or center dot) must have non-zero rendered bounds.");
            Assert.Greater(topBar.worldBound.width, 100f, "Top HUD bar must have non-zero rendered width.");

            // Open menu: menu visible with full screen bounds, crosshair hidden
            hud.SetMenuOpenForTest(true);
            yield return null;
            yield return null;
            Assert.IsTrue(hud.IsMenuOpen);
            Assert.AreEqual(DisplayStyle.Flex, menu.style.display.value);
            Assert.AreEqual(DisplayStyle.None, crosshair.style.display.value);
            Assert.Greater(menu.worldBound.width, 500f, "Menu overlay must have non-zero rendered width.");
            Assert.Greater(menu.worldBound.height, 400f, "Menu overlay must have non-zero rendered height.");

            // Close menu: crosshair back, menu hidden
            hud.SetMenuOpenForTest(false);
            yield return null;
            Assert.IsFalse(hud.IsMenuOpen);
            Assert.AreEqual(DisplayStyle.None, menu.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, crosshair.style.display.value);

            // M2 checks: MovementController, WeaponViewmodelRig, Shooting Error Graph, and moving inaccuracy
            var move = Object.FindFirstObjectByType<MovementController>();
            var viewmodel = Object.FindFirstObjectByType<WeaponViewmodelRig>();
            var shooter = Object.FindFirstObjectByType<HitscanShooter>();
            Assert.IsNotNull(move, "MovementController missing in Range scene.");
            Assert.IsNotNull(viewmodel, "WeaponViewmodelRig missing in Range scene.");
            Assert.IsNotNull(shooter, "HitscanShooter missing in Range scene.");
            Assert.IsNotNull(uiDoc.rootVisualElement.Q("hud-shooting-error"), "Shooting Error Graph missing.");
            Assert.IsNotNull(uiDoc.rootVisualElement.Q("hud-movement-strip"), "Movement Strip missing.");

            // Simulate full-speed running shot -> must register moving inaccuracy in tactical profile
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var profiles = GameProfileRepository.LoadAll();
            var valProfile = GameProfileRepository.FindById(profiles, "valorant");
            move.Configure(valProfile);
            rig.ApplyProfile(valProfile, 90.0);
            move.SetVelocityForTest(new Vector3(5.4f, 0f, 0f), grounded: true);

            ShotResult movingShot = shooter.FireSingleHitscan();
            Assert.IsTrue(movingShot.WasMovingInaccurate, "Full-speed running Vandal shot must be flagged moving-inaccurate.");
            Assert.Greater(movingShot.MovementErrorDeg, 5.0f, "Full-speed running Vandal shot must have >= 5 deg movement error.");

            // M3 checks: Blender Humanoid Bot + 0.27s Crouch transition (1.80m -> 1.40m) + Head/Shoulder hitboxes
            var botGo = GameObject.Find("PeekBot_A");
            // PeekBot_A starts disabled until a Peek drill launches, so look via Resources/manager
            var manager = Object.FindFirstObjectByType<AimLock.Scenarios.RangeDrillManager>();
            Assert.IsNotNull(manager, "RangeDrillManager missing.");
            manager.StartDrill(AimLock.Scenarios.AimDrillType.CornerPeekMixed, 60f, false, seed: 123);
            yield return null;
            var activeBot = Object.FindFirstObjectByType<BotController>();
            Assert.IsNotNull(activeBot, "PeekBot must activate during CornerPeekMixed drill.");
            Assert.IsNotNull(activeBot.GetComponentInChildren<Hitbox>(), "PeekBot must have capsule Hitbox components.");
            Assert.AreEqual(1.80f, activeBot.Profile.StandingHeightMeters, 0.01f);
            Assert.AreEqual(1.40f, activeBot.Profile.CrouchingHeightMeters, 0.01f);
            Assert.AreEqual(0.27f, activeBot.Profile.CrouchTransitionSec, 0.01f);

            // Verify Painter2D visual thumbnails render inside the new minimal Playlist Dashboard
            hud.SetMenuOpenForTest(true);
            yield return null;
            yield return null;
            var cornerThumb = uiDoc.rootVisualElement.Q("thumb-CornerPeekMixed");
            var doubleThumb = uiDoc.rootVisualElement.Q("thumb-DoublePeekPillar");
            Assert.IsNotNull(cornerThumb, "CornerPeekMixed vector thumbnail missing.");
            Assert.IsNotNull(doubleThumb, "DoublePeekPillar vector thumbnail missing.");
            Assert.Greater(cornerThumb.worldBound.width, 50f, "Vector thumbnail must have non-zero width.");
            Assert.Greater(cornerThumb.worldBound.height, 40f, "Vector thumbnail must have non-zero height.");
            hud.SetMenuOpenForTest(false);

            // REGRESSION TEST: Missed bot retreats behind cover -> MUST despawn (IsAlive=false) and fire OnBotCycleFinished once
            bool cycleFinishedFired = false;
            activeBot.OnBotCycleFinished += _ => cycleFinishedFired = true;
            var ctx = new PeekContext
            {
                HiddenPos = new Vector3(0f, 0f, 0f),
                WallEdgePos = new Vector3(1.2f, 0f, 0f),
                PeekDir = Vector3.right,
                PlayerEyePos = new Vector3(2f, 1.65f, -10f),
                MaxRunSpeedMps = 5.4f,
                BotDifficultySpeedMult = 1.0f,
                ShootBackDelayMs = 9999f,
                ShootBackEnabled = false,
                UseFakeThenSwing = false
            };
            activeBot.SpawnPeek(PeekType.ShoulderBait, ctx, new SeededRng(11));
            for (int i = 0; i < 650 && activeBot.IsAlive; i++)
            {
                activeBot.TickBot(1f / 128f, ctx.PlayerEyePos);
            }
            Assert.IsFalse(activeBot.IsAlive, "Bot must despawn automatically after retreating so next peek spawns without needing to kill it!");
            Assert.IsTrue(cycleFinishedFired, "OnBotCycleFinished must fire when a missed bot finishes retreating.");

            // Verify procedural hip-yaw split engages cleanly during a full-speed lateral peek
            var visualRig = activeBot.GetComponent<BotVisualRig>();
            Assert.IsNotNull(visualRig, "BotVisualRig missing on PeekBot.");
            visualRig.ResetMotionState();
            for (int f = 0; f < 45; f++)
            {
                visualRig.ApplyDynamicPose(0f, new Vector3(-5.8f, 0f, 0.4f), new Vector3(-18f, 0f, 0f), 5.4f, 1.15f + f * 0.02f, false, 0f, false, 1f / 60f);
            }
            Assert.Less(visualRig.CurrentHipYawDeg, -35f, "Hips must yaw sharply toward lateral travel vector during full-speed peek!");
            _ = botGo;
        }
    }
}
