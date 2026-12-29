using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Military
{
    public enum RecruitResult
    {
        Recruited,
        NoBarracks,
        TooFewPeople,
        TooExpensive,

        /// <summary>Another people raises this elite company.</summary>
        OtherPeople,

        /// <summary>Enough elite companies are in the field.</summary>
        TooMany,
    }

    /// <summary>Turns citizens into soldiers and feeds the army from the warehouses.</summary>
    public static class RecruitmentSystem
    {
        /// <summary>Never recruits below this number of remaining citizens.</summary>
        public const int MinimumCitizens = 6;

        public static RecruitResult CanRecruit(KingdomState state, UnitDefinition unit)
        {
            if (FindBarracks(state) == null) return RecruitResult.NoBarracks;
            if (state.Citizens.Count - unit.Soldiers < MinimumCitizens) return RecruitResult.TooFewPeople;
            if (state.Gold < unit.Gold) return RecruitResult.TooExpensive;
            foreach (ResourceAmount item in unit.Cost)
            {
                if (state.Stored(item.Type) < item.Amount) return RecruitResult.TooExpensive;
            }
            return RecruitResult.Recruited;
        }

        public static RecruitResult Recruit(KingdomState state, int ownerId, UnitDefinition unit, int companyId, out Company company)
        {
            company = null;
            RecruitResult result = CanRecruit(state, unit);
            if (result != RecruitResult.Recruited) return result;
            state.TryPay(unit.Cost);
            state.Gold -= unit.Gold;
            state.Consumed[(int)ResourceType.Gold] += unit.Gold;
            // People without a job go first, then the latest arrivals.
            for (int i = 0; i < unit.Soldiers; i += 1)
            {
                int index = state.Citizens.FindLastIndex(c => c.WorkplaceId == Citizen.None);
                state.Citizens.RemoveAt(index >= 0 ? index : state.Citizens.Count - 1);
            }
            Building barracks = FindBarracks(state);
            company = new Company(companyId, ownerId, unit, new Point(barracks.X, barracks.Z + barracks.SizeZ / 2 + 4));
            return result;
        }

        /// <summary>Survivors go home as citizens.</summary>
        public static void Disband(KingdomState state, List<Company> companies, Company company)
        {
            companies.Remove(company);
            for (int i = 0; i < company.Soldiers; i += 1) state.Citizens.Add(new Citizen(state.TakeId()));
        }

        /// <summary>Once a day: one loaf for every two soldiers and one gold for every four.</summary>
        public static void Supply(KingdomState state, int ownerId, List<Company> companies)
        {
            foreach (Company company in companies)
            {
                if (company.OwnerId != ownerId) continue;
                int needed = (company.Soldiers + 1) / 2;
                int got = state.TakeStored(ResourceType.Bread, needed);
                int wage = (company.Soldiers + 3) / 4;
                bool paid = state.Gold >= wage;
                if (paid)
                {
                    state.Gold -= wage;
                    state.Consumed[(int)ResourceType.Gold] += wage;
                }
                company.Supply = Math.Max(0, Math.Min(100, company.Supply + (got == needed && paid ? 25 : -20)));
                company.Morale = Math.Min(company.Morale, BattleSystem.MoraleCap(company));
            }
        }

        private static Building FindBarracks(KingdomState state)
        {
            return state.Buildings.Find(b => b.Definition.Id == "barracks" && b.IsWorking);
        }
    }
}
