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
        private readonly PowerSystem powers;
        private double leftover;

        public WorldSimulation(WorldState state, BuildingCatalog catalog, Func<RegionId, ITerrain> terrains)
        {
            State = state;
            Catalog = catalog;
            powers = new PowerSystem(this);
            foreach (RegionId region in Enum.GetValues(typeof(RegionId)))
            {
                // A match has one land for all, a campaign one for every region.
                if (state.Match != null != (region == RegionId.Battlefield)) continue;
                ITerrain terrain = state.Match != null ? new BattlefieldTerrain(state.Match.Settings) : terrains(region);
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

        /// <summary>Raised every hour. AI commanders of a match think then.</summary>
        public event Action<WorldSimulation> HourEnded;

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
                    Land = region,
                    Kingdom = kingdom,
                    Dynasty = DynastySystem.Found(random, RoyalHouse(region), Nobles(region), 0),
                    Ai = id < humanPlayers ? null : Character(region),
                });
            }
            return new WorldSimulation(state, catalog, terrains);
        }

        /// <summary>Starts a match: every place gets a stronghold on the same battlefield.</summary>
        public static WorldSimulation NewMatch(MatchSettings settings, IReadOnlyList<MatchSlot> slots, BuildingCatalog catalog)
        {
            settings.Validate();
            if (slots.Count != settings.Realms) throw new ArgumentException("Every place needs a ruler.");
            var terrain = new BattlefieldTerrain(settings);
            var state = new WorldState { Match = new MatchState { Settings = settings } };
            state.Match.Banners.AddRange(terrain.CreateBanners());
            var random = new DeterministicRandom((ulong)(uint)settings.Seed + 4711);
            for (int id = 0; id < slots.Count; id += 1)
            {
                MatchSlot slot = slots[id];
                Point start = terrain.Starts[id];
                KingdomState kingdom = MatchSetup.Found(slot.Name, random.NextUInt64(), catalog, terrain, start, 1 + id * 1000000, settings);
                state.Realms.Add(new Realm
                {
                    Id = id,
                    Name = slot.Name,
                    Region = slot.People,
                    Land = RegionId.Battlefield,
                    Kingdom = kingdom,
                    Dynasty = DynastySystem.Found(random, RoyalHouse(slot.People), Nobles(slot.People), 0),
                    Ai = slot.Human ? null : Character(slot.People),
                });
            }
            var world = new WorldSimulation(state, catalog, null);
            for (int a = 0; a < slots.Count; a += 1)
            {
                for (int b = a + 1; b < slots.Count; b += 1) state.Diplomacy.Between(a, b).AtWar = true;
                if (settings.GrownTown) world.RaiseGuard(a);
            }
            state.Tell(0, "The banners are raised. Destroy the strongholds of your enemies.");
            return world;
        }

        // The first companies stand in front of the gate.
        private void RaiseGuard(int realmId)
        {
            Realm realm = State.Find(realmId);
            Building seat = realm.Kingdom.Buildings[0];
            string[] units = { "infantry", "spearmen", "archers" };
            for (int i = 0; i < units.Length; i += 1)
            {
                var company = new Company(State.NextCompanyId, realmId, AurenholdUnits.Get(units[i]), new Point(seat.X + (i - 1) * 9, seat.Z + seat.SizeZ / 2 + 9)) { Morale = 90 };
                State.NextCompanyId += 1;
                State.Army.Add(new ArmyEntry { Company = company, Region = realm.Land });
                Enter(realm.Land, company);
            }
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
            if (State.Match != null && State.Match.Over)
            {
                // The result stands. Time goes on only for the picture.
                State.Tick += 1;
                return;
            }
            foreach (KeyValuePair<RegionId, List<Company>> entry in companies)
            {
                if (entry.Value.Count == 0 && State.Powers.Count == 0) continue;
                int before = entry.Value.Count;
                if (State.Match != null) powers.Step(entry.Value, maps[entry.Key].Battle, maps[entry.Key].Damage);
                maps[entry.Key].Battle.Step(entry.Value, TickSeconds);
                ShootFromTowers(entry.Key, entry.Value);
                if (entry.Value.Count < before) State.Army.RemoveAll(e => e.Company.Soldiers <= 0);
            }
            State.Tick += 1;
            if (State.Tick % TicksPerHour == 0) Hour();
        }

        // ---- commands of players and AI ----------------------------------

        /// <summary>May this kingdom build here? Knows the buildings and borders of everybody on the same land.</summary>
        public PlacementResult CanPlace(int realmId, BuildingDefinition definition, double x, double z, bool turned)
        {
            Realm realm = State.Find(realmId);
            if (!definition.Buildable || realm.Defeated) return PlacementResult.Blocked;
            PlacementResult own = ConstructionSystem.CanPlace(realm.Kingdom, maps[realm.Land].Terrain, definition, x, z, turned);
            if (State.Match == null || (own != PlacementResult.Allowed && own != PlacementResult.TooExpensive)) return own;
            double halfX = (turned ? definition.Depth : definition.Width) / 2;
            double halfZ = (turned ? definition.Width : definition.Depth) / 2;
            var place = new Point(x, z);
            bool near = false;
            foreach (Realm other in State.Realms)
            {
                foreach (Building building in other.Kingdom.Buildings)
                {
                    if (other == realm)
                    {
                        near |= place.DistanceTo(new Point(building.X, building.Z)) < (building.Definition.Id == AurenholdBuildings.Stronghold ? TownRadius : TownStep);
                        continue;
                    }
                    if (building.Definition.Id == AurenholdBuildings.Stronghold && place.DistanceTo(new Point(building.X, building.Z)) < TownRadius * 0.75) return PlacementResult.OutsideTerritory;
                    if (Math.Abs(building.X - x) < building.SizeX / 2 + halfX + 1 && Math.Abs(building.Z - z) < building.SizeZ / 2 + halfZ + 1) return PlacementResult.Blocked;
                }
            }
            return near ? own : PlacementResult.OutsideTerritory;
        }

        public PlacementResult Place(int realmId, string buildingId, double x, double z, bool turned)
        {
            KingdomSimulation kingdom = kingdoms[realmId];
            BuildingDefinition definition = Catalog.Get(buildingId);
            PlacementResult result = CanPlace(realmId, definition, x, z, turned);
            if (result != PlacementResult.Allowed) return result;
            result = ConstructionSystem.Place(kingdom.State, kingdom.Terrain, definition, x, z, turned, out Building site);
            if (site != null) maps[State.Find(realmId).Land].Block(site);
            return result;
        }

        public const int EliteLimit = 3;

        /// <summary>May this kingdom raise the unit now? Elite companies belong to one people and stay few.</summary>
        public RecruitResult CanRecruit(int realmId, UnitDefinition unit)
        {
            Realm realm = State.Find(realmId);
            if (unit.Elite)
            {
                if (Peoples.Of(realm.Region).EliteId != unit.Id) return RecruitResult.OtherPeople;
                if (State.Army.FindAll(e => e.Company.OwnerId == realmId && e.Company.Definition == unit && e.Company.LeavesAt == 0).Count >= EliteLimit) return RecruitResult.TooMany;
            }
            return RecruitmentSystem.CanRecruit(realm.Kingdom, unit);
        }

        public string PowerObstacle(int realmId, int index) => powers.Obstacle(State.Find(realmId), index);

        public bool CastPower(int realmId, int index, Point place)
        {
            Realm realm = State.Find(realmId);
            return powers.Cast(realm, index, place, companies[realm.Land]);
        }

        /// <summary>Puts a company on the field without barracks, for helpers who follow a call.</summary>
        public Company Call(Realm realm, UnitDefinition unit, Point place)
        {
            var company = new Company(State.NextCompanyId, realm.Id, unit, Free(realm.Land, place));
            State.NextCompanyId += 1;
            State.Army.Add(new ArmyEntry { Company = company, Region = realm.Land });
            Enter(realm.Land, company);
            return company;
        }

        public RecruitResult Recruit(int realmId, string unitId, out Company company)
        {
            Realm realm = State.Find(realmId);
            company = null;
            RecruitResult allowed = CanRecruit(realmId, AurenholdUnits.Get(unitId));
            if (allowed != RecruitResult.Recruited) return allowed;
            RecruitResult result = RecruitmentSystem.Recruit(realm.Kingdom, realmId, AurenholdUnits.Get(unitId), State.NextCompanyId, out company);
            if (company == null) return result;
            State.NextCompanyId += 1;
            company.Morale = 70 + DynastySystem.Skill(realm.Dynasty, Seat.Marshal);
            // New companies line up beside each other in front of the barracks.
            Point door = company.Position;
            int waiting = companies[realm.Land].FindAll(c => c.OwnerId == realmId && c.Position.DistanceTo(door) < 30).Count;
            company.Position = Free(realm.Land, new Point(door.X + (waiting % 5 - 2) * 8, door.Z + waiting / 5 * 7));
            State.Army.Add(new ArmyEntry { Company = company, Region = realm.Land });
            Enter(realm.Land, company);
            return result;
        }

        // Closest place to a point where a company can stand.
        private Point Free(RegionId land, Point wish)
        {
            PathGrid paths = maps[land].Paths;
            for (double radius = 0; radius < 30; radius += 3)
            {
                for (int i = 0; i < 12; i += 1)
                {
                    double angle = i * Math.PI / 6;
                    var place = new Point(wish.X + Math.Sin(angle) * radius, wish.Z + Math.Cos(angle) * radius);
                    if (paths.IsWalkable(place)) return place;
                }
            }
            return wish;
        }

        /// <summary>Sends a company to another region. It leaves the map at once and arrives at the edge of the other.</summary>
        public bool March(Company company, RegionId goal)
        {
            ArmyEntry entry = State.Army.Find(e => e.Company == company);
            if (State.Match != null || goal == RegionId.Battlefield || entry == null || entry.TravelHours > 0 || entry.Region == goal || company.Routing || company.Fighting) return false;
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
            if (entry == null || entry.TravelHours > 0 || entry.Region != realm.Land || company.Fighting || company.LeavesAt > 0) return false;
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
            maps[realm.Land].Rebuild();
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
                Neighbours = State.Match != null || Eldoria.AreNeighbours(realm.Region, other.Region),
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
                if (realm.Kingdom.Buildings.Count != before) maps[realm.Land].Rebuild();
            }
            if (State.Match != null) MatchHour();
            foreach (ArmyEntry entry in State.Army)
            {
                if (entry.TravelHours == 0) continue;
                entry.TravelHours -= 1;
                if (entry.TravelHours == 0) Arrive(entry);
            }
            if (State.Match == null)
            {
                foreach (Realm realm in State.Realms) CheckOccupation(realm);
            }
            if (State.Realms.Count > 0 && State.Realms[0].Kingdom.HourOfDay == 0) Day();
            HourEnded?.Invoke(this);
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
                if (State.Match != null)
                {
                    // Merchants follow every army. Each market earns gold and brings more of them.
                    int markets = 0;
                    foreach (Building building in kingdom.Buildings)
                    {
                        if (!building.IsWorking || building.Definition.GoldPerDay == 0) continue;
                        markets += 1;
                        Earn(kingdom, (int)Math.Round(building.Definition.GoldPerDay * Peoples.Of(realm.Region).Market));
                    }
                    kingdom.TradeCapacity += 20 + 30 * markets;
                }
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

        // ---- match -----------------------------------------------------------

        public const double TownRadius = 66;
        public const double TownStep = 30;
        private const int TicksPerVolley = 22;

        // Strongholds and watchtowers shoot at the closest enemy. The moment follows from tick and building,
        // so nothing has to be remembered; the arrows land half a second later.
        private void ShootFromTowers(RegionId land, List<Company> present)
        {
            BattleSystem battle = maps[land].Battle;
            bool fell = false;
            foreach (Realm realm in State.Realms)
            {
                if (realm.Land != land || realm.Defeated) continue;
                foreach (Building building in realm.Kingdom.Buildings)
                {
                    if (building.Definition.ArrowDamage <= 0 || !building.IsWorking) continue;
                    long moment = (State.Tick + building.Id * 7L) % TicksPerVolley;
                    if (moment != 0 && moment != 6) continue;
                    var tower = new Point(building.X, building.Z);
                    Company target = null;
                    double nearest = building.Definition.ArrowRange + Math.Max(building.SizeX, building.SizeZ) / 2;
                    foreach (Company company in present)
                    {
                        if (company.Soldiers <= 0 || !State.Diplomacy.AtWar(realm.Id, company.OwnerId)) continue;
                        double distance = company.Position.DistanceTo(tower);
                        if (distance >= nearest) continue;
                        nearest = distance;
                        target = company;
                    }
                    if (target == null) continue;
                    if (moment == 0)
                    {
                        battle.Report(new BattleEvent(BattleEventType.TowerShot, building.Id, target.Id, false, 0, tower));
                        continue;
                    }
                    double armour = target.Definition.Defence * Formations.Effect(target.Formation).AgainstArrows;
                    double damage = building.Definition.ArrowDamage * 10 / (10 + armour);
                    battle.Shoot(present, target, damage);
                    battle.Report(new BattleEvent(BattleEventType.Hit, -1, target.Id, false, damage, target.Position));
                    fell |= target.Soldiers <= 0;
                }
            }
            if (fell)
            {
                present.RemoveAll(c => c.Soldiers <= 0);
                State.Army.RemoveAll(e => e.Company.Soldiers <= 0);
            }
        }

        private void MatchHour()
        {
            foreach (Banner banner in State.Match.Banners) Contest(banner);
            foreach (Realm realm in State.Realms) PowerSystem.Honour(realm, 0.1);
            foreach (Realm realm in State.Realms)
            {
                if (!realm.Defeated && !realm.Kingdom.Buildings.Exists(b => b.Definition.Id == AurenholdBuildings.Stronghold)) Defeat(realm);
            }
            Judge();
        }

        private bool Allied(int a, int b) => a == b || State.Diplomacy.Find(TreatyType.Alliance, a, b) != null;

        private void Contest(Banner banner)
        {
            int claimant = -1;
            bool disputed = false;
            foreach (Company company in companies[RegionId.Battlefield])
            {
                if (company.Routing || company.Position.DistanceTo(banner.Place) > Banner.Radius) continue;
                if (claimant < 0) claimant = company.OwnerId;
                else if (!Allied(claimant, company.OwnerId)) disputed = true;
            }
            if (!disputed && claimant >= 0 && claimant != banner.OwnerId)
            {
                banner.Progress = banner.ClaimantId == claimant ? banner.Progress + 1 : 1;
                banner.ClaimantId = claimant;
                if (banner.Progress >= Banner.HoursToTake)
                {
                    banner.OwnerId = claimant;
                    banner.ClaimantId = -1;
                    banner.Progress = 0;
                    State.Tell(claimant, $"{State.Find(claimant).Name} holds {banner.Name}.");
                }
            }
            else if (!disputed)
            {
                banner.ClaimantId = -1;
                banner.Progress = 0;
            }
            Realm owner = State.Find(banner.OwnerId);
            if (owner == null || owner.Defeated) return;
            long hour = State.Tick / TicksPerHour;
            PowerSystem.Honour(owner, 0.14);
            if (banner.Kind == BannerKind.Gold) Earn(owner.Kingdom, 2);
            else if (banner.Kind == BannerKind.Crossing) Earn(owner.Kingdom, 1);
            else if (hour % 4 == banner.Id % 4)
            {
                Building store = owner.Kingdom.Buildings.Find(b => b.IsWarehouse && b.IsWorking);
                if (store != null) owner.Kingdom.Produced[(int)ResourceType.IronIngot] += store.Store.Add(ResourceType.IronIngot, 1);
                if (store != null) owner.Kingdom.Produced[(int)ResourceType.Tools] += store.Store.Add(ResourceType.Tools, 1);
            }
        }

        private void Defeat(Realm realm)
        {
            realm.Defeated = true;
            State.Tell(realm.Id, $"The stronghold of {realm.Name} has fallen.");
            companies[realm.Land].RemoveAll(c => c.OwnerId == realm.Id);
            State.Army.RemoveAll(e => e.Company.OwnerId == realm.Id);
            foreach (Banner banner in State.Match.Banners)
            {
                if (banner.OwnerId == realm.Id) banner.OwnerId = -1;
            }
        }

        /// <summary>A player gives up. The stronghold opens its gates.</summary>
        public bool Surrender(int realmId)
        {
            Realm realm = State.Find(realmId);
            if (State.Match == null || State.Match.Over || realm.Defeated) return false;
            Defeat(realm);
            Judge();
            return true;
        }

        // The match ends when all who are left are allies, or when one side has held every banner for a day.
        private void Judge()
        {
            MatchState match = State.Match;
            if (match.Over) return;
            List<Realm> left = State.Realms.FindAll(r => !r.Defeated);
            bool united = left.TrueForAll(a => left.TrueForAll(b => Allied(a.Id, b.Id)));
            if (!united && match.Settings.BannerVictory)
            {
                int holder = match.Banners[0].OwnerId;
                bool all = holder >= 0 && match.Banners.TrueForAll(b => b.OwnerId >= 0 && Allied(holder, b.OwnerId));
                if (all && match.HolderId < 0) State.Tell(holder, $"{State.Find(holder).Name} holds every banner. In a day the land is won.");
                match.HolderId = all ? holder : -1;
                match.HeldHours = all ? match.HeldHours + 1 : 0;
                if (match.HeldHours < 24) return;
                left = left.FindAll(r => Allied(holder, r.Id));
                united = true;
            }
            if (!united) return;
            match.Over = true;
            foreach (Realm realm in left) match.Winners.Add(realm.Id);
            State.Tell(left.Count > 0 ? left[0].Id : 0, $"{string.Join(" and ", left.ConvertAll(r => r.Name))} {(left.Count == 1 ? "rules" : "rule")} the land.");
        }

        private void CheckOccupation(Realm realm)
        {
            int enemy = -1;
            foreach (Company company in companies[realm.Land])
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
            foreach (Company company in companies[loser.Land].FindAll(c => c.OwnerId == winner.Id)) March(company, winner.Region);
        }

        private void Attach(Realm realm)
        {
            kingdoms[realm.Id] = new KingdomSimulation(realm.Kingdom, Catalog, maps[realm.Land].Terrain);
            maps[realm.Land].Rebuild();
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
                Battle = new BattleSystem(terrain, Paths, this, (a, b) => world.State.Diplomacy.AtWar(a, b))
                {
                    TraitOf = id => world.State.Find(id) == null ? CombatTrait.None : Peoples.Of(world.State.Find(id).Region).Combat,
                    Slain = (by, company, men) => PowerSystem.Honour(world.State.Find(by), men * (company.Definition.Elite ? 22.0 : 13.0) / company.Definition.Soldiers),
                };
            }

            public ITerrain Terrain { get; }

            public PathGrid Paths { get; }

            public BattleSystem Battle { get; }

            public void Block(Building building)
            {
                blocked.Add((building.X, building.Z, building.SizeX, building.SizeZ));
                Paths.Block(building.X, building.Z, building.SizeX, building.SizeZ);
            }

            /// <summary>Marks the buildings of all kingdoms on this land.</summary>
            public void Rebuild()
            {
                foreach ((double x, double z, double sizeX, double sizeZ) in blocked) Paths.Unblock(x, z, sizeX, sizeZ);
                blocked.Clear();
                foreach (Realm realm in world.State.Realms)
                {
                    if (realm.Land != region) continue;
                    foreach (Building building in realm.Kingdom.Buildings) Block(building);
                }
            }

            private Building Find(int id, out Realm owner)
            {
                foreach (Realm realm in world.State.Realms)
                {
                    if (realm.Land != region) continue;
                    Building building = realm.Kingdom.FindBuilding(id);
                    if (building == null) continue;
                    owner = realm;
                    return building;
                }
                owner = null;
                return null;
            }

            public bool TryGet(int id, out Point position, out double radius, out int ownerId)
            {
                Building building = Find(id, out Realm realm);
                position = building == null ? default : new Point(building.X, building.Z);
                radius = building == null ? 0 : Math.Max(building.SizeX, building.SizeZ) / 2;
                ownerId = realm?.Id ?? -1;
                return building != null;
            }

            public bool TryNearest(Point from, double range, int ownerId, out int id)
            {
                id = -1;
                double nearest = range;
                foreach (Realm realm in world.State.Realms)
                {
                    if (realm.Land != region || realm.Id == ownerId || !world.State.Diplomacy.AtWar(ownerId, realm.Id)) continue;
                    foreach (Building building in realm.Kingdom.Buildings)
                    {
                        double dx = Math.Max(0, Math.Abs(from.X - building.X) - building.SizeX / 2);
                        double dz = Math.Max(0, Math.Abs(from.Z - building.Z) - building.SizeZ / 2);
                        double distance = Math.Sqrt(dx * dx + dz * dz);
                        if (distance >= nearest) continue;
                        nearest = distance;
                        id = building.Id;
                    }
                }
                return id >= 0;
            }

            public void Damage(int id, double amount)
            {
                Building building = Find(id, out Realm realm);
                if (building == null) return;
                building.Wear += amount * Peoples.Of(realm.Region).Walls;
                int whole = (int)building.Wear;
                if (whole == 0) return;
                building.Wear -= whole;
                if (!ConstructionSystem.Damage(realm.Kingdom, building, whole)) return;
                world.State.Tell(realm.Id, $"{building.Definition.DisplayName} of {realm.Name} has been destroyed.");
                Rebuild();
            }
        }
    }
}
