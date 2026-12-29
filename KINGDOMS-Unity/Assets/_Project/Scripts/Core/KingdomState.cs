using System;
using System.Collections.Generic;

namespace Kingdoms.Core
{
    public enum BuildingPhase
    {
        UnderConstruction,
        Active,
        Upgrading,
    }

    public sealed class Building
    {
        public const int BufferCapacity = 24;

        public Building(int id, BuildingDefinition definition, double x, double z, bool turned)
        {
            Id = id;
            Definition = definition;
            X = x;
            Z = z;
            Turned = turned;
            Health = definition.MaxHealth;
            Store = new ResourceStock(definition.Storage);
        }

        public int Id { get; }

        public BuildingDefinition Definition { get; set; }

        public double X { get; }

        public double Z { get; }

        /// <summary>Rotated by a quarter turn: width and depth are swapped.</summary>
        public bool Turned { get; }

        public BuildingPhase Phase { get; set; }

        public int BuildProgress { get; set; }

        public int Health { get; set; }

        public bool RepairOrdered { get; set; }

        /// <summary>Siege damage below one health point.</summary>
        public double Wear { get; set; }

        /// <summary>Worker hours collected for the current batch.</summary>
        public int BatchProgress { get; set; }

        public ResourceStock Input { get; } = new ResourceStock(BufferCapacity);

        public ResourceStock Output { get; } = new ResourceStock(BufferCapacity);

        public ResourceStock Store { get; }

        public double SizeX => Turned ? Definition.Depth : Definition.Width;

        public double SizeZ => Turned ? Definition.Width : Definition.Depth;

        public bool IsWarehouse => Definition.Storage > 0;

        public bool IsWorking => Phase == BuildingPhase.Active;
    }

    public enum Activity
    {
        Sleeping,
        Travelling,
        Working,
        Resting,
    }

    public sealed class Citizen
    {
        public const int None = -1;

        public Citizen(int id)
        {
            Id = id;
        }

        public int Id { get; }

        public int HomeId { get; set; } = None;

        public int WorkplaceId { get; set; } = None;

        public Occupation Occupation { get; set; }

        public Activity Activity { get; set; }

        /// <summary>0 is well fed, 100 makes the citizen leave.</summary>
        public int Hunger { get; set; }

        public int Happiness { get; set; } = 60;
    }

    /// <summary>Goods on the road. The carrier is busy until they arrive.</summary>
    public sealed class Shipment
    {
        public int CarrierId;
        public int TargetId;
        public ResourceType Type;
        public int Amount;
        public int HoursLeft;
    }

    /// <summary>Everything that belongs to one kingdom. Systems change it, the save system stores it.</summary>
    public sealed class KingdomState
    {
        public KingdomState(string name, ulong seed)
        {
            Name = name;
            Random = new DeterministicRandom(seed);
        }

        public string Name { get; }

        public DeterministicRandom Random { get; }

        /// <summary>Game hours since the start. One simulation step is one hour.</summary>
        public long Hour { get; set; }

        public int HourOfDay => (int)(Hour % 24);

        public int Day => (int)(Hour / 24);

        /// <summary>Gold per citizen and day, 0 to 3.</summary>
        public int TaxRate { get; set; } = 1;

        /// <summary>This many citizens stay free of regular jobs, so building never stops.</summary>
        public int BuilderQuota { get; set; } = 2;

        public int Gold { get; set; }

        /// <summary>Workshops pause while the warehouses hold this much of their product. Bread is exempt.</summary>
        public int StockLimit { get; set; } = 100;

        /// <summary>Units foreign merchants still carry today.</summary>
        public int TradeCapacity { get; set; }

        /// <summary>Set by the treasurer of the royal council.</summary>
        public int TaxBonusPercent { get; set; }

        /// <summary>Set by the steward and the legitimacy of the ruler.</summary>
        public int HappinessBonus { get; set; }

        /// <summary>People who come each day beyond the usual one to three. Matches grow faster than campaigns.</summary>
        public int Newcomers { get; set; }

        public int NextId { get; set; } = 1;

        public List<Building> Buildings { get; } = new List<Building>();

        public List<Citizen> Citizens { get; } = new List<Citizen>();

        public List<Shipment> Shipments { get; } = new List<Shipment>();

        /// <summary>Totals since the start, used for statistics and to prove that no goods appear or vanish.</summary>
        public long[] Produced { get; } = new long[ResourceStock.TypeCount];

        public long[] Consumed { get; } = new long[ResourceStock.TypeCount];

        public long[] Lost { get; } = new long[ResourceStock.TypeCount];

        public int TakeId()
        {
            return NextId++;
        }

        public Building FindBuilding(int id)
        {
            foreach (Building building in Buildings)
            {
                if (building.Id == id) return building;
            }
            return null;
        }

        public Citizen FindCitizen(int id)
        {
            foreach (Citizen citizen in Citizens)
            {
                if (citizen.Id == id) return citizen;
            }
            return null;
        }

        /// <summary>Amount in all warehouses.</summary>
        public int Stored(ResourceType type)
        {
            int sum = 0;
            foreach (Building building in Buildings)
            {
                if (building.IsWarehouse) sum += building.Store[type];
            }
            return sum;
        }

        /// <summary>Amount anywhere in the kingdom, including workshops and carts.</summary>
        public int Total(ResourceType type)
        {
            int sum = 0;
            foreach (Building building in Buildings) sum += building.Store[type] + building.Input[type] + building.Output[type];
            foreach (Shipment shipment in Shipments)
            {
                if (shipment.Type == type) sum += shipment.Amount;
            }
            return sum;
        }

        /// <summary>Pays from the warehouses, all or nothing.</summary>
        public bool TryPay(ResourceAmount[] cost)
        {
            foreach (ResourceAmount item in cost)
            {
                if (Stored(item.Type) < item.Amount) return false;
            }
            foreach (ResourceAmount item in cost) TakeStored(item.Type, item.Amount);
            return true;
        }

        /// <summary>Takes goods out of the warehouses for use and counts them as consumed.</summary>
        public int TakeStored(ResourceType type, int amount)
        {
            int left = amount;
            foreach (Building building in Buildings)
            {
                if (left == 0) break;
                if (building.IsWarehouse) left -= building.Store.Take(type, left);
            }
            int taken = amount - left;
            Consumed[(int)type] += taken;
            return taken;
        }

        public static double Distance(Building a, Building b)
        {
            double dx = a.X - b.X;
            double dz = a.Z - b.Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Ground whose woods, roads and fords matter to an army.</summary>
    public interface IBattleGround : ITerrain
    {
        /// <summary>Factor on marching speed: above 1 on roads, below 1 in woods and fords.</summary>
        double PaceAt(double x, double z);

        /// <summary>Part of all arrows that branches stop, 0 to 1.</summary>
        double CoverAt(double x, double z);
    }

    /// <summary>What the simulation needs to know about the ground.</summary>
    public interface ITerrain
    {
        double HalfSize { get; }

        double HeightAt(double x, double z);

        bool IsWater(double x, double z);

        /// <summary>True where the castle, landmarks or other fixed objects stand.</summary>
        bool IsBlocked(double x, double z);

        /// <summary>True on squares and courtyards: people walk there, but nobody may build.</summary>
        bool IsReserved(double x, double z);
    }
}
