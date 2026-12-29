using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Economy
{
    /// <summary>Carriers bring inputs to workshops first, then fetch finished goods.</summary>
    public static class LogisticsSystem
    {
        public const int CartSize = 8;
        public const double MetresPerHour = 60;

        /// <summary>Inputs are kept in stock for this many batches.</summary>
        public const int BatchesAhead = 4;

        public static void Step(KingdomState state)
        {
            Arrive(state);
            foreach (Citizen carrier in FreeCarriers(state))
            {
                if (!SendInputs(state, carrier) && !FetchOutputs(state, carrier)) return;
            }
        }

        private static void Arrive(KingdomState state)
        {
            for (int i = 0; i < state.Shipments.Count; i += 1)
            {
                Shipment shipment = state.Shipments[i];
                shipment.HoursLeft -= 1;
                if (shipment.HoursLeft > 0) continue;
                state.Shipments.RemoveAt(i);
                i -= 1;
                Unload(state, shipment);
            }
        }

        private static void Unload(KingdomState state, Shipment shipment)
        {
            int left = shipment.Amount;
            Building target = state.FindBuilding(shipment.TargetId);
            if (target != null) left -= (target.IsWarehouse ? target.Store : target.Input).Add(shipment.Type, left);
            foreach (Building building in state.Buildings)
            {
                if (left == 0) return;
                if (building.IsWarehouse && building.IsWorking) left -= building.Store.Add(shipment.Type, left);
            }
            state.Lost[(int)shipment.Type] += left;
        }

        private static List<Citizen> FreeCarriers(KingdomState state)
        {
            var busy = new HashSet<int>();
            foreach (Shipment shipment in state.Shipments) busy.Add(shipment.CarrierId);
            var free = new List<Citizen>();
            foreach (Citizen citizen in state.Citizens)
            {
                if (citizen.Occupation == Occupation.Carrier && citizen.Activity == Activity.Working && !busy.Contains(citizen.Id)) free.Add(citizen);
            }
            return free;
        }

        private static bool SendInputs(KingdomState state, Citizen carrier)
        {
            foreach (Building building in state.Buildings)
            {
                Recipe recipe = building.Definition.Recipe;
                if (recipe == null || !building.IsWorking) continue;
                foreach (ResourceAmount item in recipe.Inputs)
                {
                    int coming = building.Input[item.Type] + OnTheWay(state, building.Id, item.Type);
                    int wanted = Math.Min(item.Amount * BatchesAhead - coming, CartSize);
                    // Half-empty carts would keep every carrier busy with crumbs.
                    if (wanted * 2 < Math.Min(item.Amount * BatchesAhead, CartSize)) continue;
                    Building source = Nearest(state, building, w => w.Store[item.Type] > 0);
                    if (source == null) continue;
                    int amount = source.Store.Take(item.Type, wanted);
                    Send(state, carrier, source, building, item.Type, amount);
                    return true;
                }
            }
            return false;
        }

        private static bool FetchOutputs(KingdomState state, Citizen carrier)
        {
            Building fullest = null;
            int most = 0;
            bool hungry = state.Stored(ResourceType.Bread) < state.Citizens.Count * 4;
            foreach (Building building in state.Buildings)
            {
                int rank = building.Output.Used + (hungry && building.Output[ResourceType.Bread] > 0 ? 100 : 0);
                if (!building.IsWorking || rank <= most) continue;
                fullest = building;
                most = rank;
            }
            if (fullest == null) return false;
            Building target = Nearest(state, fullest, w => w.Store.Free > IncomingTo(state, w.Id));
            if (target == null) return false;
            foreach (ResourceAmount item in fullest.Definition.Recipe.Outputs)
            {
                int room = target.Store.Free - IncomingTo(state, target.Id);
                int amount = fullest.Output.Take(item.Type, Math.Min(CartSize, room));
                if (amount == 0) continue;
                Send(state, carrier, fullest, target, item.Type, amount);
                return true;
            }
            return false;
        }

        private static void Send(KingdomState state, Citizen carrier, Building from, Building to, ResourceType type, int amount)
        {
            state.Shipments.Add(new Shipment
            {
                CarrierId = carrier.Id,
                TargetId = to.Id,
                Type = type,
                Amount = amount,
                HoursLeft = Math.Max(1, (int)Math.Ceiling(KingdomState.Distance(from, to) / MetresPerHour)),
            });
        }

        private static int OnTheWay(KingdomState state, int buildingId, ResourceType type)
        {
            int sum = 0;
            foreach (Shipment shipment in state.Shipments)
            {
                if (shipment.TargetId == buildingId && shipment.Type == type) sum += shipment.Amount;
            }
            return sum;
        }

        private static int IncomingTo(KingdomState state, int buildingId)
        {
            int sum = 0;
            foreach (Shipment shipment in state.Shipments)
            {
                if (shipment.TargetId == buildingId) sum += shipment.Amount;
            }
            return sum;
        }

        private static Building Nearest(KingdomState state, Building from, Func<Building, bool> accepts)
        {
            Building best = null;
            double distance = double.MaxValue;
            foreach (Building building in state.Buildings)
            {
                if (!building.IsWarehouse || !building.IsWorking || !accepts(building)) continue;
                double d = KingdomState.Distance(from, building);
                if (d >= distance) continue;
                best = building;
                distance = d;
            }
            return best;
        }
    }
}
