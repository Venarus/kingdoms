using System.Collections.Generic;
using System.Linq;
using Kingdoms.AI;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Dynasty;
using Kingdoms.Military;
using Kingdoms.SaveSystem;
using Kingdoms.World;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    public sealed class DiplomacyTests
    {
        private static readonly int[] All = { 0, 1, 2, 3 };

        [Test]
        public void SameOfferSameAnswerAndOpinionMatters()
        {
            var state = new DiplomacyState();
            var offer = new Proposal { Type = TreatyType.Alliance, FromId = 0, ToId = 1 };
            int before = DiplomacySystem.Judge(state, offer, new CourtView()).Score;
            Assert.AreEqual(before, DiplomacySystem.Judge(state, offer, new CourtView()).Score);
            Assert.IsFalse(DiplomacySystem.Judge(state, offer, new CourtView()).Accepts);
            state.ChangeOpinion(1, 0, 80);
            Judgement friendly = DiplomacySystem.Judge(state, offer, new CourtView());
            Assert.IsTrue(friendly.Accepts);
            Assert.Greater(friendly.Reasons.Count, 0);
        }

        [Test]
        public void DefensivePactsBringAlliesIntoTheWar()
        {
            var state = new DiplomacyState();
            DiplomacySystem.Accept(state, DiplomacySystem.Propose(state, TreatyType.JointDefence, 1, 2, 0), 0);
            List<int> joined = DiplomacySystem.DeclareWar(state, 0, 1, 1, All);
            CollectionAssert.AreEqual(new[] { 2 }, joined);
            Assert.IsTrue(state.AtWar(0, 1) && state.AtWar(2, 0));
            Assert.IsFalse(state.AtWar(0, 3));
        }

        [Test]
        public void BreakingAPactCostsRespectEverywhere()
        {
            var state = new DiplomacyState();
            DiplomacySystem.Accept(state, DiplomacySystem.Propose(state, TreatyType.NonAggression, 0, 1, 0), 0);
            DiplomacySystem.DeclareWar(state, 0, 1, 1, All);
            Assert.IsTrue(state.Opinion(3, 0) < 0);
            Assert.IsTrue(state.Opinion(1, 0) < -50);
            Assert.AreEqual(0, state.Treaties.Count);
        }

        [Test]
        public void PeaceEndsTheWarAndStartsATruce()
        {
            var state = new DiplomacyState();
            DiplomacySystem.DeclareWar(state, 0, 1, 5, All);
            Assert.AreEqual("The kingdoms are at war.", DiplomacySystem.Obstacle(state, TreatyType.TradeAgreement, 0, 1));
            DiplomacySystem.Accept(state, DiplomacySystem.Propose(state, TreatyType.Peace, 1, 0, 8), 8);
            Assert.IsFalse(state.AtWar(0, 1));
            Assert.AreEqual(8 + DiplomacySystem.TruceDays, state.Between(0, 1).TruceUntilDay);
        }
    }

    public sealed class DynastyTests
    {
        private static DynastyState Court(ulong seed, out DeterministicRandom random)
        {
            random = new DeterministicRandom(seed);
            return DynastySystem.Found(random, "Solhart", new[] { "Lindmar", "Harrowgate", "Weizenfeld" }, 0);
        }

        [Test]
        public void EldestChildInheritsAndChildrenGetARegent()
        {
            DynastyState court = Court(4, out _);
            Person eldest = court.People.FindAll(p => p.FatherId == court.RulerId || p.MotherId == court.RulerId).OrderBy(p => p.BornDay).First();
            var news = new List<string>();
            DynastySystem.Die(court, court.Ruler, 1, news);
            Assert.AreEqual(eldest.Id, court.RulerId);
            Assert.AreEqual(eldest.AgeAt(1) < DynastySystem.Adult, court.RegentId != Person.None);
            Assert.Greater(news.Count, 0);
        }

        [Test]
        public void WithoutHeirsTheStrongestHouseTakesTheCrown()
        {
            DynastyState court = Court(9, out _);
            var news = new List<string>();
            foreach (Person heir in DynastySystem.Heirs(court, 1)) DynastySystem.Die(court, heir, 1, news);
            int strongest = court.Houses.Where(h => h.Id != court.RoyalHouseId).OrderByDescending(h => h.Power).First().Id;
            DynastySystem.Die(court, court.Ruler, 2, news);
            Assert.AreEqual(strongest, court.RoyalHouseId);
            Assert.AreEqual(25, court.Legitimacy);
            Assert.AreEqual(strongest, court.Ruler.HouseId);
        }

        [Test]
        public void DynastiesLiveForGenerations()
        {
            int kept = 0;
            for (ulong seed = 1; seed <= 10; seed += 1)
            {
                DynastyState court = Court(seed, out DeterministicRandom random);
                int first = court.RulerId;
                for (int day = 1; day <= 60 * DynastySystem.DaysPerYear; day += 1) DynastySystem.Daily(court, random, day, 60, 1);
                Assert.IsTrue(court.Ruler != null && court.Ruler.Alive);
                Assert.IsTrue(court.RulerId != first);
                foreach (Person person in court.People) Assert.IsFalse(person.Alive && person.AgeAt(60 * DynastySystem.DaysPerYear) > 110);
                if (court.RoyalHouseId == 0) kept += 1;
            }
            Assert.Greater(kept, 3);
        }

        [Test]
        public void AppointmentsMoveLoyalty()
        {
            DynastyState court = Court(2, out _);
            NobleHouse house = court.Houses[3];
            Person noble = court.People.Find(p => p.HouseId == house.Id);
            int before = house.Loyalty;
            DynastySystem.Appoint(court, Seat.Marshal, noble, 0);
            Assert.AreEqual(noble.Id, court.Council[(int)Seat.Marshal]);
            Assert.AreEqual(noble.War, DynastySystem.Skill(court, Seat.Marshal));
            Assert.Greater(house.Loyalty, before);
        }
    }

    public sealed class WorldTests
    {
        private static WorldSimulation Campaign(ulong seed, bool ai = true)
        {
            var world = WorldSimulation.NewCampaign(seed, TestWorld.Catalog, _ => new TestTerrain(), new Point(0, 0));
            if (ai) _ = new KingdomAi(world);
            return world;
        }

        private static void Prepare(WorldSimulation world, int realm)
        {
            KingdomState kingdom = world.State.Find(realm).Kingdom;
            TestWorld.Add(kingdom, "barracks", 0, 30);
            kingdom.Gold = 500;
            for (int i = 0; i < 40; i += 1) kingdom.Citizens.Add(new Citizen(kingdom.TakeId()));
            Building store = kingdom.Buildings.Find(b => b.IsWarehouse);
            kingdom.Produced[(int)ResourceType.Tools] += store.Store.Add(ResourceType.Tools, 60);
            kingdom.Produced[(int)ResourceType.Bread] += store.Store.Add(ResourceType.Bread, 200);
        }

        [Test]
        public void MapTerrainKnowsWaterBridgesAndLandmarks()
        {
            // 4 x 4 cells of 10 m: a trench of -3 m in the middle column.
            var heights = new float[25];
            for (int j = 0; j < 5; j += 1) heights[j * 5 + 2] = -3;
            var map = new MapTerrain(heights, 4, 40, -1);
            Assert.AreEqual(-1.5, map.GroundAt(-5, 3), 1e-6);
            Assert.IsTrue(map.IsWater(0, 0));
            Assert.IsFalse(map.IsWater(-15, 0));
            map.Bridges.Add(new GroundRect(0, 5, 24, 4, 0));
            Assert.IsFalse(map.IsWater(0, 5));
            Assert.AreEqual(1.6, map.HeightAt(0, 5), 1e-6);
            Assert.IsTrue(map.IsWater(0, 9));
            map.Landmarks.Add(new GroundRect(-14, -10, 10, 2, System.Math.PI / 2));
            Assert.IsTrue(map.IsBlocked(-14, -6));
            Assert.IsFalse(map.IsBlocked(-10, -10));
            map.Squares.Add((new Point(-16, 12), 3));
            Assert.IsTrue(map.IsReserved(-15, 12) && !map.IsBlocked(-15, 12) && !map.IsReserved(-12, 12));
        }

        [Test]
        public void RegionsAreConnected()
        {
            Assert.AreEqual(30, Eldoria.TravelHours(RegionId.Aurenhold, RegionId.Varkhen));
            Assert.AreEqual(58, Eldoria.TravelHours(RegionId.Aurenhold, RegionId.Drakhmar));
            Assert.IsFalse(Eldoria.AreNeighbours(RegionId.Thalmor, RegionId.Drakhmar));
        }

        [Test]
        public void RecruitingTakesPeopleGoldAndTools()
        {
            WorldSimulation world = Campaign(1, false);
            Assert.AreEqual(RecruitResult.NoBarracks, world.Recruit(0, "infantry", out _));
            Prepare(world, 0);
            KingdomState kingdom = world.State.Realms[0].Kingdom;
            int people = kingdom.Citizens.Count;
            Assert.AreEqual(RecruitResult.Recruited, world.Recruit(0, "infantry", out Company company));
            Assert.AreEqual(people - 12, kingdom.Citizens.Count);
            Assert.AreEqual(488, kingdom.Gold);
            Assert.AreEqual(65, kingdom.Stored(ResourceType.Tools));
            Assert.AreEqual(1, world.CompaniesIn(RegionId.Aurenhold).Count);
            Assert.IsTrue(company.Morale > 70);
        }

        [Test]
        public void AnUndefendedKingdomIsSubdued()
        {
            WorldSimulation world = Campaign(2, false);
            Prepare(world, 0);
            world.Recruit(0, "infantry", out Company company);
            world.DeclareWar(0, 1);
            Assert.IsTrue(world.March(company, RegionId.Varkhen));
            world.RunHours(29);
            Assert.AreEqual(0, world.CompaniesIn(RegionId.Varkhen).Count);
            world.RunHours(1 + WorldSimulation.HoursToConquer);
            Realm loser = world.State.Realms[1];
            Assert.AreEqual(0, loser.OverlordId);
            Assert.IsFalse(world.State.Diplomacy.AtWar(0, 1));
            Assert.IsTrue(world.State.Diplomacy.Find(TreatyType.Tribute, 0, 1) != null);
        }

        [Test]
        public void AiKingdomsGrowAndFeedTheirPeople()
        {
            WorldSimulation world = Campaign(5);
            world.RunHours(24 * 40);
            foreach (Realm realm in world.State.Realms.Skip(1))
            {
                Assert.Greater(realm.Kingdom.Citizens.Count, 15);
                Assert.Greater(realm.Kingdom.Buildings.Count, 8);
                Assert.Greater((int)realm.Kingdom.Produced[(int)ResourceType.Bread], 300);
            }
            Assert.Greater(world.State.Diplomacy.Treaties.Count, 0);
        }

        [Test]
        public void AiArmsAndCharacterDecidesOverWar()
        {
            int wars = 0;
            int peacefulStarts = 0;
            for (ulong seed = 1; seed <= 4; seed += 1)
            {
                WorldSimulation world = Campaign(seed);
                world.RunHours(24 * 90);
                Assert.Greater(world.State.Army.Count, 3);
                foreach (WorldNews item in world.State.News)
                {
                    if (!item.Text.Contains("declares war")) continue;
                    wars += 1;
                    if (world.State.Find(item.RealmId).Region == RegionId.Eldraeth) peacefulStarts += 1;
                }
            }
            Assert.Greater(wars, 0);
            Assert.LessOrEqual(peacefulStarts, wars / 3);
        }

        [Test]
        public void LoadedCampaignContinuesExactly()
        {
            WorldSimulation original = Campaign(8);
            Prepare(original, 0);
            original.Recruit(0, "cavalry", out Company horse);
            original.Recruit(0, "archers", out _);
            original.DeclareWar(0, 1);
            original.March(horse, RegionId.Varkhen);
            original.RunHours(24 * 20 + 7);
            byte[] save = WorldSave.Write(original.State);
            var loaded = new WorldSimulation(WorldSave.Read(save, TestWorld.Catalog), TestWorld.Catalog, _ => new TestTerrain());
            _ = new KingdomAi(loaded);
            CollectionAssert.AreEqual(save, WorldSave.Write(loaded.State));
            original.RunHours(24 * 15);
            loaded.RunHours(24 * 15);
            CollectionAssert.AreEqual(WorldSave.Write(original.State), WorldSave.Write(loaded.State));
        }
    }
}
