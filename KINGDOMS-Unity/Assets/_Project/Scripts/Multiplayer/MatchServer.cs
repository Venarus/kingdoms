using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Kingdoms.AI;
using Kingdoms.Core;
using Kingdoms.SaveSystem;
using Kingdoms.World;

namespace Kingdoms.Multiplayer
{
    /// <summary>
    /// Authoritative host of a match for 2 to 8 players. It owns the world, orders all commands into turns
    /// and sends only those commands. Clients compute the same world; checksums prove it, and a client
    /// that differs receives the true state again.
    /// </summary>
    public sealed class MatchServer : IDisposable
    {
        public const int Protocol = 2;
        public const int TicksPerTurn = 2;
        public const int TurnsPerChecksum = 25;
        public const int MaxPlayers = MatchSettings.MaxRealms;
        private const int MaxCommandsPerTurn = 40;

        private readonly TcpListener listener;
        private readonly BuildingCatalog catalog;
        private readonly Func<RegionId, ITerrain> terrains;
        private readonly List<Guest> guests = new List<Guest>();
        private string[] tokens;
        private readonly List<Command> pending = new List<Command>();
        private readonly Dictionary<int, uint> checksums = new Dictionary<int, uint>();
        private double leftover;

        private sealed class Guest
        {
            public Link Link;
            public int RealmId = -1;
            public int CommandsThisTurn;
        }

        /// <summary>Opens a room. The world is made when the host starts the match.</summary>
        public MatchServer(int port, MatchSettings settings, BuildingCatalog catalog)
        {
            this.catalog = catalog;
            Room = new Lobby { Settings = settings };
            Room.Arrange();
            tokens = new string[Room.Seats.Count];
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
        }

        public MatchServer(int port, int players, ulong seed, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains, Point firstStart)
            : this(port, players, catalog, terrains, WorldSimulation.NewCampaign(seed, catalog, terrains, firstStart, RegionId.Aurenhold, players), new string[players], 0)
        {
        }

        private MatchServer(int port, int players, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains, WorldSimulation world, string[] tokens, int turn)
        {
            if (players < 1 || players > MaxPlayers) throw new ArgumentOutOfRangeException(nameof(players));
            this.catalog = catalog;
            this.terrains = terrains;
            this.tokens = tokens;
            World = world;
            Turn = turn;
            _ = new KingdomAi(world);
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
        }

        /// <summary>Null while the players still choose in the room.</summary>
        public WorldSimulation World { get; private set; }

        /// <summary>The room before the match, null for a campaign with friends.</summary>
        public Lobby Room { get; }

        public bool Started => World != null;

        /// <summary>The host changes the rules. Everybody has to agree again.</summary>
        public void Change(MatchSettings settings)
        {
            if (Started) return;
            settings.Players = Math.Max(settings.Players, Room.Seats.FindAll(s => s.Taken && !s.Ai).Count);
            settings.Validate();
            var seated = new List<(Guest Guest, LobbySeat Seat, string Token)>();
            foreach (Guest guest in guests)
            {
                if (guest.RealmId >= 0) seated.Add((guest, Room.Seats[guest.RealmId], tokens[guest.RealmId]));
            }
            Room.Settings = settings;
            Room.Arrange();
            tokens = new string[Room.Seats.Count];
            foreach ((Guest guest, LobbySeat seat, string token) in seated)
            {
                guest.RealmId = Room.Seats.IndexOf(seat);
                tokens[guest.RealmId] = token;
                seat.Ready = seat.Host;
            }
            SendRoom();
        }

        /// <summary>Starts the match with everybody who is there. Returns what is missing, or null.</summary>
        public string Start()
        {
            if (Started) return null;
            string obstacle = Room.Obstacle();
            if (obstacle != null) return obstacle;
            var slots = new List<MatchSlot>();
            var kept = new List<string>();
            var places = new Dictionary<int, int>();
            for (int i = 0; i < Room.Seats.Count; i += 1)
            {
                LobbySeat seat = Room.Seats[i];
                if (!seat.Taken) continue;
                places[i] = slots.Count;
                slots.Add(new MatchSlot { Name = seat.Name, People = seat.People, Human = !seat.Ai });
                kept.Add(tokens[i]);
            }
            Room.Settings.Players = slots.FindAll(s => s.Human).Count;
            foreach (Guest guest in guests)
            {
                if (guest.RealmId >= 0) guest.RealmId = places[guest.RealmId];
            }
            // Seats of opponents get a token nobody knows, so nobody can take them.
            tokens = kept.ToArray();
            for (int i = 0; i < tokens.Length; i += 1) tokens[i] ??= NewToken();
            World = WorldSimulation.NewMatch(Room.Settings, slots, catalog);
            _ = new KingdomAi(World);
            foreach (Guest guest in guests)
            {
                if (guest.RealmId >= 0) Welcome(guest);
            }
            return null;
        }

        private void SendRoom()
        {
            foreach (Guest guest in guests)
            {
                if (guest.RealmId < 0) continue;
                guest.Link.Send(MessageType.Lobby, w =>
                {
                    w.Write(guest.RealmId);
                    w.Write(tokens[guest.RealmId]);
                    Room.Write(w);
                });
            }
        }

        private void Welcome(Guest guest)
        {
            guest.Link.Send(MessageType.Welcome, w =>
            {
                w.Write(guest.RealmId);
                w.Write(tokens[guest.RealmId]);
                WriteSnapshot(w);
            });
        }

        public int Turn { get; private set; }

        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        public int Players => tokens.Length;

        /// <summary>Clients that computed something else and were corrected.</summary>
        public int Corrections { get; private set; }

        /// <summary>Commands that came from the wrong player or were malformed.</summary>
        public int Rejected { get; private set; }

        public int Connected
        {
            get
            {
                int count = 0;
                foreach (Guest guest in guests)
                {
                    if (guest.RealmId >= 0 && guest.Link.IsOpen) count += 1;
                }
                return count;
            }
        }

        /// <summary>Handles messages and runs as many turns as fit into the elapsed time.</summary>
        public void Update(double seconds)
        {
            Receive();
            if (!Started) return;
            leftover += seconds * (World.State.Match?.Settings.Speed ?? 100) / 100;
            double length = TicksPerTurn * WorldSimulation.TickSeconds;
            while (leftover >= length)
            {
                leftover -= length;
                RunTurn();
            }
        }

        /// <summary>Match file: tokens of the players and the world, so everybody can return after a restart.</summary>
        public byte[] Save()
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Protocol);
                writer.Write(Turn);
                writer.Write(tokens.Length);
                foreach (string token in tokens) writer.Write(token ?? string.Empty);
                byte[] world = WorldSave.Write(World.State);
                writer.Write(world.Length);
                writer.Write(world);
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static MatchServer Restore(byte[] data, int port, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains)
        {
            using (var reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
            {
                if (reader.ReadInt32() != Protocol) throw new InvalidDataException("The match file belongs to another version.");
                int turn = reader.ReadInt32();
                var tokens = new string[reader.ReadInt32()];
                for (int i = 0; i < tokens.Length; i += 1)
                {
                    string token = reader.ReadString();
                    tokens[i] = token.Length == 0 ? null : token;
                }
                WorldState state = WorldSave.Read(reader.ReadBytes(reader.ReadInt32()), catalog);
                return new MatchServer(port, tokens.Length, catalog, terrains, new WorldSimulation(state, catalog, terrains), tokens, turn);
            }
        }

        public void Dispose()
        {
            listener.Stop();
            foreach (Guest guest in guests) guest.Link.Dispose();
        }

        internal static uint Checksum(WorldState state)
        {
            byte[] data = WorldSave.Write(state);
            return BitConverter.ToUInt32(data, data.Length - 4);
        }

        private void Receive()
        {
            while (listener.Pending()) guests.Add(new Guest { Link = new Link(listener.AcceptTcpClient()) });
            foreach (Guest guest in guests)
            {
                while (guest.Link.TryReceive(out MessageType type, out BinaryReader reader))
                {
                    try
                    {
                        Handle(guest, type, reader);
                    }
                    catch (Exception error) when (error is EndOfStreamException || error is InvalidDataException)
                    {
                        Rejected += 1;
                        guest.Link.Dispose();
                    }
                }
            }
            bool left = false;
            foreach (Guest guest in guests)
            {
                // Before the match a lost player frees the seat, later it stays reserved.
                if (guest.Link.IsOpen || Started || guest.RealmId < 0) continue;
                Room.Seats[guest.RealmId] = new LobbySeat { People = Room.Seats[guest.RealmId].People };
                tokens[guest.RealmId] = null;
                guest.RealmId = -1;
                left = true;
            }
            guests.RemoveAll(g => !g.Link.IsOpen);
            if (left) SendRoom();
        }

        private void Handle(Guest guest, MessageType type, BinaryReader reader)
        {
            switch (type)
            {
                case MessageType.Hello:
                    Admit(guest, reader.ReadInt32(), reader.ReadString(), reader.ReadString());
                    break;
                case MessageType.Choose:
                    var people = (RegionId)reader.ReadByte();
                    bool ready = reader.ReadBoolean();
                    if (Started || guest.RealmId < 0 || people >= RegionId.Nocthara) break;
                    LobbySeat seat = Room.Seats[guest.RealmId];
                    seat.People = people;
                    seat.Ready = ready || seat.Host;
                    SendRoom();
                    break;
                case MessageType.Command:
                    Command command = Command.Read(reader);
                    if (!Started) break;
                    // A player speaks for the own kingdom only, and not without end.
                    if (guest.RealmId < 0 || command.RealmId != guest.RealmId || guest.CommandsThisTurn >= MaxCommandsPerTurn)
                    {
                        Rejected += 1;
                        break;
                    }
                    guest.CommandsThisTurn += 1;
                    pending.Add(command);
                    break;
                case MessageType.Checksum:
                    int turn = reader.ReadInt32();
                    uint sum = reader.ReadUInt32();
                    if (guest.RealmId < 0 || !checksums.TryGetValue(turn, out uint own) || own == sum) break;
                    Corrections += 1;
                    guest.Link.Send(MessageType.Resync, WriteSnapshot);
                    break;
                default:
                    throw new InvalidDataException("Unexpected message.");
            }
        }

        private void Admit(Guest guest, int protocol, string name, string token)
        {
            string problem = protocol != Protocol ? "The game versions differ." : guest.RealmId >= 0 ? "Already connected." : null;
            int realm = -1;
            if (problem == null && !Started)
            {
                Seat(guest, name);
                return;
            }
            if (problem == null)
            {
                realm = token.Length > 0 ? Array.IndexOf(tokens, token) : Array.IndexOf(tokens, null);
                if (realm < 0) problem = token.Length > 0 ? "This match does not know you." : "The match is full.";
            }
            if (problem != null)
            {
                guest.Link.Send(MessageType.Refused, w => w.Write(problem));
                return;
            }
            // Whoever returns with the token replaces the dead connection.
            foreach (Guest other in guests)
            {
                if (other != guest && other.RealmId == realm) other.Link.Dispose();
            }
            if (tokens[realm] == null) tokens[realm] = NewToken();
            guest.RealmId = realm;
            string title = name.Length > Lobby.NameLimit ? name.Substring(0, Lobby.NameLimit) : name;
            World.State.Tell(realm, World.State.Match != null ? $"{title} has returned." : $"{title} rules {World.State.Find(realm).Name}.");
            // The news changed the world, so everybody gets the same state.
            foreach (Guest other in guests)
            {
                if (other != guest && other.RealmId >= 0) other.Link.Send(MessageType.Resync, WriteSnapshot);
            }
            Welcome(guest);
        }

        private void Seat(Guest guest, string name)
        {
            int free = Room.Seats.FindIndex(s => !s.Taken);
            if (free < 0)
            {
                guest.Link.Send(MessageType.Refused, w => w.Write("The room is full."));
                return;
            }
            LobbySeat seat = Room.Seats[free];
            seat.Name = Room.Unique(name);
            seat.Taken = true;
            // The first guest is the player who opened the room.
            seat.Host = !Room.Seats.Exists(s => s.Host);
            seat.Ready = seat.Host;
            tokens[free] = NewToken();
            guest.RealmId = free;
            SendRoom();
        }

        private void WriteSnapshot(BinaryWriter writer)
        {
            byte[] world = WorldSave.Write(World.State);
            writer.Write(Turn);
            writer.Write(world.Length);
            writer.Write(world);
        }

        private void RunTurn()
        {
            Turn += 1;
            foreach (Command command in pending) command.Apply(World);
            for (int i = 0; i < TicksPerTurn; i += 1) World.Tick();
            Command[] sent = pending.ToArray();
            pending.Clear();
            foreach (Guest guest in guests)
            {
                guest.CommandsThisTurn = 0;
                if (guest.RealmId < 0) continue;
                guest.Link.Send(MessageType.Turn, w =>
                {
                    w.Write(Turn);
                    w.Write((ushort)sent.Length);
                    foreach (Command command in sent) command.Write(w);
                });
            }
            if (Turn % TurnsPerChecksum != 0) return;
            checksums[Turn] = Checksum(World.State);
            checksums.Remove(Turn - TurnsPerChecksum * 40);
        }

        private static string NewToken()
        {
            var bytes = new byte[16];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }
    }
}
