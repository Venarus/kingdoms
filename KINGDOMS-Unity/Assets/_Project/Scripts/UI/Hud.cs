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
        private Panels panels;
        private string open;
        private string signature = string.Empty;
        private string contextSignature = string.Empty;
        private int newsCount = -1;
        private int speedBeforeMenu = 1;
        private float nextRefresh;

        public string OpenPanel => open;

        public bool MenuOpen => menu.IsOpen;

        public void Configure(StyleSheet sheet, StrategyCamera view)
        {
            style = sheet;
            strategyCamera = view;
        }

        public void Toggle(string panel)
        {
            open = open == panel ? null : panel;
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
            date.text = $"Day {kingdom.Day + 1}, {kingdom.HourOfDay:00}:00";
            people.text = $"{kingdom.Citizens.Count} people, {PopulationSystem.FreeHousing(kingdom)} free homes";
            int happiness = PopulationSystem.AverageHappiness(kingdom);
            mood.text = $"Mood {happiness}";
            mood.EnableInClassList("bad", happiness < 45);
            mood.EnableInClassList("good", happiness >= 65);
            RefreshNews(session.World.State);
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
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 32);
            if (font != null) root.style.unityFontDefinition = FontDefinition.FromFont(font);
            panels = new Panels(this);
            Build();
            GameSession.Instance.WorldChanged += OnWorldChanged;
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
            newsCount = -1;
            Refresh();
        }

        private void Build()
        {
            VisualElement hud = Ui.Box("root");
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
            string[] names = { "Pause", "1x", "3x", "8x" };
            for (int i = 0; i < names.Length; i += 1)
            {
                int index = i;
                Button button = Ui.Button(names[i], () => SetSpeed(index));
                speeds.Add(button);
                bar.Add(button);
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
            menu = new Menu(this, strategyCamera);
            hud.Add(menu.Element);
            ShowSpeed();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                bool placing = Selection.Instance != null && Selection.Instance.Placing != null;
                if (keyboard.escapeKey.wasPressedThisFrame && !placing) ToggleMenu();
                if (!menu.IsOpen)
                {
                    if (keyboard.spaceKey.wasPressedThisFrame) SetSpeed(GameSession.Instance.Speed == 0 ? 1 : 0);
                    if (keyboard.digit1Key.wasPressedThisFrame) SetSpeed(1);
                    if (keyboard.digit2Key.wasPressedThisFrame) SetSpeed(2);
                    if (keyboard.digit3Key.wasPressedThisFrame) SetSpeed(3);
                    if (keyboard.bKey.wasPressedThisFrame) Toggle("Build");
                }
            }
            if (strategyCamera != null)
            {
                strategyCamera.PointerBusy = PointerOverInterface();
                strategyCamera.KeyboardBusy = menu.IsOpen;
            }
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
            else if (GameSession.Instance.MatchMessage.Length > 0) text = GameSession.Instance.MatchMessage;
            if (hint.text != text) hint.text = text;
        }

        private void RefreshNews(WorldState world)
        {
            if (world.News.Count == newsCount && world.News.Count < WorldState.NewsLimit) return;
            newsCount = world.News.Count;
            news.Clear();
            news.Add(Ui.Text("Chronicle", "section"));
            int shown = 0;
            for (int i = world.News.Count - 1; i >= 0 && shown < 6; i -= 1)
            {
                WorldNews item = world.News[i];
                news.Add(Ui.Text($"Day {item.Day + 1}: {item.Text}", item.RealmId == GameSession.Player ? "news-line" : "news-line muted"));
                shown += 1;
            }
            if (shown == 0) news.Add(Ui.Text("Your reign begins.", "news-line muted"));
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
