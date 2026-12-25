using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Scripting.LifecycleManagement;
using MotionGyro = UnityEngine.InputSystem.Gyroscope;

namespace Code.InputHandling
{
    [NoAutoStaticsCleanup]
    public static class GameInput
    {
        const string DefaultMapName = "Default";
        const float MoveDeadZone = 0.001f;
        const float AccelerometerDeadZone = 0.18f;
        const float AccelerometerScale = 0.7f;
        const float AccelerometerSmoothing = 1f;

        static InputActionMap s_DefaultMap;
        static InputAction Move;
        static float s_AccelerometerDeadZone = AccelerometerDeadZone;
        static float s_AccelerometerScale = AccelerometerScale;
        static float s_AccelerometerSmoothing = AccelerometerSmoothing;
        static bool s_InvertAccelerometer = false;
        static InputAction Interact;
        static float pointerAim;
        static bool hasPointer, pointerDrop;
        static float roll, nextShake;
        static bool shaking;
        static float neutral;
        public static bool Motion = true;

        public static void Point(float normalizedX, bool release) {
            pointerAim = Mathf.Clamp01(normalizedX);
            hasPointer = true;
            pointerDrop |= release;
        }

        public static bool ConsumePointer(out float aim, out bool drop) {
            aim = pointerAim;
            drop = pointerDrop;
            bool moved = hasPointer;
            hasPointer = pointerDrop = false;
            return moved;
        }

        public static void Calibrate() {
            neutral = Accelerometer.current?.acceleration.ReadValue().x ?? 0;
            roll = 0;
            s_SmoothedAccelerometerTiltX = 0;
            shaking = false;
            nextShake = Time.unscaledTime + 0.5f;
            hasPointer = pointerDrop = false;
        }
        static InputAction Submit;
        static bool SupportsMobileMotion;
        static float s_SmoothedAccelerometerTiltX;

        static GameInput() {
            Initialize();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnEnterPlayMode() {
            s_SmoothedAccelerometerTiltX = 0f;
            Initialize();
            Calibrate();
        }

        static void Initialize() {
            var actionsAsset = InputSystem.actions;
            if (actionsAsset == null)
                throw new InvalidOperationException("InputActionAsset not configured.");

            SupportsMobileMotion = Application.isMobilePlatform || Application.isEditor;

            if (SupportsMobileMotion) {
                var accelerometer = Accelerometer.current;
                if (accelerometer != null)
                    InputSystem.EnableDevice(accelerometer);
            }

            if (s_DefaultMap != null)
                s_DefaultMap.Disable();

            s_DefaultMap = actionsAsset.FindActionMap(DefaultMapName);

            Move = FindRequiredAction(s_DefaultMap, "Move");
            Interact = FindRequiredAction(s_DefaultMap, "Interact");
            if (SupportsMobileMotion && MotionGyro.current != null)
                InputSystem.EnableDevice(MotionGyro.current);
            Submit = FindRequiredAction(s_DefaultMap, "Submit");

            s_DefaultMap.Enable();
        }

        static InputAction FindRequiredAction(InputActionMap map, string actionName) {
            return map.FindAction(actionName)
                   ?? throw new InvalidOperationException(
                       $"Required InputAction '{actionName}' missing in map '{map.name}'.");
        }

        public static float GetMoveX() {
            float moveX = Move.ReadValue<Vector2>().x;
            if (Mathf.Abs(moveX) > MoveDeadZone)
                return Mathf.Clamp(moveX, -1f, 1f);

            if (SupportsMobileMotion && Motion) {
                float tiltX = GetAccelerometerTiltXSmoothed();
                if (Mathf.Abs(tiltX) > s_AccelerometerDeadZone)
                    return Mathf.Clamp(tiltX, -1f, 1f);
            }

            return 0f;
        }

        public static bool DropPressedThisFrame() {
            if (Interact.WasPressedThisFrame() || Submit.WasPressedThisFrame() ||
                Keyboard.current?.spaceKey.wasPressedThisFrame == true)
                return true;

            if (!Motion || !SupportsMobileMotion || Accelerometer.current == null) return false;
            float magnitude = Accelerometer.current.acceleration.ReadValue().magnitude;
            if (magnitude < 1.25f) shaking = false;
            if (shaking || magnitude < 1.85f || Time.unscaledTime < nextShake) return false;
            shaking = true;
            nextShake = Time.unscaledTime + 0.6f;
            return true;
        }

        static float GetAccelerometerTiltXSmoothed() {
            var accelerometer = Accelerometer.current;
            if (accelerometer is null)
                return 0f;

            if (!accelerometer.enabled)
                InputSystem.EnableDevice(accelerometer);

            float gravity = accelerometer.acceleration.ReadValue().x - neutral;
            var gyro = MotionGyro.current;
            if (gyro != null && gyro.enabled) {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                roll += gyro.angularVelocity.ReadValue().z * dt;
                roll = Mathf.Lerp(roll, gravity, 1 - Mathf.Exp(-4 * dt));
            } else roll = gravity;
            float rawTiltX = roll / s_AccelerometerScale;
            if (s_InvertAccelerometer)
                rawTiltX *= -1f;

            if (Mathf.Abs(rawTiltX) < s_AccelerometerDeadZone)
                rawTiltX = 0f;

            s_SmoothedAccelerometerTiltX = Mathf.Lerp(s_SmoothedAccelerometerTiltX, rawTiltX, s_AccelerometerSmoothing);
            return s_SmoothedAccelerometerTiltX;
        }

        public static float GetAccelerometerDeadZone() {
            return s_AccelerometerDeadZone;
        }

        public static float GetAccelerometerScale() {
            return s_AccelerometerScale;
        }

        public static float GetAccelerometerSmoothing() {
            return s_AccelerometerSmoothing;
        }

        public static bool IsAccelerometerInverted() {
            return s_InvertAccelerometer;
        }

        public static void ApplyAccelerometerSettings(float deadZone, float scale, float smoothing, bool invert) {
            s_AccelerometerDeadZone = Mathf.Max(0f, deadZone);
            s_AccelerometerScale = Mathf.Max(0.0001f, scale);
            s_AccelerometerSmoothing = Mathf.Clamp01(smoothing);
            s_InvertAccelerometer = invert;
            s_SmoothedAccelerometerTiltX = 0f;
        }

    }
}