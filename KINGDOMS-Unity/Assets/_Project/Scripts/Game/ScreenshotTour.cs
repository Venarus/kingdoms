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
    /// Kingdoms.exe -tour folder: plays a short scripted campaign, saves pictures of the real window
    /// including the interface, measures the frame time and quits. Without the argument it does nothing.
    /// </summary>
    public sealed class ScreenshotTour : MonoBehaviour
    {
        /// <summary>Opens and closes panels; set by the interface.</summary>
        public static Action<string> TogglePanel { get; set; } = _ => { };

        private readonly List<string> report = new List<string>();
        private string folder;

        private static GameSession Session => GameSession.Instance;

        private static StrategyCamera View => Camera.main.GetComponent<StrategyCamera>();

        private IEnumerator Start()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "-tour");
            if (at < 0 || at + 1 >= arguments.Length) yield break;
            folder = arguments[at + 1];
            Directory.CreateDirectory(folder);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            report.Add($"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {Screen.width} x {Screen.height}, graphics {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            yield return new WaitForSecondsRealtime(3);
            // The menu has applied the player's own setting by now; a pointer at the screen edge must not move the tour.
            View.EdgeScrolling = false;

            KingdomState kingdom = Session.Kingdom;
            Building store = kingdom.Buildings.Find(b => b.IsWarehouse);
            Give(store, ResourceType.Wood, 170);
            Give(store, ResourceType.Stone, 170);
            foreach (string id in new[] { "wheat_farm", "mill", "bakery", "woodcutter", "cottage", "cottage", "quarry" }) Build(id, store);
            Session.World.RunHours(9);
            View.Rig.JumpTo(store.X, store.Z, 205, 85);
            TogglePanel("Build");
            yield return Shot("game_build");
            TogglePanel("Build");
            Session.World.RunHours(24 * 14 + 19);
            Give(store, ResourceType.Tools, 80);
            Give(store, ResourceType.Wood, 90);
            Give(store, ResourceType.Stone, 90);
            Give(store, ResourceType.Bread, 200);
            kingdom.Gold += 700;
            foreach (string id in new[] { "barracks", "blacksmith", "cottage", "cottage", "smelter" }) Build(id, store);
            Session.World.RunHours(24 * 9);
            for (int i = kingdom.Citizens.Count; i < 70; i += 1) kingdom.Citizens.Add(new Citizen(kingdom.TakeId()));
            foreach (string unit in new[] { "infantry", "archers", "cavalry", "spearmen" }) Session.Issue(new Command { Type = CommandType.Recruit, Text = unit });
            yield return new WaitForSecondsRealtime(6);
            Selection.Instance.SelectBuilding(store.Id);
            yield return Shot("game_village");
            yield return Measure("village");
            foreach (string panel in new[] { "Kingdom", "Court", "Envoys", "Trade", "World", "Army" })
            {
                TogglePanel(panel);
                yield return Shot("game_" + panel.ToLowerInvariant());
                TogglePanel(panel);
            }
            yield return Shot("game_night");
            Session.World.RunHours((33 - (int)Session.Kingdom.HourOfDay) % 24);
            yield return new WaitForSecondsRealtime(3);
            Company[] own = Session.World.CompaniesIn(Session.Region).Where(c => c.OwnerId == GameSession.Player).ToArray();
            if (own.Length > 0)
            {
                Selection.Instance.Companies.Replace(own.Select(c => c.Id));
                Selection.Instance.SetFormation(Formation.Line);
                View.Rig.JumpTo(own[0].Position.X, own[0].Position.Z, 200, 48);
                yield return Shot("game_army_selected");
            }
            Selection.Instance.Companies.Replace(new int[0]);
            Selection.Instance.SelectBuilding(0);
            View.Rig.JumpTo(0, -5, 202, 205);
            yield return Shot("game_overview");
            yield return Measure("overview");
            View.Rig.JumpTo(store.X, store.Z, 215, 26);
            yield return Shot("game_street");
            yield return Measure("street");
            foreach (RegionId region in new[] { RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar }) yield return Visit(region);
            File.WriteAllLines(Path.Combine(folder, "performance.txt"), report);
            Application.Quit();
        }

        /// <summary>Founds a kingdom in another land, lets it grow for some weeks and takes two pictures.</summary>
        private IEnumerator Visit(RegionId region)
        {
            Session.StartNew(1187, region);
            KingdomState kingdom = Session.Kingdom;
            Building store = kingdom.Buildings.Find(b => b.IsWarehouse);
            foreach (string[] stage in new[]
            {
                new[] { "wheat_farm", "mill", "bakery", "woodcutter", "cottage", "cottage" },
                new[] { "quarry", "townhouse", "cottage", "blacksmith", "watchtower" },
                new[] { "barracks", "smelter", "iron_mine", "townhouse", "cottage" },
            })
            {
                Give(store, ResourceType.Bread, 150);
                Give(store, ResourceType.Wood, 170);
                Give(store, ResourceType.Stone, 170);
                Give(store, ResourceType.Tools, 20);
                kingdom.Gold += 200;
                foreach (string id in stage) Build(id, store);
                Session.World.RunHours(24 * 9);
            }
            Session.World.RunHours((34 - (int)kingdom.HourOfDay) % 24);
            View.Rig.JumpTo(2, -22, 203, 150);
            yield return new WaitForSecondsRealtime(4);
            string name = region.ToString().ToLowerInvariant();
            yield return Shot($"region_{name}");
            yield return Measure(name);
            View.Rig.JumpTo(store.X, store.Z + 2, 208, 72);
            yield return Shot($"region_{name}_town");
        }

        private static void Give(Building store, ResourceType type, int amount)
        {
            Session.Kingdom.Produced[(int)type] += store.Store.Add(type, amount);
        }

        private static void Build(string id, Building near)
        {
            for (int radius = 10; radius < 75; radius += 3)
            {
                for (int step = 0; step < 24; step += 1)
                {
                    double angle = step * Math.PI / 12;
                    var command = new Command { Type = CommandType.Place, Text = id, X = Math.Round(near.X + Math.Sin(angle) * radius), Z = Math.Round(near.Z + Math.Cos(angle) * radius) };
                    if (Session.Issue(command)) return;
                }
            }
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.9f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return null;
            yield return null;
        }

        private IEnumerator Measure(string name)
        {
            var times = new List<float>();
            float end = Time.realtimeSinceStartup + 4;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000);
            }
            times.Sort();
            report.Add($"{name}: average {1000 / times.Average():0} fps, slowest 1 percent {1000 / times[(int)(times.Count * 0.99f)]:0} fps, {Session.Kingdom.Citizens.Count} citizens, {Session.Kingdom.Buildings.Count} buildings, memory {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576} MB");
        }
    }
}
