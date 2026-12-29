using System;

namespace Kingdoms.Core
{
    public enum ResourceType
    {
        Wood,
        Stone,
        IronOre,
        IronIngot,
        Tools,
        Wheat,
        Flour,
        Bread,
        Cloth,
        Gold,
        AetherCrystal,
    }

    public readonly struct ResourceAmount
    {
        public readonly ResourceType Type;
        public readonly int Amount;

        public ResourceAmount(ResourceType type, int amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Type = type;
            Amount = amount;
        }
    }

    /// <summary>Whole units of goods with a shared capacity. Gold takes no space.</summary>
    public sealed class ResourceStock
    {
        public static readonly int TypeCount = Enum.GetValues(typeof(ResourceType)).Length;

        private readonly int[] amounts = new int[TypeCount];

        public ResourceStock(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
        }

        public int Capacity { get; set; }

        public int Used { get; private set; }

        public int Free => Math.Max(0, Capacity - Used);

        public int this[ResourceType type] => amounts[(int)type];

        /// <summary>Adds as much as fits and returns the accepted amount.</summary>
        public int Add(ResourceType type, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            int accepted = type == ResourceType.Gold ? amount : Math.Min(amount, Free);
            amounts[(int)type] += accepted;
            if (type != ResourceType.Gold) Used += accepted;
            return accepted;
        }

        /// <summary>Removes up to the requested amount and returns what was taken.</summary>
        public int Take(ResourceType type, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            int taken = Math.Min(amount, amounts[(int)type]);
            amounts[(int)type] -= taken;
            if (type != ResourceType.Gold) Used -= taken;
            return taken;
        }

        public bool Has(ResourceAmount[] cost)
        {
            foreach (ResourceAmount item in cost)
            {
                if (this[item.Type] < item.Amount) return false;
            }
            return true;
        }

        /// <summary>Removes the whole cost or nothing.</summary>
        public bool TryPay(ResourceAmount[] cost)
        {
            if (!Has(cost)) return false;
            foreach (ResourceAmount item in cost) Take(item.Type, item.Amount);
            return true;
        }
    }
}
