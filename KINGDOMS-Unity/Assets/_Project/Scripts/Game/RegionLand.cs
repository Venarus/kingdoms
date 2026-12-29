using Kingdoms.Core;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Shows the hand-made map for Aurenhold and generated meadows for players in other regions.</summary>
    public sealed class RegionLand : MonoBehaviour
    {
        private const int Cells = 100;

        [SerializeField] private GameObject[] aurenhold = new GameObject[0];
        [SerializeField] private Material ground;

        private RegionId? shown;
        private GameObject generated;

        public void Configure(GameObject[] own, Material material)
        {
            aurenhold = own;
            ground = material;
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            if (session == null || shown == session.Region) return;
            shown = session.Region;
            bool own = shown == RegionId.Aurenhold;
            foreach (GameObject part in aurenhold) part.SetActive(own);
            if (generated != null) Destroy(generated);
            if (!own) generated = Create(session.Terrain);
        }

        private GameObject Create(ITerrain terrain)
        {
            int row = Cells + 1;
            var points = new Vector3[row * row];
            var uv = new Vector2[points.Length];
            var colors = new Color[points.Length];
            var index = new int[Cells * Cells * 6];
            float size = 520;
            for (int j = 0; j < row; j += 1)
            {
                for (int i = 0; i < row; i += 1)
                {
                    float x = (i / (float)Cells - 0.5f) * size;
                    float z = (j / (float)Cells - 0.5f) * size;
                    points[j * row + i] = new Vector3(x, (float)terrain.HeightAt(x, z), z);
                    uv[j * row + i] = new Vector2(x, z) / 70;
                    colors[j * row + i] = Color.white;
                }
            }
            int n = 0;
            for (int j = 0; j < Cells; j += 1)
            {
                for (int i = 0; i < Cells; i += 1)
                {
                    int a = j * row + i;
                    foreach (int corner in new[] { a, a + row, a + 1, a + 1, a + row, a + row + 1 }) index[n++] = corner;
                }
            }
            var mesh = new Mesh { name = "Generated land", vertices = points, uv = uv, colors = colors, triangles = index };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var land = new GameObject("Generated land");
            land.AddComponent<MeshFilter>().sharedMesh = mesh;
            land.AddComponent<MeshRenderer>().sharedMaterial = ground;
            return land;
        }
    }
}
