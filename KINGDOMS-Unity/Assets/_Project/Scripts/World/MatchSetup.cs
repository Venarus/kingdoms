using System;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Kingdom;

namespace Kingdoms.World
{
    /// <summary>Founds the towns of a match.</summary>
    public static class MatchSetup
    {
        private static readonly string[] Village = { "cottage", "cottage", "cottage" };
        private static readonly string[] Town = { "barracks", "woodcutter", "wheat_farm", "mill", "bakery", "cottage", "cottage", "cottage", "quarry" };

        public static KingdomState Found(string name, ulong seed, BuildingCatalog catalog, ITerrain terrain, Point start, int firstId, MatchSettings settings)
        {
            var state = new KingdomState(name, seed) { Gold = Pick(settings, 150, 320, 700), Hour = 6, NextId = firstId, StockLimit = 400, BuilderQuota = 6, Newcomers = 24, TradeCapacity = 30 };
            var simulation = new KingdomSimulation(state, catalog, terrain);
            Building seat = simulation.AddFinished(AurenholdBuildings.Stronghold, start.X, start.Z);
            Stock(state, seat, ResourceType.Wood, Pick(settings, 160, 320, 620));
            Stock(state, seat, ResourceType.Stone, Pick(settings, 120, 240, 460));
            Stock(state, seat, ResourceType.Bread, Pick(settings, 220, 380, 640));
            Stock(state, seat, ResourceType.Tools, Pick(settings, 24, 48, 90));
            Stock(state, seat, ResourceType.IronIngot, Pick(settings, 0, 10, 40));
            foreach (string id in settings.GrownTown ? Town : Village)
            {
                BuildingDefinition definition = catalog.Get(id);
                if (TryFindSite(state, terrain, definition, start, out double x, out double z)) simulation.AddFinished(id, x, z);
            }
            int people = settings.GrownTown ? 40 : 26;
            for (int i = 0; i < people; i += 1) state.Citizens.Add(new Citizen(state.TakeId()));
            state.Produced[(int)ResourceType.Gold] += state.Gold;
            return state;
        }

        // Closest level ground that leaves the way out of the gate open.
        private static bool TryFindSite(KingdomState state, ITerrain terrain, BuildingDefinition definition, Point start, out double x, out double z)
        {
            for (double radius = 22; radius < WorldSimulation.TownRadius - 6; radius += 3)
            {
                int steps = (int)(radius * Math.PI * 2 / 5);
                for (int i = 0; i < steps; i += 1)
                {
                    // Both sides in turn, beginning at the front.
                    double angle = (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * Math.PI * 2 / steps;
                    x = Math.Round(start.X + Math.Sin(angle) * radius);
                    z = Math.Round(start.Z + Math.Cos(angle) * radius);
                    if (Math.Abs(x - start.X) < 9 + definition.Width / 2 && z > start.Z) continue;
                    PlacementResult result = ConstructionSystem.CanPlace(state, terrain, definition, x, z, false);
                    if (result == PlacementResult.Allowed || result == PlacementResult.TooExpensive) return true;
                }
            }
            x = 0;
            z = 0;
            return false;
        }

        private static int Pick(MatchSettings settings, int lean, int normal, int rich) => settings.Wealth == 0 ? lean : settings.Wealth == 1 ? normal : rich;

        private static void Stock(KingdomState state, Building store, ResourceType type, int amount)
        {
            state.Produced[(int)type] += store.Store.Add(type, amount);
        }
    }
}
