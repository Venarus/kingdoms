using System;
using System.Collections.Generic;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Everything the running game needs from the project, filled by the asset pipeline.</summary>
    [CreateAssetMenu(menuName = "KINGDOMS/Game library")]
    public sealed class GameLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string displayName;
            public string category;
            public GameObject prefab;
            public Texture2D icon;
        }

        public List<Entry> entries = new List<Entry>();
        public TextAsset heights;
        public Material water;
        public Material ghost;
        public Material ground;
        public Material puff;
        public Material lava;

        /// <summary>Footprints of castle and landmarks: x, z, size x, size z, yaw in degrees.</summary>
        public List<LandmarkRect> landmarks = new List<LandmarkRect>();
        public List<LandmarkRect> bridges = new List<LandmarkRect>();
        /// <summary>Open places: x, z and radius.</summary>
        public List<Vector3> squares = new List<Vector3>();
        public Vector2 playerStart;
        public Vector2 villageCentre;

        private Dictionary<string, Entry> byId;

        [Serializable]
        public struct LandmarkRect
        {
            public float x;
            public float z;
            public float sizeX;
            public float sizeZ;
            public float yaw;

            public GroundRect ToRect() => new GroundRect(x, z, sizeX, sizeZ, yaw * Math.PI / 180);
        }

        [Serializable]
        private sealed class HeightFile
        {
            public float size;
            public int cells;
            public float waterLevel;
            public int[] centimetres;
        }

        public Entry Find(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, Entry>();
                foreach (Entry entry in entries) byId[entry.id] = entry;
            }
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out Entry found) ? found : null;
        }

        public GameObject Prefab(string id) => Find(id)?.prefab;

        public static string CodeOf(RegionId region) => region.ToString().Substring(0, 3).ToUpperInvariant();

        /// <summary>The same thing as another people makes it, or the Aurenhold one where no own version exists.</summary>
        public string Regional(string id, RegionId region)
        {
            string own = id.Replace("SM_AUR_", $"SM_{CodeOf(region)}_");
            return Find(own) != null ? own : id;
        }

        public Texture2D Icon(string id) => Find(id)?.icon;

        /// <summary>The exported field is right-handed; Unity mirrors X, so every row is read backwards.</summary>
        public MapTerrain CreateTerrain()
        {
            var file = JsonUtility.FromJson<HeightFile>(heights.text);
            int row = file.cells + 1;
            var values = new float[row * row];
            for (int j = 0; j < row; j += 1)
            {
                for (int i = 0; i < row; i += 1) values[j * row + i] = file.centimetres[j * row + (file.cells - i)] / 100f;
            }
            var terrain = new MapTerrain(values, file.cells, file.size, file.waterLevel);
            foreach (LandmarkRect rect in landmarks) terrain.Landmarks.Add(rect.ToRect());
            foreach (LandmarkRect rect in bridges) terrain.Bridges.Add(rect.ToRect());
            foreach (Vector3 square in squares) terrain.Squares.Add((new Core.Point(square.x, square.y), square.z));
            return terrain;
        }
    }
}
