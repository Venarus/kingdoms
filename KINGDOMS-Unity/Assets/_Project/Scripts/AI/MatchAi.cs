using System;
using System.Collections.Generic;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Economy;
using Kingdoms.Military;
using Kingdoms.Population;
using Kingdoms.World;

namespace Kingdoms.AI
{
    /// <summary>
    /// Opponent in a match. Builds a working town, raises a mixed army, defends itself first, then takes
    /// banners and finally marches on the closest stronghold with rams behind the line. It sees and pays
    /// what a player sees and pays; difficulty only changes how often it thinks and how bold it is.
    /// </summary>
    public sealed class MatchAi
    {
        private static readonly string[] Army = { "spearmen", "archers", "infantry", "archers", "cavalry", "heavy_infantry", "ram", "infantry", "archers", "spearmen", "cavalry", "catapult" };

        private readonly WorldSimulation world;

        public MatchAi(WorldSimulation world)
        {
            this.world = world;
        }

        private WorldState State => world.State;

        private Difficulty Level => State.Match.Settings.Difficulty;

        public void Think()
        {
            if (State.Match.Over) return;
            long hour = State.Tick / WorldSimulation.TicksPerHour;
            int pause = Level == Difficulty.Hard ? 1 : Level == Difficulty.Normal ? 2 : 4;
            foreach (Realm realm in State.Realms)
            {
                if (realm.Ai == null || realm.Defeated) continue;
                if ((hour + realm.Id) % pause == 0)
                {
                    Command(realm);
                    UsePowers(realm);
                }
                if ((hour + realm.Id) % (pause * 2) == 0)
                {
                    Build(realm);
                    Recruit(realm);
                }
                if (realm.Kingdom.HourOfDay == 7) Rule(realm);
            }
        }

        // ---- town --------------------------------------------------------------

        private void Rule(Realm realm)
        {
            KingdomState kingdom = realm.Kingdom;
            kingdom.TaxRate = PopulationSystem.AverageHappiness(kingdom) > 62 ? 2 : 1;
            int people = kingdom.Citizens.Count;
            Buy(kingdom, ResourceType.Bread, people * 3);
            Buy(kingdom, ResourceType.Tools, 12);
            Buy(kingdom, ResourceType.Wood, 40);
            Buy(kingdom, ResourceType.Stone, 25);
            foreach (Building building in kingdom.Buildings)
            {
                if (building.IsWorking && building.Health < building.Definition.MaxHealth) building.RepairOrdered = true;
            }
            foreach (Proposal proposal in State.Diplomacy.Proposals.FindAll(p => p.ToId == realm.Id))
            {
                // A match is played to its end: trade is welcome, peace and alliances with rivals are not.
                if (proposal.Type == TreatyType.TradeAgreement) DiplomacySystem.Accept(State.Diplomacy, proposal, State.Day);
                else DiplomacySystem.Refuse(State.Diplomacy, proposal);
            }
        }

        private static void Buy(KingdomState kingdom, ResourceType type, int wanted)
        {
            int missing = wanted - kingdom.Stored(type);
            if (missing > 0 && kingdom.Gold > 60) MarketSystem.Buy(kingdom, type, missing);
        }

        /// <summary>What the town needs next, or null.</summary>
        public static string NextBuilding(KingdomState kingdom, Difficulty level)
        {
            int Count(string id) => kingdom.Buildings.FindAll(b => b.Definition.Id == id).Count;
            int sites = kingdom.Buildings.FindAll(b => b.Phase == BuildingPhase.UnderConstruction).Count;
            if (sites >= (level == Difficulty.Easy ? 1 : 2)) return null;
            int people = kingdom.Citizens.Count;
            if (Count("woodcutter") == 0) return "woodcutter";
            if (Count("barracks") == 0) return "barracks";
            if (Count("wheat_farm") == 0) return "wheat_farm";
            if (Count("mill") == 0) return "mill";
            if (Count("bakery") == 0) return "bakery";
            if (PopulationSystem.FreeHousing(kingdom) < 6) return kingdom.Stored(ResourceType.Tools) > 20 ? "townhouse" : "cottage";
            if (Count("quarry") == 0) return "quarry";
            if (Count("market") == 0) return "market";
            if (Count("iron_mine") == 0) return "iron_mine";
            if (Count("smelter") == 0) return "smelter";
            if (Count("blacksmith") == 0) return "blacksmith";
            if (Count("woodcutter") < 2) return "woodcutter";
            int chains = 1 + people / 30;
            if (Count("wheat_farm") < chains) return "wheat_farm";
            if (Count("mill") < chains) return "mill";
            if (Count("bakery") < chains) return "bakery";
            if (Count("watchtower") < (level == Difficulty.Easy ? 1 : 2)) return "watchtower";
            if (Count("market") < 1 + people / 50) return "market";
            return null;
        }

        private void Build(Realm realm)
        {
            string wanted = NextBuilding(realm.Kingdom, Level);
            if (wanted == null) return;
            BuildingDefinition definition = world.Catalog.Get(wanted);
            foreach (ResourceAmount item in definition.Cost)
            {
                if (realm.Kingdom.Stored(item.Type) < item.Amount) return;
            }
            Building seat = SeatOf(realm);
            if (seat == null) return;
            // Towers look towards the enemy, everything else gathers around the seat.
            Point centre = new Point(seat.X, seat.Z);
            if (wanted == "watchtower") centre = new Point(seat.X - Math.Sign(seat.X) * 30, seat.Z);
            for (double radius = wanted == "watchtower" ? 0 : 22; radius < WorldSimulation.TownRadius; radius += 4)
            {
                int steps = Math.Max(1, (int)(radius * Math.PI * 2 / 6));
                for (int i = 0; i < steps; i += 1)
                {
                    double angle = i * Math.PI * 2 / steps;
                    double x = Math.Round(centre.X + Math.Sin(angle) * radius);
                    double z = Math.Round(centre.Z + Math.Cos(angle) * radius);
                    // The gate stays open.
                    if (Math.Abs(x - seat.X) < 9 + definition.Width / 2 && z > seat.Z && z < seat.Z + 34) continue;
                    if (world.CanPlace(realm.Id, definition, x, z, false) != PlacementResult.Allowed) continue;
                    world.Place(realm.Id, wanted, x, z, false);
                    return;
                }
            }
        }

        private void Recruit(Realm realm)
        {
            int own = Companies(realm).Count;
            int limit = Level == Difficulty.Easy ? 7 : Level == Difficulty.Normal ? 11 : 15;
            if (own >= limit) return;
            // Keep enough people at work.
            for (int i = 0; i < 3 && own < limit; i += 1)
            {
                if (realm.Kingdom.Citizens.Count < 30) return;
                // Not affordable now: the next kind is tried instead of waiting for ever.
                string wanted = i == 0 && own >= 4 ? Peoples.Of(realm.Region).EliteId : Army[(State.NextCompanyId + realm.Id * 5 + i) % Army.Length];
                if (world.Recruit(realm.Id, wanted, out Company company) != RecruitResult.Recruited) continue;
                company.Formation = company.Definition.Mounted ? Formation.Wedge : Formation.Line;
                own += 1;
            }
        }

        // ---- war ------------------------------------------------------------------

        private static Building SeatOf(Realm realm) => realm.Kingdom.Buildings.Find(b => b.Definition.Id == AurenholdBuildings.Stronghold);

        private List<Company> Companies(Realm realm)
        {
            var list = new List<Company>();
            foreach (Company company in world.CompaniesIn(RegionId.Battlefield))
            {
                if (company.OwnerId == realm.Id) list.Add(company);
            }
            return list;
        }

        private void Command(Realm realm)
        {
            Building seat = SeatOf(realm);
            List<Company> army = Companies(realm).FindAll(c => !c.Routing);
            if (seat == null || army.Count == 0) return;
            BattleSystem battle = world.Battle(RegionId.Battlefield);
            var home = new Point(seat.X, seat.Z + seat.SizeZ / 2 + 14);

            Company threat = null;
            double close = 72;
            foreach (Company other in world.CompaniesIn(RegionId.Battlefield))
            {
                if (!State.Diplomacy.AtWar(realm.Id, other.OwnerId) || other.Routing) continue;
                double distance = other.Position.DistanceTo(new Point(seat.X, seat.Z));
                if (distance >= close) continue;
                close = distance;
                threat = other;
            }
            if (threat != null)
            {
                foreach (Company company in army)
                {
                    if (IsEngine(company)) continue;
                    company.Formation = company.Definition.Mounted ? Formation.Wedge : company.Definition.IsRanged ? Formation.Line : Formation.DefensiveLine;
                    // Horsemen look for bows, the rest meets the closest enemy.
                    Company prey = company.Definition.Mounted ? Archers(realm, company, 80) ?? threat : threat;
                    if (company.Fighting) continue;
                    if (company.Definition.Mounted) battle.OrderAttack(company, prey);
                    else if (company.Order != OrderType.AttackMove || company.AdvanceGoal.DistanceTo(threat.Position) > 12) battle.OrderMove(company, threat.Position, true);
                }
                return;
            }

            foreach (Company company in army) company.Formation = company.Definition.Mounted ? Formation.Wedge : Formation.Line;
            Realm enemy = ClosestEnemy(realm, seat);
            if (enemy == null) return;
            // The longer a match lasts, the more a ruler risks.
            double minutes = State.Tick * WorldSimulation.TickSeconds / 60;
            double courage = (Level == Difficulty.Hard ? 0.85 : Level == Difficulty.Normal ? 1.05 : 1.35) * Math.Max(0.35, 1.15 - minutes * 0.045);
            int least = Level == Difficulty.Hard ? 4 : Level == Difficulty.Normal ? 5 : 6;
            bool marching = army.Exists(c => c.Position.DistanceTo(home) > 80 && c.Order != OrderType.None);
            bool attack = army.Count >= least && State.Strength(realm.Id) > State.Strength(enemy.Id) * (marching ? courage * 0.6 : courage);
            // Single companies would be lost one by one, so nobody goes out before a group is ready.
            int fit = army.FindAll(c => !IsEngine(c) && c.Soldiers * 2 >= c.Definition.Soldiers).Count;
            Banner goal = attack || fit < 3 ? null : NextBanner(realm, seat);
            Building target = SeatOf(enemy);
            int guard = 0;
            foreach (Company company in army)
            {
                bool weak = company.Soldiers * 3 < company.Definition.Soldiers;
                if (weak)
                {
                    if (company.Position.DistanceTo(home) > 14 && company.Order == OrderType.None) battle.OrderMove(company, home);
                    continue;
                }
                if (company.Fighting || company.Order == OrderType.Siege) continue;
                if (attack && target != null)
                {
                    if (IsEngine(company))
                    {
                        // Engines follow the line, never lead it.
                        bool escorted = army.Exists(c => !IsEngine(c) && c.Position.DistanceTo(new Point(target.X, target.Z)) < 60);
                        if (escorted) battle.OrderSiege(company, target.Id);
                        else if (company.Order == OrderType.None) Gather(battle, company, army);
                        continue;
                    }
                    var place = new Point(target.X, target.Z + target.SizeZ / 2 + 5);
                    if (company.Order == OrderType.None && company.Position.DistanceTo(place) < 16) battle.OrderSiege(company, target.Id);
                    else if (company.Order != OrderType.AttackMove || company.AdvanceGoal.DistanceTo(place) > 16) battle.OrderMove(company, new Point(place.X + (company.Id % 5 - 2) * 8, place.Z + company.Id % 3 * 5), true);
                    continue;
                }
                if (IsEngine(company)) continue;
                if (goal != null && guard < 4)
                {
                    guard += 1;
                    if (company.Position.DistanceTo(goal.Place) > Banner.Radius * 0.7 && (company.Order != OrderType.AttackMove || company.AdvanceGoal.DistanceTo(goal.Place) > 12)) battle.OrderMove(company, new Point(goal.Place.X + (guard % 2 == 0 ? 5 : -5), goal.Place.Z + (guard > 2 ? 6 : 0)), true);
                    continue;
                }
                if (goal == null && company.Order == OrderType.None && company.Position.DistanceTo(home) > 40 && !HoldsBanner(realm, company)) battle.OrderMove(company, home, true);
            }
        }

        // A power is called where it does the most: help for own men in a fight, harm where enemies stand close together.
        private void UsePowers(Realm realm)
        {
            Power[] powers = Peoples.Of(realm.Region).Powers;
            for (int i = powers.Length - 1; i >= 0; i -= 1)
            {
                if (world.PowerObstacle(realm.Id, i) != null) continue;
                Power power = powers[i];
                if (power.Kind == PowerKind.Treasure)
                {
                    if (realm.Kingdom.Gold < 200) world.CastPower(realm.Id, i, default);
                    continue;
                }
                bool harm = power.Kind == PowerKind.Frost || power.Kind == PowerKind.Broadside || power.Kind == PowerKind.Roots || power.Kind == PowerKind.Quake;
                Point best = default;
                double most = 0;
                foreach (Company centre in world.CompaniesIn(RegionId.Battlefield))
                {
                    if (!centre.Fighting && !centre.Routing) continue;
                    bool own = centre.OwnerId == realm.Id;
                    if (own == harm || !own && !State.Diplomacy.AtWar(realm.Id, centre.OwnerId)) continue;
                    double value = 0;
                    bool witnessed = !harm;
                    foreach (Company other in world.CompaniesIn(RegionId.Battlefield))
                    {
                        double distance = other.Position.DistanceTo(centre.Position);
                        if (other.OwnerId == realm.Id && distance < 45) witnessed = true;
                        if (distance <= Math.Max(power.Radius, 16) && (harm ? State.Diplomacy.AtWar(realm.Id, other.OwnerId) : other.OwnerId == realm.Id)) value += other.Definition.Elite ? 1.5 : 1;
                    }
                    if (!witnessed || value <= most) continue;
                    most = value;
                    best = centre.Position;
                }
                if (most >= (power.Cost >= 100 ? 3 : 2)) world.CastPower(realm.Id, i, best);
            }
        }

        private static bool IsEngine(Company company) => company.Definition.SiegeDamage > 1;

        private static void Gather(BattleSystem battle, Company company, List<Company> army)
        {
            Company lead = army.Find(c => !IsEngine(c));
            if (lead != null && company.Position.DistanceTo(lead.Position) > 18) battle.OrderMove(company, lead.Position);
        }

        private bool HoldsBanner(Realm realm, Company company)
        {
            return State.Match.Banners.Exists(b => b.OwnerId == realm.Id && b.Place.DistanceTo(company.Position) < Banner.Radius);
        }

        private Company Archers(Realm realm, Company from, double range)
        {
            Company best = null;
            foreach (Company other in world.CompaniesIn(RegionId.Battlefield))
            {
                if (!other.Definition.IsRanged || !State.Diplomacy.AtWar(realm.Id, other.OwnerId)) continue;
                double distance = other.Position.DistanceTo(from.Position);
                if (distance >= range) continue;
                range = distance;
                best = other;
            }
            return best;
        }

        private Realm ClosestEnemy(Realm realm, Building seat)
        {
            Realm best = null;
            double nearest = double.MaxValue;
            foreach (Realm other in State.Realms)
            {
                if (other.Defeated || other.Id == realm.Id || !State.Diplomacy.AtWar(realm.Id, other.Id)) continue;
                Building goal = SeatOf(other);
                if (goal == null) continue;
                double distance = KingdomState.Distance(seat, goal);
                if (distance >= nearest) continue;
                nearest = distance;
                best = other;
            }
            return best;
        }

        private Banner NextBanner(Realm realm, Building seat)
        {
            Banner best = null;
            double nearest = double.MaxValue;
            foreach (Banner banner in State.Match.Banners)
            {
                if (banner.OwnerId == realm.Id) continue;
                double distance = banner.Place.DistanceTo(new Point(seat.X, seat.Z)) * (banner.OwnerId < 0 ? 1 : 1.3);
                if (distance >= nearest) continue;
                nearest = distance;
                best = banner;
            }
            return best;
        }
    }
}
