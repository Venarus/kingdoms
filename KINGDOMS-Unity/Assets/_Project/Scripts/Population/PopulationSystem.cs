using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Population
{
    /// <summary>Daily routine, homes, jobs, meals, taxes, mood and migration.</summary>
    public static class PopulationSystem
    {
        public const int MealHour = 18;
        public const int TaxHour = 20;
        public const int MaxTaxRate = 3;

        public static void Step(KingdomState state)
        {
            AssignHomes(state);
            AssignJobs(state);
            Activity activity = ActivityAt(state.HourOfDay);
            foreach (Citizen citizen in state.Citizens) citizen.Activity = activity;
            if (state.HourOfDay == MealHour) Eat(state);
            if (state.HourOfDay == TaxHour) CollectTaxes(state);
            if (state.HourOfDay == 0 && state.Hour > 0) Migrate(state);
        }

        public static Activity ActivityAt(int hour)
        {
            if (hour < 6 || hour >= 22) return Activity.Sleeping;
            if (hour == 6 || hour == 17) return Activity.Travelling;
            return hour < 17 ? Activity.Working : Activity.Resting;
        }

        public static bool IsWorkHour(int hour)
        {
            return ActivityAt(hour) == Activity.Working;
        }

        public static int FreeHousing(KingdomState state)
        {
            int places = 0;
            foreach (Building building in state.Buildings)
            {
                if (building.Phase != BuildingPhase.UnderConstruction) places += building.Definition.Housing;
            }
            return Math.Max(0, places - state.Citizens.Count);
        }

        public static int AverageHappiness(KingdomState state)
        {
            if (state.Citizens.Count == 0) return 0;
            int sum = 0;
            foreach (Citizen citizen in state.Citizens) sum += citizen.Happiness;
            return sum / state.Citizens.Count;
        }

        private static void AssignHomes(KingdomState state)
        {
            Dictionary<int, int> used = Count(state, c => c.HomeId);
            foreach (Citizen citizen in state.Citizens)
            {
                if (citizen.HomeId != Citizen.None) continue;
                foreach (Building building in state.Buildings)
                {
                    if (building.Phase == BuildingPhase.UnderConstruction) continue;
                    used.TryGetValue(building.Id, out int taken);
                    if (taken >= building.Definition.Housing) continue;
                    citizen.HomeId = building.Id;
                    used[building.Id] = taken + 1;
                    break;
                }
            }
        }

        // Every workplace gets its first worker before any gets its second one.
        private static void AssignJobs(KingdomState state)
        {
            Dictionary<int, int> used = Count(state, c => c.WorkplaceId);
            used.TryGetValue(Citizen.None, out int free);
            foreach (Citizen citizen in state.Citizens)
            {
                if (free <= state.BuilderQuota) return;
                if (citizen.WorkplaceId != Citizen.None) continue;
                Building best = null;
                int fewest = int.MaxValue;
                foreach (Building building in state.Buildings)
                {
                    if (!building.IsWorking) continue;
                    used.TryGetValue(building.Id, out int taken);
                    if (taken >= building.Definition.Jobs || taken >= fewest) continue;
                    best = building;
                    fewest = taken;
                }
                if (best == null) return;
                citizen.WorkplaceId = best.Id;
                citizen.Occupation = best.Definition.Occupation;
                used[best.Id] = fewest + 1;
                free -= 1;
            }
        }

        private static Dictionary<int, int> Count(KingdomState state, Func<Citizen, int> key)
        {
            var result = new Dictionary<int, int>();
            foreach (Citizen citizen in state.Citizens)
            {
                result.TryGetValue(key(citizen), out int count);
                result[key(citizen)] = count + 1;
            }
            return result;
        }

        private static void Eat(KingdomState state)
        {
            // The hungriest eat first; equal hunger keeps the order of arrival.
            var queue = new List<Citizen>(state.Citizens);
            queue.Sort((a, b) => a.Hunger != b.Hunger ? b.Hunger.CompareTo(a.Hunger) : a.Id.CompareTo(b.Id));
            foreach (Citizen citizen in queue)
            {
                bool fed = state.TakeStored(ResourceType.Bread, 1) == 1;
                citizen.Hunger = fed ? Math.Max(0, citizen.Hunger - 40) : Math.Min(100, citizen.Hunger + 20);
                int mood = 60 + (citizen.HomeId == Citizen.None ? -25 : 15) + (citizen.Hunger == 0 ? 15 : -citizen.Hunger / 2) - state.TaxRate * 12;
                mood = Math.Max(0, Math.Min(100, mood));
                citizen.Happiness += Math.Max(-10, Math.Min(10, mood - citizen.Happiness));
            }
        }

        private static void CollectTaxes(KingdomState state)
        {
            int rate = Math.Max(0, Math.Min(MaxTaxRate, state.TaxRate));
            int income = rate * state.Citizens.Count;
            state.Gold += income;
            state.Produced[(int)ResourceType.Gold] += income;
        }

        private static void Migrate(KingdomState state)
        {
            state.Citizens.RemoveAll(c => c.Hunger >= 100 || c.Happiness <= 5);
            int room = FreeHousing(state);
            bool attractive = state.Citizens.Count == 0 || AverageHappiness(state) >= 55;
            // Newcomers want to see two days of bread for everyone, themselves included.
            int fed = state.Stored(ResourceType.Bread) / 2 - state.Citizens.Count;
            if (room == 0 || !attractive || fed <= 0) return;
            int arrivals = Math.Min(Math.Min(room, fed), 1 + state.Random.Range(0, 2));
            for (int i = 0; i < arrivals; i += 1) state.Citizens.Add(new Citizen(state.TakeId()));
        }
    }
}
