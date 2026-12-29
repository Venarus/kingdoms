using Kingdoms.Game;
using Kingdoms.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>Pause menu: save, load, new campaign, settings, quit.</summary>
    internal sealed class Menu
    {
        private const string Slot = "campaign";

        private readonly Hud hud;
        private readonly StrategyCamera view;
        private readonly Label message;
        private readonly Button load;
        private readonly Label quality;
        private readonly TextField name;
        private readonly TextField address;

        public Menu(Hud hud, StrategyCamera view)
        {
            this.hud = hud;
            this.view = view;
            message = Ui.Text(string.Empty, "text muted");
            load = Ui.Button("Load campaign", Load);
            quality = Ui.Text(string.Empty, "");
            var edge = new Toggle("Scroll at the screen edge") { value = true };
            edge.RegisterValueChangedCallback(e =>
            {
                if (view != null) view.EdgeScrolling = e.newValue;
                PlayerPrefs.SetInt("edge-scroll", e.newValue ? 1 : 0);
            });
            edge.value = PlayerPrefs.GetInt("edge-scroll", 1) == 1;
            var full = new Toggle("Full screen") { value = Screen.fullScreen };
            full.RegisterValueChangedCallback(e => Screen.fullScreen = e.newValue);
            VisualElement panel = Ui.Box(
                "panel menu",
                Ui.Text("Kingdoms", "title"),
                Ui.Button("Continue", hud.ToggleMenu),
                Ui.Button("Save campaign", Save),
                load,
                Ui.Text("New campaign as ruler of", "section"),
                Ui.Box("wrap", Realm(RegionId.Aurenhold), Realm(RegionId.Varkhen), Realm(RegionId.Thalmor), Realm(RegionId.Eldraeth), Realm(RegionId.Drakhmar)),
                Ui.Text("Play with others", "section"),
                name = new TextField("Your name") { value = PlayerPrefs.GetString("player-name", "Ruler"), maxLength = 24 },
                address = new TextField("Address of the host") { value = PlayerPrefs.GetString("match-address", "127.0.0.1"), maxLength = 64 },
                Ui.Box("row", Ui.Button("Host for 2", () => Host(2)), Ui.Button("Host for 4", () => Host(4)), Ui.Button("Join", Join)),
                Ui.Text("Settings", "section"),
                Ui.Box("between", quality, Ui.Box("row", Ui.Button("Lower", () => ChangeQuality(-1)), Ui.Button("Higher", () => ChangeQuality(1)))),
                Volume("Music", () => AudioDirector.Instance.MusicVolume, v => AudioDirector.Instance.SetVolumes(v, AudioDirector.Instance.EffectVolume)),
                Volume("Sounds", () => AudioDirector.Instance.EffectVolume, v => AudioDirector.Instance.SetVolumes(AudioDirector.Instance.MusicVolume, v)),
                edge,
                full,
                Ui.Button("Quit to desktop", Application.Quit),
                message);
            Element = Ui.Box("shade", panel);
            Element.style.display = DisplayStyle.None;
            if (view != null) view.EdgeScrolling = edge.value;
            QualitySettings.SetQualityLevel(PlayerPrefs.GetInt("quality", QualitySettings.GetQualityLevel()), true);
            ShowQuality();
        }

        public VisualElement Element { get; }

        public bool IsOpen { get; private set; }

        public void Open()
        {
            IsOpen = true;
            message.text = string.Empty;
            load.SetEnabled(GameSession.Instance.Exists(Slot));
            Element.style.display = DisplayStyle.Flex;
        }

        public void Close()
        {
            IsOpen = false;
            Element.style.display = DisplayStyle.None;
        }

        private void Save()
        {
            try
            {
                GameSession.Instance.Save(Slot);
                message.text = "Campaign saved.";
                load.SetEnabled(true);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
                message.text = $"The campaign could not be saved: {error.Message}";
            }
        }

        private void Load()
        {
            try
            {
                GameSession.Instance.Load(Slot);
                hud.ToggleMenu();
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
                message.text = $"The campaign could not be loaded: {error.Message}";
            }
        }

        private Button Realm(RegionId region)
        {
            return Ui.Button(region.ToString(), () =>
            {
                GameSession.Instance.StartNew(System.Environment.TickCount & 0x7fffffff, region);
                hud.ToggleMenu();
            });
        }

        private static Slider Volume(string text, System.Func<float> read, System.Action<float> write)
        {
            var slider = new Slider(text, 0, 1);
            if (AudioDirector.Instance != null) slider.value = read();
            slider.RegisterValueChangedCallback(e =>
            {
                if (AudioDirector.Instance != null) write(e.newValue);
            });
            return slider;
        }

        private void Host(int players)
        {
            PlayerPrefs.SetString("player-name", name.value);
            try
            {
                GameSession.Instance.Host(name.value, players);
                Finish($"Others can join at port {GameSession.DefaultPort}.");
            }
            catch (System.Net.Sockets.SocketException error)
            {
                message.text = $"The match could not be opened: {error.Message}";
            }
        }

        private void Join()
        {
            PlayerPrefs.SetString("player-name", name.value);
            PlayerPrefs.SetString("match-address", address.value);
            GameSession.Instance.Join(address.value.Trim(), GameSession.DefaultPort, name.value);
            Finish(string.Empty);
        }

        private void Finish(string text)
        {
            string problem = GameSession.Instance.MatchMessage;
            message.text = problem.Length > 0 && !GameSession.Instance.InMatch ? problem : text;
            if (GameSession.Instance.InMatch) hud.ToggleMenu();
        }

        private void ChangeQuality(int step)
        {
            int level = Mathf.Clamp(QualitySettings.GetQualityLevel() + step, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(level, true);
            PlayerPrefs.SetInt("quality", level);
            ShowQuality();
        }

        private void ShowQuality()
        {
            quality.text = $"Graphics: {QualitySettings.names[QualitySettings.GetQualityLevel()]}";
        }
    }
}
