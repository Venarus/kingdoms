using System.Collections;
using System.IO;
using System.Linq;
using Kingdoms.Core;
using Kingdoms.Game;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.UI;
using Kingdoms.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kingdoms.Tests.PlayMode
{
    /// <summary>Plays the real scene: start, building, army, panels, saving, time.</summary>
    public sealed class GameTests
    {
        private static string Pictures => Path.Combine(Application.dataPath, "..", "..", "docs", "screenshots");

        private static GameSession Session => GameSession.Instance;

        [UnitySetUp]
        public IEnumerator Open()
        {
            GameSession.SkipTitle = true;
            yield return SceneManager.LoadSceneAsync("Aurenhold");
            yield return null;
            yield return null;
        }

        /// <summary>Unlike WaitForEndOfFrame this also works without a window.</summary>
        private static IEnumerator Picture(string name, int width = 1600, int height = 900)
        {
            Directory.CreateDirectory(Pictures);
            for (int i = 0; i < 3; i += 1) yield return null;
            Camera view = Camera.main;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            RenderTexture before = view.targetTexture;
            view.targetTexture = target;
            view.Render();
            view.targetTexture = before;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Pictures, name + ".png"), image.EncodeToPNG());
            Object.Destroy(image);
            Object.Destroy(target);
        }

        private static StrategyCamera View => Camera.main.GetComponent<StrategyCamera>();

        private static void Look(float x, float z, float yaw, float distance)
        {
            View.Rig.JumpTo(x, z, yaw, distance);
        }

        private static IEnumerator Hours(int hours)
        {
            Session.World.RunHours(hours);
            yield return null;
            yield return null;
        }

        private static void Give(ResourceType type, int amount)
        {
            Building store = Session.Kingdom.Buildings.Find(b => b.IsWarehouse);
            Session.Kingdom.Produced[(int)type] += store.Store.Add(type, amount);
        }

        /// <summary>Closest free site to a point, found with the rules of the game.</summary>
        private static bool Build(string id, float aroundX, float aroundZ)
        {
            for (int radius = 0; radius < 70; radius += 3)
            {
                for (int step = 0; step < 24; step += 1)
                {
                    float angle = step * Mathf.PI / 12;
                    var command = new Command { Type = CommandType.Place, Text = id, X = Mathf.Round(aroundX + Mathf.Sin(angle) * radius), Z = Mathf.Round(aroundZ + Mathf.Cos(angle) * radius) };
                    if (Session.Issue(command)) return true;
                }
            }
            return false;
        }

        [UnityTest]
        public IEnumerator SceneStartsWithAKingdom()
        {
            Assert.AreEqual(3, Session.Kingdom.Buildings.Count);
            Assert.AreEqual(8, Session.Kingdom.Citizens.Count);
            Assert.AreEqual(5, Session.World.State.Realms.Count);
            Assert.AreEqual(3, Object.FindFirstObjectByType<BuildingViews>().Count);
            foreach (Building building in Session.Kingdom.Buildings) Assert.IsFalse(Session.Terrain.IsWater(building.X, building.Z));
            int plants = Object.FindObjectsByType<ScatterField>(FindObjectsSortMode.None).Sum(f => f.InstanceCount);
            Assert.Greater(plants, 2000);
            Look(0, 0, 202, 200);
            yield return Picture("unity_overview");
            Look(0, -34, 210, 105);
            yield return Picture("unity_castle");
        }

        [UnityTest]
        public IEnumerator TheMenuLeadsIntoABattleAndBack()
        {
            var hud = Object.FindFirstObjectByType<Hud>();
            Session.ShowTitle();
            yield return null;
            Assert.AreEqual(GameMode.Title, Session.Mode);
            foreach (string page in new[] { "single", "multi", "host", "rooms", "settings", "credits", "main" })
            {
                hud.ShowFront(page);
                yield return null;
                Assert.AreEqual(page, hud.FrontPage);
            }
            Session.Skirmish("Tester", RegionId.Thalmor, new MatchSettings { AiOpponents = 1, Seed = 7 });
            for (int i = 0; i < 5; i += 1) yield return null;
            Assert.AreEqual(GameMode.Match, Session.Mode);
            Assert.AreEqual(RegionId.Battlefield, Session.Land);
            Assert.AreEqual(RegionId.Thalmor, Session.Region);
            // Buildings and men of both sides stand on the same field.
            Assert.AreEqual(Session.World.State.Realms.Sum(r => r.Kingdom.Buildings.Count), Object.FindFirstObjectByType<BuildingViews>().Count);
            Assert.AreEqual(68, CompanyViews.Instance.SoldierCount);
            Assert.IsTrue(GameObject.Find("Land of Battlefield") != null);

            // Enemies who meet strike, and every blow of the simulation is shown.
            Company own = Session.World.CompaniesIn(Session.Land).First(c => c.OwnerId == 0 && !c.Definition.IsRanged);
            Company enemy = Session.World.CompaniesIn(Session.Land).First(c => c.OwnerId == 1 && !c.Definition.IsRanged);
            enemy.Position = new Point(own.Position.X, own.Position.Z + 6);
            Game.Selection.Instance.Companies.Replace(new[] { own.Id });
            Game.Selection.Instance.Command(CommandType.Attack, enemy.Id);
            float until = Time.time + 6;
            while (Time.time < until) yield return null;
            Assert.IsTrue(own.Strikes > 1);
            Assert.IsTrue(enemy.Soldiers < enemy.Definition.Soldiers || enemy.Wounds > 0);

            // The fall of the enemy stronghold is announced.
            Building seat = Session.World.State.Realms[1].Kingdom.Buildings[0];
            Session.World.State.Realms[1].Kingdom.Buildings.Remove(seat);
            Session.World.RunHours(1);
            yield return null;
            yield return null;
            Assert.IsTrue(Session.Match.Over);
            Assert.IsTrue(hud.ResultShown);
            Session.ShowTitle();
            yield return null;
            yield return null;
            Assert.IsTrue(GameObject.Find("Land of Battlefield") == null);
            Assert.IsFalse(hud.ResultShown);
        }

        /// <summary>Plays with a mouse and a keyboard, exactly as a person does: clicks, frame, orders, building.</summary>
        [UnityTest]
        public IEnumerator MouseAndKeysCommandTheArmy()
        {
            InputSettings settings = InputSystem.settings;
            InputSettings.BackgroundBehavior behaviour = settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Session.Skirmish("Tester", RegionId.Aurenhold, new MatchSettings { AiOpponents = 1, Seed = 7 });
                Session.SetSpeed(0);
                yield return null;
                Game.Selection hand = Game.Selection.Instance;
                hand.PointerOverInterface = () => false;
                View.EdgeScrolling = false;
                Company[] own = Session.World.CompaniesIn(Session.Land).Where(c => c.OwnerId == 0).ToArray();
                Company enemy = Session.World.CompaniesIn(Session.Land).First(c => c.OwnerId == 1);
                Assert.AreEqual(3, own.Length);
                var field = new Point(own[0].Position.X - 20, own[0].Position.Z + 34);
                for (int i = 0; i < own.Length; i += 1) own[i].Position = new Point(field.X + (i - 1) * 16, field.Z);
                enemy.Position = new Point(field.X, field.Z + 26);
                Look((float)field.X, (float)field.Z + 8, 205, 95);
                for (int i = 0; i < 90; i += 1) yield return null;

                Vector2 On(Point place)
                {
                    Vector3 screen = Camera.main.WorldToScreenPoint(Session.OnGround(place.X, place.Z) + Vector3.up);
                    return new Vector2(screen.x, screen.y);
                }

                IEnumerator Pointer(Vector2 place, params MouseButton[] buttons)
                {
                    var state = new MouseState { position = place };
                    foreach (MouseButton button in buttons) state = state.WithButton(button);
                    InputSystem.QueueStateEvent(mouse, state);
                    yield return null;
                    yield return null;
                }

                IEnumerator Click(Vector2 place, MouseButton button)
                {
                    yield return Pointer(place);
                    yield return Pointer(place, button);
                    yield return Pointer(place);
                }

                IEnumerator Keys(params Key[] keys)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                    yield return null;
                    yield return null;
                }

                yield return Click(On(own[0].Position), MouseButton.Left);
                CollectionAssert.AreEqual(new[] { own[0].Id }, hand.Companies.Ids.ToArray());
                yield return Keys(Key.LeftShift);
                yield return Click(On(own[1].Position), MouseButton.Left);
                yield return Keys();
                Assert.AreEqual(2, hand.Companies.Ids.Count());

                // A frame around everybody.
                float left = own.Min(c => On(c.Position).x) - 30;
                float right = own.Max(c => On(c.Position).x) + 30;
                float low = own.Min(c => On(c.Position).y) - 30;
                float high = own.Max(c => On(c.Position).y) + 30;
                yield return Pointer(new Vector2(left, low));
                yield return Pointer(new Vector2(left, low), MouseButton.Left);
                yield return Pointer(new Vector2(right, high), MouseButton.Left);
                Assert.IsTrue(hand.Box.HasValue);
                yield return Pointer(new Vector2(right, high));
                Assert.AreEqual(3, hand.Companies.Ids.Count());

                var goal = new Point(field.X + 4, field.Z + 12);
                yield return Click(On(goal), MouseButton.Right);
                Assert.IsTrue(own.All(c => c.Order == OrderType.Move));
                Assert.Less(own.Min(c => c.Destination.DistanceTo(goal)), 9);

                yield return Keys(Key.G);
                yield return Keys();
                Assert.IsTrue(hand.AimingAdvance);
                yield return Click(On(goal), MouseButton.Left);
                Assert.IsTrue(own.All(c => c.Order == OrderType.AttackMove));
                yield return Keys(Key.H);
                yield return Keys();
                Assert.IsTrue(own.All(c => c.Holding));
                yield return Keys(Key.X);
                yield return Keys();
                Assert.IsTrue(own.All(c => !c.Holding && c.Order == OrderType.None));

                yield return Pointer(On(enemy.Position));
                Assert.AreSame(enemy, hand.Hovered);
                StringAssert.StartsWith("Attack", hand.Intent);
                yield return Click(On(enemy.Position), MouseButton.Right);
                Assert.IsTrue(own.All(c => c.Order == OrderType.Attack && c.TargetId == enemy.Id));

                // A click on free ground raises a building.
                Building seat = Session.Kingdom.Buildings[0];
                var site = new Point(0, 0);
                bool found = false;
                for (int radius = 26; radius < 60 && !found; radius += 3)
                {
                    for (int step = 0; step < 24 && !found; step += 1)
                    {
                        float angle = step * Mathf.PI / 12;
                        site = new Point(Mathf.Round((float)seat.X + Mathf.Sin(angle) * radius), Mathf.Round((float)seat.Z + Mathf.Cos(angle) * radius));
                        found = Session.World.CanPlace(0, Session.Catalog.Get("cottage"), site.X, site.Z, false) == Construction.PlacementResult.Allowed;
                    }
                }
                Assert.IsTrue(found);
                Look((float)site.X, (float)site.Z, 205, 80);
                for (int i = 0; i < 90; i += 1) yield return null;
                int before = Session.Kingdom.Buildings.Count;
                hand.BeginPlacing("cottage");
                Vector3 ground = Camera.main.WorldToScreenPoint(Session.OnGround(site.X, site.Z));
                yield return Click(new Vector2(ground.x, ground.y), MouseButton.Left);
                Assert.AreEqual(before + 1, Session.Kingdom.Buildings.Count);
                Assert.IsNull(hand.Placing);

                // T asks for a place, the click calls the power there.
                Session.Realm.Renown = 100;
                yield return Keys(Key.T);
                yield return Keys();
                Assert.AreEqual(0, hand.AimingPower);
                yield return Click(new Vector2(ground.x, ground.y), MouseButton.Left);
                Assert.AreEqual(-1, hand.AimingPower);
                Assert.AreEqual(1, Session.World.State.Powers.Count);
                Assert.AreEqual(60, Session.Realm.Renown, 1);
                yield return null;
                Assert.AreEqual(1, Object.FindFirstObjectByType<PowerViews>().Count);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = behaviour;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest]
        public IEnumerator AHostedRoomBecomesAMatch()
        {
            Session.ShowTitle();
            Session.Host("Tester", new MatchSettings { Players = 2, AiOpponents = 1, Seed = 9 }, 27990);
            float until = Time.realtimeSinceStartup + 8;
            while (Session.Room == null && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(Session.Room != null && Session.IsHost);
            using (var guest = new MatchClient("127.0.0.1", 27990, "Guest", string.Empty, Session.Catalog, _ => null))
            {
                while (guest.Room == null && Time.realtimeSinceStartup < until)
                {
                    guest.Update();
                    yield return null;
                }
                guest.Choose(RegionId.Varkhen, true);
                while (Session.StartMatch() != null && Time.realtimeSinceStartup < until)
                {
                    guest.Update();
                    yield return null;
                }
                while ((Session.Mode != GameMode.Match || guest.World == null) && Time.realtimeSinceStartup < until)
                {
                    guest.Update();
                    yield return null;
                }
                Assert.AreEqual(GameMode.Match, Session.Mode);
                Assert.AreEqual(3, Session.World.State.Realms.Count);
                Assert.AreEqual("Guest", guest.World.State.Realms[1].Name);
                until = Time.realtimeSinceStartup + 5;
                while (Time.realtimeSinceStartup < until)
                {
                    guest.Update();
                    yield return null;
                }
                Assert.IsTrue(Session.Turn > 15);
                // An order travels to the host and comes back to both.
                Session.Issue(new Command { Type = CommandType.TaxRate, A = 3 });
                until = Time.realtimeSinceStartup + 5;
                while ((Session.Kingdom.TaxRate != 3 || guest.World.State.Realms[0].Kingdom.TaxRate != 3) && Time.realtimeSinceStartup < until)
                {
                    guest.Update();
                    yield return null;
                }
                Assert.AreEqual(3, Session.Kingdom.TaxRate);
                Assert.AreEqual(3, guest.World.State.Realms[0].Kingdom.TaxRate);
                Assert.AreEqual(0, Session.Corrections);
                Assert.AreEqual(0, guest.Corrections);
            }
            Session.LeaveMatch();
            Session.ShowTitle();
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryKingdomHasItsOwnLandAndArchitecture()
        {
            var land = Object.FindFirstObjectByType<RegionLand>();
            foreach (RegionId region in new[] { RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar })
            {
                foreach (BuildingDefinition definition in Session.Catalog.All)
                {
                    string own = Session.Library.Regional(definition.AssetId, region);
                    Assert.AreNotEqual(definition.AssetId, own, $"{region} has no own {definition.Id}");
                    Assert.IsTrue(Session.Library.Prefab(own) != null && Session.Library.Icon(own) != null, own);
                }
                Session.StartNew(21, region);
                yield return null;
                yield return null;
                Assert.AreEqual(region, Session.Region);
                Assert.IsTrue(land.Seat != null, $"{region} has no seat");
                Assert.AreEqual(3, Object.FindFirstObjectByType<BuildingViews>().Count);
                Assert.Greater(land.GetComponentsInChildren<Renderer>().Length + GameObject.Find($"Land of {region}").GetComponentsInChildren<Renderer>().Length, 1);
                Assert.Greater(Object.FindObjectsByType<ScatterField>(FindObjectsSortMode.None).Sum(f => f.InstanceCount), 500);
            }
            // Back home the hand-made map returns and the generated land is gone.
            Session.StartNew(21);
            yield return null;
            yield return null;
            Assert.IsTrue(land.Seat == null);
            Assert.IsTrue(GameObject.Find("Scenery") != null);
        }

        [UnityTest]
        public IEnumerator BuildingsRiseAndCitizensWork()
        {
            Building store = Session.Kingdom.Buildings.Find(b => b.IsWarehouse);
            Give(ResourceType.Wood, 150);
            Give(ResourceType.Stone, 150);
            foreach (string id in new[] { "woodcutter", "wheat_farm", "mill", "bakery", "cottage", "cottage" }) Assert.IsTrue(Build(id, (float)store.X, (float)store.Z), id);
            yield return Hours(9);
            Session.SetSpeed(1);
            Look((float)store.X, (float)store.Z, 205, 80);
            for (int i = 0; i < 90; i += 1) yield return null;
            Assert.IsTrue(Session.Kingdom.Buildings.Exists(b => b.Phase == BuildingPhase.UnderConstruction && b.BuildProgress > 0));
            yield return Picture("unity_construction");
            yield return Hours(24 * 9 + 20);
            Assert.IsTrue(Session.Kingdom.Buildings.TrueForAll(b => b.Phase == BuildingPhase.Active));
            for (int i = 0; i < 240; i += 1) yield return null;
            var citizens = Object.FindFirstObjectByType<CitizenViews>();
            Assert.AreEqual(Session.Kingdom.Citizens.Count, citizens.Visible);
            yield return Picture("unity_village");
            Look((float)store.X, (float)store.Z, 215, 34);
            yield return Picture("unity_people");
            Assert.AreEqual(9, Object.FindFirstObjectByType<BuildingViews>().Count);
        }

        [UnityTest]
        public IEnumerator CompaniesMarchAndFight()
        {
            KingdomState kingdom = Session.Kingdom;
            Give(ResourceType.Tools, 90);
            Give(ResourceType.Stone, 40);
            kingdom.Gold = 900;
            Building store = kingdom.Buildings.Find(b => b.IsWarehouse);
            Assert.IsTrue(Build("barracks", (float)store.X, (float)store.Z));
            Building barracks = kingdom.Buildings.Find(b => b.Definition.Id == "barracks");
            barracks.Phase = BuildingPhase.Active;
            for (int i = 0; i < 60; i += 1) kingdom.Citizens.Add(new Citizen(kingdom.TakeId()));
            foreach (string unit in new[] { "infantry", "spearmen", "archers", "cavalry" }) Assert.IsTrue(Session.Issue(new Command { Type = CommandType.Recruit, Text = unit }), unit);
            Company[] own = Session.World.CompaniesIn(Session.Land).ToArray();
            Assert.AreEqual(4, own.Length);

            Game.Selection.Instance.Companies.Replace(own.Select(c => c.Id));
            Point goal = own[0].Position;
            Game.Selection.Instance.Command(CommandType.Move, 0, goal.X + 25, goal.Z + 18);
            Point before = own[0].Position;
            Session.SetSpeed(3);
            for (int i = 0; i < 240; i += 1) yield return null;
            Assert.IsTrue(own[0].Position.DistanceTo(before) > 3);
            Assert.AreEqual(own.Sum(c => c.Soldiers), Object.FindFirstObjectByType<CompanyViews>().SoldierCount);

            Session.Issue(new Command { Type = CommandType.DeclareWar, A = 1 });
            WorldState world = Session.World.State;
            // Open meadow west of the village.
            var field = new Point(58, 34);
            for (int i = 0; i < own.Length; i += 1)
            {
                own[i].Position = new Point(field.X + (i - 1.5) * 9, field.Z);
                own[i].Order = OrderType.None;
                own[i].Path.Clear();
            }
            var enemies = new[] { "infantry", "heavy_infantry", "archers" };
            for (int i = 0; i < enemies.Length; i += 1)
            {
                var enemy = new Company(world.NextCompanyId++, 1, AurenholdUnits.Get(enemies[i]), new Point(field.X + (i - 1) * 9, field.Z + 20));
                world.Army.Add(new ArmyEntry { Company = enemy, Region = Session.Region });
            }
            // Loading is the regular way to bring a changed state onto the maps.
            Session.Save("test-battle");
            Session.Load("test-battle");
            yield return null;
            Session.SetSpeed(1);
            Look((float)field.X, (float)field.Z + 10, 150, 42);
            for (int i = 0; i < 420; i += 1) yield return null;
            yield return Picture("unity_battle");
            Session.SetSpeed(3);
            for (int i = 0; i < 600; i += 1) yield return null;
            int soldiers = Session.World.State.Army.Sum(e => e.Company.Soldiers);
            Assert.Less(soldiers, 30 + 24);
            File.Delete(Path.Combine(GameSession.SaveFolder, "test-battle.kingdom"));
        }

        [UnityTest]
        public IEnumerator EveryPanelOpensAndTimeStopsInTheMenu()
        {
            var hud = Object.FindFirstObjectByType<Hud>();
            foreach (string panel in new[] { "Build", "Kingdom", "Army", "Court", "Envoys", "Trade", "World" })
            {
                hud.Toggle(panel);
                yield return null;
                Assert.AreEqual(panel, hud.OpenPanel);
                hud.Toggle(panel);
                Assert.IsNull(hud.OpenPanel);
            }
            hud.ToggleMenu();
            Assert.IsTrue(hud.MenuOpen);
            Assert.AreEqual(0, Session.Speed);
            long tick = Session.World.State.Tick;
            for (int i = 0; i < 20; i += 1) yield return null;
            Assert.AreEqual(tick, Session.World.State.Tick);
            hud.ToggleMenu();
            Assert.AreEqual(1, Session.Speed);
        }

        [UnityTest]
        public IEnumerator SavedCampaignReturnsInTheSameState()
        {
            yield return Hours(30);
            Session.SetSpeed(0);
            Session.Save("test-save");
            long tick = Session.World.State.Tick;
            int gold = Session.Kingdom.Gold;
            Session.StartNew(5);
            Assert.AreNotEqual(tick, Session.World.State.Tick);
            Session.Load("test-save");
            Assert.AreEqual(tick, Session.World.State.Tick);
            Assert.AreEqual(gold, Session.Kingdom.Gold);
            yield return null;
            yield return null;
            Assert.AreEqual(Session.Kingdom.Buildings.Count, Object.FindFirstObjectByType<BuildingViews>().Count);
            File.Delete(Path.Combine(GameSession.SaveFolder, "test-save.kingdom"));
        }

        [UnityTest]
        public IEnumerator LeavingARoomReturnsToTheOwnGame()
        {
            WorldSimulation before = Session.World;
            Session.Host("Tester", new MatchSettings { Players = 2 }, 27991);
            Assert.IsTrue(Session.InMatch);
            for (int i = 0; i < 600 && Session.Room == null; i += 1) yield return null;
            Assert.AreEqual(1, Session.ConnectedPlayers);
            Assert.AreEqual("At least two kingdoms are needed.", Session.StartMatch());
            Assert.AreEqual(string.Empty, Session.MatchMessage);
            Session.LeaveMatch();
            Assert.IsFalse(Session.InMatch);
            Assert.AreSame(before, Session.World);
        }
    }
}
