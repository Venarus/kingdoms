using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Colours that tell the players of a match apart, even when two rule the same people.</summary>
    public static class Heraldry
    {
        private static readonly Color[] Colors =
        {
            new Color(0.16f, 0.42f, 0.95f),
            new Color(0.86f, 0.13f, 0.1f),
            new Color(0.13f, 0.62f, 0.24f),
            new Color(0.95f, 0.72f, 0.1f),
            new Color(0.55f, 0.22f, 0.78f),
            new Color(0.08f, 0.68f, 0.72f),
            new Color(0.95f, 0.45f, 0.1f),
            new Color(0.9f, 0.4f, 0.65f),
        };

        public static Color Neutral => new Color(0.82f, 0.8f, 0.74f);

        public static Color Of(int realmId) => realmId < 0 ? Neutral : Colors[realmId % Colors.Length];
    }
}
