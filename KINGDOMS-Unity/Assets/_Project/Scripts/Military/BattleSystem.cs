using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Military
{
    /// <summary>
    /// Movement, combat, morale and rout of all companies. Runs in fixed steps of a fraction of a second.
    /// Damage only comes from blows: a company in reach starts one, and it lands after the swing or the
    /// flight of the arrows, if the target is still there.
    /// </summary>
    public sealed class BattleSystem
    {
        public const double SightRange = 28;

        // Fights last long enough to bring up a second line, to flank or to break off.
        private const double Tempo = 0.5;
        private const double ChargeTempo = 0.7;
        public const double RoutMorale = 15;
        public const double RallyMorale = 45;

        /// <summary>Friends closer than this step aside.</summary>
        public const double Elbow = 6.5;
        private const int EventLimit = 256;

        private readonly ITerrain terrain;
        private readonly IBattleGround ground;
        private readonly PathGrid paths;
        private readonly ISiegeTargets buildings;
        private readonly Func<int, int, bool> hostile;

        public BattleSystem(ITerrain terrain, PathGrid paths, ISiegeTargets buildings, Func<int, int, bool> hostile)
        {
            this.terrain = terrain;
            ground = terrain as IBattleGround;
            this.paths = paths;
            this.buildings = buildings;
            this.hostile = hostile;
        }

        /// <summary>The nature of the people a company comes from.</summary>
        public Func<int, CombatTrait> TraitOf { get; set; } = _ => CombatTrait.None;

        /// <summary>Tells who killed how many men of which company.</summary>
        public Action<int, Company, int> Slain { get; set; } = (_, __, ___) => { };

        /// <summary>For picture and sound only; whoever shows the battle empties the list.</summary>
        public List<BattleEvent> Events { get; } = new List<BattleEvent>();

        public void Report(BattleEvent item)
        {
            if (Events.Count >= EventLimit) Events.RemoveAt(0);
            Events.Add(item);
        }

        // ---- orders ------------------------------------------------------------

        public void OrderMove(Company company, Point goal, bool attackOnTheWay = false)
        {
            if (company.Routing) return;
            company.Order = attackOnTheWay ? OrderType.AttackMove : OrderType.Move;
            company.TargetId = -1;
            company.Holding = false;
            company.AdvanceGoal = goal;
            SetPath(company, goal);
        }

        public void OrderAttack(Company company, Company target)
        {
            if (company.Routing || !hostile(company.OwnerId, target.OwnerId)) return;
            company.Order = OrderType.Attack;
            company.TargetId = target.Id;
            company.Holding = false;
            company.Rethink = 0;
        }

        public void OrderSiege(Company company, int buildingId)
        {
            if (company.Routing || !buildings.TryGet(buildingId, out _, out _, out int owner) || !hostile(company.OwnerId, owner)) return;
            company.Order = OrderType.Siege;
            company.TargetId = buildingId;
            company.Holding = false;
            company.Rethink = 0;
        }

        public void OrderRetreat(Company company, Point goal)
        {
            company.Order = OrderType.Retreat;
            company.TargetId = -1;
            company.Holding = false;
            SetPath(company, goal);
        }

        public void OrderStop(Company company)
        {
            if (company.Routing) return;
            company.Order = OrderType.None;
            company.TargetId = -1;
            company.Holding = false;
            company.Path.Clear();
        }

        /// <summary>Stand here, fight what comes into reach, do not follow it.</summary>
        public void OrderHold(Company company)
        {
            if (company.Routing) return;
            OrderStop(company);
            company.Holding = true;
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
            const double Gap = 10;
            // Front line first, then missiles, engines last. Within a rank everybody keeps the own side.
            var order = new List<Company>(group);
            double Side(Company c) => (c.Position.X - x) * Math.Cos(angle) - (c.Position.Z - z) * Math.Sin(angle);
            order.Sort((a, b) =>
            {
                int rank = Rank(a).CompareTo(Rank(b));
                return rank != 0 ? rank : a.Id.CompareTo(b.Id);
            });
            int files = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(group.Count * 2.5)));
            for (int row = 0; row * files < order.Count; row += 1)
            {
                List<Company> line = order.GetRange(row * files, Math.Min(files, order.Count - row * files));
                line.Sort((a, b) =>
                {
                    int side = Side(a).CompareTo(Side(b));
                    return side != 0 ? side : a.Id.CompareTo(b.Id);
                });
                for (int i = 0; i < line.Count; i += 1)
                {
                    double side = (i - (line.Count - 1) / 2.0) * Gap;
                    double back = -row * Gap;
                    OrderMove(line[i], new Point(
                        goal.X + side * Math.Cos(angle) + back * Math.Sin(angle),
                        goal.Z - side * Math.Sin(angle) + back * Math.Cos(angle)), attackOnTheWay);
                }
            }
        }

        private static int Rank(Company company) => company.Definition.Blast > 0 ? 3 : company.Definition.IsRanged ? 2 : company.Definition.Mounted ? 1 : 0;

        // ---- time ----------------------------------------------------------------

        public void Step(List<Company> companies, double dt)
        {
            var hits = new Dictionary<int, Hit>();
            foreach (Company company in companies)
            {
                bool fought = company.Fighting;
                company.Fighting = false;
                company.Rethink -= dt;
                company.Cooldown = Math.Max(0, company.Cooldown - dt);
                Land(companies, company, dt, hits);
                if (company.Routing)
                {
                    Flee(companies, company, dt);
                    continue;
                }
                if (company.Order == OrderType.Siege) Besiege(company);
                else Fight(companies, company);
                if (!company.Fighting) March(company, dt);
                if (!company.Fighting && !fought) company.Morale = Math.Min(MoraleCap(company), company.Morale + dt * 0.8);
                else Waver(companies, company, dt);
            }
            StepAside(companies, dt);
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

        /// <summary>Average damage per second of one company against another, before losses are applied.</summary>
        public double DamagePerSecond(Company attacker, Company target)
        {
            FormationEffect own = Formations.Effect(attacker.Formation);
            FormationEffect other = Formations.Effect(target.Formation);
            UnitDefinition unit = attacker.Definition;
            double flank = FlankFactor(attacker, target);
            // A wall of shields only covers its front.
            double shelter = flank > 1.4 ? Math.Min(1, other.Defence) : other.Defence;
            double defence = target.Definition.Defence * shelter * (unit.IsRanged ? other.AgainstArrows : 1);
            double value = attacker.Soldiers * unit.Attack * own.Attack * 10 / (10 + defence);
            double distance = attacker.Position.DistanceTo(target.Position);
            CombatTrait nature = TraitOf(attacker.OwnerId);
            CombatTrait foe = TraitOf(target.OwnerId);
            value *= attacker.Might * (1 + nature.Fury * (1 - attacker.Soldiers / (double)unit.Soldiers));
            value *= unit.IsRanged ? nature.Bow * foe.ArrowsTaken : foe.BlowsTaken;
            if (target.Definition.Mounted) value *= unit.AgainstMounted;
            if (target.Definition.IsRanged) value *= unit.AgainstRanged;
            if (unit.IsRanged)
            {
                value *= target.Definition.ArrowWeakness * (1 - Cover(target.Position));
                // Bows are of little use against swords.
                if (distance < 6) value *= 0.35;
            }
            else if (unit.Mounted)
            {
                value *= 1 - Cover(attacker.Position) * 0.6;
            }
            double height = terrain.HeightAt(attacker.Position.X, attacker.Position.Z) - terrain.HeightAt(target.Position.X, target.Position.Z);
            value *= 1 + Math.Max(-0.25, Math.Min(0.25, height * 0.06));
            value *= (0.6 + attacker.Morale * 0.004) * (0.7 + attacker.Supply * 0.003);
            return value * flank * Tempo;
        }

        /// <summary>1 from the front, 1.25 from the side, 1.6 from behind.</summary>
        public static double FlankFactor(Company attacker, Company target)
        {
            double direction = Math.Atan2(attacker.Position.X - target.Position.X, attacker.Position.Z - target.Position.Z);
            double angle = Math.Abs(Wrap(direction - target.Facing));
            return angle < 1.05 ? 1 : angle < 2.1 ? 1.25 : 1.6;
        }

        /// <summary>Bows reach further from a hill.</summary>
        public double RangeOf(Company company, Company target)
        {
            UnitDefinition unit = company.Definition;
            if (!unit.IsRanged) return unit.Range + 1.5 + (target.Definition.Mounted ? 0.8 : 0);
            double height = terrain.HeightAt(company.Position.X, company.Position.Z) - terrain.HeightAt(target.Position.X, target.Position.Z);
            return unit.Range + (unit.Blast > 0 ? 0 : TraitOf(company.OwnerId).BowReach) + Math.Max(0, Math.Min(8, height * 1.5));
        }

        private double Cover(Point place) => ground?.CoverAt(place.X, place.Z) ?? 0;

        // ---- fighting --------------------------------------------------------------

        private void Fight(List<Company> companies, Company company)
        {
            if (company.Order == OrderType.Move || company.Order == OrderType.Retreat) return;
            Company target = ChooseTarget(companies, company);
            if (target == null)
            {
                if (company.Order == OrderType.Attack) OrderStop(company);
                else if (company.Order == OrderType.AttackMove && company.Definition.SiegeDamage >= 0.1 && buildings.TryNearest(company.Position, Math.Max(7, company.Definition.Range * 0.9), company.OwnerId, out int wall)) Batter(company, wall);
                return;
            }
            double distance = company.Position.DistanceTo(target.Position);
            double reach = RangeOf(company, target);
            if (distance > reach)
            {
                bool chase = !company.Holding && (company.Order == OrderType.Attack || !company.Definition.IsRanged);
                if (chase) Chase(company, target.Position, reach);
                return;
            }
            company.Fighting = true;
            company.Path.Clear();
            company.Facing = Math.Atan2(target.Position.X - company.Position.X, target.Position.Z - company.Position.Z);
            bool charge = company.Definition.ChargeDamage > 0 && company.RunUp > 12 && Cover(company.Position) < 0.2;
            company.RunUp = 0;
            if (company.HitIn >= 0 || (company.Cooldown > 0 && !charge)) return;

            UnitDefinition unit = company.Definition;
            double flank = FlankFactor(company, target);
            double power = DamagePerSecond(company, target) * unit.Interval;
            if (charge)
            {
                // Spears stop a charge from the front.
                bool stopped = target.Definition.AgainstMounted > 1.5 && flank < 1.1;
                power += company.Soldiers * unit.ChargeDamage * ChargeTempo * company.Might * TraitOf(company.OwnerId).Charge * Formations.Effect(company.Formation).Charge * (stopped ? 0.15 : 1);
            }
            Strike(company, target.Id, false, power, flank, target.Position, distance);
        }

        private void Strike(Company company, int target, bool onBuilding, double power, double flank, Point place, double distance)
        {
            UnitDefinition unit = company.Definition;
            company.Cooldown = unit.Interval;
            company.Strikes += 1;
            company.HitIn = unit.Windup + (unit.IsRanged ? distance / unit.MissileSpeed : 0);
            company.HitTarget = target;
            company.HitsBuilding = onBuilding;
            company.HitPower = power;
            company.HitFlank = flank;
            company.HitPoint = place;
            Report(new BattleEvent(BattleEventType.Strike, company.Id, target, onBuilding, 0, place));
        }

        /// <summary>Lets a started blow arrive.</summary>
        private void Land(List<Company> companies, Company company, double dt, Dictionary<int, Hit> hits)
        {
            if (company.HitIn < 0) return;
            company.HitIn -= dt;
            if (company.HitIn > 0) return;
            company.HitIn = -1;
            UnitDefinition unit = company.Definition;
            if (company.HitsBuilding)
            {
                if (!buildings.TryGet(company.HitTarget, out Point wall, out _, out int owner) || !hostile(company.OwnerId, owner)) return;
                buildings.Damage(company.HitTarget, company.HitPower);
                Report(new BattleEvent(BattleEventType.Hit, company.Id, company.HitTarget, true, company.HitPower, wall));
                return;
            }
            // Running or routing men strike nobody.
            if (!unit.IsRanged && company.Routing) return;
            if (unit.Blast > 0)
            {
                foreach (Company other in companies)
                {
                    double from = other.Position.DistanceTo(company.HitPoint);
                    if (from > unit.Blast || other.Soldiers <= 0 || !hostile(company.OwnerId, other.OwnerId)) continue;
                    Add(hits, company, other, company.HitPower * (1 - from / unit.Blast * 0.6), 1);
                }
                return;
            }
            Company target = companies.Find(c => c.Id == company.HitTarget);
            if (target == null || target.Soldiers <= 0) return;
            double power = company.HitPower;
            // Whoever has moved on is missed by most arrows, and by every sword.
            if (unit.IsRanged) power *= Math.Max(0.15, 1 - target.Position.DistanceTo(company.HitPoint) / 11);
            else if (company.Position.DistanceTo(target.Position) > RangeOf(company, target) + 2.5) return;
            Add(hits, company, target, power, company.HitFlank);
        }

        private void Add(Dictionary<int, Hit> hits, Company from, Company target, double damage, double flank)
        {
            hits.TryGetValue(target.Id, out Hit hit);
            hits[target.Id] = new Hit(hit.Damage + damage, Math.Max(hit.Flank, flank), from.OwnerId);
            Report(new BattleEvent(BattleEventType.Hit, from.Id, target.Id, false, damage, target.Position));
        }

        private Company ChooseTarget(List<Company> companies, Company company)
        {
            if (company.Order == OrderType.Attack)
            {
                Company ordered = companies.Find(c => c.Id == company.TargetId);
                return ordered != null && ordered.Soldiers > 0 ? ordered : null;
            }
            UnitDefinition unit = company.Definition;
            Company best = null;
            double nearest = unit.IsRanged ? unit.Range + 20 : company.Holding ? unit.Range + 2.5 : SightRange;
            foreach (Company other in companies)
            {
                if (other.Soldiers <= 0 || !hostile(company.OwnerId, other.OwnerId)) continue;
                double real = company.Position.DistanceTo(other.Position);
                if (unit.IsRanged && (real > RangeOf(company, other) || real < unit.MinRange)) continue;
                // Rams are no danger, and who runs is no enemy.
                double distance = real * (other.Routing ? 1.5 : 1) * (unit.SiegeDamage > 1 && unit.Blast <= 0 ? 4 : 1);
                if (distance >= nearest) continue;
                nearest = distance;
                best = other;
            }
            return best;
        }

        private void Besiege(Company company)
        {
            if (!buildings.TryGet(company.TargetId, out Point position, out double radius, out int owner) || !hostile(company.OwnerId, owner))
            {
                OrderStop(company);
                return;
            }
            double reach = radius + Math.Max(3, company.Definition.Range);
            if (company.Position.DistanceTo(position) > reach) Chase(company, position, reach);
            else Batter(company, company.TargetId);
        }

        private void Batter(Company company, int building)
        {
            if (!buildings.TryGet(building, out Point position, out _, out _)) return;
            company.Fighting = true;
            company.Path.Clear();
            company.RunUp = 0;
            company.Facing = Math.Atan2(position.X - company.Position.X, position.Z - company.Position.Z);
            if (company.HitIn >= 0 || company.Cooldown > 0) return;
            double power = company.Soldiers * company.Definition.SiegeDamage * company.Definition.Interval * company.Breach * TraitOf(company.OwnerId).Siege;
            Strike(company, building, true, power, 1, position, company.Position.DistanceTo(position));
        }

        // ---- movement ------------------------------------------------------------------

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
                // The fight on the way is over: go on.
                if (company.Order == OrderType.AttackMove && company.Position.DistanceTo(company.AdvanceGoal) > 4 && company.Rethink <= 0)
                {
                    company.Rethink = 1;
                    SetPath(company, company.AdvanceGoal);
                    if (company.Path.Count > 0) return;
                }
                if (company.Order == OrderType.AttackMove && company.Rethink > 0) return;
                if (company.Order == OrderType.Move || company.Order == OrderType.AttackMove || company.Order == OrderType.Retreat) company.Order = OrderType.None;
                return;
            }
            Point next = company.Path[0];
            double distance = company.Position.DistanceTo(next);
            double dx = distance > 0 ? (next.X - company.Position.X) / distance : 0;
            double dz = distance > 0 ? (next.Z - company.Position.Z) / distance : 0;
            double climb = terrain.HeightAt(company.Position.X + dx, company.Position.Z + dz) - terrain.HeightAt(company.Position.X, company.Position.Z);
            double pace = company.Definition.Speed * Formations.Effect(company.Formation).Speed * (company.Routing || company.Order == OrderType.Retreat ? 1.25 : 1);
            CombatTrait nature = TraitOf(company.OwnerId);
            pace *= company.Haste * nature.Pace;
            if (pace <= 0) return;
            if (ground != null)
            {
                double going = ground.PaceAt(company.Position.X, company.Position.Z);
                bool wood = Cover(company.Position) > 0.2;
                pace *= going < 1 && (wood ? nature.AtHomeInWoods : nature.AtHomeInWater) ? 1 : going;
            }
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

        // Friends do not stand in each other. Whoever fights or holds keeps the place.
        private void StepAside(List<Company> companies, double dt)
        {
            for (int i = 0; i < companies.Count; i += 1)
            {
                for (int k = i + 1; k < companies.Count; k += 1)
                {
                    Company a = companies[i];
                    Company b = companies[k];
                    if (hostile(a.OwnerId, b.OwnerId)) continue;
                    double dx = b.Position.X - a.Position.X;
                    double dz = b.Position.Z - a.Position.Z;
                    double square = dx * dx + dz * dz;
                    if (square >= Elbow * Elbow) continue;
                    double distance = Math.Sqrt(square);
                    // Exactly on top of each other: the ids decide who goes where.
                    if (distance < 0.01)
                    {
                        dx = Math.Cos(b.Id);
                        dz = Math.Sin(b.Id);
                        distance = 1;
                    }
                    double push = Math.Min(2.2 * dt, (Elbow - Math.Min(distance, Elbow)) / 2);
                    if (!a.Fighting && !a.Holding) Shift(a, -dx / distance * push, -dz / distance * push);
                    if (!b.Fighting && !b.Holding) Shift(b, dx / distance * push, dz / distance * push);
                }
            }
        }

        private void Shift(Company company, double dx, double dz)
        {
            var place = new Point(company.Position.X + dx, company.Position.Z + dz);
            if (paths.IsWalkable(place)) company.Position = place;
        }

        // ---- courage ---------------------------------------------------------------------

        // Friends beside a company steady it, too many enemies around it wear it down.
        private void Waver(List<Company> companies, Company company, double dt)
        {
            int friends = 0;
            int enemies = 0;
            foreach (Company other in companies)
            {
                if (other == company || other.Routing || other.Position.DistanceTo(company.Position) > 20) continue;
                if (hostile(company.OwnerId, other.OwnerId)) enemies += 1;
                else friends += 1;
            }
            int surplus = enemies - friends - 1;
            if (surplus > 0) company.Morale -= dt * Math.Min(3, surplus) * 0.9;
            else if (friends > enemies) company.Morale = Math.Min(MoraleCap(company), company.Morale + dt * 0.5);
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
            if (before > company.Soldiers && hit.By >= 0) Slain(hit.By, company, before - company.Soldiers);
            double lost = (before - company.Soldiers) / (double)company.Definition.Soldiers;
            company.Morale -= (lost * 75 * hit.Flank + hit.Damage * 0.05) * TraitOf(company.OwnerId).Fear;
            if (company.Steady || company.Definition.Steadfast)
            {
                company.Morale = Math.Max(company.Morale, RoutMorale + 5);
                return;
            }
            if (company.Routing || company.Morale > RoutMorale || company.Soldiers <= 0) return;
            company.Routing = true;
            company.Holding = false;
            company.Path.Clear();
            Report(new BattleEvent(BattleEventType.Rout, company.Id, -1, false, 0, company.Position));
            foreach (Company friend in companies)
            {
                if (friend != company && friend.OwnerId == company.OwnerId && friend.Position.DistanceTo(company.Position) < 30) friend.Morale -= 8;
            }
        }

        /// <summary>Damage from outside the battle, such as arrows of a tower.</summary>
        public void Shoot(List<Company> companies, Company target, double damage)
        {
            TakeHit(companies, target, new Hit(damage * target.Definition.ArrowWeakness * TraitOf(target.OwnerId).ArrowsTaken * (1 - Cover(target.Position)), 1, -1));
        }

        /// <summary>Harm by the power of a ruler: no armour helps against it.</summary>
        public void Smite(List<Company> companies, Company target, double damage, int by)
        {
            if (target.Soldiers <= 0) return;
            Report(new BattleEvent(BattleEventType.Hit, -1, target.Id, false, damage, target.Position));
            TakeHit(companies, target, new Hit(damage, 1, by));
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

            /// <summary>Owner of the last who struck, -1 for a tower.</summary>
            public readonly int By;

            public Hit(double damage, double flank, int by)
            {
                Damage = damage;
                Flank = flank;
                By = by;
            }
        }
    }
}
