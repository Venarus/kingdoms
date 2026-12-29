using System;
using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Dynasty;
using Kingdoms.Military;

namespace Kingdoms.World
{
    public enum RegionId
    {
        Aurenhold,
        Varkhen,
        Thalmor,
        Eldraeth,
        Drakhmar,
        Nocthara,

        /// <summary>The shared map of a match, no region of Eldoria.</summary>
        Battlefield,
    }

    /// <summary>Character of an AI ruler, 0 to 100 each.</summary>
    public sealed class AiProfile
    {
        public int Ambition = 50;
        public int Caution = 50;
        public int Honour = 50;
        public int Greed = 50;
    }

    /// <summary>One kingdom with its people, court and region.</summary>
    public sealed class Realm
    {
        public int Id;
        public string Name;
        /// <summary>The people: architecture, armour and banners.</summary>
        public RegionId Region;

        /// <summary>The map the kingdom stands on: the own region in a campaign, the battlefield in a match.</summary>
        public RegionId Land;
        public KingdomState Kingdom;
        public DynastyState Dynasty;

        /// <summary>Null for a human player.</summary>
        public AiProfile Ai;

        /// <summary>Id of the kingdom this one was forced to serve, or -1.</summary>
        public int OverlordId = -1;

        /// <summary>Hours the region has been held by enemies without defenders.</summary>
        public int OccupiedHours;

        /// <summary>The stronghold fell; the player only watches now.</summary>
        public bool Defeated;

        /// <summary>Won in war and by holding banners, spent on the powers of the ruler.</summary>
        public double Renown = PowerSystem.StartingRenown;

        /// <summary>Tick at which each of the two powers may be used again.</summary>
        public long[] PowerReady = new long[2];
    }

    /// <summary>Companies fight in the map of the region they stand in; between regions they are on the road.</summary>
    public sealed class ArmyEntry
    {
        public Company Company;
        public RegionId Region;

        /// <summary>Hours until arrival, 0 when the company is on a map.</summary>
        public int TravelHours;
    }

    public sealed class WorldNews
    {
        public int Day;
        public int RealmId;
        public string Text;
    }

    public sealed class WorldState
    {
        public const int NewsLimit = 120;

        public long Tick { get; set; }

        public int NextCompanyId { get; set; } = 1;

        public List<Realm> Realms { get; } = new List<Realm>();

        public List<ArmyEntry> Army { get; } = new List<ArmyEntry>();

        public DiplomacyState Diplomacy { get; } = new DiplomacyState();

        public List<WorldNews> News { get; } = new List<WorldNews>();

        /// <summary>Null in a campaign.</summary>
        public MatchState Match { get; set; }

        /// <summary>Powers of rulers that work on the field right now.</summary>
        public List<ActivePower> Powers { get; } = new List<ActivePower>();

        public int Day => Realms.Count == 0 ? 0 : Realms[0].Kingdom.Day;

        public Realm Find(int id)
        {
            return id >= 0 && id < Realms.Count ? Realms[id] : null;
        }

        public Realm OwnerOf(RegionId region)
        {
            return Realms.Find(r => r.Land == region);
        }

        public List<int> RealmIds()
        {
            return Realms.ConvertAll(r => r.Id);
        }

        public double Strength(int realmId)
        {
            double sum = 0;
            foreach (ArmyEntry entry in Army)
            {
                if (entry.Company.OwnerId == realmId) sum += entry.Company.Strength;
            }
            return sum;
        }

        public void Tell(int realmId, string text)
        {
            News.Add(new WorldNews { Day = Day, RealmId = realmId, Text = text });
            if (News.Count > NewsLimit) News.RemoveAt(0);
        }
    }

    /// <summary>Which regions touch and how far apart they are.</summary>
    public static class Eldoria
    {
        private static readonly (RegionId A, RegionId B, int Hours)[] Roads =
        {
            (RegionId.Aurenhold, RegionId.Varkhen, 30),
            (RegionId.Aurenhold, RegionId.Thalmor, 26),
            (RegionId.Aurenhold, RegionId.Eldraeth, 28),
            (RegionId.Aurenhold, RegionId.Nocthara, 34),
            (RegionId.Varkhen, RegionId.Drakhmar, 28),
            (RegionId.Thalmor, RegionId.Eldraeth, 24),
            (RegionId.Eldraeth, RegionId.Nocthara, 30),
            (RegionId.Drakhmar, RegionId.Nocthara, 36),
        };

        public static bool AreNeighbours(RegionId a, RegionId b)
        {
            foreach ((RegionId x, RegionId y, int _) in Roads)
            {
                if ((x == a && y == b) || (x == b && y == a)) return true;
            }
            return false;
        }

        /// <summary>Hours of the shortest way.</summary>
        public static int TravelHours(RegionId from, RegionId to)
        {
            int count = Enum.GetValues(typeof(RegionId)).Length;
            var best = new int[count];
            for (int i = 0; i < count; i += 1) best[i] = i == (int)from ? 0 : int.MaxValue / 2;
            for (int round = 0; round < count; round += 1)
            {
                foreach ((RegionId a, RegionId b, int hours) in Roads)
                {
                    best[(int)b] = Math.Min(best[(int)b], best[(int)a] + hours);
                    best[(int)a] = Math.Min(best[(int)a], best[(int)b] + hours);
                }
            }
            return best[(int)to];
        }
    }
}
