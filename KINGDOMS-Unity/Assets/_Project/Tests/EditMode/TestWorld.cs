using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Kingdom;

namespace Kingdoms.Tests.EditMode
{
    /// <summary>Flat map with a river at x &gt; 80 and a steep hill at z &lt; -60.</summary>
    internal sealed class TestTerrain : ITerrain
    {
        public double HalfSize => 100;

        public double HeightAt(double x, double z) => z < -60 ? (-60 - z) * 0.8 : 0;

        public bool IsWater(double x, double z) => x > 80;

        public bool IsBlocked(double x, double z) => false;

        public bool IsReserved(double x, double z) => false;
    }

    internal static class TestWorld
    {
        public static readonly BuildingCatalog Catalog = AurenholdBuildings.Create();

        public static KingdomSimulation Found(ulong seed = 7)
        {
            return KingdomSimulation.Found("Aurenhold", seed, Catalog, new TestTerrain());
        }

        /// <summary>Finished building without cost, for tests of a single system.</summary>
        public static Building Add(KingdomState state, string id, double x, double z)
        {
            var building = new Building(state.TakeId(), Catalog.Get(id), x, z, false) { Phase = BuildingPhase.Active };
            state.Buildings.Add(building);
            return building;
        }

        public static void Staff(KingdomState state, Building building, int workers)
        {
            for (int i = 0; i < workers; i += 1)
            {
                state.Citizens.Add(new Citizen(state.TakeId())
                {
                    WorkplaceId = building.Id,
                    Occupation = building.Definition.Occupation,
                    Activity = Activity.Working,
                });
            }
        }

        public static IEnumerable<ResourceType> AllGoods()
        {
            for (int i = 0; i < ResourceStock.TypeCount; i += 1)
            {
                if ((ResourceType)i != ResourceType.Gold) yield return (ResourceType)i;
            }
        }
    }
}
