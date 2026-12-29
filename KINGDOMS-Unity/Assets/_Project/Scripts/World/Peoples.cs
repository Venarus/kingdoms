using System;
using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Military;

namespace Kingdoms.World
{
    public enum PowerKind
    {
        Rally,
        Riders,
        Frost,
        Fury,
        Treasure,
        Broadside,
        Spring,
        Roots,
        Runes,
        Quake,
    }

    /// <summary>A great deed of a ruler. It costs renown, which only war and banners bring.</summary>
    public sealed class Power
    {
        public PowerKind Kind;
        public string Name;
        public string Text;
        public int Cost;
        public int RestSeconds;
        public double Radius;

        /// <summary>How long it works, 0 for at once.</summary>
        public double Seconds;

        /// <summary>False: works at home, no place has to be chosen.</summary>
        public bool Aimed = true;
    }

    /// <summary>A power that works on a piece of ground right now.</summary>
    public sealed class ActivePower
    {
        public PowerKind Kind;
        public int RealmId;
        public Point Place;
        public long Since;
        public long Until;
    }

    /// <summary>What makes a people different: one nature, one elite company, two powers of its ruler.</summary>
    public sealed class People
    {
        public RegionId Region;
        public string TraitName;
        public string TraitText;
        public CombatTrait Combat = new CombatTrait();

        /// <summary>Income of markets.</summary>
        public double Market = 1;

        /// <summary>Damage that buildings take.</summary>
        public double Walls = 1;
        public string EliteId;
        public Power[] Powers;
    }

    public static class Peoples
    {
        private static readonly People[] All =
        {
            new People
            {
                Region = RegionId.Aurenhold,
                TraitName = "Oath of the Realm",
                TraitText = "Courage falls 40% slower. Charges hit 25% harder.",
                Combat = new CombatTrait { Fear = 0.6, Charge = 1.25 },
                EliteId = "oath_knights",
                Powers = new[]
                {
                    new Power { Kind = PowerKind.Rally, Name = "Rally the Host", Text = "Own companies in the circle stop running, close their wounds and get three men back.", Cost = 40, RestSeconds = 80, Radius = 24 },
                    new Power { Kind = PowerKind.Riders, Name = "Riders at Dawn", Text = "Two companies of knights and one of horsemen ride onto the field and fight for 75 seconds.", Cost = 100, RestSeconds = 200, Radius = 10 },
                },
            },
            new People
            {
                Region = RegionId.Varkhen,
                TraitName = "Children of Winter",
                TraitText = "Arrows hurt 20% less. The more men have fallen, the harder the rest strikes, up to 45%.",
                Combat = new CombatTrait { ArrowsTaken = 0.8, Fury = 0.45 },
                EliteId = "wolfborn",
                Powers = new[]
                {
                    new Power { Kind = PowerKind.Frost, Name = "Breath of Winter", Text = "Enemies in the storm move at half speed and strike a third weaker for 16 seconds.", Cost = 40, RestSeconds = 80, Radius = 22, Seconds = 16 },
                    new Power { Kind = PowerKind.Fury, Name = "Fury of the North", Text = "Own companies in the circle strike 60% harder, move faster and never run for 25 seconds.", Cost = 100, RestSeconds = 200, Radius = 34, Seconds = 25 },
                },
            },
            new People
            {
                Region = RegionId.Thalmor,
                TraitName = "Lords of the Tide",
                TraitText = "Markets earn 80% more. Fords do not slow the companies. Trained crews: arrows hurt 10% less.",
                Combat = new CombatTrait { AtHomeInWater = true, ArrowsTaken = 0.9 },
                Market = 1.8,
                EliteId = "sea_guard",
                Powers = new[]
                {
                    new Power { Kind = PowerKind.Treasure, Name = "Golden Fleet", Text = "A fleet comes home: 150 gold, 40 wood, 25 stone and 12 tools at once.", Cost = 40, RestSeconds = 90, Aimed = false },
                    new Power { Kind = PowerKind.Broadside, Name = "Broadside", Text = "Eight burning shots from the ships fall on the circle. They break men and buildings.", Cost = 100, RestSeconds = 200, Radius = 18, Seconds = 9 },
                },
            },
            new People
            {
                Region = RegionId.Eldraeth,
                TraitName = "Forest Kin",
                TraitText = "Woods do not slow the companies. Bows reach 4 metres further and hit 5% harder.",
                Combat = new CombatTrait { AtHomeInWoods = true, Bow = 1.05, BowReach = 4 },
                EliteId = "moonbow",
                Powers = new[]
                {
                    new Power { Kind = PowerKind.Spring, Name = "Healing Spring", Text = "For 18 seconds own companies in the circle close their wounds and the fallen rise again.", Cost = 40, RestSeconds = 80, Radius = 20, Seconds = 18 },
                    new Power { Kind = PowerKind.Roots, Name = "Grasp of the Elder Wood", Text = "Roots hold every enemy in the circle for 12 seconds and crush them slowly.", Cost = 100, RestSeconds = 200, Radius = 20, Seconds = 12 },
                },
            },
            new People
            {
                Region = RegionId.Drakhmar,
                TraitName = "Stoneborn",
                TraitText = "Buildings take 30% less damage. Blows hurt 10% less, sieges go 30% faster, but the march is 8% slower.",
                Combat = new CombatTrait { BlowsTaken = 0.9, Siege = 1.3, Pace = 0.92 },
                Walls = 0.7,
                EliteId = "forge_guard",
                Powers = new[]
                {
                    new Power { Kind = PowerKind.Runes, Name = "Runes of Fire", Text = "Weapons in the circle glow for 25 seconds: 35% harder blows, twice the damage to buildings.", Cost = 40, RestSeconds = 80, Radius = 26, Seconds = 25 },
                    new Power { Kind = PowerKind.Quake, Name = "Wrath of the Mountain", Text = "The earth breaks: enemies in the circle fall and buildings crumble.", Cost = 100, RestSeconds = 200, Radius = 20, Seconds = 3.2 },
                },
            },
        };

        public static People Of(RegionId region) => Array.Find(All, p => p.Region == region) ?? All[0];

        public static Power Find(PowerKind kind)
        {
            foreach (People people in All)
            {
                foreach (Power power in people.Powers)
                {
                    if (power.Kind == kind) return power;
                }
            }
            throw new KeyNotFoundException(kind.ToString());
        }
    }

    /// <summary>
    /// Carries out the powers of the rulers. Everything follows from the saved state and the tick, so host
    /// and guests see the same shots fall on the same places.
    /// </summary>
    public sealed class PowerSystem
    {
        public const double RenownLimit = 200;
        public const double StartingRenown = 25;
        private const int TicksPerSecond = 10;
        private const int Shots = 8;
        private const double ShotReach = 7;

        private readonly WorldSimulation world;

        public PowerSystem(WorldSimulation world)
        {
            this.world = world;
        }

        private WorldState State => world.State;

        public static void Honour(Realm realm, double renown)
        {
            realm.Renown = Math.Min(RenownLimit, realm.Renown + renown);
        }

        /// <summary>Why the ruler cannot use the power now, or null.</summary>
        public string Obstacle(Realm realm, int index)
        {
            if (State.Match == null || State.Match.Over || realm.Defeated) return "Only in a match";
            if (index < 0 || index > 1) return "Unknown power";
            Power power = Peoples.Of(realm.Region).Powers[index];
            if (State.Tick < realm.PowerReady[index]) return $"Rests for {(realm.PowerReady[index] - State.Tick + TicksPerSecond - 1) / TicksPerSecond} s";
            return realm.Renown < power.Cost ? $"Needs {power.Cost} renown" : null;
        }

        public bool Cast(Realm realm, int index, Point place, List<Company> present)
        {
            if (Obstacle(realm, index) != null) return false;
            Power power = Peoples.Of(realm.Region).Powers[index];
            double edge = world.Terrain(realm.Land).HalfSize;
            if (power.Aimed && (Math.Abs(place.X) > edge || Math.Abs(place.Z) > edge)) return false;
            if (power.Kind == PowerKind.Riders && !Ride(realm, place)) return false;
            realm.Renown -= power.Cost;
            realm.PowerReady[index] = State.Tick + power.RestSeconds * TicksPerSecond;
            long until = State.Tick + (long)(power.Seconds * TicksPerSecond);
            foreach (Company company in present)
            {
                if (company.OwnerId != realm.Id || company.Position.DistanceTo(place) > power.Radius) continue;
                if (power.Kind == PowerKind.Rally) Rally(company);
                if (power.Kind != PowerKind.Fury && power.Kind != PowerKind.Runes) continue;
                company.Blessing = (int)power.Kind;
                company.BlessedUntil = until;
                company.Morale = Math.Min(BattleSystem.MoraleCap(company), company.Morale + 25);
                company.Routing = false;
            }
            if (power.Kind == PowerKind.Treasure) Unload(realm.Kingdom);
            Building seat = realm.Kingdom.Buildings.Find(b => b.Definition.Id == AurenholdBuildings.Stronghold);
            if (!power.Aimed && seat != null) place = new Point(seat.X, seat.Z);
            // Powers that work at once stay for a moment too, so that everybody sees them.
            State.Powers.Add(new ActivePower { Kind = power.Kind, RealmId = realm.Id, Place = place, Since = State.Tick, Until = Math.Max(until, State.Tick + 25) });
            State.Tell(realm.Id, $"{realm.Name} calls {power.Name}.");
            return true;
        }

        private static void Rally(Company company)
        {
            company.Routing = false;
            company.Wounds = 0;
            company.Morale = Math.Min(BattleSystem.MoraleCap(company), company.Morale + 45);
            Raise(company, 3);
        }

        private static void Raise(Company company, int men)
        {
            if (company.Definition.SiegeDamage > 1) return;
            company.Soldiers = Math.Min(company.Definition.Soldiers, company.Soldiers + men);
        }

        private static void Unload(KingdomState kingdom)
        {
            kingdom.Gold += 150;
            kingdom.Produced[(int)ResourceType.Gold] += 150;
            foreach ((ResourceType type, int amount) in new[] { (ResourceType.Wood, 40), (ResourceType.Stone, 25), (ResourceType.Tools, 12) })
            {
                int left = amount;
                foreach (Building store in kingdom.Buildings)
                {
                    if (left == 0 || !store.IsWarehouse || !store.IsWorking) continue;
                    int taken = store.Store.Add(type, left);
                    kingdom.Produced[(int)type] += taken;
                    left -= taken;
                }
            }
        }

        private bool Ride(Realm realm, Point place)
        {
            foreach (Realm other in State.Realms)
            {
                Building seat = other.Kingdom.Buildings.Find(b => b.Definition.Id == AurenholdBuildings.Stronghold);
                if (other != realm && seat != null && place.DistanceTo(new Point(seat.X, seat.Z)) < 40) return false;
            }
            string[] riders = { "oath_knights", "cavalry", "oath_knights" };
            for (int i = 0; i < riders.Length; i += 1)
            {
                Company company = world.Call(realm, AurenholdUnits.Get(riders[i]), new Point(place.X + (i - 1) * 9, place.Z));
                company.Formation = Formation.Wedge;
                company.Morale = 95;
                company.LeavesAt = State.Tick + 75 * TicksPerSecond;
            }
            return true;
        }

        /// <summary>Where a burning shot falls. The picture asks for the same places.</summary>
        public static Point ShotPlace(ActivePower power, int shot)
        {
            double radius = Peoples.Find(power.Kind).Radius;
            double angle = shot * 2.39996 + power.Since * 0.37;
            double distance = radius * 0.85 * Math.Sqrt((shot + 0.4) / Shots);
            return new Point(power.Place.X + Math.Sin(angle) * distance, power.Place.Z + Math.Cos(angle) * distance);
        }

        /// <summary>Tick at which a shot lands, counted from the call.</summary>
        public static int ShotTick(int shot) => 12 + shot * 9;

        public static int ShotCount => Shots;

        /// <summary>Before the battle of a tick: blessings, powers on the ground, helpers who ride home.</summary>
        public void Step(List<Company> present, BattleSystem battle, Action<int, double> breakWall)
        {
            foreach (Company company in present)
            {
                company.Might = 1;
                company.Haste = 1;
                company.Breach = 1;
                company.Steady = false;
                if (company.Blessing < 0) continue;
                if (State.Tick >= company.BlessedUntil)
                {
                    company.Blessing = -1;
                    continue;
                }
                bool fury = company.Blessing == (int)PowerKind.Fury;
                company.Might = fury ? 1.6 : 1.35;
                company.Haste = fury ? 1.15 : 1;
                company.Breach = fury ? 1.3 : 2;
                company.Steady = fury;
            }
            foreach (ActivePower power in State.Powers) Work(power, present, battle, breakWall);
            State.Powers.RemoveAll(p => State.Tick >= p.Until);
            present.RemoveAll(c => c.Soldiers <= 0);
            foreach (Company company in present.FindAll(c => c.LeavesAt > 0 && State.Tick >= c.LeavesAt))
            {
                present.Remove(company);
                State.Army.RemoveAll(e => e.Company == company);
            }
        }

        private void Work(ActivePower power, List<Company> present, BattleSystem battle, Action<int, double> breakWall)
        {
            double radius = Peoples.Find(power.Kind).Radius;
            int age = (int)(State.Tick - power.Since);
            bool second = age % TicksPerSecond == 0;
            foreach (Company company in present)
            {
                if (company.Position.DistanceTo(power.Place) > radius) continue;
                bool enemy = State.Diplomacy.AtWar(power.RealmId, company.OwnerId);
                switch (power.Kind)
                {
                    case PowerKind.Frost when enemy:
                        company.Haste *= 0.5;
                        company.Might *= 0.67;
                        break;
                    case PowerKind.Roots when enemy:
                        company.Haste = 0;
                        if (second) battle.Smite(present, company, 5, power.RealmId);
                        break;
                    case PowerKind.Quake when enemy:
                        company.Haste = 0;
                        if (second) battle.Smite(present, company, 13, power.RealmId);
                        break;
                    case PowerKind.Spring when company.OwnerId == power.RealmId && second:
                        company.Wounds = Math.Max(0, company.Wounds - 6);
                        company.Morale = Math.Min(BattleSystem.MoraleCap(company), company.Morale + 3);
                        if (age % 30 == 0) Raise(company, 1);
                        break;
                }
            }
            if (power.Kind == PowerKind.Quake && second)
            {
                foreach (int id in EnemyBuildings(power, power.Place, radius)) breakWall(id, 130);
            }
            if (power.Kind != PowerKind.Broadside) return;
            for (int shot = 0; shot < Shots; shot += 1)
            {
                if (age != ShotTick(shot)) continue;
                Point place = ShotPlace(power, shot);
                foreach (Company company in present)
                {
                    double from = company.Position.DistanceTo(place);
                    if (from <= ShotReach && State.Diplomacy.AtWar(power.RealmId, company.OwnerId)) battle.Smite(present, company, 34 * (1 - from / ShotReach * 0.6), power.RealmId);
                }
                foreach (int id in EnemyBuildings(power, place, 4)) breakWall(id, 85);
            }
        }

        private List<int> EnemyBuildings(ActivePower power, Point place, double reach)
        {
            var found = new List<int>();
            foreach (Realm realm in State.Realms)
            {
                if (!State.Diplomacy.AtWar(power.RealmId, realm.Id)) continue;
                foreach (Building building in realm.Kingdom.Buildings)
                {
                    double dx = Math.Max(0, Math.Abs(place.X - building.X) - building.SizeX / 2);
                    double dz = Math.Max(0, Math.Abs(place.Z - building.Z) - building.SizeZ / 2);
                    if (dx * dx + dz * dz <= reach * reach) found.Add(building.Id);
                }
            }
            return found;
        }
    }
}
