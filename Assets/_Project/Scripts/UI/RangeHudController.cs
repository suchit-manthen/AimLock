using System;
using System.Collections.Generic;
using System.Globalization;
using AimLock.Bots;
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
    /// Redesigned M3 Playlist Home Dashboard & Gameplay HUD built with Unity UI Toolkit:
    /// - 4 calm top tabs: PLAY | CROSSHAIRS | SENSITIVITY | SETTINGS
    /// - Visual playlist cards grouped into Tactical Peek Drills (M3) & Core Aim Drills (M1/M2)
    /// - Clean gameplay HUD with crisp crosshair (no hit rings), Shooting Error Graph, bi-directional Strafe Meter, and subtle Peek feedback toast
    /// </summary>
    public sealed class RangeHudController : MonoBehaviour
    {
        private enum MenuTab { Play, Crosshairs, Sensitivity, Settings }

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
        private MenuTab _activeTab = MenuTab.Play;
        private AimDrillType _selectedPlaylistDrill = AimDrillType.CornerPeekMixed;

        // Live Crosshair
        private CrosshairRenderer _mainCrosshair;
        private CrosshairRenderer _previewCrosshair;

        // Live Gameplay HUD
        private Label _hudDrillLabel;
        private Label _hudTimerLabel;
        private Label _hudScoreLabel;
        private Label _hudAccLabel;
        private Label _hudHitsLabel;
        private Label _hudTelemetryLabel;
        private VisualElement _clickToLockBanner;
        private Label _peekToastLabel;
        private float _peekToastTimer;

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

        // Menu Overlay + 4 Tabs
        private VisualElement _menuOverlay;
        private Label _headerProfilePill;
        private readonly Dictionary<MenuTab, Button> _navButtons = new Dictionary<MenuTab, Button>();
        private readonly Dictionary<MenuTab, VisualElement> _tabPanes = new Dictionary<MenuTab, VisualElement>();

        // PLAY Tab
        private readonly Dictionary<string, Button> _playGameChips = new Dictionary<string, Button>();
        private readonly Dictionary<AimDrillType, VisualElement> _playlistCards = new Dictionary<AimDrillType, VisualElement>();
        private readonly Dictionary<int, Button> _laneButtons = new Dictionary<int, Button>();
        private readonly Dictionary<int, Button> _diffButtons = new Dictionary<int, Button>();
        private readonly Dictionary<string, Button> _timerButtons = new Dictionary<string, Button>();
        private VisualElement _heroThumbHost;
        private string _heroThumbGameId;
        private Label _heroMetaLabel;
        private Label _heroTitleLabel;
        private Label _heroDescLabel;
        private Label _selectedSummaryLabel;

        // CROSSHAIRS Tab
        private readonly Dictionary<string, Button> _filterButtons = new Dictionary<string, Button>();
        private Label _crosshairInfoLabel;
        private ScrollView _crosshairList;

        // SENSITIVITY Tab
        private readonly Dictionary<string, Button> _sensGameButtons = new Dictionary<string, Button>();
        private TextField _sensField;
        private TextField _dpiField;
        private Toggle _preserveCmToggle;
        private Slider _deadlockFovSlider;
        private Label _deadlockFovLabel;
        private Label _sensReadoutLabel;

        // SETTINGS Tab
        private Toggle _allowMoveToggle;
        private Toggle _showViewmodelToggle;
        private Toggle _showTracersToggle;
        private Toggle _showErrorGraphToggle;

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
                drillManager.OnRoundFinished += HandleRoundFinished;
                drillManager.OnDrillStateChanged += HandleDrillStateChanged;
                drillManager.OnPeekFeedbackToast += HandlePeekToast;
            }
        }

        private void OnDisable()
        {
            if (rawInput != null) rawInput.OnFocusLost -= HandleFocusLost;
            if (drillManager != null)
            {
                drillManager.OnRoundFinished -= HandleRoundFinished;
                drillManager.OnDrillStateChanged -= HandleDrillStateChanged;
                drillManager.OnPeekFeedbackToast -= HandlePeekToast;
            }
        }

        private void Start()
        {
            _profiles = GameProfileRepository.LoadAll();
            _crosshairs = CrosshairRepository.LoadAll();
            _settings = UserSettingsStore.Load();

            _activeProfile = GameProfileRepository.FindById(_profiles, _settings.ActiveGameId);
            _activeCrosshair = CrosshairRepository.FindById(_crosshairs, _settings.CrosshairPresetId);
            _selectedPlaylistDrill = Enum.IsDefined(typeof(AimDrillType), _settings.ActiveDrillIndex)
                ? (AimDrillType)_settings.ActiveDrillIndex
                : AimDrillType.CornerPeekMixed;

            BuildUi();
            ApplyProfileAndSettings(save: false);
            ApplyCrosshair(_activeCrosshair, save: false);

            if (drillManager != null)
            {
                drillManager.SetPeekOptions(_settings.PeekLaneIndex, (BotDifficulty)Mathf.Clamp(_settings.BotDifficultyIndex, 0, 2));
                drillManager.StartDrill(_selectedPlaylistDrill, _settings.RoundDurationSec, _settings.FreeplayMode);
            }

            // First-time calm entry: open clean Playlist Dashboard right away (user hits START DRILL to lock mouse)
            SetMenuOpen(false);
        }

        private void HandleFocusLost()
        {
            if (!_menuOpen) SetMenuOpen(true);
        }

        private void HandlePeekToast(string message, Color color)
        {
            if (_peekToastLabel == null) return;
            _peekToastLabel.text = message;
            _peekToastLabel.style.color = color;
            _peekToastLabel.style.display = DisplayStyle.Flex;
            _peekToastTimer = 1.05f;
        }

        private void HandleDrillStateChanged()
        {
            if (_resultsPanel != null) _resultsPanel.style.display = DisplayStyle.None;
            if (_peekToastLabel != null) _peekToastLabel.style.display = DisplayStyle.None;
            _peekToastTimer = 0f;
            UpdateCalibrationVisibility();
            RefreshPlaylistSelectionStyles();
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
            else if (s.IsPeekDrill)
            {
                string reactStr = s.ReactionSamples > 0 ? $"{s.AverageReactionMs:F0} ms" : "--";
                string ttkStr = s.TtkSamples > 0 ? $"{s.AverageTtkMs:F0} ms" : "--";
                string flickStr = s.FlickErrorSamples > 0 ? $"{s.AverageFlickErrorDeg:F2}°" : "--";
                _resultsBody.text =
                    $"Score: {s.Score}   |   Kills: {s.TargetsDestroyed}   |   Hits Taken: {s.PlayerDeaths}\n" +
                    $"Accuracy: {s.AccuracyPercent:F1}%   |   Headshot %: {s.HeadshotPercent:F1}%   |   Baited: {s.ShoulderBaits}\n" +
                    $"Avg Reaction (LOS): {reactStr}   |   Avg TTK: {ttkStr}   |   Avg Flick Err: {flickStr}\n" +
                    $"Profile: {_activeProfile.DisplayName} ({_activeProfile.WeaponDisplayName})  |  {lookController.CurrentCmPer360:F2} cm/360";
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
                    $"Avg Counter-Strafe: {csText}";
            }

            _resultsPanel.style.display = DisplayStyle.Flex;
            if (rawInput != null) rawInput.SetGameplayBlocked(true);
        }

        private void Update()
        {
            if (_peekToastTimer > 0f)
            {
                _peekToastTimer -= Time.unscaledDeltaTime;
                if (_peekToastTimer <= 0f && _peekToastLabel != null)
                {
                    _peekToastLabel.style.display = DisplayStyle.None;
                }
            }

            if (rawInput != null)
            {
                if (rawInput.ToggleMenuPressed)
                {
                    SetMenuOpen(!_menuOpen);
                }
                else if (rawInput.CalibrationPressed && drillManager != null)
                {
                    LaunchDrill(AimDrillType.Calibration360);
                }
            }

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
            if (_menuOverlay != null) _menuOverlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (_resultsPanel != null && open) _resultsPanel.style.display = DisplayStyle.None;
            if (_mainCrosshair != null) _mainCrosshair.Root.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            if (_peekToastLabel != null && open) _peekToastLabel.style.display = DisplayStyle.None;

            if (rawInput != null) rawInput.SetGameplayBlocked(open);
            if (drillManager != null) drillManager.SetPaused(open);

            if (open)
            {
                SwitchMenuTab(_activeTab);
                RefreshAllMenuValues();
            }
        }

        private void SwitchMenuTab(MenuTab tab)
        {
            _activeTab = tab;
            foreach (var kv in _navButtons) StyleSelectableButton(kv.Value, kv.Key == tab);
            foreach (var kv in _tabPanes) kv.Value.style.display = kv.Key == tab ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ApplyProfileAndSettings(bool save)
        {
            if (lookController != null) lookController.Configure(_activeProfile, _settings.Sensitivity, _settings.Dpi);
            if (movementController != null)
            {
                movementController.Configure(_activeProfile);
                movementController.MovementEnabled = _settings.AllowMovement && (drillManager == null || drillManager.ActiveDrill != AimDrillType.Calibration360);
            }
            if (cameraRig != null) cameraRig.ApplyProfile(_activeProfile, _settings.DeadlockHFovDeg);
            if (weaponViewmodel != null)
            {
                weaponViewmodel.ApplyProfile(_activeProfile);
                weaponViewmodel.SetViewmodelVisible(_settings.ShowViewmodel);
            }
            if (rawInput != null) rawInput.ApplyLowLatencySettings(_settings.TargetFrameRate);
            if (shooter != null)
            {
                shooter.SetVolume(_settings.AudioVolume);
                shooter.SetTracersEnabled(_settings.ShowBulletTracers);
            }
            if (drillManager != null)
            {
                drillManager.SetPeekOptions(_settings.PeekLaneIndex, (BotDifficulty)Mathf.Clamp(_settings.BotDifficultyIndex, 0, 2));
            }
            if (_shootingErrorBox != null)
            {
                _shootingErrorBox.style.display = _settings.ShowShootingErrorGraph ? DisplayStyle.Flex : DisplayStyle.None;
            }

            RefreshAllMenuValues();
            if (save) UserSettingsStore.Save(_settings);
        }

        private void SwitchGameProfile(string newGameId)
        {
            GameProfile next = GameProfileRepository.FindById(_profiles, newGameId);
            if (next == null) return;

            if (_activeProfile != null && _settings.PreserveCm360OnGameSwitch && next.Id != _activeProfile.Id)
            {
                _settings.Sensitivity = Math.Round(
                    SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, next.YawDegPerCount), 4);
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
            _previewCrosshair?.ApplyPreset(preset, 1.55f);

            if (_crosshairInfoLabel != null)
            {
                string modeStr = preset.ShowLines ? $"Lines L:{preset.LineLength}  T:{preset.LineThickness}  Gap:{preset.LineGap}" : "Lines: Off";
                string dotStr = preset.ShowDot ? $"Dot:{preset.DotSize}" : "Dot: Off";
                string outStr = preset.ShowOutline ? "Outline: On" : "Outline: Off";
                _crosshairInfoLabel.text = $"{preset.Name}  ({preset.Game.ToUpperInvariant()})\n{preset.Description}\n{modeStr}  |  {dotStr}  |  {outStr}  |  Color: {preset.ColorHex}";
            }

            RebuildCrosshairButtons();
            if (save) UserSettingsStore.Save(_settings);
        }

        private void LaunchDrill(AimDrillType drill)
        {
            _selectedPlaylistDrill = drill;
            _settings.ActiveDrillIndex = (int)drill;
            UserSettingsStore.Save(_settings);

            if (drillManager != null)
            {
                drillManager.SetPeekOptions(_settings.PeekLaneIndex, (BotDifficulty)Mathf.Clamp(_settings.BotDifficultyIndex, 0, 2));
                drillManager.StartDrill(drill, _settings.RoundDurationSec, _settings.FreeplayMode);
            }
            if (movementController != null)
            {
                movementController.MovementEnabled = _settings.AllowMovement && drill != AimDrillType.Calibration360;
            }
            UpdateCalibrationVisibility();
            SetMenuOpen(false);
        }

        private void UpdateCalibrationVisibility()
        {
            if (_calibrationPanel == null || drillManager == null) return;
            _calibrationPanel.style.display = drillManager.ActiveDrill == AimDrillType.Calibration360 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateLiveHud()
        {
            if (drillManager == null || lookController == null || cameraRig == null) return;

            DrillStats s = drillManager.Stats;
            _hudDrillLabel.text = AimDrillMeta.GetDisplayName(drillManager.ActiveDrill).ToUpperInvariant();
            _hudTimerLabel.text = s.IsFreeplay ? "FREEPLAY" : $"{s.RemainingSec:F1}s";
            _hudScoreLabel.text = $"SCORE {s.Score}";

            if (s.IsTrackingDrill)
            {
                _hudAccLabel.text = $"TRACK {s.TrackingPercent:F1}%";
                _hudHitsLabel.text = "HOLD LMB";
            }
            else if (s.IsPeekDrill)
            {
                _hudAccLabel.text = $"HS {s.HeadshotPercent:F0}%";
                _hudHitsLabel.text = s.ReactionSamples > 0 ? $"REACT {s.AverageReactionMs:F0}ms" : $"KILLS {s.TargetsDestroyed}";
            }
            else
            {
                _hudAccLabel.text = $"ACC {s.AccuracyPercent:F1}%";
                _hudHitsLabel.text = $"HITS {s.TargetsDestroyed}";
            }

            string camTag = cameraRig.IsThirdPerson ? "TP" : "FP";
            _hudTelemetryLabel.text =
                $"{s.SmoothedFps:F0} FPS ({s.FrameTimeMs:F2} ms)\n" +
                $"{_activeProfile.DisplayName.ToUpperInvariant()} ({camTag} • {_activeProfile.WeaponDisplayName.ToUpperInvariant()})  |  Sens {_settings.Sensitivity:F3}\n" +
                $"{lookController.CurrentCmPer360:F2} cm/360  |  hFOV {cameraRig.AppliedHorizontalFovDeg:F1}°";

            UpdateMovementAndErrorHud(s);

            if (_clickToLockBanner != null && rawInput != null)
            {
                bool showHint = !_menuOpen && !rawInput.IsCursorLocked && (_resultsPanel == null || _resultsPanel.style.display == DisplayStyle.None);
                _clickToLockBanner.style.display = showHint ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_calibrationPanel != null && _calibrationPanel.style.display == DisplayStyle.Flex && calibrationController != null)
            {
                _calCountsLabel.text = $"Raw Counts X: {lookController.AccumulatedCountsX:F0}   /   Target 360°: {lookController.CurrentCountsPer360:F1} counts";
                _calDegreesLabel.text = $"Turned: {lookController.UnwrappedYawDeg:F2}°   |   Heading: {lookController.YawDeg:F2}°   |   Travel: {calibrationController.MeasuredCmTraveled:F2} cm";
                _calErrorLabel.text = $"Delta vs 360°: {calibrationController.ErrorFrom360Deg:+0.00;-0.00;0.00}°   (Acceptance: ≤ 0.50°)";
                _calAutoStatusLabel.text = calibrationController.IsAutoTesting
                    ? "Running Auto-360° synthetic count test..."
                    : (calibrationController.HasAutoTestResult
                        ? $"Auto-360° Math Proof: {(calibrationController.LastAutoTestErrorDeg <= 0.01 ? "PASS (EXACT 1:1)" : "CHECK")} — Error: {calibrationController.LastAutoTestErrorDeg:F5}°"
                        : "Swipe 360° back to the green line  |  [R] Reset  |  [T] Auto-360° Proof");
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
                    float dz = isDeadlock ? 1.0f : Mathf.Clamp(movementController.AccuracyThresholdFraction, 0.1f, 0.95f);

                    if (_deadzoneBand != null)
                    {
                        float halfPct = dz * 50f;
                        _deadzoneBand.style.left = Length.Percent(50f - halfPct);
                        _deadzoneBand.style.width = Length.Percent(halfPct * 2f);
                    }

                    float inputX = movementController.RawMoveInputX;
                    StyleKeyCap(_keyALabel, inputX < -0.1f);
                    StyleKeyCap(_keyDLabel, inputX > 0.1f);

                    float lat = movementController.LocalLateralSpeedFraction;
                    float totalFrac = Mathf.Clamp01(movementController.SpeedFraction);
                    float signedDisplay = Mathf.Abs(lat) >= 0.04f ? lat : (inputX < 0f ? -totalFrac : totalFrac);

                    Color barColor = st.IsDashing ? new Color(0.15f, 0.85f, 1f)
                        : (!st.IsGrounded ? new Color(1f, 0.28f, 0.28f)
                        : ((isDeadlock || movementController.IsInAccurateDeadzone) ? new Color(0.24f, 0.95f, 0.52f)
                        : new Color(1f, 0.52f, 0.14f)));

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

                    string statusText;
                    Color statusColor;
                    if (movementController.RecentFeedbackTimer > 0f && !isDeadlock)
                    {
                        switch (movementController.RecentFeedback)
                        {
                            case StrafeFeedbackKind.CleanStop:
                                statusText = $"CLEAN STOP {movementController.RecentFeedbackValueMs:F0}ms";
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
                    else if (st.IsDashing) { statusText = "DASHING"; statusColor = new Color(0.15f, 0.85f, 1f); }
                    else if (!st.IsGrounded) { statusText = "AIRBORNE"; statusColor = new Color(1f, 0.28f, 0.28f); }
                    else if (st.IsSliding) { statusText = "SLIDING • ACC"; statusColor = new Color(0.2f, 0.95f, 0.75f); }
                    else if (isDeadlock) { statusText = "STRAFE READY"; statusColor = new Color(0.35f, 0.95f, 0.55f); }
                    else if (movementController.IsInAccurateDeadzone) { statusText = st.IsCrouching ? "CROUCH • ACC" : "ACCURATE"; statusColor = new Color(0.28f, 0.95f, 0.52f); }
                    else { statusText = st.IsWalking ? "WALK SPREAD" : "MOVING SPREAD"; statusColor = new Color(1f, 0.52f, 0.14f); }

                    _moveStateBadge.text = statusText;
                    _moveStateBadge.style.color = statusColor;
                    _moveSpeedLabel.text = $"{_activeProfile.WeaponDisplayName.ToUpperInvariant()} • {movementController.FormatSpeedDisplay()}";
                    string avgCs = s.CounterStrafeSamples > 0 ? $"{s.AvgCounterStrafeMs:F0}ms" : "--";
                    _moveCsLabel.text = $"CLEAN {s.AccurateStopPercent:F0}% • CS {avgCs}";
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
                        ? $"SHOOTING ERROR • {s.LastShotMovementErrorDeg:F2}° move"
                        : "SHOOTING ERROR (Blue=Gun Orange=Move)";
                    string csStr = s.CounterStrafeSamples > 0 ? $"{s.AvgCounterStrafeMs:F0}ms" : "--";
                    _shootingErrorStats.text = $"Move Err: {s.MovingShotPercent:F0}%  |  Avg CS: {csStr}";

                    const float maxDegScale = 7.5f;
                    const float maxPx = 42f;
                    int count = s.ErrorHistoryCount;
                    for (int i = 0; i < DrillStats.ErrorHistoryCapacity; i++)
                    {
                        int slotFromRight = DrillStats.ErrorHistoryCapacity - count;
                        if (i < slotFromRight) { _errBaseBars[i].style.height = 0; _errMoveBars[i].style.height = 0; }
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

        private void RefreshAllMenuValues()
        {
            if (_activeProfile == null || lookController == null || cameraRig == null) return;

            _suppressUiEvents = true;

            string camTag = cameraRig.IsThirdPerson ? "TP" : "FP";
            if (_headerProfilePill != null)
            {
                _headerProfilePill.text = $"{_activeProfile.Id.ToUpperInvariant()} • {camTag} • {_settings.Sensitivity:F3} • {lookController.CurrentCmPer360:F1} cm";
            }

            foreach (var kv in _playGameChips) StyleSelectableButton(kv.Value, kv.Key == _activeProfile.Id);
            foreach (var kv in _sensGameButtons) StyleSelectableButton(kv.Value, kv.Key == _activeProfile.Id);

            // Hero banner adapts to chosen game (ultra-minimal, zero multi-line fluff!)
            if (_heroMetaLabel != null)
            {
                if (_heroThumbHost != null && _heroThumbGameId != _activeProfile.Id)
                {
                    _heroThumbGameId = _activeProfile.Id;
                    _heroThumbHost.Clear();
                    var thumb = _activeProfile.Id == "deadlock"
                        ? new PlaylistThumbnail(AimDrillType.SimpleTracking, new Color(1.00f, 0.42f, 0.14f))
                        : new PlaylistThumbnail(AimDrillType.CornerPeekMixed, new Color(0.05f, 0.85f, 0.98f));
                    thumb.style.width = 148;
                    thumb.style.height = 72;
                    _heroThumbHost.Add(thumb);
                }

                if (_activeProfile.Id == "cs2")
                {
                    _heroMetaLabel.text = "CS2 • AK-47";
                    _heroTitleLabel.text = "Corner Peek Warmup";
                    _heroDescLabel.text = "11m • Mixed Peeks • 60s";
                }
                else if (_activeProfile.Id == "deadlock")
                {
                    _heroMetaLabel.text = "DEADLOCK • CARBINE";
                    _heroTitleLabel.text = "Third-Person Tracking";
                    _heroDescLabel.text = "Smooth Strafe • 60s";
                }
                else
                {
                    _heroMetaLabel.text = "VALORANT • VANDAL";
                    _heroTitleLabel.text = "Corner Peek Warmup";
                    _heroDescLabel.text = "11m • Mixed Peeks • 60s";
                }
            }

            if (_sensField != null) _sensField.value = _settings.Sensitivity.ToString("0.####", CultureInfo.InvariantCulture);
            if (_dpiField != null) _dpiField.value = _settings.Dpi.ToString("0", CultureInfo.InvariantCulture);
            if (_preserveCmToggle != null) _preserveCmToggle.value = _settings.PreserveCm360OnGameSwitch;
            if (_allowMoveToggle != null) _allowMoveToggle.value = _settings.AllowMovement;
            if (_showViewmodelToggle != null) _showViewmodelToggle.value = _settings.ShowViewmodel;
            if (_showTracersToggle != null) _showTracersToggle.value = _settings.ShowBulletTracers;
            if (_showErrorGraphToggle != null) _showErrorGraphToggle.value = _settings.ShowShootingErrorGraph;

            if (_deadlockFovSlider != null)
            {
                _deadlockFovSlider.SetEnabled(_activeProfile.Id == "deadlock");
                _deadlockFovSlider.value = (float)_settings.DeadlockHFovDeg;
                _deadlockFovLabel.text = _activeProfile.Id == "deadlock"
                    ? $"Deadlock Horizontal FOV: {_settings.DeadlockHFovDeg:F0}°  (vFOV {cameraRig.AppliedVerticalFovDeg:F1}°)"
                    : $"{_activeProfile.DisplayName} FOV (Locked): hFOV {cameraRig.AppliedHorizontalFovDeg:F2}°  /  vFOV {cameraRig.AppliedVerticalFovDeg:F2}°";
            }

            if (_sensReadoutLabel != null)
            {
                double valEq = SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, SensMath.ValorantYawDegPerCount);
                double cs2Eq = SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, SensMath.Cs2YawDegPerCount);
                double dlEq = SensMath.ConvertSensitivity360(_settings.Sensitivity, _activeProfile.YawDegPerCount, SensMath.DeadlockYawDegPerCount);
                _sensReadoutLabel.text =
                    $"Camera Mode: {(cameraRig.IsThirdPerson ? "Third-Person Shoulder (Deadlock)" : "First-Person (Tactical)")}\n" +
                    $"Yaw Constant: {_activeProfile.YawDegPerCount:F3}°/count   |   Counts/360: {lookController.CurrentCountsPer360:F1}\n" +
                    $"360° Distance: {lookController.CurrentCmPer360:F2} cm   ({SensMath.InchesPer360(_settings.Sensitivity, _activeProfile.YawDegPerCount, _settings.Dpi):F2} in)\n" +
                    $"1:1 Match  →  VAL: {valEq:F4}   |   CS2: {cs2Eq:F4}   |   DL: {dlEq:F4}";
            }

            RefreshPlaylistSelectionStyles();
            _suppressUiEvents = false;
        }

        private void RefreshPlaylistSelectionStyles()
        {
            foreach (var kv in _playlistCards)
            {
                bool sel = kv.Key == _selectedPlaylistDrill;
                SetBorder(kv.Value, sel ? 2 : 1, sel ? new Color(0.10f, 0.88f, 1f, 0.98f) : new Color(1f, 1f, 1f, 0.12f));
                kv.Value.style.backgroundColor = sel ? new Color(0.10f, 0.16f, 0.23f, 1f) : new Color(0.08f, 0.11f, 0.16f, 1f);
            }
            foreach (var kv in _laneButtons) StyleSelectableButton(kv.Value, kv.Key == _settings.PeekLaneIndex);
            foreach (var kv in _diffButtons) StyleSelectableButton(kv.Value, kv.Key == _settings.BotDifficultyIndex);
            string timerKey = _settings.FreeplayMode ? "free" : (_settings.RoundDurationSec <= 35f ? "30" : "60");
            foreach (var kv in _timerButtons) StyleSelectableButton(kv.Value, kv.Key == timerKey);

            if (_selectedSummaryLabel != null)
            {
                _selectedSummaryLabel.text = _selectedPlaylistDrill switch
                {
                    AimDrillType.CornerPeekMixed     => "Corner Peek",
                    AimDrillType.JiggleShoulderBait  => "Shoulder Bait",
                    AimDrillType.WideQuickPeek       => "Wide Swing",
                    AimDrillType.CrouchJumpPeeks     => "Crouch / Jump",
                    AimDrillType.DoublePeekPillar    => "Double Pillar",
                    AimDrillType.StrafeCounterStrafe => "Counter-Strafe",
                    AimDrillType.GridshotBalls       => "Gridshot",
                    AimDrillType.MicroshotSmallBalls => "Microshot",
                    AimDrillType.SquareTiles         => "Square Tiles",
                    AimDrillType.SimpleTracking      => "Tracking",
                    _ => AimDrillMeta.GetDisplayName(_selectedPlaylistDrill)
                };
            }
        }

        #region UI Construction

        private void BuildUi()
        {
            if (uiDocument == null) return;
            if (uiDocument.panelSettings == null)
            {
                if (fallbackPanelSettings != null) uiDocument.panelSettings = fallbackPanelSettings;
                else
                {
                    var ps = ScriptableObject.CreateInstance<PanelSettings>();
                    ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    ps.referenceResolution = new Vector2Int(1920, 1080);
                    ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    ps.match = 0.5f;
                    ps.sortingOrder = 10;
                    uiDocument.panelSettings = ps;
                }
            }

            VisualElement root = uiDocument.rootVisualElement;
            if (root == null) return;
            root.Clear();
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);
            root.pickingMode = PickingMode.Ignore;

            // 1. Clean static crosshair (no hit rings)
            _mainCrosshair = new CrosshairRenderer("main-crosshair");
            root.Add(_mainCrosshair.Root);

            // 2. Top-Center Drill HUD Pill
            var topBar = new VisualElement { name = "hud-topbar", pickingMode = PickingMode.Ignore };
            topBar.style.position = Position.Absolute;
            topBar.style.top = 14;
            topBar.style.alignSelf = Align.Center;
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 0.84f);
            topBar.style.paddingLeft = 16; topBar.style.paddingRight = 16;
            topBar.style.paddingTop = 7; topBar.style.paddingBottom = 7;
            SetRadius(topBar, 8);
            SetBorder(topBar, 1, new Color(0.18f, 0.85f, 0.95f, 0.35f));

            _hudDrillLabel = MakeHudChip("PEEK DUEL", new Color(0f, 0.9f, 1f), 12.5f, FontStyle.Bold);
            _hudTimerLabel = MakeHudChip("60.0s", Color.white, 14.5f, FontStyle.Bold);
            _hudScoreLabel = MakeHudChip("SCORE 0", new Color(0.95f, 0.85f, 0.35f), 12.5f, FontStyle.Bold);
            _hudAccLabel = MakeHudChip("HS 0%", new Color(0.45f, 1f, 0.65f), 12.5f, FontStyle.Bold);
            _hudHitsLabel = MakeHudChip("KILLS 0", new Color(0.85f, 0.9f, 0.96f), 12.5f, FontStyle.Normal);
            topBar.Add(_hudDrillLabel); topBar.Add(_hudTimerLabel); topBar.Add(_hudScoreLabel);
            topBar.Add(_hudAccLabel); topBar.Add(_hudHitsLabel);
            root.Add(topBar);

            // 3. Top-Right Telemetry Box + Shooting Error Graph
            _hudTelemetryLabel = new Label("FPS") { pickingMode = PickingMode.Ignore };
            _hudTelemetryLabel.style.position = Position.Absolute;
            _hudTelemetryLabel.style.top = 14; _hudTelemetryLabel.style.right = 16;
            _hudTelemetryLabel.style.color = new Color(0.82f, 0.88f, 0.95f, 0.92f);
            _hudTelemetryLabel.style.fontSize = 11;
            _hudTelemetryLabel.style.unityTextAlign = TextAnchor.UpperRight;
            _hudTelemetryLabel.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.72f);
            _hudTelemetryLabel.style.paddingLeft = 10; _hudTelemetryLabel.style.paddingRight = 10;
            _hudTelemetryLabel.style.paddingTop = 6; _hudTelemetryLabel.style.paddingBottom = 6;
            SetRadius(_hudTelemetryLabel, 6);
            root.Add(_hudTelemetryLabel);

            BuildShootingErrorGraph(root);
            BuildMovementStrip(root);

            // Peek feedback toast (clean text well below crosshair)
            _peekToastLabel = MakeBodyLabel("", Color.white, 13.5f);
            _peekToastLabel.pickingMode = PickingMode.Ignore;
            _peekToastLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _peekToastLabel.style.position = Position.Absolute;
            _peekToastLabel.style.bottom = 118;
            _peekToastLabel.style.alignSelf = Align.Center;
            _peekToastLabel.style.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.84f);
            _peekToastLabel.style.paddingLeft = 14; _peekToastLabel.style.paddingRight = 14;
            _peekToastLabel.style.paddingTop = 4; _peekToastLabel.style.paddingBottom = 4;
            SetRadius(_peekToastLabel, 6);
            _peekToastLabel.style.display = DisplayStyle.None;
            root.Add(_peekToastLabel);

            // Bottom Hint
            var hint = new Label("[WASD] Move  [SHIFT] Walk/Dash  [CTRL] Crouch  [SPACE] Jump   |   [TAB/M] Playlist Menu   [R] Restart   [F1] 360° Cal") { pickingMode = PickingMode.Ignore };
            hint.style.position = Position.Absolute; hint.style.bottom = 12; hint.style.alignSelf = Align.Center;
            hint.style.fontSize = 11.5f; hint.style.color = new Color(0.75f, 0.82f, 0.9f, 0.85f);
            hint.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.65f);
            hint.style.paddingLeft = 12; hint.style.paddingRight = 12; hint.style.paddingTop = 4; hint.style.paddingBottom = 4;
            SetRadius(hint, 6);
            root.Add(hint);

            // Click-to-lock banner
            _clickToLockBanner = new VisualElement();
            _clickToLockBanner.style.position = Position.Absolute; _clickToLockBanner.style.bottom = 152; _clickToLockBanner.style.alignSelf = Align.Center;
            _clickToLockBanner.style.flexDirection = FlexDirection.Row; _clickToLockBanner.style.alignItems = Align.Center;
            _clickToLockBanner.style.backgroundColor = new Color(0f, 0.42f, 0.56f, 0.94f);
            _clickToLockBanner.style.paddingLeft = 16; _clickToLockBanner.style.paddingRight = 10; _clickToLockBanner.style.paddingTop = 6; _clickToLockBanner.style.paddingBottom = 6;
            SetRadius(_clickToLockBanner, 6);
            var lockTxt = new Label("CLICK ARENA TO LOCK MOUSE  •  TAB FOR PLAYLIST MENU") { pickingMode = PickingMode.Ignore };
            lockTxt.style.color = Color.white; lockTxt.style.fontSize = 12; lockTxt.style.unityFontStyleAndWeight = FontStyle.Bold;
            var quickMenuBtn = MakeButton("Open Menu", () => SetMenuOpen(true), accent: true);
            quickMenuBtn.style.marginLeft = 12; quickMenuBtn.style.height = 24;
            _clickToLockBanner.Add(lockTxt); _clickToLockBanner.Add(quickMenuBtn);
            _clickToLockBanner.style.display = DisplayStyle.None;
            root.Add(_clickToLockBanner);

            BuildCalibrationPanel(root);
            BuildResultsPanel(root);
            BuildPlaylistMenuOverlay(root);
        }

        private void BuildShootingErrorGraph(VisualElement root)
        {
            _shootingErrorBox = new VisualElement { name = "hud-shooting-error", pickingMode = PickingMode.Ignore };
            _shootingErrorBox.style.position = Position.Absolute;
            _shootingErrorBox.style.top = 74; _shootingErrorBox.style.right = 16; _shootingErrorBox.style.width = 236;
            _shootingErrorBox.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.80f);
            _shootingErrorBox.style.paddingLeft = 10; _shootingErrorBox.style.paddingRight = 10;
            _shootingErrorBox.style.paddingTop = 6; _shootingErrorBox.style.paddingBottom = 6;
            SetRadius(_shootingErrorBox, 6); SetBorder(_shootingErrorBox, 1, new Color(1f, 1f, 1f, 0.14f));

            _shootingErrorHeader = MakeBodyLabel("SHOOTING ERROR (Blue=Gun Orange=Move)", new Color(0.84f, 0.9f, 0.96f), 10f);
            _shootingErrorHeader.style.marginBottom = 4;
            _shootingErrorBox.Add(_shootingErrorHeader);

            var graphRow = new VisualElement { pickingMode = PickingMode.Ignore };
            graphRow.style.flexDirection = FlexDirection.Row; graphRow.style.alignItems = Align.FlexEnd; graphRow.style.justifyContent = Justify.SpaceBetween;
            graphRow.style.height = 44; graphRow.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.85f);
            graphRow.style.paddingLeft = 4; graphRow.style.paddingRight = 4; graphRow.style.paddingBottom = 2;
            SetRadius(graphRow, 4);

            for (int i = 0; i < DrillStats.ErrorHistoryCapacity; i++)
            {
                var barCol = new VisualElement { pickingMode = PickingMode.Ignore };
                barCol.style.width = 10; barCol.style.height = 42; barCol.style.flexDirection = FlexDirection.Column; barCol.style.justifyContent = Justify.FlexEnd;
                var moveSeg = new VisualElement { pickingMode = PickingMode.Ignore };
                moveSeg.style.width = Length.Percent(100); moveSeg.style.height = 0; moveSeg.style.backgroundColor = new Color(1f, 0.55f, 0.12f, 0.95f);
                var baseSeg = new VisualElement { pickingMode = PickingMode.Ignore };
                baseSeg.style.width = Length.Percent(100); baseSeg.style.height = 0; baseSeg.style.backgroundColor = new Color(0.22f, 0.72f, 1f, 0.95f);
                barCol.Add(moveSeg); barCol.Add(baseSeg); graphRow.Add(barCol);
                _errMoveBars[i] = moveSeg; _errBaseBars[i] = baseSeg;
            }
            _shootingErrorBox.Add(graphRow);
            _shootingErrorStats = MakeBodyLabel("Move Err: 0%  |  Avg CS: --", new Color(0.75f, 0.84f, 0.92f), 10f);
            _shootingErrorStats.style.marginTop = 4;
            _shootingErrorBox.Add(_shootingErrorStats);
            root.Add(_shootingErrorBox);
        }

        private void BuildMovementStrip(VisualElement root)
        {
            _movementStrip = new VisualElement { name = "hud-movement-strip", pickingMode = PickingMode.Ignore };
            _movementStrip.style.position = Position.Absolute; _movementStrip.style.bottom = 42; _movementStrip.style.alignSelf = Align.Center;
            _movementStrip.style.flexDirection = FlexDirection.Column; _movementStrip.style.alignItems = Align.Center;
            _movementStrip.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.82f);
            _movementStrip.style.paddingLeft = 14; _movementStrip.style.paddingRight = 14;
            _movementStrip.style.paddingTop = 6; _movementStrip.style.paddingBottom = 6;
            SetRadius(_movementStrip, 8); SetBorder(_movementStrip, 1, new Color(1f, 1f, 1f, 0.14f));

            var gaugeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            gaugeRow.style.flexDirection = FlexDirection.Row; gaugeRow.style.alignItems = Align.Center; gaugeRow.style.marginBottom = 4;
            _keyALabel = MakeKeyCap("A"); _keyDLabel = MakeKeyCap("D");

            var barBg = new VisualElement { pickingMode = PickingMode.Ignore };
            barBg.style.width = 240; barBg.style.height = 12; barBg.style.backgroundColor = new Color(0.11f, 0.14f, 0.19f, 1f);
            barBg.style.marginLeft = 8; barBg.style.marginRight = 8; barBg.style.overflow = Overflow.Hidden;
            SetRadius(barBg, 4);

            _deadzoneBand = new VisualElement { pickingMode = PickingMode.Ignore };
            _deadzoneBand.style.position = Position.Absolute; _deadzoneBand.style.top = 0; _deadzoneBand.style.bottom = 0;
            _deadzoneBand.style.left = Length.Percent(36); _deadzoneBand.style.width = Length.Percent(28);
            _deadzoneBand.style.backgroundColor = new Color(0.16f, 0.62f, 0.34f, 0.25f);
            _deadzoneBand.style.borderLeftWidth = 1; _deadzoneBand.style.borderRightWidth = 1;
            _deadzoneBand.style.borderLeftColor = new Color(0.4f, 1f, 0.65f, 0.7f); _deadzoneBand.style.borderRightColor = new Color(0.4f, 1f, 0.65f, 0.7f);
            barBg.Add(_deadzoneBand);

            _strafeFillLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            _strafeFillLeft.style.position = Position.Absolute; _strafeFillLeft.style.top = 2; _strafeFillLeft.style.bottom = 2;
            barBg.Add(_strafeFillLeft);
            _strafeFillRight = new VisualElement { pickingMode = PickingMode.Ignore };
            _strafeFillRight.style.position = Position.Absolute; _strafeFillRight.style.top = 2; _strafeFillRight.style.bottom = 2;
            barBg.Add(_strafeFillRight);

            var tick = new VisualElement { pickingMode = PickingMode.Ignore };
            tick.style.position = Position.Absolute; tick.style.left = Length.Percent(50); tick.style.top = 0; tick.style.bottom = 0; tick.style.width = 1;
            tick.style.backgroundColor = new Color(1f, 1f, 1f, 0.65f);
            barBg.Add(tick);

            gaugeRow.Add(_keyALabel); gaugeRow.Add(barBg); gaugeRow.Add(_keyDLabel);
            _movementStrip.Add(gaugeRow);

            var infoRow = new VisualElement { pickingMode = PickingMode.Ignore };
            infoRow.style.flexDirection = FlexDirection.Row; infoRow.style.alignItems = Align.Center;
            _moveStateBadge = MakeHudChip("ACCURATE", new Color(0.28f, 0.95f, 0.52f), 11f, FontStyle.Bold);
            _moveStateBadge.style.minWidth = 112;
            _moveSpeedLabel = MakeHudChip("VANDAL • 0.00 m/s", new Color(0.84f, 0.90f, 0.96f), 10.5f, FontStyle.Normal);
            _moveCsLabel = MakeHudChip("CLEAN 100% • CS --", new Color(0.55f, 0.92f, 1f), 10.5f, FontStyle.Bold);
            infoRow.Add(_moveStateBadge); infoRow.Add(_moveSpeedLabel); infoRow.Add(_moveCsLabel);
            _movementStrip.Add(infoRow);
            root.Add(_movementStrip);
        }

        private void BuildCalibrationPanel(VisualElement root)
        {
            _calibrationPanel = new VisualElement { pickingMode = PickingMode.Ignore };
            _calibrationPanel.style.position = Position.Absolute; _calibrationPanel.style.top = 74; _calibrationPanel.style.alignSelf = Align.Center;
            _calibrationPanel.style.backgroundColor = new Color(0.05f, 0.09f, 0.08f, 0.90f);
            _calibrationPanel.style.paddingLeft = 18; _calibrationPanel.style.paddingRight = 18;
            _calibrationPanel.style.paddingTop = 10; _calibrationPanel.style.paddingBottom = 10;
            SetRadius(_calibrationPanel, 8); SetBorder(_calibrationPanel, 1, new Color(0f, 1f, 0.45f, 0.55f));

            _calCountsLabel = MakeBodyLabel("", Color.white, 13);
            _calDegreesLabel = MakeBodyLabel("", new Color(0.6f, 1f, 0.78f), 13);
            _calErrorLabel = MakeBodyLabel("", new Color(1f, 0.9f, 0.4f), 13);
            _calAutoStatusLabel = MakeBodyLabel("", new Color(0.8f, 0.88f, 0.92f), 12);
            _calibrationPanel.Add(_calCountsLabel); _calibrationPanel.Add(_calDegreesLabel);
            _calibrationPanel.Add(_calErrorLabel); _calibrationPanel.Add(_calAutoStatusLabel);
            _calibrationPanel.style.display = DisplayStyle.None;
            root.Add(_calibrationPanel);
        }

        private void BuildResultsPanel(VisualElement root)
        {
            _resultsPanel = new VisualElement();
            _resultsPanel.style.position = Position.Absolute; _resultsPanel.style.alignSelf = Align.Center; _resultsPanel.style.top = Length.Percent(26);
            _resultsPanel.style.width = 500;
            _resultsPanel.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.96f);
            _resultsPanel.style.paddingLeft = 24; _resultsPanel.style.paddingRight = 24; _resultsPanel.style.paddingTop = 20; _resultsPanel.style.paddingBottom = 20;
            SetRadius(_resultsPanel, 10); SetBorder(_resultsPanel, 1, new Color(0f, 0.85f, 1f, 0.65f));

            _resultsTitle = MakeBodyLabel("ROUND COMPLETE", new Color(0f, 0.9f, 1f), 17);
            _resultsTitle.style.unityFontStyleAndWeight = FontStyle.Bold; _resultsTitle.style.marginBottom = 10;
            _resultsBody = MakeBodyLabel("", Color.white, 13.5f); _resultsBody.style.marginBottom = 16;

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            row.Add(MakeButton("Play Again", () =>
            {
                _resultsPanel.style.display = DisplayStyle.None;
                drillManager?.RestartActiveDrill();
                SetMenuOpen(false);
            }, accent: true));
            var menuBtn = MakeButton("Playlist Menu (TAB)", () => { _resultsPanel.style.display = DisplayStyle.None; SetMenuOpen(true); });
            menuBtn.style.marginLeft = 10;
            row.Add(menuBtn);

            _resultsPanel.Add(_resultsTitle); _resultsPanel.Add(_resultsBody); _resultsPanel.Add(row);
            _resultsPanel.style.display = DisplayStyle.None;
            root.Add(_resultsPanel);
        }

        /// <summary>
        /// Clean 4-tab Aim-Lab-style Playlist Dashboard (replaces cramped 3-column wall!).
        /// </summary>
        private void BuildPlaylistMenuOverlay(VisualElement root)
        {
            _menuOverlay = new VisualElement { name = "menu-overlay" };
            _menuOverlay.style.position = Position.Absolute;
            _menuOverlay.style.left = 0; _menuOverlay.style.top = 0; _menuOverlay.style.right = 0; _menuOverlay.style.bottom = 0;
            _menuOverlay.style.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 0.92f);
            _menuOverlay.style.alignItems = Align.Center; _menuOverlay.style.justifyContent = Justify.Center;

            var shell = new VisualElement();
            shell.style.width = 1120; shell.style.maxWidth = Length.Percent(95);
            shell.style.height = 680; shell.style.maxHeight = Length.Percent(92);
            shell.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.99f);
            shell.style.flexDirection = FlexDirection.Column;
            shell.style.overflow = Overflow.Hidden;
            SetRadius(shell, 14); SetBorder(shell, 1, new Color(0.18f, 0.80f, 1f, 0.30f));

            // --- TOP SLIM NAVIGATION BAR ---
            var topNav = new VisualElement();
            topNav.style.flexDirection = FlexDirection.Row; topNav.style.alignItems = Align.Center; topNav.style.justifyContent = Justify.SpaceBetween;
            topNav.style.paddingLeft = 20; topNav.style.paddingRight = 20; topNav.style.paddingTop = 12; topNav.style.paddingBottom = 12;
            topNav.style.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 1f);
            topNav.style.borderBottomWidth = 1; topNav.style.borderBottomColor = new Color(1f, 1f, 1f, 0.09f);

            var leftNav = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var logoDot = new VisualElement();
            logoDot.style.width = 10; logoDot.style.height = 10; logoDot.style.backgroundColor = new Color(0f, 0.88f, 1f); logoDot.style.marginRight = 8;
            SetRadius(logoDot, 5);
            var brand = MakeBodyLabel("AIM_LOCK", Color.white, 16);
            brand.style.unityFontStyleAndWeight = FontStyle.Bold; brand.style.marginRight = 24;
            leftNav.Add(logoDot); leftNav.Add(brand);

            _navButtons.Clear();
            AddNavTabButton(leftNav, MenuTab.Play, "PLAY");
            AddNavTabButton(leftNav, MenuTab.Crosshairs, "CROSSHAIRS");
            AddNavTabButton(leftNav, MenuTab.Sensitivity, "SENS");
            AddNavTabButton(leftNav, MenuTab.Settings, "SETTINGS");

            var rightNav = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _headerProfilePill = MakeBodyLabel("VAL • FP • 0.400 • 40.8 cm", new Color(0.76f, 0.90f, 1f), 11.5f);
            _headerProfilePill.style.backgroundColor = new Color(0.09f, 0.13f, 0.19f, 1f);
            _headerProfilePill.style.paddingLeft = 10; _headerProfilePill.style.paddingRight = 10; _headerProfilePill.style.paddingTop = 5; _headerProfilePill.style.paddingBottom = 5;
            SetRadius(_headerProfilePill, 12); SetBorder(_headerProfilePill, 1, new Color(1f, 1f, 1f, 0.12f));
            var resumeBtn = MakeButton("Resume", () => SetMenuOpen(false), accent: true);
            resumeBtn.style.marginLeft = 10; resumeBtn.style.paddingLeft = 14; resumeBtn.style.paddingRight = 14;
            var quitBtn = MakeButton("Quit", () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
            quitBtn.style.marginLeft = 6; quitBtn.style.backgroundColor = new Color(0.42f, 0.13f, 0.16f, 1f);
            rightNav.Add(_headerProfilePill); rightNav.Add(resumeBtn); rightNav.Add(quitBtn);

            topNav.Add(leftNav); topNav.Add(rightNav);
            shell.Add(topNav);

            // --- TAB PANES ---
            _tabPanes.Clear();
            _tabPanes[MenuTab.Play] = BuildPlayDashboardPane();
            _tabPanes[MenuTab.Crosshairs] = BuildCrosshairsPane();
            _tabPanes[MenuTab.Sensitivity] = BuildSensitivityPane();
            _tabPanes[MenuTab.Settings] = BuildSettingsPane();

            foreach (var pane in _tabPanes.Values) shell.Add(pane);

            _menuOverlay.Add(shell);
            root.Add(_menuOverlay);
            SwitchMenuTab(MenuTab.Play);
            RebuildCrosshairButtons();
        }

        private VisualElement BuildPlayDashboardPane()
        {
            var pane = new VisualElement();
            pane.style.flexGrow = 1; pane.style.flexDirection = FlexDirection.Column;
            pane.style.paddingLeft = 24; pane.style.paddingRight = 24; pane.style.paddingTop = 18; pane.style.paddingBottom = 16;

            // Clean Minimal Game Selector Row
            var gameStrip = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 14 } };
            var chips = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _playGameChips.Clear();
            AddGameChip(chips, _playGameChips, "valorant", "Valorant");
            AddGameChip(chips, _playGameChips, "cs2", "CS2");
            AddGameChip(chips, _playGameChips, "deadlock", "Deadlock");
            gameStrip.Add(chips);
            pane.Add(gameStrip);

            // Minimal Visual Hero Banner (Thumbnail + Title + 1-tag + PLAY button)
            var hero = new VisualElement();
            hero.style.flexDirection = FlexDirection.Row; hero.style.alignItems = Align.Center; hero.style.justifyContent = Justify.SpaceBetween;
            hero.style.backgroundColor = new Color(0.075f, 0.125f, 0.185f, 1f);
            hero.style.paddingLeft = 18; hero.style.paddingRight = 20; hero.style.paddingTop = 12; hero.style.paddingBottom = 12;
            hero.style.marginBottom = 18;
            SetRadius(hero, 12); SetBorder(hero, 1, new Color(0f, 0.84f, 1f, 0.55f));

            var heroLeftGroup = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _heroThumbHost = new VisualElement();
            _heroThumbHost.style.width = 148; _heroThumbHost.style.height = 72; _heroThumbHost.style.marginRight = 18;
            _heroThumbGameId = null;
            var heroThumb = new PlaylistThumbnail(AimDrillType.CornerPeekMixed, new Color(0.05f, 0.85f, 0.98f));
            heroThumb.style.width = 148; heroThumb.style.height = 72;
            _heroThumbHost.Add(heroThumb);
            var heroText = new VisualElement();
            _heroMetaLabel = MakeBodyLabel("VALORANT • VANDAL", new Color(0f, 0.88f, 1f), 11f);
            _heroMetaLabel.style.unityFontStyleAndWeight = FontStyle.Bold; _heroMetaLabel.style.marginBottom = 2;
            _heroTitleLabel = MakeBodyLabel("Corner Peek Warmup", Color.white, 20);
            _heroTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold; _heroTitleLabel.style.marginBottom = 2;
            _heroDescLabel = MakeBodyLabel("11m • Mixed Peeks • 60s", new Color(0.68f, 0.78f, 0.88f), 12f);
            heroText.Add(_heroMetaLabel); heroText.Add(_heroTitleLabel); heroText.Add(_heroDescLabel);
            heroLeftGroup.Add(_heroThumbHost); heroLeftGroup.Add(heroText);

            var heroBtn = MakeButton("PLAY  →", () =>
            {
                AimDrillType recommended = _activeProfile.Id == "deadlock" ? AimDrillType.SimpleTracking : AimDrillType.CornerPeekMixed;
                LaunchDrill(recommended);
            }, accent: true);
            heroBtn.style.height = 42; heroBtn.style.paddingLeft = 28; heroBtn.style.paddingRight = 28;
            heroBtn.style.fontSize = 13.5f; heroBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            hero.Add(heroLeftGroup); hero.Add(heroBtn);
            pane.Add(hero);

            // Clean Visual-First 5x2 Playlist Grid (ZERO paragraphs, ZERO scrolling!)
            _playlistCards.Clear();

            var peekRow = MakeCardRow();
            peekRow.Add(MakePlaylistCard(AimDrillType.CornerPeekMixed,    "Corner Peek",   "MIXED",  new Color(0.05f, 0.85f, 0.98f)));
            peekRow.Add(MakePlaylistCard(AimDrillType.JiggleShoulderBait, "Shoulder Bait", "BAIT",   new Color(1.00f, 0.72f, 0.18f)));
            peekRow.Add(MakePlaylistCard(AimDrillType.WideQuickPeek,      "Wide Swing",    "SWING",  new Color(1.00f, 0.36f, 0.30f)));
            peekRow.Add(MakePlaylistCard(AimDrillType.CrouchJumpPeeks,    "Crouch / Jump", "DROP",   new Color(0.32f, 0.92f, 0.56f)));
            peekRow.Add(MakePlaylistCard(AimDrillType.DoublePeekPillar,   "Double Pillar", "2 BOTS", new Color(0.75f, 0.45f, 1.00f), isLastInRow: true));
            pane.Add(peekRow);

            var coreRow = MakeCardRow();
            coreRow.Add(MakePlaylistCard(AimDrillType.StrafeCounterStrafe, "Counter-Strafe", "A / D",  new Color(0.28f, 0.95f, 0.52f)));
            coreRow.Add(MakePlaylistCard(AimDrillType.GridshotBalls,       "Gridshot",       "SPEED",  new Color(0.18f, 0.78f, 1.00f)));
            coreRow.Add(MakePlaylistCard(AimDrillType.MicroshotSmallBalls, "Microshot",      "TINY",   new Color(0.35f, 0.65f, 1.00f)));
            coreRow.Add(MakePlaylistCard(AimDrillType.SquareTiles,         "Square Tiles",   "TILES",  new Color(0.95f, 0.56f, 0.18f)));
            coreRow.Add(MakePlaylistCard(AimDrillType.SimpleTracking,      "Tracking",       "TRACK",  new Color(1.00f, 0.42f, 0.14f), isLastInRow: true));
            pane.Add(coreRow);

            var spacer = new VisualElement { style = { flexGrow = 1 } };
            pane.Add(spacer);

            // Minimal Bottom Launch Bar
            var launchBar = new VisualElement();
            launchBar.style.flexDirection = FlexDirection.Row; launchBar.style.alignItems = Align.Center; launchBar.style.justifyContent = Justify.SpaceBetween;
            launchBar.style.paddingTop = 12;
            launchBar.style.borderTopWidth = 1; launchBar.style.borderTopColor = new Color(1f, 1f, 1f, 0.09f);

            var optGroup = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _selectedSummaryLabel = MakeBodyLabel("Corner Peek", Color.white, 13f);
            _selectedSummaryLabel.style.unityFontStyleAndWeight = FontStyle.Bold; _selectedSummaryLabel.style.marginRight = 16;
            optGroup.Add(_selectedSummaryLabel);

            _laneButtons.Clear();
            AddOptBtn(optGroup, _laneButtons, 0, "6m", () => { _settings.PeekLaneIndex = 0; ApplyProfileAndSettings(true); });
            AddOptBtn(optGroup, _laneButtons, 1, "11m", () => { _settings.PeekLaneIndex = 1; ApplyProfileAndSettings(true); });
            AddOptBtn(optGroup, _laneButtons, 2, "18m", () => { _settings.PeekLaneIndex = 2; ApplyProfileAndSettings(true); });

            var sep1 = MakeTinyLabel("|"); sep1.style.marginLeft = 6; sep1.style.marginRight = 6; optGroup.Add(sep1);

            _diffButtons.Clear();
            AddOptBtn(optGroup, _diffButtons, 0, "Easy", () => { _settings.BotDifficultyIndex = 0; ApplyProfileAndSettings(true); });
            AddOptBtn(optGroup, _diffButtons, 1, "Med", () => { _settings.BotDifficultyIndex = 1; ApplyProfileAndSettings(true); });
            AddOptBtn(optGroup, _diffButtons, 2, "Hard", () => { _settings.BotDifficultyIndex = 2; ApplyProfileAndSettings(true); });

            var sep2 = MakeTinyLabel("|"); sep2.style.marginLeft = 6; sep2.style.marginRight = 6; optGroup.Add(sep2);

            _timerButtons.Clear();
            AddTimerBtn(optGroup, "30", "30s", 30f, false);
            AddTimerBtn(optGroup, "60", "60s", 60f, false);
            AddTimerBtn(optGroup, "free", "∞", 60f, true);

            var startBtn = MakeButton("START", () => LaunchDrill(_selectedPlaylistDrill), accent: true);
            startBtn.style.height = 38; startBtn.style.paddingLeft = 32; startBtn.style.paddingRight = 32;
            startBtn.style.fontSize = 13f; startBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            launchBar.Add(optGroup); launchBar.Add(startBtn);
            pane.Add(launchBar);

            return pane;
        }

        private static VisualElement MakeCardRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 14;
            return row;
        }

        private VisualElement MakePlaylistCard(AimDrillType drill, string shortTitle, string pillTag, Color accentColor, bool isLastInRow = false)
        {
            var card = new VisualElement { name = $"card-{drill}" };
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.marginRight = isLastInRow ? 0 : 12;
            card.style.paddingLeft = 8; card.style.paddingRight = 8; card.style.paddingTop = 8; card.style.paddingBottom = 10;
            card.style.backgroundColor = new Color(0.08f, 0.11f, 0.16f, 1f);
            SetRadius(card, 10); SetBorder(card, 1, new Color(1f, 1f, 1f, 0.11f));

            var thumb = new PlaylistThumbnail(drill, accentColor);
            thumb.style.marginBottom = 8;
            card.Add(thumb);

            var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, paddingLeft = 3, paddingRight = 3 } };
            var title = MakeBodyLabel(shortTitle, Color.white, 12.5f);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            var tag = MakeBodyLabel(pillTag, accentColor, 9.5f);
            tag.style.unityFontStyleAndWeight = FontStyle.Bold;
            footer.Add(title); footer.Add(tag);
            card.Add(footer);

            card.RegisterCallback<ClickEvent>(evt =>
            {
                _selectedPlaylistDrill = drill;
                RefreshPlaylistSelectionStyles();
                if (evt.clickCount >= 2) LaunchDrill(drill);
            });
            _playlistCards[drill] = card;
            return card;
        }

        private VisualElement BuildCrosshairsPane()
        {
            var pane = new VisualElement();
            pane.style.flexGrow = 1; pane.style.flexDirection = FlexDirection.Row;
            pane.style.paddingLeft = 24; pane.style.paddingRight = 24; pane.style.paddingTop = 20; pane.style.paddingBottom = 20;

            var left = new VisualElement { style = { width = 420, marginRight = 20 } };
            left.Add(MakeSectionHeading("LIVE CROSSHAIR PREVIEW"));
            var previewBox = new VisualElement();
            previewBox.style.height = 200; previewBox.style.backgroundColor = new Color(0.11f, 0.14f, 0.18f, 1f);
            previewBox.style.marginBottom = 12; previewBox.style.overflow = Overflow.Hidden;
            SetRadius(previewBox, 10); SetBorder(previewBox, 1, new Color(1f, 1f, 1f, 0.14f));
            _previewCrosshair = new CrosshairRenderer("preview-crosshair");
            previewBox.Add(_previewCrosshair.Root);
            left.Add(previewBox);

            _crosshairInfoLabel = MakeBodyLabel("", new Color(0.80f, 0.88f, 0.96f), 12f);
            _crosshairInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            left.Add(_crosshairInfoLabel);

            var right = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Column } };
            right.Add(MakeSectionHeading("PRO PRESETS BY GAME"));
            var filterRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            _filterButtons.Clear();
            AddCrosshairFilterButton(filterRow, "all", "All Games");
            AddCrosshairFilterButton(filterRow, "valorant", "Valorant");
            AddCrosshairFilterButton(filterRow, "cs2", "CS2");
            AddCrosshairFilterButton(filterRow, "deadlock", "Deadlock");
            right.Add(filterRow);

            _crosshairList = new ScrollView(ScrollViewMode.Vertical);
            _crosshairList.style.flexGrow = 1;
            right.Add(_crosshairList);

            pane.Add(left); pane.Add(right);
            return pane;
        }

        private VisualElement BuildSensitivityPane()
        {
            var pane = new VisualElement();
            pane.style.flexGrow = 1; pane.style.flexDirection = FlexDirection.Column;
            pane.style.paddingLeft = 28; pane.style.paddingRight = 28; pane.style.paddingTop = 22; pane.style.paddingBottom = 22;

            pane.Add(MakeSectionHeading("1:1 MOUSE SENSITIVITY & FOV PARITY"));
            var gameRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 14 } };
            _sensGameButtons.Clear();
            AddGameChip(gameRow, _sensGameButtons, "valorant", "Valorant (FP • 0.070 yaw)");
            AddGameChip(gameRow, _sensGameButtons, "cs2", "CS2 (FP • 0.022 yaw)");
            AddGameChip(gameRow, _sensGameButtons, "deadlock", "Deadlock (TP • 0.044 yaw)");
            pane.Add(gameRow);

            _preserveCmToggle = MakeToggle("Keep exact same cm/360 when switching games (1:1 match)", _settings.PreserveCm360OnGameSwitch, v =>
            {
                _settings.PreserveCm360OnGameSwitch = v; UserSettingsStore.Save(_settings);
            });
            _preserveCmToggle.style.marginBottom = 14;
            pane.Add(_preserveCmToggle);

            var inputsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 14 } };
            var sensCol = new VisualElement { style = { width = 280, marginRight = 20 } };
            sensCol.Add(MakeFieldLabel("In-Game Sensitivity"));
            _sensField = MakeTextField(_settings.Sensitivity.ToString("0.####", CultureInfo.InvariantCulture));
            _sensField.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                if (double.TryParse(evt.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) && val > 0.0001 && val <= 50.0)
                {
                    _settings.Sensitivity = val; ApplyProfileAndSettings(true);
                }
            });
            sensCol.Add(_sensField);

            var dpiCol = new VisualElement { style = { width = 280 } };
            dpiCol.Add(MakeFieldLabel("Mouse DPI"));
            _dpiField = MakeTextField(_settings.Dpi.ToString("0", CultureInfo.InvariantCulture));
            _dpiField.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                if (double.TryParse(evt.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) && val >= 50.0 && val <= 32000.0)
                {
                    _settings.Dpi = val; ApplyProfileAndSettings(true);
                }
            });
            dpiCol.Add(_dpiField);
            var dpiChips = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            foreach (int d in new[] { 400, 800, 1600, 3200 })
            {
                int cap = d;
                var b = MakeButton($"{d}", () => { _settings.Dpi = cap; ApplyProfileAndSettings(true); });
                b.style.marginRight = 6; b.style.flexGrow = 1;
                dpiChips.Add(b);
            }
            dpiCol.Add(dpiChips);
            inputsRow.Add(sensCol); inputsRow.Add(dpiCol);
            pane.Add(inputsRow);

            _deadlockFovLabel = MakeFieldLabel("FOV");
            pane.Add(_deadlockFovLabel);
            _deadlockFovSlider = new Slider(70f, 110f) { value = (float)_settings.DeadlockHFovDeg };
            _deadlockFovSlider.style.width = 580; _deadlockFovSlider.style.marginBottom = 16;
            _deadlockFovSlider.RegisterValueChangedCallback(evt =>
            {
                if (_suppressUiEvents) return;
                _settings.DeadlockHFovDeg = Math.Round(evt.newValue, 1); ApplyProfileAndSettings(true);
            });
            pane.Add(_deadlockFovSlider);

            _sensReadoutLabel = MakeBodyLabel("", new Color(0.78f, 0.92f, 1f), 13f);
            _sensReadoutLabel.style.width = 580;
            _sensReadoutLabel.style.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 1f);
            _sensReadoutLabel.style.paddingLeft = 16; _sensReadoutLabel.style.paddingRight = 16; _sensReadoutLabel.style.paddingTop = 12; _sensReadoutLabel.style.paddingBottom = 12;
            _sensReadoutLabel.style.marginBottom = 16;
            SetRadius(_sensReadoutLabel, 8); SetBorder(_sensReadoutLabel, 1, new Color(1f, 1f, 1f, 0.12f));
            pane.Add(_sensReadoutLabel);

            var calBtn = MakeButton("Launch 360° Sensitivity Calibration Test  (F1)", () => LaunchDrill(AimDrillType.Calibration360), accent: true);
            calBtn.style.width = 360; calBtn.style.height = 38; calBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            pane.Add(calBtn);
            return pane;
        }

        private VisualElement BuildSettingsPane()
        {
            var pane = new VisualElement();
            pane.style.flexGrow = 1; pane.style.flexDirection = FlexDirection.Column;
            pane.style.paddingLeft = 28; pane.style.paddingRight = 28; pane.style.paddingTop = 22; pane.style.paddingBottom = 22;

            pane.Add(MakeSectionHeading("GAMEPLAY & VISUAL PREFERENCES"));
            _allowMoveToggle = MakeToggle("Enable WASD Movement & Inaccuracy (CS2 pmove / Val Deadzone / Deadlock Dash)", _settings.AllowMovement, v => { _settings.AllowMovement = v; ApplyProfileAndSettings(true); });
            _showViewmodelToggle = MakeToggle("Show Weapon Viewmodel (Vandal / AK-47 / Deadlock Carbine)", _settings.ShowViewmodel, v => { _settings.ShowViewmodel = v; ApplyProfileAndSettings(true); });
            _showTracersToggle = MakeToggle("Minimal Bullet Tracers (razor-thin traveling streaks)", _settings.ShowBulletTracers, v => { _settings.ShowBulletTracers = v; ApplyProfileAndSettings(true); });
            _showErrorGraphToggle = MakeToggle("Show Valorant-Style Shooting Error Graph (top-right)", _settings.ShowShootingErrorGraph, v => { _settings.ShowShootingErrorGraph = v; ApplyProfileAndSettings(true); });

            _allowMoveToggle.style.marginBottom = 12; _showViewmodelToggle.style.marginBottom = 12;
            _showTracersToggle.style.marginBottom = 12; _showErrorGraphToggle.style.marginBottom = 18;
            pane.Add(_allowMoveToggle); pane.Add(_showViewmodelToggle); pane.Add(_showTracersToggle); pane.Add(_showErrorGraphToggle);

            pane.Add(MakeSectionHeading("CONTROLS QUICK REFERENCE"));
            var ctrlBox = MakeBodyLabel(
                "WASD: Move    |    Shift: Walk (Val/CS2) or Dash (Deadlock)    |    Ctrl: Crouch (0.27s -> 1.40m) or Slide (Deadlock)\n" +
                "Space: Jump    |    LMB: Fire / Hold to Track    |    R: Restart Drill    |    F1: 360° Calibration    |    TAB / M: Menu",
                new Color(0.75f, 0.84f, 0.92f), 12f);
            ctrlBox.style.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 1f);
            ctrlBox.style.paddingLeft = 14; ctrlBox.style.paddingRight = 14; ctrlBox.style.paddingTop = 10; ctrlBox.style.paddingBottom = 10;
            SetRadius(ctrlBox, 8);
            pane.Add(ctrlBox);
            return pane;
        }

        private void AddNavTabButton(VisualElement parent, MenuTab tab, string label)
        {
            var btn = MakeButton(label, () => SwitchMenuTab(tab));
            btn.style.marginRight = 6; btn.style.paddingLeft = 14; btn.style.paddingRight = 14; btn.style.height = 30;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold; btn.style.fontSize = 11.5f;
            _navButtons[tab] = btn;
            parent.Add(btn);
        }

        private void AddGameChip(VisualElement parent, Dictionary<string, Button> dict, string id, string label)
        {
            var btn = MakeButton(label, () => SwitchGameProfile(id));
            btn.style.marginRight = 8; btn.style.paddingLeft = 12; btn.style.paddingRight = 12; btn.style.height = 28; btn.style.fontSize = 11.5f;
            dict[id] = btn;
            parent.Add(btn);
        }

        private void AddOptBtn(VisualElement parent, Dictionary<int, Button> dict, int key, string label, Action onClick)
        {
            var b = MakeButton(label, onClick);
            b.style.height = 28; b.style.paddingLeft = 9; b.style.paddingRight = 9; b.style.marginRight = 4; b.style.fontSize = 11;
            dict[key] = b; parent.Add(b);
        }

        private void AddTimerBtn(VisualElement parent, string key, string label, float sec, bool freeplay)
        {
            var b = MakeButton(label, () =>
            {
                _settings.RoundDurationSec = sec; _settings.FreeplayMode = freeplay;
                ApplyProfileAndSettings(true);
            });
            b.style.height = 28; b.style.paddingLeft = 9; b.style.paddingRight = 9; b.style.marginRight = 4; b.style.fontSize = 11;
            _timerButtons[key] = b; parent.Add(b);
        }

        private void AddCrosshairFilterButton(VisualElement parent, string key, string label)
        {
            var btn = MakeButton(label, () => { _crosshairFilter = key; RebuildCrosshairButtons(); });
            btn.style.flexGrow = 1; btn.style.marginRight = 6;
            _filterButtons[key] = btn; parent.Add(btn);
        }

        private void RebuildCrosshairButtons()
        {
            if (_crosshairList == null || _crosshairs == null) return;
            foreach (var kv in _filterButtons) StyleSelectableButton(kv.Value, kv.Key == _crosshairFilter);
            _crosshairList.Clear();
            foreach (var p in _crosshairs)
            {
                if (_crosshairFilter != "all" && !string.Equals(p.Game, _crosshairFilter, StringComparison.OrdinalIgnoreCase)) continue;
                var cap = p;
                var btn = MakeButton($"[{p.Game.ToUpperInvariant()}]  {p.Name}", () => ApplyCrosshair(cap, save: true));
                btn.style.marginBottom = 6; btn.style.height = 34; btn.style.unityTextAlign = TextAnchor.MiddleLeft;
                StyleSelectableButton(btn, _activeCrosshair != null && _activeCrosshair.Id == p.Id);
                _crosshairList.Add(btn);
            }
        }

        private static VisualElement MakeCardGrid()
        {
            var g = new VisualElement();
            g.style.flexDirection = FlexDirection.Row;
            g.style.flexWrap = Wrap.Wrap;
            g.style.marginBottom = 6;
            return g;
        }

        private static Label MakeSectionHeading(string text)
        {
            var l = MakeBodyLabel(text, new Color(0.55f, 0.72f, 0.86f), 11f);
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginBottom = 8; l.style.marginTop = 4;
            return l;
        }

        private static Label MakeTinyLabel(string text)
        {
            var l = MakeBodyLabel(text, new Color(0.62f, 0.72f, 0.82f), 11f);
            l.style.marginLeft = 8; l.style.marginRight = 4;
            return l;
        }

        private static Label MakeKeyCap(string keyText)
        {
            var l = new Label(keyText) { pickingMode = PickingMode.Ignore };
            l.style.width = 20; l.style.height = 18; l.style.fontSize = 10.5f;
            l.style.unityFontStyleAndWeight = FontStyle.Bold; l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.color = new Color(0.65f, 0.72f, 0.80f); l.style.backgroundColor = new Color(0.11f, 0.14f, 0.19f, 1f);
            SetRadius(l, 3); SetBorder(l, 1, new Color(1f, 1f, 1f, 0.14f));
            return l;
        }

        private static void StyleKeyCap(Label kc, bool pressed)
        {
            if (kc == null) return;
            kc.style.backgroundColor = pressed ? new Color(0f, 0.62f, 0.78f, 1f) : new Color(0.11f, 0.14f, 0.19f, 1f);
            kc.style.color = pressed ? Color.white : new Color(0.65f, 0.72f, 0.80f);
            SetBorder(kc, 1, pressed ? new Color(0.25f, 0.95f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.14f));
        }

        private static Label MakeHudChip(string text, Color color, float size, FontStyle style)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.color = color; l.style.fontSize = size; l.style.unityFontStyleAndWeight = style;
            l.style.marginLeft = 10; l.style.marginRight = 10;
            return l;
        }

        private static Label MakeBodyLabel(string text, Color color, float size)
        {
            var l = new Label(text); l.style.color = color; l.style.fontSize = size;
            return l;
        }

        private static Label MakeFieldLabel(string text)
        {
            var l = new Label(text); l.style.color = new Color(0.75f, 0.82f, 0.9f); l.style.fontSize = 12f; l.style.marginBottom = 4;
            return l;
        }

        private Toggle MakeToggle(string label, bool initial, Action<bool> onChanged)
        {
            var t = new Toggle(label) { value = initial };
            t.style.color = new Color(0.86f, 0.92f, 0.98f); t.style.fontSize = 12.5f;
            t.RegisterValueChangedCallback(evt => { if (!_suppressUiEvents) onChanged?.Invoke(evt.newValue); });
            return t;
        }

        private static TextField MakeTextField(string initial)
        {
            var tf = new TextField { value = initial };
            tf.style.marginBottom = 8; tf.style.color = Color.white;
            var inputEl = tf.Q("unity-text-input");
            if (inputEl != null)
            {
                inputEl.style.backgroundColor = new Color(0.11f, 0.15f, 0.21f, 1f);
                inputEl.style.color = Color.white;
                inputEl.style.paddingLeft = 8; inputEl.style.paddingRight = 8;
                SetRadius(inputEl, 5); SetBorder(inputEl, 1, new Color(0.25f, 0.75f, 0.95f, 0.4f));
            }
            return tf;
        }

        private static Button MakeButton(string text, Action onClick, bool accent = false)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.height = 30; btn.style.fontSize = 12; btn.style.color = Color.white;
            btn.style.backgroundColor = accent ? new Color(0f, 0.56f, 0.72f, 1f) : new Color(0.13f, 0.17f, 0.23f, 1f);
            SetRadius(btn, 6); SetBorder(btn, 1, accent ? new Color(0.15f, 0.9f, 1f, 0.85f) : new Color(1f, 1f, 1f, 0.12f));
            return btn;
        }

        private static void StyleSelectableButton(Button btn, bool selected)
        {
            btn.style.backgroundColor = selected ? new Color(0f, 0.55f, 0.72f, 1f) : new Color(0.13f, 0.17f, 0.23f, 1f);
            SetBorder(btn, 1, selected ? new Color(0.2f, 0.95f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.12f));
        }

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r; el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r; el.style.borderBottomRightRadius = r;
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width; el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width; el.style.borderRightWidth = width;
            el.style.borderTopColor = color; el.style.borderBottomColor = color;
            el.style.borderLeftColor = color; el.style.borderRightColor = color;
        }

        #endregion
    }
}
