using Kingdoms.Game;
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
        private readonly VisualElement panel;
        private readonly Label message;
        private readonly Button load;
        private readonly Label quality;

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
            panel = Ui.Box(
                "panel menu",
                Ui.Text("Kingdoms", "title"),
                Ui.Button("Continue", hud.ToggleMenu),
                Ui.Button("Save campaign", Save),
                load,
                Ui.Button("New campaign", StartNew),
                Ui.Text("Settings", "section"),
                Ui.Box("between", quality, Ui.Box("row", Ui.Button("Lower", () => ChangeQuality(-1)), Ui.Button("Higher", () => ChangeQuality(1)))),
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

        private void StartNew()
        {
            GameSession.Instance.StartNew(System.Environment.TickCount & 0x7fffffff);
            hud.ToggleMenu();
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
