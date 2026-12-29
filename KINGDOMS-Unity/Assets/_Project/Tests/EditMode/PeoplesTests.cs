using System;
using System.Collections.Generic;
using System.Linq;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.SaveSystem;
using Kingdoms.World;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    /// <summary>Nature, elite company and powers of the five peoples.</summary>
    public sealed class PeoplesTests
    {
        private static readonly RegionId[] Regions = { RegionId.Aurenhold, RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar };

        private static WorldSimulation Start(RegionId own, RegionId foe = RegionId.Aurenhold)
        {
            var settings = new MatchSettings { Players = 2, AiOpponents = 0, Seed = 7, GrownTown = true, Wealth = 2 };
            var slots = new List<MatchSlot> { new MatchSlot { Name = "Own", People = own, Human = true }, new MatchSlot { Name = "Foe", People = foe, Human = true } };
            WorldSimulation world = WorldSimulation.NewMatch(settings, slots, TestWorld.Catalog);
            foreach (Realm realm in world.State.Realms) realm.Renown = 200;
            return world;
        }

        private static Company Put(WorldSimulation world, int owner, string unit, double x, double z)
        {
            Company company = world.Call(world.State.Realms[owner], AurenholdUnits.Get(unit), new Point(x, z));
            company.Position = new Point(x, z);
            return company;
        }

        private static bool Cast(WorldSimulation world, int index, double x, double z, int realm = 0)
        {
            return new Command { Type = CommandType.CastPower, RealmId = realm, A = index, X = x, Z = z }.Apply(world);
        }

        // Open ground, far from both towns.
        private static Point Field(WorldSimulation world)
        {
            var field = (BattlefieldTerrain)world.Terrain(RegionId.Battlefield);
            for (double x = -60; x < 60; x += 4)
            {
                for (double z = -90; z < 90; z += 4)
                {
                    bool good = field.TownDistance(x, z) > 34;
                    for (int i = -2; i <= 2 && good; i += 1)
                    {
                        for (int k = -2; k <= 2 && good; k += 1) good = field.CoverAt(x + i * 8, z + k * 8) == 0 && !field.IsWater(x + i * 8, z + k * 8) && !field.IsBlocked(x + i * 8, z + k * 8) && field.RiverDistance(x + i * 8, z + k * 8) > 9;
                    }
                    if (good) return new Point(x, z);
                }
            }
            throw new InvalidOperationException("No open ground.");
        }

        [Test]
        public void EveryPeopleHasItsOwnNatureCompanyAndPowers()
        {
            var seen = new HashSet<string>();
            foreach (RegionId region in Regions)
            {
                People people = Peoples.Of(region);
                Assert.AreEqual(region, people.Region);
                Assert.IsTrue(seen.Add(people.TraitName));
                Assert.IsTrue(seen.Add(people.EliteId));
                Assert.IsTrue(AurenholdUnits.Get(people.EliteId).Elite);
                Assert.AreEqual(2, people.Powers.Length);
                foreach (Power power in people.Powers) Assert.IsTrue(seen.Add(power.Name));
            }
        }

        [Test]
        public void OnlyTheOwnEliteCanBeRaisedAndOnlyThree()
        {
            WorldSimulation world = Start(RegionId.Varkhen);
            Realm realm = world.State.Realms[0];
            realm.Kingdom.Gold = 5000;
            for (int i = 0; i < 80; i += 1) realm.Kingdom.Citizens.Add(new Citizen(realm.Kingdom.TakeId()));
            Assert.AreEqual(RecruitResult.OtherPeople, world.CanRecruit(0, AurenholdUnits.Get("moonbow")));
            Assert.IsFalse(new Command { Type = CommandType.Recruit, RealmId = 0, Text = "forge_guard" }.Apply(world));
            for (int i = 0; i < WorldSimulation.EliteLimit; i += 1)
            {
                realm.Kingdom.Buildings.Find(b => b.IsWarehouse).Store.Add(ResourceType.Tools, 20);
                Assert.IsTrue(new Command { Type = CommandType.Recruit, RealmId = 0, Text = "wolfborn" }.Apply(world));
            }
            realm.Kingdom.Buildings.Find(b => b.IsWarehouse).Store.Add(ResourceType.Tools, 20);
            Assert.AreEqual(RecruitResult.TooMany, world.CanRecruit(0, AurenholdUnits.Get("wolfborn")));
        }

        [Test]
        public void PowersCostRenownAndRest()
        {
            WorldSimulation world = Start(RegionId.Thalmor);
            Realm realm = world.State.Realms[0];
            int gold = realm.Kingdom.Gold;
            Assert.IsTrue(Cast(world, 0, 0, 0));
            Assert.AreEqual(gold + 150, realm.Kingdom.Gold);
            Assert.AreEqual(160, realm.Renown, 0.001);
            Assert.IsFalse(Cast(world, 0, 0, 0));
            realm.PowerReady[0] = 0;
            realm.Renown = 39;
            Assert.IsFalse(Cast(world, 0, 0, 0));
            Assert.IsFalse(Cast(world, 5, 0, 0));
        }

        [Test]
        public void KillsAndBannersBringRenown()
        {
            WorldSimulation world = Start(RegionId.Aurenhold);
            foreach (Realm realm in world.State.Realms) realm.Renown = 0;
            Point field = Field(world);
            Company knights = Put(world, 0, "oath_knights", field.X, field.Z);
            Put(world, 1, "archers", field.X, field.Z + 14);
            world.Battle(RegionId.Battlefield).OrderMove(knights, new Point(field.X, field.Z + 14), true);
            world.RunHours(12);
            Assert.Greater(world.State.Realms[0].Renown, world.State.Realms[1].Renown + 4);
        }

        [Test]
        public void RallyStopsTheFlightAndClosesWounds()
        {
            WorldSimulation world = Start(RegionId.Aurenhold);
            Point field = Field(world);
            Company swords = Put(world, 0, "infantry", field.X, field.Z);
            swords.Soldiers = 5;
            swords.Morale = 5;
            swords.Routing = true;
            Assert.IsTrue(Cast(world, 0, field.X, field.Z));
            Assert.AreEqual(8, swords.Soldiers);
            Assert.IsFalse(swords.Routing);
            Assert.Greater(swords.Morale, 45);
        }

        [Test]
        public void RidersComeAndRideHomeAgain()
        {
            WorldSimulation world = Start(RegionId.Aurenhold);
            Point field = Field(world);
            int before = world.State.Army.Count;
            Assert.IsTrue(Cast(world, 1, field.X, field.Z));
            Assert.AreEqual(before + 3, world.State.Army.Count);
            world.RunHours(39);
            Assert.AreEqual(before, world.State.Army.Count);
            // Nobody rides into a foreign castle.
            world.State.Realms[0].Renown = 200;
            world.State.Realms[0].PowerReady[1] = 0;
            Building seat = world.State.Realms[1].Kingdom.Buildings[0];
            Assert.IsFalse(Cast(world, 1, seat.X, seat.Z));
        }

        [Test]
        public void WinterSlowsAndRootsHoldOnlyEnemies()
        {
            WorldSimulation winter = Start(RegionId.Varkhen);
            WorldSimulation calm = Start(RegionId.Varkhen);
            WorldSimulation wood = Start(RegionId.Eldraeth);
            Point field = Field(winter);
            double Walk(WorldSimulation world, int owner)
            {
                Company walker = Put(world, owner, "infantry", field.X - 6, field.Z);
                world.Battle(RegionId.Battlefield).OrderMove(walker, new Point(field.X + 10, field.Z));
                for (int i = 0; i < 30; i += 1) world.Tick();
                double way = walker.Position.X - field.X + 6;
                world.State.Army.RemoveAll(e => e.Company == walker);
                walker.Position = new Point(-1000, -1000);
                return way;
            }
            double free = Walk(calm, 1);
            Assert.IsTrue(Cast(winter, 0, field.X, field.Z));
            Assert.AreEqual(free * 0.5, Walk(winter, 1), free * 0.12);
            Assert.AreEqual(free, Walk(winter, 0), free * 0.05);
            Assert.IsTrue(Cast(wood, 1, field.X, field.Z));
            Assert.Less(Walk(wood, 1), 0.01);
            Assert.Greater(Walk(wood, 0), free * 0.9);
        }

        [Test]
        public void FuryAndRunesMakeStrongerForAWhile()
        {
            foreach ((RegionId region, int index, double factor) in new[] { (RegionId.Varkhen, 1, 1.6), (RegionId.Drakhmar, 0, 1.35) })
            {
                WorldSimulation world = Start(region);
                Point field = Field(world);
                Company own = Put(world, 0, "infantry", field.X, field.Z);
                Company foe = Put(world, 1, "infantry", field.X, field.Z + 90);
                BattleSystem battle = world.Battle(RegionId.Battlefield);
                own.Morale = 100;
                double before = battle.DamagePerSecond(own, foe);
                Assert.IsTrue(Cast(world, index, field.X, field.Z));
                world.Tick();
                own.Morale = 100;
                Assert.AreEqual(before * factor, battle.DamagePerSecond(own, foe), before * 0.02);
                world.RunHours(14);
                Assert.AreEqual(-1, own.Blessing);
                Assert.AreEqual(1, own.Might, 0.001);
            }
        }

        [Test]
        public void ShotsAndEarthquakesBreakWalls()
        {
            foreach ((RegionId region, int index) in new[] { (RegionId.Thalmor, 1), (RegionId.Drakhmar, 1) })
            {
                WorldSimulation world = Start(region);
                Building seat = world.State.Realms[1].Kingdom.Buildings[0];
                Company guard = Put(world, 1, "infantry", seat.X, seat.Z + 24);
                int before = seat.Health;
                Assert.IsTrue(Cast(world, index, seat.X, seat.Z + 12));
                world.RunHours(6);
                Assert.Less(seat.Health, before - 250);
                Assert.Greater(seat.Health, before / 2);
                Assert.IsTrue(guard.Soldiers < 12 || guard.Wounds > 0);
            }
        }

        [Test]
        public void NaturesChangeTheFight()
        {
            WorldSimulation world = Start(RegionId.Eldraeth, RegionId.Drakhmar);
            BattleSystem battle = world.Battle(RegionId.Battlefield);
            Point field = Field(world);
            Company elves = Put(world, 0, "archers", field.X, field.Z);
            Company dwarves = Put(world, 1, "archers", field.X, field.Z + 30);
            Assert.Greater(battle.RangeOf(elves, dwarves), battle.RangeOf(dwarves, elves) + 3);
            Assert.Greater(battle.DamagePerSecond(elves, dwarves), battle.DamagePerSecond(dwarves, elves) * 1.1);
            Company blade = Put(world, 0, "infantry", field.X + 20, field.Z);
            Company hammer = Put(world, 1, "infantry", field.X + 20, field.Z + 3);
            blade.Facing = 0;
            hammer.Facing = Math.PI;
            Assert.Less(battle.DamagePerSecond(blade, hammer), battle.DamagePerSecond(hammer, blade));

            WorldSimulation north = Start(RegionId.Varkhen);
            Company fresh = Put(north, 0, "infantry", field.X, field.Z);
            Company foe = Put(north, 1, "infantry", field.X, field.Z + 3);
            double whole = north.Battle(RegionId.Battlefield).DamagePerSecond(fresh, foe) / fresh.Soldiers;
            fresh.Soldiers = 3;
            Assert.Greater(north.Battle(RegionId.Battlefield).DamagePerSecond(fresh, foe) / fresh.Soldiers, whole * 1.3);
        }

        [Test]
        public void SavedPowersContinueExactly()
        {
            WorldSimulation original = Start(RegionId.Thalmor, RegionId.Varkhen);
            Point field = Field(original);
            for (int i = 0; i < 3; i += 1)
            {
                Put(original, 0, "sea_guard", field.X + i * 9, field.Z);
                Put(original, 1, "wolfborn", field.X + i * 9, field.Z + 9);
            }
            Assert.IsTrue(Cast(original, 1, field.X, field.Z + 9));
            Assert.IsTrue(Cast(original, 1, field.X, field.Z + 9, 1));
            original.RunHours(1);
            var loaded = new WorldSimulation(WorldSave.Read(WorldSave.Write(original.State), TestWorld.Catalog), TestWorld.Catalog, null);
            original.RunHours(20);
            loaded.RunHours(20);
            CollectionAssert.AreEqual(WorldSave.Write(original.State), WorldSave.Write(loaded.State));
        }
    }
}
