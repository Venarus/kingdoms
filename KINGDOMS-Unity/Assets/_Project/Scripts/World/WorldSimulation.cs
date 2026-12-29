using System;
using System.Collections.Generic;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Dynasty;
using Kingdoms.Economy;
using Kingdoms.Kingdom;
using Kingdoms.Military;
using Kingdoms.Population;

namespace Kingdoms.World
{
    /// <summary>
    /// The whole world in fixed ticks: battles every tick, kingdoms every hour, courts and treaties every day.
    /// The same class runs in single player and on a server.
    /// </summary>
    public sealed class WorldSimulation
    {
        public const double TickSeconds = 0.1;
        public const int TicksPerHour = 20;
        public const int HoursToConquer = 48;

        private readonly Dictionary<RegionId, RegionMap> maps = new Dictionary<RegionId, RegionMap>();
        private readonly Dictionary<int, KingdomSimulation> kingdoms = new Dictionary<int, KingdomSimulation>();
        private readonly Dictionary<RegionId, List<Company>> companies = new Dictionary<RegionId, List<Company>>();
        private double leftover;

        public WorldSimulation(WorldState state, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains)
        {
            State = state;
            Catalog = catalog;
            foreach (RegionId region in Enum.GetValues(typeof(RegionId)))
            {
                ITerrain terrain = terrains(region);
                maps[region] = new RegionMap(this, region, terrain);
                companies[region] = new List<Company>();
            }
            foreach (Realm realm in state.Realms) Attach(realm);
            foreach (ArmyEntry entry in state.Army)
            {
                if (entry.TravelHours == 0) Enter(entry.Region, entry.Company);
            }
        }

        /// <summary>Raised once per day after all daily systems, for AI players.</summary>
        public event Action<WorldSimulation> DayEnded;

        public WorldState State { get; }

        public BuildingCatalog Catalog { get; }

        /// <summary>Starts a new campaign. The first realm belongs to the player. Aurenhold begins at its own place, the other lands at the origin.</summary>
        public static WorldSimulation NewCampaign(ulong seed, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains, Point aurenholdStart, RegionId playerRegion = RegionId.Aurenhold, int humanPlayers = 1)
        {
            var state = new WorldState();
            var random = new DeterministicRandom(seed);
            var regions = new List<RegionId> { RegionId.Aurenhold, RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar };
            regions.Remove(playerRegion);
            regions.Insert(0, playerRegion);
            foreach (RegionId region in regions)
            {
                int id = state.Realms.Count;
                Point start = region == RegionId.Aurenhold ? aurenholdStart : new Point(0, 0);
                KingdomState kingdom = KingdomSimulation.Found(region.ToString(), random.NextUInt64(), catalog, terrains(region), start.X, start.Z, 1 + id * 1000000).State;
                state.Realms.Add(new Realm
                {
                    Id = id,
                    Name = region.ToString(),
                    Region = region,
                    Kingdom = kingdom,
                    Dynasty = DynastySystem.Found(random, RoyalHouse(region), Nobles(region), 0),
                    Ai = id < humanPlayers ? null : Character(region),
                });
            }
            return new WorldSimulation(state, catalog, terrains);
        }

        public KingdomSimulation Kingdom(int realmId) => kingdoms[realmId];

        public ITerrain Terrain(RegionId region) => maps[region].Terrain;

        public PathGrid Paths(RegionId region) => maps[region].Paths;

        public BattleSystem Battle(RegionId region) => maps[region].Battle;

        public IReadOnlyList<Company> CompaniesIn(RegionId region) => companies[region];

        public Company FindCompany(int id) => State.Army.Find(e => e.Company.Id == id)?.Company;

        /// <summary>Runs as many ticks as fit into the elapsed time.</summary>
        public int Advance(double seconds)
        {
            leftover += seconds;
            int ticks = 0;
            while (leftover >= TickSeconds)
            {
                leftover -= TickSeconds;
                Tick();
                ticks += 1;
            }
            return ticks;
        }

        public void RunHours(int hours)
        {
            for (int i = 0; i < hours * TicksPerHour; i += 1) Tick();
        }

        public void Tick()
        {
            foreach (KeyValuePair<RegionId, List<Company>> entry in companies)
            {
                if (entry.Value.Count == 0) continue;
                int before = entry.Value.Count;
                maps[entry.Key].Battle.Step(entry.Value, TickSeconds);
                if (entry.Value.Count < before) State.Army.RemoveAll(e => e.Company.Soldiers <= 0);
            }
            State.Tick += 1;
            if (State.Tick % TicksPerHour == 0) Hour();
        }

        // ---- commands of players and AI ----------------------------------

        public PlacementResult Place(int realmId, string buildingId, double x, double z, bool turned)
        {
            KingdomSimulation kingdom = kingdoms[realmId];
            PlacementResult result = ConstructionSystem.Place(kingdom.State, kingdom.Terrain, Catalog.Get(buildingId), x, z, turned, out Building site);
            if (site != null) maps[State.Find(realmId).Region].Paths.Block(site.X, site.Z, site.SizeX, site.SizeZ);
            return result;
        }

        public RecruitResult Recruit(int realmId, string unitId, out Company company)
        {
            Realm realm = State.Find(realmId);
            RecruitResult result = RecruitmentSystem.Recruit(realm.Kingdom, realmId, AurenholdUnits.Get(unitId), State.NextCompanyId, out company);
            if (company == null) return result;
            State.NextCompanyId += 1;
            company.Morale = 70 + DynastySystem.Skill(realm.Dynasty, Seat.Marshal);
            // New companies line up beside each other in front of the barracks.
            int waiting = companies[realm.Region].FindAll(c => c.OwnerId == realmId).Count;
            company.Position = new Point(company.Position.X + (waiting % 5 - 2) * 8, company.Position.Z + waiting / 5 * 7);
            State.Army.Add(new ArmyEntry { Company = company, Region = realm.Region });
            Enter(realm.Region, company);
            return result;
        }

        /// <summary>Sends a company to another region. It leaves the map at once and arrives at the edge of the other.</summary>
        public bool March(Company company, RegionId goal)
        {
            ArmyEntry entry = State.Army.Find(e => e.Company == company);
            if (entry == null || entry.TravelHours > 0 || entry.Region == goal || company.Routing || company.Fighting) return false;
            companies[entry.Region].Remove(company);
            entry.TravelHours = Eldoria.TravelHours(entry.Region, goal);
            entry.Region = goal;
            company.Order = OrderType.None;
            company.Path.Clear();
            return true;
        }

        /// <summary>Survivors of a company at home become citizens again.</summary>
        public bool Disband(Company company)
        {
            ArmyEntry entry = State.Army.Find(e => e.Company == company);
            Realm realm = State.Find(company.OwnerId);
            if (entry == null || entry.TravelHours > 0 || entry.Region != realm.Region || company.Fighting) return false;
            State.Army.Remove(entry);
            RecruitmentSystem.Disband(realm.Kingdom, companies[entry.Region], company);
            return true;
        }

        public bool Demolish(int realmId, int buildingId)
        {
            Realm realm = State.Find(realmId);
            Building building = realm.Kingdom.FindBuilding(buildingId);
            if (building == null || building.IsWarehouse) return false;
            ConstructionSystem.Damage(realm.Kingdom, building, building.Health);
            maps[realm.Region].Rebuild(realm.Kingdom);
            return true;
        }

        public List<int> DeclareWar(int attacker, int defender)
        {
            List<int> joined = DiplomacySystem.DeclareWar(State.Diplomacy, attacker, defender, State.Day, State.RealmIds());
            State.Tell(attacker, $"{State.Find(attacker).Name} declares war on {State.Find(defender).Name}.");
            foreach (int id in joined) State.Tell(id, $"{State.Find(id).Name} stands by {State.Find(defender).Name}.");
            return joined;
        }

        /// <summary>What a court sees when it looks at another kingdom.</summary>
        public CourtView View(int realmId, int otherId)
        {
            Realm realm = State.Find(realmId);
            Realm other = State.Find(otherId);
            AiProfile character = realm.Ai ?? new AiProfile();
            int enemies = 0;
            foreach (int id in State.RealmIds())
            {
                if (id != realmId && id != otherId && State.Diplomacy.AtWar(realmId, id) && State.Diplomacy.AtWar(otherId, id)) enemies += 1;
            }
            return new CourtView
            {
                Ambition = character.Ambition,
                Caution = character.Caution,
                Honour = character.Honour,
                Greed = character.Greed,
                OwnStrength = State.Strength(realmId) + 50,
                OtherStrength = State.Strength(otherId) + 50,
                CommonEnemies = enemies,
                Neighbours = Eldoria.AreNeighbours(realm.Region, other.Region),
                EnvoySkill = DynastySystem.Skill(other.Dynasty, Seat.Chancellor),
            };
        }

        // Always in the order of ids, so a loaded or joined game computes battles in the same order.
        private void Enter(RegionId region, Company company)
        {
            companies[region].Add(company);
            companies[region].Sort((a, b) => a.Id.CompareTo(b.Id));
        }

        // ---- time ----------------------------------------------------------

        private void Hour()
        {
            foreach (Realm realm in State.Realms)
            {
                int before = realm.Kingdom.Buildings.Count;
                kingdoms[realm.Id].Step();
                if (realm.Kingdom.Buildings.Count != before) maps[realm.Region].Rebuild(realm.Kingdom);
            }
            foreach (ArmyEntry entry in State.Army)
            {
                if (entry.TravelHours == 0) continue;
                entry.TravelHours -= 1;
                if (entry.TravelHours == 0) Arrive(entry);
            }
            foreach (Realm realm in State.Realms) CheckOccupation(realm);
            if (State.Realms.Count > 0 && State.Realms[0].Kingdom.HourOfDay == 0) Day();
        }

        private void Day()
        {
            int day = State.Day;
            DiplomacySystem.Daily(State.Diplomacy, day);
            foreach (Treaty treaty in State.Diplomacy.Treaties) Pay(treaty);
            foreach (Realm realm in State.Realms)
            {
                KingdomState kingdom = realm.Kingdom;
                foreach (string text in DynastySystem.Daily(realm.Dynasty, kingdom.Random, day, PopulationSystem.AverageHappiness(kingdom), kingdom.TaxRate)) State.Tell(realm.Id, text);
                kingdom.TaxBonusPercent = DynastySystem.Skill(realm.Dynasty, Seat.Treasurer) * 3;
                kingdom.HappinessBonus = DynastySystem.Skill(realm.Dynasty, Seat.Steward) - 5 + (realm.Dynasty.Legitimacy - 50) / 8;
                kingdom.TradeCapacity = MarketSystem.UnitsPerAgreement * State.Diplomacy.Treaties.FindAll(t => t.Type == TreatyType.TradeAgreement && (t.FromId == realm.Id || t.ToId == realm.Id)).Count;
                MarketSystem.PayUpkeep(kingdom);
                RecruitmentSystem.Supply(kingdom, realm.Id, State.Army.ConvertAll(e => e.Company));
            }
            DayEnded?.Invoke(this);
        }

        private void Pay(Treaty treaty)
        {
            KingdomState from = State.Find(treaty.FromId).Kingdom;
            KingdomState to = State.Find(treaty.ToId).Kingdom;
            if (treaty.Type == TreatyType.TradeAgreement)
            {
                Earn(from, DiplomacySystem.TradeIncome);
                Earn(to, DiplomacySystem.TradeIncome);
            }
            if (treaty.Type != TreatyType.Tribute) return;
            int amount = Math.Min(from.Gold, treaty.GoldPerDay);
            from.Gold -= amount;
            from.Consumed[(int)ResourceType.Gold] += amount;
            Earn(to, amount);
        }

        private static void Earn(KingdomState kingdom, int gold)
        {
            kingdom.Gold += gold;
            kingdom.Produced[(int)ResourceType.Gold] += gold;
        }

        private void Arrive(ArmyEntry entry)
        {
            ITerrain terrain = maps[entry.Region].Terrain;
            int index = companies[entry.Region].Count;
            double edge = terrain.HalfSize - 8;
            Point spot = new Point(0, edge);
            // First free place along the southern edge.
            for (int i = 0; i < 40; i += 1)
            {
                double side = ((i + index) % 2 == 0 ? 1 : -1) * ((i + index) / 2 * 9);
                spot = new Point(Math.Max(-edge, Math.Min(edge, side)), edge);
                if (maps[entry.Region].Paths.IsWalkable(spot)) break;
            }
            entry.Company.Position = spot;
            entry.Company.Facing = Math.PI;
            Enter(entry.Region, entry.Company);
            Realm owner = State.OwnerOf(entry.Region);
            if (owner != null && State.Diplomacy.AtWar(owner.Id, entry.Company.OwnerId)) State.Tell(owner.Id, $"Enemy {entry.Company.Definition.DisplayName.ToLowerInvariant()} of {State.Find(entry.Company.OwnerId).Name} have crossed the border of {owner.Name}.");
        }

        private void CheckOccupation(Realm realm)
        {
            int enemy = -1;
            foreach (Company company in companies[realm.Region])
            {
                if (company.OwnerId == realm.Id && !company.Routing)
                {
                    realm.OccupiedHours = 0;
                    return;
                }
                if (!company.Routing && State.Diplomacy.AtWar(realm.Id, company.OwnerId)) enemy = company.OwnerId;
            }
            realm.OccupiedHours = enemy < 0 ? 0 : realm.OccupiedHours + 1;
            if (realm.OccupiedHours < HoursToConquer) return;
            realm.OccupiedHours = 0;
            Subdue(realm, State.Find(enemy));
        }

        private void Subdue(Realm loser, Realm winner)
        {
            loser.OverlordId = winner.Id;
            foreach (int id in State.RealmIds())
            {
                if (id != loser.Id && State.Diplomacy.AtWar(loser.Id, id)) DiplomacySystem.MakePeace(State.Diplomacy, loser.Id, id, State.Day);
            }
            State.Diplomacy.Treaties.RemoveAll(t => t.Type == TreatyType.Tribute && t.FromId == loser.Id);
            State.Diplomacy.Treaties.Add(new Treaty { Type = TreatyType.Tribute, FromId = loser.Id, ToId = winner.Id, GoldPerDay = 5 + loser.Kingdom.Citizens.Count / 3, SinceDay = State.Day });
            loser.Dynasty.Legitimacy = Math.Max(0, loser.Dynasty.Legitimacy - 35);
            State.Tell(loser.Id, $"{loser.Name} submits to {winner.Name} and pays tribute.");
            foreach (Company company in companies[loser.Region].FindAll(c => c.OwnerId == winner.Id)) March(company, winner.Region);
        }

        private void Attach(Realm realm)
        {
            kingdoms[realm.Id] = new KingdomSimulation(realm.Kingdom, Catalog, maps[realm.Region].Terrain);
            maps[realm.Region].Rebuild(realm.Kingdom);
        }

        private static string RoyalHouse(RegionId region)
        {
            switch (region)
            {
                case RegionId.Varkhen: return "Eisgard";
                case RegionId.Thalmor: return "Merrow";
                case RegionId.Eldraeth: return "Sylvaren";
                case RegionId.Drakhmar: return "Khardun";
                default: return "Solhart";
            }
        }

        private static string[] Nobles(RegionId region)
        {
            switch (region)
            {
                case RegionId.Varkhen: return new[] { "Frosthelm", "Raskov", "Tarnwald" };
                case RegionId.Thalmor: return new[] { "Corvane", "Saltmere", "Venn" };
                case RegionId.Eldraeth: return new[] { "Althean", "Lorewyn", "Oakmantle" };
                case RegionId.Drakhmar: return new[] { "Brimbeard", "Durgann", "Ironvein" };
                default: return new[] { "Weizenfeld", "Harrowgate", "Lindmar" };
            }
        }

        private static AiProfile Character(RegionId region)
        {
            switch (region)
            {
                case RegionId.Varkhen: return new AiProfile { Ambition = 78, Caution = 35, Honour = 60, Greed = 40 };
                case RegionId.Thalmor: return new AiProfile { Ambition = 45, Caution = 55, Honour = 45, Greed = 85 };
                case RegionId.Eldraeth: return new AiProfile { Ambition = 25, Caution = 75, Honour = 80, Greed = 25 };
                case RegionId.Drakhmar: return new AiProfile { Ambition = 55, Caution = 60, Honour = 85, Greed = 60 };
                default: return new AiProfile { Ambition = 50, Caution = 50, Honour = 70, Greed = 50 };
            }
        }

        /// <summary>Terrain, paths and battle of one region.</summary>
        private sealed class RegionMap : ISiegeTargets
        {
            private readonly WorldSimulation world;
            private readonly RegionId region;
            private readonly List<(double X, double Z, double SizeX, double SizeZ)> blocked = new List<(double, double, double, double)>();

            public RegionMap(WorldSimulation world, RegionId region, ITerrain terrain)
            {
                this.world = world;
                this.region = region;
                Terrain = terrain;
                Paths = new PathGrid(terrain);
                Battle = new BattleSystem(terrain, Paths, this, (a, b) => world.State.Diplomacy.AtWar(a, b));
            }

            public ITerrain Terrain { get; }

            public PathGrid Paths { get; }

            public BattleSystem Battle { get; }

            public void Rebuild(KingdomState kingdom)
            {
                foreach ((double x, double z, double sizeX, double sizeZ) in blocked) Paths.Unblock(x, z, sizeX, sizeZ);
                blocked.Clear();
                foreach (Building building in kingdom.Buildings)
                {
                    blocked.Add((building.X, building.Z, building.SizeX, building.SizeZ));
                    Paths.Block(building.X, building.Z, building.SizeX, building.SizeZ);
                }
            }

            public bool TryGet(int id, out Point position, out double radius, out int ownerId)
            {
                Realm realm = world.State.OwnerOf(region);
                Building building = realm?.Kingdom.FindBuilding(id);
                position = building == null ? default : new Point(building.X, building.Z);
                radius = building == null ? 0 : Math.Max(building.SizeX, building.SizeZ) / 2;
                ownerId = realm?.Id ?? -1;
                return building != null;
            }

            public void Damage(int id, double amount)
            {
                Realm realm = world.State.OwnerOf(region);
                Building building = realm.Kingdom.FindBuilding(id);
                building.Wear += amount;
                int whole = (int)building.Wear;
                if (whole == 0) return;
                building.Wear -= whole;
                if (!ConstructionSystem.Damage(realm.Kingdom, building, whole)) return;
                world.State.Tell(realm.Id, $"{building.Definition.DisplayName} of {realm.Name} has been destroyed.");
                Rebuild(realm.Kingdom);
            }
        }
    }
}
