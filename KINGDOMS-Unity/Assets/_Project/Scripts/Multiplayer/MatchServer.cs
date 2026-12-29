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
        public const int Protocol = 1;
        public const int TicksPerTurn = 2;
        public const int TurnsPerChecksum = 25;
        public const int MaxPlayers = 5;
        private const int MaxCommandsPerTurn = 40;

        private readonly TcpListener listener;
        private readonly BuildingCatalog catalog;
        private readonly Func<RegionId, ITerrain> terrains;
        private readonly List<Guest> guests = new List<Guest>();
        private readonly string[] tokens;
        private readonly List<Command> pending = new List<Command>();
        private readonly Dictionary<int, uint> checksums = new Dictionary<int, uint>();
        private double leftover;

        private sealed class Guest
        {
            public Link Link;
            public int RealmId = -1;
            public int CommandsThisTurn;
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

        public WorldSimulation World { get; }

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
            leftover += seconds;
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
            guests.RemoveAll(g => !g.Link.IsOpen);
        }

        private void Handle(Guest guest, MessageType type, BinaryReader reader)
        {
            switch (type)
            {
                case MessageType.Hello:
                    Admit(guest, reader.ReadInt32(), reader.ReadString(), reader.ReadString());
                    break;
                case MessageType.Command:
                    Command command = Command.Read(reader);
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
            World.State.Tell(realm, $"{(name.Length > 24 ? name.Substring(0, 24) : name)} rules {World.State.Find(realm).Name}.");
            // The news changed the world, so everybody gets the same state.
            foreach (Guest other in guests)
            {
                if (other != guest && other.RealmId >= 0) other.Link.Send(MessageType.Resync, WriteSnapshot);
            }
            guest.Link.Send(MessageType.Welcome, w =>
            {
                w.Write(realm);
                w.Write(tokens[realm]);
                WriteSnapshot(w);
            });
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
