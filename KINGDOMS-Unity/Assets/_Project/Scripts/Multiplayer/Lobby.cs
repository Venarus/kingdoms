using System;
using System.Collections.Generic;
using System.IO;
using Kingdoms.World;

namespace Kingdoms.Multiplayer
{
    /// <summary>One place in the room before the match.</summary>
    public sealed class LobbySeat
    {
        public string Name = string.Empty;
        public RegionId People;
        public bool Taken;
        public bool Ready;
        public bool Host;
        public bool Ai;
    }

    /// <summary>The room in which players choose their people before the host starts the match.</summary>
    public sealed class Lobby
    {
        public const int NameLimit = 24;

        public MatchSettings Settings = new MatchSettings();

        public List<LobbySeat> Seats { get; } = new List<LobbySeat>();

        /// <summary>Makes the seats fit the settings. Players keep theirs.</summary>
        public void Arrange()
        {
            Settings.Validate();
            List<LobbySeat> people = Seats.FindAll(s => s.Taken && !s.Ai);
            Seats.Clear();
            for (int i = 0; i < Settings.Players; i += 1) Seats.Add(i < people.Count ? people[i] : new LobbySeat { People = (RegionId)(i % 5) });
            for (int i = 0; i < Settings.AiOpponents; i += 1)
            {
                // Opponents play the peoples nobody has chosen, as far as that works.
                RegionId next = RegionId.Aurenhold;
                for (int k = 0; k < 5; k += 1)
                {
                    next = (RegionId)((Settings.Players + i + k) % 5);
                    if (!Seats.Exists(s => (s.Taken || s.Ai) && s.People == next)) break;
                }
                Seats.Add(new LobbySeat { Ai = true, Taken = true, Ready = true, People = next, Name = Unique(next.ToString()) });
            }
        }

        /// <summary>Why the match cannot start yet, or null.</summary>
        public string Obstacle()
        {
            List<LobbySeat> taken = Seats.FindAll(s => s.Taken);
            if (taken.Count < 2) return "At least two kingdoms are needed.";
            LobbySeat waiting = taken.Find(s => !s.Ready && !s.Host);
            return waiting == null ? null : $"{waiting.Name} is not ready.";
        }

        /// <summary>Two rulers never carry the same name.</summary>
        public string Unique(string wish)
        {
            string name = wish.Trim();
            if (name.Length == 0) name = "Ruler";
            if (name.Length > NameLimit) name = name.Substring(0, NameLimit);
            string result = name;
            for (int i = 2; Seats.Exists(s => s.Taken && s.Name == result); i += 1) result = $"{name} {i}";
            return result;
        }

        public void Write(BinaryWriter writer)
        {
            Settings.Write(writer);
            writer.Write((byte)Seats.Count);
            foreach (LobbySeat seat in Seats)
            {
                writer.Write(seat.Name);
                writer.Write((byte)seat.People);
                writer.Write(seat.Taken);
                writer.Write(seat.Ready);
                writer.Write(seat.Host);
                writer.Write(seat.Ai);
            }
        }

        public static Lobby Read(BinaryReader reader)
        {
            var lobby = new Lobby { Settings = MatchSettings.Read(reader) };
            int count = reader.ReadByte();
            if (count > MatchSettings.MaxRealms) throw new InvalidDataException("Too many places.");
            for (int i = 0; i < count; i += 1) lobby.Seats.Add(new LobbySeat { Name = reader.ReadString(), People = (RegionId)reader.ReadByte(), Taken = reader.ReadBoolean(), Ready = reader.ReadBoolean(), Host = reader.ReadBoolean(), Ai = reader.ReadBoolean() });
            return lobby;
        }
    }
}
