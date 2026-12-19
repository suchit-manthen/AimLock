using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AimLock.Input
{
    /// <summary>
    /// Samples raw hardware mouse counts from Unity Input System (WM_INPUT on Windows).
    /// Runs first in the frame (ExecutionOrder -100). Never multiplies deltas by Time.deltaTime.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class RawMouseInput : MonoBehaviour
    {
        public Vector2 RawDelta { get; private set; }
        public bool FirePressedThisFrame { get; private set; }
        public bool FireHeld { get; private set; }
        public bool ToggleMenuPressed { get; private set; }
        public bool RestartPressed { get; private set; }
        public bool CalibrationPressed { get; private set; }
        public bool CalibrationAutoTestPressed { get; private set; }
        public bool IsCursorLocked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>
        /// When true, mouse deltas and fire inputs are suppressed (e.g., while Settings UI is open).
        /// </summary>
        public bool GameplayInputBlocked { get; private set; }

        public event Action OnFocusLost;

        private bool _wasFocused = true;

        private void Awake()
        {
            ApplyLowLatencySettings(-1);
        }

        public void ApplyLowLatencySettings(int targetFrameRate)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
        }

        public void SetGameplayBlocked(bool blocked)
        {
            GameplayInputBlocked = blocked;
            if (blocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RawDelta = Vector2.zero;
                FirePressedThisFrame = false;
                FireHeld = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _wasFocused)
            {
                OnFocusLost?.Invoke();
            }
            _wasFocused = hasFocus;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            ToggleMenuPressed = kb != null && (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame);
            RestartPressed = !GameplayInputBlocked && kb != null && kb.rKey.wasPressedThisFrame;
            CalibrationPressed = kb != null && kb.f1Key.wasPressedThisFrame;
            CalibrationAutoTestPressed = !GameplayInputBlocked && kb != null && kb.tKey.wasPressedThisFrame;

            if (GameplayInputBlocked || mouse == null)
            {
                RawDelta = Vector2.zero;
                FirePressedThisFrame = false;
                FireHeld = false;
                return;
            }

            // Re-lock cursor on left-click if Editor/OS released it while gameplay isn't blocked
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                RawDelta = Vector2.zero;
                FirePressedThisFrame = false;
                FireHeld = false;
                return;
            }

            // Pure raw mouse counts from WM_INPUT (no deltaTime, no legacy 0.05 multiplier)
            RawDelta = mouse.delta.ReadValue();
            FirePressedThisFrame = mouse.leftButton.wasPressedThisFrame;
            FireHeld = mouse.leftButton.isPressed;
        }
    }
}
