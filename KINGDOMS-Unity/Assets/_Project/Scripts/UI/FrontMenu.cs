using System;
using System.Collections.Generic;
using System.Linq;
using Kingdoms.Core;
using Kingdoms.Game;
using Kingdoms.Military;
using Kingdoms.Multiplayer;
using Kingdoms.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>Everything before a game: main menu, match setup, rooms on the local network, lobby, settings, credits.</summary>
    internal sealed class FrontMenu
    {
        private static readonly RegionId[] Peoples = { RegionId.Aurenhold, RegionId.Varkhen, RegionId.Thalmor, RegionId.Eldraeth, RegionId.Drakhmar };

        private readonly StrategyCamera view;
        private readonly VisualElement column;
        private readonly VisualElement sheet;
        private readonly VisualElement folk;
        private readonly Label message;
        private MatchSettings rules = new MatchSettings();
        private RegionId people;
        private string screen = "main";
        private string drawn = string.Empty;
        private string address;
        private string playerName;
        private int drawnRoom = -1;
        private string roomList = string.Empty;
        private string mapKey = string.Empty;
        private Texture2D map;

        public FrontMenu(StrategyCamera view)
        {
            this.view = view;
            playerName = PlayerPrefs.GetString("player-name", Environment.UserName.Length > 0 ? Environment.UserName : "Ruler");
            address = PlayerPrefs.GetString("match-address", "192.168.1.");
            people = (RegionId)Mathf.Clamp(PlayerPrefs.GetInt("people", 0), 0, 4);
            column = Ui.Box("front-column");
            sheet = Ui.Box("panel front-sheet");
            message = Ui.Text(string.Empty, "front-message");
            folk = Ui.Box("panel front-folk");
            Element = Ui.Box("front", column, sheet, folk, message);
        }

        public VisualElement Element { get; }

        public string Screen => screen;

        public void Show(string name)
        {
            screen = name;
            drawn = string.Empty;
            message.text = string.Empty;
            GameSession.Instance.LookForRooms(name == "rooms");
            Update();
        }

        public void Tell(string text) => message.text = text;

        public void Update()
        {
            GameSession session = GameSession.Instance;
            bool visible = session.Mode == GameMode.Title;
            Element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                if (screen != "main") Show("main");
                return;
            }
            // The room opens as soon as the host lets the player in, and closes with the connection.
            if (session.Room != null && screen != "room") Show("room");
            else if (screen == "room" && !session.InMatch)
            {
                string reason = session.MatchMessage;
                Show("multi");
                message.text = reason;
            }
            else if (session.MatchMessage.Length > 0 && message.text != session.MatchMessage) message.text = session.MatchMessage;
            if (screen == "room" && drawnRoom != session.RoomVersion) drawn = string.Empty;
            if (screen == "rooms")
            {
                string now = string.Join(";", session.Rooms.Select(r => $"{r.Address}:{r.Port} {r.Name} {r.Players}/{r.Places} {r.Map}"));
                if (now != roomList)
                {
                    roomList = now;
                    drawn = string.Empty;
                }
            }
            if (drawn == screen) return;
            drawn = screen;
            Draw();
        }

        private void Draw()
        {
            column.Clear();
            sheet.Clear();
            folk.style.display = DisplayStyle.None;
            column.Add(Ui.Text("Kingdoms", "front-title"));
            column.Add(Ui.Text("Eldoria, age of fractured thrones", "front-motto"));
            sheet.style.display = screen == "main" ? DisplayStyle.None : DisplayStyle.Flex;
            switch (screen)
            {
                case "single": Single(); break;
                case "multi": Multi(); break;
                case "host": Host(); break;
                case "rooms": Rooms(); break;
                case "room": Room(); break;
                case "settings":
                    sheet.Add(Ui.Text("Settings", "title"));
                    sheet.Add(Settings.Build(view));
                    Back("main");
                    break;
                case "credits": Credits(); break;
                default: Main(); break;
            }
        }

        private void Entry(string text, Action action, bool enabled = true) => column.Add(Ui.Button(text, action, "front-button", enabled));

        private void Back(string to) => column.Add(Ui.Button("Back", () => Show(to), "front-button"));

        private void Main()
        {
            Entry("Continue", Continue, GameSession.Exists(Menu.Slot));
            Entry("Singleplayer", () => Show("single"));
            Entry("Multiplayer", () => Show("multi"));
            Entry("Settings", () => Show("settings"));
            Entry("Credits", () => Show("credits"));
            Entry("Exit", Application.Quit);
        }

        private void Continue()
        {
            try
            {
                GameSession.Instance.Load(Menu.Slot);
            }
            catch (Exception error) when (error is System.IO.InvalidDataException || error is System.IO.IOException || error is KeyNotFoundException)
            {
                message.text = $"The saved game could not be opened: {error.Message}";
            }
        }

        // ---- alone -------------------------------------------------------------------

        private void Single()
        {
            rules.Players = 1;
            rules.AiOpponents = Mathf.Max(1, rules.AiOpponents);
            sheet.Add(Ui.Text("Battle against opponents", "title"));
            sheet.Add(PeopleRow(people, choice =>
            {
                people = choice;
                PlayerPrefs.SetInt("people", (int)choice);
                Redraw();
            }));
            sheet.Add(Rules(rules, true, Redraw));
            sheet.Add(Ui.Box("row", Ui.Button("Start the battle", () => Launch(() => GameSession.Instance.Skirmish(playerName, people, Copy(rules))), "front-start")));
            Back("main");
            column.Add(Ui.Text("Campaign", "front-section"));
            column.Add(Ui.Text("Rule one realm in peace and war with five living kingdoms.", "front-note"));
            foreach (RegionId region in Peoples)
            {
                RegionId home = region;
                column.Add(Ui.Button(region.ToString(), () => GameSession.Instance.StartNew(Environment.TickCount & 0x7fffffff, home), "front-small"));
            }
        }

        private void Redraw()
        {
            drawn = string.Empty;
            Update();
        }

        private static MatchSettings Copy(MatchSettings from)
        {
            return new MatchSettings
            {
                RoomName = from.RoomName, Players = from.Players, AiOpponents = from.AiOpponents, Theme = from.Theme, Seed = from.Seed, Size = from.Size,
                Wealth = from.Wealth, GrownTown = from.GrownTown, Difficulty = from.Difficulty, Speed = from.Speed, BannerVictory = from.BannerVictory,
            };
        }

        private void Launch(Action start)
        {
            try
            {
                start();
            }
            catch (System.IO.InvalidDataException error)
            {
                message.text = error.Message;
            }
        }

        // ---- with friends ---------------------------------------------------------------

        private void Multi()
        {
            Entry("Host game", () => Show("host"));
            Entry("Find LAN games", () => Show("rooms"));
            if (GameSession.Instance.CanReturn) Entry("Return to the last match", ReturnToMatch);
            Back("main");
            sheet.Add(Ui.Text("Play with friends", "title"));
            sheet.Add(NameField());
            sheet.Add(Ui.Text("Join by address", "section"));
            var field = new TextField("Address of the host") { value = address, maxLength = 64 };
            field.RegisterValueChangedCallback(e => address = e.newValue);
            sheet.Add(field);
            sheet.Add(Ui.Box("row", Ui.Button("Join", () => JoinAt(address.Trim(), GameSession.DefaultPort), "front-start")));
            sheet.Add(Ui.Text("How it works", "section"));
            sheet.Add(Ui.Text("One of you hosts, the others find the room on the same network. If a room does not show up, enter the address the host sees in the lobby.", "text"));
            sheet.Add(Ui.Text($"Windows may ask the host once whether the game may use private networks: allow it. Ports: TCP {GameSession.DefaultPort}, UDP {LanBeacon.DefaultPort}.", "text muted"));
        }

        private VisualElement NameField()
        {
            var field = new TextField("Your name") { value = playerName, maxLength = Lobby.NameLimit };
            field.RegisterValueChangedCallback(e =>
            {
                playerName = e.newValue;
                PlayerPrefs.SetString("player-name", playerName);
            });
            return field;
        }

        private void JoinAt(string host, int port)
        {
            PlayerPrefs.SetString("match-address", host);
            message.text = $"Knocking at {host} ...";
            GameSession.Instance.Join(host, port, playerName);
            if (!GameSession.Instance.InMatch) message.text = GameSession.Instance.MatchMessage;
        }

        private void ReturnToMatch()
        {
            GameSession.Instance.ReturnToMatch(playerName);
            if (!GameSession.Instance.InMatch) message.text = GameSession.Instance.MatchMessage;
        }

        private void Host()
        {
            rules.Players = Mathf.Max(2, rules.Players);
            if (rules.Players + rules.AiOpponents > MatchSettings.MaxRealms) rules.AiOpponents = MatchSettings.MaxRealms - rules.Players;
            sheet.Add(Ui.Text("Host a game", "title"));
            sheet.Add(NameField());
            var room = new TextField("Room name") { value = rules.RoomName, maxLength = 40 };
            room.RegisterValueChangedCallback(e => rules.RoomName = e.newValue);
            sheet.Add(room);
            sheet.Add(Rules(rules, true, Redraw));
            sheet.Add(Ui.Box("row", Ui.Button("Open the room", OpenRoom, "front-start")));
            Back("multi");
        }

        private void OpenRoom()
        {
            try
            {
                GameSession.Instance.Host(playerName, Copy(rules));
            }
            catch (System.Net.Sockets.SocketException error)
            {
                message.text = $"The room could not be opened: {error.Message}";
            }
        }

        private void Rooms()
        {
            sheet.Add(Ui.Text("Rooms on your network", "title"));
            IReadOnlyList<LanRoom> rooms = GameSession.Instance.Rooms;
            if (rooms.Count == 0) sheet.Add(Ui.Text("Looking for rooms ...", "text muted"));
            foreach (LanRoom room in rooms)
            {
                LanRoom goal = room;
                bool open = room.SameVersion && room.Players < room.Places;
                sheet.Add(Ui.Box(
                    open ? "card" : "card off",
                    Ui.Box("grow", Ui.Text(room.Name, "card-name"), Ui.Text($"Host {room.Host}, {room.Map}", "muted")),
                    Ui.Text($"{room.Players}/{room.Places}", "card-name"),
                    Ui.Button(room.SameVersion ? "Join" : "Other version", () => JoinAt(goal.Address, goal.Port), "", open)));
            }
            sheet.Add(Ui.Text("The list refreshes by itself. A room that stays invisible can still be joined by address.", "text muted"));
            Back("multi");
        }

        private void Room()
        {
            GameSession session = GameSession.Instance;
            Lobby room = session.Room;
            drawnRoom = session.RoomVersion;
            if (room == null) return;
            sheet.Add(Ui.Text(room.Settings.RoomName, "title"));
            sheet.Add(Ui.Text(session.IsHost ? $"Friends find this room by themselves, or join by address: {OwnAddresses()}" : "Choose your people and tell the host when you are ready.", "text muted"));
            for (int i = 0; i < room.Seats.Count; i += 1)
            {
                LobbySeat seat = room.Seats[i];
                bool own = i == session.Seat;
                VisualElement colour = Ui.Box("banner-dot");
                colour.style.backgroundColor = Heraldry.Of(i);
                string state = !seat.Taken ? "open" : seat.Ai ? "opponent" : seat.Host ? "host" : seat.Ready ? "ready" : "choosing";
                sheet.Add(Ui.Box(
                    seat.Taken ? "card" : "card off",
                    colour,
                    seat.Taken ? Ui.Icon($"SM_{GameLibrary.CodeOf(seat.People)}_Stronghold_A", "seat-icon") : null,
                    Ui.Box("grow", Ui.Text(seat.Taken ? seat.Name : "Waiting for a player", own ? "card-name good" : "card-name"), Ui.Text(seat.Taken ? seat.People.ToString() : string.Empty, "muted")),
                    Ui.Text(state, state == "ready" || state == "host" ? "good" : "muted")));
            }
            LobbySeat mine = session.Seat >= 0 && session.Seat < room.Seats.Count ? room.Seats[session.Seat] : new LobbySeat();
            sheet.Add(PeopleRow(mine.People, choice =>
            {
                PlayerPrefs.SetInt("people", (int)choice);
                people = choice;
                session.Choose(choice, mine.Ready);
            }));
            sheet.Add(Rules(room.Settings, session.IsHost, () =>
            {
                rules = Copy(room.Settings);
                session.ChangeRoom(Copy(room.Settings));
            }));
            if (session.IsHost)
            {
                sheet.Add(Ui.Box("row", Ui.Button("Start the match", () =>
                {
                    string missing = session.StartMatch();
                    if (missing != null) message.text = missing;
                }, "front-start", room.Obstacle() == null), Ui.Text(room.Obstacle() ?? "Everybody is ready.", "muted")));
            }
            else sheet.Add(Ui.Button(mine.Ready ? "Not ready yet" : "I am ready", () => session.Choose(mine.People, !mine.Ready), mine.Ready ? "front-start on" : "front-start"));
            column.Add(Ui.Button("Leave the room", () =>
            {
                session.LeaveMatch();
                Show("multi");
            }, "front-button"));
        }

        private static string OwnAddresses()
        {
            var list = new List<string>();
            foreach (System.Net.NetworkInformation.NetworkInterface adapter in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (System.Net.NetworkInformation.UnicastIPAddressInformation item in adapter.GetIPProperties().UnicastAddresses)
                {
                    if (item.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(item.Address) && !item.Address.ToString().StartsWith("169.254")) list.Add(item.Address.ToString());
                }
            }
            return list.Count == 0 ? "no network" : string.Join(" or ", list);
        }

        // ---- shared pieces -------------------------------------------------------------------

        // What makes the chosen people different, beside the sheet.
        private void Describe(RegionId region)
        {
            People own = World.Peoples.Of(region);
            UnitDefinition elite = AurenholdUnits.Get(own.EliteId);
            folk.Clear();
            folk.style.display = DisplayStyle.Flex;
            folk.Add(Ui.Text(region.ToString(), "title"));
            folk.Add(Ui.Text(own.TraitName, "section"));
            folk.Add(Ui.Text(own.TraitText, "text"));
            folk.Add(Ui.Text("Elite company", "section"));
            folk.Add(Ui.Box("row", Ui.Icon(elite.AssetId, "folk-icon"), Ui.Box("grow", Ui.Text(elite.DisplayName, "card-name"), Ui.Text(elite.Role, "text"))));
            folk.Add(Ui.Text("Powers of the ruler", "section"));
            foreach (Power power in own.Powers)
            {
                folk.Add(Ui.Box("between", Ui.Text(power.Name, "card-name"), Ui.Text($"{power.Cost} renown", "muted")));
                folk.Add(Ui.Text(power.Text, "text"));
            }
            folk.Add(Ui.Text("Renown comes from fallen enemies and from banners you hold.", "role"));
        }

        private VisualElement PeopleRow(RegionId chosen, Action<RegionId> choose)
        {
            Describe(chosen);
            VisualElement row = Ui.Box("wrap");
            foreach (RegionId region in Peoples)
            {
                RegionId wish = region;
                Button button = Ui.Button(string.Empty, () => choose(wish), region == chosen ? "people on" : "people");
                button.Add(Ui.Icon($"SM_{GameLibrary.CodeOf(region)}_Stronghold_A", "people-icon"));
                button.Add(Ui.Text(region.ToString(), "people-name"));
                row.Add(button);
            }
            return row;
        }

        private VisualElement Rules(MatchSettings s, bool editable, Action changed)
        {
            VisualElement list = Ui.Box("grow");
            VisualElement Choice(string label, params (string Text, bool On, Action Pick)[] options)
            {
                VisualElement row = Ui.Box("row rule", Ui.Text(label, "rule-name"));
                foreach ((string text, bool on, Action pick) in options)
                {
                    if (!editable && !on) continue;
                    row.Add(Ui.Button(text, () =>
                    {
                        pick();
                        changed();
                    }, on ? "slim on" : "slim", editable));
                }
                return row;
            }

            VisualElement Number(string label, int value, int low, int high, Action<int> set)
            {
                VisualElement row = Ui.Box("row rule", Ui.Text(label, "rule-name"));
                if (editable) row.Add(Ui.Button("-", () => { set(value - 1); changed(); }, "slim", value > low));
                row.Add(Ui.Text(value.ToString(), "rule-value"));
                if (editable) row.Add(Ui.Button("+", () => { set(value + 1); changed(); }, "slim", value < high));
                return row;
            }

            bool alone = s.Players == 1;
            if (!alone) list.Add(Number("Players", s.Players, 2, MatchSettings.MaxRealms - s.AiOpponents, v => s.Players = v));
            list.Add(Number("Opponents", s.AiOpponents, alone ? 1 : 0, MatchSettings.MaxRealms - s.Players, v => s.AiOpponents = v));
            list.Add(Choice("Map", Peoples.Select(t => (GameSession.MapName(t), s.Theme == t, (Action)(() => s.Theme = t))).ToArray()));
            list.Add(Choice("Size", ((MapSize[])Enum.GetValues(typeof(MapSize))).Select(m => (m.ToString(), s.RealSize == m, (Action)(() => s.Size = m))).ToArray()));
            VisualElement seed = Ui.Box("row rule", Ui.Text("Land", "rule-name"), Ui.Text($"No. {s.Seed}", "rule-value"));
            if (editable) seed.Add(Ui.Button("Another land", () => { s.Seed = UnityEngine.Random.Range(1, 10000); changed(); }, "slim"));
            list.Add(seed);
            list.Add(Choice("Goods", ("Lean", s.Wealth == 0, () => s.Wealth = 0), ("Normal", s.Wealth == 1, () => s.Wealth = 1), ("Rich", s.Wealth == 2, () => s.Wealth = 2)));
            list.Add(Choice("Start", ("Village", !s.GrownTown, () => s.GrownTown = false), ("Town with army", s.GrownTown, () => s.GrownTown = true)));
            if (s.AiOpponents > 0) list.Add(Choice("Difficulty", ((Difficulty[])Enum.GetValues(typeof(Difficulty))).Select(d => (d.ToString(), s.Difficulty == d, (Action)(() => s.Difficulty = d))).ToArray()));
            list.Add(Choice("Speed", (new[] { 75, 100, 150, 200 }).Select(v => ((v / 100f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x", s.Speed == v, (Action)(() => s.Speed = v))).ToArray()));
            list.Add(Choice("Victory", ("Strongholds and banners", s.BannerVictory, () => s.BannerVictory = true), ("Strongholds only", !s.BannerVictory, () => s.BannerVictory = false)));
            return Ui.Box("row rules", list, Preview(s));
        }

        private VisualElement Preview(MatchSettings s)
        {
            string key = $"{s.Theme} {s.Seed} {s.RealSize} {s.Realms}";
            var land = new BattlefieldTerrain(s);
            if (key != mapKey)
            {
                mapKey = key;
                if (map != null) UnityEngine.Object.Destroy(map);
                map = MapPainter.Paint(land, 190);
            }
            VisualElement picture = Ui.Box("map-preview");
            picture.style.backgroundImage = map;
            void Mark(Point place, Color color, string style)
            {
                Vector2 at = MapPainter.ToMap(land, place.X, place.Z);
                VisualElement mark = Ui.Box(style);
                mark.style.left = Length.Percent(at.x * 100);
                mark.style.top = Length.Percent(at.y * 100);
                mark.style.backgroundColor = color;
                picture.Add(mark);
            }

            for (int i = 0; i < land.Starts.Count; i += 1) Mark(land.Starts[i], Heraldry.Of(i), "map-start");
            foreach (Banner banner in land.CreateBanners()) Mark(banner.Place, Heraldry.Neutral, "map-banner");
            return picture;
        }

        private void Credits()
        {
            sheet.Add(Ui.Text("Credits", "title"));
            sheet.Add(Ui.Text("Buildings, soldiers, trees, textures and icons were made for KINGDOMS in its own Three.js workshop.", "text"));
            sheet.Add(Ui.Text("Music", "section"));
            sheet.Add(Ui.Text("RandomMind: The Old Tower Inn, The Bard's Tale, Victory Theme. cynicmusic: Battle Theme A. (CC0)", "text"));
            sheet.Add(Ui.Text("Sounds", "section"));
            sheet.Add(Ui.Text("artisticdude, TinyWorlds, Umplix, jasinski, JaggedStone, StarNinjas, Eldritch Grim, Ben Jaszczak and Brian Nelson. (CC0)", "text"));
            sheet.Add(Ui.Text("Ground detail and letters", "section"));
            sheet.Add(Ui.Text("Leafy Grass by Charlotte Baglioni, Poly Haven (CC0). Fonts Cinzel and Alegreya (SIL Open Font License).", "text"));
            Back("main");
        }
    }

    /// <summary>Settings of picture, sound and camera, the same in the main menu and in the game.</summary>
    internal static class Settings
    {
        public static VisualElement Build(StrategyCamera view)
        {
            Label quality = Ui.Text(string.Empty, "grow");
            void Show() => quality.text = $"Graphics: {QualitySettings.names[QualitySettings.GetQualityLevel()]}";
            void Change(int step)
            {
                int level = Mathf.Clamp(QualitySettings.GetQualityLevel() + step, 0, QualitySettings.names.Length - 1);
                QualitySettings.SetQualityLevel(level, true);
                PlayerPrefs.SetInt("quality", level);
                Show();
            }

            Show();
            var edge = new Toggle("Scroll at the screen edge") { value = PlayerPrefs.GetInt("edge-scroll", 1) == 1 };
            edge.RegisterValueChangedCallback(e =>
            {
                if (view != null) view.EdgeScrolling = e.newValue;
                PlayerPrefs.SetInt("edge-scroll", e.newValue ? 1 : 0);
            });
            var full = new Toggle("Full screen") { value = Screen.fullScreen };
            full.RegisterValueChangedCallback(e => Screen.fullScreen = e.newValue);
            return Ui.Box(
                "settings",
                Ui.Box("between", quality, Ui.Box("row", Ui.Button("Lower", () => Change(-1)), Ui.Button("Higher", () => Change(1)))),
                Volume("Music", () => AudioDirector.Instance.MusicVolume, v => AudioDirector.Instance.SetVolumes(v, AudioDirector.Instance.EffectVolume)),
                Volume("Sounds", () => AudioDirector.Instance.EffectVolume, v => AudioDirector.Instance.SetVolumes(AudioDirector.Instance.MusicVolume, v)),
                edge,
                full);
        }

        public static void Restore(StrategyCamera view)
        {
            if (view != null) view.EdgeScrolling = PlayerPrefs.GetInt("edge-scroll", 1) == 1;
            QualitySettings.SetQualityLevel(PlayerPrefs.GetInt("quality", QualitySettings.GetQualityLevel()), true);
        }

        private static Slider Volume(string text, Func<float> read, Action<float> write)
        {
            var slider = new Slider(text, 0, 1);
            if (AudioDirector.Instance != null) slider.value = read();
            slider.RegisterValueChangedCallback(e =>
            {
                if (AudioDirector.Instance != null) write(e.newValue);
            });
            return slider;
        }
    }
}
