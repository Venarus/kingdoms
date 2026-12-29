using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace Kingdoms.Multiplayer
{
    /// <summary>A room that answered on the local network.</summary>
    public sealed class LanRoom
    {
        public string Address = string.Empty;
        public int Port;
        public string Name = string.Empty;
        public string Host = string.Empty;
        public string Map = string.Empty;
        public int Players;
        public int Places;
        public bool SameVersion;

        /// <summary>Seconds since the last answer.</summary>
        public double Age;
    }

    internal static class LanProtocol
    {
        public const string Question = "KINGDOMS?";
        public const string Answer = "KINGDOMS!";
    }

    /// <summary>Host side: answers everybody who asks for rooms on the local network.</summary>
    public sealed class LanBeacon : IDisposable
    {
        public const int DefaultPort = 27961;

        private readonly UdpClient socket;

        public LanBeacon(int port = DefaultPort)
        {
            socket = new UdpClient(AddressFamily.InterNetwork);
            socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            Port = ((IPEndPoint)socket.Client.LocalEndPoint).Port;
        }

        public int Port { get; }

        public int Answers { get; private set; }

        public void Update(LanRoom room)
        {
            try
            {
                while (socket.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = socket.Receive(ref from);
                    if (Encoding.UTF8.GetString(data) != LanProtocol.Question) continue;
                    byte[] answer = Pack(room);
                    socket.Send(answer, answer.Length, from);
                    Answers += 1;
                }
            }
            catch (SocketException)
            {
                // A vanished asker makes the next receive fail once. The beacon stays.
            }
        }

        public void Dispose() => socket.Close();

        private static byte[] Pack(LanRoom room)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(LanProtocol.Answer);
                writer.Write(MatchServer.Protocol);
                writer.Write(room.Port);
                writer.Write(room.Name);
                writer.Write(room.Host);
                writer.Write(room.Map);
                writer.Write((byte)room.Players);
                writer.Write((byte)room.Places);
                writer.Flush();
                return stream.ToArray();
            }
        }
    }

    /// <summary>Guest side: asks once a second on every network of the computer and keeps the answers.</summary>
    public sealed class LanBrowser : IDisposable
    {
        private readonly UdpClient socket;
        private readonly int port;
        private readonly List<LanRoom> rooms = new List<LanRoom>();
        private double wait;

        public LanBrowser(int port = LanBeacon.DefaultPort)
        {
            this.port = port;
            socket = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        }

        public IReadOnlyList<LanRoom> Rooms => rooms;

        public void Update(double seconds)
        {
            foreach (LanRoom room in rooms) room.Age += seconds;
            rooms.RemoveAll(r => r.Age > 5);
            Receive();
            wait -= seconds;
            if (wait > 0) return;
            wait = 1;
            Ask();
        }

        public void Dispose() => socket.Close();

        private void Ask()
        {
            byte[] question = Encoding.UTF8.GetBytes(LanProtocol.Question);
            foreach (IPAddress address in Targets())
            {
                try
                {
                    socket.Send(question, question.Length, new IPEndPoint(address, port));
                }
                catch (SocketException)
                {
                    // A network without broadcast is no reason to give up on the others.
                }
            }
        }

        // The general broadcast leaves through one adapter only, so every subnet is asked by itself.
        private static IEnumerable<IPAddress> Targets()
        {
            var list = new HashSet<string> { IPAddress.Broadcast.ToString(), IPAddress.Loopback.ToString() };
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation item in adapter.GetIPProperties().UnicastAddresses)
                    {
                        if (item.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(item.Address) || item.IPv4Mask == null) continue;
                        byte[] address = item.Address.GetAddressBytes();
                        byte[] mask = item.IPv4Mask.GetAddressBytes();
                        if (mask[0] == 0) continue;
                        for (int i = 0; i < 4; i += 1) address[i] = (byte)(address[i] | ~mask[i]);
                        list.Add(new IPAddress(address).ToString());
                    }
                }
            }
            catch (NetworkInformationException)
            {
                // The general broadcast still works.
            }
            var result = new List<IPAddress>();
            foreach (string text in list) result.Add(IPAddress.Parse(text));
            return result;
        }

        private void Receive()
        {
            try
            {
                while (socket.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    LanRoom room = Unpack(socket.Receive(ref from));
                    if (room == null) continue;
                    room.Address = from.Address.ToString();
                    // The own computer answers on several addresses; one line is enough.
                    LanRoom known = rooms.Find(r => r.Port == room.Port && r.Name == room.Name && r.Host == room.Host);
                    if (known != null)
                    {
                        if (known.Address != room.Address && known.Age < 3) continue;
                        rooms.Remove(known);
                    }
                    rooms.Add(room);
                    rooms.Sort((a, b) => string.CompareOrdinal(a.Name + a.Address, b.Name + b.Address));
                }
            }
            catch (SocketException)
            {
                // Closed ports answer with an error; the next question goes out all the same.
            }
        }

        private static LanRoom Unpack(byte[] data)
        {
            try
            {
                using (var reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
                {
                    if (reader.ReadString() != LanProtocol.Answer) return null;
                    bool same = reader.ReadInt32() == MatchServer.Protocol;
                    return new LanRoom { SameVersion = same, Port = reader.ReadInt32(), Name = reader.ReadString(), Host = reader.ReadString(), Map = reader.ReadString(), Players = reader.ReadByte(), Places = reader.ReadByte() };
                }
            }
            catch (Exception error) when (error is EndOfStreamException || error is IOException || error is FormatException || error is ArgumentException)
            {
                return null;
            }
        }
    }
}
