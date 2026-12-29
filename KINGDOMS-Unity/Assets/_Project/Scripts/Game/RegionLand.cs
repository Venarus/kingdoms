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
        private const int Cells = 244;

        [SerializeField] private GameObject[] aurenhold = new GameObject[0];
        [SerializeField] private ScatterField growth;

        private string shown;
        private GameObject generated;
        private float size = 560;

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

        /// <summary>Colour of the dust on this land.</summary>
        public static Color Earth { get; private set; } = new Color(0.45f, 0.38f, 0.28f);

        public void Configure(GameObject[] own, ScatterField field)
        {
            aurenhold = own;
            growth = field;
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            if (session == null) return;
            MatchSettings match = session.Match?.Settings;
            string key = match == null ? session.Land.ToString() : $"{match.Theme} {match.Seed} {match.RealSize} {match.Realms}";
            if (shown == key) return;
            shown = key;
            var terrain = session.Terrain as ILandscape;
            foreach (GameObject part in aurenhold) part.SetActive(terrain == null);
            if (generated != null) Destroy(generated);
            Seat = null;
            growth.kinds.Clear();
            RegionId theme = terrain?.Theme ?? RegionId.Aurenhold;
            Earth = EarthOf(theme);
            if (terrain != null)
            {
                size = (float)terrain.HalfSize * 2 + 360;
                generated = new GameObject($"Land of {session.Land}");
                CreateGround(terrain, session.Library.ground);
                if (terrain.HasWater) CreateWater(terrain, theme == RegionId.Drakhmar ? session.Library.lava : session.Library.water);
                if (terrain is BattlefieldTerrain field) Furnish(session, field);
                else PlaceSeat(session);
                Grow(session, terrain);
            }
            growth.Rebuild();
            DayCycle.SetMood(MoodOf(theme));
        }

        private static Color EarthOf(RegionId theme)
        {
            switch (theme)
            {
                case RegionId.Varkhen: return new Color(0.8f, 0.84f, 0.9f);
                case RegionId.Thalmor: return new Color(0.66f, 0.56f, 0.4f);
                case RegionId.Drakhmar: return new Color(0.26f, 0.2f, 0.18f);
                default: return new Color(0.45f, 0.38f, 0.28f);
            }
        }

        // Bridges, monuments and ruins of the battlefield.
        private void Furnish(GameSession session, BattlefieldTerrain field)
        {
            GameLibrary library = session.Library;
            foreach (GroundRect bridge in field.Bridges)
            {
                GameObject model = Instantiate(library.Prefab("SM_Bridge_Stone_A"), generated.transform);
                float yaw = Mathf.Rad2Deg * Mathf.Asin((float)bridge.Sin);
                model.transform.SetPositionAndRotation(new Vector3((float)bridge.X, 0.5f, (float)bridge.Z), Quaternion.Euler(0, yaw, 0));
                model.transform.localScale = new Vector3((float)bridge.HalfX * 2 / 13, 1.158f, (float)bridge.HalfZ * 2 / 3.6f);
            }
            foreach (Banner banner in session.Match.Banners)
            {
                if (banner.Kind == BannerKind.Crossing) continue;
                Kingdoms.Core.Point place = BattlefieldTerrain.MonumentOf(banner);
                string id = banner.Kind == BannerKind.Iron ? library.Regional("SM_AUR_IronMine_A", field.Theme) : "SM_Ruin_Shrine_A";
                GameObject model = Instantiate(library.Prefab(id), session.OnGround(place.X, place.Z), Quaternion.identity, generated.transform);
                model.transform.localScale = Vector3.one * 0.95f;
            }
            foreach (Kingdoms.Core.Point ruin in field.Ruins) Instantiate(library.Prefab("SM_Ruin_Tower_A"), session.OnGround(ruin.X, ruin.Z), Quaternion.identity, generated.transform);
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

        private void CreateGround(ILandscape terrain, Material material)
        {
            int row = Cells + 1;
            var points = new Vector3[row * row];
            var uv = new Vector2[points.Length];
            var colors = new Color[points.Length];
            for (int j = 0; j < row; j += 1)
            {
                for (int i = 0; i < row; i += 1)
                {
                    float x = (i / (float)Cells - 0.5f) * size;
                    float z = (j / (float)Cells - 0.5f) * size;
                    points[j * row + i] = new Vector3(x, (float)terrain.HeightAt(x, z), z);
                    uv[j * row + i] = new Vector2(x, z) / 70;
                    colors[j * row + i] = GroundColor(terrain, x, z, points[j * row + i].y);
                }
            }
            Show("Ground", Grid(points, uv, colors), material);
        }

        private void CreateWater(ILandscape terrain, Material material)
        {
            const int Steps = 40;
            int row = Steps + 1;
            var points = new Vector3[row * row];
            var uv = new Vector2[points.Length];
            var colors = new Color[points.Length];
            for (int n = 0; n < points.Length; n += 1)
            {
                points[n] = new Vector3((n % row / (float)Steps - 0.5f) * size, (float)terrain.WaterLevel, (n / row / (float)Steps - 0.5f) * size);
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

        private static Color GroundColor(ILandscape terrain, float x, float z, float height)
        {
            float slope = Slope(terrain, x, z);
            float broad = Mathf.PerlinNoise(x * 0.021f + 31, z * 0.021f + 17);
            float fine = Mathf.PerlinNoise(x * 0.09f + 5, z * 0.09f + 71);
            float road = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 3.4f, (float)terrain.RoadDistance(x, z) + (fine - 0.5f) * 1.6f));
            // Trodden earth where the town stands.
            float town = (1 - Mathf.InverseLerp(-2, 26, (float)terrain.TownDistance(x, z) + (fine - 0.5f) * 22)) * 0.45f;
            float wood = (float)terrain.WoodAt(x, z);
            Color ground = Bare(terrain, x, z, height, slope, broad, fine, road, town);
            // Leaves and needles darken the floor of the woods, wet earth the banks.
            ground = Color.Lerp(ground, ground * 0.55f, wood * 0.75f);
            if (terrain.HasWater && terrain.Theme != RegionId.Drakhmar)
            {
                float bank = 1 - Mathf.InverseLerp(0.25f, 1.7f, height - (float)terrain.WaterLevel + (fine - 0.5f) * 0.8f);
                ground = Color.Lerp(ground, terrain.Theme == RegionId.Thalmor ? Rgb(0.6f, 0.5f, 0.35f) : Rgb(0.21f, 0.18f, 0.13f), bank * 0.85f);
            }
            return ground;
        }

        private static Color Bare(ILandscape terrain, float x, float z, float height, float slope, float broad, float fine, float road, float town)
        {
            Color result;
            switch (terrain.Theme)
            {
                case RegionId.Varkhen:
                    result = Color.Lerp(Rgb(0.74f, 0.8f, 0.88f), Rgb(0.56f, 0.63f, 0.74f), broad);
                    result = Color.Lerp(result, Rgb(0.2f, 0.19f, 0.12f), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.62f, 0.8f, fine * 0.45f + broad * 0.6f)) * 0.75f);
                    result = Color.Lerp(result, Rgb(0.19f, 0.21f, 0.25f), Mathf.InverseLerp(0.55f, 0.95f, slope + (fine - 0.5f) * 0.3f));
                    return Color.Lerp(result, Rgb(0.25f, 0.2f, 0.16f), Mathf.Max(road * 0.9f, town * 0.8f));
                case RegionId.Aurenhold:
                    result = Color.Lerp(Rgb(0.13f, 0.19f, 0.05f), Rgb(0.29f, 0.32f, 0.1f), Mathf.Clamp01(broad * 0.9f + fine * 0.25f));
                    result = Color.Lerp(result, Rgb(0.4f, 0.36f, 0.17f), Mathf.InverseLerp(0.62f, 0.9f, fine * 0.5f + broad * 0.6f) * 0.6f);
                    result = Color.Lerp(result, Rgb(0.33f, 0.3f, 0.25f), Mathf.InverseLerp(0.5f, 0.85f, slope + (fine - 0.5f) * 0.25f));
                    return Color.Lerp(result, Rgb(0.42f, 0.32f, 0.2f), Mathf.Max(road, town * 0.8f));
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
                    result = Color.Lerp(result, Rgb(0.14f, 0.085f, 0.06f), Mathf.InverseLerp(0.55f, 0.85f, fine) * 0.4f);
                    result = Color.Lerp(result, Rgb(0.04f, 0.037f, 0.04f), Mathf.InverseLerp(0.5f, 0.9f, slope));
                    float glow = 1 - Mathf.InverseLerp(0.05f, 0.75f, height - (float)terrain.WaterLevel);
                    result = Color.Lerp(result, Rgb(0.42f, 0.11f, 0.03f), glow * 0.8f);
                    return Color.Lerp(result, Rgb(0.2f, 0.175f, 0.16f), Mathf.Max(road, town * 0.8f));
            }
        }

        private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1);

        private static float Slope(ILandscape terrain, float x, float z)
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
                case RegionId.Aurenhold:
                    return new[] { Tree("SM_Tree_Oak_A", 420, 0.75f, 1.2f, 0.5f), Tree("SM_Tree_Linden_A", 260, 0.75f, 1.25f, 0.5f), Tree("SM_Tree_Pine_A", 260, 0.7f, 1.15f, 0.6f), Low("SM_Bush_A", 360, 0.6f, 1.4f), Stone("SM_Rock_A", 130, 0.4f, 1.8f), Low("SM_Grass_A", 2600, 0.8f, 1.6f) };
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

        private void Grow(GameSession session, ILandscape terrain)
        {
            var random = new System.Random(4000 + (int)terrain.Theme);
            var field = terrain as BattlefieldTerrain;
            float half = (float)terrain.HalfSize;
            float Range(float from, float to) => from + (float)random.NextDouble() * (to - from);
            foreach (Plant plant in PlantsOf(terrain.Theme))
            {
                bool tree = plant.CullRange > 500;
                bool low = plant.CullRange < 200;
                float reach = low ? half + 12 : half + 145;
                var instances = new List<float>();
                // A larger field needs more of everything.
                int count = field == null ? plant.Count : Mathf.RoundToInt(plant.Count * Mathf.Pow(half / 105, 2) * (tree ? 1.25f : 1));
                int tries = count * 14;
                for (int placed = 0; placed < count && tries > 0; tries -= 1)
                {
                    float x = Range(-reach, reach);
                    float z = Range(-reach, reach);
                    if (field != null)
                    {
                        bool outside = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > half;
                        float wood = (float)field.WoodAt(x, z);
                        // Trees stand where the simulation knows a wood. Open ground really is open.
                        if (tree && !outside && wood < 0.5f) continue;
                        if (tree && outside && (random.NextDouble() < 0.35 || z > half + 30 && random.NextDouble() < 0.6)) continue;
                        if (!tree && wood > 0.5f && random.NextDouble() < 0.4) continue;
                        if (field.TownDistance(x, z) < (low ? 2 : 14) || field.RoadDistance(x, z) < 3 || field.RiverDistance(x, z) < (tree ? 11 : 6)) continue;
                        if (field.IsBlocked(x, z) || Mathf.Sqrt(x * x + z * z) < 10) continue;
                    }
                    else
                    {
                        float far = Mathf.Sqrt(x * x + z * z);
                        if (tree && far < 34 || !low && far < 26) continue;
                        // The side of the camera stays open, so that trees do not stand in the picture.
                        if (tree && z > 60 && Mathf.Abs(x) < 90 && random.NextDouble() < 0.7) continue;
                        if (RegionTerrain.DistanceToSeat(x, z) < (low ? 1 : 5) || terrain.RoadDistance(x, z) < (tree ? 5 : 3)) continue;
                    }
                    float height = (float)terrain.HeightAt(x, z);
                    if (terrain.HasWater && height < terrain.WaterLevel + 0.7) continue;
                    if (Slope(terrain, x, z) > (tree ? 0.85f : 1.1f)) continue;
                    float grove = Mathf.PerlinNoise(x * 0.028f + plant.Id.Length * 7, z * 0.028f + 3);
                    if (field == null && random.NextDouble() < plant.Grouped * Mathf.InverseLerp(0.62f, 0.34f, grove)) continue;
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
