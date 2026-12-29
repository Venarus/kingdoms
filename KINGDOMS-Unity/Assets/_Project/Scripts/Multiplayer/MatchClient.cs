using System;
using System.IO;
using System.Net.Sockets;
using Kingdoms.AI;
using Kingdoms.Core;
using Kingdoms.SaveSystem;
using Kingdoms.World;

namespace Kingdoms.Multiplayer
{
    /// <summary>Player side of a match: sends commands, repeats the turns of the server on an own copy of the world.</summary>
    public sealed class MatchClient : IDisposable
    {
        private readonly Link link;
        private readonly BuildingCatalog catalog;
        private readonly Func<RegionId, ITerrain> terrains;

        public MatchClient(string host, int port, string name, string token, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains)
        {
            this.catalog = catalog;
            this.terrains = terrains;
            var client = new TcpClient();
            if (!client.ConnectAsync(host, port).Wait(5000))
            {
                client.Close();
                throw new IOException($"No answer from {host}:{port}.");
            }
            link = new Link(client);
            link.Send(MessageType.Hello, w =>
            {
                w.Write(MatchServer.Protocol);
                w.Write(name ?? string.Empty);
                w.Write(token ?? string.Empty);
            });
        }

        /// <summary>The world was replaced: on joining and after a correction.</summary>
        public event Action WorldReplaced;

        /// <summary>The room before the match, null once the match runs.</summary>
        public Lobby Room { get; private set; }

        /// <summary>Counts the changes of the room, so the interface knows when to draw it again.</summary>
        public int RoomVersion { get; private set; }

        public int Seat { get; private set; } = -1;

        /// <summary>Picks a people and tells whether the player is ready.</summary>
        public void Choose(RegionId people, bool ready)
        {
            link.Send(MessageType.Choose, w =>
            {
                w.Write((byte)people);
                w.Write(ready);
            });
        }

        /// <summary>Null until the server has let the player in.</summary>
        public WorldSimulation World { get; private set; }

        public int RealmId { get; private set; } = -1;

        /// <summary>Opens the same kingdom again after a lost connection.</summary>
        public string Token { get; private set; }

        public int Turn { get; private set; }

        public string Refusal { get; private set; }

        public bool IsConnected => link.IsOpen;

        public int Corrections { get; private set; }

        public void Send(Command command)
        {
            command.RealmId = RealmId;
            link.Send(MessageType.Command, command.Write);
        }

        /// <summary>Sends a command exactly as it is. The server must cope with forged ones.</summary>
        internal void SendRaw(Command command)
        {
            link.Send(MessageType.Command, command.Write);
        }

        public void Update()
        {
            while (link.TryReceive(out MessageType type, out BinaryReader reader))
            {
                switch (type)
                {
                    case MessageType.Lobby:
                        Seat = reader.ReadInt32();
                        Token = reader.ReadString();
                        Room = Lobby.Read(reader);
                        RoomVersion += 1;
                        break;
                    case MessageType.Welcome:
                        Room = null;
                        RealmId = reader.ReadInt32();
                        Token = reader.ReadString();
                        Replace(reader);
                        break;
                    case MessageType.Resync:
                        Corrections += 1;
                        Replace(reader);
                        break;
                    case MessageType.Turn:
                        RunTurn(reader);
                        break;
                    case MessageType.Refused:
                        Refusal = reader.ReadString();
                        break;
                    default:
                        throw new InvalidDataException("Unexpected message from the server.");
                }
            }
        }

        public void Dispose()
        {
            link.Dispose();
        }

        private void Replace(BinaryReader reader)
        {
            Turn = reader.ReadInt32();
            WorldState state = WorldSave.Read(reader.ReadBytes(reader.ReadInt32()), catalog);
            World = new WorldSimulation(state, catalog, terrains);
            _ = new KingdomAi(World);
            WorldReplaced?.Invoke();
        }

        private void RunTurn(BinaryReader reader)
        {
            int turn = reader.ReadInt32();
            int count = reader.ReadUInt16();
            // Turns from before the snapshot are already part of it.
            if (World == null || turn <= Turn) return;
            if (turn != Turn + 1) throw new InvalidDataException("A turn is missing.");
            for (int i = 0; i < count; i += 1) Command.Read(reader).Apply(World);
            for (int i = 0; i < MatchServer.TicksPerTurn; i += 1) World.Tick();
            Turn = turn;
            if (Turn % MatchServer.TurnsPerChecksum == 0)
            {
                uint sum = MatchServer.Checksum(World.State);
                link.Send(MessageType.Checksum, w =>
                {
                    w.Write(turn);
                    w.Write(sum);
                });
            }
        }
    }
}
