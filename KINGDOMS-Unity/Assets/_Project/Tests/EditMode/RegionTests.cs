using System;
using System.Collections.Generic;
using Kingdoms.AI;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.World;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    /// <summary>The lands of the other kingdoms: room to build, roads that lead somewhere, water where it belongs.</summary>
    public sealed class RegionTests
    {
        private static readonly RegionId[] Lands = { RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar };

        private static ITerrain Land(RegionId region)
        {
            return region == RegionId.Aurenhold || region == RegionId.Nocthara ? new OpenTerrain(region) : (ITerrain)new RegionTerrain(region);
        }

        private static KingdomState RichTown(RegionId region, out ITerrain terrain)
        {
            terrain = Land(region);
            KingdomState kingdom = Kingdoms.Kingdom.KingdomSimulation.Found(region.ToString(), 3, TestWorld.Catalog, terrain).State;
            return kingdom;
        }

        [Test]
        public void EveryLandHasRoomForAWholeTown()
        {
            foreach (RegionId region in Lands)
            {
                KingdomState kingdom = RichTown(region, out ITerrain terrain);
                foreach (Building building in kingdom.Buildings)
                {
                    Assert.IsFalse(terrain.IsWater(building.X, building.Z));
                    Assert.IsFalse(terrain.IsBlocked(building.X, building.Z));
                }
                var others = new KingdomState("Survey", 1);
                foreach (Building first in kingdom.Buildings) others.Buildings.Add(first);
                foreach (BuildingDefinition definition in TestWorld.Catalog.All)
                {
                    if (!definition.Buildable) continue;
                    for (int copy = 0; copy < 2; copy += 1)
                    {
                        Assert.IsTrue(FindSite(others, terrain, definition, out double x, out double z), $"{region}: no place for {definition.Id}");
                        var site = new Building(1000 + others.Buildings.Count, definition, x, z, false);
                        others.Buildings.Add(site);
                        Assert.Less(Math.Sqrt(x * x + z * z), 75, $"{region}: {definition.Id} stands far away");
                    }
                }
            }
        }

        // Placement without the bill.
        private static bool FindSite(KingdomState kingdom, ITerrain terrain, BuildingDefinition definition, out double x, out double z)
        {
            for (double radius = 12; radius < terrain.HalfSize; radius += 4)
            {
                int steps = (int)radius;
                for (int i = 0; i < steps; i += 1)
                {
                    double angle = i * Math.PI * 2 / steps;
                    x = Math.Round(Math.Sin(angle) * radius);
                    z = Math.Round(Math.Cos(angle) * radius);
                    PlacementResult result = ConstructionSystem.CanPlace(kingdom, terrain, definition, x, z, false);
                    if (result == PlacementResult.Allowed || result == PlacementResult.TooExpensive) return true;
                }
            }
            x = 0;
            z = 0;
            return false;
        }

        [Test]
        public void TheRoadLeadsFromTheSeatToTheTown()
        {
            foreach (RegionId region in Lands)
            {
                var terrain = new RegionTerrain(region);
                var paths = new PathGrid(terrain);
                var gate = new Point(RegionTerrain.SeatX, RegionTerrain.SeatZ + RegionTerrain.SeatHalfZ + 3);
                Assert.IsTrue(paths.IsWalkable(gate), $"{region}: the gate is blocked");
                List<Point> way = paths.Find(gate, new Point(12, 12));
                Assert.IsTrue(way != null && way.Count > 0, $"{region}: no way to the town");
                Assert.IsTrue(terrain.IsBlocked(RegionTerrain.SeatX, RegionTerrain.SeatZ));
                Assert.IsTrue(ConstructionBlocked(terrain, gate), $"{region}: the road can be built over");
            }
        }

        private static bool ConstructionBlocked(ITerrain terrain, Point place)
        {
            var empty = new KingdomState("Survey", 1);
            return ConstructionSystem.CanPlace(empty, terrain, TestWorld.Catalog.Get("cottage"), place.X, place.Z, false) == PlacementResult.Blocked;
        }

        [Test]
        public void WaterLiesWhereTheRegionMeansIt()
        {
            foreach (RegionId region in Lands)
            {
                var terrain = new RegionTerrain(region);
                int wet = 0;
                for (int x = -98; x <= 98; x += 4)
                {
                    for (int z = -98; z <= 98; z += 4)
                    {
                        double height = terrain.HeightAt(x, z);
                        Assert.IsFalse(double.IsNaN(height) || Math.Abs(height) > 150);
                        Assert.AreEqual(height, new RegionTerrain(region).HeightAt(x, z));
                        if (terrain.IsWater(x, z)) wet += 1;
                    }
                }
                if (region == RegionId.Varkhen) Assert.AreEqual(0, wet);
                else Assert.Greater(wet, 40);
            }
            Assert.IsTrue(new RegionTerrain(RegionId.Thalmor).IsWater(96, 0));
            Assert.IsFalse(new RegionTerrain(RegionId.Thalmor).IsWater(-90, 0));
        }

        [Test]
        public void ThePlayerCanRuleAnyLand()
        {
            foreach (RegionId region in Lands)
            {
                var start = new Point(4, 6);
                WorldSimulation world = WorldSimulation.NewCampaign(11, TestWorld.Catalog, Land, start, region);
                Assert.AreEqual(region, world.State.Realms[0].Region);
                Assert.AreEqual(5, world.State.Realms.Count);
                Assert.AreEqual(0, (int)world.State.Realms[0].Kingdom.Buildings[0].X);
                Building aurenhold = world.State.Realms.Find(r => r.Region == RegionId.Aurenhold).Kingdom.Buildings[0];
                Assert.AreEqual(start.X, aurenhold.X);
                Assert.AreEqual(start.Z, aurenhold.Z);
            }
        }

        [Test]
        public void RulersOfTheOtherLandsProsperOnTheirOwnGround()
        {
            WorldSimulation world = WorldSimulation.NewCampaign(5, TestWorld.Catalog, Land, new Point(0, 0));
            _ = new KingdomAi(world);
            world.RunHours(24 * 40);
            foreach (Realm realm in world.State.Realms)
            {
                if (realm.Id == 0) continue;
                Assert.Greater(realm.Kingdom.Citizens.Count, 15, realm.Name);
                Assert.Greater(realm.Kingdom.Buildings.Count, 8, realm.Name);
                Assert.Greater((int)realm.Kingdom.Produced[(int)ResourceType.Bread], 300, realm.Name);
            }
        }
    }
}
