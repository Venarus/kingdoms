using System;
using System.IO;
using Kingdoms.AI;
using Kingdoms.Core;
using Kingdoms.Multiplayer;
using Kingdoms.SaveSystem;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Owns the running world: start, time, save, load and matches with other players.
    /// All decisions of the player pass through Issue, alone and in a match.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameSession : MonoBehaviour
    {
        public const int DefaultPort = 27960;
        public static readonly float[] Speeds = { 0, 1, 3, 8 };

        [SerializeField] private GameLibrary library;
        [SerializeField] private int seed = 1187;

        private MapTerrain home;
        private MatchServer server;
        private MatchClient client;

        public static GameSession Instance { get; private set; }

        /// <summary>Kingdom of the person at this computer.</summary>
        public static int Player { get; private set; }

        public GameLibrary Library => library;

        public WorldSimulation World { get; private set; }

        public Realm Realm => World.State.Realms[Player];

        public RegionId Region => Realm.Region;

        public KingdomState Kingdom => Realm.Kingdom;

        public ITerrain Terrain => World.Terrain(Region);

        public BuildingCatalog Catalog { get; private set; }

        public bool InMatch => client != null;

        public bool IsHost => server != null;

        public int ConnectedPlayers => server?.Connected ?? 0;

        /// <summary>State of the connection for the interface, empty when all is well.</summary>
        public string MatchMessage { get; private set; } = string.Empty;

        /// <summary>Index into Speeds; 0 is pause. Matches always run at normal speed.</summary>
        public int Speed { get; private set; } = 1;

        public float TimeScale => InMatch ? 1 : Speeds[Speed];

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

        /// <summary>Alone the command acts at once. In a match it goes to the server and acts in the next turn.</summary>
        public bool Issue(Command command)
        {
            command.RealmId = Player;
            if (client == null) return command.Apply(World);
            client.Send(command);
            return true;
        }

        public void StartNew(int newSeed, RegionId region = RegionId.Aurenhold)
        {
            LeaveMatch();
            Prepare();
            Begin(WorldSimulation.NewCampaign((ulong)newSeed, Catalog, TerrainOf, Start, region), 0);
            _ = new KingdomAi(World);
        }

        public void Save(string name)
        {
            WriteFile(Path.Combine(SaveFolder, name + ".kingdom"), WorldSave.Write(World.State));
            if (server != null) WriteFile(Path.Combine(SaveFolder, name + ".match"), server.Save());
        }

        public bool Exists(string name) => File.Exists(Path.Combine(SaveFolder, name + ".kingdom"));

        public void Load(string name)
        {
            Prepare();
            WorldState state = WorldSave.Read(File.ReadAllBytes(Path.Combine(SaveFolder, name + ".kingdom")), Catalog);
            LeaveMatch();
            Begin(new WorldSimulation(state, Catalog, TerrainOf), 0);
            _ = new KingdomAi(World);
        }

        /// <summary>Opens a match on this computer and takes the first kingdom.</summary>
        public void Host(string playerName, int players, int port = DefaultPort)
        {
            LeaveMatch();
            Prepare();
            server = new MatchServer(port, players, (ulong)Environment.TickCount, Catalog, TerrainOf, Start);
            Connect("127.0.0.1", server.Port, playerName, string.Empty);
        }

        public void Join(string host, int port, string playerName)
        {
            LeaveMatch();
            Prepare();
            // The token brings a player back into the own kingdom after a lost connection.
            Connect(host, port, playerName, PlayerPrefs.GetString(TokenKey(host, port), string.Empty));
        }

        public void LeaveMatch()
        {
            client?.Dispose();
            server?.Dispose();
            client = null;
            server = null;
            MatchMessage = string.Empty;
        }

        public Vector3 OnGround(double x, double z)
        {
            return new Vector3((float)x, (float)Terrain.HeightAt(x, z), (float)z);
        }

        private Point Start => new Point(library.playerStart.x, library.playerStart.y);

        private void Awake()
        {
            Instance = this;
            StartNew(seed);
        }

        private void OnDestroy()
        {
            LeaveMatch();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // At most a tenth of a second per frame, so a hiccup does not skip hours.
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            server?.Update(Time.unscaledDeltaTime);
            if (client == null)
            {
                World.Advance(dt * TimeScale);
                return;
            }
            client.Update();
            if (client.Refusal != null) EndMatch(client.Refusal);
            else if (!client.IsConnected) EndMatch("The connection was lost. Join again to return to your kingdom.");
            else MatchMessage = client.World == null ? "Waiting for the server." : string.Empty;
        }

        private void EndMatch(string reason)
        {
            // The last known world goes on alone, nothing is lost for the player.
            LeaveMatch();
            MatchMessage = reason;
            _ = new KingdomAi(World);
        }

        private void Connect(string host, int port, string playerName, string token)
        {
            MatchClient joining;
            try
            {
                joining = new MatchClient(host, port, playerName, token, Catalog, TerrainOf);
            }
            catch (Exception error) when (error is IOException || error is AggregateException || error is System.Net.Sockets.SocketException)
            {
                LeaveMatch();
                MatchMessage = $"No match answers at {host}, port {port}.";
                return;
            }
            client = joining;
            joining.WorldReplaced += () =>
            {
                PlayerPrefs.SetString(TokenKey(host, port), joining.Token);
                Begin(joining.World, joining.RealmId);
            };
        }

        private static string TokenKey(string host, int port) => $"match-{host}-{port}";

        private static void WriteFile(string target, byte[] data)
        {
            Directory.CreateDirectory(SaveFolder);
            string draft = target + ".tmp";
            File.WriteAllBytes(draft, data);
            if (File.Exists(target)) File.Delete(target);
            File.Move(draft, target);
        }

        private void Prepare()
        {
            Catalog ??= AurenholdBuildings.Create();
            home ??= library.CreateTerrain();
        }

        private void Begin(WorldSimulation world, int player)
        {
            World = world;
            Player = player;
            WorldChanged?.Invoke();
        }

        private ITerrain TerrainOf(RegionId region)
        {
            if (region == RegionId.Aurenhold) return home;
            return region == RegionId.Nocthara ? new OpenTerrain(region) : (ITerrain)new RegionTerrain(region);
        }
    }
}
