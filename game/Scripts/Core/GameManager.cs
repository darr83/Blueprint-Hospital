using System;
using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Data;
using Godot;

namespace BlueprintHospital.Core;

/// <summary>
/// Autoloaded singleton that owns the long-lived game services: data, settings and the
/// current session. Scenes reach it through <see cref="Instance"/>.
/// </summary>
public partial class GameManager : Node
{
    public const string MainMenuScene = "res://Scenes/Main/MainMenu.tscn";
    public const string HospitalScene = "res://Scenes/Hospital/Hospital.tscn";

    public static GameManager Instance { get; private set; } = null!;

    /// <summary>All validated game data, or null if loading failed (see <see cref="DataLoadError"/>).</summary>
    public GameDatabase? Database { get; private set; }

    public string? DataLoadError { get; private set; }

    public GameSettings Settings { get; private set; } = new();

    /// <summary>The game currently being played. Null while on the main menu.</summary>
    public GameSession? Session { get; private set; }

    /// <summary>True when launched with "-- --smoke-test": runs the automated launch check and quits.</summary>
    public bool IsSmokeTest { get; private set; }

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        IsSmokeTest = Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-test") >= 0;

        Settings = GameSettings.Load();
        Settings.Apply(GetTree());

        // Closing the window mid-game autosaves first (see _Notification), so nothing is lost.
        GetTree().AutoAcceptQuit = false;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_toastLayer);

        // Smooth (Linear) texture filtering for every 2D and HUD texture. Set here as well as in project.godot,
        // because the Godot editor drops that line on a re-save (Linear is its default value).
        GetTree().Root.CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Linear;

        try
        {
            Database = GameDatabase.Load(new GodotDataSource());
            GD.Print($"Loaded game data: {Database.Departments.Count} departments, {Database.Symptoms.Count} symptoms, {Database.Conditions.Count} conditions, {Database.Investigations.Count} investigations, {Database.Medications.Count} medications.");
        }
        catch (DataLoadException ex)
        {
            DataLoadError = ex.Message;
            GD.PushError(ex.Message);
        }
    }

    public void StartNewGame(string hospitalName, Simulation.Simulation.StartingHospital start = Simulation.Simulation.StartingHospital.SmallEmergency, bool unlimitedMoney = false, Simulation.Simulation.WardEmergencyFrequency wardEmergencies = Simulation.Simulation.WardEmergencyFrequency.Realistic, Simulation.Simulation.GameType type = Simulation.Simulation.GameType.Sandbox, Simulation.World.SitePlan? plan = null, bool chooseSite = false, SeasonChoice? seasons = null, double patientVolume = 1, long? startingMoney = null, Simulation.Simulation.DemandSwings swings = Simulation.Simulation.DemandSwings.Big, bool epidemics = true)
    {
        if (Database is null)
        {
            return;
        }

        var sandbox = new SandboxChoice(patientVolume, startingMoney, swings, epidemics);
        Session = GameSession.CreateNew(Database, hospitalName, start, unlimitedMoney, wardEmergencies, type, plan, seasons, sandbox);
        SitePlanning = chooseSite ? new NewGameChoices(hospitalName, start, unlimitedMoney, wardEmergencies, type, seasons ?? SeasonChoice.Default, sandbox) : null;
        SitePlanStep = Hospital.SitePlanStep.MainEntrance;
        ChangeScene(HospitalScene);
    }

    /// <summary>
    /// Starts the guided tutorial: an empty building on the usual site, money that can't run out, no emergencies,
    /// seasons or major incidents, and only green and amber adults walking in once A&amp;E opens.
    /// </summary>
    public void StartTutorial() =>
        StartNewGame("Tutorial Hospital", Simulation.Simulation.StartingHospital.EmptyBuilding, unlimitedMoney: true, Simulation.Simulation.WardEmergencyFrequency.Off,
            Simulation.Simulation.GameType.Tutorial, seasons: new SeasonChoice(false, SeasonChoice.Default.StartMonth, Simulation.Simulation.MajorIncidentFrequency.Off));

    /// <summary>
    /// While a new game's site plan is being chosen: what the player picked on the New Game panel. The hospital
    /// is built again for each choice of entrance, so the picture always shows the real layout.
    /// </summary>
    public NewGameChoices? SitePlanning { get; private set; }

    /// <summary>Which entrance the site plan is placing next.</summary>
    public Hospital.SitePlanStep SitePlanStep { get; set; }

    /// <summary>Builds the new hospital again around <paramref name="plan"/>, staying in the site plan.</summary>
    public void Replan(Simulation.World.SitePlan plan, Hospital.SitePlanStep next)
    {
        if (Database is null || SitePlanning is not { } c)
        {
            return;
        }

        Session = GameSession.CreateNew(Database, c.HospitalName, c.Start, c.UnlimitedMoney, c.WardEmergencies, c.Type, plan, c.Seasons, c.Sandbox);
        SitePlanStep = next;
        ChangeScene(HospitalScene);
    }

    /// <summary>The site plan is done: the game starts.</summary>
    public void FinishSitePlan() => SitePlanning = null;

    /// <summary>Creates a new session without changing scene (used when the hospital scene is run directly).</summary>
    public void StartNewGameInPlace()
    {
        if (Database is not null)
        {
            Session = GameSession.CreateNew(Database, "Blueprint General Hospital");
        }
    }

    public void LoadGame(string slotName)
    {
        SitePlanning = null;
        if (Database is null)
        {
            return;
        }

        var save = SaveManager.Read(slotName);
        Session = GameSession.FromSave(Database, save);
        ChangeScene(HospitalScene);
    }

    /// <summary>Where the ready-built example hospital ships, beside the game data.</summary>
    public const string ExampleHospitalPath = "res://Data/Examples/" + Simulation.Simulation.ExampleHospital.FileName;

    /// <summary>
    /// Starts a Sandbox game from the example hospital (the New Game "Ready-made 3-floor hospital" choice), with the
    /// player's choice of patients a day and money.
    /// </summary>
    public void LoadExampleHospital(double patientVolume, long? startingMoney, bool unlimitedMoney, Simulation.Simulation.DemandSwings swings = Simulation.Simulation.DemandSwings.Big, bool epidemics = true)
    {
        LoadExampleHospital();
        Session?.Simulation.ApplySandboxChoices(patientVolume, startingMoney, unlimitedMoney, swings, epidemics);
    }

    /// <summary>Loads the example hospital: three floors, every department, fully staffed.</summary>
    public void LoadExampleHospital()
    {
        SitePlanning = null;
        if (Database is null)
        {
            return;
        }

        using var file = FileAccess.Open(ExampleHospitalPath, FileAccess.ModeFlags.Read)
            ?? throw new InvalidOperationException($"Could not open {ExampleHospitalPath}: {FileAccess.GetOpenError()}");
        var save = SaveSerializer.Deserialize(file.GetAsText());
        Session = GameSession.FromSave(Database, save);
        ChangeScene(HospitalScene);
    }

    public void SaveGame(string displayName, CameraState camera) => SaveToSlot(SaveSerializer.ToSlotName(displayName), camera);

    private void SaveToSlot(string slot, CameraState camera)
    {
        if (Session is null)
        {
            throw new InvalidOperationException("There is no game in progress to save.");
        }

        SaveManager.Write(slot, Session.CreateSave(camera));
        LastSavedAt = Time.GetTicksMsec();
        _sinceAutosave = 0;
    }

    /// <summary>Real time (ms since launch) of the last save of this game, or of its start or load.</summary>
    public ulong LastSavedAt { get; private set; }

    /// <summary>Whole real minutes since the game was last saved, started or loaded.</summary>
    public int MinutesSinceSave => (int)((Time.GetTicksMsec() - LastSavedAt) / 60000);

    /// <summary>Supplies where the camera is looking, for saves made outside the hospital scene's own menus.</summary>
    public Func<CameraState>? CameraSource { get; set; }

    /// <summary>
    /// True when the game in progress can be saved: not on the menu, not while the site plan is being chosen and
    /// not in the tutorial, which always starts afresh.
    /// </summary>
    public bool CanSave => Session is not null && SitePlanning is null && !Session.Simulation.IsTutorial;

    /// <summary>Real seconds of unpaused play since the last autosave.</summary>
    private double _sinceAutosave;

    /// <summary>Writes the next rolling autosave. Returns false when there is nothing to save or the write failed.</summary>
    public bool Autosave(bool announce = true)
    {
        if (!CanSave || IsSmokeTest && !_allowSmokeAutosave)
        {
            return false;
        }

        try
        {
            SaveToSlot(SaveManager.NextAutosaveSlot(), CameraSource?.Invoke() ?? Session!.InitialCamera ?? new CameraState(0, 0, 1));
            if (announce)
            {
                ShowToast("Autosaved");
            }

            return true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Autosave failed: {ex.Message}");
            ShowToast("Autosave failed: " + ex.Message);
            return false;
        }
    }

    /// <summary>Lets the smoke test exercise autosave, quick save and quick load.</summary>
    private bool _allowSmokeAutosave;

    public void AllowSaveInSmokeTest() => _allowSmokeAutosave = true;

    /// <summary>F5: saves to the quick save slot.</summary>
    public void QuickSave()
    {
        if (!CanSave)
        {
            ShowToast("This game can't be saved yet");
            return;
        }

        try
        {
            SaveToSlot(SaveManager.QuickSaveSlot, CameraSource?.Invoke() ?? new CameraState(0, 0, 1));
            ShowToast("Quick saved (F9 to load)");
        }
        catch (Exception ex)
        {
            ShowToast("Could not save: " + ex.Message);
        }
    }

    /// <summary>F9: loads the quick save, if there is one.</summary>
    public void QuickLoad()
    {
        if (!SaveManager.Exists(SaveManager.QuickSaveSlot))
        {
            ShowToast("No quick save yet. Press F5 to make one.");
            return;
        }

        try
        {
            LoadGame(SaveManager.QuickSaveSlot);
            ShowToast("Quick save loaded");
        }
        catch (Exception ex)
        {
            ShowToast("Could not load the quick save: " + ex.Message);
        }
    }

    public override void _Process(double delta)
    {
        var minutes = Settings.AutosaveMinutes;
        if (minutes <= 0 || !CanSave || GetTree().Paused || Session!.Clock.IsPaused)
        {
            return;
        }

        _sinceAutosave += delta;
        if (_sinceAutosave >= minutes * 60.0)
        {
            Autosave();
        }
    }

    /// <summary>The speed the game ran at before its window went into the background (null when not paused for that).</summary>
    private SimulationSpeed? _speedBeforeBackground;

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && Settings.PauseInBackground && Session is { } s && !s.Clock.IsPaused && !IsSmokeTest)
        {
            _speedBeforeBackground = s.Clock.Speed;
            s.Clock.SetSpeed(SimulationSpeed.Paused);
            return;
        }

        if (what == NotificationApplicationFocusIn && _speedBeforeBackground is { } speed)
        {
            _speedBeforeBackground = null;
            if (Session is { } session && session.Clock.IsPaused)
            {
                session.Clock.SetSpeed(speed);
            }

            return;
        }

        if (what != NotificationWMCloseRequest)
        {
            return;
        }

        // The window's close button: keep the game in progress as an autosave, then quit.
        if (CanSave && MinutesSinceSave >= 1 && !IsSmokeTest)
        {
            Autosave(announce: false);
        }

        GetTree().Quit();
    }

    private readonly CanvasLayer _toastLayer = new() { Layer = 50 };
    private PanelContainer? _toast;

    /// <summary>A short message at the top of the screen that fades after a few seconds ("Autosaved").</summary>
    public void ShowToast(string text)
    {
        (_toast?.GetParent() as Node)?.QueueFree();
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UI.UiStyle.Box(new Color("#1F2A33"), 10, null, 10));
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeFontSizeOverride("font_size", 15);
        panel.AddChild(label);
        // A full-width strip near the top, with the message centred in it.
        var strip = new CenterContainer { AnchorRight = 1, OffsetTop = 64, OffsetBottom = 104, MouseFilter = Control.MouseFilterEnum.Ignore };
        strip.AddChild(panel);
        _toastLayer.AddChild(strip);
        _toast = panel;
        var tween = panel.CreateTween();
        tween.TweenInterval(2.2);
        tween.TweenProperty(panel, "modulate:a", 0.0, 0.6);
        tween.TweenCallback(Callable.From(() =>
        {
            if (_toast == panel)
            {
                _toast = null;
            }

            strip.QueueFree();
        }));
    }

    public void ReturnToMainMenu()
    {
        _speedBeforeBackground = null;
        Session = null;
        SitePlanning = null;
        CameraSource = null;
        ChangeScene(MainMenuScene);
    }

    private void ChangeScene(string path)
    {
        GetTree().Paused = false;
        if (path == HospitalScene)
        {
            // A game just started or loaded counts as saved.
            LastSavedAt = Time.GetTicksMsec();
            _sinceAutosave = 0;
            _speedBeforeBackground = null;
        }

        var error = GetTree().ChangeSceneToFile(path);
        if (error != Error.Ok)
        {
            GD.PushError($"Could not open scene {path}: {error}");
        }
    }

    public void SaveSettings()
    {
        var error = Settings.Save();
        if (error != Error.Ok)
        {
            GD.PushWarning($"Could not save settings: {error}");
        }

        Settings.Apply(GetTree());
    }
}

/// <summary>The New Game panel's choices, kept while the player plans the site.</summary>
public sealed record NewGameChoices(string HospitalName, Simulation.Simulation.StartingHospital Start, bool UnlimitedMoney, Simulation.Simulation.WardEmergencyFrequency WardEmergencies, Simulation.Simulation.GameType Type, SeasonChoice Seasons, SandboxChoice? Sandbox = null);
