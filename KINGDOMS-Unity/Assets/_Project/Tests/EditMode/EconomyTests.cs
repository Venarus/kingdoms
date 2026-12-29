using System;
using Kingdoms.Core;
using Kingdoms.Economy;
using Kingdoms.Kingdom;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    public sealed class EconomyTests
    {
        [Test]
        public void StockRespectsCapacityAndGoldNeedsNoSpace()
        {
            var stock = new ResourceStock(10);
            Assert.AreEqual(7, stock.Add(ResourceType.Wood, 7));
            Assert.AreEqual(3, stock.Add(ResourceType.Stone, 5));
            Assert.AreEqual(0, stock.Free);
            Assert.AreEqual(500, stock.Add(ResourceType.Gold, 500));
            Assert.AreEqual(7, stock.Take(ResourceType.Wood, 20));
            Assert.AreEqual(3, stock.Used);
            Assert.Throws<ArgumentOutOfRangeException>(() => stock.Add(ResourceType.Wood, -1));
        }

        [Test]
        public void PayingIsAllOrNothing()
        {
            var stock = new ResourceStock(50);
            stock.Add(ResourceType.Wood, 10);
            stock.Add(ResourceType.Stone, 1);
            var cost = new[] { new ResourceAmount(ResourceType.Wood, 5), new ResourceAmount(ResourceType.Stone, 2) };
            Assert.IsFalse(stock.TryPay(cost));
            Assert.AreEqual(10, stock[ResourceType.Wood]);
            stock.Add(ResourceType.Stone, 1);
            Assert.IsTrue(stock.TryPay(cost));
            Assert.AreEqual(5, stock[ResourceType.Wood]);
        }

        [Test]
        public void MillNeedsWheatAndWorkers()
        {
            var state = new KingdomState("Test", 1);
            Building mill = TestWorld.Add(state, "mill", 0, 0);
            TestWorld.Staff(state, mill, 2);
            ProductionSystem.Step(state);
            Assert.AreEqual(0, mill.BatchProgress);
            mill.Input.Add(ResourceType.Wheat, 3);
            ProductionSystem.Step(state);
            ProductionSystem.Step(state);
            Assert.AreEqual(2, mill.Output[ResourceType.Flour]);
            Assert.AreEqual(1, mill.Input[ResourceType.Wheat]);
            for (int i = 0; i < 10; i += 1) ProductionSystem.Step(state);
            Assert.AreEqual(2, mill.Output[ResourceType.Flour]);
        }

        [Test]
        public void FullWorkshopStops()
        {
            var state = new KingdomState("Test", 1);
            Building farm = TestWorld.Add(state, "wheat_farm", 0, 0);
            TestWorld.Staff(state, farm, 4);
            for (int i = 0; i < 200; i += 1) ProductionSystem.Step(state);
            Assert.AreEqual(Building.BufferCapacity, farm.Output[ResourceType.Wheat]);
        }

        [Test]
        public void CarrierNeedsTimeForTheRoad()
        {
            var state = new KingdomState("Test", 1);
            Building warehouse = TestWorld.Add(state, "warehouse", 0, 0);
            Building farm = TestWorld.Add(state, "wheat_farm", 90, 0);
            TestWorld.Staff(state, warehouse, 1);
            farm.Output.Add(ResourceType.Wheat, 6);
            LogisticsSystem.Step(state);
            Assert.AreEqual(1, state.Shipments.Count);
            Assert.AreEqual(2, state.Shipments[0].HoursLeft);
            Assert.AreEqual(0, warehouse.Store[ResourceType.Wheat]);
            LogisticsSystem.Step(state);
            LogisticsSystem.Step(state);
            Assert.AreEqual(6, warehouse.Store[ResourceType.Wheat]);
        }

        [Test]
        public void ShipmentToADestroyedWorkshopReturnsToTheWarehouse()
        {
            var state = new KingdomState("Test", 1);
            Building warehouse = TestWorld.Add(state, "warehouse", 0, 0);
            Building mill = TestWorld.Add(state, "mill", 30, 0);
            TestWorld.Staff(state, warehouse, 1);
            warehouse.Store.Add(ResourceType.Wheat, 4);
            LogisticsSystem.Step(state);
            Assert.AreEqual(0, warehouse.Store[ResourceType.Wheat]);
            state.Buildings.Remove(mill);
            LogisticsSystem.Step(state);
            Assert.AreEqual(4, warehouse.Store[ResourceType.Wheat]);
        }

        [Test]
        public void BreadChainRunsFromFieldToTable()
        {
            KingdomSimulation simulation = TestWorld.Found();
            TestWorld.Add(simulation.State, "wheat_farm", 20, 0);
            TestWorld.Add(simulation.State, "mill", 35, 0);
            TestWorld.Add(simulation.State, "bakery", 50, 0);
            TestWorld.Add(simulation.State, "townhouse", 20, 20);
            simulation.RunDays(12);
            Assert.Greater((int)simulation.State.Produced[(int)ResourceType.Wheat], 0);
            Assert.Greater((int)simulation.State.Produced[(int)ResourceType.Flour], 0);
            Assert.Greater((int)simulation.State.Produced[(int)ResourceType.Bread], 100);
        }

        [Test]
        public void IronChainMakesTools()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            int before = state.Total(ResourceType.Tools);
            foreach (string id in new[] { "iron_mine", "smelter", "blacksmith" })
            {
                Building building = TestWorld.Add(state, id, 20 + state.Buildings.Count * 12, 0);
                TestWorld.Staff(state, building, building.Definition.Jobs);
            }
            simulation.RunDays(5);
            Assert.Greater(state.Total(ResourceType.Tools), before);
        }

        [Test]
        public void MerchantsHaveLimitedRoomAndTakeGold()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            Assert.AreEqual(0, MarketSystem.Buy(state, ResourceType.Bread, 10));
            state.TradeCapacity = 15;
            Assert.AreEqual(12, MarketSystem.Buy(state, ResourceType.Bread, 12));
            Assert.AreEqual(26, state.Gold);
            Assert.AreEqual(3, MarketSystem.Sell(state, ResourceType.Wood, 50));
            Assert.AreEqual(29, state.Gold);
            Assert.AreEqual(0, state.TradeCapacity);
        }

        [Test]
        public void NoGoodsAppearOrVanish()
        {
            KingdomSimulation simulation = TestWorld.Found();
            KingdomState state = simulation.State;
            foreach (string id in new[] { "wheat_farm", "mill", "bakery", "woodcutter", "townhouse" })
            {
                TestWorld.Add(state, id, 20 + state.Buildings.Count * 10, 20);
            }
            simulation.Place("quarry", 0, 40);
            for (int day = 0; day < 40; day += 1)
            {
                simulation.RunDays(1);
                if (day == 20) Construction.ConstructionSystem.Damage(state, state.Buildings[4], 9999);
                foreach (ResourceType type in TestWorld.AllGoods())
                {
                    long expected = state.Produced[(int)type] - state.Consumed[(int)type] - state.Lost[(int)type];
                    Assert.AreEqual(expected, (long)state.Total(type));
                }
            }
        }
    }
}
