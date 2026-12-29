using Kingdoms.Core;
using Kingdoms.Kingdom;
using Kingdoms.Population;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    public sealed class PopulationTests
    {
        [Test]
        public void DailyRoutineHasTenWorkingHours()
        {
            int working = 0;
            for (int hour = 0; hour < 24; hour += 1)
            {
                if (PopulationSystem.IsWorkHour(hour)) working += 1;
            }
            Assert.AreEqual(10, working);
            Assert.AreEqual(Activity.Sleeping, PopulationSystem.ActivityAt(2));
            Assert.AreEqual(Activity.Travelling, PopulationSystem.ActivityAt(6));
            Assert.AreEqual(Activity.Resting, PopulationSystem.ActivityAt(20));
        }

        [Test]
        public void HomesAndJobsAreNeverOverfilled()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            for (int i = 0; i < 12; i += 1) state.Citizens.Add(new Citizen(state.TakeId()));
            TestWorld.Add(state, "wheat_farm", 30, 0);
            simulation.Step();
            foreach (Building building in state.Buildings)
            {
                Assert.LessOrEqual(state.Citizens.FindAll(c => c.HomeId == building.Id).Count, building.Definition.Housing);
                Assert.LessOrEqual(state.Citizens.FindAll(c => c.WorkplaceId == building.Id).Count, building.Definition.Jobs);
            }
            Assert.AreEqual(12, state.Citizens.FindAll(c => c.HomeId == Citizen.None).Count);
        }

        [Test]
        public void SomeCitizensStayFreeForBuilding()
        {
            KingdomSimulation simulation = TestWorld.Found();
            for (int i = 0; i < 5; i += 1) TestWorld.Add(simulation.State, "wheat_farm", 30, i * 12);
            simulation.Step();
            Assert.AreEqual(2, simulation.State.Citizens.FindAll(c => c.WorkplaceId == Citizen.None).Count);
        }

        [Test]
        public void HungryCitizensLeaveAndFedOnesStay()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            state.TakeStored(ResourceType.Bread, 1000);
            simulation.RunDays(3);
            Assert.AreEqual(8, state.Citizens.Count);
            Assert.Greater(state.Citizens[0].Hunger, 0);
            simulation.RunDays(4);
            Assert.AreEqual(0, state.Citizens.Count);
        }

        [Test]
        public void PeopleArriveWhenThereAreHomesAndFood()
        {
            KingdomSimulation simulation = TestWorld.Found();
            TestWorld.Add(simulation.State, "townhouse", 20, 20);
            simulation.RunDays(4);
            Assert.Greater(simulation.State.Citizens.Count, 8);
            Assert.LessOrEqual(simulation.State.Citizens.Count, 16);
        }

        [Test]
        public void TaxesBringGoldAndCostHappiness()
        {
            KingdomSimulation low = TestWorld.Found();
            KingdomSimulation high = TestWorld.Found();
            low.State.TaxRate = 0;
            high.State.TaxRate = 3;
            low.RunDays(5);
            high.RunDays(5);
            Assert.AreEqual(50, low.State.Gold);
            Assert.AreEqual(50 + 5 * 3 * 8, high.State.Gold);
            Assert.Greater(PopulationSystem.AverageHappiness(low.State), PopulationSystem.AverageHappiness(high.State));
        }
    }
}
