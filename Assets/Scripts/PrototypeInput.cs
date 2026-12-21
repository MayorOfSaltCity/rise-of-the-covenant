using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Covenant
{
    internal static class PrototypeInput
    {
        public static bool Key(KeyCode key, bool pressed = false)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            UnityEngine.InputSystem.Controls.KeyControl control = null;
            switch (key)
            {
                case KeyCode.W: control = keyboard.wKey; break;
                case KeyCode.A: control = keyboard.aKey; break;
                case KeyCode.S: control = keyboard.sKey; break;
                case KeyCode.D: control = keyboard.dKey; break;
                case KeyCode.Space: control = keyboard.spaceKey; break;
                case KeyCode.LeftShift: control = keyboard.leftShiftKey; break;
                case KeyCode.E: control = keyboard.eKey; break;
                case KeyCode.M: control = keyboard.mKey; break;
                case KeyCode.F: control = keyboard.fKey; break;
                case KeyCode.Alpha1: control = keyboard.digit1Key; break;
                case KeyCode.Alpha2: control = keyboard.digit2Key; break;
                case KeyCode.R: control = keyboard.rKey; break;
            }
            return control != null && (pressed ? control.wasPressedThisFrame : control.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return pressed ? Input.GetKeyDown(key) : Input.GetKey(key);
#else
            return false;
#endif
        }
        public static Vector2 Movement()
        {
            return Vector2.ClampMagnitude(new Vector2(
                (Key(KeyCode.D) ? 1 : 0) - (Key(KeyCode.A) ? 1 : 0),
                (Key(KeyCode.W) ? 1 : 0) - (Key(KeyCode.S) ? 1 : 0)), 1);
        }
    }
}
