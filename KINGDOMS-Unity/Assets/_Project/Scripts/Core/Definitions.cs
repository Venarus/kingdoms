using System;
using System.Collections.Generic;

namespace Kingdoms.Core
{
    public enum Occupation
    {
        None,
        Farmer,
        Miller,
        Baker,
        Woodcutter,
        Quarryman,
        Miner,
        Smelter,
        Blacksmith,
        Carrier,
    }

    public sealed class Recipe
    {
        public static readonly ResourceAmount[] Nothing = new ResourceAmount[0];

        public Recipe(int work, ResourceAmount[] inputs, ResourceAmount[] outputs)
        {
            if (work <= 0) throw new ArgumentOutOfRangeException(nameof(work));
            Work = work;
            Inputs = inputs;
            Outputs = outputs;
        }

        /// <summary>Worker hours for one batch.</summary>
        public int Work { get; }

        public ResourceAmount[] Inputs { get; }

        public ResourceAmount[] Outputs { get; }
    }

    /// <summary>Static data of a building type. Filled from ScriptableObjects in the game, from code in tests.</summary>
    public sealed class BuildingDefinition
    {
        public string Id;
        public string DisplayName;

        /// <summary>GLB asset of the 3D workshop. Empty while no model exists.</summary>
        public string AssetId = string.Empty;

        public double Width = 6;
        public double Depth = 6;
        public ResourceAmount[] Cost = Recipe.Nothing;
        public int BuildWork = 20;
        public int MaxHealth = 100;
        public int Housing;
        public int Jobs;
        public Occupation Occupation;
        public Recipe Recipe;

        /// <summary>Capacity of the shared store. Only warehouses have one.</summary>
        public int Storage;

        public string UpgradeTo;

        /// <summary>Damage of the garrison's arrows per volley, 0 for unarmed buildings.</summary>
        public double ArrowDamage;
        public double ArrowRange;

        /// <summary>False for the ruler's seat: it stands from the start and cannot be replaced.</summary>
        public bool Buildable = true;

        /// <summary>Gold a market earns each day.</summary>
        public int GoldPerDay;
    }

    public sealed class BuildingCatalog
    {
        private readonly Dictionary<string, BuildingDefinition> definitions = new Dictionary<string, BuildingDefinition>();

        public BuildingCatalog(IEnumerable<BuildingDefinition> items)
        {
            foreach (BuildingDefinition item in items) definitions.Add(item.Id, item);
            foreach (BuildingDefinition item in definitions.Values)
            {
                if (item.UpgradeTo != null && !definitions.ContainsKey(item.UpgradeTo))
                {
                    throw new ArgumentException($"{item.Id} upgrades to unknown building {item.UpgradeTo}");
                }
            }
        }

        public IEnumerable<BuildingDefinition> All => definitions.Values;

        public BuildingDefinition Get(string id)
        {
            if (!definitions.TryGetValue(id, out BuildingDefinition definition))
            {
                throw new KeyNotFoundException($"Unknown building: {id}");
            }
            return definition;
        }
    }

    /// <summary>First balance pass for Aurenhold. One farm, mill and bakery feed about twenty people.</summary>
    public static class AurenholdBuildings
    {
        /// <summary>Seat of a ruler in a match. Whoever loses it has lost.</summary>
        public const string Stronghold = "stronghold";

        public static BuildingCatalog Create()
        {
            return new BuildingCatalog(new[]
            {
                new BuildingDefinition { Id = "warehouse", DisplayName = "Warehouse", AssetId = "SM_AUR_Warehouse_A", Width = 13, Depth = 9, Cost = Cost(20, 10), BuildWork = 40, MaxHealth = 250, Jobs = 4, Occupation = Occupation.Carrier, Storage = 600 },
                new BuildingDefinition { Id = "cottage", DisplayName = "Cottage", AssetId = "SM_AUR_House_Small_A", Width = 7, Depth = 6, Cost = Cost(10, 4), BuildWork = 24, Housing = 4, UpgradeTo = "townhouse" },
                new BuildingDefinition { Id = "townhouse", DisplayName = "Townhouse", AssetId = "SM_AUR_House_Medium_A", Width = 8, Depth = 7.5, Cost = Cost(14, 12, 2), BuildWork = 36, MaxHealth = 180, Housing = 8 },
                new BuildingDefinition { Id = "wheat_farm", DisplayName = "Wheat farm", AssetId = "SM_AUR_Barn_A", Width = 13, Depth = 9, Cost = Cost(14, 2), BuildWork = 24, Jobs = 4, Occupation = Occupation.Farmer, Recipe = new Recipe(8, Recipe.Nothing, Of(ResourceType.Wheat, 2)) },
                new BuildingDefinition { Id = "mill", DisplayName = "Mill", AssetId = "SM_AUR_Windmill_A", Width = 8, Depth = 8, Cost = Cost(16, 14), BuildWork = 36, MaxHealth = 160, Jobs = 2, Occupation = Occupation.Miller, Recipe = new Recipe(4, Of(ResourceType.Wheat, 2), Of(ResourceType.Flour, 2)) },
                new BuildingDefinition { Id = "bakery", DisplayName = "Bakery", AssetId = "SM_AUR_Bakery_A", Width = 9, Depth = 8, Cost = Cost(12, 12), BuildWork = 30, Jobs = 2, Occupation = Occupation.Baker, Recipe = new Recipe(4, Of(ResourceType.Flour, 2), Of(ResourceType.Bread, 4)) },
                new BuildingDefinition { Id = "woodcutter", DisplayName = "Woodcutter", AssetId = "SM_AUR_Woodcutter_A", Width = 8, Depth = 7, Cost = Cost(6, 0), BuildWork = 14, Jobs = 2, Occupation = Occupation.Woodcutter, Recipe = new Recipe(5, Recipe.Nothing, Of(ResourceType.Wood, 2)) },
                new BuildingDefinition { Id = "quarry", DisplayName = "Quarry", AssetId = "SM_AUR_Quarry_A", Width = 9, Depth = 9, Cost = Cost(10, 0), BuildWork = 18, Jobs = 2, Occupation = Occupation.Quarryman, Recipe = new Recipe(5, Recipe.Nothing, Of(ResourceType.Stone, 1)) },
                new BuildingDefinition { Id = "iron_mine", DisplayName = "Iron mine", AssetId = "SM_AUR_IronMine_A", Width = 9, Depth = 9, Cost = Cost(18, 6), BuildWork = 30, Jobs = 3, Occupation = Occupation.Miner, Recipe = new Recipe(5, Recipe.Nothing, Of(ResourceType.IronOre, 1)) },
                new BuildingDefinition { Id = "smelter", DisplayName = "Smelter", AssetId = "SM_AUR_Smelter_A", Width = 8, Depth = 7, Cost = Cost(8, 18), BuildWork = 30, Jobs = 2, Occupation = Occupation.Smelter, Recipe = new Recipe(6, new[] { new ResourceAmount(ResourceType.IronOre, 2), new ResourceAmount(ResourceType.Wood, 1) }, Of(ResourceType.IronIngot, 1)) },
                new BuildingDefinition { Id = "blacksmith", DisplayName = "Blacksmith", AssetId = "SM_AUR_Blacksmith_A", Width = 9.5, Depth = 7.5, Cost = Cost(14, 14), BuildWork = 32, Jobs = 2, Occupation = Occupation.Blacksmith, Recipe = new Recipe(6, new[] { new ResourceAmount(ResourceType.IronIngot, 1), new ResourceAmount(ResourceType.Wood, 1) }, Of(ResourceType.Tools, 1)) },
                new BuildingDefinition { Id = "barracks", DisplayName = "Barracks", AssetId = "SM_AUR_Barracks_A", Width = 14, Depth = 9, Cost = Cost(24, 24), BuildWork = 48, MaxHealth = 260 },
                new BuildingDefinition { Id = "watchtower", DisplayName = "Watchtower", AssetId = "SM_AUR_Castle_Tower_B", Width = 7, Depth = 7, Cost = Cost(8, 34), BuildWork = 44, MaxHealth = 420, ArrowDamage = 6, ArrowRange = 40 },
                new BuildingDefinition { Id = "market", DisplayName = "Market", AssetId = "SM_AUR_Market_A", Width = 11, Depth = 9, Cost = Cost(22, 8), BuildWork = 30, MaxHealth = 140, GoldPerDay = 14 },
                new BuildingDefinition { Id = Stronghold, DisplayName = "Stronghold", AssetId = "SM_AUR_Stronghold_A", Width = 38, Depth = 33, BuildWork = 1, MaxHealth = 2000, Housing = 30, Jobs = 6, Occupation = Occupation.Carrier, Storage = 2600, ArrowDamage = 13, ArrowRange = 48, Buildable = false },
            });
        }

        private static ResourceAmount[] Of(ResourceType type, int amount)
        {
            return new[] { new ResourceAmount(type, amount) };
        }

        private static ResourceAmount[] Cost(int wood, int stone, int tools = 0)
        {
            var list = new List<ResourceAmount>();
            if (wood > 0) list.Add(new ResourceAmount(ResourceType.Wood, wood));
            if (stone > 0) list.Add(new ResourceAmount(ResourceType.Stone, stone));
            if (tools > 0) list.Add(new ResourceAmount(ResourceType.Tools, tools));
            return list.ToArray();
        }
    }
}
