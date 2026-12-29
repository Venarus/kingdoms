using System;
using System.Collections.Generic;
using System.IO;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Dynasty;
using Kingdoms.Economy;
using Kingdoms.Military;
using Kingdoms.Population;
using Kingdoms.World;

namespace Kingdoms.Multiplayer
{
    public enum CommandType
    {
        Place,
        Upgrade,
        Repair,
        Demolish,
        TaxRate,
        BuilderQuota,
        Recruit,
        Disband,
        Move,
        AttackMove,
        Attack,
        Siege,
        Stop,
        Retreat,
        SetFormation,
        March,
        Propose,
        Accept,
        Refuse,
        BreakTreaty,
        DeclareWar,
        Buy,
        Sell,
        SetLaw,
        Appoint,
        Hold,
        Surrender,

        /// <summary>A is 0 or 1, X and Z the place.</summary>
        CastPower,
    }

    /// <summary>
    /// One decision of a player. Single player and multiplayer use the same commands; the server checks
    /// every one of them again, so a manipulated client can only ask, not cheat.
    /// </summary>
    public sealed class Command
    {
        public const int MaxCompanies = 64;

        public CommandType Type;
        public int RealmId;
        public int A;
        public int B;
        public double X;
        public double Z;
        public string Text = string.Empty;
        public int[] Companies = new int[0];

        public void Write(BinaryWriter writer)
        {
            writer.Write((byte)Type);
            writer.Write(RealmId);
            writer.Write(A);
            writer.Write(B);
            writer.Write(X);
            writer.Write(Z);
            writer.Write(Text);
            writer.Write((byte)Companies.Length);
            foreach (int id in Companies) writer.Write(id);
        }

        public static Command Read(BinaryReader reader)
        {
            var command = new Command
            {
                Type = (CommandType)reader.ReadByte(),
                RealmId = reader.ReadInt32(),
                A = reader.ReadInt32(),
                B = reader.ReadInt32(),
                X = reader.ReadDouble(),
                Z = reader.ReadDouble(),
                Text = reader.ReadString(),
            };
            int count = reader.ReadByte();
            if (count > MaxCompanies || command.Text.Length > 64 || !Enum.IsDefined(typeof(CommandType), command.Type) || !IsFinite(command.X) || !IsFinite(command.Z)) throw new InvalidDataException("Malformed command.");
            command.Companies = new int[count];
            for (int i = 0; i < count; i += 1) command.Companies[i] = reader.ReadInt32();
            return command;
        }

        /// <summary>Carries the command out if the rules allow it. Returns false when nothing happened.</summary>
        public bool Apply(WorldSimulation world)
        {
            Realm realm = world.State.Find(RealmId);
            if (realm == null || realm.Defeated) return false;
            KingdomState kingdom = realm.Kingdom;
            DiplomacyState diplomacy = world.State.Diplomacy;
            int day = world.State.Day;
            switch (Type)
            {
                case CommandType.Place:
                    if (!Known(world, Text)) return false;
                    return world.Place(RealmId, Text, X, Z, A == 1) == PlacementResult.Allowed;
                case CommandType.Upgrade:
                    Building house = kingdom.FindBuilding(A);
                    return house != null && ConstructionSystem.StartUpgrade(kingdom, world.Catalog, house);
                case CommandType.Repair:
                    Building damaged = kingdom.FindBuilding(A);
                    if (damaged == null || !damaged.IsWorking || damaged.Health >= damaged.Definition.MaxHealth) return false;
                    damaged.RepairOrdered = true;
                    return true;
                case CommandType.Demolish:
                    return world.Demolish(RealmId, A);
                case CommandType.TaxRate:
                    if (A < 0 || A > PopulationSystem.MaxTaxRate) return false;
                    kingdom.TaxRate = A;
                    return true;
                case CommandType.BuilderQuota:
                    if (A < 0 || A > 50) return false;
                    kingdom.BuilderQuota = A;
                    return true;
                case CommandType.Recruit:
                    return AurenholdUnits.Find(Text) != null && world.Recruit(RealmId, Text, out _) == RecruitResult.Recruited;
                case CommandType.CastPower:
                    return world.CastPower(RealmId, A, new Point(X, Z));
                case CommandType.Propose:
                    return Propose(world, diplomacy, day);
                case CommandType.Accept:
                case CommandType.Refuse:
                    Proposal proposal = diplomacy.Proposals.Find(p => p.Id == A && p.ToId == RealmId);
                    if (proposal == null) return false;
                    if (Type == CommandType.Accept) DiplomacySystem.Accept(diplomacy, proposal, day);
                    else DiplomacySystem.Refuse(diplomacy, proposal);
                    return true;
                case CommandType.BreakTreaty:
                    if (!Enum.IsDefined(typeof(TreatyType), A) || !IsOther(world, B)) return false;
                    Treaty treaty = diplomacy.Find((TreatyType)A, RealmId, B);
                    if (treaty == null) return false;
                    DiplomacySystem.Break(diplomacy, treaty, RealmId, world.State.RealmIds());
                    return true;
                case CommandType.DeclareWar:
                    if (!IsOther(world, A) || diplomacy.AtWar(RealmId, A)) return false;
                    world.DeclareWar(RealmId, A);
                    return true;
                case CommandType.Buy:
                case CommandType.Sell:
                    if (!Enum.IsDefined(typeof(ResourceType), A) || (ResourceType)A == ResourceType.Gold || B <= 0 || B > 1000) return false;
                    return (Type == CommandType.Buy ? MarketSystem.Buy(kingdom, (ResourceType)A, B) : MarketSystem.Sell(kingdom, (ResourceType)A, B)) > 0;
                case CommandType.SetLaw:
                    if (!Enum.IsDefined(typeof(SuccessionLaw), A)) return false;
                    realm.Dynasty.Law = (SuccessionLaw)A;
                    return true;
                case CommandType.Appoint:
                    Person person = realm.Dynasty.Find(B);
                    if (!Enum.IsDefined(typeof(Seat), A) || person == null || !person.Alive || person.Id == realm.Dynasty.RulerId || person.AgeAt(day) < DynastySystem.Adult) return false;
                    DynastySystem.Appoint(realm.Dynasty, (Seat)A, person, day);
                    return true;
                case CommandType.Surrender:
                    return world.Surrender(RealmId);
                default:
                    return Lead(world, realm);
            }
        }

        private bool Propose(WorldSimulation world, DiplomacyState diplomacy, int day)
        {
            if (!Enum.IsDefined(typeof(TreatyType), A) || !IsOther(world, B)) return false;
            var type = (TreatyType)A;
            if (DiplomacySystem.Obstacle(diplomacy, type, RealmId, B) != null) return false;
            DiplomacySystem.Propose(diplomacy, type, RealmId, B, day, type == TreatyType.Tribute ? 4 : 0);
            return true;
        }

        // Orders to companies. Only own companies on a map can receive them.
        private bool Lead(WorldSimulation world, Realm realm)
        {
            var group = new List<Company>();
            RegionId region = realm.Land;
            foreach (int id in Companies)
            {
                ArmyEntry entry = world.State.Army.Find(e => e.Company.Id == id);
                if (entry == null || entry.Company.OwnerId != RealmId || entry.TravelHours > 0) continue;
                if (group.Count > 0 && entry.Region != region) continue;
                region = entry.Region;
                group.Add(entry.Company);
            }
            if (group.Count == 0) return false;
            BattleSystem battle = world.Battle(region);
            switch (Type)
            {
                case CommandType.Move:
                case CommandType.AttackMove:
                    battle.OrderGroupMove(group, new Point(X, Z), Type == CommandType.AttackMove);
                    return true;
                case CommandType.Attack:
                    Company target = world.FindCompany(A);
                    if (target == null) return false;
                    group.ForEach(c => battle.OrderAttack(c, target));
                    return true;
                case CommandType.Siege:
                    group.ForEach(c => battle.OrderSiege(c, A));
                    return true;
                case CommandType.Hold:
                    group.ForEach(battle.OrderHold);
                    return true;
                case CommandType.Stop:
                    group.ForEach(battle.OrderStop);
                    return true;
                case CommandType.Retreat:
                    group.ForEach(c => battle.OrderRetreat(c, new Point(X, Z)));
                    return true;
                case CommandType.SetFormation:
                    if (!Enum.IsDefined(typeof(Formation), A)) return false;
                    group.ForEach(c => c.Formation = (Formation)A);
                    return true;
                case CommandType.March:
                    if (!Enum.IsDefined(typeof(RegionId), A)) return false;
                    return group.FindAll(c => world.March(c, (RegionId)A)).Count > 0;
                case CommandType.Disband:
                    return group.FindAll(world.Disband).Count > 0;
                default:
                    return false;
            }
        }

        private bool IsOther(WorldSimulation world, int id) => id != RealmId && world.State.Find(id) != null;

        private static bool Known(WorldSimulation world, string id)
        {
            foreach (BuildingDefinition definition in world.Catalog.All)
            {
                if (definition.Id == id) return true;
            }
            return false;
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && Math.Abs(value) < 1e6;
    }
}
