using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Military
{
    /// <summary>Movement, combat, morale and rout of all companies. Runs in fixed steps of a fraction of a second.</summary>
    public sealed class BattleSystem
    {
        public const double SightRange = 28;
        public const double RoutMorale = 15;
        public const double RallyMorale = 45;

        private readonly ITerrain terrain;
        private readonly PathGrid paths;
        private readonly ISiegeTargets buildings;
        private readonly Func<int, int, bool> hostile;

        public BattleSystem(ITerrain terrain, PathGrid paths, ISiegeTargets buildings, Func<int, int, bool> hostile)
        {
            this.terrain = terrain;
            this.paths = paths;
            this.buildings = buildings;
            this.hostile = hostile;
        }

        public void OrderMove(Company company, Point goal, bool attackOnTheWay = false)
        {
            if (company.Routing) return;
            company.Order = attackOnTheWay ? OrderType.AttackMove : OrderType.Move;
            company.TargetId = -1;
            SetPath(company, goal);
        }

        public void OrderAttack(Company company, Company target)
        {
            if (company.Routing || !hostile(company.OwnerId, target.OwnerId)) return;
            company.Order = OrderType.Attack;
            company.TargetId = target.Id;
            company.Rethink = 0;
        }

        public void OrderSiege(Company company, int buildingId)
        {
            if (company.Routing || !buildings.TryGet(buildingId, out _, out _, out int owner) || !hostile(company.OwnerId, owner)) return;
            company.Order = OrderType.Siege;
            company.TargetId = buildingId;
            company.Rethink = 0;
        }

        public void OrderRetreat(Company company, Point goal)
        {
            company.Order = OrderType.Retreat;
            company.TargetId = -1;
            SetPath(company, goal);
        }

        public void OrderStop(Company company)
        {
            if (company.Routing) return;
            company.Order = OrderType.None;
            company.TargetId = -1;
            company.Path.Clear();
        }

        /// <summary>Sends a group to one place, side by side instead of on top of each other.</summary>
        public void OrderGroupMove(IReadOnlyList<Company> group, Point goal, bool attackOnTheWay)
        {
            if (group.Count == 0) return;
            double x = 0;
            double z = 0;
            foreach (Company company in group)
            {
                x += company.Position.X / group.Count;
                z += company.Position.Z / group.Count;
            }
            double angle = Math.Atan2(goal.X - x, goal.Z - z);
            const double Gap = 9;
            int files = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(group.Count * 2)));
            for (int i = 0; i < group.Count; i += 1)
            {
                double side = (i % files - (Math.Min(files, group.Count) - 1) / 2.0) * Gap;
                double back = -(i / files) * Gap;
                OrderMove(group[i], new Point(
                    goal.X + side * Math.Cos(angle) + back * Math.Sin(angle),
                    goal.Z - side * Math.Sin(angle) + back * Math.Cos(angle)), attackOnTheWay);
            }
        }

        public void Step(List<Company> companies, double dt)
        {
            var hits = new Dictionary<int, Hit>();
            foreach (Company company in companies)
            {
                bool fought = company.Fighting;
                company.Fighting = false;
                company.Rethink -= dt;
                if (company.Routing)
                {
                    Flee(companies, company, dt);
                    continue;
                }
                if (company.Order == OrderType.Siege) Besiege(company, dt);
                else Fight(companies, company, dt, hits);
                if (!company.Fighting) March(company, dt);
                if (!company.Fighting && !fought) company.Morale = Math.Min(MoraleCap(company), company.Morale + dt * 0.8);
            }
            foreach (Company company in companies)
            {
                if (hits.TryGetValue(company.Id, out Hit hit)) TakeHit(companies, company, hit);
            }
            companies.RemoveAll(c => c.Soldiers <= 0);
        }

        /// <summary>Hungry or badly led troops never recover full courage.</summary>
        public static double MoraleCap(Company company)
        {
            return 40 + company.Supply * 0.6;
        }

        /// <summary>Damage per second of one company against another, before losses are applied.</summary>
        public double DamagePerSecond(Company attacker, Company target)
        {
            FormationEffect own = Formations.Effect(attacker.Formation);
            FormationEffect other = Formations.Effect(target.Formation);
            UnitDefinition unit = attacker.Definition;
            double defence = target.Definition.Defence * other.Defence * (unit.IsRanged ? other.AgainstArrows : 1);
            double value = attacker.Soldiers * unit.Attack * own.Attack * 10 / (10 + defence);
            if (target.Definition.Mounted) value *= unit.AgainstMounted;
            double height = terrain.HeightAt(attacker.Position.X, attacker.Position.Z) - terrain.HeightAt(target.Position.X, target.Position.Z);
            value *= 1 + Math.Max(-0.25, Math.Min(0.25, height * 0.06));
            value *= (0.6 + attacker.Morale * 0.004) * (0.7 + attacker.Supply * 0.003);
            return value * FlankFactor(attacker, target);
        }

        /// <summary>1 from the front, 1.25 from the side, 1.6 from behind.</summary>
        public static double FlankFactor(Company attacker, Company target)
        {
            double direction = Math.Atan2(attacker.Position.X - target.Position.X, attacker.Position.Z - target.Position.Z);
            double angle = Math.Abs(Wrap(direction - target.Facing));
            return angle < 1.05 ? 1 : angle < 2.1 ? 1.25 : 1.6;
        }

        private void Fight(List<Company> companies, Company company, double dt, Dictionary<int, Hit> hits)
        {
            if (company.Order == OrderType.Move || company.Order == OrderType.Retreat) return;
            Company target = ChooseTarget(companies, company);
            if (target == null)
            {
                if (company.Order == OrderType.Attack) OrderStop(company);
                return;
            }
            double distance = company.Position.DistanceTo(target.Position);
            double reach = Reach(company, target);
            if (distance > reach)
            {
                bool chase = company.Order == OrderType.Attack || (company.Formation != Formation.HoldPosition && !company.Definition.IsRanged);
                if (chase) Chase(company, target.Position, reach);
                return;
            }
            company.Fighting = true;
            company.Path.Clear();
            company.Facing = Math.Atan2(target.Position.X - company.Position.X, target.Position.Z - company.Position.Z);
            double damage = DamagePerSecond(company, target) * dt;
            if (company.Definition.ChargeDamage > 0 && company.RunUp > 12)
            {
                // Spears stop a charge from the front.
                bool stopped = target.Definition.AgainstMounted > 1.5 && FlankFactor(company, target) < 1.1;
                damage += company.Soldiers * company.Definition.ChargeDamage * Formations.Effect(company.Formation).Charge * (stopped ? 0.2 : 1);
            }
            company.RunUp = 0;
            hits.TryGetValue(target.Id, out Hit hit);
            hits[target.Id] = new Hit(hit.Damage + damage, Math.Max(hit.Flank, FlankFactor(company, target)));
        }

        private Company ChooseTarget(List<Company> companies, Company company)
        {
            if (company.Order == OrderType.Attack)
            {
                Company ordered = companies.Find(c => c.Id == company.TargetId);
                return ordered != null && ordered.Soldiers > 0 ? ordered : null;
            }
            Company best = null;
            double nearest = company.Definition.IsRanged ? company.Definition.Range : SightRange;
            foreach (Company other in companies)
            {
                if (other.Soldiers <= 0 || !hostile(company.OwnerId, other.OwnerId)) continue;
                double distance = company.Position.DistanceTo(other.Position) * (other.Routing ? 1.5 : 1);
                if (distance >= nearest) continue;
                nearest = distance;
                best = other;
            }
            return best;
        }

        private static double Reach(Company company, Company target)
        {
            return company.Definition.Range + (company.Definition.IsRanged ? 0 : 1.5) + (target.Definition.Mounted ? 0.8 : 0);
        }

        private void Besiege(Company company, double dt)
        {
            if (!buildings.TryGet(company.TargetId, out Point position, out double radius, out int owner) || !hostile(company.OwnerId, owner))
            {
                OrderStop(company);
                return;
            }
            double reach = radius + Math.Max(3, company.Definition.Range);
            if (company.Position.DistanceTo(position) > reach)
            {
                Chase(company, position, reach);
                return;
            }
            company.Fighting = true;
            company.Path.Clear();
            company.Facing = Math.Atan2(position.X - company.Position.X, position.Z - company.Position.Z);
            buildings.Damage(company.TargetId, company.Soldiers * company.Definition.SiegeDamage * dt);
        }

        private void Chase(Company company, Point goal, double reach)
        {
            if (company.Rethink > 0 && company.Path.Count > 0) return;
            company.Rethink = 0.6;
            double distance = company.Position.DistanceTo(goal);
            double t = Math.Max(0, (distance - reach * 0.8) / distance);
            SetPath(company, new Point(company.Position.X + (goal.X - company.Position.X) * t, company.Position.Z + (goal.Z - company.Position.Z) * t));
        }

        private void SetPath(Company company, Point goal)
        {
            company.Destination = goal;
            company.Path.Clear();
            List<Point> found = paths.Find(company.Position, goal);
            if (found != null) company.Path.AddRange(found);
        }

        private void March(Company company, double dt)
        {
            if (company.Path.Count == 0)
            {
                if (company.Order == OrderType.Move || company.Order == OrderType.AttackMove || company.Order == OrderType.Retreat) company.Order = OrderType.None;
                return;
            }
            Point next = company.Path[0];
            double distance = company.Position.DistanceTo(next);
            double dx = distance > 0 ? (next.X - company.Position.X) / distance : 0;
            double dz = distance > 0 ? (next.Z - company.Position.Z) / distance : 0;
            double climb = terrain.HeightAt(company.Position.X + dx, company.Position.Z + dz) - terrain.HeightAt(company.Position.X, company.Position.Z);
            double pace = company.Definition.Speed * Formations.Effect(company.Formation).Speed * (company.Routing || company.Order == OrderType.Retreat ? 1.25 : 1);
            double step = pace / (1 + Math.Max(0, climb) * 1.6) * dt;
            if (step >= distance)
            {
                company.Position = next;
                company.Path.RemoveAt(0);
            }
            else
            {
                company.Position = new Point(company.Position.X + dx * step, company.Position.Z + dz * step);
            }
            if (distance > 0.05)
            {
                double turn = Wrap(Math.Atan2(dx, dz) - company.Facing);
                double limit = 4 * dt;
                company.Facing = Wrap(company.Facing + Math.Max(-limit, Math.Min(limit, turn)));
            }
            company.RunUp += Math.Min(step, distance);
        }

        private void TakeHit(List<Company> companies, Company company, Hit hit)
        {
            int before = company.Soldiers;
            company.Wounds += hit.Damage;
            while (company.Wounds >= company.Definition.Health && company.Soldiers > 0)
            {
                company.Wounds -= company.Definition.Health;
                company.Soldiers -= 1;
            }
            double lost = (before - company.Soldiers) / (double)company.Definition.Soldiers;
            company.Morale -= lost * 75 * hit.Flank + hit.Damage * 0.05;
            if (company.Routing || company.Morale > RoutMorale || company.Soldiers <= 0) return;
            company.Routing = true;
            company.Path.Clear();
            foreach (Company friend in companies)
            {
                if (friend != company && friend.OwnerId == company.OwnerId && friend.Position.DistanceTo(company.Position) < 30) friend.Morale -= 8;
            }
        }

        private void Flee(List<Company> companies, Company company, double dt)
        {
            Company threat = null;
            double nearest = 60;
            foreach (Company other in companies)
            {
                if (!hostile(company.OwnerId, other.OwnerId)) continue;
                double distance = company.Position.DistanceTo(other.Position);
                if (distance >= nearest) continue;
                nearest = distance;
                threat = other;
            }
            if (threat == null)
            {
                company.Morale = Math.Min(MoraleCap(company), company.Morale + dt * 3);
                if (company.Morale < RallyMorale) return;
                company.Routing = false;
                company.Order = OrderType.None;
                return;
            }
            if (company.Path.Count == 0 || company.Rethink <= 0)
            {
                company.Rethink = 1.5;
                double away = Math.Atan2(company.Position.X - threat.Position.X, company.Position.Z - threat.Position.Z);
                double limit = terrain.HalfSize - 3;
                SetPath(company, new Point(
                    Math.Max(-limit, Math.Min(limit, company.Position.X + Math.Sin(away) * 45)),
                    Math.Max(-limit, Math.Min(limit, company.Position.Z + Math.Cos(away) * 45))));
            }
            March(company, dt);
        }

        private static double Wrap(double angle)
        {
            while (angle > Math.PI) angle -= Math.PI * 2;
            while (angle < -Math.PI) angle += Math.PI * 2;
            return angle;
        }

        private readonly struct Hit
        {
            public readonly double Damage;
            public readonly double Flank;

            public Hit(double damage, double flank)
            {
                Damage = damage;
                Flank = flank;
            }
        }
    }
}
