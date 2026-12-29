using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Kingdom;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    public sealed class ConstructionTests
    {
        [Test]
        public void PlacementChecksMapWaterSlopeAndNeighbours()
        {
            KingdomSimulation simulation = TestWorld.Found();
            Assert.AreEqual(PlacementResult.OutsideMap, simulation.Place("cottage", 99, 0));
            Assert.AreEqual(PlacementResult.InWater, simulation.Place("cottage", 82, 0));
            Assert.AreEqual(PlacementResult.TooSteep, simulation.Place("cottage", 0, -75));
            Assert.AreEqual(PlacementResult.Blocked, simulation.Place("cottage", 3, 2));
            Assert.AreEqual(PlacementResult.Allowed, simulation.Place("cottage", 30, 30));
        }

        [Test]
        public void TurningABuildingSwapsItsFootprint()
        {
            KingdomSimulation simulation = TestWorld.Found();
            // Warehouse 13 x 9 at the origin, wheat farm 13 x 9 beside it.
            Assert.AreEqual(PlacementResult.Blocked, simulation.Place("wheat_farm", 12.5, 0));
            Assert.AreEqual(PlacementResult.Allowed, simulation.Place("wheat_farm", 12.5, 0, true));
        }

        [Test]
        public void BuildingCostsAreRefusedOrPaidInFull()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            Assert.AreEqual(PlacementResult.Allowed, simulation.Place("mill", 30, 0));
            Assert.AreEqual(144, state.Stored(ResourceType.Wood));
            Assert.AreEqual(86, state.Stored(ResourceType.Stone));
            state.TakeStored(ResourceType.Stone, 80);
            int wood = state.Stored(ResourceType.Wood);
            Assert.AreEqual(PlacementResult.TooExpensive, simulation.Place("mill", 30, 30));
            Assert.AreEqual(wood, state.Stored(ResourceType.Wood));
        }

        [Test]
        public void SitesNeedBuildersAndWorkingHours()
        {
            KingdomSimulation simulation = TestWorld.Found();
            simulation.Place("cottage", 30, 30);
            Building site = simulation.State.Buildings[3];
            simulation.Step();
            Assert.AreEqual(0, site.BuildProgress);
            simulation.Step();
            Assert.AreEqual(4, site.BuildProgress);
            Assert.AreEqual(BuildingPhase.UnderConstruction, site.Phase);
            simulation.RunDays(1);
            Assert.AreEqual(BuildingPhase.Active, site.Phase);
            Assert.AreEqual(site.Definition.MaxHealth, site.Health);
        }

        [Test]
        public void CottageBecomesTownhouse()
        {
            KingdomSimulation simulation = TestWorld.Found();
            Building cottage = simulation.State.Buildings[1];
            Assert.IsTrue(ConstructionSystem.StartUpgrade(simulation.State, simulation.Catalog, cottage));
            Assert.IsFalse(ConstructionSystem.StartUpgrade(simulation.State, simulation.Catalog, cottage));
            simulation.RunDays(3);
            Assert.AreEqual("townhouse", cottage.Definition.Id);
            Assert.AreEqual(180, cottage.Health);
            Assert.AreEqual(6, simulation.State.Stored(ResourceType.Tools));
        }

        [Test]
        public void DamageIsRepairedWithWood()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            Building cottage = state.Buildings[1];
            Assert.IsFalse(ConstructionSystem.Damage(state, cottage, 60));
            cottage.RepairOrdered = true;
            simulation.RunDays(3);
            Assert.AreEqual(100, cottage.Health);
            Assert.IsFalse(cottage.RepairOrdered);
            Assert.AreEqual(158, state.Stored(ResourceType.Wood));
        }

        [Test]
        public void DestructionMakesPeopleHomeless()
        {
            KingdomSimulation simulation = TestWorld.Found();
            simulation.Step();
            KingdomState state = simulation.State;
            Building cottage = state.Buildings[1];
            Assert.IsTrue(ConstructionSystem.Damage(state, cottage, 500));
            Assert.IsFalse(state.Buildings.Contains(cottage));
            Assert.AreEqual(4, state.Citizens.FindAll(c => c.HomeId == Citizen.None).Count);
        }
    }
}
