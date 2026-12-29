using Kingdoms.Game;
using Kingdoms.Multiplayer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>Menu during a game: go on, save, load, settings, give up, leave.</summary>
    internal sealed class Menu
    {
        public const string Slot = "campaign";

        private readonly Hud hud;
        private readonly Label message;
        private readonly Button load;
        private readonly Button save;
        private readonly Button surrender;

        public Menu(Hud hud, StrategyCamera view)
        {
            this.hud = hud;
            message = Ui.Text(string.Empty, "text muted");
            save = Ui.Button("Save", Save);
            load = Ui.Button("Load", Load);
            surrender = Ui.Button("Surrender", () =>
            {
                GameSession.Instance.Issue(new Command { Type = CommandType.Surrender });
                hud.ToggleMenu();
            });
            VisualElement panel = Ui.Box(
                "panel menu",
                Ui.Text("Kingdoms", "title"),
                Ui.Button("Continue", hud.ToggleMenu),
                save,
                load,
                surrender,
                Ui.Text("Settings", "section"),
                Settings.Build(view),
                Ui.Text("Leave", "section"),
                Ui.Button("Main menu", () =>
                {
                    hud.ToggleMenu();
                    GameSession.Instance.ShowTitle();
                }),
                Ui.Button("Quit to desktop", Application.Quit),
                message);
            Element = Ui.Box("shade", panel);
            Element.style.display = DisplayStyle.None;
        }

        public VisualElement Element { get; }

        public bool IsOpen { get; private set; }

        public void Open()
        {
            GameSession session = GameSession.Instance;
            IsOpen = true;
            message.text = session.InMatch ? "The match goes on while this menu is open." : string.Empty;
            bool alone = !session.InMatch;
            save.SetEnabled(alone || session.IsHost);
            load.SetEnabled(alone && GameSession.Exists(Slot));
            surrender.style.display = session.Match != null && !session.Match.Over && !session.Realm.Defeated ? DisplayStyle.Flex : DisplayStyle.None;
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
                message.text = "Saved.";
                load.SetEnabled(!GameSession.Instance.InMatch);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
                message.text = $"The game could not be saved: {error.Message}";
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
                message.text = $"The game could not be loaded: {error.Message}";
            }
        }
    }
}
