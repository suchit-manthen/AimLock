using System;
using System.Collections.Generic;
using System.Globalization;
using AimLock.Core;
using AimLock.Input;
using AimLock.Player;
using AimLock.Player.Models;
using AimLock.Scenarios;
using AimLock.Stats;
using AimLock.Weapons;
using UnityEngine;
using UnityEngine.UIElements;

namespace AimLock.UI
{
    /// <summary>
    /// Full M1 Range UI built with Unity UI Toolkit:
    /// - Crisp center CrosshairRenderer with premade pro presets for Valorant, CS2, and Deadlock
    /// - Live minimal telemetry & drill HUD (Score, Acc/Track%, Timer, FPS, cm/360, FOV)
    /// - 360-degree Calibration HUD + Auto-360 math test
    /// - TAB/ESC overlay for switching Game Profile (FP vs Deadlock TP), Sens/DPI/FOV, Drills, and Crosshairs
    /// </summary>
    public sealed class RangeHudController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private PanelSettings fallbackPanelSettings;
        [SerializeField] private RawMouseInput rawInput;
        [SerializeField] private LookController lookController;
        [SerializeField] private MovementController movementController;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private WeaponViewmodelRig weaponViewmodel;
        [SerializeField] private HitscanShooter shooter;
        [SerializeField] private Calibration360Controller calibrationController;
        [SerializeField] private RangeDrillManager drillManager;

        private List<GameProfile> _profiles;
        private List<CrosshairPreset> _crosshairs;
        private UserSettings _settings;
        private GameProfile _activeProfile;
        private CrosshairPreset _activeCrosshair;
        private string _crosshairFilter = "all";
        private bool _menuOpen;

        // Visuals
        private CrosshairRenderer _mainCrosshair;
        private CrosshairRenderer _previewCrosshair;

        // Live HUD Labels
        private Label _hudDrillLabel;
        private Label _hudTimerLabel;
        private Label _hudScoreLabel;
        private Label _hudAccLabel;
        private Label _hudHitsLabel;
        private Label _hudTelemetryLabel;
        private VisualElement _clickToLockBanner;

        // M2 Movement & Shooting Error HUD
        private VisualElement _movementStrip;
        private Label _keyALabel;
        private Label _keyDLabel;
        private VisualElement _deadzoneBand;
        private VisualElement _strafeFillLeft;
        private VisualElement _strafeFillRight;
        private Label _moveStateBadge;
        private Label _moveSpeedLabel;
        private Label _moveCsLabel;

        private VisualElement _shootingErrorBox;
        private Label _shootingErrorHeader;
        private Label _shootingErrorStats;
        private readonly VisualElement[] _errBaseBars = new VisualElement[DrillStats.ErrorHistoryCapacity];
        private readonly VisualElement[] _errMoveBars = new VisualElement[DrillStats.ErrorHistoryCapacity];
        private int _renderedErrorVersion = -1;

        // Calibration Panel
        private VisualElement _calibrationPanel;
        private Label _calCountsLabel;
        private Label _calDegreesLabel;
        private Label _calErrorLabel;
        private Label _calAutoStatusLabel;

        // Round Complete Panel
        private VisualElement _resultsPanel;
        private Label _resultsTitle;
        private Label _resultsBody;

        // Menu Overlay
        private VisualElement _menuOverlay;
        private readonly Dictionary<string, Button> _gameButtons = new Dictionary<string, Button>();
        private readonly Dictionary<AimDrillType, Button> _drillButtons = new Dictionary<AimDrillType, Button>();
        private readonly Dictionary<string, Button> _filterButtons = new Dictionary<string, Button>();
        private TextField _sensField;
        private TextField _dpiField;
        private Toggle _preserveCmToggle;
        private Toggle _allowMoveToggle;
        private Toggle _showViewmodelToggle;
        private Toggle _showTracersToggle;
        private Toggle _showErrorGraphToggle;
        private Slider _deadlockFovSlider;
        private Label _deadlockFovLabel;
        private Label _sensReadoutLabel;
        private Label _crosshairInfoLabel;
        private ScrollView _crosshairList;
        private bool _suppressUiEvents;

        public bool IsMenuOpen => _menuOpen;

        internal void SetMenuOpenForTest(bool open) => SetMenuOpen(open);

        public void WireReferences(
            UIDocument doc,
            PanelSettings panelSettings,
            RawMouseInput input,
            LookController look,
            MovementController move,
            CameraRig rig,
            WeaponViewmodelRig viewmodel,
            HitscanShooter hitscan,
            Calibration360Controller calibration,
            RangeDrillManager manager)
        {
            uiDocument = doc;
            fallbackPanelSettings = panelSettings;
            rawInput = input;
            lookController = look;
            movementController = move;
            cameraRig = rig;
            weaponViewmodel = viewmodel;
            shooter = hitscan;
            calibrationController = calibration;
            drillManager = manager;
        }

        private void OnEnable()
        {
            if (rawInput != null) rawInput.OnFocusLost += HandleFocusLost;
            if (drillManager != null)
            {
                drillManager.OnTargetHitVisual += HandleHitVisual;
                drillManager.OnRoundFinished += HandleRoundFinished;
                drillManager.OnDrillStateChanged += HandleDrillStateChanged;
            }
        }

        private void OnDisable()
        {
            if (rawInput != null) rawInput.OnFocusLost -= HandleFocusLost;
            if (drillManager != null)
            {
                drillManager.OnTargetHitVisual -= HandleHitVisual;
                drillManager.OnRoundFinished -= HandleRoundFinished;
                drillManager.OnDrillStateChanged -= HandleDrillStateChanged;
            }
        }

        private void Start()
        {
            _profiles = GameProfileRepository.LoadAll();
            _crosshairs = CrosshairRepository.LoadAll();
            _settings = UserSettingsStore.Load();

            _activeProfile = GameProfileRepository.FindById(_profiles, _settings.ActiveGameId);
            _activeCrosshair = CrosshairRepository.FindById(_crosshairs, _settings.CrosshairPresetId);

            BuildUi();
            ApplyProfileAndSettings(save: false);
            ApplyCrosshair(_activeCrosshair, save: false);

            AimDrillType startDrill = Enum.IsDefined(typeof(AimDrillType), _settings.ActiveDrillIndex)
                ? (AimDrillType)_settings.ActiveDrillIndex
                : AimDrillType.GridshotBalls;

            if (drillManager != null)
            {
                drillManager.StartDrill(startDrill, _settings.RoundDurationSec, _settings.FreeplayMode);
            }

            SetMenuOpen(false);
        }

        private void HandleFocusLost()
        {
            if (!_menuOpen)
            {
                SetMenuOpen(true);
            }
        }

        private void HandleHitVisual(bool hit)
        {
            // Audio cue only (crosshair remains completely clean without hit rings)
        }

        private void HandleDrillStateChanged()
        {
            if (_resultsPanel != null) _resultsPanel.style.display = DisplayStyle.None;
            UpdateCalibrationVisibility();
            HighlightActiveDrillButton();
        }

        private void HandleRoundFinished()
        {
            if (drillManager == null || _resultsPanel == null) return;
            DrillStats s = drillManager.Stats;
            _resultsTitle.text = $"{AimDrillMeta.GetDisplayName(drillManager.ActiveDrill)} — COMPLETE";

            if (s.IsTrackingDrill)
            {
                _resultsBody.text =
                    $"Score: {s.Score}\n" +
                    $"Tracking On-Target: {s.TrackingPercent:F1}%\n" +
                    $"Duration: {s.DurationSec:F0}s\n" +
                    $"Profile: {_activeProfile.DisplayName}  |  {_settings.Sensitivity:F3} sens  |  {lookController.CurrentCmPer360:F2} cm/360";
            }
            else
            {
                string csText = s.CounterStrafeSamples > 0
                    ? $"{s.AvgCounterStrafeMs:F0} ms (Best {s.BestCounterStrafeMs:F0} ms, {s.CounterStrafeSamples} stops)"
                    : "n/a (strafe A/D + opposite tap)";

                _resultsBody.text =
                    $"Score: {s.Score}\n" +
                    $"Accuracy: {s.AccuracyPercent:F1}%  ({s.ShotsHit} / {s.ShotsFired})\n" +
                    $"Targets Destroyed: {s.TargetsDestroyed}  ({s.KillsPerSecond:F2} / sec)\n" +
                    $"Avg Time-to-Hit: {s.AverageReactionMs:F0} ms\n" +
                    $"Accurate Stops: {s.AccurateStopPercent:F1}%   |   Moving Shots: {s.MovingShotPercent:F1}%\n" +
                    $"Avg Counter-Strafe: {csText}\n" +
                    $"Profile: {_activeProfile.DisplayName} ({_activeProfile.WeaponDisplayName})  |  {lookController.CurrentCmPer360:F2} cm/360";
            }

            _resultsPanel.style.display = DisplayStyle.Flex;
            if (rawInput != null) rawInput.SetGameplayBlocked(true);
        }

        private void Update()
        {
            if (rawInput != null)
            {
                if (rawInput.ToggleMenuPressed)
                {
                    SetMenuOpen(!_menuOpen);
                }
                else if (rawInput.CalibrationPressed && drillManager != null)
                {
                    SelectDrill(AimDrillType.Calibration360);
                    SetMenuOpen(false);
                }
            }

            // Calibration quick hotkeys while playing in Calibration360 mode
            if (!_menuOpen && rawInput != null && drillManager != null && drillManager.ActiveDrill == AimDrillType.Calibration360 && calibrationController != null)
            {
                if (rawInput.RestartPressed) calibrationController.ResetToLandmark();
                if (rawInput.CalibrationAutoTestPressed) calibrationController.StartAuto360Test(0.6f);
            }

            UpdateLiveHud();
        }

        private void SetMenuOpen(bool open)
        {
            _menuOpen = open;
            if (_menuOverlay != null)
            {
                _menuOverlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_resultsPanel != null && open)
            {
                _resultsPanel.style.display = DisplayStyle.None;
            }
            if (_mainCrosshair != null)
            {
                _mainCrosshair.Root.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (rawInput != null) rawInput.SetGameplayBlocked(open);
            if (drillManager != null) drillManager.SetPaused(open);

            if (open)
            {
                RefreshMenuValues();
            }
        }

        private void ApplyProfileAndSettings(bool save)
        {
            if (lookController != null)
            {
                lookController.Configure(_activeProfile, _settings.Sensitivity, _settings.Dpi);
            }
            if (movementController != null)
            {
                movementController.Configure(_activeProfile);
                bool allowMove = _settings.AllowMovement && (drillManager == null || drillManager.ActiveDrill != AimDrillType.Calibration360);
                movementController.MovementEnabled = allowMove;
            }
            if (cameraRig != null)
            {
                cameraRig.ApplyProfile(_activeProfile, _settings.DeadlockHFovDeg);
            }
            if (weaponViewmodel != null)
            {
                weaponViewmodel.ApplyProfile(_activeProfile);
                weaponViewmodel.SetViewmodelVisible(_settings.ShowViewmodel);
            }
            if (rawInput != null)
            {
                rawInput.ApplyLowLatencySettings(_settings.TargetFrameRate);
            }
            if (shooter != null)
            {
                shooter.SetVolume(_settings.AudioVolume);
                shooter.SetTracersEnabled(_settings.ShowBulletTracers);
            }

            if (_shootingErrorBox != null)
            {
                _shootingErrorBox.style.display = _settings.ShowShootingErrorGraph ? DisplayStyle.Flex : DisplayStyle.None;
            }

            RefreshMenuValues();
            if (save) UserSettingsStore.Save(_settings);
        }

        private void SwitchGameProfile(string newGameId)
        {
            GameProfile next = GameProfileRepository.FindById(_profiles, newGameId);
            if (next == null) return;

            if (_activeProfile != null && _settings.PreserveCm360OnGameSwitch && next.Id != _activeProfile.Id)
            {
                _settings.Sensitivity = Math.Round(
                    SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, next.YawDegPerCount),
                    4);
            }

            _activeProfile = next;
            _settings.ActiveGameId = next.Id;
            ApplyProfileAndSettings(save: true);
        }

        private void ApplyCrosshair(CrosshairPreset preset, bool save)
        {
            if (preset == null) return;
            _activeCrosshair = preset;
            _settings.CrosshairPresetId = preset.Id;

            _mainCrosshair?.ApplyPreset(preset, 1f);
            _previewCrosshair?.ApplyPreset(preset, 1.35f);

            if (_crosshairInfoLabel != null)
            {
                string modeStr = preset.ShowLines
                    ? $"Lines L:{preset.LineLength}  T:{preset.LineThickness}  Gap:{preset.LineGap}"
                    : "Lines: Off";
                string dotStr = preset.ShowDot ? $"Dot:{preset.DotSize}" : "Dot: Off";
                string outStr = preset.ShowOutline ? "Outline: On" : "Outline: Off";
                _crosshairInfoLabel.text =
                    $"{preset.Name}  ({preset.Game.ToUpperInvariant()})\n" +
                    $"{preset.Description}\n" +
                    $"{modeStr}  |  {dotStr}  |  {outStr}  |  Color: {preset.ColorHex}";
            }

            RebuildCrosshairButtons();
            if (save) UserSettingsStore.Save(_settings);
        }

        private void SelectDrill(AimDrillType drill)
        {
            _settings.ActiveDrillIndex = (int)drill;
            UserSettingsStore.Save(_settings);
            if (drillManager != null)
            {
                drillManager.StartDrill(drill, _settings.RoundDurationSec, _settings.FreeplayMode);
            }
            if (movementController != null)
            {
                movementController.MovementEnabled = _settings.AllowMovement && drill != AimDrillType.Calibration360;
            }
            HighlightActiveDrillButton();
            UpdateCalibrationVisibility();
        }

        private void UpdateCalibrationVisibility()
        {
            if (_calibrationPanel == null || drillManager == null) return;
            bool show = drillManager.ActiveDrill == AimDrillType.Calibration360;
            _calibrationPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateLiveHud()
        {
            if (drillManager == null || lookController == null || cameraRig == null) return;

            DrillStats s = drillManager.Stats;
            _hudDrillLabel.text = AimDrillMeta.GetDisplayName(drillManager.ActiveDrill).ToUpperInvariant();
            _hudTimerLabel.text = s.IsFreeplay ? "FREEPLAY" : $"{s.RemainingSec:F1}s";
            _hudScoreLabel.text = $"SCORE {s.Score}";
            _hudAccLabel.text = s.IsTrackingDrill ? $"TRACK {s.TrackingPercent:F1}%" : $"ACC {s.AccuracyPercent:F1}%";
            _hudHitsLabel.text = s.IsTrackingDrill ? $"HOLD LMB" : $"HITS {s.TargetsDestroyed}";

            string camTag = cameraRig.IsThirdPerson ? "TP" : "FP";
            _hudTelemetryLabel.text =
                $"{s.SmoothedFps:F0} FPS ({s.FrameTimeMs:F2} ms)\n" +
                $"{_activeProfile.DisplayName.ToUpperInvariant()} ({camTag} • {_activeProfile.WeaponDisplayName.ToUpperInvariant()})  |  Sens {_settings.Sensitivity:F3}\n" +
                $"{lookController.CurrentCmPer360:F2} cm/360  |  hFOV {cameraRig.AppliedHorizontalFovDeg:F1}° (vFOV {cameraRig.AppliedVerticalFovDeg:F1}°)";

            UpdateMovementAndErrorHud(s);

            if (_clickToLockBanner != null && rawInput != null)
            {
                bool showUnlockHint = !_menuOpen && !rawInput.IsCursorLocked &&
                                      (_resultsPanel == null || _resultsPanel.style.display == DisplayStyle.None);
                _clickToLockBanner.style.display = showUnlockHint ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_calibrationPanel != null && _calibrationPanel.style.display == DisplayStyle.Flex && calibrationController != null)
            {
                _calCountsLabel.text = $"Raw Counts X: {lookController.AccumulatedCountsX:F0}   /   Target 360°: {lookController.CurrentCountsPer360:F1} counts";
                _calDegreesLabel.text = $"Turned: {lookController.UnwrappedYawDeg:F2}°   |   Heading: {lookController.YawDeg:F2}°   |   Travel: {calibrationController.MeasuredCmTraveled:F2} cm";
                _calErrorLabel.text = $"Delta vs 360°: {calibrationController.ErrorFrom360Deg:+0.00;-0.00;0.00}°   (Acceptance: ≤ 0.50°)";

                if (calibrationController.IsAutoTesting)
                {
                    _calAutoStatusLabel.text = "Running Auto-360° synthetic count test...";
                }
                else if (calibrationController.HasAutoTestResult)
                {
                    string verdict = calibrationController.LastAutoTestErrorDeg <= 0.01 ? "PASS (EXACT 1:1)" : "CHECK";
                    _calAutoStatusLabel.text = $"Auto-360° Math Proof: {verdict} — Error: {calibrationController.LastAutoTestErrorDeg:F5}°";
                }
                else
                {
                    _calAutoStatusLabel.text = "Swipe 360° back to the green line  |  [R] Reset to Line  |  [T] Auto-360° Math Proof";
                }
            }
        }

        private void UpdateMovementAndErrorHud(DrillStats s)
        {
            if (_movementStrip != null && movementController != null)
            {
                bool showStrip = _settings.AllowMovement && drillManager.ActiveDrill != AimDrillType.Calibration360;
                _movementStrip.style.display = showStrip ? DisplayStyle.Flex : DisplayStyle.None;

                if (showStrip)
                {
                    MovementState st = movementController.CurrentState;
                    bool isDeadlock = _activeProfile.Id == "deadlock";
                    float deadzoneFrac = isDeadlock ? 1.0f : Mathf.Clamp(movementController.AccuracyThresholdFraction, 0.1f, 0.95f);

                    // Size center accurate deadzone bracket dynamically for the active game
                    if (_deadzoneBand != null)
                    {
                        float halfPct = deadzoneFrac * 50f;
                        _deadzoneBand.style.left = Length.Percent(50f - halfPct);
                        _deadzoneBand.style.width = Length.Percent(halfPct * 2f);
                    }

                    // Keycap glow for A / D
                    float inputX = movementController.RawMoveInputX;
                    StyleKeyCap(_keyALabel, inputX < -0.1f);
                    StyleKeyCap(_keyDLabel, inputX > 0.1f);

                    // Bi-directional lateral speed bar (with fallback to forward/back magnitude when pressing W/S)
                    float lat = movementController.LocalLateralSpeedFraction;
                    float totalFrac = Mathf.Clamp01(movementController.SpeedFraction);
                    float signedDisplay = Mathf.Abs(lat) >= 0.04f ? lat : (inputX < 0f ? -totalFrac : totalFrac);

                    Color barColor;
                    if (st.IsDashing) barColor = new Color(0.15f, 0.85f, 1f);
                    else if (!st.IsGrounded) barColor = new Color(1f, 0.28f, 0.28f);
                    else if (isDeadlock || movementController.IsInAccurateDeadzone) barColor = new Color(0.24f, 0.95f, 0.52f);
                    else barColor = new Color(1f, 0.52f, 0.14f);

                    if (signedDisplay < 0f)
                    {
                        float pct = Mathf.Clamp01(-signedDisplay) * 50f;
                        _strafeFillLeft.style.left = Length.Percent(50f - pct);
                        _strafeFillLeft.style.width = Length.Percent(pct);
                        _strafeFillLeft.style.backgroundColor = barColor;
                        _strafeFillRight.style.width = Length.Percent(0f);
                    }
                    else
                    {
                        float pct = Mathf.Clamp01(signedDisplay) * 50f;
                        _strafeFillRight.style.left = Length.Percent(50f);
                        _strafeFillRight.style.width = Length.Percent(pct);
                        _strafeFillRight.style.backgroundColor = barColor;
                        _strafeFillLeft.style.width = Length.Percent(0f);
                    }

                    // Priority status/feedback badge (counter-strafe grade > movement state)
                    string statusText;
                    Color statusColor;
                    if (movementController.RecentFeedbackTimer > 0f && !isDeadlock)
                    {
                        switch (movementController.RecentFeedback)
                        {
                            case StrafeFeedbackKind.CleanStop:
                                statusText = $"CLEAN STOP  {movementController.RecentFeedbackValueMs:F0}ms";
                                statusColor = new Color(0.24f, 1f, 0.62f);
                                break;
                            case StrafeFeedbackKind.OverStrafed:
                                statusText = "OVER-STRAFED";
                                statusColor = new Color(1f, 0.78f, 0.22f);
                                break;
                            case StrafeFeedbackKind.MovingShot:
                                statusText = "MOVING SHOT!";
                                statusColor = new Color(1f, 0.34f, 0.26f);
                                break;
                            default:
                                statusText = "ACCURATE";
                                statusColor = new Color(0.28f, 0.95f, 0.52f);
                                break;
                        }
                    }
                    else if (st.IsDashing)
                    {
                        statusText = "DASHING";
                        statusColor = new Color(0.15f, 0.85f, 1f);
                    }
                    else if (!st.IsGrounded)
                    {
                        statusText = "AIRBORNE";
                        statusColor = new Color(1f, 0.28f, 0.28f);
                    }
                    else if (st.IsSliding)
                    {
                        statusText = "SLIDING • ACC";
                        statusColor = new Color(0.2f, 0.95f, 0.75f);
                    }
                    else if (isDeadlock)
                    {
                        statusText = "STRAFE READY";
                        statusColor = new Color(0.35f, 0.95f, 0.55f);
                    }
                    else if (movementController.IsInAccurateDeadzone)
                    {
                        statusText = st.IsCrouching ? "CROUCH • ACC" : "ACCURATE";
                        statusColor = new Color(0.28f, 0.95f, 0.52f);
                    }
                    else
                    {
                        statusText = st.IsWalking ? "WALK SPREAD" : "MOVING SPREAD";
                        statusColor = new Color(1f, 0.52f, 0.14f);
                    }

                    _moveStateBadge.text = statusText;
                    _moveStateBadge.style.color = statusColor;
                    _moveSpeedLabel.text = $"{_activeProfile.WeaponDisplayName.ToUpperInvariant()}  •  {movementController.FormatSpeedDisplay()}  (DZ ≤{deadzoneFrac * 100f:F0}%)";

                    string avgCs = s.CounterStrafeSamples > 0 ? $"{s.AvgCounterStrafeMs:F0}ms" : "--";
                    _moveCsLabel.text = $"CLEAN {s.AccurateStopPercent:F0}%  •  AVG CS {avgCs}";
                    _moveCsLabel.style.color = s.MovingShotPercent > 20f
                        ? new Color(1f, 0.58f, 0.26f)
                        : new Color(0.55f, 0.92f, 1f);
                }
            }

            if (_shootingErrorBox != null && _settings.ShowShootingErrorGraph)
            {
                bool showGraph = drillManager.ActiveDrill != AimDrillType.Calibration360 && !s.IsTrackingDrill;
                _shootingErrorBox.style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;

                if (showGraph && _renderedErrorVersion != s.ErrorHistoryVersion)
                {
                    _renderedErrorVersion = s.ErrorHistoryVersion;
                    _shootingErrorHeader.text = s.ShotsFired > 0
                        ? $"SHOOTING ERROR  •  Last: {s.LastShotMovementErrorDeg:F2}° move"
                        : "SHOOTING ERROR  (Blue=Gun  Orange=Move)";

                    string csStr = s.CounterStrafeSamples > 0 ? $"{s.AvgCounterStrafeMs:F0}ms" : "--";
                    _shootingErrorStats.text = $"Move Err Shots: {s.MovingShotPercent:F0}%   |   Avg CS: {csStr}";

                    const float maxDegScale = 7.5f;
                    const float maxPx = 42f;
                    int count = s.ErrorHistoryCount;
                    for (int i = 0; i < DrillStats.ErrorHistoryCapacity; i++)
                    {
                        int slotFromRight = DrillStats.ErrorHistoryCapacity - count;
                        if (i < slotFromRight)
                        {
                            _errBaseBars[i].style.height = 0;
                            _errMoveBars[i].style.height = 0;
                        }
                        else
                        {
                            ShotErrorSample sample = s.GetErrorHistorySample(i - slotFromRight);
                            float baseH = Mathf.Clamp((sample.BaseSpreadDeg / maxDegScale) * maxPx, 2f, maxPx);
                            float moveH = Mathf.Clamp((sample.MovementErrorDeg / maxDegScale) * maxPx, 0f, maxPx - baseH);
                            _errBaseBars[i].style.height = baseH;
                            _errMoveBars[i].style.height = moveH;
                        }
                    }
                }
            }
        }

        private void RefreshMenuValues()
        {
            if (_sensField == null || _activeProfile == null || lookController == null || cameraRig == null) return;

            _suppressUiEvents = true;
            _sensField.value = _settings.Sensitivity.ToString("0.####", CultureInfo.InvariantCulture);
            _dpiField.value = _settings.Dpi.ToString("0", CultureInfo.InvariantCulture);
            _preserveCmToggle.value = _settings.PreserveCm360OnGameSwitch;
            if (_allowMoveToggle != null) _allowMoveToggle.value = _settings.AllowMovement;
            if (_showViewmodelToggle != null) _showViewmodelToggle.value = _settings.ShowViewmodel;
            if (_showTracersToggle != null) _showTracersToggle.value = _settings.ShowBulletTracers;
            if (_showErrorGraphToggle != null) _showErrorGraphToggle.value = _settings.ShowShootingErrorGraph;

            _deadlockFovSlider.SetEnabled(_activeProfile.Id == "deadlock");
            _deadlockFovSlider.value = (float)_settings.DeadlockHFovDeg;
            _deadlockFovLabel.text = _activeProfile.Id == "deadlock"
                ? $"Deadlock Horizontal FOV: {_settings.DeadlockHFovDeg:F0}°  (vFOV {cameraRig.AppliedVerticalFovDeg:F1}°)"
                : $"{_activeProfile.DisplayName} FOV (Locked): hFOV {cameraRig.AppliedHorizontalFovDeg:F2}°  /  vFOV {cameraRig.AppliedVerticalFovDeg:F2}°";

            double cm360 = lookController.CurrentCmPer360;
            double in360 = SensMath.InchesPer360(_settings.Sensitivity, _activeProfile.YawDegPerCount, _settings.Dpi);
            double counts360 = lookController.CurrentCountsPer360;
            double degPerCount = SensMath.DegreesPerCount(_settings.Sensitivity, _activeProfile.YawDegPerCount);

            double valEq = SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, SensMath.ValorantYawDegPerCount);
            double cs2Eq = SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, SensMath.Cs2YawDegPerCount);
            double dlEq = SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, SensMath.DeadlockYawDegPerCount);

            _sensReadoutLabel.text =
                $"Camera: {(cameraRig.IsThirdPerson ? "Third-Person Shoulder (Deadlock)" : "First-Person (Tactical)")}\n" +
                $"Yaw Constant: {_activeProfile.YawDegPerCount:F3}°/count   |   Turn/Count: {degPerCount:F5}°\n" +
                $"360° Distance: {cm360:F2} cm  ({in360:F2} in)   |   {counts360:F1} counts\n" +
                $"1:1 Equivalents  →  VAL: {valEq:F4}   |   CS2: {cs2Eq:F4}   |   DL: {dlEq:F4}";

            foreach (var kv in _gameButtons)
            {
                StyleSelectableButton(kv.Value, string.Equals(kv.Key, _activeProfile.Id, StringComparison.OrdinalIgnoreCase));
            }
            HighlightActiveDrillButton();

            _suppressUiEvents = false;
        }

        private void HighlightActiveDrillButton()
        {
            if (drillManager == null) return;
            foreach (var kv in _drillButtons)
            {
                StyleSelectableButton(kv.Value, kv.Key == drillManager.ActiveDrill);
            }
        }

        #region UI Toolkit Construction

        private void BuildUi()
        {
            if (uiDocument == null)
            {
                Debug.LogError("[RangeHudController] Missing UIDocument reference.");
                return;
            }

            if (uiDocument.panelSettings == null)
            {
                if (fallbackPanelSettings != null)
                {
                    uiDocument.panelSettings = fallbackPanelSettings;
                }
                else
                {
                    var runtimePs = ScriptableObject.CreateInstance<PanelSettings>();
                    runtimePs.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    runtimePs.referenceResolution = new Vector2Int(1920, 1080);
                    runtimePs.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    runtimePs.match = 0.5f;
                    runtimePs.sortingOrder = 10;
                    uiDocument.panelSettings = runtimePs;
                    Debug.LogWarning("[RangeHudController] UIDocument had no PanelSettings; created a runtime fallback.");
                }
            }

            VisualElement root = uiDocument.rootVisualElement;
            if (root == null)
            {
                Debug.LogError("[RangeHudController] UIDocument.rootVisualElement is still null.");
                return;
            }
            root.Clear();
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);
            root.pickingMode = PickingMode.Ignore;

            // 1. Center Crosshair
            _mainCrosshair = new CrosshairRenderer("main-crosshair");
            root.Add(_mainCrosshair.Root);

            // 2. Top-Center Drill HUD Pill
            var topBar = new VisualElement { name = "hud-topbar", pickingMode = PickingMode.Ignore };
            topBar.style.position = Position.Absolute;
            topBar.style.top = 14;
            topBar.style.alignSelf = Align.Center;
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 0.82f);
            topBar.style.paddingLeft = 18;
            topBar.style.paddingRight = 18;
            topBar.style.paddingTop = 8;
            topBar.style.paddingBottom = 8;
            SetRadius(topBar, 8);
            SetBorder(topBar, 1, new Color(0.18f, 0.85f, 0.95f, 0.35f));

            _hudDrillLabel = MakeHudChip("GRIDSHOT", new Color(0f, 0.9f, 1f), 13, FontStyle.Bold);
            _hudTimerLabel = MakeHudChip("60.0s", Color.white, 15, FontStyle.Bold);
            _hudScoreLabel = MakeHudChip("SCORE 0", new Color(0.95f, 0.85f, 0.35f), 13, FontStyle.Bold);
            _hudAccLabel = MakeHudChip("ACC 100%", new Color(0.45f, 1f, 0.65f), 13, FontStyle.Bold);
            _hudHitsLabel = MakeHudChip("HITS 0", new Color(0.85f, 0.9f, 0.96f), 13, FontStyle.Normal);

            topBar.Add(_hudDrillLabel);
            topBar.Add(_hudTimerLabel);
            topBar.Add(_hudScoreLabel);
            topBar.Add(_hudAccLabel);
            topBar.Add(_hudHitsLabel);
            root.Add(topBar);

            // 3. Top-Right Telemetry Box
            _hudTelemetryLabel = new Label("FPS") { pickingMode = PickingMode.Ignore };
            _hudTelemetryLabel.style.position = Position.Absolute;
            _hudTelemetryLabel.style.top = 14;
            _hudTelemetryLabel.style.right = 16;
            _hudTelemetryLabel.style.color = new Color(0.82f, 0.88f, 0.95f, 0.92f);
            _hudTelemetryLabel.style.fontSize = 11;
            _hudTelemetryLabel.style.unityTextAlign = TextAnchor.UpperRight;
            _hudTelemetryLabel.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.72f);
            _hudTelemetryLabel.style.paddingLeft = 10;
            _hudTelemetryLabel.style.paddingRight = 10;
            _hudTelemetryLabel.style.paddingTop = 6;
            _hudTelemetryLabel.style.paddingBottom = 6;
            SetRadius(_hudTelemetryLabel, 6);
            root.Add(_hudTelemetryLabel);

            // 3B. Valorant-Style Shooting Error Graph (top-right, directly below telemetry)
            _shootingErrorBox = new VisualElement { name = "hud-shooting-error", pickingMode = PickingMode.Ignore };
            _shootingErrorBox.style.position = Position.Absolute;
            _shootingErrorBox.style.top = 74;
            _shootingErrorBox.style.right = 16;
            _shootingErrorBox.style.width = 236;
            _shootingErrorBox.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.80f);
            _shootingErrorBox.style.paddingLeft = 10;
            _shootingErrorBox.style.paddingRight = 10;
            _shootingErrorBox.style.paddingTop = 6;
            _shootingErrorBox.style.paddingBottom = 6;
            SetRadius(_shootingErrorBox, 6);
            SetBorder(_shootingErrorBox, 1, new Color(1f, 1f, 1f, 0.14f));

            _shootingErrorHeader = MakeBodyLabel("SHOOTING ERROR  (Blue=Gun  Orange=Move)", new Color(0.84f, 0.9f, 0.96f), 10f);
            _shootingErrorHeader.pickingMode = PickingMode.Ignore;
            _shootingErrorHeader.style.marginBottom = 4;
            _shootingErrorBox.Add(_shootingErrorHeader);

            var graphRow = new VisualElement { pickingMode = PickingMode.Ignore };
            graphRow.style.flexDirection = FlexDirection.Row;
            graphRow.style.alignItems = Align.FlexEnd;
            graphRow.style.justifyContent = Justify.SpaceBetween;
            graphRow.style.height = 44;
            graphRow.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.85f);
            graphRow.style.paddingLeft = 4;
            graphRow.style.paddingRight = 4;
            graphRow.style.paddingBottom = 2;
            SetRadius(graphRow, 4);

            for (int i = 0; i < DrillStats.ErrorHistoryCapacity; i++)
            {
                var barCol = new VisualElement { pickingMode = PickingMode.Ignore };
                barCol.style.width = 10;
                barCol.style.height = 42;
                barCol.style.flexDirection = FlexDirection.Column;
                barCol.style.justifyContent = Justify.FlexEnd;

                var moveSeg = new VisualElement { pickingMode = PickingMode.Ignore };
                moveSeg.style.width = Length.Percent(100);
                moveSeg.style.height = 0;
                moveSeg.style.backgroundColor = new Color(1f, 0.55f, 0.12f, 0.95f);

                var baseSeg = new VisualElement { pickingMode = PickingMode.Ignore };
                baseSeg.style.width = Length.Percent(100);
                baseSeg.style.height = 0;
                baseSeg.style.backgroundColor = new Color(0.22f, 0.72f, 1f, 0.95f);

                barCol.Add(moveSeg);
                barCol.Add(baseSeg);
                graphRow.Add(barCol);

                _errMoveBars[i] = moveSeg;
                _errBaseBars[i] = baseSeg;
            }
            _shootingErrorBox.Add(graphRow);

            _shootingErrorStats = MakeBodyLabel("Move Err Shots: 0%   |   Avg CS: --", new Color(0.75f, 0.84f, 0.92f), 10f);
            _shootingErrorStats.pickingMode = PickingMode.Ignore;
            _shootingErrorStats.style.marginTop = 4;
            _shootingErrorBox.Add(_shootingErrorStats);
            root.Add(_shootingErrorBox);

            // 3C. Upgraded Tactical Bi-Directional Strafe & Counter-Strafe Meter (bottom-center)
            _movementStrip = new VisualElement { name = "hud-movement-strip", pickingMode = PickingMode.Ignore };
            _movementStrip.style.position = Position.Absolute;
            _movementStrip.style.bottom = 42;
            _movementStrip.style.alignSelf = Align.Center;
            _movementStrip.style.flexDirection = FlexDirection.Column;
            _movementStrip.style.alignItems = Align.Center;
            _movementStrip.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.82f);
            _movementStrip.style.paddingLeft = 14;
            _movementStrip.style.paddingRight = 14;
            _movementStrip.style.paddingTop = 6;
            _movementStrip.style.paddingBottom = 6;
            SetRadius(_movementStrip, 8);
            SetBorder(_movementStrip, 1, new Color(1f, 1f, 1f, 0.14f));

            // Row 1: [A] <===| DEADZONE |===> [D]
            var gaugeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            gaugeRow.style.flexDirection = FlexDirection.Row;
            gaugeRow.style.alignItems = Align.Center;
            gaugeRow.style.marginBottom = 5;

            _keyALabel = MakeKeyCap("A");
            _keyDLabel = MakeKeyCap("D");

            var barBg = new VisualElement { pickingMode = PickingMode.Ignore };
            barBg.style.width = 240;
            barBg.style.height = 12;
            barBg.style.backgroundColor = new Color(0.11f, 0.14f, 0.19f, 1f);
            barBg.style.marginLeft = 8;
            barBg.style.marginRight = 8;
            barBg.style.overflow = Overflow.Hidden;
            SetRadius(barBg, 4);

            // Accurate deadzone band centered inside the gauge
            _deadzoneBand = new VisualElement { pickingMode = PickingMode.Ignore };
            _deadzoneBand.style.position = Position.Absolute;
            _deadzoneBand.style.top = 0;
            _deadzoneBand.style.bottom = 0;
            _deadzoneBand.style.left = Length.Percent(36);
            _deadzoneBand.style.width = Length.Percent(28);
            _deadzoneBand.style.backgroundColor = new Color(0.16f, 0.62f, 0.34f, 0.25f);
            _deadzoneBand.style.borderLeftWidth = 1;
            _deadzoneBand.style.borderRightWidth = 1;
            _deadzoneBand.style.borderLeftColor = new Color(0.4f, 1f, 0.65f, 0.7f);
            _deadzoneBand.style.borderRightColor = new Color(0.4f, 1f, 0.65f, 0.7f);
            barBg.Add(_deadzoneBand);

            // Bi-directional velocity bars extending from center
            _strafeFillLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            _strafeFillLeft.style.position = Position.Absolute;
            _strafeFillLeft.style.top = 2;
            _strafeFillLeft.style.bottom = 2;
            _strafeFillLeft.style.left = Length.Percent(50);
            _strafeFillLeft.style.width = Length.Percent(0);
            barBg.Add(_strafeFillLeft);

            _strafeFillRight = new VisualElement { pickingMode = PickingMode.Ignore };
            _strafeFillRight.style.position = Position.Absolute;
            _strafeFillRight.style.top = 2;
            _strafeFillRight.style.bottom = 2;
            _strafeFillRight.style.left = Length.Percent(50);
            _strafeFillRight.style.width = Length.Percent(0);
            barBg.Add(_strafeFillRight);

            // Center 0-velocity hairline tick
            var centerTick = new VisualElement { pickingMode = PickingMode.Ignore };
            centerTick.style.position = Position.Absolute;
            centerTick.style.left = Length.Percent(50);
            centerTick.style.top = 0;
            centerTick.style.bottom = 0;
            centerTick.style.width = 1;
            centerTick.style.backgroundColor = new Color(1f, 1f, 1f, 0.65f);
            barBg.Add(centerTick);

            gaugeRow.Add(_keyALabel);
            gaugeRow.Add(barBg);
            gaugeRow.Add(_keyDLabel);
            _movementStrip.Add(gaugeRow);

            // Row 2: State/Grade + Speed + Clean Stops & Avg CS
            var infoRow = new VisualElement { pickingMode = PickingMode.Ignore };
            infoRow.style.flexDirection = FlexDirection.Row;
            infoRow.style.alignItems = Align.Center;

            _moveStateBadge = MakeHudChip("ACCURATE", new Color(0.28f, 0.95f, 0.52f), 11f, FontStyle.Bold);
            _moveStateBadge.style.minWidth = 112;
            _moveSpeedLabel = MakeHudChip("VANDAL  •  0.00 m/s", new Color(0.84f, 0.90f, 0.96f), 10.5f, FontStyle.Normal);
            _moveCsLabel = MakeHudChip("CLEAN 100%  •  AVG CS --", new Color(0.55f, 0.92f, 1f), 10.5f, FontStyle.Bold);

            infoRow.Add(_moveStateBadge);
            infoRow.Add(_moveSpeedLabel);
            infoRow.Add(_moveCsLabel);
            _movementStrip.Add(infoRow);
            root.Add(_movementStrip);

            // 4. Bottom Keybind Hint
            var hint = new Label("[WASD] Move  [SHIFT] Walk/Dash  [CTRL] Crouch/Slide  [SPACE] Jump   |   [TAB/M] Menu   [R] Restart   [F1] 360° Cal")
            {
                pickingMode = PickingMode.Ignore
            };
            hint.style.position = Position.Absolute;
            hint.style.bottom = 14;
            hint.style.alignSelf = Align.Center;
            hint.style.fontSize = 12;
            hint.style.color = new Color(0.75f, 0.82f, 0.9f, 0.85f);
            hint.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.65f);
            hint.style.paddingLeft = 14;
            hint.style.paddingRight = 14;
            hint.style.paddingTop = 5;
            hint.style.paddingBottom = 5;
            SetRadius(hint, 6);
            root.Add(hint);

            // 5. Click-to-Lock Banner + clickable Settings button (helpful in Unity Editor when ESC unlocks cursor)
            _clickToLockBanner = new VisualElement();
            _clickToLockBanner.style.position = Position.Absolute;
            _clickToLockBanner.style.bottom = 108;
            _clickToLockBanner.style.alignSelf = Align.Center;
            _clickToLockBanner.style.flexDirection = FlexDirection.Row;
            _clickToLockBanner.style.alignItems = Align.Center;
            _clickToLockBanner.style.backgroundColor = new Color(0f, 0.42f, 0.56f, 0.94f);
            _clickToLockBanner.style.paddingLeft = 16;
            _clickToLockBanner.style.paddingRight = 10;
            _clickToLockBanner.style.paddingTop = 6;
            _clickToLockBanner.style.paddingBottom = 6;
            SetRadius(_clickToLockBanner, 6);
            var lockTxt = new Label("CLICK ARENA TO LOCK MOUSE  •  PRESS TAB OR M FOR MENU") { pickingMode = PickingMode.Ignore };
            lockTxt.style.color = Color.white;
            lockTxt.style.fontSize = 12;
            lockTxt.style.unityFontStyleAndWeight = FontStyle.Bold;
            var quickMenuBtn = MakeButton("Open Menu", () => SetMenuOpen(true), accent: true);
            quickMenuBtn.style.marginLeft = 12;
            quickMenuBtn.style.height = 24;
            _clickToLockBanner.Add(lockTxt);
            _clickToLockBanner.Add(quickMenuBtn);
            _clickToLockBanner.style.display = DisplayStyle.None;
            root.Add(_clickToLockBanner);

            // 6. Calibration 360 Live Overlay
            _calibrationPanel = new VisualElement { pickingMode = PickingMode.Ignore };
            _calibrationPanel.style.position = Position.Absolute;
            _calibrationPanel.style.top = 74;
            _calibrationPanel.style.alignSelf = Align.Center;
            _calibrationPanel.style.backgroundColor = new Color(0.05f, 0.09f, 0.08f, 0.88f);
            _calibrationPanel.style.paddingLeft = 18;
            _calibrationPanel.style.paddingRight = 18;
            _calibrationPanel.style.paddingTop = 10;
            _calibrationPanel.style.paddingBottom = 10;
            SetRadius(_calibrationPanel, 8);
            SetBorder(_calibrationPanel, 1, new Color(0f, 1f, 0.45f, 0.55f));

            _calCountsLabel = MakeBodyLabel("", Color.white, 13);
            _calDegreesLabel = MakeBodyLabel("", new Color(0.6f, 1f, 0.78f), 13);
            _calErrorLabel = MakeBodyLabel("", new Color(1f, 0.9f, 0.4f), 13);
            _calAutoStatusLabel = MakeBodyLabel("", new Color(0.8f, 0.88f, 0.92f), 12);
            _calibrationPanel.Add(_calCountsLabel);
            _calibrationPanel.Add(_calDegreesLabel);
            _calibrationPanel.Add(_calErrorLabel);
            _calibrationPanel.Add(_calAutoStatusLabel);
            _calibrationPanel.style.display = DisplayStyle.None;
            root.Add(_calibrationPanel);

            // 7. Round Complete Results Modal
            _resultsPanel = new VisualElement();
            _resultsPanel.style.position = Position.Absolute;
            _resultsPanel.style.alignSelf = Align.Center;
            _resultsPanel.style.top = Length.Percent(28);
            _resultsPanel.style.width = 460;
            _resultsPanel.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.96f);
            _resultsPanel.style.paddingLeft = 24;
            _resultsPanel.style.paddingRight = 24;
            _resultsPanel.style.paddingTop = 20;
            _resultsPanel.style.paddingBottom = 20;
            SetRadius(_resultsPanel, 10);
            SetBorder(_resultsPanel, 1, new Color(0f, 0.85f, 1f, 0.65f));

            _resultsTitle = MakeBodyLabel("ROUND COMPLETE", new Color(0f, 0.9f, 1f), 18);
            _resultsTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _resultsTitle.style.marginBottom = 10;
            _resultsBody = MakeBodyLabel("", Color.white, 14);
            _resultsBody.style.marginBottom = 16;

            var resBtnRow = new VisualElement();
            resBtnRow.style.flexDirection = FlexDirection.Row;
            var resRestart = MakeButton("Restart Drill", () =>
            {
                _resultsPanel.style.display = DisplayStyle.None;
                if (drillManager != null) drillManager.RestartActiveDrill();
                SetMenuOpen(false);
            }, accent: true);
            var resMenu = MakeButton("Open Settings (TAB)", () =>
            {
                _resultsPanel.style.display = DisplayStyle.None;
                SetMenuOpen(true);
            });
            resMenu.style.marginLeft = 10;
            resBtnRow.Add(resRestart);
            resBtnRow.Add(resMenu);

            _resultsPanel.Add(_resultsTitle);
            _resultsPanel.Add(_resultsBody);
            _resultsPanel.Add(resBtnRow);
            _resultsPanel.style.display = DisplayStyle.None;
            root.Add(_resultsPanel);

            // 8. Main TAB Settings / Crosshair / Drill Overlay
            BuildMenuOverlay(root);
        }

        private void BuildMenuOverlay(VisualElement root)
        {
            _menuOverlay = new VisualElement { name = "menu-overlay" };
            _menuOverlay.style.position = Position.Absolute;
            _menuOverlay.style.left = 0;
            _menuOverlay.style.top = 0;
            _menuOverlay.style.right = 0;
            _menuOverlay.style.bottom = 0;
            _menuOverlay.style.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 0.88f);
            _menuOverlay.style.alignItems = Align.Center;
            _menuOverlay.style.justifyContent = Justify.Center;

            var card = new VisualElement();
            card.style.width = 1080;
            card.style.maxWidth = Length.Percent(95);
            card.style.height = 650;
            card.style.maxHeight = Length.Percent(90);
            card.style.backgroundColor = new Color(0.07f, 0.09f, 0.13f, 0.98f);
            card.style.paddingLeft = 22;
            card.style.paddingRight = 22;
            card.style.paddingTop = 18;
            card.style.paddingBottom = 18;
            card.style.flexDirection = FlexDirection.Column;
            SetRadius(card, 12);
            SetBorder(card, 1, new Color(0.2f, 0.8f, 1f, 0.35f));

            // Header
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 14;

            var title = MakeBodyLabel("AIM_LOCK  —  M2 MOVEMENT & ACCURACY RANGE", new Color(0f, 0.9f, 1f), 19);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;

            var headerBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var resumeBtn = MakeButton("Resume & Lock Mouse (TAB)", () => SetMenuOpen(false), accent: true);
            var quitBtn = MakeButton("Quit", () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
            quitBtn.style.marginLeft = 8;
            quitBtn.style.backgroundColor = new Color(0.45f, 0.14f, 0.16f, 1f);
            headerBtns.Add(resumeBtn);
            headerBtns.Add(quitBtn);

            header.Add(title);
            header.Add(headerBtns);
            card.Add(header);

            // 3-Column Body
            var columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexGrow = 1;
            columns.style.overflow = Overflow.Hidden;

            // --- COLUMN 1: GAME & 1:1 SENSITIVITY ---
            var col1 = MakeColumn("1. GAME PROFILE & 1:1 SENS", 355);
            var gameRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            _gameButtons.Clear();
            AddGameProfileButton(gameRow, "valorant", "Valorant (FP)");
            AddGameProfileButton(gameRow, "cs2", "CS2 (FP)");
            AddGameProfileButton(gameRow, "deadlock", "Deadlock (TP)");
            col1.Add(gameRow);

            _preserveCmToggle = new Toggle("Match cm/360 when switching games (1:1)")
            {
                value = _settings.PreserveCm360OnGameSwitch
            };
            _preserveCmToggle.style.color = new Color(0.85f, 0.92f, 0.98f);
            _preserveCmToggle.style.fontSize = 12;
            _preserveCmToggle.style.marginBottom = 10;
            _preserveCmToggle.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                _settings.PreserveCm360OnGameSwitch = evt.newValue;
                UserSettingsStore.Save(_settings);
            });
            col1.Add(_preserveCmToggle);

            // Sens input
            col1.Add(MakeFieldLabel("In-Game Sensitivity (exact value from your game)"));
            _sensField = MakeTextField(_settings.Sensitivity.ToString("0.####", CultureInfo.InvariantCulture));
            _sensField.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                if (double.TryParse(evt.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) && val > 0.0001 && val <= 50.0)
                {
                    _settings.Sensitivity = val;
                    ApplyProfileAndSettings(save: true);
                }
            });
            col1.Add(_sensField);

            // DPI input + quick chips
            col1.Add(MakeFieldLabel("Mouse DPI"));
            _dpiField = MakeTextField(_settings.Dpi.ToString("0", CultureInfo.InvariantCulture));
            _dpiField.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                if (double.TryParse(evt.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) && val >= 50.0 && val <= 32000.0)
                {
                    _settings.Dpi = val;
                    ApplyProfileAndSettings(save: true);
                }
            });
            col1.Add(_dpiField);

            var dpiChips = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            foreach (int d in new[] { 400, 800, 1600, 3200 })
            {
                int captured = d;
                var b = MakeButton($"{d}", () =>
                {
                    _settings.Dpi = captured;
                    ApplyProfileAndSettings(save: true);
                });
                b.style.marginRight = 6;
                b.style.paddingLeft = 10;
                b.style.paddingRight = 10;
                dpiChips.Add(b);
            }
            col1.Add(dpiChips);

            // Deadlock FOV Slider
            _deadlockFovLabel = MakeFieldLabel("FOV");
            col1.Add(_deadlockFovLabel);
            _deadlockFovSlider = new Slider(70f, 110f) { value = (float)_settings.DeadlockHFovDeg };
            _deadlockFovSlider.style.marginBottom = 10;
            _deadlockFovSlider.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                _settings.DeadlockHFovDeg = Math.Round(evt.newValue, 1);
                ApplyProfileAndSettings(save: true);
            });
            col1.Add(_deadlockFovSlider);

            // Live readout box
            _sensReadoutLabel = MakeBodyLabel("", new Color(0.78f, 0.92f, 1f), 11.5f);
            _sensReadoutLabel.style.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.95f);
            _sensReadoutLabel.style.paddingLeft = 10;
            _sensReadoutLabel.style.paddingRight = 10;
            _sensReadoutLabel.style.paddingTop = 8;
            _sensReadoutLabel.style.paddingBottom = 8;
            _sensReadoutLabel.style.whiteSpace = WhiteSpace.Normal;
            SetRadius(_sensReadoutLabel, 6);
            col1.Add(_sensReadoutLabel);

            // M2 Movement / Viewmodel / Graph toggles
            _allowMoveToggle = MakeToggle("Enable WASD Movement & Inaccuracy", _settings.AllowMovement, v =>
            {
                _settings.AllowMovement = v;
                ApplyProfileAndSettings(save: true);
            });
            _allowMoveToggle.style.marginTop = 8;
            _showViewmodelToggle = MakeToggle("Show Gun Viewmodel (Vandal / AK / Carbine)", _settings.ShowViewmodel, v =>
            {
                _settings.ShowViewmodel = v;
                ApplyProfileAndSettings(save: true);
            });
            _showTracersToggle = MakeToggle("Minimal Bullet Tracers", _settings.ShowBulletTracers, v =>
            {
                _settings.ShowBulletTracers = v;
                ApplyProfileAndSettings(save: true);
            });
            _showErrorGraphToggle = MakeToggle("Show Shooting Error Graph", _settings.ShowShootingErrorGraph, v =>
            {
                _settings.ShowShootingErrorGraph = v;
                ApplyProfileAndSettings(save: true);
            });
            col1.Add(_allowMoveToggle);
            col1.Add(_showViewmodelToggle);
            col1.Add(_showTracersToggle);
            col1.Add(_showErrorGraphToggle);

            columns.Add(col1);

            // --- COLUMN 2: AIM LAB DRILLS ---
            var col2 = MakeColumn("2. AIM DRILLS & CALIBRATION", 315);
            col2.style.marginLeft = 12;
            _drillButtons.Clear();

            var drillScroll = new ScrollView(ScrollViewMode.Vertical);
            drillScroll.style.flexGrow = 1;
            foreach (AimDrillType drill in Enum.GetValues(typeof(AimDrillType)))
            {
                AimDrillType captured = drill;
                var btn = MakeButton(AimDrillMeta.GetDisplayName(drill), () =>
                {
                    SelectDrill(captured);
                    SetMenuOpen(false);
                });
                btn.style.marginBottom = 3;
                btn.style.unityTextAlign = TextAnchor.MiddleLeft;
                _drillButtons[drill] = btn;
                drillScroll.Add(btn);

                var desc = MakeBodyLabel(AimDrillMeta.GetDescription(drill), new Color(0.62f, 0.7f, 0.8f), 10f);
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginBottom = 7;
                drillScroll.Add(desc);
            }
            col2.Add(drillScroll);

            col2.Add(MakeFieldLabel("Round Timer"));
            var timerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            timerRow.Add(MakeSmallTimerButton("30s", 30f, false));
            timerRow.Add(MakeSmallTimerButton("60s", 60f, false));
            timerRow.Add(MakeSmallTimerButton("Freeplay", 60f, true));
            col2.Add(timerRow);

            var autoCalBtn = MakeButton("Run Auto-360° Math Proof", () =>
            {
                SelectDrill(AimDrillType.Calibration360);
                SetMenuOpen(false);
                calibrationController?.StartAuto360Test(0.6f);
            }, accent: true);
            col2.Add(autoCalBtn);

            columns.Add(col2);

            // --- COLUMN 3: PRO CROSSHAIR ARMORY ---
            var col3 = MakeColumn("3. PRO CROSSHAIR PRESETS", 345);
            col3.style.marginLeft = 12;

            // Live dark preview box
            var previewBox = new VisualElement();
            previewBox.style.height = 82;
            previewBox.style.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);
            previewBox.style.marginBottom = 8;
            previewBox.style.overflow = Overflow.Hidden;
            SetRadius(previewBox, 6);
            SetBorder(previewBox, 1, new Color(1f, 1f, 1f, 0.12f));
            _previewCrosshair = new CrosshairRenderer("preview-crosshair");
            previewBox.Add(_previewCrosshair.Root);
            col3.Add(previewBox);

            _crosshairInfoLabel = MakeBodyLabel("", new Color(0.8f, 0.88f, 0.95f), 11f);
            _crosshairInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            _crosshairInfoLabel.style.marginBottom = 8;
            col3.Add(_crosshairInfoLabel);

            // Filter bar
            var filterRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            _filterButtons.Clear();
            AddCrosshairFilterButton(filterRow, "all", "All");
            AddCrosshairFilterButton(filterRow, "valorant", "VAL");
            AddCrosshairFilterButton(filterRow, "cs2", "CS2");
            AddCrosshairFilterButton(filterRow, "deadlock", "DL");
            col3.Add(filterRow);

            _crosshairList = new ScrollView(ScrollViewMode.Vertical);
            _crosshairList.style.flexGrow = 1;
            col3.Add(_crosshairList);

            var customNote = MakeBodyLabel("Custom crosshair builder sliders coming in a later milestone.", new Color(0.55f, 0.62f, 0.72f), 10.5f);
            customNote.style.marginTop = 6;
            col3.Add(customNote);

            columns.Add(col3);
            card.Add(columns);
            _menuOverlay.Add(card);
            root.Add(_menuOverlay);

            RebuildCrosshairButtons();
        }

        private void AddGameProfileButton(VisualElement parent, string id, string label)
        {
            var btn = MakeButton(label, () => SwitchGameProfile(id));
            btn.style.flexGrow = 1;
            btn.style.marginRight = 5;
            btn.style.paddingLeft = 6;
            btn.style.paddingRight = 6;
            _gameButtons[id] = btn;
            parent.Add(btn);
        }

        private void AddCrosshairFilterButton(VisualElement parent, string filterKey, string label)
        {
            var btn = MakeButton(label, () =>
            {
                _crosshairFilter = filterKey;
                RebuildCrosshairButtons();
            });
            btn.style.flexGrow = 1;
            btn.style.marginRight = 4;
            _filterButtons[filterKey] = btn;
            parent.Add(btn);
        }

        private Button MakeSmallTimerButton(string label, float seconds, bool freeplay)
        {
            var btn = MakeButton(label, () =>
            {
                _settings.RoundDurationSec = seconds;
                _settings.FreeplayMode = freeplay;
                UserSettingsStore.Save(_settings);
                if (drillManager != null)
                {
                    drillManager.StartDrill(drillManager.ActiveDrill, seconds, freeplay);
                }
            });
            btn.style.marginRight = 6;
            btn.style.flexGrow = 1;
            return btn;
        }

        private void RebuildCrosshairButtons()
        {
            if (_crosshairList == null || _crosshairs == null) return;

            foreach (var kv in _filterButtons)
            {
                StyleSelectableButton(kv.Value, kv.Key == _crosshairFilter);
            }

            _crosshairList.Clear();
            for (int i = 0; i < _crosshairs.Count; i++)
            {
                CrosshairPreset p = _crosshairs[i];
                if (_crosshairFilter != "all" && !string.Equals(p.Game, _crosshairFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                CrosshairPreset captured = p;
                string tag = p.Game.ToUpperInvariant();
                var btn = MakeButton($"[{tag}]  {p.Name}", () => ApplyCrosshair(captured, save: true));
                btn.style.marginBottom = 5;
                btn.style.unityTextAlign = TextAnchor.MiddleLeft;
                StyleSelectableButton(btn, _activeCrosshair != null && _activeCrosshair.Id == p.Id);
                _crosshairList.Add(btn);
            }
        }

        private static VisualElement MakeColumn(string heading, float width)
        {
            var col = new VisualElement();
            col.style.width = width;
            col.style.backgroundColor = new Color(0.09f, 0.12f, 0.17f, 0.72f);
            col.style.paddingLeft = 12;
            col.style.paddingRight = 12;
            col.style.paddingTop = 10;
            col.style.paddingBottom = 10;
            col.style.flexDirection = FlexDirection.Column;
            SetRadius(col, 8);

            var h = MakeBodyLabel(heading, new Color(0f, 0.85f, 1f), 12);
            h.style.unityFontStyleAndWeight = FontStyle.Bold;
            h.style.marginBottom = 10;
            col.Add(h);
            return col;
        }

        private static Label MakeKeyCap(string keyText)
        {
            var l = new Label(keyText) { pickingMode = PickingMode.Ignore };
            l.style.width = 20;
            l.style.height = 18;
            l.style.fontSize = 10.5f;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.color = new Color(0.65f, 0.72f, 0.80f);
            l.style.backgroundColor = new Color(0.11f, 0.14f, 0.19f, 1f);
            SetRadius(l, 3);
            SetBorder(l, 1, new Color(1f, 1f, 1f, 0.14f));
            return l;
        }

        private static void StyleKeyCap(Label keyCap, bool pressed)
        {
            if (keyCap == null) return;
            keyCap.style.backgroundColor = pressed
                ? new Color(0f, 0.62f, 0.78f, 1f)
                : new Color(0.11f, 0.14f, 0.19f, 1f);
            keyCap.style.color = pressed ? Color.white : new Color(0.65f, 0.72f, 0.80f);
            SetBorder(keyCap, 1, pressed ? new Color(0.25f, 0.95f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.14f));
        }

        private static Label MakeHudChip(string text, Color color, float size, FontStyle style)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.color = color;
            l.style.fontSize = size;
            l.style.unityFontStyleAndWeight = style;
            l.style.marginLeft = 10;
            l.style.marginRight = 10;
            return l;
        }

        private static Label MakeBodyLabel(string text, Color color, float size)
        {
            var l = new Label(text);
            l.style.color = color;
            l.style.fontSize = size;
            return l;
        }

        private static Label MakeFieldLabel(string text)
        {
            var l = new Label(text);
            l.style.color = new Color(0.75f, 0.82f, 0.9f);
            l.style.fontSize = 11.5f;
            l.style.marginBottom = 3;
            return l;
        }

        private Toggle MakeToggle(string label, bool initial, Action<bool> onChanged)
        {
            var t = new Toggle(label) { value = initial };
            t.style.color = new Color(0.85f, 0.92f, 0.98f);
            t.style.fontSize = 11.5f;
            t.style.marginBottom = 4;
            t.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                onChanged?.Invoke(evt.newValue);
            });
            return t;
        }

        private static TextField MakeTextField(string initial)
        {
            var tf = new TextField { value = initial };
            tf.style.marginBottom = 8;
            tf.style.color = Color.white;
            var inputEl = tf.Q("unity-text-input");
            if (inputEl != null)
            {
                inputEl.style.backgroundColor = new Color(0.12f, 0.16f, 0.22f, 1f);
                inputEl.style.color = Color.white;
                inputEl.style.paddingLeft = 6;
                inputEl.style.paddingRight = 6;
                SetRadius(inputEl, 4);
                SetBorder(inputEl, 1, new Color(0.25f, 0.75f, 0.95f, 0.4f));
            }
            return tf;
        }

        private static Button MakeButton(string text, Action onClick, bool accent = false)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.height = 30;
            btn.style.fontSize = 12;
            btn.style.color = Color.white;
            btn.style.backgroundColor = accent
                ? new Color(0f, 0.56f, 0.72f, 1f)
                : new Color(0.15f, 0.19f, 0.26f, 1f);
            SetRadius(btn, 5);
            SetBorder(btn, 1, accent ? new Color(0.15f, 0.9f, 1f, 0.85f) : new Color(1f, 1f, 1f, 0.12f));
            return btn;
        }

        private static void StyleSelectableButton(Button btn, bool selected)
        {
            btn.style.backgroundColor = selected
                ? new Color(0f, 0.55f, 0.72f, 1f)
                : new Color(0.15f, 0.19f, 0.26f, 1f);
            SetBorder(btn, 1, selected ? new Color(0.2f, 0.95f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.12f));
        }

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r;
            el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r;
            el.style.borderBottomRightRadius = r;
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        #endregion
    }
}
