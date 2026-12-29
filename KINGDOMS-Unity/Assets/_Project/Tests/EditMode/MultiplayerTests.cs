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
        public void PlayersMeetInTheRoomAndEnterTheSameBattlefield()
        {
            var settings = new MatchSettings { Players = 3, AiOpponents = 1, RoomName = "Test field", Seed = 5 };
            using (var server = new MatchServer(0, settings, TestWorld.Catalog))
            using (MatchClient host = Join(server.Port, "Ada"))
            {
                Wait(() => host.Room != null, () => Pump(server, 0, host), "host sits down");
                using (MatchClient guest = Join(server.Port, "Ada"))
                {
                    Wait(() => guest.Room != null && host.Room.Seats.FindAll(s => s.Taken).Count == 3, () => Pump(server, 0, host, guest), "guest sits down");
                    Assert.AreEqual("Ada 2", host.Room.Seats[1].Name);
                    Assert.AreEqual("Ada 2 is not ready.", server.Start());
                    guest.Choose(RegionId.Drakhmar, true);
                    Wait(() => host.Room.Seats[1].Ready && host.Room.Seats[1].People == RegionId.Drakhmar, () => Pump(server, 0, host, guest), "guest is ready");
                    // Changed rules make everybody agree again.
                    server.Change(new MatchSettings { Players = 2, AiOpponents = 1, Seed = 9, Theme = RegionId.Varkhen });
                    Assert.IsTrue(server.Start() != null);
                    guest.Choose(RegionId.Drakhmar, true);
                    Wait(() => server.Room.Seats[1].Ready, () => Pump(server, 0, host, guest), "guest agrees");
                    Assert.IsTrue(server.Start() == null);
                    Wait(() => host.World != null && guest.World != null, () => Pump(server, 0, host, guest), "match starts");
                    Assert.AreEqual(0, host.RealmId);
                    Assert.AreEqual(1, guest.RealmId);
                    Assert.AreEqual(3, guest.World.State.Realms.Count);
                    Assert.AreEqual(RegionId.Drakhmar, guest.World.State.Realms[1].Region);
                    Assert.IsTrue(guest.World.State.Realms[2].Ai != null);

                    // Both armies meet in the middle and fight the same battle on all three worlds.
                    int[] Own(MatchClient c) => c.World.State.Army.FindAll(e => e.Company.OwnerId == c.RealmId).ConvertAll(e => e.Company.Id).ToArray();
                    host.Send(new Command { Type = CommandType.AttackMove, X = 0, Z = 0, Companies = Own(host) });
                    guest.Send(new Command { Type = CommandType.AttackMove, X = 0, Z = 0, Companies = Own(guest) });
                    for (int i = 0; i < 700; i += 1) Pump(server, 0.2, host, guest);
                    Wait(() => host.Turn == server.Turn && guest.Turn == server.Turn, () => Pump(server, 0, host, guest), "guests catch up");
                    uint sum = MatchServer.Checksum(server.World.State);
                    Assert.IsTrue(sum == MatchServer.Checksum(host.World.State));
                    Assert.IsTrue(sum == MatchServer.Checksum(guest.World.State));
                    Assert.AreEqual(0, server.Corrections);
                    int soldiers = 0;
                    foreach (ArmyEntry entry in server.World.State.Army)
                    {
                        if (entry.Company.OwnerId < 2) soldiers += entry.Company.Soldiers;
                    }
                    Assert.IsTrue(soldiers < 68, "nobody was hurt");

                    // Giving up is announced to everybody.
                    guest.Send(new Command { Type = CommandType.Surrender });
                    Wait(() => host.World.State.Realms[1].Defeated && guest.World.State.Realms[1].Defeated, () => Pump(server, 0.2, host, guest), "defeat is known");
                }
            }
        }

        [Test]
        public void ALostGuestFreesTheSeatAndTheNextOneTakesIt()
        {
            using (var server = new MatchServer(0, new MatchSettings { Players = 2 }, TestWorld.Catalog))
            using (MatchClient host = Join(server.Port, "Ada"))
            {
                MatchClient gone = Join(server.Port, "Bruno");
                Wait(() => host.Room != null && host.Room.Seats[1].Taken, () => Pump(server, 0, host, gone), "Bruno sits down");
                using (MatchClient late = Join(server.Port, "Cleo"))
                {
                    Wait(() => late.Refusal != null, () => Pump(server, 0, host, gone, late), "the room is full");
                    Assert.AreEqual("The room is full.", late.Refusal);
                }
                gone.Dispose();
                Wait(() => !host.Room.Seats[1].Taken, () => Pump(server, 0, host), "the seat is free");
                using (MatchClient next = Join(server.Port, "Dana"))
                {
                    Wait(() => host.Room.Seats[1].Name == "Dana", () => Pump(server, 0, host, next), "Dana sits down");
                }
            }
        }

        [Test]
        public void RoomsAreFoundOnTheLocalNetwork()
        {
            using (var beacon = new LanBeacon(0))
            using (var browser = new LanBrowser(beacon.Port))
            {
                var room = new LanRoom { Port = 27960, Name = "Fields of Eldoria", Host = "Ada", Map = "Medium", Players = 1, Places = 4 };
                Wait(() => browser.Rooms.Count > 0, () =>
                {
                    browser.Update(0.05);
                    beacon.Update(room);
                }, "the room answers");
                Assert.AreEqual(1, browser.Rooms.Count);
                Assert.AreEqual("Fields of Eldoria", browser.Rooms[0].Name);
                Assert.AreEqual(4, browser.Rooms[0].Places);
                Assert.IsTrue(browser.Rooms[0].SameVersion);
                // A closed room disappears from the list.
                for (int i = 0; i < 12; i += 1) browser.Update(0.5);
                Assert.AreEqual(0, browser.Rooms.Count);
            }
        }

        private static void Pump(MatchServer server, double seconds, params MatchClient[] clients)
        {
            server.Update(seconds);
            foreach (MatchClient client in clients) client.Update();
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
