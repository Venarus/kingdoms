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
    /// Rules AI kingdoms with the same commands a player has. Every decision comes from numbers of the
    /// simulation and the character of the ruler; nothing is random and nothing is given for free.
    /// </summary>
    public sealed class KingdomAi
    {
        private readonly WorldSimulation world;

        public KingdomAi(WorldSimulation world)
        {
            this.world = world;
            if (world.State.Match != null)
            {
                var commander = new MatchAi(world);
                world.HourEnded += _ => commander.Think();
                return;
            }
            world.DayEnded += _ => Think();
        }

        private WorldState State => world.State;

        public void Think()
        {
            foreach (Realm realm in State.Realms)
            {
                if (realm.Ai == null) continue;
                Answer(realm);
                Build(realm);
                Arm(realm);
                Negotiate(realm);
                Wage(realm);
            }
        }

        // ---- economy ---------------------------------------------------------

        /// <summary>The building the kingdom needs most, or null when it should save.</summary>
        public static string NextBuilding(KingdomState kingdom, bool threatened)
        {
            if (kingdom.Buildings.Exists(b => b.Phase == BuildingPhase.UnderConstruction)) return null;
            int people = kingdom.Citizens.Count;
            int Count(string id) => kingdom.Buildings.FindAll(b => b.Definition.Id == id).Count;
            int jobs = 0;
            foreach (Building building in kingdom.Buildings) jobs += building.Definition.Jobs;
            int farms = Count("wheat_farm");
            // One farm, mill and bakery feed twenty.
            if (Count("woodcutter") == 0) return "woodcutter";
            if (farms == 0) return "wheat_farm";
            if (Count("mill") == 0) return "mill";
            if (Count("bakery") == 0) return "bakery";
            if (PopulationSystem.FreeHousing(kingdom) == 0 && kingdom.Stored(ResourceType.Bread) > people * 2) return "cottage";
            if (Count("quarry") == 0) return "quarry";
            int chains = 1 + (people + 3) / 17;
            if (Count("bakery") < chains) return "bakery";
            if (Count("mill") < chains) return "mill";
            if (farms < chains) return "wheat_farm";
            int room = 0;
            int used = 0;
            foreach (Building building in kingdom.Buildings)
            {
                room += building.Store.Capacity;
                used += building.Store.Used;
            }
            if (used * 4 > room * 3) return "warehouse";
            if (jobs > people + 2) return null;
            if (threatened && Count("barracks") == 0) return "barracks";
            if (Count("iron_mine") == 0) return "iron_mine";
            if (Count("smelter") == 0) return "smelter";
            if (Count("blacksmith") == 0) return "blacksmith";
            if (Count("barracks") == 0) return "barracks";
            return Count("woodcutter") < 1 + people / 25 ? "woodcutter" : null;
        }

        private void Build(Realm realm)
        {
            KingdomState kingdom = realm.Kingdom;
            foreach (Building building in kingdom.Buildings)
            {
                if (building.IsWorking && building.Health < building.Definition.MaxHealth) building.RepairOrdered = true;
            }
            string wanted = NextBuilding(kingdom, IsThreatened(realm));
            if (wanted != null && TryFindSite(world.Kingdom(realm.Id).State, world.Terrain(realm.Region), world.Catalog.Get(wanted), out double x, out double z)) world.Place(realm.Id, wanted, x, z, false);
            Trade(kingdom);
            kingdom.TaxRate = PopulationSystem.AverageHappiness(kingdom) > 68 ? 2 : 1;
        }

        private static void Trade(KingdomState kingdom)
        {
            int people = kingdom.Citizens.Count;
            int bread = kingdom.Stored(ResourceType.Bread);
            if (bread < people * 4) MarketSystem.Buy(kingdom, ResourceType.Bread, people * 4 - bread);
            foreach (ResourceType type in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Tools })
            {
                int wanted = type == ResourceType.Tools ? 12 : 40;
                if (kingdom.Gold > 250 && kingdom.Stored(type) < wanted) MarketSystem.Buy(kingdom, type, wanted - kingdom.Stored(type));
            }
        }

        /// <summary>Closest allowed site around the first warehouse.</summary>
        public static bool TryFindSite(KingdomState kingdom, ITerrain terrain, BuildingDefinition definition, out double x, out double z)
        {
            x = 0;
            z = 0;
            Building center = kingdom.Buildings.Find(b => b.IsWarehouse);
            if (center == null) return false;
            for (double radius = 12; radius < terrain.HalfSize; radius += 4)
            {
                int steps = (int)(radius * Math.PI * 2 / 6);
                for (int i = 0; i < steps; i += 1)
                {
                    double angle = i * Math.PI * 2 / steps;
                    x = Math.Round(center.X + Math.Sin(angle) * radius);
                    z = Math.Round(center.Z + Math.Cos(angle) * radius);
                    PlacementResult result = ConstructionSystem.CanPlace(kingdom, terrain, definition, x, z, false);
                    if (result == PlacementResult.Allowed) return true;
                    if (result == PlacementResult.TooExpensive) return false;
                }
            }
            return false;
        }

        // ---- army ------------------------------------------------------------

        private bool IsThreatened(Realm realm)
        {
            foreach (Realm other in State.Realms)
            {
                if (other.Id == realm.Id) continue;
                if (State.Diplomacy.AtWar(realm.Id, other.Id)) return true;
                if (Eldoria.AreNeighbours(realm.Region, other.Region) && State.Diplomacy.Opinion(realm.Id, other.Id) < -15 && State.Strength(other.Id) > State.Strength(realm.Id)) return true;
            }
            return false;
        }

        private void Arm(Realm realm)
        {
            KingdomState kingdom = realm.Kingdom;
            int companies = State.Army.FindAll(e => e.Company.OwnerId == realm.Id).Count;
            int affordable = kingdom.Citizens.Count / (IsThreatened(realm) ? 7 : 13 - realm.Ai.Ambition / 20);
            if (companies >= affordable) return;
            // Mixed army: spears first, then bows, then swords and horse.
            string[] plan = { "spearmen", "archers", "infantry", "heavy_infantry", "archers", "cavalry", "spearmen", "ram" };
            world.Recruit(realm.Id, plan[companies % plan.Length], out _);
        }

        // ---- diplomacy ---------------------------------------------------------

        private void Answer(Realm realm)
        {
            foreach (Proposal proposal in State.Diplomacy.Proposals.FindAll(p => p.ToId == realm.Id))
            {
                Judgement judgement = DiplomacySystem.Judge(State.Diplomacy, proposal, world.View(realm.Id, proposal.FromId));
                string from = State.Find(proposal.FromId).Name;
                if (judgement.Accepts)
                {
                    DiplomacySystem.Accept(State.Diplomacy, proposal, State.Day);
                    State.Tell(realm.Id, $"{realm.Name} accepts the offer of {from}: {Describe(proposal.Type)}.");
                }
                else
                {
                    DiplomacySystem.Refuse(State.Diplomacy, proposal);
                    if (State.Find(proposal.FromId).Ai == null) State.Tell(realm.Id, $"{realm.Name} refuses: {string.Join(", ", judgement.Reasons)}.");
                }
            }
        }

        private void Negotiate(Realm realm)
        {
            if ((State.Day + realm.Id) % 4 != 0) return;
            int count = State.Realms.Count;
            for (int i = 0; i < count; i += 1)
            {
                // Another court comes first each time, so nobody is asked again and again.
                Realm other = State.Realms[(i + State.Day / 4 + realm.Id) % count];
                if (other.Id == realm.Id || State.Diplomacy.Proposals.Exists(p => p.FromId == realm.Id && p.ToId == other.Id)) continue;
                // People are not bothered with the same offer all the time.
                if (other.Ai == null && (State.Day / 4 + realm.Id) % 5 != 0) continue;
                TreatyType? wish = Wish(realm, other);
                if (wish == null || DiplomacySystem.Obstacle(State.Diplomacy, wish.Value, realm.Id, other.Id) != null) continue;
                // An envoy only travels when the own court would sign as well.
                var mirrored = new Proposal { Type = wish.Value, FromId = other.Id, ToId = realm.Id };
                if (wish != TreatyType.Tribute && !DiplomacySystem.Judge(State.Diplomacy, mirrored, world.View(realm.Id, other.Id)).Accepts) continue;
                DiplomacySystem.Propose(State.Diplomacy, wish.Value, realm.Id, other.Id, State.Day, wish == TreatyType.Tribute ? 4 : 0);
                if (other.Ai == null) State.Tell(realm.Id, $"An envoy of {realm.Name} offers: {Describe(wish.Value)}.");
                return;
            }
        }

        private TreatyType? Wish(Realm realm, Realm other)
        {
            DiplomacyState diplomacy = State.Diplomacy;
            double own = State.Strength(realm.Id) + 50;
            double foreign = State.Strength(other.Id) + 50;
            bool neighbours = Eldoria.AreNeighbours(realm.Region, other.Region);
            if (diplomacy.AtWar(realm.Id, other.Id)) return own < foreign * (0.6 + realm.Ai.Caution / 200.0) ? TreatyType.Peace : (TreatyType?)null;
            if (diplomacy.Find(TreatyType.TradeAgreement, realm.Id, other.Id) == null) return TreatyType.TradeAgreement;
            if (neighbours && foreign > own && diplomacy.Find(TreatyType.NonAggression, realm.Id, other.Id) == null) return TreatyType.NonAggression;
            if (diplomacy.Opinion(realm.Id, other.Id) > 35 && diplomacy.Find(TreatyType.Alliance, realm.Id, other.Id) == null) return TreatyType.Alliance;
            if (neighbours && own > foreign * 2.4 && realm.Ai.Greed + realm.Ai.Ambition > 110 && diplomacy.Find(TreatyType.Tribute, realm.Id, other.Id) == null) return TreatyType.Tribute;
            return null;
        }

        // ---- war -----------------------------------------------------------------

        private void Wage(Realm realm)
        {
            Realm enemy = null;
            foreach (Realm other in State.Realms)
            {
                if (other.Id != realm.Id && State.Diplomacy.AtWar(realm.Id, other.Id) && (enemy == null || State.Strength(other.Id) < State.Strength(enemy.Id))) enemy = other;
            }
            enemy = enemy ?? ConsiderWar(realm);
            List<ArmyEntry> army = State.Army.FindAll(e => e.Company.OwnerId == realm.Id && e.TravelHours == 0);
            if (enemy == null)
            {
                foreach (ArmyEntry entry in army) world.March(entry.Company, realm.Region);
                return;
            }
            bool invaded = false;
            foreach (Company company in world.CompaniesIn(realm.Region)) invaded |= State.Diplomacy.AtWar(realm.Id, company.OwnerId);
            double courage = 1.05 + realm.Ai.Caution / 200.0;
            bool attack = !invaded && State.Strength(realm.Id) > State.Strength(enemy.Id) * courage;
            foreach (ArmyEntry entry in army)
            {
                Company company = entry.Company;
                if (company.Routing) continue;
                company.Formation = company.Definition.Mounted ? Formation.Wedge : invaded ? Formation.DefensiveLine : Formation.Line;
                bool weak = company.Soldiers * 3 < company.Definition.Soldiers || company.Supply < 25;
                if (entry.Region != realm.Region)
                {
                    if (weak || !attack) world.March(company, realm.Region);
                    else Assault(company, enemy, entry.Region);
                }
                else if (invaded)
                {
                    Company intruder = Nearest(realm, company);
                    if (intruder != null) world.Battle(realm.Region).OrderAttack(company, intruder);
                }
                else if (attack && !weak)
                {
                    world.March(company, enemy.Region);
                }
            }
        }

        private void Assault(Company company, Realm enemy, RegionId region)
        {
            Company defender = null;
            foreach (Company other in world.CompaniesIn(region))
            {
                if (other.OwnerId == enemy.Id && !other.Routing) defender = other;
            }
            if (defender != null && !(company.Definition.SiegeDamage > 1))
            {
                world.Battle(region).OrderAttack(company, defender);
                return;
            }
            Building target = null;
            foreach (Building building in enemy.Kingdom.Buildings)
            {
                double distance = company.Position.DistanceTo(new Point(building.X, building.Z));
                if (target == null || distance < company.Position.DistanceTo(new Point(target.X, target.Z))) target = building;
            }
            if (target != null) world.Battle(region).OrderSiege(company, target.Id);
        }

        private Company Nearest(Realm realm, Company company)
        {
            Company best = null;
            foreach (Company other in world.CompaniesIn(realm.Region))
            {
                if (!State.Diplomacy.AtWar(realm.Id, other.OwnerId)) continue;
                if (best == null || company.Position.DistanceTo(other.Position) < company.Position.DistanceTo(best.Position)) best = other;
            }
            return best;
        }

        private Realm ConsiderWar(Realm realm)
        {
            if (State.Day < 12 || realm.OverlordId >= 0) return null;
            Realm victim = null;
            double best = 0;
            foreach (Realm other in State.Realms)
            {
                if (other.Id == realm.Id || !Eldoria.AreNeighbours(realm.Region, other.Region)) continue;
                Relation relation = State.Diplomacy.Between(realm.Id, other.Id);
                bool bound = State.Diplomacy.Find(TreatyType.NonAggression, realm.Id, other.Id) != null
                    || State.Diplomacy.Find(TreatyType.Alliance, realm.Id, other.Id) != null
                    || State.Diplomacy.Find(TreatyType.Tribute, realm.Id, other.Id) != null
                    || relation.TruceUntilDay > State.Day;
                if (bound && realm.Ai.Honour > 25) continue;
                double defence = State.Strength(other.Id) + 80;
                foreach (Realm friend in State.Realms)
                {
                    if (friend.Id != other.Id && friend.Id != realm.Id && State.Diplomacy.Find(TreatyType.Alliance, friend.Id, other.Id) != null) defence += State.Strength(friend.Id) * 0.7;
                }
                double chance = State.Strength(realm.Id) / defence - (1.25 + realm.Ai.Caution / 100.0);
                // Even a sure victory does not make a peaceful ruler attack a friend.
                double desire = Math.Min(40, chance * 40) + (realm.Ai.Ambition - 60) - State.Diplomacy.Opinion(realm.Id, other.Id);
                if (chance <= 0 || desire <= 15 || desire <= best) continue;
                best = desire;
                victim = other;
            }
            if (victim != null) world.DeclareWar(realm.Id, victim.Id);
            return victim;
        }

        public static string Describe(TreatyType type)
        {
            switch (type)
            {
                case TreatyType.TradeAgreement: return "trade agreement";
                case TreatyType.NonAggression: return "non-aggression pact";
                case TreatyType.BorderAgreement: return "border agreement";
                case TreatyType.MilitaryAccess: return "military access";
                case TreatyType.JointDefence: return "joint defence";
                default: return type.ToString().ToLowerInvariant();
            }
        }
    }
}
