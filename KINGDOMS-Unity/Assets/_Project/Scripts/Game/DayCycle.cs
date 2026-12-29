using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Moves the sun with the game clock. Nights stay bright enough to play.</summary>
    public sealed class DayCycle : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField] private float yaw = 215;

        private const float Sunrise = 5.5f;
        private const float Sunset = 19;

        private static Mood mood = new Mood(Color.white, Color.white);
        private float hour = 9;

        /// <summary>Colours a region lends to its sunlight and its air.</summary>
        public readonly struct Mood
        {
            public readonly Color Sun;
            public readonly Color Air;

            public Mood(Color sun, Color air)
            {
                Sun = sun;
                Air = air;
            }
        }

        public static void SetMood(Mood value)
        {
            mood = value;
        }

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
            // A match lasts many short days; its light only wanders slowly from morning to evening and back.
            if (session.Mode == GameMode.Match) target = 12.4f - 4.6f * Mathf.Cos(session.World.State.Tick * 0.1f / 420 * Mathf.PI);
            if (session.Mode == GameMode.Title) target = 17.1f;
            float gap = Mathf.Repeat(target - hour + 12, 24) - 12;
            hour = Mathf.Repeat(hour + gap * (1 - Mathf.Exp(-3 * Time.unscaledDeltaTime)), 24);
            Apply(hour);
        }

        public void Apply(float time)
        {
            float along = Mathf.Clamp01((time - Sunrise) / (Sunset - Sunrise));
            float height = Mathf.Sin(along * Mathf.PI);
            float light = Mathf.Clamp01(height * 2.4f);
            // One light is the sun by day and the moon by night. It changes over while the sun is low,
            // so that dusk and dawn are never darker than the night itself.
            float night = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Sunrise - 0.4f, Sunrise + 0.8f, time))
                + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Sunset - 0.8f, Sunset + 0.4f, time));
            Quaternion sunward = Quaternion.Euler(Mathf.Lerp(12, 56, height), yaw + Mathf.Lerp(-60, 60, along), 0);
            sun.transform.rotation = Quaternion.Slerp(sunward, Quaternion.Euler(48, yaw + 20, 0), night);
            var noon = new Color(1, 0.95f, 0.86f);
            var dusk = new Color(1, 0.62f, 0.36f);
            var moon = new Color(0.55f, 0.68f, 0.95f);
            sun.color = Color.Lerp(Color.Lerp(dusk, noon, light), moon, night) * mood.Sun;
            sun.intensity = Mathf.Lerp(Mathf.Lerp(1.25f, 1.9f, light), 1.05f, night);
            Color skyDay = new Color(0.56f, 0.66f, 0.8f);
            Color skyNight = new Color(0.36f, 0.44f, 0.64f);
            bool day = night < 0.5f;
            float warmth = Mathf.SmoothStep(0, 1, light);
            RenderSettings.ambientSkyColor = Color.Lerp(skyNight, skyDay, warmth) * Color.Lerp(Color.white, mood.Air, 0.6f);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.36f, 0.38f, 0.5f), new Color(0.58f, 0.58f, 0.55f), warmth);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.21f, 0.22f, 0.28f), new Color(0.32f, 0.31f, 0.24f), warmth);
            Color fog = Color.Lerp(new Color(0.12f, 0.16f, 0.25f), day && light < 0.6f ? new Color(0.86f, 0.7f, 0.56f) : new Color(0.72f, 0.79f, 0.85f), warmth);
            fog *= mood.Air;
            RenderSettings.fogColor = fog;
            if (Camera.main != null) Camera.main.backgroundColor = fog;
        }
    }
}
