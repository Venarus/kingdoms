using System;
using System.Collections.Generic;
using System.Linq;
using Kingdoms.AI;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.SaveSystem;
using Kingdoms.World;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    /// <summary>Who beats whom, and how a fight works.</summary>
    public sealed class CombatTests
    {
        private sealed class NoWalls : ISiegeTargets
        {
            public bool TryGet(int id, out Point position, out double radius, out int ownerId)
            {
                position = default;
                radius = 0;
                ownerId = -1;
                return false;
            }

            public void Damage(int id, double amount)
            {
            }

            public bool TryNearest(Point from, double range, int ownerId, out int id)
            {
                id = -1;
                return false;
            }
        }

        private static BattleSystem Battle()
        {
            var terrain = new TestTerrain();
            return new BattleSystem(terrain, new PathGrid(terrain), new NoWalls(), (a, b) => a != b);
        }

        private static Company Unit(int id, int owner, string type, double x, double z)
        {
            return new Company(id, owner, AurenholdUnits.Get(type), new Point(x, z)) { Facing = z > 0 ? Math.PI : 0 };
        }

        /// <summary>Two companies advance on each other. Returns the owner who keeps the field, or -1.</summary>
        private static int Duel(string first, string second, double gap = 50)
        {
            BattleSystem battle = Battle();
            Company a = Unit(1, 0, first, 0, -gap / 2);
            Company b = Unit(2, 1, second, 0, gap / 2);
            battle.OrderMove(a, b.Position, true);
            battle.OrderMove(b, a.Position, true);
            var units = new List<Company> { a, b };
            for (int i = 0; i < 1500; i += 1)
            {
                battle.Step(units, 0.1);
                if (a.Routing || a.Soldiers <= 0) return 1;
                if (b.Routing || b.Soldiers <= 0) return 0;
            }
            return -1;
        }

        [Test]
        public void EveryUnitHasItsPreyAndItsHunter()
        {
            Assert.AreEqual(0, Duel("spearmen", "cavalry"));
            Assert.AreEqual(1, Duel("cavalry", "spearmen"));
            Assert.AreEqual(0, Duel("cavalry", "archers"));
            Assert.AreEqual(0, Duel("infantry", "spearmen"));
            Assert.AreEqual(0, Duel("heavy_infantry", "infantry"));
            Assert.AreEqual(0, Duel("infantry", "ram"));
        }

        [Test]
        public void ArchersNeedDistance()
        {
            BattleSystem battle = Battle();
            Company archers = Unit(1, 0, "archers", 0, -20);
            Company swords = Unit(2, 1, "infantry", 0, 20);
            double far = battle.DamagePerSecond(archers, swords);
            archers.Position = new Point(0, 16);
            Assert.IsTrue(battle.DamagePerSecond(archers, swords) < far * 0.5);
            Assert.AreEqual(1, Duel("archers", "infantry", 8));
        }

        [Test]
        public void DamageComesWithBlowsAndNotWithTheClock()
        {
            BattleSystem battle = Battle();
            Company a = Unit(1, 0, "infantry", 0, -1.5);
            Company b = Unit(2, 1, "infantry", 0, 1.5);
            var units = new List<Company> { a, b };
            int landings = 0;
            double last = 0;
            for (int i = 0; i < 40; i += 1)
            {
                battle.Step(units, 0.1);
                double taken = b.Wounds + (12 - b.Soldiers) * b.Definition.Health;
                if (taken > last + 1e-9) landings += 1;
                last = taken;
                // Nothing hurts before the first swing is through.
                if (i == 2) Assert.AreEqual(0, taken, 1e-9);
            }
            Assert.AreEqual(3, landings);
            Assert.AreEqual(3, a.Strikes);
            Assert.IsTrue(battle.Events.Exists(e => e.Type == BattleEventType.Hit && e.Target == 2));
        }

        [Test]
        public void ArrowsFlyAndMissWhoMovesOn()
        {
            double Losses(double run)
            {
                BattleSystem battle = Battle();
                Company archers = Unit(1, 0, "archers", 0, -20);
                Company target = Unit(2, 1, "infantry", 0, 15);
                target.Holding = true;
                var units = new List<Company> { archers, target };
                for (int i = 0; i < 40; i += 1)
                {
                    battle.Step(units, 0.1);
                    if (archers.Strikes == 1) target.Position = new Point(run, 15);
                    if (archers.Strikes > 1) break;
                }
                return target.Wounds + (12 - target.Soldiers) * 10;
            }

            Assert.IsTrue(Losses(0) > 0);
            Assert.IsTrue(Losses(9) < Losses(0) * 0.4);
        }

        [Test]
        public void HoldingTroopsDoNotFollow()
        {
            BattleSystem battle = Battle();
            Company guard = Unit(1, 0, "infantry", 0, 0);
            Company bait = Unit(2, 1, "cavalry", 0, 15);
            bait.Holding = true;
            battle.OrderHold(guard);
            var units = new List<Company> { guard, bait };
            for (int i = 0; i < 50; i += 1) battle.Step(units, 0.1);
            Assert.AreEqual(0, guard.Position.DistanceTo(new Point(0, 0)), 0.01);
            battle.OrderStop(guard);
            for (int i = 0; i < 50; i += 1) battle.Step(units, 0.1);
            Assert.IsTrue(guard.Position.DistanceTo(new Point(0, 0)) > 5);
        }

        [Test]
        public void AnAdvanceGoesOnAfterTheFight()
        {
            BattleSystem battle = Battle();
            Company knights = Unit(1, 0, "heavy_infantry", 0, -40);
            Company weak = Unit(2, 1, "ram", 0, 0);
            weak.Soldiers = 1;
            battle.OrderMove(knights, new Point(0, 45), true);
            var units = new List<Company> { knights, weak };
            for (int i = 0; i < 1200; i += 1) battle.Step(units, 0.1);
            Assert.AreEqual(1, units.Count);
            Assert.IsTrue(knights.Position.DistanceTo(new Point(0, 45)) < 5);
        }

        [Test]
        public void FormationsChangeSpeedAndShape()
        {
            Assert.IsTrue(Formations.Effect(Formation.Column).Speed > Formations.Effect(Formation.Line).Speed);
            Assert.IsTrue(Formations.Effect(Formation.ShieldWall).Speed < 0.6);
            Assert.IsTrue(Formations.Effect(Formation.Wedge).Charge > 1.5);
            double Width(Formation f) => Formations.Slots(f, 12, false).Max(s => s.X) - Formations.Slots(f, 12, false).Min(s => s.X);
            Assert.IsTrue(Width(Formation.Column) < 2);
            Assert.IsTrue(Width(Formation.Line) > 6);
        }

        [Test]
        public void FriendsStepAside()
        {
            BattleSystem battle = Battle();
            var units = new List<Company>();
            for (int i = 0; i < 4; i += 1) units.Add(Unit(i + 1, 0, "infantry", 0, 0));
            for (int i = 0; i < 200; i += 1) battle.Step(units, 0.1);
            for (int i = 0; i < 4; i += 1)
            {
                for (int k = i + 1; k < 4; k += 1) Assert.IsTrue(units[i].Position.DistanceTo(units[k].Position) > 4);
            }
        }
    }

    /// <summary>The battlefield, its rules and its opponents.</summary>
    public sealed class MatchTests
    {
        private static MatchSettings Settings(int players = 2, int ai = 0, int seed = 7)
        {
            return new MatchSettings { Players = players, AiOpponents = ai, Seed = seed };
        }

        private static WorldSimulation Start(MatchSettings settings)
        {
            var slots = new List<MatchSlot>();
            for (int i = 0; i < settings.Realms; i += 1) slots.Add(new MatchSlot { Name = "Ruler " + i, People = (RegionId)(i % 5), Human = i < settings.Players });
            return WorldSimulation.NewMatch(settings, slots, TestWorld.Catalog);
        }

        [Test]
        public void EveryBattlefieldIsFairAndCrossable()
        {
            for (int seed = 1; seed <= 6; seed += 1)
            {
                for (int realms = 2; realms <= 8; realms += realms < 4 ? 1 : 2)
                {
                    var settings = Settings(realms, 0, seed);
                    var terrain = new BattlefieldTerrain(settings);
                    var paths = new PathGrid(terrain);
                    Assert.AreEqual(realms, terrain.Starts.Count);
                    for (int i = 0; i < realms; i += 1)
                    {
                        Point seat = terrain.Starts[i];
                        var gate = new Point(seat.X, seat.Z + BattlefieldTerrain.SeatHalfZ + 6);
                        Assert.IsTrue(paths.IsWalkable(gate), $"seed {seed}, {realms} realms: gate {i} is blocked");
                        for (int k = i + 1; k < realms; k += 1)
                        {
                            Assert.IsTrue(seat.DistanceTo(terrain.Starts[k]) > 62, $"{realms} realms: {i} and {k} are too close");
                            var other = new Point(terrain.Starts[k].X, terrain.Starts[k].Z + BattlefieldTerrain.SeatHalfZ + 6);
                            Assert.IsTrue(paths.Find(gate, other) != null, $"seed {seed}: no way from {i} to {k}");
                        }
                        foreach (Banner banner in terrain.CreateBanners()) Assert.IsTrue(paths.Find(gate, banner.Place) != null, $"seed {seed}: {banner.Name} cannot be reached");
                    }
                    // The same after half a turn, away from seats and monuments.
                    for (int n = 0; n < 200; n += 1)
                    {
                        double x = n * 37 % 100 - 50;
                        double z = n * 53 % 100 - 50;
                        Assert.AreEqual(terrain.HeightAt(x, z), terrain.HeightAt(-x, -z), 0.25);
                    }
                }
            }
        }

        [Test]
        public void TheRiverStopsArmiesOutsideBridgesAndFords()
        {
            var terrain = new BattlefieldTerrain(Settings());
            int wet = 0;
            int crossings = 0;
            bool open = false;
            for (double z = -100; z <= 100; z += 1)
            {
                bool blocked = false;
                for (double x = -60; x <= 60; x += 0.5) blocked |= terrain.IsWater(x, z);
                if (blocked) wet += 1;
                if (!blocked && !open) crossings += 1;
                open = !blocked;
            }
            Assert.AreEqual(5, crossings);
            Assert.Greater(wet, 120);
        }

        [Test]
        public void WoodsHideAndSlowRoadsSpeedUp()
        {
            var terrain = new BattlefieldTerrain(Settings());
            int woods = 0;
            int roads = 0;
            for (int x = -100; x <= 100; x += 4)
            {
                for (int z = -100; z <= 100; z += 4)
                {
                    if (terrain.CoverAt(x, z) > 0.5 && terrain.PaceAt(x, z) < 0.7) woods += 1;
                    if (terrain.PaceAt(x, z) > 1.1) roads += 1;
                }
            }
            Assert.Greater(woods, 150);
            Assert.Greater(roads, 60);
        }

        [Test]
        public void TownsStartCompleteAndBordersAreRespected()
        {
            WorldSimulation world = Start(Settings());
            foreach (Realm realm in world.State.Realms)
            {
                Assert.AreEqual(10, realm.Kingdom.Buildings.Count);
                Assert.AreEqual(AurenholdBuildings.Stronghold, realm.Kingdom.Buildings[0].Definition.Id);
                Assert.IsTrue(realm.Kingdom.Buildings.Exists(b => b.Definition.Id == "barracks"));
            }
            Assert.AreEqual(6, world.State.Army.Count);
            Building seat = world.State.Realms[0].Kingdom.Buildings[0];
            Building foreign = world.State.Realms[1].Kingdom.Buildings[0];
            BuildingDefinition tower = TestWorld.Catalog.Get("watchtower");
            Assert.AreEqual(PlacementResult.OutsideTerritory, world.CanPlace(0, tower, foreign.X, foreign.Z + 32, false));
            Assert.AreEqual(PlacementResult.Blocked, world.CanPlace(0, TestWorld.Catalog.Get(AurenholdBuildings.Stronghold), seat.X, seat.Z + 40, false));
            bool any = false;
            for (int i = 0; i < 48; i += 1) any |= world.CanPlace(0, tower, seat.X + Math.Round(Math.Sin(i) * (24 + i)), seat.Z + Math.Round(Math.Cos(i) * (24 + i)), false) == PlacementResult.Allowed;
            Assert.IsTrue(any);
        }

        [Test]
        public void BannersArePaidAndTaken()
        {
            WorldSimulation world = Start(Settings());
            Banner gold = world.State.Match.Banners.Find(b => b.Kind == BannerKind.Gold);
            Company company = world.CompaniesIn(RegionId.Battlefield).First(c => c.OwnerId == 0);
            company.Position = gold.Place;
            company.Holding = true;
            world.RunHours(Banner.HoursToTake + 1);
            Assert.AreEqual(0, gold.OwnerId);
            long before = world.State.Realms[0].Kingdom.Produced[(int)ResourceType.Gold];
            world.RunHours(5);
            Assert.Greater((int)(world.State.Realms[0].Kingdom.Produced[(int)ResourceType.Gold] - before), 9);
        }

        [Test]
        public void TheStrongholdShootsAndItsFallEndsTheMatch()
        {
            WorldSimulation world = Start(Settings());
            Building seat = world.State.Realms[1].Kingdom.Buildings[0];
            foreach (Company company in world.CompaniesIn(RegionId.Battlefield).Where(c => c.OwnerId == 1).ToArray()) world.Disband(company);
            Company raider = world.CompaniesIn(RegionId.Battlefield).First(c => c.OwnerId == 0);
            raider.Position = new Point(seat.X, seat.Z + 30);
            raider.Holding = true;
            world.RunHours(6);
            Assert.IsTrue(raider.Soldiers < raider.Definition.Soldiers || raider.Routing);
            Assert.IsFalse(world.State.Match.Over);

            var ram = new Company(900, 0, AurenholdUnits.Get("ram"), new Point(seat.X, seat.Z + 24));
            var ram2 = new Company(901, 0, AurenholdUnits.Get("ram"), new Point(seat.X + 8, seat.Z + 24));
            foreach (Company engine in new[] { ram, ram2 })
            {
                engine.Soldiers = 40;
                world.State.Army.Add(new ArmyEntry { Company = engine, Region = RegionId.Battlefield });
            }
            WorldSimulation late = new WorldSimulation(world.State, TestWorld.Catalog, null);
            Assert.IsTrue(new Command { Type = CommandType.Siege, RealmId = 0, A = seat.Id, Companies = new[] { 900, 901 } }.Apply(late));
            for (int i = 0; i < 40 && !late.State.Match.Over; i += 1) late.RunHours(1);
            Assert.IsTrue(late.State.Match.Over);
            Assert.IsTrue(late.State.Realms[1].Defeated);
            CollectionAssert.AreEqual(new[] { 0 }, late.State.Match.Winners);
            Assert.IsFalse(late.State.Army.Exists(e => e.Company.OwnerId == 1));
            Assert.IsFalse(new Command { Type = CommandType.TaxRate, RealmId = 1, A = 2 }.Apply(late));
        }

        [Test]
        public void SavedMatchesContinueExactly()
        {
            WorldSimulation original = Start(Settings(1, 2, 12));
            _ = new KingdomAi(original);
            original.RunHours(60);
            WorldState copy = WorldSave.Read(WorldSave.Write(original.State), TestWorld.Catalog);
            var loaded = new WorldSimulation(copy, TestWorld.Catalog, null);
            _ = new KingdomAi(loaded);
            original.RunHours(60);
            loaded.RunHours(60);
            CollectionAssert.AreEqual(WorldSave.Write(original.State), WorldSave.Write(loaded.State));
        }

        [Test]
        public void OpponentsBuildFightAndFinishTheMatch()
        {
            int finished = 0;
            for (int seed = 1; seed <= 3; seed += 1)
            {
                MatchSettings settings = Settings(1, 1, seed);
                var slots = new List<MatchSlot> { new MatchSlot { Name = "West", People = RegionId.Varkhen }, new MatchSlot { Name = "East", People = RegionId.Drakhmar } };
                WorldSimulation world = WorldSimulation.NewMatch(settings, slots, TestWorld.Catalog);
                _ = new KingdomAi(world);
                int most = 0;
                int hours = 0;
                while (!world.State.Match.Over && hours < 24 * 60)
                {
                    world.RunHours(12);
                    hours += 12;
                    most = Math.Max(most, world.State.Army.Count);
                }
                Console.WriteLine($"seed {seed}: {(world.State.Match.Over ? "won by " + world.State.Find(world.State.Match.Winners[0]).Name : "open")} after {hours * 2 / 60} minutes, up to {most} companies, buildings {string.Join("/", world.State.Realms.ConvertAll(r => r.Kingdom.Buildings.Count))}");
                Assert.Greater(most, 9);
                if (world.State.Match.Over) finished += 1;
            }
            Assert.Greater(finished, 1);
        }
    }
}
