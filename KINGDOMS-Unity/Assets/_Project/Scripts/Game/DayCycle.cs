using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Moves the sun with the game clock. Nights stay bright enough to play.</summary>
    public sealed class DayCycle : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField] private float yaw = 215;

        private float hour = 9;

        public void Configure(Light light)
        {
            sun = light;
        }

        public float ShownHour => hour;

        private void Update()
        {
            GameSession session = GameSession.Instance;
            if (session == null || sun == null) return;
            float ticks = session.World.State.Tick % World.WorldSimulation.TicksPerHour / (float)World.WorldSimulation.TicksPerHour;
            float target = session.Kingdom.HourOfDay + ticks;
            float gap = Mathf.Repeat(target - hour + 12, 24) - 12;
            hour = Mathf.Repeat(hour + gap * (1 - Mathf.Exp(-3 * Time.unscaledDeltaTime)), 24);
            Apply(hour);
        }

        public void Apply(float time)
        {
            float height = Mathf.Sin((time - 5.5f) / 13.5f * Mathf.PI);
            bool day = time > 5.5f && time < 19;
            float light = day ? Mathf.Clamp01(height * 2.4f) : 0;
            float pitch = day ? Mathf.Lerp(12, 56, Mathf.Clamp01(height)) : 48;
            float turn = day ? Mathf.Lerp(-60, 60, (time - 5.5f) / 13.5f) : 20;
            sun.transform.rotation = Quaternion.Euler(pitch, yaw + turn, 0);
            var noon = new Color(1, 0.95f, 0.86f);
            var dusk = new Color(1, 0.62f, 0.36f);
            var moon = new Color(0.55f, 0.68f, 0.95f);
            sun.color = day ? Color.Lerp(dusk, noon, light) : moon;
            sun.intensity = day ? Mathf.Lerp(0.9f, 1.9f, light) : 0.95f;
            Color skyDay = new Color(0.56f, 0.66f, 0.8f);
            Color skyNight = new Color(0.3f, 0.37f, 0.56f);
            float warmth = Mathf.SmoothStep(0, 1, light);
            RenderSettings.ambientSkyColor = Color.Lerp(skyNight, skyDay, warmth);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.3f, 0.32f, 0.42f), new Color(0.58f, 0.58f, 0.55f), warmth);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.18f, 0.19f, 0.24f), new Color(0.32f, 0.31f, 0.24f), warmth);
            Color fog = Color.Lerp(new Color(0.12f, 0.16f, 0.25f), day && light < 0.6f ? new Color(0.86f, 0.7f, 0.56f) : new Color(0.72f, 0.79f, 0.85f), warmth);
            RenderSettings.fogColor = fog;
            if (Camera.main != null) Camera.main.backgroundColor = fog;
        }
    }
}
