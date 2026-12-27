using HorusMod.Interaction;
using HorusMod.Logging;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        private readonly CameraFlight flight = new CameraFlight();

        public void ToggleUiVisibility()
        {
            hideGUI = !hideGUI;
            inputRouter?.CancelPointerCapture();
            HideGhost();
            if (hideGUI)
            {
                textInput.RequestRelease();
                HorusContextMenu.Close();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!horusActive) return;
            if (!focused)
            {
                // Unity may suspend Update as soon as focus is lost.
                if (AtHelm) ReleaseVehicle(reason: "Application lost focus");
                textInput.RequestRelease();
            }
            inputRouter?.CancelPointerCapture();
            if (focused) SetHorusCursorLock(false);
        }

        internal void SetHorusCursorLock(bool locked)
        {
            if (nativePilotHandoff) return;
            cursorLockedByHorus = locked;
            // Deactivation and scene teardown can call this while normal gameplay owns
            // the cursor. Never overwrite the game's cursor unless Horus captured it.
            if (!horusActive && !cursorStateCaptured) return;
            CursorLockMode desiredLock = locked ? CursorLockMode.Locked : CursorLockMode.None;
            bool desiredVisible = !locked;
            if (Cursor.lockState != desiredLock) Cursor.lockState = desiredLock;
            if (Cursor.visible != desiredVisible) Cursor.visible = desiredVisible;
        }

        /// <summary>
        /// Reads mouse-wheel placement shortcuts. Reads the wheel via the game's own Rewired
        /// "Zoom View" axis first (reliable here even when Input.mouseScrollDelta reports 0), runs
        /// before any code that could reset input axes, and never fights the free camera (its zoom
        /// is suppressed by the Harmony patch while Horus is active).
        /// Ctrl = altitude, Alt = yaw, Shift = larger step. The unmodified wheel changes camera speed outside UI panels and maps.
        /// </summary>
        private void HandleScrollShortcuts(bool mapOpen)
        {
            // Over the Horus window: let GUI scroll views use the wheel.
            if (IsPointerOverHorusUI || IsEditingText) return;

            // While the map is open, only act if allowed (the map also zooms with the wheel).
            if (mapOpen && !HorusPlugin.AllowScrollWhileMapOpen.Value) return;

            float scroll = ReadScrollDelta();
            if (Mathf.Approximately(scroll, 0f)) return;

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (!mapOpen && inputRouter.IsPointerOverInteractiveGameUi(Input.mousePosition)) return;
            if (!ctrl && !alt)
            {
                if (!mapOpen && !shift)
                {
                    if (Following)
                    {
                        followDistance = FocusViewPolicy.Zoom(followDistance, scroll);
                        return;
                    }
                    flight.Adjust(scroll);
                    if (!hideGUI) HorusToasts.Show($"Camera speed  ×{flight.Multiplier:0.###}", gameMessage: false);
                }
                return;
            }
            if (hideGUI) return;

            float dir = scroll > 0f ? 1f : -1f;

            if (ctrl)
            {
                float step = shift ? HorusPlugin.AltitudeStepLarge.Value : HorusPlugin.AltitudeStep.Value;
                SetSpawnAltitude(Mathf.Round(spawnAltitude + dir * step));
                HorusLog.Verbose("Input", $"Altitude -> {spawnAltitude:F0} m.");
            }
            else // alt
            {
                float step = shift ? HorusPlugin.RotationStepLarge.Value : HorusPlugin.RotationStep.Value;
                spawnYaw = ApplyRotationSnap(NormalizeAngle(spawnYaw + dir * step));
                yawInputText = spawnYaw.ToString("0");
                HorusLog.Verbose("Input", $"Yaw -> {spawnYaw:F0}°.");
            }
        }

        /// <summary>
        /// Robust mouse-wheel reader. Primary source is the game's Rewired "Zoom View" axis (the
        /// mouse wheel in this game); falls back to Unity's mouseScrollDelta and the legacy axis.
        /// </summary>
        private float ReadScrollDelta()
        {
            float scroll = 0f;

            if (GameManager.playerInput != null)
            {
                try { scroll = GameManager.playerInput.GetAxis("Zoom View"); }
                catch { /* action not present; fall through to Unity input */ }
            }

            if (Mathf.Approximately(scroll, 0f))
            {
                scroll = Input.mouseScrollDelta.y;
            }

            if (Mathf.Approximately(scroll, 0f) && scrollAxisAvailable)
            {
                try { scroll = Input.GetAxis("Mouse ScrollWheel"); }
                catch { scrollAxisAvailable = false; }
            }

            if (HorusPlugin.InvertScrollDirection.Value) scroll = -scroll;
            return scroll;
        }

        internal void StopCamera() => flight.Stop();

        internal void UpdateFreeCamera(bool rotateCamera)
        {
            if (IsEditingText || !Application.isFocused || CameraStateManager.i == null)
            {
                flight.Stop();
                return;
            }

            Transform cam = CameraStateManager.i.transform;
            var input = GameManager.playerInput;
            if (rotateCamera)
            {
                float pan = input != null ? input.GetAxis("Pan View") : 0f;
                float tilt = input != null ? input.GetAxis("Tilt View") : 0f;
                if (pan == 0f && tilt == 0f)
                {
                    pan = Input.GetAxis("Mouse X") * 0.5f;
                    tilt = Input.GetAxis("Mouse Y") * 0.5f;
                }
                float sensitivity = 1.5f * PlayerSettings.viewSensitivity;
                rotationX += pan * sensitivity;
                rotationY = Mathf.Clamp(rotationY + tilt * sensitivity * (PlayerSettings.viewInvertPitch ? -1f : 1f), -89f, 89f);
                cam.rotation = Quaternion.Euler(rotationY, rotationX, 0f);
            }

            var keys = inputRouter.CameraKeys;
            float forward = input != null ? input.GetAxisRaw("Move Longitudinal") : 0f;
            float lateral = input != null ? input.GetAxisRaw("Move Lateral") : 0f;
            float vertical = input != null ? input.GetAxisRaw("Move Vertical") : 0f;
            lateral = keys.FilterAxis(lateral, lateral);
            // Small stick drift should not unlatch a moving target on the same frame as F.
            if (Following && forward * forward + lateral * lateral + vertical * vertical < 0.0225f)
                forward = lateral = vertical = 0f;
            if (forward == 0f && lateral == 0f && vertical == 0f)
            {
                forward = Axis(KeyCode.W, KeyCode.S);
                lateral = keys.KeyboardLateral;
                vertical = Axis(KeyCode.E, KeyCode.Q);
            }

            Vector3 up = HorusPlugin.WorldVertical.Value ? Vector3.up : cam.up;
            Vector3 direction = Vector3.ClampMagnitude(cam.forward * forward + cam.right * lateral + up * vertical, 1f);
            if (direction.sqrMagnitude < 0.0001f)
            {
                flight.Stop();
                return;
            }

            if (Following) StopFollowing();
            float height = 0f;
            if (HorusPlugin.AdaptiveSpeed.Value)
            {
                float sea = new GlobalPosition(0f, 0f, 0f).ToLocalPosition().y;
                float floor = TrySampleGroundHeight(cam.position, out float ground) ? Mathf.Max(sea, ground) : sea;
                height = cam.position.y - floor;
            }
            bool boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float speed = flight.Speed(height, HorusPlugin.AdaptiveSpeed.Value,
                HorusPlugin.NearSpeed.Value, HorusPlugin.CruiseSpeed.Value, boost);
            cam.position += direction * flight.Travel(speed, Time.unscaledDeltaTime, HorusPlugin.AccelerationTime.Value);
        }

        private static float Axis(KeyCode positive, KeyCode negative) =>
            (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);
    }
}
