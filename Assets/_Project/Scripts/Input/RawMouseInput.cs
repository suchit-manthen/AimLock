using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AimLock.Input
{
    /// <summary>
    /// Samples raw hardware mouse counts (WM_INPUT on Windows) and WASD/Walk/Dash/Crouch/Jump keys.
    /// Runs first in the frame (ExecutionOrder -100). Never multiplies mouse deltas by Time.deltaTime.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class RawMouseInput : MonoBehaviour
    {
        public Vector2 RawDelta { get; private set; }
        public Vector2 MoveInput { get; private set; }
        public bool WalkHeld { get; private set; }
        public bool DashPressed { get; private set; }
        public bool CrouchHeld { get; private set; }
        public bool JumpPressed { get; private set; }

        public bool FirePressedThisFrame { get; private set; }
        public bool FireHeld { get; private set; }
        public bool ToggleMenuPressed { get; private set; }
        public bool RestartPressed { get; private set; }
        public bool CalibrationPressed { get; private set; }
        public bool CalibrationAutoTestPressed { get; private set; }
        public bool IsCursorLocked => Cursor.lockState == CursorLockMode.Locked;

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
                ClearGameplayInputs();
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void ClearGameplayInputs()
        {
            RawDelta = Vector2.zero;
            MoveInput = Vector2.zero;
            WalkHeld = false;
            DashPressed = false;
            CrouchHeld = false;
            JumpPressed = false;
            FirePressedThisFrame = false;
            FireHeld = false;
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
                ClearGameplayInputs();
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                ClearGameplayInputs();
                return;
            }

            // Pure raw mouse counts from WM_INPUT (no deltaTime, no legacy 0.05 multiplier)
            RawDelta = mouse.delta.ReadValue();
            FirePressedThisFrame = mouse.leftButton.wasPressedThisFrame;
            FireHeld = mouse.leftButton.isPressed;

            if (kb != null)
            {
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                MoveInput = new Vector2(x, y);
                WalkHeld = kb.leftShiftKey.isPressed;
                DashPressed = kb.leftShiftKey.wasPressedThisFrame;
                CrouchHeld = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
                JumpPressed = kb.spaceKey.wasPressedThisFrame;
            }
            else
            {
                MoveInput = Vector2.zero;
                WalkHeld = false;
                DashPressed = false;
                CrouchHeld = false;
                JumpPressed = false;
            }
        }
    }
}
