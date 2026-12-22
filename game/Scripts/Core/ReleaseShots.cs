using System;
using System.Collections.Generic;
using BlueprintHospital.Hospital;
using BlueprintHospital.UI;
using Godot;

namespace BlueprintHospital.Core;

/// <summary>
/// Review shots of the release screens, run with: godot --path game -- --release-shots=DIR [--3d] (needs a display).
/// Main menu, Controls, Credits, then the example hospital with the pause menu, the "save before you leave?" box
/// and the autosave note.
/// </summary>
public partial class ReleaseShots : Node
{
    private readonly Queue<(int Wait, Action Do)> _steps = new();
    private string _directory = "";
    private int _frame;
    private MainMenu? _menu;
    private ModalPanel? _open;

    public static bool Begin(MainMenu menu)
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--release-shots=", StringComparison.Ordinal))
            {
                GameManager.Instance.Settings.View3D = Array.IndexOf(OS.GetCmdlineUserArgs(), "--3d") >= 0;
                var shots = new ReleaseShots { Name = "ReleaseShots", ProcessMode = ProcessModeEnum.Always, _directory = arg["--release-shots=".Length..], _menu = menu };
                DirAccess.MakeDirRecursiveAbsolute(shots._directory);
                shots.Plan();
                GameManager.Instance.AddChild(shots);
                return true;
            }
        }

        return false;
    }

    private void Plan()
    {
        _steps.Enqueue((20, () => Shot("01_main_menu")));
        _steps.Enqueue((2, () => _menu!.AddChild(_open = new ControlsPanel())));
        _steps.Enqueue((10, () => Shot("02_controls")));
        _steps.Enqueue((2, () =>
        {
            _open!.Close();
            _menu!.AddChild(_open = new CreditsPanel());
        }));
        _steps.Enqueue((10, () => Shot("03_credits")));
        _steps.Enqueue((2, () =>
        {
            _open!.Close();
            GameManager.Instance.LoadExampleHospital();
        }));
        _steps.Enqueue((150, () => GameManager.Instance.ShowToast("Autosaved")));
        _steps.Enqueue((8, () => Shot("04_autosaved")));
        _steps.Enqueue((2, () =>
        {
            // Pretend the game was last saved a while ago, so leaving asks first.
            var hospital = (HospitalScene)GetTree().CurrentScene;
            var menu = PauseMenu.Create(hospital.CaptureCamera, hospital.Session.HospitalName);
            var layer = new CanvasLayer { Layer = 20, ProcessMode = ProcessModeEnum.Always };
            layer.AddChild(menu);
            hospital.AddChild(layer);
            _open = menu;
        }));
        _steps.Enqueue((8, () => Shot("05_pause_menu")));
        _steps.Enqueue((2, () => _open!.AddChild(ConfirmPanel.Create(
            "Quit to the desktop?",
            "This game was last saved 12 minutes ago. Anything since then will be lost unless you save now.",
            ("Save and leave", () => { }),
            ("Leave without saving", () => { })))));
        _steps.Enqueue((8, () => Shot("06_leave_confirm")));
        _steps.Enqueue((2, () => _open!.AddChild(new ControlsPanel())));
        _steps.Enqueue((8, () => Shot("07_controls_in_game")));
        _steps.Enqueue((2, () => GetTree().Quit()));
    }

    public override void _Process(double delta)
    {
        if (_steps.Count == 0 || ++_frame < _steps.Peek().Wait)
        {
            return;
        }

        _frame = 0;
        _steps.Dequeue().Do();
    }

    private void Shot(string name)
    {
        var path = $"{_directory}/{name}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"[release-shots] {path}");
    }
}
