using System;
using BlueprintHospital.Hospital;
using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.UI;
using Godot;

namespace BlueprintHospital.Core;

/// <summary>
/// Review shots of Career mode, run with: godot --path game -- --career-shots=DIR [--3d] (needs a display).
/// The New Game panel, a level 1 walk-in centre with its badge, the goals card, the build bar's
/// locked rooms, the level-up pop-up and Recruitment's "Hire minimum team".
/// </summary>
public partial class CareerShots : Node
{
    private string _directory = "";
    private int _frame;
    private int _step;
    private HospitalScene? _hospital;
    private MainMenu? _menu;

    public static bool Begin(MainMenu menu)
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--career-shots=", StringComparison.Ordinal))
            {
                GameManager.Instance.Settings.View3D = Array.IndexOf(OS.GetCmdlineUserArgs(), "--3d") >= 0;
                var shots = new CareerShots { Name = "CareerShots", ProcessMode = ProcessModeEnum.Always, _directory = arg["--career-shots=".Length..], _menu = menu };
                GameManager.Instance.AddChild(shots);
                DirAccess.MakeDirRecursiveAbsolute(shots._directory);
                Callable.From(menu.ShowNewGame).CallDeferred();
                return true;
            }
        }

        return false;
    }

    private HospitalScene? _previous;

    public override void _Process(double delta)
    {
        _frame++;
        if (_step == 0)
        {
            if (_frame == 20)
            {
                Shot("01_new_game");
                if (_menu?.NewGameSandbox is { } sandbox)
                {
                    sandbox.ButtonPressed = true;
                }

                _step = -1;
                _frame = 0;
            }

            return;
        }

        if (_step == -1)
        {
            if (_frame == 10)
            {
                Shot("01b_new_game_sandbox");
                GameManager.Instance.StartNewGame("Riverside Hospital", StartingHospital.EmptyBuilding, false, WardEmergencyFrequency.Realistic, GameType.Career);
                _step = 1;
                _frame = 0;
            }

            return;
        }

        if (_hospital is null)
        {
            if (GetTree().CurrentScene is HospitalScene h && h != _previous && h.IsNodeReady())
            {
                _hospital = h;
                _frame = 0;
            }

            return;
        }

        var hud = _hospital.Hud;
        var sim = _hospital.Session.Simulation;
        switch (_step, _frame)
        {
            case (1, 40):
                // A new Career: an empty plot, and the first goal is to open A&E.
                hud.Level.ToggleCard();
                Next();
                break;
            case (2, 20):
                Shot("02_empty_plot_goals");
                _previous = _hospital;
                _hospital = null;
                _step = 3;
                _frame = 0;
                GameManager.Instance.StartNewGame("Riverside Hospital", StartingHospital.SmallEmergency, false, WardEmergencyFrequency.Realistic, GameType.Career);
                break;
            case (3, 1):
                // Level 2 with no X-ray room yet: some hours in, so the goals have progress and patients with
                // broken bones have been seen and transferred out.
                sim.SetLevel(2);
                foreach (var _ in new int[3])
                {
                    sim.SpawnPatient(Simulation.Patients.ArrivalMethod.WalkIn, "wrist_fracture", 45);
                }

                for (var i = 0; i < (int)(TimeSpan.FromHours(8) / SimulationClock.TickLength); i++)
                {
                    _hospital.Session.Clock.Step();
                }

                break;
            case (3, 60):
                foreach (var child in hud.GetChildren())
                {
                    CloseModals(child);
                }

                Shot("03_level_2");
                hud.Level.ToggleCard();
                Next();
                break;
            case (4, 20):
                Shot("04_goals_card");
                hud.Level.ToggleCard();
                hud.ShowBuildIcon("emergency");
                Next();
                break;
            case (5, 20):
                Shot("05_build_bar_locked");
                hud.Build.ClosePopup();
                sim.RunCheat("level 5");
                Next();
                break;
            case (6, 30):
                Shot("06_level_up");
                foreach (var child in hud.GetChildren())
                {
                    CloseModals(child);
                }

                hud.ShowBuildIcon("general_medicine");
                Next();
                break;
            case (7, 20):
                Shot("07_level_5_build_bar");
                hud.Build.ClosePopup();
                hud.ToggleRecruitment();
                Next();
                break;
            case (8, 20):
                Shot("08_recruitment");
                GD.Print("[career] Done.");
                GetTree().Quit(0);
                break;
        }
    }

    private void Next()
    {
        _step++;
        _frame = 0;
    }

    private static void CloseModals(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is ModalPanel modal)
            {
                modal.Close();
            }
            else
            {
                CloseModals(child);
            }
        }
    }

    private void Shot(string name)
    {
        var path = $"{_directory}/{name}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"[career] Saved {path}");
    }
}
