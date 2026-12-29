using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.Dynasty
{
    public enum Trait
    {
        Just,
        Cruel,
        Brave,
        Cautious,
        Greedy,
        Generous,
        Scholar,
        Ambitious,
    }

    public enum Seat
    {
        Steward,
        Marshal,
        Chancellor,
        Treasurer,
    }

    public enum SuccessionLaw
    {
        EldestChild,
        Elective,
    }

    public sealed class Person
    {
        public const int None = -1;

        public int Id;
        public string Name;
        public bool Female;
        public int BornDay;
        public int DiedDay = None;
        public int FatherId = None;
        public int MotherId = None;
        public int SpouseId = None;
        public int HouseId;
        public Trait Trait;
        public int Rule;
        public int War;
        public int Speech;
        public int Trade;

        public bool Alive => DiedDay == None;

        public int AgeAt(int day)
        {
            return (day - BornDay) / DynastySystem.DaysPerYear;
        }
    }

    public sealed class NobleHouse
    {
        public int Id;
        public string Name;

        /// <summary>Share of land and soldiers, 0 to 100.</summary>
        public int Power;

        /// <summary>0 plots against the crown, 100 stands with it.</summary>
        public int Loyalty;
    }

    public sealed class DynastyState
    {
        public int RulerId { get; set; } = Person.None;

        public int RegentId { get; set; } = Person.None;

        public int RoyalHouseId { get; set; }

        /// <summary>0 to 100. How far the people and the nobles accept the ruler.</summary>
        public int Legitimacy { get; set; } = 70;

        public SuccessionLaw Law { get; set; }

        public int NextPersonId { get; set; } = 1;

        public List<Person> People { get; } = new List<Person>();

        public List<NobleHouse> Houses { get; } = new List<NobleHouse>();

        /// <summary>Person id for each seat of the council.</summary>
        public int[] Council { get; } = { Person.None, Person.None, Person.None, Person.None };

        public Person Find(int id)
        {
            return id == Person.None ? null : People.Find(p => p.Id == id);
        }

        public Person Ruler => Find(RulerId);

        public NobleHouse House(int id)
        {
            return Houses.Find(h => h.Id == id);
        }
    }

    /// <summary>Births, deaths, marriages, succession, council and the temper of the noble houses.</summary>
    public static class DynastySystem
    {
        /// <summary>A year is short, so that a campaign spans generations.</summary>
        public const int DaysPerYear = 12;
        public const int Adult = 16;

        private static readonly string[] Men = { "Aldric", "Berengar", "Corvin", "Edmar", "Falk", "Gerold", "Hadrian", "Ivo", "Leoric", "Merek", "Osric", "Roland", "Tancred", "Ulric", "Wendel" };
        private static readonly string[] Women = { "Adela", "Brunhild", "Cecily", "Edith", "Gisela", "Helena", "Isolde", "Linota", "Mathild", "Odila", "Rowena", "Sigrun", "Theda", "Ysmay", "Wynna" };

        public static DynastyState Found(DeterministicRandom random, string royalHouse, IReadOnlyList<string> nobleHouses, int day)
        {
            var state = new DynastyState();
            state.Houses.Add(new NobleHouse { Id = 0, Name = royalHouse, Power = 50, Loyalty = 100 });
            for (int i = 0; i < nobleHouses.Count; i += 1)
            {
                state.Houses.Add(new NobleHouse { Id = i + 1, Name = nobleHouses[i], Power = random.Range(15, 40), Loyalty = random.Range(45, 75) });
            }
            Person ruler = Create(state, random, 0, day, random.Range(30, 42), random.Range(0, 2) == 0);
            state.RulerId = ruler.Id;
            Person consort = Create(state, random, 1, day, random.Range(26, 36), !ruler.Female);
            Marry(ruler, consort);
            for (int i = random.Range(1, 4); i > 0; i -= 1)
            {
                Person child = Create(state, random, 0, day, random.Range(2, 14), random.Range(0, 2) == 0);
                child.FatherId = ruler.Female ? consort.Id : ruler.Id;
                child.MotherId = ruler.Female ? ruler.Id : consort.Id;
            }
            foreach (NobleHouse house in state.Houses)
            {
                if (house.Id == state.RoyalHouseId) continue;
                Create(state, random, house.Id, day, random.Range(28, 50), false);
                Create(state, random, house.Id, day, random.Range(18, 40), true);
            }
            for (int seat = 0; seat < state.Council.Length; seat += 1) FillSeat(state, (Seat)seat, day);
            return state;
        }

        /// <summary>One day in the life of the court. Returns what is worth telling.</summary>
        public static List<string> Daily(DynastyState state, DeterministicRandom random, int day, int averageHappiness, int taxRate)
        {
            var news = new List<string>();
            foreach (Person person in new List<Person>(state.People))
            {
                if (!person.Alive) continue;
                if (random.Range(0, 100000) < DeathRisk(person.AgeAt(day))) Die(state, person, day, news);
            }
            Births(state, random, day, news);
            Weddings(state, random, day, news);

            int trust = (averageHappiness - 50) / 25;
            Person ruler = state.Ruler;
            if (ruler != null && day % 3 == 0)
            {
                int goal = 45 + ruler.Rule * 4 + (ruler.Trait == Trait.Just ? 8 : ruler.Trait == Trait.Cruel ? -12 : 0) + (state.RegentId != Person.None ? -10 : 0);
                state.Legitimacy = Limit(state.Legitimacy + Math.Sign(goal - state.Legitimacy) + trust);
                foreach (NobleHouse house in state.Houses)
                {
                    if (house.Id == state.RoyalHouseId) continue;
                    int wish = state.Legitimacy + (HasSeat(state, house.Id) ? 15 : -10) - (taxRate - 1) * 12;
                    house.Loyalty = Limit(house.Loyalty + Math.Sign(wish - house.Loyalty) * 2);
                }
            }
            for (int seat = 0; seat < state.Council.Length; seat += 1)
            {
                if (state.Find(state.Council[seat])?.Alive != true) FillSeat(state, (Seat)seat, day);
            }
            Person regent = state.Find(state.RegentId);
            if (ruler != null && state.RegentId != Person.None && ruler.AgeAt(day) >= Adult)
            {
                news.Add($"{ruler.Name} comes of age. {regent?.Name} lays down the regency.");
                state.RegentId = Person.None;
            }
            return news;
        }

        /// <summary>Living heirs in order of succession.</summary>
        public static List<Person> Heirs(DynastyState state, int day)
        {
            Person ruler = state.Ruler;
            var result = new List<Person>();
            if (ruler == null) return result;
            if (state.Law == SuccessionLaw.Elective)
            {
                result.AddRange(state.People.FindAll(p => p.Alive && p.Id != ruler.Id && p.HouseId == state.RoyalHouseId && p.AgeAt(day) >= Adult));
                result.Sort((a, b) => Fitness(a) != Fitness(b) ? Fitness(b).CompareTo(Fitness(a)) : a.Id.CompareTo(b.Id));
            }
            AddLine(state, ruler, result);
            // Brothers and sisters after the own line.
            var siblings = state.People.FindAll(p => p.Id != ruler.Id && ruler.FatherId != Person.None && p.FatherId == ruler.FatherId);
            siblings.Sort(ByAge);
            foreach (Person sibling in siblings)
            {
                if (sibling.Alive && !result.Contains(sibling)) result.Add(sibling);
                AddLine(state, sibling, result);
            }
            return result;
        }

        public static void Appoint(DynastyState state, Seat seat, Person person, int day)
        {
            if (!person.Alive || person.AgeAt(day) < Adult) throw new ArgumentException("Only living adults can sit on the council.");
            for (int i = 0; i < state.Council.Length; i += 1)
            {
                if (state.Council[i] == person.Id) state.Council[i] = Person.None;
            }
            Person former = state.Find(state.Council[(int)seat]);
            state.Council[(int)seat] = person.Id;
            NobleHouse gained = state.House(person.HouseId);
            if (gained != null) gained.Loyalty = Limit(gained.Loyalty + 10);
            NobleHouse lost = former == null ? null : state.House(former.HouseId);
            if (lost != null && lost != gained) lost.Loyalty = Limit(lost.Loyalty - 8);
        }

        public static int Skill(DynastyState state, Seat seat)
        {
            Person person = state.Find(state.Council[(int)seat]);
            return person == null ? 0 : SkillFor(person, seat);
        }

        public static void Marry(Person a, Person b)
        {
            if (a.SpouseId != Person.None || b.SpouseId != Person.None) throw new ArgumentException("Both must be unmarried.");
            a.SpouseId = b.Id;
            b.SpouseId = a.Id;
        }

        /// <summary>Kills a person, for age, battle or murder, and settles the succession.</summary>
        public static void Die(DynastyState state, Person person, int day, List<string> news)
        {
            List<Person> heirs = person.Id == state.RulerId ? Heirs(state, day) : null;
            person.DiedDay = day;
            Person spouse = state.Find(person.SpouseId);
            if (spouse != null) spouse.SpouseId = Person.None;
            person.SpouseId = Person.None;
            if (person.Id == state.RegentId) state.RegentId = Person.None;
            if (heirs != null) Succeed(state, person, heirs, day, news);
            else if (person.HouseId == state.RoyalHouseId) news.Add($"{person.Name} of the royal house has died, aged {person.AgeAt(day)}.");
            if (state.Ruler != null && state.Ruler.AgeAt(day) < Adult && state.RegentId == Person.None) state.RegentId = ChooseRegent(state, day);
        }

        private static void Succeed(DynastyState state, Person dead, List<Person> heirs, int day, List<string> news)
        {
            if (heirs.Count > 0)
            {
                Person heir = heirs[0];
                state.RulerId = heir.Id;
                bool child = heir.FatherId == dead.Id || heir.MotherId == dead.Id;
                state.Legitimacy = Limit(state.Legitimacy / 2 + (child ? 32 : 18) + heir.Rule);
                news.Add($"{dead.Name} is dead. {heir.Name} takes the throne at the age of {heir.AgeAt(day)}.");
                if (heir.AgeAt(day) < Adult) news.Add($"{heir.Name} is too young to rule. A regency begins.");
                return;
            }
            // The royal line has ended: the strongest house takes the crown.
            NobleHouse strongest = null;
            foreach (NobleHouse house in state.Houses)
            {
                bool hasLeader = state.People.Exists(p => p.Alive && p.HouseId == house.Id && p.AgeAt(day) >= Adult);
                if (house.Id != state.RoyalHouseId && hasLeader && (strongest == null || house.Power > strongest.Power)) strongest = house;
            }
            if (strongest == null)
            {
                state.RulerId = Person.None;
                news.Add($"{dead.Name} is dead and nobody is left to claim the throne.");
                return;
            }
            List<Person> leaders = state.People.FindAll(p => p.Alive && p.HouseId == strongest.Id && p.AgeAt(day) >= Adult);
            leaders.Sort((a, b) => Fitness(a) != Fitness(b) ? Fitness(b).CompareTo(Fitness(a)) : a.Id.CompareTo(b.Id));
            state.RoyalHouseId = strongest.Id;
            state.RulerId = leaders[0].Id;
            state.Legitimacy = 25;
            strongest.Loyalty = 100;
            news.Add($"{dead.Name} died without an heir. House {strongest.Name} seizes the crown for {leaders[0].Name}.");
        }

        private static int ChooseRegent(DynastyState state, int day)
        {
            Person ruler = state.Ruler;
            Person best = null;
            foreach (Person person in state.People)
            {
                if (!person.Alive || person.Id == ruler.Id || person.AgeAt(day) < Adult) continue;
                bool parent = person.Id == ruler.MotherId || person.Id == ruler.FatherId;
                if (parent) return person.Id;
                if (best == null || person.Rule > best.Rule) best = person;
            }
            return best?.Id ?? Person.None;
        }

        private static void Births(DynastyState state, DeterministicRandom random, int day, List<string> news)
        {
            foreach (Person mother in state.People.FindAll(p => p.Alive && p.Female && p.SpouseId != Person.None))
            {
                int age = mother.AgeAt(day);
                if (age < 18 || age > 42) continue;
                int children = state.People.FindAll(p => p.MotherId == mother.Id && p.Alive).Count;
                if (random.Range(0, 1000) >= 24 / (children + 1)) continue;
                Person father = state.Find(mother.SpouseId);
                bool royal = mother.HouseId == state.RoyalHouseId || father.HouseId == state.RoyalHouseId;
                Person child = Create(state, random, royal ? state.RoyalHouseId : father.HouseId, day, 0, random.Range(0, 2) == 0);
                child.FatherId = father.Id;
                child.MotherId = mother.Id;
                child.Rule = Inherit(random, father.Rule, mother.Rule);
                child.War = Inherit(random, father.War, mother.War);
                child.Speech = Inherit(random, father.Speech, mother.Speech);
                child.Trade = Inherit(random, father.Trade, mother.Trade);
                if (royal) news.Add($"A {(child.Female ? "daughter" : "son")} is born to the royal house: {child.Name}.");
            }
        }

        private static void Weddings(DynastyState state, DeterministicRandom random, int day, List<string> news)
        {
            foreach (Person person in state.People.FindAll(p => p.Alive && p.SpouseId == Person.None && p.AgeAt(day) >= 18 && p.AgeAt(day) < 45))
            {
                if (person.SpouseId != Person.None || random.Range(0, 100) >= 4) continue;
                Person match = state.People.Find(p => p.Alive && p.SpouseId == Person.None && p.Female != person.Female && p.HouseId != person.HouseId && p.AgeAt(day) >= 18 && Math.Abs(p.BornDay - person.BornDay) < 12 * DaysPerYear);
                if (match == null) continue;
                Marry(person, match);
                NobleHouse ally = person.HouseId == state.RoyalHouseId ? state.House(match.HouseId) : match.HouseId == state.RoyalHouseId ? state.House(person.HouseId) : null;
                if (ally == null) continue;
                ally.Loyalty = Limit(ally.Loyalty + 20);
                news.Add($"{person.Name} and {match.Name} marry. House {ally.Name} draws closer to the crown.");
            }
        }

        private static Person Create(DynastyState state, DeterministicRandom random, int houseId, int day, int age, bool female)
        {
            string[] names = female ? Women : Men;
            var person = new Person
            {
                Id = state.NextPersonId++,
                Name = names[random.Range(0, names.Length)],
                Female = female,
                BornDay = day - age * DaysPerYear - random.Range(0, DaysPerYear),
                HouseId = houseId,
                Trait = (Trait)random.Range(0, 8),
                Rule = random.Range(1, 11),
                War = random.Range(1, 11),
                Speech = random.Range(1, 11),
                Trade = random.Range(1, 11),
            };
            state.People.Add(person);
            return person;
        }

        private static void FillSeat(DynastyState state, Seat seat, int day)
        {
            Person best = null;
            foreach (Person person in state.People)
            {
                if (!person.Alive || person.Id == state.RulerId || person.AgeAt(day) < Adult || Array.IndexOf(state.Council, person.Id) >= 0) continue;
                if (best == null || SkillFor(person, seat) > SkillFor(best, seat)) best = person;
            }
            state.Council[(int)seat] = best?.Id ?? Person.None;
        }

        private static void AddLine(DynastyState state, Person parent, List<Person> result)
        {
            var children = state.People.FindAll(p => p.FatherId == parent.Id || p.MotherId == parent.Id);
            children.Sort(ByAge);
            foreach (Person child in children)
            {
                if (child.Alive && !result.Contains(child)) result.Add(child);
                AddLine(state, child, result);
            }
        }

        private static bool HasSeat(DynastyState state, int houseId)
        {
            foreach (int id in state.Council)
            {
                if (state.Find(id)?.HouseId == houseId) return true;
            }
            return false;
        }

        private static int SkillFor(Person person, Seat seat)
        {
            switch (seat)
            {
                case Seat.Marshal: return person.War;
                case Seat.Chancellor: return person.Speech;
                case Seat.Treasurer: return person.Trade;
                default: return person.Rule;
            }
        }

        // Chance per day in 1/100000.
        private static int DeathRisk(int age)
        {
            if (age < 3) return 120;
            if (age < 40) return 25;
            if (age < 55) return 120;
            return age < 70 ? 520 : 1900;
        }

        private static int Inherit(DeterministicRandom random, int a, int b)
        {
            return Math.Max(1, Math.Min(10, (a + b) / 2 + random.Range(-3, 4)));
        }

        private static int Fitness(Person person)
        {
            return person.Rule * 2 + person.War + person.Speech;
        }

        private static int ByAge(Person a, Person b)
        {
            return a.BornDay != b.BornDay ? a.BornDay.CompareTo(b.BornDay) : a.Id.CompareTo(b.Id);
        }

        private static int Limit(int value)
        {
            return Math.Max(0, Math.Min(100, value));
        }
    }
}
