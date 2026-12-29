using System;
using System.Collections.Generic;

namespace Kingdoms.Diplomacy
{
    public enum TreatyType
    {
        TradeAgreement,
        NonAggression,
        Alliance,
        BorderAgreement,
        MilitaryAccess,
        Tribute,
        Peace,
        JointDefence,
    }

    public sealed class Treaty
    {
        public TreatyType Type;
        public int FromId;
        public int ToId;

        /// <summary>Tribute: gold per day from FromId to ToId.</summary>
        public int GoldPerDay;
        public int SinceDay;

        public bool Binds(int a, int b)
        {
            return (FromId == a && ToId == b) || (FromId == b && ToId == a);
        }
    }

    public sealed class Proposal
    {
        public int Id;
        public TreatyType Type;
        public int FromId;
        public int ToId;
        public int GoldPerDay;
        public int ExpiresDay;
    }

    /// <summary>How two kingdoms stand to each other. A is always the smaller id.</summary>
    public sealed class Relation
    {
        public int A;
        public int B;

        /// <summary>-100 to 100, what A thinks of B.</summary>
        public int OpinionOfB;
        public int OpinionOfA;
        public bool AtWar;
        public int TruceUntilDay = -1;
    }

    public sealed class DiplomacyState
    {
        public List<Relation> Relations { get; } = new List<Relation>();

        public List<Treaty> Treaties { get; } = new List<Treaty>();

        public List<Proposal> Proposals { get; } = new List<Proposal>();

        public int NextProposalId { get; set; } = 1;

        public Relation Between(int a, int b)
        {
            if (a == b) throw new ArgumentException("A kingdom has no relation to itself");
            int low = Math.Min(a, b);
            int high = Math.Max(a, b);
            Relation relation = Relations.Find(r => r.A == low && r.B == high);
            if (relation == null)
            {
                relation = new Relation { A = low, B = high };
                Relations.Add(relation);
            }
            return relation;
        }

        public int Opinion(int of, int about)
        {
            Relation relation = Between(of, about);
            return of < about ? relation.OpinionOfB : relation.OpinionOfA;
        }

        public void ChangeOpinion(int of, int about, int change)
        {
            Relation relation = Between(of, about);
            int value = Math.Max(-100, Math.Min(100, Opinion(of, about) + change));
            if (of < about) relation.OpinionOfB = value;
            else relation.OpinionOfA = value;
        }

        public bool AtWar(int a, int b)
        {
            return a != b && Between(a, b).AtWar;
        }

        public Treaty Find(TreatyType type, int a, int b)
        {
            return Treaties.Find(t => t.Type == type && t.Binds(a, b));
        }
    }

    /// <summary>What the receiving court knows and cares about when it judges a proposal.</summary>
    public sealed class CourtView
    {
        public int Honour = 50;
        public int Ambition = 50;
        public int Caution = 50;
        public int Greed = 50;
        public double OwnStrength = 1;
        public double OtherStrength = 1;
        public int CommonEnemies;
        public bool Neighbours = true;

        /// <summary>Skill of the envoy, 0 to 10.</summary>
        public int EnvoySkill;
    }

    public sealed class Judgement
    {
        public int Score;
        public List<string> Reasons { get; } = new List<string>();

        public bool Accepts => Score > 0;

        internal void Add(int points, string reason)
        {
            if (points == 0) return;
            Score += points;
            Reasons.Add($"{reason} {(points > 0 ? "+" : string.Empty)}{points}");
        }
    }

    public static class DiplomacySystem
    {
        public const int TruceDays = 15;
        public const int ProposalDays = 3;
        public const int TradeIncome = 3;

        /// <summary>Reasoned answer of a court. No dice: the same situation gives the same answer.</summary>
        public static Judgement Judge(DiplomacyState state, Proposal proposal, CourtView view)
        {
            var result = new Judgement();
            int opinion = state.Opinion(proposal.ToId, proposal.FromId);
            double ratio = view.OtherStrength / Math.Max(view.OwnStrength, 1);
            result.Add(view.EnvoySkill, "Skilled envoy");
            switch (proposal.Type)
            {
                case TreatyType.TradeAgreement:
                    result.Add(opinion / 2, "Opinion of the other kingdom");
                    result.Add(view.Greed / 5 + 5, "Profit from trade");
                    break;
                case TreatyType.NonAggression:
                    result.Add(opinion / 2, "Opinion of the other kingdom");
                    result.Add((int)Math.Max(-25, Math.Min(25, (ratio - 1) * 25)), "Balance of power");
                    result.Add((view.Caution - view.Ambition) / 4, "Character of the ruler");
                    break;
                case TreatyType.Alliance:
                case TreatyType.JointDefence:
                    result.Add(opinion / 2 - (proposal.Type == TreatyType.Alliance ? 25 : 15), "Trust needed for a pact");
                    result.Add(view.CommonEnemies * 25, "Common enemies");
                    result.Add((int)Math.Max(-20, Math.Min(15, (ratio - 0.8) * 25)), "Value as an ally");
                    break;
                case TreatyType.BorderAgreement:
                    result.Add(opinion / 3 + 5, "Opinion of the other kingdom");
                    result.Add(view.Neighbours ? view.Caution / 10 : -30, view.Neighbours ? "Quiet borders" : "No common border");
                    result.Add(-view.Ambition / 8, "Claims beyond the border");
                    break;
                case TreatyType.MilitaryAccess:
                    result.Add(opinion / 2 - 20, "Foreign soldiers in the country");
                    result.Add(state.Find(TreatyType.Alliance, proposal.FromId, proposal.ToId) != null ? 35 : 0, "Allied army");
                    result.Add(view.CommonEnemies * 15, "Common enemies");
                    break;
                case TreatyType.Tribute:
                    // FromId demands gold from ToId.
                    result.Add((int)Math.Min(60, (ratio - 1.8) * 30), "Fear of their army");
                    result.Add(view.Caution / 5 - view.Honour / 4, "Character of the ruler");
                    result.Add(-proposal.GoldPerDay * 2, "Price");
                    break;
                case TreatyType.Peace:
                    result.Add((int)Math.Max(-40, Math.Min(50, (ratio - 0.9) * 40)), "Course of the war");
                    result.Add((view.Caution - view.Ambition) / 4 + 5, "Character of the ruler");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(proposal));
            }
            return result;
        }

        /// <summary>Null when the treaty is possible, otherwise the reason why not.</summary>
        public static string Obstacle(DiplomacyState state, TreatyType type, int from, int to)
        {
            if (from == to) return "A treaty needs two kingdoms.";
            bool war = state.AtWar(from, to);
            if (type == TreatyType.Peace) return war ? null : "The kingdoms are not at war.";
            if (war) return "The kingdoms are at war.";
            return state.Find(type, from, to) != null ? "This treaty is already in force." : null;
        }

        public static Proposal Propose(DiplomacyState state, TreatyType type, int from, int to, int day, int goldPerDay = 0)
        {
            string obstacle = Obstacle(state, type, from, to);
            if (obstacle != null) throw new InvalidOperationException(obstacle);
            state.Proposals.RemoveAll(p => p.Type == type && p.FromId == from && p.ToId == to);
            var proposal = new Proposal { Id = state.NextProposalId++, Type = type, FromId = from, ToId = to, GoldPerDay = goldPerDay, ExpiresDay = day + ProposalDays };
            state.Proposals.Add(proposal);
            return proposal;
        }

        public static void Accept(DiplomacyState state, Proposal proposal, int day)
        {
            state.Proposals.Remove(proposal);
            if (Obstacle(state, proposal.Type, proposal.FromId, proposal.ToId) != null) return;
            if (proposal.Type == TreatyType.Peace)
            {
                MakePeace(state, proposal.FromId, proposal.ToId, day);
                return;
            }
            bool tribute = proposal.Type == TreatyType.Tribute;
            state.Treaties.Add(new Treaty
            {
                Type = proposal.Type,
                // Tribute flows from the one who was asked to the one who demanded it.
                FromId = tribute ? proposal.ToId : proposal.FromId,
                ToId = tribute ? proposal.FromId : proposal.ToId,
                GoldPerDay = proposal.GoldPerDay,
                SinceDay = day,
            });
            int gain = tribute ? -15 : proposal.Type == TreatyType.Alliance ? 20 : 8;
            state.ChangeOpinion(proposal.ToId, proposal.FromId, gain);
            state.ChangeOpinion(proposal.FromId, proposal.ToId, tribute ? 5 : gain);
        }

        public static void Refuse(DiplomacyState state, Proposal proposal)
        {
            state.Proposals.Remove(proposal);
            state.ChangeOpinion(proposal.FromId, proposal.ToId, -3);
        }

        /// <summary>Ends a treaty. Broken pacts cost respect everywhere.</summary>
        public static void Break(DiplomacyState state, Treaty treaty, int breakerId, IEnumerable<int> allKingdoms)
        {
            if (!state.Treaties.Remove(treaty)) return;
            int other = treaty.FromId == breakerId ? treaty.ToId : treaty.FromId;
            bool pact = treaty.Type == TreatyType.Alliance || treaty.Type == TreatyType.NonAggression || treaty.Type == TreatyType.JointDefence;
            state.ChangeOpinion(other, breakerId, pact ? -40 : -15);
            if (!pact) return;
            foreach (int id in allKingdoms)
            {
                if (id != breakerId && id != other) state.ChangeOpinion(id, breakerId, -12);
            }
        }

        /// <summary>
        /// Starts a war and returns every kingdom that joins the defender.
        /// Allies of the attacker decide for themselves; defensive pacts bind at once.
        /// </summary>
        public static List<int> DeclareWar(DiplomacyState state, int attacker, int defender, int day, IReadOnlyList<int> allKingdoms)
        {
            Relation relation = state.Between(attacker, defender);
            if (relation.AtWar) throw new InvalidOperationException("The kingdoms are already at war.");
            if (relation.TruceUntilDay > day)
            {
                foreach (int id in allKingdoms)
                {
                    if (id != attacker) state.ChangeOpinion(id, attacker, -15);
                }
            }
            StartWar(state, attacker, defender, allKingdoms);
            var joined = new List<int>();
            foreach (int id in allKingdoms)
            {
                if (id == attacker || id == defender || state.AtWar(id, attacker)) continue;
                bool bound = state.Find(TreatyType.Alliance, id, defender) != null || state.Find(TreatyType.JointDefence, id, defender) != null;
                if (!bound || state.Find(TreatyType.Alliance, id, attacker) != null) continue;
                StartWar(state, id, attacker, allKingdoms);
                joined.Add(id);
            }
            return joined;
        }

        public static void MakePeace(DiplomacyState state, int a, int b, int day)
        {
            Relation relation = state.Between(a, b);
            relation.AtWar = false;
            relation.TruceUntilDay = day + TruceDays;
            state.Proposals.RemoveAll(p => p.Type == TreatyType.Peace && ((p.FromId == a && p.ToId == b) || (p.FromId == b && p.ToId == a)));
        }

        /// <summary>Opinions drift towards what the treaties justify; old proposals expire.</summary>
        public static void Daily(DiplomacyState state, int day)
        {
            state.Proposals.RemoveAll(p => p.ExpiresDay < day);
            foreach (Relation relation in state.Relations)
            {
                int goal = relation.AtWar ? -60 : 0;
                foreach (Treaty treaty in state.Treaties)
                {
                    if (!treaty.Binds(relation.A, relation.B)) continue;
                    goal += treaty.Type == TreatyType.Alliance ? 40 : treaty.Type == TreatyType.Tribute ? -20 : 15;
                }
                relation.OpinionOfB += Math.Sign(goal - relation.OpinionOfB);
                relation.OpinionOfA += Math.Sign(goal - relation.OpinionOfA);
            }
        }

        private static void StartWar(DiplomacyState state, int a, int b, IEnumerable<int> allKingdoms)
        {
            foreach (Treaty treaty in state.Treaties.FindAll(t => t.Binds(a, b))) Break(state, treaty, a, allKingdoms);
            Relation relation = state.Between(a, b);
            relation.AtWar = true;
            state.ChangeOpinion(b, a, -30);
            state.Proposals.RemoveAll(p => (p.FromId == a && p.ToId == b) || (p.FromId == b && p.ToId == a));
        }
    }
}
