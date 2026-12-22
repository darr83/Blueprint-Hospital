using System;
using System.Linq;
using BlueprintHospital.Core;
using BlueprintHospital.Simulation.Simulation;
using Godot;

namespace BlueprintHospital.UI;

/// <summary>Title screen: new game, load game, settings and quit.</summary>
public partial class MainMenu : Control
{
    public override void _Ready()
    {
        Theme = UiStyle.Theme;
        var manager = GameManager.Instance;

        AddChild(new ColorRect { Color = UiStyle.Ground, AnchorRight = 1, AnchorBottom = 1 });
        AddChild(new ColorRect { Color = UiStyle.NhsBlue, AnchorRight = 1, OffsetBottom = 10 });

        var centre = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        AddChild(centre);

        var column = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0) };
        column.AddThemeConstantOverride("separation", 14);
        centre.AddChild(column);

        var title = UiStyle.Heading("Blueprint Hospital", 56);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(title);
        var subtitle = UiStyle.Body("An NHS-inspired hospital management simulation", muted: true);
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(subtitle);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 20) });

        var newGame = UiStyle.Button("New Game", ShowNewGame);
        var loadGame = UiStyle.SecondaryButton("Load Game", () => AddChild(new LoadGamePanel()));
        var tutorial = UiStyle.SecondaryButton("Tutorial", () => GameManager.Instance.StartTutorial());
        tutorial.TooltipText = "New to the game? Build a small A&E step by step, from an empty building to your first patient.";
        TutorialButton = tutorial;
        if (manager.DataLoadError is null && SaveManager.ListSlots() is { Count: > 0 } saves)
        {
            var info = saves[0];
            var newest = info.SlotName;
            ContinueButton = UiStyle.Button("Continue", () =>
            {
                try
                {
                    GameManager.Instance.LoadGame(newest);
                }
                catch (Exception ex)
                {
                    GameManager.Instance.ShowToast("Could not load the last save: " + ex.Message);
                }
            });
            ContinueButton.TooltipText = $"{info.HospitalName}, {info.GameTime:ddd d MMM HH:mm} (saved {info.SavedAtUtc.ToLocalTime():d MMM HH:mm})";
            column.AddChild(ContinueButton);
            newGame.ThemeTypeVariation = UiStyle.Secondary;
        }

        column.AddChild(newGame);
        column.AddChild(tutorial);
        column.AddChild(loadGame);
        column.AddChild(BuildViewChoice());
        column.AddChild(UiStyle.SecondaryButton("Settings", () => AddChild(new SettingsPanel())));
        var extras = new HBoxContainer();
        extras.AddThemeConstantOverride("separation", 8);
        var controls = UiStyle.SecondaryButton("Controls", () => AddChild(new ControlsPanel()));
        var credits = UiStyle.SecondaryButton("Credits", () => AddChild(new CreditsPanel()));
        controls.SizeFlagsHorizontal = credits.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        extras.AddChild(controls);
        extras.AddChild(credits);
        column.AddChild(extras);
        column.AddChild(UiStyle.SecondaryButton("Quit", () => GetTree().Quit()));

        if (manager.DataLoadError is { } error)
        {
            newGame.Disabled = true;
            tutorial.Disabled = true;
            loadGame.Disabled = true;
            var errorLabel = UiStyle.Body("The game data could not be loaded, so a game can't be started. Fix these problems and restart:\n\n" + error);
            errorLabel.AddThemeColorOverride("font_color", new Color("#B71C1C"));
            errorLabel.CustomMinimumSize = new Vector2(700, 0);
            column.AddChild(errorLabel);
        }

        var version = new Label { Text = $"Version {ProjectSettings.GetSetting("application/config/version")}" };
        version.AddThemeColorOverride("font_color", UiStyle.TextMuted);
        version.SetAnchorsPreset(LayoutPreset.BottomLeft);
        version.Position = new Vector2(16, -36);
        version.GrowVertical = GrowDirection.Begin;
        AddChild(version);

        if (manager.IsSmokeTest)
        {
            SmokeTest.Begin(this);
        }
        else if (!BlueprintHospital.Core.PerfProbe.Begin() && !BlueprintHospital.Core.ModelShots.Begin() && !BlueprintHospital.Core.PeopleShots3D.Begin() && !BlueprintHospital.Core.AnimShots.Begin() && !BlueprintHospital.Core.SeatShots.Begin() && !BlueprintHospital.Core.DoctorShots.Begin() && !BlueprintHospital.Core.DoorShots.Begin() && !BlueprintHospital.Core.LayoutShots.Begin() && !BlueprintHospital.Core.WeatherShots.Begin() && !BlueprintHospital.Core.FestiveShots.Begin() && !BlueprintHospital.Core.IncidentShots.Begin() && !BlueprintHospital.Core.HelipadShots.Begin() && !BlueprintHospital.Core.OutbreakShots.Begin() && !BlueprintHospital.Core.SurgeryShots.Begin() && !BlueprintHospital.Core.PaediatricsShots.Begin() && !BlueprintHospital.Core.MentalHealthShots.Begin() && !BlueprintHospital.Core.MentalHealthWardShots.Begin() && !BlueprintHospital.Core.MentalHealthActShots.Begin() && !BlueprintHospital.Core.VisitorShots.Begin() && !BlueprintHospital.Core.CareerShots.Begin(this) && !BlueprintHospital.Core.SiteShots.Begin() && !BlueprintHospital.Core.CursorShots.Begin() && !BlueprintHospital.Core.ResultShots.Begin() && !BlueprintHospital.Core.DetailShots.Begin() && !BlueprintHospital.Core.TutorialShots.Begin(this) && !BlueprintHospital.Core.ReleaseShots.Begin(this))
        {
            ArtShots.Begin(this);
        }
    }

    /// <summary>Loads the newest save; only shown when there is one.</summary>
    public Button? ContinueButton { get; private set; }

    /// <summary>The Tutorial button (for the smoke test).</summary>
    public Button TutorialButton { get; private set; } = null!;

    /// <summary>The 2D button of the view choice.</summary>
    public Button View2DButton { get; private set; } = null!;

    /// <summary>The 3D button of the view choice.</summary>
    public Button View3DButton { get; private set; } = null!;

    /// <summary>
    /// How the hospital is drawn, 2D from above or 3D. It is chosen here, before a game is started or
    /// loaded, and stays as it is until the player comes back to this menu.
    /// </summary>
    private Control BuildViewChoice()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        var caption = UiStyle.Caption("VIEW", 12);
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(caption);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        box.AddChild(row);
        var group = new ButtonGroup();
        var note = UiStyle.Body(string.Empty, muted: true);
        note.HorizontalAlignment = HorizontalAlignment.Center;
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(380, 0);

        Button Option(string text, bool threeD)
        {
            var button = new Button
            {
                Text = text,
                ToggleMode = true,
                ButtonGroup = group,
                ThemeTypeVariation = UiStyle.Secondary,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 44),
                FocusMode = FocusModeEnum.None,
            };
            button.Toggled += on =>
            {
                // The chosen one is tinted blue.
                var style = UiStyle.Box(on ? UiStyle.BlueTint : UiStyle.Surface, 10, on ? UiStyle.Blue : UiStyle.Border, 12);
                foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                {
                    button.AddThemeStyleboxOverride(state, style);
                }

                if (!on)
                {
                    return;
                }

                note.Text = threeD
                    ? "The hospital in 3D. Be A Doctor is played through the doctor's eyes."
                    : "The hospital in 2D from directly above. Be A Doctor is played from above with the arrow keys.";
                var manager = GameManager.Instance;
                if (manager.Settings.View3D != threeD)
                {
                    manager.Settings.View3D = threeD;
                    manager.SaveSettings();
                }
            };
            row.AddChild(button);
            return button;
        }

        View2DButton = Option("2D from above", false);
        View3DButton = Option("3D", true);
        var chosen = GameManager.Instance.Settings.View3D ? View3DButton : View2DButton;
        var other = chosen == View3DButton ? View2DButton : View3DButton;
        chosen.ButtonPressed = true;
        other.EmitSignal(BaseButton.SignalName.Toggled, false);
        box.AddChild(note);
        box.AddChild(UiStyle.Caption("Pick this before you start or load. It cannot be changed during a game.", 12));
        ((Label)box.GetChild(box.GetChildCount() - 1)).HorizontalAlignment = HorizontalAlignment.Center;
        return box;
    }

    /// <summary>Opens the New Game panel: the hospital's name and how to start.</summary>
    /// <summary>The New Game panel's seasons tick box and start month (the smoke test checks them).</summary>
    public CheckBox? NewGameSeasons { get; private set; }

    public OptionButton? NewGameMonth { get; private set; }

    /// <summary>The New Game major incidents choice (for the smoke test).</summary>
    public OptionButton? NewGameIncidents { get; private set; }

    /// <summary>The New Game Career and Sandbox cards, and the Sandbox setup under them (for the smoke test and screenshots).</summary>
    public Button? NewGameCareer { get; private set; }

    public Button? NewGameSandbox { get; private set; }

    public Control? NewGameSandboxSetup { get; private set; }

    /// <summary>Sandbox "Patients a day" choices: the label, and how busy A&amp;E is as a multiple of the usual day (about 34).</summary>
    public static readonly (string Label, double Volume)[] SandboxVolumes =
    {
        ("Quiet (35)", 1.0),
        ("Normal (100)", 3.0),
        ("Busy (200)", 6.0),
        ("Very busy (300)", 9.0),
    };

    /// <summary>Sandbox swing choices: the label, the setting, and what it means.</summary>
    public static readonly (string Label, DemandSwings Swings, string Note)[] SandboxSwings =
    {
        ("Steady", DemandSwings.Steady, "Every day much like the last: the seasons only nudge the numbers."),
        ("Realistic", DemandSwings.Realistic, "Like a real A&E: from about three quarters of an ordinary day to 1.4 times."),
        ("Big", DemandSwings.Big, "From half an ordinary day to double: busy spells, epidemics, storms and shocks."),
        ("Wild", DemandSwings.Wild, "From a third of an ordinary day to three times. For the brave."),
    };

    /// <summary>The note under the Sandbox swing choice (for the smoke test).</summary>
    public Label? NewGameSwings { get; private set; }

    /// <summary>A Sandbox "Rich" game's starting money.</summary>
    public const long RichStart = 5_000_000;

    /// <summary>A row of toggle buttons where one is picked, styled like the New Game panel's other choices.</summary>
    private static HBoxContainer Segmented(string[] labels, int selected, Action<int> picked, int minWidth)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var group = new ButtonGroup();
        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var option = new Button
            {
                Text = labels[i],
                ToggleMode = true,
                ButtonGroup = group,
                ThemeTypeVariation = UiStyle.Secondary,
                CustomMinimumSize = new Vector2(minWidth, 34),
                FocusMode = FocusModeEnum.None,
            };
            option.Toggled += on =>
            {
                if (on)
                {
                    picked(index);
                }

                var box = UiStyle.Box(on ? UiStyle.BlueTint : UiStyle.Surface, 8, on ? UiStyle.Blue : UiStyle.Border, 8);
                foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                {
                    option.AddThemeStyleboxOverride(state, box);
                }
            };
            row.AddChild(option);
            option.ButtonPressed = i == selected;
            if (i != selected)
            {
                option.EmitSignal(BaseButton.SignalName.Toggled, false);
            }
        }

        return row;
    }

    public void ShowNewGame()
    {
        var panel = new ModalPanel();
        panel.Content.AddChild(UiStyle.Heading("New Game"));
        panel.Content.AddChild(UiStyle.Body("Name your hospital"));
        var name = new LineEdit { Text = "Blueprint General Hospital", MaxLength = 48, CustomMinimumSize = new Vector2(380, 0) };
        panel.Content.AddChild(name);
        panel.Content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        panel.Content.AddChild(UiStyle.Body("How do you want to start?"));

        var type = GameType.Career;
        var sandboxStart = 1;     // 0 empty plot, 1 small A&E with a team, 2 the ready-made 3-floor hospital
        var money = 0;            // 0 normal, 1 rich, 2 unlimited
        var volume = 1;           // index into SandboxVolumes
        var swings = 2;           // index into SandboxSwings (Big)
        var epidemics = true;
        var choices = new VBoxContainer();
        choices.AddThemeConstantOverride("separation", 8);
        var group = new ButtonGroup();
        var sandboxSetup = new VBoxContainer { Visible = false };
        sandboxSetup.AddThemeConstantOverride("separation", 6);
        Button Choice(string title, string detail, GameType gameType)
        {
            var button = new Button
            {
                Text = $"{title}\n{detail}",
                ToggleMode = true,
                ButtonGroup = group,
                ThemeTypeVariation = UiStyle.Secondary,
                Alignment = HorizontalAlignment.Left,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(380, 64),
                FocusMode = FocusModeEnum.None,
            };
            button.Toggled += on =>
            {
                if (on)
                {
                    type = gameType;
                    sandboxSetup.Visible = gameType == GameType.Sandbox;
                }

                // The chosen card is tinted blue.
                var box = UiStyle.Box(on ? UiStyle.BlueTint : UiStyle.Surface, 10, on ? UiStyle.Blue : UiStyle.Border, 12);
                foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                {
                    button.AddThemeStyleboxOverride(state, box);
                }
            };
            return button;
        }

        var career = Choice("Career (recommended)", $"Start on an empty plot and build a small A&E. Meet each level's goals to unlock a new department, with new illnesses, tests and staff: {GameManager.Instance.Database?.Levels.Count ?? 15} levels, from walk-in centre to major hospital.", GameType.Career);
        var sandbox = Choice("Sandbox", "Everything unlocked. Build the hospital you want, your way.", GameType.Sandbox);
        choices.AddChild(career);
        choices.AddChild(sandbox);
        panel.Content.AddChild(choices);
        career.ButtonPressed = true;
        sandbox.SetPressedNoSignal(false);
        sandbox.EmitSignal(BaseButton.SignalName.Toggled, false);
        NewGameCareer = career;
        NewGameSandbox = sandbox;

        // Sandbox setup: how to start, how much money, how busy A&E is and how much that swings. Labels sit
        // beside their choices to keep the panel short enough for the screen.
        Control Row(string label, Control choice, string? tip = null)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var name = new Label { Text = label, CustomMinimumSize = new Vector2(96, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = tip ?? string.Empty, MouseFilter = tip is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop };
            name.AddThemeColorOverride("font_color", UiStyle.TextDark);
            row.AddChild(name);
            row.AddChild(choice);
            return row;
        }

        sandboxSetup.AddChild(Row("Start with", Segmented(new[] { "Empty plot", "Small A&E", "Ready-made hospital" }, sandboxStart, i => sandboxStart = i, 120)));
        sandboxSetup.AddChild(Row("Money", Segmented(new[] { "Normal", "Rich (£5m)", "Unlimited" }, money, i => money = i, 120)));
        sandboxSetup.AddChild(Row("Patients", Segmented(SandboxVolumes.Select(v => v.Label).ToArray(), volume, i => volume = i, 88), "Patients a day on an ordinary day"));
        var swingNote = UiStyle.Caption(string.Empty, 12);
        swingNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        swingNote.CustomMinimumSize = new Vector2(380, 0);
        var swingRow = Segmented(SandboxSwings.Select(v => v.Label).ToArray(), swings, i =>
        {
            swings = i;
            swingNote.Text = SandboxSwings[i].Note;
        }, 74);
        var epidemicBox = new CheckBox
        {
            Text = "Epidemics",
            ButtonPressed = true,
            FocusMode = FocusModeEnum.None,
            TooltipText = "Outbreaks beyond the yearly winter bugs: Strep A, measles, whooping cough, COVID waves, hand foot and mouth, Legionnaires'.",
        };
        epidemicBox.Toggled += on => epidemics = on;
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
        {
            epidemicBox.AddThemeColorOverride(state, UiStyle.TextDark);
        }

        swingRow.AddChild(epidemicBox);
        sandboxSetup.AddChild(Row("Swings", swingRow, "How much patient numbers swing from day to day"));
        swingNote.Text = SandboxSwings[swings].Note;
        sandboxSetup.AddChild(swingNote);
        NewGameSwings = swingNote;
        panel.Content.AddChild(sandboxSetup);
        NewGameSandboxSetup = sandboxSetup;

        // How often patients already in a bed have a sudden emergency (a fall, sepsis, a heart attack...).
        panel.Content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        panel.Content.AddChild(UiStyle.Body("Emergencies for patients in a bed"));
        var emergencies = WardEmergencyFrequency.Realistic;
        var frequency = new HBoxContainer();
        frequency.AddThemeConstantOverride("separation", 8);
        var frequencyGroup = new ButtonGroup();
        var frequencyNote = UiStyle.Body(string.Empty);
        frequencyNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        frequencyNote.CustomMinimumSize = new Vector2(380, 0);
        frequencyNote.AddThemeColorOverride("font_color", UiStyle.TextMuted);
        void ShowNote() => frequencyNote.Text = emergencies switch
        {
            WardEmergencyFrequency.Off => "None: patients in bed only get better.",
            WardEmergencyFrequency.Rare => "Now and then: about one every three days with 30 patients in bed.",
            _ => "Like a real hospital: falls, sepsis, heart attacks and more, about one a day with 30 patients in bed.",
        };
        foreach (var (label, value) in new[] { ("Off", WardEmergencyFrequency.Off), ("Rare", WardEmergencyFrequency.Rare), ("Realistic", WardEmergencyFrequency.Realistic) })
        {
            var option = new Button
            {
                Text = label,
                ToggleMode = true,
                ButtonGroup = frequencyGroup,
                ThemeTypeVariation = UiStyle.Secondary,
                CustomMinimumSize = new Vector2(120, 34),
                FocusMode = FocusModeEnum.None,
            };
            option.Toggled += on =>
            {
                if (on)
                {
                    emergencies = value;
                    ShowNote();
                }

                var box = UiStyle.Box(on ? UiStyle.BlueTint : UiStyle.Surface, 8, on ? UiStyle.Blue : UiStyle.Border, 8);
                foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                {
                    option.AddThemeStyleboxOverride(state, box);
                }
            };
            frequency.AddChild(option);
            option.ButtonPressed = value == WardEmergencyFrequency.Realistic;
            if (value != WardEmergencyFrequency.Realistic)
            {
                option.EmitSignal(BaseButton.SignalName.Toggled, false);
            }
        }

        panel.Content.AddChild(frequency);
        panel.Content.AddChild(frequencyNote);
        ShowNote();

        // The year: seasons change who comes in, and the month the game starts in. One row, to keep the panel short.
        var yearRow = new HBoxContainer();
        yearRow.AddThemeConstantOverride("separation", 12);
        var yearLabel = new Label { Text = "The year", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        yearLabel.AddThemeColorOverride("font_color", UiStyle.TextDark);
        yearRow.AddChild(yearLabel);
        var seasons = new CheckBox
        {
            Text = "Seasons",
            ButtonPressed = true,
            FocusMode = FocusModeEnum.None,
            TooltipText = "Winter brings flu, chest infections and falls on ice; summer brings sunburn, heat illness and more people.",
        };
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
        {
            seasons.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
        {
            seasons.AddThemeColorOverride(state, UiStyle.TextDark);
        }

        yearRow.AddChild(seasons);
        var startsIn = new Label { Text = "Start in", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        startsIn.AddThemeColorOverride("font_color", UiStyle.TextMuted);
        yearRow.AddChild(startsIn);
        var month = new OptionButton { FocusMode = FocusModeEnum.None, ThemeTypeVariation = UiStyle.Secondary, CustomMinimumSize = new Vector2(150, 34), SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = "The month the game starts in. April gives you spring and summer to build up before winter." };
        foreach (var m in System.Globalization.CultureInfo.GetCultureInfo("en-GB").DateTimeFormat.MonthNames.Take(12))
        {
            month.AddItem(m);
        }

        month.Selected = SeasonChoice.Default.StartMonth - 1;
        yearRow.AddChild(month);
        panel.Content.AddChild(yearRow);
        NewGameSeasons = seasons;
        NewGameMonth = month;

        // Major incidents: a road collision, a house fire... phoned ahead, then several casualties at once.
        var incidentRow = new HBoxContainer();
        incidentRow.AddThemeConstantOverride("separation", 12);
        var incidentLabel = new Label { Text = "Major incidents", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        incidentLabel.AddThemeColorOverride("font_color", UiStyle.TextDark);
        incidentRow.AddChild(incidentLabel);
        var incidents = new OptionButton
        {
            FocusMode = FocusModeEnum.None,
            ThemeTypeVariation = UiStyle.Secondary,
            CustomMinimumSize = new Vector2(150, 34),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            TooltipText = "A road collision, a house fire, a coach crash: ambulance control phones ahead, then several casualties come in at once.\nRare: about one a month. Realistic: one every week or two, and bigger ones.",
        };
        incidents.AddItem("Off");
        incidents.AddItem("Rare (about monthly)");
        incidents.AddItem("Realistic");
        incidents.Selected = (int)SeasonChoice.Default.Incidents;
        incidentRow.AddChild(incidents);
        panel.Content.AddChild(incidentRow);
        NewGameIncidents = incidents;

        void Start()
        {
            var seasonChoice = new SeasonChoice(seasons.ButtonPressed, month.Selected + 1, (MajorIncidentFrequency)incidents.Selected);
            if (type == GameType.Career)
            {
                GameManager.Instance.StartNewGame(name.Text, StartingHospital.EmptyBuilding, false, emergencies, GameType.Career, chooseSite: true, seasons: seasonChoice);
                return;
            }

            var patientVolume = SandboxVolumes[volume].Volume;
            long? startingMoney = money == 1 ? RichStart : null;
            if (sandboxStart == 2)
            {
                GameManager.Instance.LoadExampleHospital(patientVolume, startingMoney, money == 2, SandboxSwings[swings].Swings, epidemics);
                return;
            }

            GameManager.Instance.StartNewGame(name.Text, sandboxStart == 0 ? StartingHospital.EmptyBuilding : StartingHospital.SmallEmergency, money == 2, emergencies, GameType.Sandbox,
                chooseSite: true, seasons: seasonChoice, patientVolume: patientVolume, startingMoney: startingMoney, swings: SandboxSwings[swings].Swings, epidemics: epidemics);
        }

        name.TextSubmitted += _ => Start();

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 10);
        buttons.AddChild(UiStyle.SecondaryButton("Back", panel.Close, 120));
        buttons.AddChild(UiStyle.Button("Start", Start, 120));
        panel.Content.AddChild(buttons);
        AddChild(panel);
        name.GrabFocus();
        name.SelectAll();
    }
}
