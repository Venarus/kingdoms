using System;
using System.Collections.Generic;
using System.IO;
using Kingdoms.Core;

namespace Kingdoms.World
{
    public enum MapSize
    {
        Small,
        Medium,
        Large,
    }

    public enum Difficulty
    {
        Easy,
        Normal,
        Hard,
    }

    /// <summary>What the host of a match decides before it starts. The map follows from these values alone.</summary>
    public sealed class MatchSettings
    {
        public const int MaxRealms = 8;

        public string RoomName = "Fields of Eldoria";

        /// <summary>Places for people.</summary>
        public int Players = 2;
        public int AiOpponents;

        /// <summary>Look of the land: meadows, snow, coast, forest or ash.</summary>
        public RegionId Theme = RegionId.Aurenhold;
        public int Seed = 7;
        public MapSize Size = MapSize.Small;

        /// <summary>0 lean, 1 normal, 2 rich.</summary>
        public int Wealth = 1;

        /// <summary>Begin with barracks, a food chain and two companies.</summary>
        public bool GrownTown = true;
        public Difficulty Difficulty = Difficulty.Normal;

        /// <summary>Per cent of normal speed.</summary>
        public int Speed = 100;

        /// <summary>Whoever holds every banner for a day wins as well.</summary>
        public bool BannerVictory = true;

        public int Realms => Math.Min(MaxRealms, Players + AiOpponents);

        /// <summary>Large enough for everybody.</summary>
        public MapSize RealSize => (MapSize)Math.Max((int)Size, Realms > 4 ? 2 : Realms > 2 ? 1 : 0);

        public void Write(BinaryWriter writer)
        {
            writer.Write(RoomName);
            foreach (int value in new[] { Players, AiOpponents, (int)Theme, Seed, (int)Size, Wealth, GrownTown ? 1 : 0, (int)Difficulty, Speed, BannerVictory ? 1 : 0 }) writer.Write(value);
        }

        public static MatchSettings Read(BinaryReader reader)
        {
            var settings = new MatchSettings
            {
                RoomName = reader.ReadString(),
                Players = reader.ReadInt32(),
                AiOpponents = reader.ReadInt32(),
                Theme = (RegionId)reader.ReadInt32(),
                Seed = reader.ReadInt32(),
                Size = (MapSize)reader.ReadInt32(),
                Wealth = reader.ReadInt32(),
                GrownTown = reader.ReadInt32() == 1,
                Difficulty = (Difficulty)reader.ReadInt32(),
                Speed = reader.ReadInt32(),
                BannerVictory = reader.ReadInt32() == 1,
            };
            settings.Validate();
            return settings;
        }

        public void Validate()
        {
            bool sound = RoomName.Length <= 40 && Players >= 1 && AiOpponents >= 0 && Players + AiOpponents >= 2 && Players + AiOpponents <= MaxRealms
                && Enum.IsDefined(typeof(RegionId), Theme) && Theme < RegionId.Nocthara && Enum.IsDefined(typeof(MapSize), Size) && Wealth >= 0 && Wealth <= 2
                && Enum.IsDefined(typeof(Difficulty), Difficulty) && Speed >= 50 && Speed <= 300;
            if (!sound) throw new InvalidDataException("The match settings make no sense.");
        }
    }

    /// <summary>One place in a match: who plays which people.</summary>
    public sealed class MatchSlot
    {
        public string Name = string.Empty;
        public RegionId People;
        public bool Human;
    }

    public enum BannerKind
    {
        Crossing,
        Gold,
        Iron,
    }

    /// <summary>A place worth fighting for. Companies that stand there alone raise their colours.</summary>
    public sealed class Banner
    {
        public const double Radius = 14;
        public const int HoursToTake = 5;

        public int Id;
        public string Name = string.Empty;
        public BannerKind Kind;
        public Point Place;
        public int OwnerId = -1;
        public int ClaimantId = -1;
        public int Progress;
    }

    /// <summary>State of a match on one shared battlefield. Null in a campaign.</summary>
    public sealed class MatchState
    {
        public MatchSettings Settings = new MatchSettings();

        public List<Banner> Banners { get; } = new List<Banner>();

        public bool Over;

        public List<int> Winners { get; } = new List<int>();

        /// <summary>Hours one side has held every banner.</summary>
        public int HeldHours;
        public int HolderId = -1;
    }

    /// <summary>What the picture needs to draw a land that is made from formulas.</summary>
    public interface ILandscape : ITerrain
    {
        RegionId Theme { get; }

        bool HasWater { get; }

        double WaterLevel { get; }

        /// <summary>The earth itself, without the decks of bridges.</summary>
        double GroundAt(double x, double z);

        /// <summary>Distance to the middle of the next road.</summary>
        double RoadDistance(double x, double z);

        /// <summary>Distance to the next place where a town stands or a seat blocks the ground.</summary>
        double TownDistance(double x, double z);

        /// <summary>0 open, 1 dense wood.</summary>
        double WoodAt(double x, double z);
    }
}
