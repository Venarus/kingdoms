using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Kingdoms.Multiplayer
{
    internal enum MessageType : byte
    {
        /// <summary>Client: protocol version, player name, token of an earlier connection or empty.</summary>
        Hello,

        /// <summary>Server: realm id, token, turn, snapshot.</summary>
        Welcome,

        /// <summary>Client: one command.</summary>
        Command,

        /// <summary>Server: turn number and all commands of this turn.</summary>
        Turn,

        /// <summary>Client: turn number and checksum of its world.</summary>
        Checksum,

        /// <summary>Server: turn number and full snapshot after a difference.</summary>
        Resync,

        /// <summary>Server: reason why the connection ends.</summary>
        Refused,

        /// <summary>Server: own seat, token and the whole room.</summary>
        Lobby,

        /// <summary>Client: people and whether the player is ready.</summary>
        Choose,
    }

    /// <summary>One TCP connection. A thread reads complete messages into a queue; sending is direct.</summary>
    internal sealed class Link : IDisposable
    {
        private const int MaxMessage = 32 * 1024 * 1024;

        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly ConcurrentQueue<byte[]> incoming = new ConcurrentQueue<byte[]>();
        private readonly object sending = new object();
        private volatile bool open = true;

        public Link(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;
            client.SendTimeout = 5000;
            stream = client.GetStream();
            new Thread(ReadLoop) { IsBackground = true, Name = "Kingdoms link" }.Start();
        }

        public bool IsOpen => open;

        public bool TryReceive(out MessageType type, out BinaryReader reader)
        {
            type = default;
            reader = null;
            if (!incoming.TryDequeue(out byte[] data)) return false;
            type = (MessageType)data[0];
            reader = new BinaryReader(new MemoryStream(data, 1, data.Length - 1), Encoding.UTF8);
            return true;
        }

        public void Send(MessageType type, Action<BinaryWriter> write)
        {
            if (!open) return;
            using (var buffer = new MemoryStream())
            {
                buffer.Write(new byte[4], 0, 4);
                buffer.WriteByte((byte)type);
                using (var writer = new BinaryWriter(buffer, Encoding.UTF8, true)) write(writer);
                byte[] data = buffer.ToArray();
                BitConverter.GetBytes(data.Length - 4).CopyTo(data, 0);
                try
                {
                    lock (sending) stream.Write(data, 0, data.Length);
                }
                catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is InvalidOperationException)
                {
                    open = false;
                }
            }
        }

        public void Dispose()
        {
            open = false;
            client.Close();
        }

        private void ReadLoop()
        {
            var head = new byte[4];
            try
            {
                while (open)
                {
                    Fill(head, 4);
                    int size = BitConverter.ToInt32(head, 0);
                    if (size < 1 || size > MaxMessage) break;
                    var data = new byte[size];
                    Fill(data, size);
                    incoming.Enqueue(data);
                }
            }
            catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is InvalidOperationException)
            {
                // The other side is gone; the owner sees IsOpen.
            }
            open = false;
        }

        private void Fill(byte[] buffer, int size)
        {
            int done = 0;
            while (done < size)
            {
                int read = stream.Read(buffer, done, size - done);
                if (read == 0) throw new IOException("Connection closed.");
                done += read;
            }
        }
    }
}
