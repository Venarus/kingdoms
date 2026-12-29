// Signatures of the Input System the game uses, only for the offline compile check.
using UnityEngine;

namespace UnityEngine.InputSystem
{
    public sealed class ButtonStub
    {
        public bool isPressed;
        public bool wasPressedThisFrame;
        public bool wasReleasedThisFrame;
    }

    public sealed class VectorStub
    {
        public Vector2 ReadValue() => default;
    }

    public sealed class Mouse
    {
        public static Mouse current;
        public VectorStub position, delta, scroll;
        public ButtonStub leftButton, rightButton, middleButton;
    }

    public sealed class Keyboard
    {
        public static Keyboard current;
        public ButtonStub dKey, aKey, wKey, sKey, qKey, eKey, rKey, bKey, rightArrowKey, leftArrowKey, upArrowKey, downArrowKey, escapeKey, spaceKey, shiftKey, ctrlKey, digit1Key, digit2Key, digit3Key, fKey, gKey, hKey, xKey, tKey, yKey, tabKey;
        public ButtonStub this[Key key] => null;
    }

    public enum Key
    {
        Digit1,
    }
}
