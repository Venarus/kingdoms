using Kingdoms.Core;

namespace Kingdoms.Economy
{
    /// <summary>Turns worker hours and inputs into goods.</summary>
    public static class ProductionSystem
    {
        public static void Step(KingdomState state)
        {
            foreach (Building building in state.Buildings)
            {
                Recipe recipe = building.Definition.Recipe;
                if (recipe == null || !building.IsWorking) continue;
                int workers = CountWorkers(state, building.Id);
                if (workers == 0 || !CanRun(building, recipe) || IsPlentiful(state, recipe)) continue;
                building.BatchProgress += workers;
                while (building.BatchProgress >= recipe.Work && CanRun(building, recipe))
                {
                    building.BatchProgress -= recipe.Work;
                    building.Input.TryPay(recipe.Inputs);
                    foreach (ResourceAmount item in recipe.Inputs) state.Consumed[(int)item.Type] += item.Amount;
                    foreach (ResourceAmount item in recipe.Outputs)
                    {
                        building.Output.Add(item.Type, item.Amount);
                        state.Produced[(int)item.Type] += item.Amount;
                    }
                }
                // A stopped workshop does not hoard work for later.
                if (building.BatchProgress >= recipe.Work) building.BatchProgress = recipe.Work - 1;
            }
        }

        private static bool IsPlentiful(KingdomState state, Recipe recipe)
        {
            foreach (ResourceAmount item in recipe.Outputs)
            {
                int limit = item.Type == ResourceType.Bread ? state.StockLimit * 3 : state.StockLimit;
                if (state.Stored(item.Type) < limit) return false;
            }
            return true;
        }

        public static int CountWorkers(KingdomState state, int buildingId)
        {
            int count = 0;
            foreach (Citizen citizen in state.Citizens)
            {
                if (citizen.WorkplaceId == buildingId && citizen.Activity == Activity.Working) count += 1;
            }
            return count;
        }

        private static bool CanRun(Building building, Recipe recipe)
        {
            int size = 0;
            foreach (ResourceAmount item in recipe.Outputs) size += item.Amount;
            return building.Input.Has(recipe.Inputs) && building.Output.Free >= size;
        }
    }
}
