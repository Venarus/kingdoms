using System;
using System.IO;
using System.Text;
using Kingdoms.Core;

namespace Kingdoms.SaveSystem
{
    /// <summary>Versioned binary save with a checksum. Equal states give equal bytes.</summary>
    public static class KingdomSave
    {
        public const int Version = 3;
        private const uint Magic = 0x4B474453;

        public static byte[] Write(KingdomState state)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    writer.Write(Magic);
                    writer.Write(Version);
                    WriteKingdom(writer, state);
                }
                return Seal(stream.ToArray());
            }
        }

        internal static void WriteKingdom(BinaryWriter writer, KingdomState state)
        {
            writer.Write(state.Name);
            writer.Write(state.Random.State);
            writer.Write(state.Hour);
            writer.Write(state.TaxRate);
            writer.Write(state.BuilderQuota);
            writer.Write(state.StockLimit);
            writer.Write(state.TradeCapacity);
            writer.Write(state.TaxBonusPercent);
            writer.Write(state.HappinessBonus);
            writer.Write(state.Gold);
            writer.Write(state.Newcomers);
            writer.Write(state.NextId);
            foreach (long[] totals in new[] { state.Produced, state.Consumed, state.Lost })
            {
                foreach (long value in totals) writer.Write(value);
            }
            writer.Write(state.Buildings.Count);
            foreach (Building building in state.Buildings) WriteBuilding(writer, building);
            writer.Write(state.Citizens.Count);
            foreach (Citizen citizen in state.Citizens)
            {
                writer.Write(citizen.Id);
                writer.Write(citizen.HomeId);
                writer.Write(citizen.WorkplaceId);
                writer.Write((int)citizen.Occupation);
                writer.Write((int)citizen.Activity);
                writer.Write(citizen.Hunger);
                writer.Write(citizen.Happiness);
            }
            writer.Write(state.Shipments.Count);
            foreach (Shipment shipment in state.Shipments)
            {
                writer.Write(shipment.CarrierId);
                writer.Write(shipment.TargetId);
                writer.Write((int)shipment.Type);
                writer.Write(shipment.Amount);
                writer.Write(shipment.HoursLeft);
            }
        }

        internal static byte[] Seal(byte[] body)
        {
            byte[] result = new byte[body.Length + 4];
            Buffer.BlockCopy(body, 0, result, 0, body.Length);
            Buffer.BlockCopy(BitConverter.GetBytes(Checksum(body, body.Length)), 0, result, body.Length, 4);
            return result;
        }

        internal static BinaryReader Open(byte[] data, uint magic, int expected)
        {
            if (data.Length < 12 || BitConverter.ToUInt32(data, data.Length - 4) != Checksum(data, data.Length - 4))
            {
                throw new InvalidDataException("The save file is damaged.");
            }
            var reader = new BinaryReader(new MemoryStream(data, 0, data.Length - 4), Encoding.UTF8);
            if (reader.ReadUInt32() != magic) throw new InvalidDataException("This is not a KINGDOMS save file.");
            int version = reader.ReadInt32();
            if (version != expected) throw new InvalidDataException($"Save version {version} is not supported.");
            return reader;
        }

        public static KingdomState Read(byte[] data, BuildingCatalog catalog)
        {
            using (BinaryReader reader = Open(data, Magic, Version)) return ReadKingdom(reader, catalog);
        }

        internal static KingdomState ReadKingdom(BinaryReader reader, BuildingCatalog catalog)
        {
            string name = reader.ReadString();
            var state = new KingdomState(name, reader.ReadUInt64())
            {
                Hour = reader.ReadInt64(),
                TaxRate = reader.ReadInt32(),
                BuilderQuota = reader.ReadInt32(),
                StockLimit = reader.ReadInt32(),
                TradeCapacity = reader.ReadInt32(),
                TaxBonusPercent = reader.ReadInt32(),
                HappinessBonus = reader.ReadInt32(),
                Gold = reader.ReadInt32(),
                Newcomers = reader.ReadInt32(),
                NextId = reader.ReadInt32(),
            };
            foreach (long[] totals in new[] { state.Produced, state.Consumed, state.Lost })
            {
                for (int i = 0; i < totals.Length; i += 1) totals[i] = reader.ReadInt64();
            }
            for (int left = reader.ReadInt32(); left > 0; left -= 1) state.Buildings.Add(ReadBuilding(reader, catalog));
            for (int left = reader.ReadInt32(); left > 0; left -= 1)
            {
                state.Citizens.Add(new Citizen(reader.ReadInt32())
                {
                    HomeId = reader.ReadInt32(),
                    WorkplaceId = reader.ReadInt32(),
                    Occupation = (Occupation)reader.ReadInt32(),
                    Activity = (Activity)reader.ReadInt32(),
                    Hunger = reader.ReadInt32(),
                    Happiness = reader.ReadInt32(),
                });
            }
            for (int left = reader.ReadInt32(); left > 0; left -= 1)
            {
                state.Shipments.Add(new Shipment
                {
                    CarrierId = reader.ReadInt32(),
                    TargetId = reader.ReadInt32(),
                    Type = (ResourceType)reader.ReadInt32(),
                    Amount = reader.ReadInt32(),
                    HoursLeft = reader.ReadInt32(),
                });
            }
            return state;
        }

        private static void WriteBuilding(BinaryWriter writer, Building building)
        {
            writer.Write(building.Id);
            writer.Write(building.Definition.Id);
            writer.Write(building.X);
            writer.Write(building.Z);
            writer.Write(building.Turned);
            writer.Write((int)building.Phase);
            writer.Write(building.BuildProgress);
            writer.Write(building.Health);
            writer.Write(building.RepairOrdered);
            writer.Write(building.BatchProgress);
            writer.Write(building.Wear);
            foreach (ResourceStock stock in new[] { building.Input, building.Output, building.Store })
            {
                for (int i = 0; i < ResourceStock.TypeCount; i += 1) writer.Write(stock[(ResourceType)i]);
            }
        }

        private static Building ReadBuilding(BinaryReader reader, BuildingCatalog catalog)
        {
            int id = reader.ReadInt32();
            BuildingDefinition definition = catalog.Get(reader.ReadString());
            double x = reader.ReadDouble();
            double z = reader.ReadDouble();
            var building = new Building(id, definition, x, z, reader.ReadBoolean())
            {
                Phase = (BuildingPhase)reader.ReadInt32(),
                BuildProgress = reader.ReadInt32(),
                Health = reader.ReadInt32(),
                RepairOrdered = reader.ReadBoolean(),
                BatchProgress = reader.ReadInt32(),
                Wear = reader.ReadDouble(),
            };
            foreach (ResourceStock stock in new[] { building.Input, building.Output, building.Store })
            {
                for (int i = 0; i < ResourceStock.TypeCount; i += 1) stock.Add((ResourceType)i, reader.ReadInt32());
            }
            return building;
        }

        private static uint Checksum(byte[] data, int length)
        {
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < length; i += 1) hash = (hash ^ data[i]) * 16777619;
                return hash;
            }
        }
    }
}
