using System;
using System.Threading;
using Kingdoms.Core;
using Kingdoms.Diplomacy;
using Kingdoms.Multiplayer;
using Kingdoms.World;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    /// <summary>Real TCP connections on this computer: one server, two clients.</summary>
    public sealed class MultiplayerTests
    {
        private static ITerrain Terrain(RegionId region) => new TestTerrain();

        private static MatchClient Join(int port, string name, string token = "")
        {
            return new MatchClient("127.0.0.1", port, name, token, TestWorld.Catalog, Terrain);
        }

        private static void Wait(Func<bool> done, Action work, string what)
        {
            for (int i = 0; i < 1500; i += 1)
            {
                work();
                if (done()) return;
                Thread.Sleep(2);
            }
            throw new TimeoutException(what);
        }

        private sealed class Match : IDisposable
        {
            public MatchServer Server;
            public MatchClient First;
            public MatchClient Second;

            public Match(ulong seed = 21)
            {
                Server = new MatchServer(0, 2, seed, TestWorld.Catalog, Terrain, new Point(0, 0));
                First = Join(Server.Port, "Ada");
                Wait(() => First.World != null, () => Step(0), "first player joins");
                Second = Join(Server.Port, "Bruno");
                Wait(() => Second.World != null, () => Step(0), "second player joins");
            }

            public void Step(double seconds)
            {
                Server.Update(seconds);
                First?.Update();
                Second?.Update();
            }

            public void Run(int turns)
            {
                int goal = Server.Turn + turns;
                while (Server.Turn < goal) Step(MatchServer.TicksPerTurn * WorldSimulation.TickSeconds);
                Wait(() => First.Turn == goal && (Second == null || Second.Turn == goal), () => Step(0), "clients catch up");
            }

            public void AssertEqual()
            {
                uint sum = MatchServer.Checksum(Server.World.State);
                Assert.IsTrue(sum == MatchServer.Checksum(First.World.State));
                if (Second != null) Assert.IsTrue(sum == MatchServer.Checksum(Second.World.State));
            }

            public void Dispose()
            {
                First?.Dispose();
                Second?.Dispose();
                Server.Dispose();
            }
        }

        [Test]
        public void TwoPlayersBuildTradeAndFightInTheSameWorld()
        {
            using (var match = new Match())
            {
                Assert.AreEqual(0, match.First.RealmId);
                Assert.AreEqual(1, match.Second.RealmId);
                match.First.Send(new Command { Type = CommandType.Place, Text = "woodcutter", X = 24, Z = 0 });
                match.Second.Send(new Command { Type = CommandType.Place, Text = "wheat_farm", X = 24, Z = 10 });
                match.Second.Send(new Command { Type = CommandType.TaxRate, A = 2 });
                match.First.Send(new Command { Type = CommandType.Propose, A = (int)TreatyType.TradeAgreement, B = 1 });
                Wait(() => match.Server.World.State.Diplomacy.Proposals.Count > 0, () => match.Run(1), "commands arrive");
                match.Second.Send(new Command { Type = CommandType.Accept, A = match.Second.World.State.Diplomacy.Proposals[0].Id });
                match.Run(600);
                match.AssertEqual();
                WorldState seen = match.First.World.State;
                Assert.IsTrue(seen.Realms[0].Kingdom.Buildings.Exists(b => b.Definition.Id == "woodcutter"));
                Assert.IsTrue(seen.Realms[1].Kingdom.Buildings.Exists(b => b.Definition.Id == "wheat_farm"));
                Assert.AreEqual(2, seen.Realms[1].Kingdom.TaxRate);
                Assert.IsTrue(seen.Diplomacy.Find(TreatyType.TradeAgreement, 0, 1) != null);
                Assert.IsTrue(seen.Realms[2].Ai != null && seen.Realms[1].Ai == null);
                match.First.Send(new Command { Type = CommandType.DeclareWar, A = 1 });
                match.Run(200);
                match.AssertEqual();
                Assert.IsTrue(match.Second.World.State.Diplomacy.AtWar(0, 1));
                Assert.AreEqual(0, match.Server.Corrections);
            }
        }

        [Test]
        public void NobodyCommandsAForeignKingdom()
        {
            using (var match = new Match())
            {
                match.Second.SendRaw(new Command { Type = CommandType.TaxRate, RealmId = 0, A = 3 });
                match.Second.SendRaw(new Command { Type = CommandType.TaxRate, RealmId = 1, A = 99 });
                match.Run(20);
                Wait(() => match.Server.Rejected > 0, () => match.Run(1), "forged command arrives");
                Assert.AreEqual(1, match.Server.World.State.Realms[0].Kingdom.TaxRate);
                Assert.AreEqual(1, match.Server.World.State.Realms[1].Kingdom.TaxRate);
                match.AssertEqual();
            }
        }

        [Test]
        public void ADifferentWorldIsCorrected()
        {
            using (var match = new Match())
            {
                match.Run(30);
                match.Second.World.State.Realms[1].Kingdom.Gold += 5000;
                Wait(() => match.Second.Corrections > 1 || match.Server.Corrections > 0, () => match.Run(5), "difference is noticed");
                match.Run(30);
                match.AssertEqual();
                Assert.AreEqual(1, match.Server.Corrections);
            }
        }

        [Test]
        public void ALostPlayerReturnsToTheSameKingdom()
        {
            using (var match = new Match())
            {
                match.Second.Send(new Command { Type = CommandType.TaxRate, A = 3 });
                match.Run(40);
                string token = match.Second.Token;
                match.Second.Dispose();
                match.Second = null;
                match.Run(60);
                Assert.AreEqual(1, match.Server.Connected);

                using (MatchClient stranger = Join(match.Server.Port, "Stranger"))
                {
                    Wait(() => stranger.Refusal != null, () =>
                    {
                        match.Step(0);
                        stranger.Update();
                    }, "stranger is refused");
                    Assert.AreEqual("The match is full.", stranger.Refusal);
                }

                match.Second = Join(match.Server.Port, "Bruno", token);
                Wait(() => match.Second.World != null, () => match.Step(0), "player returns");
                Assert.AreEqual(1, match.Second.RealmId);
                Assert.AreEqual(3, match.Second.World.State.Realms[1].Kingdom.TaxRate);
                match.Run(60);
                match.AssertEqual();
            }
        }

        [Test]
        public void AMatchSurvivesARestartOfTheServer()
        {
            byte[] file;
            string token;
            int turn;
            using (var match = new Match())
            {
                match.First.Send(new Command { Type = CommandType.TaxRate, A = 0 });
                match.Run(50);
                file = match.Server.Save();
                token = match.First.Token;
                turn = match.Server.Turn;
            }
            using (MatchServer server = MatchServer.Restore(file, 0, TestWorld.Catalog, Terrain))
            using (MatchClient client = Join(server.Port, "Ada", token))
            {
                Wait(() => client.World != null, () =>
                {
                    server.Update(0);
                    client.Update();
                }, "player returns after restart");
                Assert.AreEqual(turn, client.Turn);
                Assert.AreEqual(0, client.RealmId);
                Assert.AreEqual(0, client.World.State.Realms[0].Kingdom.TaxRate);
            }
        }
    }
}
