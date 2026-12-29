using System;
using System.Collections.Generic;
using System.IO;
using Kingdoms.AI;
using Kingdoms.Core;
using Kingdoms.Multiplayer;
using Kingdoms.SaveSystem;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    public enum GameMode
    {
        /// <summary>Main menu; a quiet kingdom lives behind it.</summary>
        Title,
        Campaign,
        Match,
    }

    /// <summary>
    /// Owns the running world: title, campaign, matches against opponents and matches with friends.
    /// All decisions of the player pass through Issue, alone and in a match.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameSession : MonoBehaviour
    {
        public const int DefaultPort = 27960;
        public static readonly float[] Speeds = { 0, 1, 2, 4 };

        [SerializeField] private GameLibrary library;
        [SerializeField] private int seed = 1187;

        private MapTerrain home;
        private MatchServer server;
        private MatchClient client;
        private LanBeacon beacon;
        private LanBrowser browser;

        public static GameSession Instance { get; private set; }

        /// <summary>Kingdom of the person at this computer.</summary>
        public static int Player { get; private set; }

        /// <summary>For tests and tours: begin in the campaign instead of the menu.</summary>
        public static bool SkipTitle { get; set; }

        public GameLibrary Library => library;

        public WorldSimulation World { get; private set; }

        public GameMode Mode { get; private set; }

        public Realm Realm => World.State.Realms[Player];

        /// <summary>People of the player: architecture and armour.</summary>
        public RegionId Region => Realm.Region;

        /// <summary>The map the player stands on.</summary>
        public RegionId Land => Realm.Land;

        public KingdomState Kingdom => Realm.Kingdom;

        public MatchState Match => World.State.Match;

        public ITerrain Terrain => World.Terrain(Land);

        public BuildingCatalog Catalog { get; private set; }

        /// <summary>Connected to a host, in the room or in the match.</summary>
        public bool InMatch => client != null;

        public bool IsHost => server != null;

        public int ConnectedPlayers => server?.Connected ?? 0;

        /// <summary>The room before a match with friends, or null.</summary>
        public Lobby Room => client?.Room;

        public int RoomVersion => client?.RoomVersion ?? 0;

        public int Seat => client?.Seat ?? -1;

        /// <summary>Times this computer had to be corrected by the host. Stays 0 in a healthy match.</summary>
        public int Corrections => client?.Corrections ?? 0;

        public int Turn => client?.Turn ?? 0;

        /// <summary>Rooms that answer on the local network while the player looks for one.</summary>
        public IReadOnlyList<LanRoom> Rooms => browser?.Rooms ?? (IReadOnlyList<LanRoom>)Array.Empty<LanRoom>();

        /// <summary>State of the connection for the interface, empty when all is well.</summary>
        public string MatchMessage { get; private set; } = string.Empty;

        /// <summary>Index into Speeds; 0 is pause. Matches with friends run at the speed of the host.</summary>
        public int Speed { get; private set; } = 1;

        public float TimeScale => InMatch ? (Match?.Settings.Speed ?? 100) / 100f : Speeds[Speed];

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

        /// <summary>Alone the command acts at once. In a match it goes to the host and acts in the next turn.</summary>
        public bool Issue(Command command)
        {
            command.RealmId = Player;
            if (client == null) return command.Apply(World);
            client.Send(command);
            return true;
        }

        // ---- alone ---------------------------------------------------------------

        public void ShowTitle()
        {
            LeaveMatch();
            Prepare();
            Begin(WorldSimulation.NewCampaign((ulong)seed, Catalog, TerrainOf, Start), 0, GameMode.Title);
            Dress();
            Speed = 1;
        }

        public void StartNew(int newSeed, RegionId region = RegionId.Aurenhold)
        {
            LeaveMatch();
            Prepare();
            Begin(WorldSimulation.NewCampaign((ulong)newSeed, Catalog, TerrainOf, Start, region), 0, GameMode.Campaign);
            _ = new KingdomAi(World);
        }

        /// <summary>A match against opponents on this computer.</summary>
        public void Skirmish(string playerName, RegionId people, MatchSettings settings)
        {
            LeaveMatch();
            Prepare();
            settings.Players = 1;
            var room = new Lobby { Settings = settings };
            room.Arrange();
            room.Seats[0].People = people;
            room.Seats[0].Taken = true;
            room.Seats[0].Name = room.Unique(playerName);
            room.Arrange();
            List<MatchSlot> slots = room.Seats.ConvertAll(s => new MatchSlot { Name = s.Name, People = s.People, Human = !s.Ai });
            Begin(WorldSimulation.NewMatch(settings, slots, Catalog), 0, GameMode.Match);
            _ = new KingdomAi(World);
            Speed = 1;
        }

        public void Save(string name)
        {
            WriteFile(Path.Combine(SaveFolder, name + ".kingdom"), WorldSave.Write(World.State));
            if (server != null && server.Started) WriteFile(Path.Combine(SaveFolder, name + ".match"), server.Save());
        }

        public static bool Exists(string name) => File.Exists(Path.Combine(SaveFolder, name + ".kingdom"));

        public void Load(string name)
        {
            Prepare();
            WorldState state = WorldSave.Read(File.ReadAllBytes(Path.Combine(SaveFolder, name + ".kingdom")), Catalog);
            LeaveMatch();
            Begin(new WorldSimulation(state, Catalog, TerrainOf), 0, state.Match != null ? GameMode.Match : GameMode.Campaign);
            _ = new KingdomAi(World);
        }

        // ---- with friends ----------------------------------------------------------

        /// <summary>Opens a room on this computer and sits down in it. Others find it on the local network.</summary>
        public void Host(string playerName, MatchSettings settings, int port = DefaultPort)
        {
            LeaveMatch();
            Prepare();
            server = new MatchServer(port, settings, Catalog);
            try
            {
                beacon = new LanBeacon();
            }
            catch (System.Net.Sockets.SocketException error)
            {
                // The room still works by address.
                Debug.LogWarning($"Rooms on this computer cannot be found automatically: {error.Message}");
            }
            Connect("127.0.0.1", server.Port, playerName, string.Empty);
        }

        public void Join(string host, int port, string playerName)
        {
            LeaveMatch();
            Prepare();
            // The token brings a player back into the own kingdom after a lost connection.
            Connect(host, port, playerName, PlayerPrefs.GetString(TokenKey(host, port), string.Empty));
        }

        /// <summary>A running match of somebody else that this player left or lost.</summary>
        public bool CanReturn => PlayerPrefs.GetString(ReturnKey, string.Empty).Length > 0;

        /// <summary>Goes back into the own kingdom of that match.</summary>
        public void ReturnToMatch(string playerName)
        {
            string[] parts = PlayerPrefs.GetString(ReturnKey, string.Empty).Split(' ');
            if (parts.Length == 2 && int.TryParse(parts[0], out int port)) Join(parts[1], port, playerName);
        }

        public void LookForRooms(bool active)
        {
            if (active == (browser != null)) return;
            browser?.Dispose();
            browser = active ? new LanBrowser() : null;
        }

        /// <summary>The host changes the rules of the open room.</summary>
        public void ChangeRoom(MatchSettings settings) => server?.Change(settings);

        /// <summary>Starts the match of the open room. Returns what is missing, or null.</summary>
        public string StartMatch() => server == null ? "Only the host can start." : server.Start();

        public void Choose(RegionId people, bool ready) => client?.Choose(people, ready);

        public void LeaveMatch()
        {
            client?.Dispose();
            server?.Dispose();
            beacon?.Dispose();
            client = null;
            server = null;
            beacon = null;
            MatchMessage = string.Empty;
        }

        // ---- running -----------------------------------------------------------------

        public Vector3 OnGround(double x, double z)
        {
            return new Vector3((float)x, (float)Terrain.HeightAt(x, z), (float)z);
        }

        private Point Start => new Point(library.playerStart.x, library.playerStart.y);

        private void Awake()
        {
            Instance = this;
            if (SkipTitle) StartNew(seed);
            else ShowTitle();
        }

        private void OnDestroy()
        {
            LeaveMatch();
            browser?.Dispose();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // At most a tenth of a second per frame, so a hiccup does not skip hours.
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            browser?.Update(Time.unscaledDeltaTime);
            if (server != null)
            {
                server.Update(Mathf.Min(Time.unscaledDeltaTime, 0.25f));
                if (beacon != null && !server.Started) beacon.Update(Describe());
            }
            if (client == null)
            {
                World.Advance(dt * TimeScale);
                return;
            }
            client.Update();
            if (server == null && client.World != null && Match != null && Match.Over && CanReturn) PlayerPrefs.DeleteKey(ReturnKey);
            if (client.Refusal != null) EndMatch(client.Refusal);
            else if (!client.IsConnected) EndMatch(client.World == null ? "The room was closed." : "The connection was lost. Join again to return to your kingdom.");
            else MatchMessage = string.Empty;
        }

        private LanRoom Describe()
        {
            Lobby room = server.Room;
            LobbySeat host = room.Seats.Find(s => s.Host);
            return new LanRoom
            {
                Port = server.Port,
                Name = room.Settings.RoomName,
                Host = host?.Name ?? string.Empty,
                Map = $"{MapName(room.Settings.Theme)}, {room.Settings.RealSize.ToString().ToLowerInvariant()}",
                Players = room.Seats.FindAll(s => s.Taken && !s.Ai).Count,
                Places = room.Settings.Players,
            };
        }

        public static string MapName(RegionId theme)
        {
            switch (theme)
            {
                case RegionId.Varkhen: return "Frostmark Ford";
                case RegionId.Thalmor: return "Saltwind Reach";
                case RegionId.Eldraeth: return "Goldleaf Marches";
                case RegionId.Drakhmar: return "Ember Divide";
                default: return "Vale of Aurenhold";
            }
        }

        private void EndMatch(string reason)
        {
            bool playing = client.World != null;
            LeaveMatch();
            MatchMessage = reason;
            // The last known world goes on alone, nothing is lost for the player.
            if (playing) _ = new KingdomAi(World);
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
                MatchMessage = $"No room answers at {host}, port {port}.";
                return;
            }
            client = joining;
            joining.WorldReplaced += () =>
            {
                // The host never has to come back, and must not overwrite the key of a guest on the same computer.
                if (server == null)
                {
                    PlayerPrefs.SetString(TokenKey(host, port), joining.Token);
                    PlayerPrefs.SetString(ReturnKey, $"{port} {host}");
                    PlayerPrefs.Save();
                }
                bool corrected = Mode == GameMode.Match && joining.Corrections > 0;
                Begin(joining.World, joining.RealmId, joining.World.State.Match != null ? GameMode.Match : GameMode.Campaign, corrected);
            };
        }

        private const string ReturnKey = "return-to";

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

        // A small grown town for the picture behind the main menu.
        private void Dress()
        {
            Point centre = Start;
            string[] town = { "cottage", "mill", "bakery", "cottage", "blacksmith", "cottage", "barracks", "woodcutter", "cottage" };
            foreach (string id in town)
            {
                foreach (ResourceType type in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Bread }) Kingdom.Buildings[0].Store.Add(type, 40);
                for (int radius = 12; radius < 60; radius += 3)
                {
                    bool built = false;
                    for (int i = 0; i < 24 && !built; i += 1)
                    {
                        float angle = i * Mathf.PI / 12;
                        built = World.Place(0, id, Mathf.Round((float)centre.X + Mathf.Sin(angle) * radius), Mathf.Round((float)centre.Z + Mathf.Cos(angle) * radius), false) == Kingdoms.Construction.PlacementResult.Allowed;
                    }
                    if (built) break;
                }
            }
            foreach (Building building in Kingdom.Buildings)
            {
                building.Phase = BuildingPhase.Active;
                building.Health = building.Definition.MaxHealth;
            }
            for (int i = 0; i < 24; i += 1) Kingdom.Citizens.Add(new Citizen(Kingdom.TakeId()));
            World.RunHours(5);
        }

        private void Begin(WorldSimulation world, int player, GameMode mode, bool correction = false)
        {
            World = world;
            Player = player;
            Mode = mode;
            Corrected = correction;
            WorldChanged?.Invoke();
        }

        /// <summary>The last change of the world was a silent correction, not a new game.</summary>
        public bool Corrected { get; private set; }

        private ITerrain TerrainOf(RegionId region)
        {
            if (region == RegionId.Aurenhold) return home;
            return region == RegionId.Nocthara ? new OpenTerrain(region) : (ITerrain)new RegionTerrain(region);
        }
    }
}
