using System;
using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Military;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    public sealed class MilitaryTests
    {
        private sealed class Wall : ISiegeTargets
        {
            public double Health = 100;

            public bool TryGet(int id, out Point position, out double radius, out int ownerId)
            {
                position = new Point(40, 0);
                radius = 4;
                ownerId = 1;
                return Health > 0;
            }

            public void Damage(int id, double amount) => Health -= amount;

            public bool TryNearest(Point from, double range, int ownerId, out int id)
            {
                id = 77;
                return Health > 0 && from.DistanceTo(new Point(40, 0)) - 4 < range;
            }
        }

        private static readonly Wall Target = new Wall();

        private static BattleSystem Battle(PathGrid paths = null, ISiegeTargets targets = null)
        {
            var terrain = new TestTerrain();
            return new BattleSystem(terrain, paths ?? new PathGrid(terrain), targets ?? Target, (a, b) => a != b);
        }

        private static Company Unit(int id, int owner, string type, double x, double z)
        {
            return new Company(id, owner, AurenholdUnits.Get(type), new Point(x, z));
        }

        private static void Run(BattleSystem battle, List<Company> units, double seconds)
        {
            for (int i = 0; i < seconds * 10; i += 1) battle.Step(units, 0.1);
        }

        [Test]
        public void PathsAvoidWaterAndBuildings()
        {
            var grid = new PathGrid(new TestTerrain());
            Assert.IsFalse(grid.IsWalkable(new Point(90, 0)));
            grid.Block(0, 0, 10, 60);
            List<Point> path = grid.Find(new Point(-20, 0), new Point(20, 0));
            Assert.Greater(path.Count, 1);
            Point last = new Point(-20, 0);
            foreach (Point corner in path)
            {
                for (int i = 0; i <= 20; i += 1) Assert.IsTrue(grid.IsWalkable(new Point(last.X + (corner.X - last.X) * i / 20, last.Z + (corner.Z - last.Z) * i / 20)));
                last = corner;
            }
            Assert.AreEqual(20, last.X, 1e-9);
            grid.Unblock(0, 0, 10, 60);
            Assert.AreEqual(1, grid.Find(new Point(-20, 0), new Point(20, 0)).Count);
        }

        [Test]
        public void CompaniesMarchToTheirGoal()
        {
            BattleSystem battle = Battle();
            Company company = Unit(1, 0, "infantry", 0, 0);
            battle.OrderMove(company, new Point(30, 20));
            var units = new List<Company> { company };
            Run(battle, units, 10);
            Assert.AreEqual(company.Definition.Speed * 10, company.Position.DistanceTo(new Point(0, 0)), 0.5);
            Run(battle, units, 10);
            Assert.AreEqual(0, company.Position.DistanceTo(new Point(30, 20)), 1e-6);
            Assert.AreEqual(OrderType.None, company.Order);
        }

        [Test]
        public void GroupsArriveSideBySide()
        {
            BattleSystem battle = Battle();
            var units = new List<Company>();
            for (int i = 0; i < 5; i += 1) units.Add(Unit(i, 0, "infantry", i * 2, 0));
            battle.OrderGroupMove(units, new Point(0, 40), false);
            Run(battle, units, 40);
            for (int i = 0; i < 5; i += 1)
            {
                for (int k = i + 1; k < 5; k += 1) Assert.IsTrue(units[i].Position.DistanceTo(units[k].Position) > 6);
            }
        }

        [Test]
        public void FormationsPlaceEverySoldierOnce()
        {
            foreach (Formation formation in Enum.GetValues(typeof(Formation)))
            {
                Point[] slots = Formations.Slots(formation, 11, false);
                Assert.AreEqual(11, slots.Length);
                for (int i = 0; i < slots.Length; i += 1)
                {
                    for (int k = i + 1; k < slots.Length; k += 1) Assert.IsTrue(slots[i].DistanceTo(slots[k]) > 0.5);
                }
            }
        }

        [Test]
        public void ShieldWallStopsArrowsAndHeavyTroopsBeatLightOnes()
        {
            BattleSystem battle = Battle();
            Company archers = Unit(1, 0, "archers", 0, 0);
            Company line = Unit(2, 1, "infantry", 0, 30);
            line.Facing = Math.PI;
            double open = battle.DamagePerSecond(archers, line);
            line.Formation = Formation.ShieldWall;
            Assert.IsTrue(battle.DamagePerSecond(archers, line) < open * 0.55);

            var units = new List<Company> { Unit(3, 0, "heavy_infantry", 0, 0), Unit(4, 1, "infantry", 0, 6) };
            Run(battle, units, 60);
            Assert.IsTrue(units.Exists(c => c.Id == 3 && !c.Routing));
            Assert.IsFalse(units.Exists(c => c.Id == 4 && !c.Routing));
        }

        [Test]
        public void SpearsStopAChargeThatBreaksInfantry()
        {
            BattleSystem battle = Battle();
            int Losses(string defender)
            {
                Company horse = Unit(1, 0, "cavalry", 0, 0);
                Company foot = Unit(2, 1, defender, 0, 40);
                foot.Facing = Math.PI;
                battle.OrderAttack(horse, foot);
                var units = new List<Company> { horse, foot };
                Run(battle, units, 9);
                return foot.Definition.Soldiers - foot.Soldiers;
            }

            Assert.Greater(Losses("infantry"), Losses("spearmen") + 1);
        }

        [Test]
        public void AttacksFromBehindCountMore()
        {
            Company target = Unit(1, 1, "infantry", 0, 0);
            Assert.AreEqual(1, BattleSystem.FlankFactor(Unit(2, 0, "infantry", 0, 5), target), 0);
            Assert.AreEqual(1.25, BattleSystem.FlankFactor(Unit(2, 0, "infantry", 5, 0), target), 0);
            Assert.AreEqual(1.6, BattleSystem.FlankFactor(Unit(2, 0, "infantry", 0, -5), target), 0);
        }

        [Test]
        public void HighGroundHelpsTheAttacker()
        {
            BattleSystem battle = Battle();
            Company high = Unit(1, 0, "archers", 0, -66);
            Company low = Unit(2, 1, "archers", 0, -40);
            low.Facing = Math.PI;
            Assert.IsTrue(battle.DamagePerSecond(high, low) > battle.DamagePerSecond(low, high) * 1.2);
        }

        [Test]
        public void BrokenTroopsRunAndRallyWhenSafe()
        {
            BattleSystem battle = Battle();
            Company company = Unit(1, 0, "infantry", 0, 0);
            company.Morale = 5;
            company.Routing = true;
            Company enemy = Unit(2, 1, "infantry", 0, 12);
            enemy.Holding = true;
            var units = new List<Company> { company, enemy };
            Run(battle, units, 10);
            Assert.IsTrue(company.Position.DistanceTo(enemy.Position) > 30);
            Run(battle, units, 50);
            Assert.IsFalse(company.Routing);
        }

        [Test]
        public void RamsBreakWallsMuchFasterThanSwords()
        {
            var wall = new Wall();
            BattleSystem battle = Battle(null, wall);
            Company ram = Unit(1, 0, "ram", 30, 0);
            battle.OrderSiege(ram, 77);
            Run(battle, new List<Company> { ram }, 8);
            Assert.IsTrue(wall.Health < 0);
            wall.Health = 100;
            Company swords = Unit(2, 0, "infantry", 30, 0);
            battle.OrderSiege(swords, 77);
            Run(battle, new List<Company> { swords }, 8);
            Assert.IsTrue(wall.Health > 60);
        }
    }
}
