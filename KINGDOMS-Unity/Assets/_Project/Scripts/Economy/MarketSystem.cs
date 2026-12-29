using System;
using Kingdoms.Core;

namespace Kingdoms.Economy
{
    /// <summary>Foreign merchants. Every trade agreement brings a caravan with limited room per day.</summary>
    public static class MarketSystem
    {
        public const int UnitsPerAgreement = 15;

        /// <summary>Price in gold for one unit bought by the kingdom.</summary>
        public static int BuyPrice(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Bread: return 2;
                case ResourceType.Wheat:
                case ResourceType.Flour:
                case ResourceType.Wood: return 2;
                case ResourceType.Stone:
                case ResourceType.IronOre: return 3;
                case ResourceType.IronIngot: return 8;
                case ResourceType.Cloth: return 9;
                case ResourceType.Tools: return 14;
                case ResourceType.AetherCrystal: return 120;
                default: throw new ArgumentException("Gold is not a trade good.");
            }
        }

        public static int SellPrice(ResourceType type)
        {
            return Math.Max(1, BuyPrice(type) / 2);
        }

        /// <summary>Buys up to the wanted amount and returns what arrived in the warehouses.</summary>
        public static int Buy(KingdomState state, ResourceType type, int amount)
        {
            int price = BuyPrice(type);
            int affordable = Math.Min(Math.Min(amount, state.TradeCapacity), state.Gold / price);
            int stored = 0;
            foreach (Building building in state.Buildings)
            {
                if (building.IsWarehouse && building.IsWorking && stored < affordable) stored += building.Store.Add(type, affordable - stored);
            }
            state.TradeCapacity -= stored;
            state.Gold -= stored * price;
            state.Consumed[(int)ResourceType.Gold] += stored * price;
            state.Produced[(int)type] += stored;
            return stored;
        }

        public static int Sell(KingdomState state, ResourceType type, int amount)
        {
            int sold = state.TakeStored(type, Math.Min(amount, state.TradeCapacity));
            int income = sold * SellPrice(type);
            state.TradeCapacity -= sold;
            state.Gold += income;
            state.Produced[(int)ResourceType.Gold] += income;
            return sold;
        }

        /// <summary>Daily costs of the buildings. An empty treasury lets them decay.</summary>
        public static void PayUpkeep(KingdomState state)
        {
            foreach (Building building in state.Buildings)
            {
                if (!building.IsWorking) continue;
                int cost = building.Definition.MaxHealth >= 150 ? 2 : 1;
                if (state.Gold >= cost)
                {
                    state.Gold -= cost;
                    state.Consumed[(int)ResourceType.Gold] += cost;
                }
                else if (building.Health > building.Definition.MaxHealth / 2)
                {
                    building.Health -= 1;
                }
            }
        }
    }
}
