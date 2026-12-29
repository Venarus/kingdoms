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
            session.WorldChanged += ShowKingdom;
            ShowKingdom();
            Apply();
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= ShowKingdom;
        }

        // Every new game begins with a look at the own town.
        private void ShowKingdom()
        {
            GameSession session = GameSession.Instance;
            if (session.Corrected) return;
            Rig.Bounds = session.Terrain.HalfSize;
            Core.Building store = session.Kingdom.Buildings.Find(b => b.IsWarehouse);
            if (session.Mode == GameMode.Match && store != null)
            {
                Rig.JumpTo(store.X, store.Z + store.SizeZ / 2 + 6, 205, 105);
                ground = (float)session.Terrain.HeightAt(Rig.X, Rig.Z);
            }
            else if (session.Land == World.RegionId.Aurenhold)
            {
                Vector2 centre = session.Library.villageCentre;
                Rig.JumpTo(centre.x, centre.y, 205, 95);
                ground = (float)session.Terrain.HeightAt(centre.x, centre.y);
            }
            else if (store != null) Focus(session.OnGround(store.X, store.Z), 95);
        }

        // Slow flight around the castle behind the main menu.
        private void Drift()
        {
            float t = Time.unscaledTime * 0.035f;
            Vector3 centre = new Vector3(0, 9, -12);
            float yaw = 205 + 34 * Mathf.Sin(t);
            Quaternion look = Quaternion.Euler(19 + 3 * Mathf.Sin(t * 0.7f), yaw, 0);
            transform.SetPositionAndRotation(centre + new Vector3(-9, 0, 0) - look * Vector3.forward * (92 + 10 * Mathf.Sin(t * 1.3f)), look);
        }

        private void LateUpdate()
        {
            if (GameSession.Instance != null && GameSession.Instance.Mode == GameMode.Title)
            {
                Drift();
                return;
            }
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
            Vector3 tremble = Effects.Instance != null ? Random.insideUnitSphere * (Effects.Instance.Shake * 0.5f) : Vector3.zero;
            transform.SetPositionAndRotation(
                new Vector3((float)pose.X, (float)pose.Y, (float)pose.Z) + tremble,
                Quaternion.Euler((float)pose.PitchDegrees, (float)pose.YawDegrees, 0));
        }
    }
}
