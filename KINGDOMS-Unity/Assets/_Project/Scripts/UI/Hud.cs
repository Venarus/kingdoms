using System.Collections.Generic;
using Kingdoms.Construction;
using Kingdoms.Core;
using Kingdoms.Game;
using Kingdoms.Military;
using Kingdoms.Population;
using Kingdoms.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>The interface in the game: status bar, side panels, selection, news and menu.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Hud : MonoBehaviour
    {
        private const int NewsShown = 3;
        private static readonly string[] MatchPanels = { "Build", "Army", "Kingdom", "Envoys", "Trade" };

        private static readonly ResourceType[] ShownGoods =
        {
            ResourceType.Gold, ResourceType.Bread, ResourceType.Wheat, ResourceType.Wood, ResourceType.Stone, ResourceType.IronOre, ResourceType.IronIngot, ResourceType.Tools,
        };

        [SerializeField] private StyleSheet style;
        [SerializeField] private StrategyCamera strategyCamera;

        private readonly Dictionary<ResourceType, Label> goods = new Dictionary<ResourceType, Label>();
        private readonly Dictionary<string, Button> tabs = new Dictionary<string, Button>();
        private readonly List<Button> speeds = new List<Button>();
        private VisualElement root;
        private VisualElement side;
        private ScrollView sideContent;
        private VisualElement context;
        private VisualElement news;
        private VisualElement box;
        private Label hint;
        private Label realmName;
        private Label date;
        private Label people;
        private Label mood;
        private Menu menu;
        private FrontMenu front;
        private FieldLabels field;
        private SmallMap map;
        private VisualElement hudRoot;
        private VisualElement standings;
        private VisualElement powers;
        private string powersSignature = string.Empty;
        private string powerHint = string.Empty;
        private VisualElement result;
        private VisualElement speedRow;
        private string standingsSignature = string.Empty;
        private bool watching;
        private Panels panels;
        private string open;
        private string signature = string.Empty;
        private string contextSignature = string.Empty;
        private int newsCount = -1;
        private int speedBeforeMenu = 1;
        private float nextRefresh;

        public string OpenPanel => open;

        public bool MenuOpen => menu.IsOpen;

        /// <summary>Opens a page of the main menu. For tours and tests.</summary>
        public void ShowFront(string page) => front.Show(page);

        public string FrontPage => front.Screen;

        public bool ResultShown => result.style.display == DisplayStyle.Flex;

        public void Configure(StyleSheet sheet, StrategyCamera view)
        {
            style = sheet;
            strategyCamera = view;
        }

        public void Toggle(string panel)
        {
            open = open == panel ? null : panel;
            AudioDirector.Play(Sound.Page);
            signature = string.Empty;
            side.style.display = open == null ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (KeyValuePair<string, Button> tab in tabs) tab.Value.EnableInClassList("on", tab.Key == open);
            Refresh();
        }

        public void ToggleMenu()
        {
            GameSession session = GameSession.Instance;
            if (!menu.IsOpen)
            {
                speedBeforeMenu = session.Speed;
                session.SetSpeed(0);
                menu.Open();
            }
            else
            {
                menu.Close();
                session.SetSpeed(speedBeforeMenu);
            }
            ShowSpeed();
        }

        public void Refresh()
        {
            GameSession session = GameSession.Instance;
            KingdomState kingdom = session.Kingdom;
            foreach (KeyValuePair<ResourceType, Label> item in goods) item.Value.text = (item.Key == ResourceType.Gold ? kingdom.Gold : kingdom.Stored(item.Key)).ToString();
            realmName.text = session.Realm.Name;
            int seconds = (int)(session.World.State.Tick * WorldSimulation.TickSeconds);
            date.text = session.Match != null ? $"{seconds / 60:00}:{seconds % 60:00}" : $"Day {kingdom.Day + 1}, {kingdom.HourOfDay:00}:00";
            int soldiers = 0;
            foreach (ArmyEntry entry in session.World.State.Army)
            {
                if (entry.Company.OwnerId == GameSession.Player) soldiers += entry.Company.Soldiers;
            }
            people.text = $"{kingdom.Citizens.Count} people, {PopulationSystem.FreeHousing(kingdom)} free homes, {soldiers} soldiers";
            int happiness = PopulationSystem.AverageHappiness(kingdom);
            mood.text = $"Mood {happiness}";
            mood.EnableInClassList("bad", happiness < 45);
            mood.EnableInClassList("good", happiness >= 65);
            RefreshNews(session.World.State);
            RefreshStandings(session);
            RefreshPowers(session);
            if (open != null)
            {
                string now = panels.Signature(open);
                if (now != signature)
                {
                    signature = now;
                    Vector2 scroll = sideContent.scrollOffset;
                    sideContent.Clear();
                    panels.Fill(open, sideContent);
                    sideContent.schedule.Execute(() => sideContent.scrollOffset = scroll);
                }
            }
            string selected = panels.ContextSignature();
            if (selected == contextSignature) return;
            contextSignature = selected;
            context.Clear();
            context.style.display = selected.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (selected.Length > 0) panels.FillContext(context);
        }

        private void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.styleSheets.Add(style);
            panels = new Panels(this);
            Build();
            GameSession.Instance.WorldChanged += OnWorldChanged;
            ScreenshotTour.TogglePanel = Toggle;
            ScreenshotTour.ShowFront = ShowFront;
            Settings.Restore(strategyCamera);
            if (Selection.Instance != null) Selection.Instance.PointerOverInterface = PointerOverInterface;
            Refresh();
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= OnWorldChanged;
        }

        private void OnWorldChanged()
        {
            signature = string.Empty;
            contextSignature = string.Empty;
            standingsSignature = string.Empty;
            powersSignature = string.Empty;
            powerHint = string.Empty;
            newsCount = -1;
            if (GameSession.Instance.Corrected) return;
            watching = false;
            result.style.display = DisplayStyle.None;
            field.Clear();
            if (open != null) Toggle(open);
            bool match = GameSession.Instance.Mode == GameMode.Match;
            if (match) AudioDirector.Play(Sound.Horn);
            foreach (KeyValuePair<string, Button> tab in tabs) tab.Value.style.display = !match || System.Array.IndexOf(MatchPanels, tab.Key) >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Refresh();
        }

        private void Build()
        {
            field = new FieldLabels();
            root.Add(field.Element);
            VisualElement hud = Ui.Box("root");
            hudRoot = hud;
            hud.pickingMode = PickingMode.Ignore;
            root.Add(hud);

            realmName = Ui.Text(string.Empty, "realm");
            VisualElement bar = Ui.Box("panel topbar", realmName);
            date = Ui.Text(string.Empty, "date");
            bar.Add(date);
            foreach (ResourceType type in ShownGoods)
            {
                Label value = Ui.Text("0", "goods-value");
                goods[type] = value;
                VisualElement entry = Ui.Box("goods", Ui.Icon("SM_RES_" + type, "goods-icon"), value);
                entry.tooltip = type.ToString();
                bar.Add(entry);
            }
            bar.Add(Ui.Box("grow"));
            people = Ui.Text(string.Empty, "muted");
            people.style.marginRight = 14;
            mood = Ui.Text(string.Empty, "");
            mood.style.marginRight = 14;
            bar.Add(people);
            bar.Add(mood);
            speedRow = Ui.Box("row");
            bar.Add(speedRow);
            string[] names = { "Pause", "1x", "2x", "4x" };
            for (int i = 0; i < names.Length; i += 1)
            {
                int index = i;
                Button button = Ui.Button(names[i], () => SetSpeed(index));
                speeds.Add(button);
                speedRow.Add(button);
            }
            bar.Add(Ui.Button("Menu", ToggleMenu));
            hud.Add(bar);

            VisualElement tabRow = Ui.Box("tabs");
            foreach (string name in Panels.Names)
            {
                string panel = name;
                Button tab = Ui.Button(name, () => Toggle(panel), "tab");
                tabs[name] = tab;
                tabRow.Add(tab);
            }
            hud.Add(tabRow);

            powers = Ui.Box("panel powers");
            powers.style.display = DisplayStyle.None;
            hud.Add(powers);
            side = Ui.Box("panel side");
            side.style.display = DisplayStyle.None;
            sideContent = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            sideContent.AddToClassList("grow");
            side.Add(sideContent);
            hud.Add(side);

            context = Ui.Box("panel context");
            context.style.display = DisplayStyle.None;
            hud.Add(context);
            news = Ui.Box("panel news");
            hud.Add(news);
            hint = Ui.Text(string.Empty, "hint");
            hint.pickingMode = PickingMode.Ignore;
            hud.Add(hint);
            box = Ui.Box("box");
            box.pickingMode = PickingMode.Ignore;
            box.style.display = DisplayStyle.None;
            hud.Add(box);
            map = new SmallMap(strategyCamera);
            hud.Add(map.Element);
            standings = Ui.Box("panel standings");
            standings.style.display = DisplayStyle.None;
            hud.Add(standings);
            result = Ui.Box("shade");
            result.style.display = DisplayStyle.None;
            hud.Add(result);
            menu = new Menu(this, strategyCamera);
            hud.Add(menu.Element);
            front = new FrontMenu(strategyCamera);
            root.Add(front.Element);
            ShowSpeed();
        }

        private void Update()
        {
            front.Update();
            bool title = GameSession.Instance.Mode == GameMode.Title;
            hudRoot.style.display = title ? DisplayStyle.None : DisplayStyle.Flex;
            field.Update(root.panel);
            if (title)
            {
                if (menu.IsOpen) menu.Close();
                return;
            }
            map.Update();
            ShowResult();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                bool placing = Selection.Instance != null && Selection.Instance.Placing != null;
                bool aiming = Selection.Instance != null && (Selection.Instance.AimingAdvance || Selection.Instance.AimingPower >= 0);
                if (keyboard.escapeKey.wasPressedThisFrame && !placing && !aiming) ToggleMenu();
                if (!menu.IsOpen)
                {
                    if (keyboard.spaceKey.wasPressedThisFrame && !GameSession.Instance.InMatch) SetSpeed(GameSession.Instance.Speed == 0 ? 1 : 0);
                    if (keyboard.bKey.wasPressedThisFrame) Toggle("Build");
                }
            }
            if (strategyCamera != null)
            {
                strategyCamera.PointerBusy = PointerOverInterface();
                strategyCamera.KeyboardBusy = menu.IsOpen;
            }
            if (Selection.Instance != null) Selection.Instance.KeyboardBusy = menu.IsOpen;
            speedRow.style.display = GameSession.Instance.InMatch ? DisplayStyle.None : DisplayStyle.Flex;
            ShowBox();
            ShowHint();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            Refresh();
        }

        private void SetSpeed(int index)
        {
            GameSession.Instance.SetSpeed(index);
            ShowSpeed();
        }

        private void ShowSpeed()
        {
            for (int i = 0; i < speeds.Count; i += 1) speeds[i].EnableInClassList("on", GameSession.Instance.Speed == i);
        }

        private void ShowBox()
        {
            Rect? area = Selection.Instance != null ? Selection.Instance.Box : null;
            box.style.display = area.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (!area.HasValue) return;
            Vector2 a = ToPanel(new Vector2(area.Value.xMin, area.Value.yMax));
            Vector2 b = ToPanel(new Vector2(area.Value.xMax, area.Value.yMin));
            box.style.left = a.x;
            box.style.top = a.y;
            box.style.width = b.x - a.x;
            box.style.height = b.y - a.y;
        }

        private void ShowHint()
        {
            Selection selection = Selection.Instance;
            string text = string.Empty;
            if (selection != null && selection.Placing != null)
            {
                text = selection.PlacementState == PlacementResult.Allowed ? "Click to build. R turns, Shift builds several, right click cancels." : Panels.Explain(selection.PlacementState);
            }
            else if (powerHint.Length > 0) text = powerHint;
            else if (GameSession.Instance.MatchMessage.Length > 0) text = GameSession.Instance.MatchMessage;
            else if (selection != null && selection.Hovered != null)
            {
                Company company = selection.Hovered;
                string owner = GameSession.Instance.World.State.Find(company.OwnerId).Name;
                text = $"{company.Definition.DisplayName} of {owner}, {company.Soldiers}/{company.Definition.Soldiers}. {company.Definition.Role}";
                if (selection.Intent.Length > 0) text = $"{selection.Intent}. {company.Definition.Role}";
            }
            else if (selection != null && selection.Intent.Length > 0) text = selection.Intent;
            if (hint.text != text) hint.text = text;
        }

        private void RefreshNews(WorldState world)
        {
            if (world.News.Count == newsCount && world.News.Count < WorldState.NewsLimit) return;
            newsCount = world.News.Count;
            news.Clear();
            news.Add(Ui.Text("Chronicle", "section"));
            int shown = 0;
            for (int i = world.News.Count - 1; i >= 0 && shown < NewsShown; i -= 1)
            {
                WorldNews item = world.News[i];
                news.Add(Ui.Text($"Day {item.Day + 1}: {item.Text}", item.RealmId == GameSession.Player ? "news-line" : "news-line muted"));
                shown += 1;
            }
            if (shown == 0) news.Add(Ui.Text("Your reign begins.", "news-line muted"));
        }

        // Renown of the ruler and the two powers of the people.
        private void RefreshPowers(GameSession session)
        {
            bool shown = session.Match != null && !session.Realm.Defeated && !session.Match.Over;
            powers.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown || Selection.Instance == null) return;
            People folk = Peoples.Of(session.Region);
            int aiming = Selection.Instance.AimingPower;
            string now = $"{(int)session.Realm.Renown} {aiming} {session.World.PowerObstacle(GameSession.Player, 0)} {session.World.PowerObstacle(GameSession.Player, 1)}";
            if (now == powersSignature) return;
            powersSignature = now;
            powers.Clear();
            powers.Add(Ui.Box("between", Ui.Text("Renown", "power-title"), Ui.Text(((int)session.Realm.Renown).ToString(), "power-title")));
            for (int i = 0; i < folk.Powers.Length; i += 1)
            {
                int index = i;
                Power power = folk.Powers[i];
                string obstacle = session.World.PowerObstacle(GameSession.Player, i);
                float share = obstacle == null ? 1 : Mathf.Min((float)session.Realm.Renown / power.Cost, 1 - Mathf.Max(0, session.Realm.PowerReady[i] - session.World.State.Tick) / (power.RestSeconds * 10f));
                VisualElement card = Ui.Box(
                    obstacle != null ? "power off" : aiming == i ? "power on" : "power",
                    Ui.Box("between", Ui.Text(power.Name, "power-name"), Ui.Text(i == 0 ? "T" : "Y", "muted")),
                    Ui.Bar(share, PowerViews.ColorOf(power.Kind)),
                    Ui.Text(obstacle ?? (aiming == i ? "Choose a place" : $"Ready, {power.Cost} renown"), obstacle == null ? "role good" : "role"));
                card.RegisterCallback<ClickEvent>(_ =>
                {
                    AudioDirector.Play(Sound.Click);
                    Selection.Instance.AimPower(index);
                    Refresh();
                });
                card.RegisterCallback<PointerEnterEvent>(_ => powerHint = $"{power.Name}. {power.Text}");
                card.RegisterCallback<PointerLeaveEvent>(_ => powerHint = string.Empty);
                powers.Add(card);
            }
        }

        // Who is still in the match, and how many banners everybody holds.
        private void RefreshStandings(GameSession session)
        {
            MatchState match = session.Match;
            standings.style.display = match == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (match == null) return;
            var text = new System.Text.StringBuilder();
            foreach (Realm realm in session.World.State.Realms)
            {
                Building seat = realm.Kingdom.Buildings.Find(b => b.Definition.Id == AurenholdBuildings.Stronghold);
                text.Append(realm.Id).Append(realm.Defeated).Append(match.Banners.FindAll(b => b.OwnerId == realm.Id).Count).Append(' ').Append(seat == null ? 0 : seat.Health * 20 / seat.Definition.MaxHealth).Append(match.HeldHours).Append(match.HolderId);
            }
            string now = text.ToString();
            if (now == standingsSignature) return;
            standingsSignature = now;
            standings.Clear();
            foreach (Realm realm in session.World.State.Realms)
            {
                Building seat = realm.Kingdom.Buildings.Find(b => b.Definition.Id == AurenholdBuildings.Stronghold);
                VisualElement colour = Ui.Box("banner-dot");
                colour.style.backgroundColor = Heraldry.Of(realm.Id);
                int held = match.Banners.FindAll(b => b.OwnerId == realm.Id).Count;
                VisualElement line = Ui.Box("row", colour, Ui.Text(realm.Name, realm.Defeated ? "grow muted" : realm.Id == GameSession.Player ? "grow good" : "grow"), Ui.Text(realm.Defeated ? "fallen" : $"{held} {(held == 1 ? "banner" : "banners")}", "muted"));
                standings.Add(line);
                if (!realm.Defeated && seat != null) standings.Add(Ui.Bar((float)seat.Health / seat.Definition.MaxHealth, Heraldry.Of(realm.Id)));
            }
            if (match.HolderId >= 0) standings.Add(Ui.Text($"{session.World.State.Find(match.HolderId).Name} holds every banner: {24 - match.HeldHours} hours to victory", "bad"));
        }

        // Victory and defeat are told once; whoever wants may stay and watch.
        private void ShowResult()
        {
            GameSession session = GameSession.Instance;
            MatchState match = session.Match;
            bool lost = match != null && session.Realm.Defeated;
            bool over = match != null && match.Over;
            if (watching && !over || (!lost && !over) || result.style.display == DisplayStyle.Flex && result.userData is bool shown && shown == over) return;
            if (watching && over && result.userData is bool seen && seen) return;
            result.userData = over;
            bool won = over && match.Winners.Contains(GameSession.Player);
            KingdomState kingdom = session.Kingdom;
            int minutes = (int)(session.World.State.Tick * WorldSimulation.TickSeconds / 60);
            string winners = string.Join(" and ", match.Winners.ConvertAll(id => session.World.State.Find(id).Name));
            result.Clear();
            result.Add(Ui.Box(
                "panel result",
                Ui.Text(won ? "Victory" : "Defeat", won ? "result-title good" : "result-title bad"),
                Ui.Text(won ? "The land is yours." : lost ? "Your stronghold has fallen." : "Another holds the land.", "result-line"),
                over ? Ui.Text($"{winners} won after {minutes} minutes.", "result-line") : Ui.Text("The others still fight. You may stay and watch.", "result-line"),
                Ui.Text($"Gold earned {kingdom.Produced[(int)ResourceType.Gold]}, tools forged {kingdom.Produced[(int)ResourceType.Tools]}, bread baked {kingdom.Produced[(int)ResourceType.Bread]}", "text muted"),
                Ui.Box("row", Ui.Button("Watch the field", () =>
                {
                    watching = true;
                    result.style.display = DisplayStyle.None;
                }), Ui.Button("Main menu", () => GameSession.Instance.ShowTitle()))));
            result.style.display = DisplayStyle.Flex;
        }

        private bool PointerOverInterface()
        {
            if (Mouse.current == null || root?.panel == null) return false;
            VisualElement hit = root.panel.Pick(ToPanel(Mouse.current.position.ReadValue()));
            return hit != null && hit != root && !hit.ClassListContains("root");
        }

        private Vector2 ToPanel(Vector2 screen)
        {
            return RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
        }
    }
}
