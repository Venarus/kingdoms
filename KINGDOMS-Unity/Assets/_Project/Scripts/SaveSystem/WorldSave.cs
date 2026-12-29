using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Dynasty;
using Kingdoms.Military;
using Kingdoms.World;

namespace Kingdoms.SaveSystem
{
    /// <summary>Save of a whole campaign: kingdoms, courts, treaties, armies and news.</summary>
    public static class WorldSave
    {
        public const int Version = 3;
        private const uint Magic = 0x4B475744;

        public static byte[] Write(WorldState state)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    writer.Write(Magic);
                    writer.Write(Version);
                    writer.Write(state.Tick);
                    writer.Write(state.NextCompanyId);
                    WriteMatch(writer, state.Match);
                    WriteList(writer, state.Realms, WriteRealm);
                    WriteList(writer, state.Army, WriteArmy);
                    WriteDiplomacy(writer, state.Diplomacy);
                    WriteList(writer, state.Powers, (w, p) =>
                    {
                        w.Write((int)p.Kind);
                        w.Write(p.RealmId);
                        WritePoint(w, p.Place);
                        w.Write(p.Since);
                        w.Write(p.Until);
                    });
                    WriteList(writer, state.News, (w, n) =>
                    {
                        w.Write(n.Day);
                        w.Write(n.RealmId);
                        w.Write(n.Text);
                    });
                }
                return KingdomSave.Seal(stream.ToArray());
            }
        }

        public static WorldState Read(byte[] data, BuildingCatalog catalog)
        {
            using (BinaryReader reader = KingdomSave.Open(data, Magic, Version))
            {
                var state = new WorldState { Tick = reader.ReadInt64(), NextCompanyId = reader.ReadInt32() };
                state.Match = ReadMatch(reader);
                ReadList(reader, state.Realms, r => ReadRealm(r, catalog));
                ReadList(reader, state.Army, ReadArmy);
                ReadDiplomacy(reader, state.Diplomacy);
                ReadList(reader, state.Powers, r => new ActivePower { Kind = (PowerKind)r.ReadInt32(), RealmId = r.ReadInt32(), Place = ReadPoint(r), Since = r.ReadInt64(), Until = r.ReadInt64() });
                ReadList(reader, state.News, r => new WorldNews { Day = r.ReadInt32(), RealmId = r.ReadInt32(), Text = r.ReadString() });
                return state;
            }
        }

        private static void WriteMatch(BinaryWriter writer, MatchState match)
        {
            writer.Write(match != null);
            if (match == null) return;
            match.Settings.Write(writer);
            WriteList(writer, match.Banners, (w, b) =>
            {
                w.Write(b.Id);
                w.Write(b.Name);
                w.Write((int)b.Kind);
                WritePoint(w, b.Place);
                w.Write(b.OwnerId);
                w.Write(b.ClaimantId);
                w.Write(b.Progress);
            });
            writer.Write(match.Over);
            WriteList(writer, match.Winners, (w, id) => w.Write(id));
            writer.Write(match.HeldHours);
            writer.Write(match.HolderId);
        }

        private static MatchState ReadMatch(BinaryReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            var match = new MatchState { Settings = MatchSettings.Read(reader) };
            ReadList(reader, match.Banners, r => new Banner { Id = r.ReadInt32(), Name = r.ReadString(), Kind = (BannerKind)r.ReadInt32(), Place = ReadPoint(r), OwnerId = r.ReadInt32(), ClaimantId = r.ReadInt32(), Progress = r.ReadInt32() });
            match.Over = reader.ReadBoolean();
            ReadList(reader, match.Winners, r => r.ReadInt32());
            match.HeldHours = reader.ReadInt32();
            match.HolderId = reader.ReadInt32();
            return match;
        }

        private static void WriteRealm(BinaryWriter writer, Realm realm)
        {
            writer.Write(realm.Id);
            writer.Write(realm.Name);
            writer.Write((int)realm.Region);
            writer.Write((int)realm.Land);
            writer.Write(realm.Defeated);
            writer.Write(realm.OverlordId);
            writer.Write(realm.OccupiedHours);
            writer.Write(realm.Renown);
            foreach (long tick in realm.PowerReady) writer.Write(tick);
            writer.Write(realm.Ai != null);
            if (realm.Ai != null)
            {
                writer.Write(realm.Ai.Ambition);
                writer.Write(realm.Ai.Caution);
                writer.Write(realm.Ai.Honour);
                writer.Write(realm.Ai.Greed);
            }
            KingdomSave.WriteKingdom(writer, realm.Kingdom);
            DynastyState court = realm.Dynasty;
            writer.Write(court.RulerId);
            writer.Write(court.RegentId);
            writer.Write(court.RoyalHouseId);
            writer.Write(court.Legitimacy);
            writer.Write((int)court.Law);
            writer.Write(court.NextPersonId);
            foreach (int id in court.Council) writer.Write(id);
            WriteList(writer, court.Houses, (w, h) =>
            {
                w.Write(h.Id);
                w.Write(h.Name);
                w.Write(h.Power);
                w.Write(h.Loyalty);
            });
            WriteList(writer, court.People, (w, p) =>
            {
                w.Write(p.Name);
                w.Write(p.Female);
                foreach (int value in new[] { p.Id, p.BornDay, p.DiedDay, p.FatherId, p.MotherId, p.SpouseId, p.HouseId, (int)p.Trait, p.Rule, p.War, p.Speech, p.Trade }) w.Write(value);
            });
        }

        private static Realm ReadRealm(BinaryReader reader, BuildingCatalog catalog)
        {
            var realm = new Realm
            {
                Id = reader.ReadInt32(),
                Name = reader.ReadString(),
                Region = (RegionId)reader.ReadInt32(),
                Land = (RegionId)reader.ReadInt32(),
                Defeated = reader.ReadBoolean(),
                OverlordId = reader.ReadInt32(),
                OccupiedHours = reader.ReadInt32(),
                Renown = reader.ReadDouble(),
                PowerReady = new[] { reader.ReadInt64(), reader.ReadInt64() },
            };
            if (reader.ReadBoolean()) realm.Ai = new AiProfile { Ambition = reader.ReadInt32(), Caution = reader.ReadInt32(), Honour = reader.ReadInt32(), Greed = reader.ReadInt32() };
            realm.Kingdom = KingdomSave.ReadKingdom(reader, catalog);
            var court = new DynastyState
            {
                RulerId = reader.ReadInt32(),
                RegentId = reader.ReadInt32(),
                RoyalHouseId = reader.ReadInt32(),
                Legitimacy = reader.ReadInt32(),
                Law = (SuccessionLaw)reader.ReadInt32(),
                NextPersonId = reader.ReadInt32(),
            };
            for (int i = 0; i < court.Council.Length; i += 1) court.Council[i] = reader.ReadInt32();
            ReadList(reader, court.Houses, r => new NobleHouse { Id = r.ReadInt32(), Name = r.ReadString(), Power = r.ReadInt32(), Loyalty = r.ReadInt32() });
            ReadList(reader, court.People, r => new Person
            {
                Name = r.ReadString(),
                Female = r.ReadBoolean(),
                Id = r.ReadInt32(),
                BornDay = r.ReadInt32(),
                DiedDay = r.ReadInt32(),
                FatherId = r.ReadInt32(),
                MotherId = r.ReadInt32(),
                SpouseId = r.ReadInt32(),
                HouseId = r.ReadInt32(),
                Trait = (Trait)r.ReadInt32(),
                Rule = r.ReadInt32(),
                War = r.ReadInt32(),
                Speech = r.ReadInt32(),
                Trade = r.ReadInt32(),
            });
            realm.Dynasty = court;
            return realm;
        }

        private static void WriteArmy(BinaryWriter writer, ArmyEntry entry)
        {
            Company c = entry.Company;
            writer.Write((int)entry.Region);
            writer.Write(entry.TravelHours);
            writer.Write(c.Id);
            writer.Write(c.OwnerId);
            writer.Write(c.Definition.Id);
            WritePoint(writer, c.Position);
            WritePoint(writer, c.Destination);
            WritePoint(writer, c.AdvanceGoal);
            WritePoint(writer, c.HitPoint);
            foreach (double value in new[] { c.Facing, c.Wounds, c.Morale, c.Supply, c.RunUp, c.Rethink, c.Cooldown, c.HitIn, c.HitPower, c.HitFlank }) writer.Write(value);
            writer.Write(c.Strikes);
            writer.Write(c.HitTarget);
            writer.Write(c.HitsBuilding);
            writer.Write(c.Holding);
            writer.Write(c.Soldiers);
            writer.Write((int)c.Formation);
            writer.Write((int)c.Order);
            writer.Write(c.TargetId);
            writer.Write(c.Routing);
            writer.Write(c.Fighting);
            writer.Write(c.Blessing);
            writer.Write(c.BlessedUntil);
            writer.Write(c.LeavesAt);
            WriteList(writer, c.Path, WritePoint);
        }

        private static ArmyEntry ReadArmy(BinaryReader reader)
        {
            var entry = new ArmyEntry { Region = (RegionId)reader.ReadInt32(), TravelHours = reader.ReadInt32() };
            int id = reader.ReadInt32();
            int owner = reader.ReadInt32();
            var c = new Company(id, owner, AurenholdUnits.Get(reader.ReadString()), ReadPoint(reader))
            {
                Destination = ReadPoint(reader),
                AdvanceGoal = ReadPoint(reader),
                HitPoint = ReadPoint(reader),
                Facing = reader.ReadDouble(),
                Wounds = reader.ReadDouble(),
                Morale = reader.ReadDouble(),
                Supply = reader.ReadDouble(),
                RunUp = reader.ReadDouble(),
                Rethink = reader.ReadDouble(),
                Cooldown = reader.ReadDouble(),
                HitIn = reader.ReadDouble(),
                HitPower = reader.ReadDouble(),
                HitFlank = reader.ReadDouble(),
                Strikes = reader.ReadInt32(),
                HitTarget = reader.ReadInt32(),
                HitsBuilding = reader.ReadBoolean(),
                Holding = reader.ReadBoolean(),
                Soldiers = reader.ReadInt32(),
                Formation = (Formation)reader.ReadInt32(),
                Order = (OrderType)reader.ReadInt32(),
                TargetId = reader.ReadInt32(),
                Routing = reader.ReadBoolean(),
                Fighting = reader.ReadBoolean(),
                Blessing = reader.ReadInt32(),
                BlessedUntil = reader.ReadInt64(),
                LeavesAt = reader.ReadInt64(),
            };
            ReadList(reader, c.Path, ReadPoint);
            entry.Company = c;
            return entry;
        }

        private static void WriteDiplomacy(BinaryWriter writer, DiplomacyState state)
        {
            writer.Write(state.NextProposalId);
            WriteList(writer, state.Relations, (w, r) =>
            {
                foreach (int value in new[] { r.A, r.B, r.OpinionOfB, r.OpinionOfA, r.TruceUntilDay }) w.Write(value);
                w.Write(r.AtWar);
            });
            WriteList(writer, state.Treaties, (w, t) =>
            {
                foreach (int value in new[] { (int)t.Type, t.FromId, t.ToId, t.GoldPerDay, t.SinceDay }) w.Write(value);
            });
            WriteList(writer, state.Proposals, (w, p) =>
            {
                foreach (int value in new[] { p.Id, (int)p.Type, p.FromId, p.ToId, p.GoldPerDay, p.ExpiresDay }) w.Write(value);
            });
        }

        private static void ReadDiplomacy(BinaryReader reader, DiplomacyState state)
        {
            state.NextProposalId = reader.ReadInt32();
            ReadList(reader, state.Relations, r => new Relation { A = r.ReadInt32(), B = r.ReadInt32(), OpinionOfB = r.ReadInt32(), OpinionOfA = r.ReadInt32(), TruceUntilDay = r.ReadInt32(), AtWar = r.ReadBoolean() });
            ReadList(reader, state.Treaties, r => new Treaty { Type = (TreatyType)r.ReadInt32(), FromId = r.ReadInt32(), ToId = r.ReadInt32(), GoldPerDay = r.ReadInt32(), SinceDay = r.ReadInt32() });
            ReadList(reader, state.Proposals, r => new Proposal { Id = r.ReadInt32(), Type = (TreatyType)r.ReadInt32(), FromId = r.ReadInt32(), ToId = r.ReadInt32(), GoldPerDay = r.ReadInt32(), ExpiresDay = r.ReadInt32() });
        }

        private static void WritePoint(BinaryWriter writer, Point point)
        {
            writer.Write(point.X);
            writer.Write(point.Z);
        }

        private static Point ReadPoint(BinaryReader reader)
        {
            double x = reader.ReadDouble();
            return new Point(x, reader.ReadDouble());
        }

        private static void WriteList<T>(BinaryWriter writer, List<T> list, Action<BinaryWriter, T> write)
        {
            writer.Write(list.Count);
            foreach (T item in list) write(writer, item);
        }

        private static void ReadList<T>(BinaryReader reader, List<T> list, Func<BinaryReader, T> read)
        {
            for (int left = reader.ReadInt32(); left > 0; left -= 1) list.Add(read(reader));
        }
    }
}
