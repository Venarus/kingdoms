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
        Column,
    }

    public enum OrderType
    {
        None,
        Move,
        AttackMove,
        Attack,
        Siege,
        Retreat,
        Hold,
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
        public double AgainstRanged = 1;

        /// <summary>Factor on arrows that hit this unit. Tall spears leave no hand for a large shield.</summary>
        public double ArrowWeakness = 1;
        public double SiegeDamage = 0.28;

        /// <summary>Seconds from one blow or volley to the next.</summary>
        public double Interval = 1.4;

        /// <summary>Seconds from the start of a blow until it lands.</summary>
        public double Windup = 0.45;

        /// <summary>Metres per second of arrows and stones.</summary>
        public double MissileSpeed = 30;

        /// <summary>Radius in which a stone hurts, 0 for all other weapons.</summary>
        public double Blast;

        /// <summary>Closer enemies cannot be shot at.</summary>
        public double MinRange;

        /// <summary>Raised by one people only, and only a few at a time.</summary>
        public bool Elite;

        /// <summary>Never breaks and runs.</summary>
        public bool Steadfast;

        /// <summary>One sentence for the interface: what the unit is good and bad at.</summary>
        public string Role = string.Empty;
        public bool Mounted;
        public ResourceAmount[] Cost = Recipe.Nothing;
        public int Gold = 10;

        public bool IsRanged => Range >= 5;
    }

    public static class AurenholdUnits
    {
        public static readonly IReadOnlyList<UnitDefinition> All = new[]
        {
            new UnitDefinition { Id = "infantry", DisplayName = "Swordsmen", Role = "Flexible front line. Beats spears and archers in close fight.", AssetId = "SM_AUR_Unit_Infantry", Soldiers = 12, Attack = 2.3, Defence = 5, Speed = 2.6, Interval = 1.3, Gold = 12, Cost = Tools(3) },
            new UnitDefinition { Id = "spearmen", DisplayName = "Spearmen", Role = "Stops cavalry. Weak against arrows.", AssetId = "SM_AUR_Unit_Spearman", Soldiers = 12, Attack = 1.75, Defence = 6, Range = 3, AgainstMounted = 2.8, ArrowWeakness = 1.35, Speed = 2.5, Interval = 1.6, Gold = 14, Cost = Tools(3) },
            new UnitDefinition { Id = "archers", DisplayName = "Archers", Role = "Kill from afar. Helpless in close fight.", AssetId = "SM_AUR_Unit_Archer", Soldiers = 10, Health = 8, Attack = 1.4, Defence = 2, Range = 42, Speed = 2.7, SiegeDamage = 0.02, Interval = 2.6, Windup = 0.55, Gold = 14, Cost = Tools(2) },
            new UnitDefinition { Id = "heavy_infantry", DisplayName = "Heavy infantry", Role = "Slow and hard to kill. Holds the line.", AssetId = "SM_AUR_Unit_Heavy", Soldiers = 10, Health = 14, Attack = 2.9, Defence = 11, Speed = 2, Interval = 1.7, Windup = 0.55, Gold = 26, Cost = Tools(6) },
            new UnitDefinition { Id = "cavalry", DisplayName = "Cavalry", Role = "Fast. Its charge breaks archers and open lines, spears stop it.", AssetId = "SM_AUR_Unit_Cavalry", Soldiers = 8, Health = 18, Attack = 3, Defence = 5, Speed = 6.2, ChargeDamage = 7.5, AgainstRanged = 1.6, Mounted = true, SiegeDamage = 0.09, Interval = 1.3, Gold = 34, Cost = Tools(6) },
            new UnitDefinition { Id = "ram", DisplayName = "Battering ram", Role = "Breaks buildings. Cannot fight soldiers.", AssetId = "SM_AUR_Siege_Ram", Soldiers = 4, Health = 40, Attack = 0.4, Defence = 14, Speed = 1.4, SiegeDamage = 8, Interval = 2.2, Windup = 0.7, Gold = 30, Cost = new[] { new ResourceAmount(ResourceType.Wood, 30), new ResourceAmount(ResourceType.Tools, 4) } },
            new UnitDefinition { Id = "catapult", DisplayName = "Catapult", Role = "Stones for walls and crowds. Needs protection.", AssetId = "SM_AUR_Siege_Catapult", Soldiers = 3, Health = 34, Attack = 10, Defence = 6, Range = 60, MinRange = 14, Blast = 7, Speed = 1.3, SiegeDamage = 5, Interval = 6, Windup = 0.5, MissileSpeed = 24, Gold = 48, Cost = new[] { new ResourceAmount(ResourceType.Wood, 40), new ResourceAmount(ResourceType.Tools, 6) } },
        };

        /// <summary>One company of every people that nobody else can raise.</summary>
        public static readonly IReadOnlyList<UnitDefinition> Elites = new[]
        {
            new UnitDefinition { Id = "oath_knights", Elite = true, DisplayName = "Knights of the Oath", Role = "Heavy lancers. Their charge breaks almost any line.", AssetId = "SM_AUR_Unit_Elite", Soldiers = 7, Health = 24, Attack = 3.4, Defence = 9, Range = 3, Speed = 5.8, ChargeDamage = 11, AgainstRanged = 1.5, Mounted = true, SiegeDamage = 0.12, Interval = 1.4, Gold = 52, Cost = Tools(9) },
            new UnitDefinition { Id = "wolfborn", Elite = true, Steadfast = true, DisplayName = "Wolfborn", Role = "Berserkers with great axes. They never run, but wear no armour.", AssetId = "SM_VAR_Unit_Elite", Soldiers = 10, Health = 15, Attack = 4.6, Defence = 3, Speed = 3.3, SiegeDamage = 0.4, Interval = 1.5, Windup = 0.5, Gold = 40, Cost = Tools(7) },
            new UnitDefinition { Id = "sea_guard", Elite = true, DisplayName = "Sea Guard", Role = "Tridents behind round shields. Good against horses, arrows and swords.", AssetId = "SM_THA_Unit_Elite", Soldiers = 12, Health = 13, Attack = 2.8, Defence = 9, Range = 3, AgainstMounted = 2.4, ArrowWeakness = 0.65, Speed = 2.6, Interval = 1.5, Gold = 42, Cost = Tools(7) },
            new UnitDefinition { Id = "moonbow", Elite = true, DisplayName = "Moonbow Rangers", Role = "The furthest and hardest shot of Eldoria, and quick on their feet.", AssetId = "SM_ELD_Unit_Elite", Soldiers = 10, Health = 9, Attack = 1.85, Defence = 3, Range = 46, Speed = 3.2, SiegeDamage = 0.03, Interval = 2.5, Windup = 0.55, MissileSpeed = 38, Gold = 44, Cost = Tools(6) },
            new UnitDefinition { Id = "forge_guard", Elite = true, DisplayName = "Forge Guard", Role = "Slow giants in plate. Their hammers break men and walls.", AssetId = "SM_DRA_Unit_Elite", Soldiers = 10, Health = 17, Attack = 3.3, Defence = 13, Speed = 1.9, SiegeDamage = 0.95, Interval = 1.8, Windup = 0.6, Gold = 48, Cost = Tools(9) },
        };

        public static UnitDefinition Find(string id)
        {
            foreach (UnitDefinition definition in All)
            {
                if (definition.Id == id) return definition;
            }
            foreach (UnitDefinition definition in Elites)
            {
                if (definition.Id == id) return definition;
            }
            return null;
        }

        public static UnitDefinition Get(string id) => Find(id) ?? throw new KeyNotFoundException($"Unknown unit: {id}");

        private static ResourceAmount[] Tools(int amount)
        {
            return new[] { new ResourceAmount(ResourceType.Tools, amount) };
        }
    }

    /// <summary>What a whole people does better or worse in battle. 1 changes nothing.</summary>
    public sealed class CombatTrait
    {
        public static readonly CombatTrait None = new CombatTrait();

        /// <summary>Loss of courage.</summary>
        public double Fear = 1;
        public double Charge = 1;
        public double ArrowsTaken = 1;
        public double BlowsTaken = 1;

        /// <summary>Extra strength of a company that has lost nearly everybody; less before.</summary>
        public double Fury;
        public double Bow = 1;

        /// <summary>Metres added to every bow.</summary>
        public double BowReach;
        public double Siege = 1;
        public double Pace = 1;

        /// <summary>Woods, or fords, do not slow these men.</summary>
        public bool AtHomeInWoods;
        public bool AtHomeInWater;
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
                case Formation.Column: return new FormationEffect(0.65, 0.7, 0.8, 1.3, 0.6);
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
                int ranks = formation == Formation.DefensiveLine ? 3 : 2;
                int files = formation == Formation.Column ? 2 : Math.Max(1, (int)Math.Ceiling(count / (double)ranks));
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

        /// <summary>Stays where it is and only fights what comes within reach.</summary>
        public bool Holding { get; set; }

        /// <summary>Seconds until the next blow may start.</summary>
        public double Cooldown { get; set; }

        /// <summary>Blows started so far. The picture shows one swing or volley for each.</summary>
        public int Strikes { get; set; }

        /// <summary>Seconds until the started blow lands, negative when none is on its way.</summary>
        public double HitIn { get; set; } = -1;

        public int HitTarget { get; set; } = -1;

        public bool HitsBuilding { get; set; }

        /// <summary>Damage the blow does if it lands.</summary>
        public double HitPower { get; set; }

        public double HitFlank { get; set; } = 1;

        /// <summary>Where the target stood when arrows left the bow.</summary>
        public Point HitPoint { get; set; }

        /// <summary>Power of a ruler that lies on the company, -1 for none, and the tick when it fades.</summary>
        public int Blessing { get; set; } = -1;

        public long BlessedUntil { get; set; }

        /// <summary>Tick at which called helpers ride home, 0 for everybody else.</summary>
        public long LeavesAt { get; set; }

        // Set anew in every tick from blessings and powers on the ground, therefore never saved.
        public double Might { get; set; } = 1;

        public double Haste { get; set; } = 1;

        public double Breach { get; set; } = 1;

        public bool Steady { get; set; }

        /// <summary>End of an advance. The company goes on when a fight on the way is over.</summary>
        public Point AdvanceGoal { get; set; }

        /// <summary>Seconds until a new path may be searched while chasing.</summary>
        public double Rethink { get; set; }

        public double Strength => Soldiers * Definition.Health * (Definition.Attack + Definition.Defence * 0.4) * (0.5 + Morale / 200);
    }

    /// <summary>Buildings as the army sees them.</summary>
    public interface ISiegeTargets
    {
        bool TryGet(int id, out Point position, out double radius, out int ownerId);

        void Damage(int id, double amount);

        /// <summary>Closest building of an enemy within the range, measured to its wall.</summary>
        bool TryNearest(Point from, double range, int ownerId, out int id);
    }

    public enum BattleEventType
    {
        /// <summary>A blow or volley starts.</summary>
        Strike,

        /// <summary>It lands. Amount is the damage.</summary>
        Hit,

        /// <summary>A tower shoots. Source is the building.</summary>
        TowerShot,

        /// <summary>A company breaks and runs.</summary>
        Rout,
    }

    /// <summary>What the picture and the sound need to know about a battle. Never part of the state.</summary>
    public readonly struct BattleEvent
    {
        public readonly BattleEventType Type;
        public readonly int Source;
        public readonly int Target;
        public readonly bool OnBuilding;
        public readonly double Amount;
        public readonly Point Place;

        public BattleEvent(BattleEventType type, int source, int target, bool onBuilding, double amount, Point place)
        {
            Type = type;
            Source = source;
            Target = target;
            OnBuilding = onBuilding;
            Amount = amount;
            Place = place;
        }
    }
}
