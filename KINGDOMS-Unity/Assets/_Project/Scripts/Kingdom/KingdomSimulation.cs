using System;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Economy;
using Kingdoms.Population;

namespace Kingdoms.Kingdom
{
    /// <summary>Runs all systems of a kingdom in a fixed order, one game hour per step.</summary>
    public sealed class KingdomSimulation
    {
        public KingdomSimulation(KingdomState state, BuildingCatalog catalog, ITerrain terrain)
        {
            State = state;
            Catalog = catalog;
            Terrain = terrain;
        }

        public KingdomState State { get; }

        public BuildingCatalog Catalog { get; }

        public ITerrain Terrain { get; }

        /// <summary>A new kingdom: one warehouse with supplies, two cottages, eight people.</summary>
        public static KingdomSimulation Found(string name, ulong seed, BuildingCatalog catalog, ITerrain terrain, double x = 0, double z = 0, int firstId = 1)
        {
            var state = new KingdomState(name, seed) { Gold = 50, Hour = 6, NextId = firstId };
            var simulation = new KingdomSimulation(state, catalog, terrain);
            Building warehouse = simulation.AddFinished("warehouse", x, z);
            Stock(state, warehouse, ResourceType.Wood, 160);
            Stock(state, warehouse, ResourceType.Stone, 100);
            Stock(state, warehouse, ResourceType.Bread, 100);
            Stock(state, warehouse, ResourceType.Tools, 8);
            simulation.AddFinished("cottage", x - 14, z);
            simulation.AddFinished("cottage", x - 14, z + 9);
            for (int i = 0; i < 8; i += 1) state.Citizens.Add(new Citizen(state.TakeId()));
            state.Produced[(int)ResourceType.Gold] += state.Gold;
            return simulation;
        }

        public void Step()
        {
            PopulationSystem.Step(State);
            LogisticsSystem.Step(State);
            ProductionSystem.Step(State);
            ConstructionSystem.Step(State, Catalog);
            State.Hour += 1;
        }

        public void RunDays(int days)
        {
            if (days < 0) throw new ArgumentOutOfRangeException(nameof(days));
            for (int i = 0; i < days * 24; i += 1) Step();
        }

        public PlacementResult Place(string id, double x, double z, bool turned = false)
        {
            return ConstructionSystem.Place(State, Terrain, Catalog.Get(id), x, z, turned, out _);
        }

        /// <summary>Puts a finished building there without asking the rules. For founding a kingdom.</summary>
        public Building AddFinished(string id, double x, double z)
        {
            var building = new Building(State.TakeId(), Catalog.Get(id), x, z, false) { Phase = BuildingPhase.Active };
            State.Buildings.Add(building);
            return building;
        }

        private static void Stock(KingdomState state, Building warehouse, ResourceType type, int amount)
        {
            state.Produced[(int)type] += warehouse.Store.Add(type, amount);
        }
    }
}
