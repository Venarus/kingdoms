using Kingdoms.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kingdoms.Game
{
    /// <summary>Feeds keyboard, mouse and screen edges to the camera rig and places the camera.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class StrategyCamera : MonoBehaviour
    {
        [SerializeField] private float edgeMargin = 10;
        [SerializeField] private float rotationSpeed = 85;

        private float ground;

        public RtsCameraRig Rig { get; } = new RtsCameraRig(98);

        public bool EdgeScrolling { get; set; } = true;

        /// <summary>Set while the pointer is over the interface, so the wheel scrolls lists instead.</summary>
        public bool PointerBusy { get; set; }

        /// <summary>Set while a text field has the keyboard.</summary>
        public bool KeyboardBusy { get; set; }

        public void Focus(Vector3 point, float distance)
        {
            Rig.JumpTo(point.x, point.z, Rig.YawDegrees, distance);
            ground = point.y;
        }

        private void Start()
        {
            GameSession session = GameSession.Instance;
            if (session == null) return;
            Vector2 centre = session.Library.villageCentre;
            Rig.JumpTo(centre.x, centre.y, 205, 95);
            ground = (float)session.Terrain.HeightAt(centre.x, centre.y);
            session.WorldChanged += ShowKingdom;
            Apply();
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= ShowKingdom;
        }

        // A player in another region starts at the own warehouse.
        private void ShowKingdom()
        {
            GameSession session = GameSession.Instance;
            Core.Building store = session.Kingdom.Buildings.Find(b => b.IsWarehouse);
            if (session.Region != World.RegionId.Aurenhold && store != null) Focus(session.OnGround(store.X, store.Z), 95);
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            float right = 0;
            float forward = 0;
            if (keyboard != null && !KeyboardBusy)
            {
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) right += 1;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) right -= 1;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) forward += 1;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) forward -= 1;
                if (keyboard.qKey.isPressed) Rig.Rotate(rotationSpeed * dt);
                if (keyboard.eKey.isPressed) Rig.Rotate(-rotationSpeed * dt);
            }
            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                if (mouse.middleButton.isPressed) Rig.Rotate(mouse.delta.ReadValue().x * 0.25);
                else if (EdgeScrolling && Application.isFocused)
                {
                    right += RtsCameraRig.EdgeScroll(pointer.x, Screen.width, edgeMargin);
                    forward += RtsCameraRig.EdgeScroll(pointer.y, Screen.height, edgeMargin);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (!PointerBusy && Mathf.Abs(wheel) > 0.01f) Rig.Zoom(Mathf.Clamp(wheel, -1, 1));
            }
            Rig.Pan(Mathf.Clamp(right, -1, 1), Mathf.Clamp(forward, -1, 1), dt);
            Rig.Update(dt);
            GameSession session = GameSession.Instance;
            if (session != null) ground = Mathf.Lerp(ground, Mathf.Max(0, (float)session.Terrain.HeightAt(Rig.X, Rig.Z)), 1 - Mathf.Exp(-4 * dt));
            Apply();
        }

        private void Apply()
        {
            CameraPose pose = Rig.GetPose(ground);
            transform.SetPositionAndRotation(
                new Vector3((float)pose.X, (float)pose.Y, (float)pose.Z),
                Quaternion.Euler((float)pose.PitchDegrees, (float)pose.YawDegrees, 0));
        }
    }
}
