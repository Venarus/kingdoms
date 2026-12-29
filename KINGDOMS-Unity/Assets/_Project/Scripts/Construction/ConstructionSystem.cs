using System;
using Kingdoms.Core;

namespace Kingdoms.Construction
{
    public enum PlacementResult
    {
        Allowed,
        OutsideMap,
        InWater,
        TooSteep,
        Blocked,
        TooExpensive,

        /// <summary>Too far from the own town or too close to the seat of another ruler.</summary>
        OutsideTerritory,
    }

    /// <summary>Placement rules, building work, upgrades, damage and repairs.</summary>
    public static class ConstructionSystem
    {
        public const double Gap = 1;
        public const double MaxHeightDifference = 1.6;
        public const int BuildersPerSite = 4;
        public const int RepairPerHour = 5;
        public const int HealthPerWood = 25;

        public static PlacementResult CanPlace(KingdomState state, ITerrain terrain, BuildingDefinition definition, double x, double z, bool turned)
        {
            double halfX = (turned ? definition.Depth : definition.Width) / 2;
            double halfZ = (turned ? definition.Width : definition.Depth) / 2;
            if (Math.Abs(x) + halfX > terrain.HalfSize || Math.Abs(z) + halfZ > terrain.HalfSize) return PlacementResult.OutsideMap;
            double low = double.MaxValue;
            double high = double.MinValue;
            for (int i = -2; i <= 2; i += 1)
            {
                for (int k = -2; k <= 2; k += 1)
                {
                    double px = x + halfX * i / 2;
                    double pz = z + halfZ * k / 2;
                    if (terrain.IsWater(px, pz)) return PlacementResult.InWater;
                    if (terrain.IsBlocked(px, pz) || terrain.IsReserved(px, pz)) return PlacementResult.Blocked;
                    double height = terrain.HeightAt(px, pz);
                    low = Math.Min(low, height);
                    high = Math.Max(high, height);
                }
            }
            if (high - low > MaxHeightDifference) return PlacementResult.TooSteep;
            foreach (Building other in state.Buildings)
            {
                bool apart = Math.Abs(other.X - x) >= other.SizeX / 2 + halfX + Gap || Math.Abs(other.Z - z) >= other.SizeZ / 2 + halfZ + Gap;
                if (!apart) return PlacementResult.Blocked;
            }
            foreach (ResourceAmount item in definition.Cost)
            {
                if (state.Stored(item.Type) < item.Amount) return PlacementResult.TooExpensive;
            }
            return PlacementResult.Allowed;
        }

        /// <summary>Pays for the building and opens a construction site.</summary>
        public static PlacementResult Place(KingdomState state, ITerrain terrain, BuildingDefinition definition, double x, double z, bool turned, out Building site)
        {
            site = null;
            PlacementResult result = CanPlace(state, terrain, definition, x, z, turned);
            if (result != PlacementResult.Allowed) return result;
            state.TryPay(definition.Cost);
            site = new Building(state.TakeId(), definition, x, z, turned) { Phase = BuildingPhase.UnderConstruction, Health = 1 };
            state.Buildings.Add(site);
            return result;
        }

        public static bool StartUpgrade(KingdomState state, BuildingCatalog catalog, Building building)
        {
            if (building.Phase != BuildingPhase.Active || building.Definition.UpgradeTo == null) return false;
            if (!state.TryPay(catalog.Get(building.Definition.UpgradeTo).Cost)) return false;
            building.Phase = BuildingPhase.Upgrading;
            building.BuildProgress = 0;
            return true;
        }

        /// <summary>Citizens without a job are the builders.</summary>
        public static void Step(KingdomState state, BuildingCatalog catalog)
        {
            int builders = 0;
            foreach (Citizen citizen in state.Citizens)
            {
                if (citizen.WorkplaceId == Citizen.None && citizen.Activity == Activity.Working) builders += 1;
            }
            foreach (Building building in state.Buildings)
            {
                if (builders == 0) return;
                if (building.Phase != BuildingPhase.Active) builders -= Build(building, catalog, Math.Min(builders, BuildersPerSite));
                else if (building.RepairOrdered) builders -= Repair(state, building);
            }
        }

        private static int Build(Building building, BuildingCatalog catalog, int crew)
        {
            bool upgrade = building.Phase == BuildingPhase.Upgrading;
            BuildingDefinition goal = upgrade ? catalog.Get(building.Definition.UpgradeTo) : building.Definition;
            int before = building.BuildProgress;
            building.BuildProgress = Math.Min(goal.BuildWork, before + crew);
            if (!upgrade) building.Health += goal.MaxHealth * building.BuildProgress / goal.BuildWork - goal.MaxHealth * before / goal.BuildWork;
            if (building.BuildProgress < goal.BuildWork) return crew;
            if (upgrade) building.Health += goal.MaxHealth - building.Definition.MaxHealth;
            building.Definition = goal;
            building.Health = Math.Min(building.Health, goal.MaxHealth);
            building.Phase = BuildingPhase.Active;
            return crew;
        }

        private static int Repair(KingdomState state, Building building)
        {
            int missing = building.Definition.MaxHealth - building.Health;
            int gain = Math.Min(missing, RepairPerHour);
            // One wood pays for every started block of 25 health.
            int blocks = (building.Health + gain + HealthPerWood - 1) / HealthPerWood - (building.Health + HealthPerWood - 1) / HealthPerWood;
            if (blocks > 0 && state.TakeStored(ResourceType.Wood, blocks) < blocks) return 0;
            building.Health += gain;
            if (building.Health >= building.Definition.MaxHealth) building.RepairOrdered = false;
            return 1;
        }

        /// <summary>Returns true when the building was destroyed.</summary>
        public static bool Damage(KingdomState state, Building building, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            building.Health -= amount;
            if (building.Health > 0) return false;
            state.Buildings.Remove(building);
            for (int i = 0; i < ResourceStock.TypeCount; i += 1)
            {
                var type = (ResourceType)i;
                state.Lost[i] += building.Store[type] + building.Input[type] + building.Output[type];
            }
            foreach (Citizen citizen in state.Citizens)
            {
                if (citizen.HomeId == building.Id) citizen.HomeId = Citizen.None;
                if (citizen.WorkplaceId != building.Id) continue;
                citizen.WorkplaceId = Citizen.None;
                citizen.Occupation = Occupation.None;
            }
            return true;
        }
    }
}
