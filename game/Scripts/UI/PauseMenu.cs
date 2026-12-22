using System;
using BlueprintHospital.Core;
using BlueprintHospital.Simulation.Core;

namespace BlueprintHospital.UI;

/// <summary>In-game menu. The simulation is paused while it is open.</summary>
public partial class PauseMenu : ModalPanel
{
    private Func<CameraState> _captureCamera = () => new CameraState(0, 0, 1);
    private string _hospitalName = string.Empty;

    public static PauseMenu Create(Func<CameraState> captureCamera, string hospitalName)
    {
        var menu = new PauseMenu { _captureCamera = captureCamera, _hospitalName = hospitalName };
        menu.Build(hospitalName);
        return menu;
    }

    private void Build(string hospitalName)
    {
        var manager = GameManager.Instance;
        Content.AddChild(UiStyle.Heading("Paused"));
        Content.AddChild(UiStyle.Button("Resume", Close));
        var save = UiStyle.SecondaryButton("Save Game", () => AddChild(SaveGamePanel.Create(_captureCamera, hospitalName)));
        save.Disabled = !manager.CanSave;
        if (!manager.CanSave)
        {
            save.TooltipText = "The tutorial can't be saved.";
        }

        Content.AddChild(save);
        Content.AddChild(UiStyle.SecondaryButton("Load Game", () => AddChild(new LoadGamePanel())));
        Content.AddChild(UiStyle.SecondaryButton("Controls", () => AddChild(new ControlsPanel())));
        Content.AddChild(UiStyle.SecondaryButton("Settings", () => AddChild(new SettingsPanel())));
        Content.AddChild(UiStyle.SecondaryButton("Exit to Main Menu", () => ConfirmLeave("Exit to the main menu", () =>
        {
            GetTree().Paused = false;
            GameManager.Instance.ReturnToMainMenu();
        })));
        Content.AddChild(UiStyle.SecondaryButton("Quit to Desktop", () => ConfirmLeave("Quit to the desktop", () => GetTree().Quit())));
    }

    /// <summary>
    /// Leaves the game, first asking whether to save it if it has not been saved in the last minute. "Save and
    /// leave" writes a save named after the hospital.
    /// </summary>
    private void ConfirmLeave(string action, Action leave)
    {
        var manager = GameManager.Instance;
        if (!manager.CanSave || manager.MinutesSinceSave < 1)
        {
            leave();
            return;
        }

        var minutes = manager.MinutesSinceSave;
        var since = minutes == 1 ? "1 minute" : $"{minutes} minutes";
        AddChild(ConfirmPanel.Create(
            $"{action}?",
            $"This game was last saved {since} ago. Anything since then will be lost unless you save now.",
            ("Save and leave", () =>
            {
                try
                {
                    manager.SaveGame(_hospitalName, _captureCamera());
                }
                catch (Exception ex)
                {
                    manager.ShowToast("Could not save: " + ex.Message);
                    return;
                }

                leave();
            }),
            ("Leave without saving", leave)));
    }

    public override void _Ready()
    {
        GetTree().Paused = true;
        Closed += () => GetTree().Paused = false;
    }
}
