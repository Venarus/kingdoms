using System;
using System.IO;
using Kingdoms.AI;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.SaveSystem;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Owns the running world: start, time, save and load. Views and interface read from here.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameSession : MonoBehaviour
    {
        public const int Player = 0;
        public static readonly float[] Speeds = { 0, 1, 3, 8 };

        [SerializeField] private GameLibrary library;
        [SerializeField] private int seed = 1187;

        private MapTerrain home;

        public static GameSession Instance { get; private set; }

        public GameLibrary Library => library;

        public WorldSimulation World { get; private set; }

        public Realm Realm => World.State.Realms[Player];

        public KingdomState Kingdom => Realm.Kingdom;

        public MapTerrain Terrain => home;

        public BuildingCatalog Catalog { get; private set; }

        /// <summary>Index into Speeds; 0 is pause.</summary>
        public int Speed { get; private set; } = 1;

        public float TimeScale => Speeds[Speed];

        /// <summary>A new world replaced the old one: views must start over.</summary>
        public event Action WorldChanged;

        public static string SaveFolder => Path.Combine(Application.persistentDataPath, "Saves");

        public void Configure(GameLibrary newLibrary)
        {
            library = newLibrary;
        }

        public void SetSpeed(int index)
        {
            Speed = Mathf.Clamp(index, 0, Speeds.Length - 1);
        }

        public void StartNew(int newSeed)
        {
            Prepare();
            var start = new Point(library.playerStart.x, library.playerStart.y);
            Begin(WorldSimulation.NewCampaign((ulong)newSeed, Catalog, TerrainOf, start));
        }

        public void Save(string name)
        {
            Directory.CreateDirectory(SaveFolder);
            string target = Path.Combine(SaveFolder, name + ".kingdom");
            string draft = target + ".tmp";
            File.WriteAllBytes(draft, WorldSave.Write(World.State));
            if (File.Exists(target)) File.Delete(target);
            File.Move(draft, target);
        }

        public bool Exists(string name) => File.Exists(Path.Combine(SaveFolder, name + ".kingdom"));

        public void Load(string name)
        {
            Prepare();
            byte[] data = File.ReadAllBytes(Path.Combine(SaveFolder, name + ".kingdom"));
            Begin(new WorldSimulation(WorldSave.Read(data, Catalog), Catalog, TerrainOf));
        }

        public PlacementResult Place(string buildingId, double x, double z, bool turned)
        {
            return World.Place(Player, buildingId, x, z, turned);
        }

        public Vector3 OnGround(double x, double z)
        {
            return new Vector3((float)x, (float)home.HeightAt(x, z), (float)z);
        }

        private void Awake()
        {
            Instance = this;
            StartNew(seed);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // At most a tenth of a second per frame, so a hiccup does not skip hours.
            World.Advance(Mathf.Min(Time.deltaTime, 0.1f) * TimeScale);
        }

        private void Prepare()
        {
            Catalog ??= AurenholdBuildings.Create();
            home ??= library.CreateTerrain();
        }

        private void Begin(WorldSimulation world)
        {
            World = world;
            _ = new KingdomAi(world);
            WorldChanged?.Invoke();
        }

        private ITerrain TerrainOf(RegionId region)
        {
            return region == RegionId.Aurenhold ? home : new OpenTerrain(region);
        }
    }
}
