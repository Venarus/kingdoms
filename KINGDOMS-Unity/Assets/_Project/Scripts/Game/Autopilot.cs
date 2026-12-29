using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kingdoms.Core;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>
    /// Plays a match with friends by itself, so that several copies of the game can test the network:
    /// Kingdoms.exe -autohost 2 [-ai 1] [-minutes 3] -report folder
    /// Kingdoms.exe -autojoin [address] [-minutes 3] -report folder
    /// Without an address the guest looks for the room on the local network. Every copy writes a report
    /// with checksums and pictures of its own window. Without the arguments it does nothing.
    /// </summary>
    public sealed class Autopilot : MonoBehaviour
    {
        private readonly List<string> report = new List<string>();
        private string folder;
        private string who;

        private static GameSession Session => GameSession.Instance;

        private static StrategyCamera View => Camera.main.GetComponent<StrategyCamera>();

        private static string Argument(string name, string fallback)
        {
            string[] all = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(all, name);
            return at < 0 ? null : at + 1 < all.Length && !all[at + 1].StartsWith("-") ? all[at + 1] : fallback;
        }

        private IEnumerator Start()
        {
            string players = Argument("-autohost", "2");
            string goal = Argument("-autojoin", string.Empty);
            if (players == null && goal == null) yield break;
            folder = Argument("-report", ".") ?? ".";
            who = Argument("-name", "Host") ?? (players != null ? "Host" : "Guest");
            Directory.CreateDirectory(folder);
            float minutes = float.Parse(Argument("-minutes", "3") ?? "3", System.Globalization.CultureInfo.InvariantCulture);
            Application.runInBackground = true;
            yield return new WaitForSecondsRealtime(2);
            View.EdgeScrolling = false;
            if (players != null) yield return OpenRoom(int.Parse(players), int.Parse(Argument("-ai", "1") ?? "0"));
            else yield return FindRoom(goal);
            float patience = Time.realtimeSinceStartup + 60;
            while (Session.Mode != GameMode.Match && Time.realtimeSinceStartup < patience) yield return null;
            if (Session.Mode != GameMode.Match)
            {
                Finish("the match never started: " + Session.MatchMessage);
                yield break;
            }
            Note($"entered the match as realm {GameSession.Player}, {Session.Realm.Name} of {Session.Region}, {Session.World.State.Realms.Count} realms");
            yield return Play(minutes);
            Finish(null);
        }

        private IEnumerator OpenRoom(int players, int opponents)
        {
            Session.Host(who, new MatchSettings { Players = players, AiOpponents = opponents, RoomName = "Test of the banners", Seed = 7, Wealth = 2, Theme = RegionId.Aurenhold });
            while (Session.Room == null) yield return null;
            Note($"room open on TCP {GameSession.DefaultPort}, discovery on UDP {LanBeacon.DefaultPort}");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("lobby_open");
            while (Session.Room != null && Session.Room.Obstacle() != null || Session.ConnectedPlayers < players) yield return null;
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("lobby_ready");
            Note("everybody is ready: " + string.Join(", ", Session.Room.Seats.Select(s => $"{s.Name}/{s.People}")));
            string missing = Session.StartMatch();
            if (missing != null) Note("start refused: " + missing);
        }

        private IEnumerator FindRoom(string address)
        {
            float until = Time.realtimeSinceStartup + 60;
            if (address.Length == 0)
            {
                Session.LookForRooms(true);
                while (Session.Rooms.Count == 0 && Time.realtimeSinceStartup < until) yield return null;
                if (Session.Rooms.Count == 0)
                {
                    Note("no room was found on the local network");
                    yield break;
                }
                LanRoom room = Session.Rooms[0];
                Note($"found '{room.Name}' of {room.Host} at {room.Address}:{room.Port}, {room.Players}/{room.Places}");
                Session.Join(room.Address, room.Port, who);
                Session.LookForRooms(false);
            }
            else
            {
                while (!Session.InMatch && Time.realtimeSinceStartup < until)
                {
                    Session.Join(address, GameSession.DefaultPort, who);
                    if (!Session.InMatch) yield return new WaitForSecondsRealtime(1);
                }
                Note($"joined by address {address}");
            }
            while (Session.Room == null && Session.InMatch && Session.Mode != GameMode.Match) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            if (Session.Mode == GameMode.Match)
            {
                Note($"returned to the running match as {Session.Realm.Name}, realm {GameSession.Player}, {Session.Kingdom.Buildings.Count} buildings");
                yield break;
            }
            Session.Choose((RegionId)Mathf.Clamp(Session.Seat, 1, 4), true);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("lobby");
        }

        // A simple plan: build, recruit, march to the crossing and fight there.
        private IEnumerator Play(float minutes)
        {
            KingdomState kingdom = Session.Kingdom;
            Building seat = kingdom.Buildings[0];
            yield return new WaitForSecondsRealtime(4);
            yield return Shot("start");
            int before = kingdom.Buildings.Count;
            foreach (string id in new[] { "watchtower", "market", "townhouse" }) Place(id, seat);
            foreach (string unit in new[] { "cavalry", "archers", "infantry" }) Session.Issue(new Command { Type = CommandType.Recruit, Text = unit });
            yield return new WaitForSecondsRealtime(3);
            Note($"buildings {before} -> {Session.Kingdom.Buildings.Count}, companies {Own().Count}");
            Selection.Instance.SelectArmy();
            Selection.Instance.Command(CommandType.AttackMove, 0, 0, GameSession.Player % 2 == 0 ? -3 : 3);
            float end = Time.realtimeSinceStartup + minutes * 60;
            float nextNote = 0;
            float nextWave = Time.realtimeSinceStartup + 40;
            int pictures = 0;
            float nextPower = 0;
            float frames = 0;
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < end && Session.InMatch && !Session.Match.Over)
            {
                frames += 1;
                Company fighter = Own().Find(c => c.Fighting) ?? Own().FirstOrDefault();
                if (fighter != null) View.Rig.JumpTo(fighter.Position.X, fighter.Position.Z, 205, 62);
                for (int i = 0; i < 2 && fighter != null && fighter.Fighting && Time.realtimeSinceStartup > nextPower; i += 1)
                {
                    if (Session.World.PowerObstacle(GameSession.Player, i) != null) continue;
                    nextPower = Time.realtimeSinceStartup + 3;
                    Session.Issue(new Command { Type = CommandType.CastPower, A = i, X = fighter.Position.X, Z = fighter.Position.Z });
                }
                if (fighter != null && fighter.Fighting && pictures < 3)
                {
                    pictures += 1;
                    yield return new WaitForSecondsRealtime(2.2f);
                    yield return Shot("battle" + pictures);
                }
                if (Time.realtimeSinceStartup > nextWave)
                {
                    nextWave = Time.realtimeSinceStartup + 25;
                    foreach (string unit in new[] { Peoples.Of(Session.Region).EliteId, "archers", "infantry" }) Session.Issue(new Command { Type = CommandType.Recruit, Text = unit });
                    Selection.Instance.SelectArmy();
                    Selection.Instance.Command(CommandType.AttackMove, 0, 0, 0);
                }
                if (Time.realtimeSinceStartup > nextNote)
                {
                    nextNote = Time.realtimeSinceStartup + 15;
                    Note($"turn {Session.Turn}, corrections {Session.Corrections}, powers called {Session.World.State.News.Count(n => n.Text.Contains(" calls "))}, elite companies {Session.World.State.Army.Count(e => e.Company.Definition.Elite)}, soldiers {string.Join("/", Session.World.State.Realms.Select(r => Session.World.State.Army.Where(e => e.Company.OwnerId == r.Id).Sum(e => e.Company.Soldiers)))}, banners {string.Join("/", Session.World.State.Realms.Select(r => Session.Match.Banners.Count(b => b.OwnerId == r.Id)))}");
                }
                yield return null;
            }
            Note($"played {(Time.realtimeSinceStartup - started) / 60:0.0} minutes at {frames / (Time.realtimeSinceStartup - started):0} frames per second");
            yield return Shot("end");
            // The guest gives up, so that both sides see the end of the match.
            if (!Session.IsHost && Session.InMatch) Session.Issue(new Command { Type = CommandType.Surrender });
            float wait = Time.realtimeSinceStartup + 25;
            while (Session.InMatch && !Session.Match.Over && !Session.Realm.Defeated && Time.realtimeSinceStartup < wait) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            Note($"fallen: {string.Join(", ", Session.World.State.Realms.Where(r => r.Defeated).Select(r => r.Name))}; over: {Session.Match.Over}");
            yield return Shot("result");
            // Checksums of the same turn are compared by the host; what counts is that nobody was corrected.
            if (Session.IsHost) yield return new WaitForSecondsRealtime(6);
        }

        private static List<Company> Own() => Session.World.CompaniesIn(Session.Land).Where(c => c.OwnerId == GameSession.Player).ToList();

        private static void Place(string id, Building seat)
        {
            for (int radius = 24; radius < 62; radius += 3)
            {
                for (int step = 0; step < 30; step += 1)
                {
                    double angle = step * Math.PI / 15;
                    double x = Math.Round(seat.X + Math.Sin(angle) * radius);
                    double z = Math.Round(seat.Z + Math.Cos(angle) * radius);
                    if (Session.World.CanPlace(GameSession.Player, Session.Catalog.Get(id), x, z, false) != Kingdoms.Construction.PlacementResult.Allowed) continue;
                    Session.Issue(new Command { Type = CommandType.Place, Text = id, X = x, Z = z });
                    return;
                }
            }
        }

        private void Note(string text)
        {
            report.Add($"{Time.realtimeSinceStartup:0.0} s  {text}");
            File.WriteAllLines(Path.Combine(folder, $"net_{who}.txt"), report);
        }

        private void Finish(string problem)
        {
            if (problem != null) Note("PROBLEM: " + problem);
            Note($"finished with {Session.Corrections} corrections");
            Application.Quit();
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"net_{who}_{name}.png"));
            yield return null;
            yield return null;
        }
    }
}
