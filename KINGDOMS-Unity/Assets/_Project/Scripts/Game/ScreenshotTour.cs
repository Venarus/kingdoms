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

        /// <summary>Opens a page of the main menu; set by the interface.</summary>
        public static Action<string> ShowFront { get; set; } = _ => { };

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
            string part = at + 2 < arguments.Length && !arguments[at + 2].StartsWith("-") ? arguments[at + 2] : "all";
            if (part == "peoples")
            {
                yield return FivePeoples();
                Application.Quit();
                yield break;
            }
            if (part == "profile")
            {
                yield return Profile();
                File.WriteAllLines(Path.Combine(folder, "performance_profile.txt"), report);
                Application.Quit();
                yield break;
            }
            if (part != "campaign") yield return Battle();
            if (part == "match")
            {
                File.WriteAllLines(Path.Combine(folder, "performance_match.txt"), report);
                Application.Quit();
                yield break;
            }
            Session.StartNew(1187);
            yield return new WaitForSecondsRealtime(2);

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
            Company[] own = Session.World.CompaniesIn(Session.Land).Where(c => c.OwnerId == GameSession.Player).ToArray();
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

        // ---- match ---------------------------------------------------------------

        private int nextId = 50000;

        /// <summary>Puts a company on the field for the pictures.</summary>
        private Company Muster(int owner, string unit, double x, double z, Formation formation = Formation.Line)
        {
            var company = new Company(nextId++, owner, AurenholdUnits.Get(unit), new Point(x, z)) { Formation = formation, Facing = Math.Atan2(-x, -z), Morale = 95 };
            Session.World.State.Army.Add(new ArmyEntry { Company = company, Region = RegionId.Battlefield });
            ((List<Company>)Session.World.CompaniesIn(RegionId.Battlefield)).Add(company);
            return company;
        }

        private static void Send(IEnumerable<Company> group, CommandType type, double x, double z, int target = 0)
        {
            foreach (IGrouping<int, Company> side in group.GroupBy(c => c.OwnerId))
            {
                new Command { Type = type, RealmId = side.Key, X = x, Z = z, A = target, Companies = side.Select(c => c.Id).ToArray() }.Apply(Session.World);
            }
        }

        private static MatchSettings Rules(RegionId theme, int opponents, int seed)
        {
            return new MatchSettings { AiOpponents = opponents, Players = 1, Seed = seed, Theme = theme, Wealth = 2 };
        }

        private IEnumerator Battle()
        {
            yield return Shot("menu_main");
            foreach (string page in new[] { "single", "multi", "host", "settings" })
            {
                ShowFront(page);
                yield return Shot("menu_" + page);
            }
            Session.Skirmish("Alaric", RegionId.Aurenhold, Rules(RegionId.Aurenhold, 1, 7));
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("match_start");
            Selection.Instance.SelectArmy();
            Selection.Instance.SetFormation(Formation.Line);
            Company guard = Session.World.CompaniesIn(Session.Land).First(c => c.OwnerId == 0);
            View.Rig.JumpTo(guard.Position.X, guard.Position.Z, 205, 46);
            yield return Shot("match_selected");
            TogglePanel("Army");
            yield return Shot("match_recruit");
            TogglePanel("Army");
            View.Rig.JumpTo(0, 6, 205, 210);
            yield return Shot("match_overview");

            // The meeting at the crossing: both armies with every arm.
            var west = new List<Company> { Muster(0, "heavy_infantry", -26, -4), Muster(0, "infantry", -27, 7), Muster(0, "spearmen", -27, -15), Muster(0, "archers", -37, 0), Muster(0, "archers", -38, 10), Muster(0, "cavalry", -40, -20, Formation.Wedge), Muster(0, "catapult", -50, 4) };
            var east = new List<Company> { Muster(1, "heavy_infantry", 26, 4), Muster(1, "infantry", 27, -7), Muster(1, "spearmen", 27, 15), Muster(1, "archers", 37, 0), Muster(1, "archers", 38, -10), Muster(1, "cavalry", 40, 20, Formation.Wedge), Muster(1, "catapult", 50, -4) };
            Send(west.Concat(east), CommandType.AttackMove, 0, 0);
            Selection.Instance.Companies.Replace(west.Select(c => c.Id));
            View.Rig.JumpTo(0, 2, 205, 88);
            yield return new WaitForSecondsRealtime(7);
            yield return Shot("battle_clash");
            yield return Measure("battle at the crossing");
            View.Rig.JumpTo(0, 1, 218, 34);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("battle_close");
            yield return new WaitForSecondsRealtime(5);
            View.Rig.JumpTo(3, 0, 196, 52);
            yield return Shot("battle_later");

            // Open ground: horse against bows, spears against horse.
            foreach (Company company in Session.World.CompaniesIn(Session.Land).ToArray()) company.Soldiers = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            Point open = Clearing();
            var riders = new List<Company> { Muster(0, "cavalry", open.X - 34, open.Z - 5, Formation.Wedge), Muster(0, "cavalry", open.X - 34, open.Z + 6, Formation.Wedge) };
            var bows = new List<Company> { Muster(1, "archers", open.X + 8, open.Z - 5), Muster(1, "archers", open.X + 8, open.Z + 6) };
            Send(riders, CommandType.AttackMove, open.X + 8, open.Z);
            View.Rig.JumpTo(open.X, open.Z, 205, 48);
            yield return new WaitForSecondsRealtime(3.4f);
            yield return Shot("battle_charge");

            // Storm of the enemy stronghold.
            Building seat = Session.World.State.Realms[1].Kingdom.Buildings[0];
            foreach (Company company in Session.World.CompaniesIn(Session.Land).ToArray()) company.Soldiers = 0;
            seat.Health = 900;
            var storm = new List<Company> { Muster(0, "ram", seat.X - 7, seat.Z + 34), Muster(0, "ram", seat.X + 7, seat.Z + 34), Muster(0, "catapult", seat.X, seat.Z + 62), Muster(0, "infantry", seat.X - 20, seat.Z + 40), Muster(0, "heavy_infantry", seat.X + 20, seat.Z + 40) };
            Send(storm, CommandType.Siege, 0, 0, seat.Id);
            View.Rig.JumpTo(seat.X, seat.Z + 14, 205, 88);
            yield return new WaitForSecondsRealtime(9);
            yield return Shot("battle_siege");
            seat.Health = 8;
            float patience = Time.realtimeSinceStartup + 20;
            while (!Session.Match.Over && Time.realtimeSinceStartup < patience) yield return null;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("match_victory");

            foreach (RegionId theme in new[] { RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar })
            {
                Session.Skirmish("Alaric", theme, Rules(theme, 1, 20 + (int)theme));
                View.Rig.JumpTo(0, 4, 205, 160);
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Shot("field_" + theme.ToString().ToLowerInvariant());
            }

            yield return Eight();
        }

        // The elite company and both powers of every people in a small battle.
        private IEnumerator FivePeoples()
        {
            ShowFront("single");
            yield return Shot("menu_peoples");
            foreach (RegionId people in new[] { RegionId.Aurenhold, RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar })
            {
                string name = people.ToString().ToLowerInvariant();
                Session.Skirmish("Alaric", people, Rules(RegionId.Aurenhold, 1, 7));
                yield return new WaitForSecondsRealtime(1.5f);
                Realm realm = Session.World.State.Realms[0];
                Point field = Clearing();
                string elite = Peoples.Of(people).EliteId;
                var own = new List<Company>();
                var foes = new List<Company>();
                for (int i = 0; i < 3; i += 1)
                {
                    own.Add(Muster(0, i == 1 ? "infantry" : elite, field.X + (i - 1) * 9, field.Z + 13));
                    foes.Add(Muster(1, i == 1 ? "heavy_infantry" : "infantry", field.X + (i - 1) * 9, field.Z - 13));
                }
                View.Rig.JumpTo(field.X, field.Z + 2, 205, 44);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot($"people_{name}_elite");
                Send(own, CommandType.AttackMove, field.X, field.Z - 13);
                Send(foes, CommandType.AttackMove, field.X, field.Z + 13);
                yield return new WaitForSecondsRealtime(4);
                View.Rig.JumpTo(field.X, field.Z, 205, 66);
                for (int index = 0; index < 2; index += 1)
                {
                    realm.Renown = 200;
                    bool cast = Session.Issue(new Command { Type = CommandType.CastPower, A = index, X = field.X, Z = field.Z });
                    report.Add($"{people}: {Peoples.Of(people).Powers[index].Name} {(cast ? "worked" : "was refused")}");
                    yield return new WaitForSecondsRealtime(2.1f);
                    yield return Shot($"people_{name}_power{index + 1}");
                }
                yield return new WaitForSecondsRealtime(1);
            }
            File.WriteAllLines(Path.Combine(folder, "peoples.txt"), report);
        }

        // Which part of the game takes the time: everything is switched off once.
        private IEnumerator Profile()
        {
            yield return Eight();
            foreach (string title in new[] { "Hud", "CompanyViews", "CitizenViews", "BuildingViews", "BannerViews", "Effects", "RegionLand", "ScatterField" })
            {
                List<MonoBehaviour> parts = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == title && m.enabled).ToList();
                foreach (MonoBehaviour item in parts) item.enabled = false;
                yield return Measure($"without {title} ({parts.Count})");
                foreach (MonoBehaviour item in parts) item.enabled = true;
            }
            foreach (UnityEngine.UIElements.UIDocument item in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)) item.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
            yield return Measure("interface invisible");
            Session.SetSpeed(0);
            yield return Measure("simulation stopped");
            foreach (FigureAnimator figure in FindObjectsByType<FigureAnimator>(FindObjectsSortMode.None))
            {
                foreach (Animation player in figure.GetComponentsInChildren<Animation>()) player.enabled = false;
            }
            yield return Measure("no animation");
            foreach (SkinnedMeshRenderer skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return Measure("no shadows of men");
            foreach (FigureAnimator figure in FindObjectsByType<FigureAnimator>(FindObjectsSortMode.None)) figure.gameObject.SetActive(false);
            yield return Measure("no men");
        }

        private IEnumerator Eight()
        {
            // The heaviest case: eight kingdoms, all armies in the middle.
            Session.Skirmish("Alaric", RegionId.Aurenhold, Rules(RegionId.Aurenhold, 7, 3));
            yield return new WaitForSecondsRealtime(2);
            string[] kinds = { "infantry", "spearmen", "archers", "heavy_infantry", "cavalry", "archers" };
            var all = new List<Company>();
            for (int owner = 0; owner < 8; owner += 1)
            {
                double angle = owner * Math.PI / 4 + 0.4;
                for (int i = 0; i < kinds.Length; i += 1) all.Add(Muster(owner, kinds[i], Math.Sin(angle) * (52 + i / 3 * 10) + Math.Cos(angle) * (i % 3 - 1) * 9, Math.Cos(angle) * (52 + i / 3 * 10) - Math.Sin(angle) * (i % 3 - 1) * 9));
            }
            Send(all, CommandType.AttackMove, 0, 0);
            View.Rig.JumpTo(0, 0, 205, 130);
            yield return new WaitForSecondsRealtime(9);
            yield return Shot("battle_eight");
            yield return Measure($"eight kingdoms, {CompanyViews.Instance.SoldierCount} soldiers on the field");
        }

        // Level ground without trees or water.
        private static Point Clearing()
        {
            var field = (BattlefieldTerrain)Session.Terrain;
            for (int i = 0; i < 4000; i += 1)
            {
                double x = -70 + i % 71 * 2;
                double z = -80 + i / 71 * 3;
                bool good = true;
                for (int k = 0; k <= 12 && good; k += 1)
                {
                    foreach (int side in new[] { -9, 0, 9 }) good &= field.WoodAt(x - 38 + k * 4, z + side) < 0.1 && !field.IsWater(x - 38 + k * 4, z + side) && field.TownDistance(x - 38 + k * 4, z + side) > 30 && field.RiverDistance(x - 38 + k * 4, z + side) > 14;
                }
                if (good) return new Point(x, z);
            }
            return new Point(-30, 0);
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
            var timing = new FrameTiming[1];
            double main = 0;
            double render = 0;
            double gpu = 0;
            int timed = 0;
            float end = Time.realtimeSinceStartup + 4;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
                timed += 1;
                main += timing[0].cpuMainThreadFrameTime;
                render += timing[0].cpuRenderThreadFrameTime;
                gpu += timing[0].gpuFrameTime;
            }
            times.Sort();
            timed = Math.Max(timed, 1);
            report.Add($"{name}: average {1000 / times.Average():0} fps, slowest 1 percent {1000 / times[(int)(times.Count * 0.99f)]:0} fps, {Session.Kingdom.Citizens.Count} citizens, {Session.Kingdom.Buildings.Count} buildings, main thread {main / timed:0.0} ms, render thread {render / timed:0.0} ms, graphics card {gpu / timed:0.0} ms, men and arrows {CompanyViews.Instance.Milliseconds:0.0} ms, memory {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576} MB");
        }
    }
}
