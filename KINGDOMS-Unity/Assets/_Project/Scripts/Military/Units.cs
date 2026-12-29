using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Military
{
    public enum Formation
    {
        Line,
        DefensiveLine,
        ShieldWall,
        Wedge,
        HoldPosition,
    }

    public enum OrderType
    {
        None,
        Move,
        AttackMove,
        Attack,
        Siege,
        Retreat,
    }

    public sealed class UnitDefinition
    {
        public string Id;
        public string DisplayName;
        public string AssetId = string.Empty;
        public int Soldiers = 8;
        public double Health = 10;
        public double Attack = 2;
        public double Defence = 4;

        /// <summary>Metres. Below 5 the company fights hand to hand.</summary>
        public double Range = 2;

        /// <summary>Metres per second.</summary>
        public double Speed = 2.2;
        public double ChargeDamage;
        public double AgainstMounted = 1;
        public double SiegeDamage = 0.15;
        public bool Mounted;
        public ResourceAmount[] Cost = Recipe.Nothing;
        public int Gold = 10;

        public bool IsRanged => Range >= 5;
    }

    public static class AurenholdUnits
    {
        public static readonly IReadOnlyList<UnitDefinition> All = new[]
        {
            new UnitDefinition { Id = "infantry", DisplayName = "Infantry", AssetId = "SM_AUR_Unit_Infantry", Attack = 2.2, Defence = 5, Gold = 12, Cost = Tools(3) },
            new UnitDefinition { Id = "heavy_infantry", DisplayName = "Heavy infantry", AssetId = "SM_AUR_Unit_Heavy", Health = 13, Attack = 2.9, Defence = 9, Speed = 1.8, Gold = 26, Cost = Tools(6) },
            new UnitDefinition { Id = "spearmen", DisplayName = "Spearmen", AssetId = "SM_AUR_Unit_Spearman", Attack = 1.9, Defence = 6, Range = 3, AgainstMounted = 2.4, Gold = 14, Cost = Tools(3) },
            new UnitDefinition { Id = "archers", DisplayName = "Archers", AssetId = "SM_AUR_Unit_Archer", Health = 8, Attack = 1.4, Defence = 2, Range = 45, Speed = 2.3, SiegeDamage = 0.02, Gold = 14, Cost = Tools(2) },
            new UnitDefinition { Id = "cavalry", DisplayName = "Cavalry", AssetId = "SM_AUR_Unit_Cavalry", Soldiers = 6, Health = 18, Attack = 3.2, Defence = 5, Speed = 5.5, ChargeDamage = 7, Mounted = true, SiegeDamage = 0.05, Gold = 34, Cost = Tools(6) },
            new UnitDefinition { Id = "ram", DisplayName = "Battering ram", AssetId = "SM_AUR_Siege_Ram", Soldiers = 4, Health = 40, Attack = 0.4, Defence = 14, Speed = 1.1, SiegeDamage = 6, Gold = 30, Cost = new[] { new ResourceAmount(ResourceType.Wood, 30), new ResourceAmount(ResourceType.Tools, 4) } },
        };

        public static UnitDefinition Get(string id)
        {
            foreach (UnitDefinition definition in All)
            {
                if (definition.Id == id) return definition;
            }
            throw new KeyNotFoundException($"Unknown unit: {id}");
        }

        private static ResourceAmount[] Tools(int amount)
        {
            return new[] { new ResourceAmount(ResourceType.Tools, amount) };
        }
    }

    public readonly struct FormationEffect
    {
        public readonly double Attack;
        public readonly double Defence;
        public readonly double AgainstArrows;
        public readonly double Speed;
        public readonly double Charge;

        public FormationEffect(double attack, double defence, double againstArrows, double speed, double charge)
        {
            Attack = attack;
            Defence = defence;
            AgainstArrows = againstArrows;
            Speed = speed;
            Charge = charge;
        }
    }

    public static class Formations
    {
        public static FormationEffect Effect(Formation formation)
        {
            switch (formation)
            {
                case Formation.DefensiveLine: return new FormationEffect(0.9, 1.3, 1.1, 0.85, 0.7);
                case Formation.ShieldWall: return new FormationEffect(0.7, 1.7, 2.6, 0.5, 0.2);
                case Formation.Wedge: return new FormationEffect(1.2, 0.8, 0.9, 1.05, 1.6);
                case Formation.HoldPosition: return new FormationEffect(1, 1.15, 1, 1, 0.5);
                default: return new FormationEffect(1, 1, 1, 1, 1);
            }
        }

        /// <summary>Places of the soldiers around the company centre. +Z is the direction of march.</summary>
        public static Point[] Slots(Formation formation, int count, bool mounted)
        {
            var slots = new Point[count];
            double gap = (formation == Formation.ShieldWall ? 0.85 : 1.35) * (mounted ? 1.7 : 1);
            if (formation == Formation.Wedge)
            {
                int row = 0;
                int inRow = 0;
                for (int i = 0; i < count; i += 1)
                {
                    slots[i] = new Point((inRow - row / 2.0) * gap, -row * gap);
                    inRow += 1;
                    if (inRow <= row) continue;
                    row += 1;
                    inRow = 0;
                }
            }
            else
            {
                int ranks = formation == Formation.DefensiveLine || formation == Formation.HoldPosition ? 3 : 2;
                int files = Math.Max(1, (int)Math.Ceiling(count / (double)ranks));
                for (int i = 0; i < count; i += 1) slots[i] = new Point((i % files - (files - 1) / 2.0) * gap, -(i / files) * gap);
            }
            double middle = 0;
            foreach (Point slot in slots) middle += slot.Z / Math.Max(count, 1);
            for (int i = 0; i < count; i += 1) slots[i] = new Point(slots[i].X, slots[i].Z - middle);
            return slots;
        }
    }

    public sealed class Company
    {
        public Company(int id, int ownerId, UnitDefinition definition, Point position)
        {
            Id = id;
            OwnerId = ownerId;
            Definition = definition;
            Position = position;
            Soldiers = definition.Soldiers;
        }

        public int Id { get; }

        public int OwnerId { get; }

        public UnitDefinition Definition { get; }

        public Point Position { get; set; }

        /// <summary>Radians, 0 looks along +Z, clockwise from above.</summary>
        public double Facing { get; set; }

        public int Soldiers { get; set; }

        /// <summary>Damage that has not killed a soldier yet.</summary>
        public double Wounds { get; set; }

        public double Morale { get; set; } = 80;

        /// <summary>0 to 100. Falls when the kingdom cannot feed its army.</summary>
        public double Supply { get; set; } = 100;

        public Formation Formation { get; set; }

        public OrderType Order { get; set; }

        /// <summary>Company id, or building id for a siege order.</summary>
        public int TargetId { get; set; } = -1;

        public List<Point> Path { get; } = new List<Point>();

        public Point Destination { get; set; }

        public bool Routing { get; set; }

        /// <summary>Metres marched since the last fight. A charge needs a run-up.</summary>
        public double RunUp { get; set; }

        public bool Fighting { get; set; }

        /// <summary>Seconds until a new path may be searched while chasing.</summary>
        public double Rethink { get; set; }

        public double Strength => Soldiers * Definition.Health * (Definition.Attack + Definition.Defence * 0.4) * (0.5 + Morale / 200);
    }

    /// <summary>Buildings as the army sees them.</summary>
    public interface ISiegeTargets
    {
        bool TryGet(int id, out Point position, out double radius, out int ownerId);

        void Damage(int id, double amount);
    }
}
