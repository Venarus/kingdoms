using System.Collections.Generic;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Shows the land the player rules: the hand-made map for Aurenhold, and for the other regions ground,
    /// water, the ruler's seat and wild growth made from their terrain formulas. Runs before the buildings,
    /// which clear the plants under their sites.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RegionLand : MonoBehaviour
    {
        private const int Cells = 220;
        private const float Size = 560;

        [SerializeField] private GameObject[] aurenhold = new GameObject[0];
        [SerializeField] private ScatterField growth;

        private RegionId? shown;
        private GameObject generated;

        private struct Plant
        {
            public string Id;
            public int Count;
            public float Smallest;
            public float Largest;

            /// <summary>Plants of one kind stand in groves; 0 spreads them evenly.</summary>
            public float Grouped;
            public float NearRange;
            public float CullRange;
        }

        public GameObject Seat { get; private set; }

        public void Configure(GameObject[] own, ScatterField field)
        {
            aurenhold = own;
            growth = field;
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            if (session == null || shown == session.Region) return;
            shown = session.Region;
            var terrain = session.Terrain as RegionTerrain;
            foreach (GameObject part in aurenhold) part.SetActive(terrain == null);
            if (generated != null) Destroy(generated);
            Seat = null;
            growth.kinds.Clear();
            if (terrain != null)
            {
                generated = new GameObject($"Land of {shown}");
                CreateGround(terrain, session.Library.ground);
                if (terrain.HasWater) CreateWater(terrain, shown == RegionId.Drakhmar ? session.Library.lava : session.Library.water);
                PlaceSeat(session);
                Grow(session, terrain);
            }
            growth.Rebuild();
            DayCycle.SetMood(MoodOf(session.Region));
        }

        private static DayCycle.Mood MoodOf(RegionId region)
        {
            switch (region)
            {
                case RegionId.Varkhen: return new DayCycle.Mood(new Color(0.9f, 0.96f, 1.06f), new Color(1.02f, 1.05f, 1.1f));
                case RegionId.Thalmor: return new DayCycle.Mood(new Color(1.04f, 1.02f, 0.98f), new Color(0.94f, 1.03f, 1.08f));
                case RegionId.Eldraeth: return new DayCycle.Mood(new Color(1, 1, 0.88f), new Color(0.92f, 1.02f, 0.84f));
                case RegionId.Drakhmar: return new DayCycle.Mood(new Color(1.02f, 0.86f, 0.74f), new Color(0.78f, 0.62f, 0.55f));
                default: return new DayCycle.Mood(Color.white, Color.white);
            }
        }

        private void CreateGround(RegionTerrain terrain, Material material)
        {
            int row = Cells + 1;
            var points = new Vector3[row * row];
            var uv = new Vector2[points.Length];
            var colors = new Color[points.Length];
            for (int j = 0; j < row; j += 1)
            {
                for (int i = 0; i < row; i += 1)
                {
                    float x = (i / (float)Cells - 0.5f) * Size;
                    float z = (j / (float)Cells - 0.5f) * Size;
                    points[j * row + i] = new Vector3(x, (float)terrain.HeightAt(x, z), z);
                    uv[j * row + i] = new Vector2(x, z) / 70;
                    colors[j * row + i] = GroundColor(terrain, x, z, points[j * row + i].y);
                }
            }
            Show("Ground", Grid(points, uv, colors), material);
        }

        private void CreateWater(RegionTerrain terrain, Material material)
        {
            const int Steps = 40;
            int row = Steps + 1;
            var points = new Vector3[row * row];
            var uv = new Vector2[points.Length];
            var colors = new Color[points.Length];
            for (int n = 0; n < points.Length; n += 1)
            {
                points[n] = new Vector3((n % row / (float)Steps - 0.5f) * Size, (float)terrain.WaterLevel, (n / row / (float)Steps - 0.5f) * Size);
                uv[n] = new Vector2(points[n].x, points[n].z) / 10;
                colors[n] = Color.white;
            }
            MeshRenderer water = Show("Water", Grid(points, uv, colors), material);
            water.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private MeshRenderer Show(string title, Mesh mesh, Material material)
        {
            var part = new GameObject(title);
            part.transform.SetParent(generated.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = part.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            return look;
        }

        /// <summary>Square sheet of points given row by row.</summary>
        private static Mesh Grid(Vector3[] points, Vector2[] uv, Color[] colors)
        {
            int row = Mathf.RoundToInt(Mathf.Sqrt(points.Length));
            int cells = row - 1;
            var index = new int[cells * cells * 6];
            int n = 0;
            for (int j = 0; j < cells; j += 1)
            {
                for (int i = 0; i < cells; i += 1)
                {
                    int a = j * row + i;
                    index[n++] = a;
                    index[n++] = a + row;
                    index[n++] = a + 1;
                    index[n++] = a + 1;
                    index[n++] = a + row;
                    index[n++] = a + row + 1;
                }
            }
            var mesh = new Mesh { name = "Generated sheet", vertices = points, uv = uv, colors = colors, triangles = index };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private void PlaceSeat(GameSession session)
        {
            GameObject prefab = session.Library.Prefab($"SM_{GameLibrary.CodeOf(session.Region)}_Stronghold_A");
            if (prefab == null) return;
            Seat = Instantiate(prefab, session.OnGround(RegionTerrain.SeatX, RegionTerrain.SeatZ), Quaternion.identity, generated.transform);
            Seat.name = "Seat of the ruler";
        }

        // ---- colours of the ground (linear, multiplied with a pale texture) ----------

        private static Color GroundColor(RegionTerrain terrain, float x, float z, float height)
        {
            float slope = Slope(terrain, x, z);
            float broad = Mathf.PerlinNoise(x * 0.021f + 31, z * 0.021f + 17);
            float fine = Mathf.PerlinNoise(x * 0.09f + 5, z * 0.09f + 71);
            float road = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 3.4f, (float)terrain.RoadDistance(x, z) + (fine - 0.5f) * 1.6f));
            // Trodden earth where the town stands.
            float town = (1 - Mathf.InverseLerp(12, 40, Mathf.Sqrt(x * x + z * z) + (fine - 0.5f) * 22)) * 0.45f;
            Color result;
            switch (terrain.Region)
            {
                case RegionId.Varkhen:
                    result = Color.Lerp(Rgb(0.74f, 0.8f, 0.88f), Rgb(0.56f, 0.63f, 0.74f), broad);
                    result = Color.Lerp(result, Rgb(0.2f, 0.19f, 0.12f), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.62f, 0.8f, fine * 0.45f + broad * 0.6f)) * 0.75f);
                    result = Color.Lerp(result, Rgb(0.19f, 0.21f, 0.25f), Mathf.InverseLerp(0.55f, 0.95f, slope + (fine - 0.5f) * 0.3f));
                    return Color.Lerp(result, Rgb(0.25f, 0.2f, 0.16f), Mathf.Max(road * 0.9f, town * 0.8f));
                case RegionId.Thalmor:
                    result = Color.Lerp(Rgb(0.2f, 0.27f, 0.09f), Rgb(0.4f, 0.37f, 0.16f), Mathf.Clamp01(broad * 1.2f - 0.1f));
                    result = Color.Lerp(result, Rgb(0.42f, 0.38f, 0.31f), Mathf.InverseLerp(0.4f, 0.75f, slope));
                    float shore = 1 - Mathf.InverseLerp(0.5f, 2.2f, height - (float)terrain.WaterLevel + (fine - 0.5f));
                    result = Color.Lerp(result, Rgb(0.66f, 0.55f, 0.38f), shore);
                    return Color.Lerp(result, Rgb(0.48f, 0.39f, 0.27f), Mathf.Max(road, town));
                case RegionId.Eldraeth:
                    result = Color.Lerp(Rgb(0.07f, 0.13f, 0.035f), Rgb(0.18f, 0.23f, 0.06f), Mathf.Clamp01(broad * 0.8f + fine * 0.35f));
                    result = Color.Lerp(result, Rgb(0.29f, 0.2f, 0.06f), Mathf.InverseLerp(0.6f, 0.85f, fine) * 0.5f);
                    result = Color.Lerp(result, Rgb(0.17f, 0.18f, 0.12f), Mathf.InverseLerp(0.6f, 0.95f, slope));
                    return Color.Lerp(result, Rgb(0.24f, 0.18f, 0.1f), Mathf.Max(road * 0.85f, town * 0.55f));
                default:
                    result = Color.Lerp(Rgb(0.055f, 0.05f, 0.05f), Rgb(0.13f, 0.11f, 0.1f), broad);
                    result = Color.Lerp(result, Rgb(0.17f, 0.075f, 0.04f), Mathf.InverseLerp(0.55f, 0.85f, fine) * 0.6f);
                    result = Color.Lerp(result, Rgb(0.04f, 0.037f, 0.04f), Mathf.InverseLerp(0.5f, 0.9f, slope));
                    float glow = 1 - Mathf.InverseLerp(0.1f, 1.5f, height - (float)terrain.WaterLevel);
                    result = Color.Lerp(result, Rgb(0.42f, 0.11f, 0.03f), glow * 0.8f);
                    return Color.Lerp(result, Rgb(0.2f, 0.175f, 0.16f), Mathf.Max(road, town * 0.8f));
            }
        }

        private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1);

        private static float Slope(RegionTerrain terrain, float x, float z)
        {
            float dx = (float)(terrain.HeightAt(x + 1.2, z) - terrain.HeightAt(x - 1.2, z)) / 2.4f;
            float dz = (float)(terrain.HeightAt(x, z + 1.2) - terrain.HeightAt(x, z - 1.2)) / 2.4f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ---- growth ------------------------------------------------------------------

        private static Plant[] PlantsOf(RegionId region)
        {
            Plant Tree(string id, int count, float small, float large, float grouped) => new Plant { Id = id, Count = count, Smallest = small, Largest = large, Grouped = grouped, NearRange = 85, CullRange = 900 };
            Plant Stone(string id, int count, float small, float large) => new Plant { Id = id, Count = count, Smallest = small, Largest = large, Grouped = 0.4f, NearRange = 65, CullRange = 420 };
            Plant Low(string id, int count, float small, float large) => new Plant { Id = id, Count = count, Smallest = small, Largest = large, Grouped = 0.3f, NearRange = 60, CullRange = 150 };
            switch (region)
            {
                case RegionId.Varkhen:
                    return new[] { Tree("SM_Tree_Snowpine_A", 620, 0.75f, 1.25f, 0.8f), Tree("SM_Tree_Snowpine_B", 380, 0.6f, 1.2f, 0.6f), Stone("SM_Rock_Frost_A", 170, 0.5f, 2.6f) };
                case RegionId.Thalmor:
                    return new[] { Tree("SM_Tree_Stonepine_A", 210, 0.75f, 1.2f, 0.7f), Tree("SM_Tree_Cypress_A", 190, 0.7f, 1.2f, 0.6f), Low("SM_Bush_A", 260, 0.6f, 1.3f), Stone("SM_Rock_Coast_A", 190, 0.4f, 2), Low("SM_Grass_A", 1900, 0.8f, 1.5f) };
                case RegionId.Eldraeth:
                    return new[] { Tree("SM_Tree_Golden_A", 430, 0.75f, 1.25f, 0.6f), Tree("SM_Tree_Elder_A", 150, 0.8f, 1.2f, 0.4f), Tree("SM_Tree_Oak_B", 180, 0.8f, 1.2f, 0.7f), Low("SM_Bush_A", 320, 0.6f, 1.4f), Stone("SM_Rock_Moss_A", 130, 0.5f, 2), Low("SM_Grass_A", 2200, 0.9f, 1.7f) };
                default:
                    return new[] { Tree("SM_Tree_Dead_A", 170, 0.8f, 1.4f, 0.5f), Tree("SM_Tree_Dead_B", 140, 0.7f, 1.4f, 0.4f), Stone("SM_Rock_Basalt_A", 170, 0.7f, 2.4f), Stone("SM_Rock_Basalt_B", 200, 0.6f, 1.6f) };
            }
        }

        private void Grow(GameSession session, RegionTerrain terrain)
        {
            var random = new System.Random(4000 + (int)terrain.Region);
            float Range(float from, float to) => from + (float)random.NextDouble() * (to - from);
            foreach (Plant plant in PlantsOf(terrain.Region))
            {
                bool tree = plant.CullRange > 500;
                bool low = plant.CullRange < 200;
                float reach = low ? 110 : 245;
                var instances = new List<float>();
                int tries = plant.Count * 12;
                for (int placed = 0; placed < plant.Count && tries > 0; tries -= 1)
                {
                    float x = Range(-reach, reach);
                    float z = Range(-reach, reach);
                    float far = Mathf.Sqrt(x * x + z * z);
                    if (tree && far < 34 || !low && far < 26) continue;
                    // The side of the camera stays open, so that trees do not stand in the picture.
                    if (tree && z > 60 && Mathf.Abs(x) < 90 && random.NextDouble() < 0.7) continue;
                    if (RegionTerrain.DistanceToSeat(x, z) < (low ? 1 : 5) || terrain.RoadDistance(x, z) < (tree ? 5 : 3)) continue;
                    float height = (float)terrain.HeightAt(x, z);
                    if (terrain.HasWater && height < terrain.WaterLevel + 0.7) continue;
                    if (Slope(terrain, x, z) > (tree ? 0.85f : 1.1f)) continue;
                    float grove = Mathf.PerlinNoise(x * 0.028f + plant.Id.Length * 7, z * 0.028f + 3);
                    if (random.NextDouble() < plant.Grouped * Mathf.InverseLerp(0.62f, 0.34f, grove)) continue;
                    instances.Add(x);
                    instances.Add(height);
                    instances.Add(z);
                    instances.Add(Range(0, 360));
                    instances.Add(Range(plant.Smallest, plant.Largest));
                    placed += 1;
                }
                ScatterField.Kind kind = ScatterField.KindOf(plant.Id, session.Library.Prefab(plant.Id), instances.ToArray());
                kind.nearRange = plant.NearRange;
                kind.farRange = plant.NearRange * 2;
                kind.cullRange = plant.CullRange;
                kind.castShadows = !plant.Id.Contains("Grass");
                growth.kinds.Add(kind);
            }
        }
    }
}
