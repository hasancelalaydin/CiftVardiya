using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kurye
{
    /// <summary>
    /// Tüm klavye/fare okumaları buradan geçer. Yeni Input System varsa onu,
    /// yoksa eski Input Manager'ı kullanır; oyun kodu hangisinin açık olduğunu bilmez.
    /// </summary>
    public static class GameInput
    {
        /// <summary>Otomatik test / yapay sürücü bu değerleri doldurursa klavye yerine onlar kullanılır.</summary>
        public static bool Override;
        public static float OverrideThrottle, OverrideSteer;
        public static bool OverrideBrake, OverrideBoost;

        public static float Throttle => Override ? OverrideThrottle : Axis(KeyCode.W, KeyCode.UpArrow) - Axis(KeyCode.S, KeyCode.DownArrow);
        public static float Steer => Override ? OverrideSteer : Axis(KeyCode.D, KeyCode.RightArrow) - Axis(KeyCode.A, KeyCode.LeftArrow);
        public static bool Brake => Override ? OverrideBrake : Held(KeyCode.Space);
        public static bool Boost => Override ? OverrideBoost : Held(KeyCode.LeftShift) || Held(KeyCode.RightShift);

        public static bool InteractPressed => Pressed(KeyCode.E);
        public static bool PhonePressed => Pressed(KeyCode.Tab) || Pressed(KeyCode.T);
        public static bool CameraTogglePressed => Pressed(KeyCode.V);
        public static bool PausePressed => Pressed(KeyCode.Escape);
        public static bool MapPressed => Pressed(KeyCode.M);
        public static bool HornPressed => Pressed(KeyCode.H);
        public static bool ResetPressed => Pressed(KeyCode.R);
        public static bool MountPressed => Pressed(KeyCode.F);
        public static bool StarterPressed => Pressed(KeyCode.Q);
        /// <summary>Yürürken koşma (SHIFT).</summary>
        public static bool Run => Boost;

        static float Axis(KeyCode a, KeyCode b) => (Held(a) || Held(b)) ? 1f : 0f;

        public static bool Held(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var key = ToKey(k);
            return key != Key.None && kb[key].isPressed;
#else
            return Input.GetKey(k);
#endif
        }

        public static bool Pressed(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var key = ToKey(k);
            return key != Key.None && kb[key].wasPressedThisFrame;
#else
            return Input.GetKeyDown(k);
#endif
        }

        /// <summary>Eski sistemdeki "Mouse X/Y" eksenine yakın ölçekte fare hareketi.</summary>
        public static Vector2 MouseDelta
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
#else
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
            }
        }

        public static bool RightMouseHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null && m.rightButton.isPressed;
#else
                return Input.GetMouseButton(1);
#endif
            }
        }

        /// <summary>Tekerlek çentiği başına yaklaşık 1.</summary>
        public static float Scroll
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m == null ? 0f : m.scroll.ReadValue().y / 120f;
#else
                return Input.mouseScrollDelta.y;
#endif
            }
        }

#if ENABLE_INPUT_SYSTEM
        static Key ToKey(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.W: return Key.W;
                case KeyCode.A: return Key.A;
                case KeyCode.S: return Key.S;
                case KeyCode.D: return Key.D;
                case KeyCode.E: return Key.E;
                case KeyCode.F: return Key.F;
                case KeyCode.Q: return Key.Q;
                case KeyCode.H: return Key.H;
                case KeyCode.M: return Key.M;
                case KeyCode.R: return Key.R;
                case KeyCode.T: return Key.T;
                case KeyCode.V: return Key.V;
                case KeyCode.UpArrow: return Key.UpArrow;
                case KeyCode.DownArrow: return Key.DownArrow;
                case KeyCode.LeftArrow: return Key.LeftArrow;
                case KeyCode.RightArrow: return Key.RightArrow;
                case KeyCode.Space: return Key.Space;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.RightShift: return Key.RightShift;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.Alpha1: return Key.Digit1;
                case KeyCode.Alpha2: return Key.Digit2;
                case KeyCode.Alpha3: return Key.Digit3;
                case KeyCode.Alpha4: return Key.Digit4;
                case KeyCode.F1: return Key.F1;
                case KeyCode.F12: return Key.F12;
                default: return Key.None;
            }
        }
#endif
    }
}
