using BlueprintHospital.Core;
using BlueprintHospital.Simulation.Agents;
using System.Linq;
using System.Collections.Generic;
using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.World;
using BlueprintHospital.UI;
using Godot;

namespace BlueprintHospital.Hospital;

/// <summary>
/// What clicking on the map picks. In play mode: patients, staff and beds. In build mode: rooms,
/// furniture and equipment, and the build menu is open.
/// </summary>
public enum GameMode
{
    Play,
    Build,
}

/// <summary>
/// The main play scene. Wires the current <see cref="GameSession"/> to the site and department
/// views, the people in them, the camera and HUD, and drives the simulation clock every frame.
/// In play mode clicking a patient, member of staff or bed opens their panel; in build mode
/// clicking a room or a piece of furniture does.
/// </summary>
public partial class HospitalScene : Node2D
{
    private readonly IsoProjection _projection = new();
    private GameSession _session = null!;
    private bool _showGrid;
    private WorldLayer _world = null!;
    private OverlayLayer _overlay = null!;
    private PlanLayer? _plan;
    private RouteLayer _routes = null!;
    private TileCursor _cursor = null!;
    private BuildTool _build = null!;
    private IsoCamera _camera = null!;
    private MainHUD _hud = null!;
    private SelectionHighlight _highlight = null!;
    private SelectionHighlight _itemHighlight = null!;
    private BlueprintHospital.TopDown.TopDownView? _view;
    private BlueprintHospital.World3D.View3D? _view3D;
    private DoctorMode _doctor = null!;
    private WeatherOverlay _weather = null!;
    private BlueprintHospital.UI.DoctorHud _doctorHud = null!;

    /// <summary>Play (people and beds) or Build (rooms and items).</summary>
    public GameMode Mode { get; private set; } = GameMode.Play;

    public GameSession Session => _session;

    public IsoCamera Camera => _camera;


    public WorldLayer World => _world;

    public MainHUD Hud => _hud;

    /// <summary>The tutorial's guide card, in a tutorial game that hasn't been ended.</summary>
    public BlueprintHospital.UI.TutorialPanel? Tutorial { get; private set; }

    /// <summary>Be A Doctor: playing one of the doctors, from above with the arrow keys in 2D or through their eyes in 3D.</summary>
    public DoctorMode Doctor => _doctor;

    /// <summary>The rain, snow and fog drawn over the screen.</summary>
    public WeatherOverlay Weather => _weather;

    public BlueprintHospital.UI.DoctorHud DoctorHud => _doctorHud;

    /// <summary>The player becomes this doctor: the view closes in and follows them, and the Be A Doctor panel takes over the screen.</summary>
    public bool EnterDoctorMode(StaffMember member)
    {
        SetMode(GameMode.Play);
        if (ThreeD && PlanView)
        {
            SetPlanView(false);
        }

        var result = _doctor.Enter(member);
        if (!result.Ok)
        {
            _hud.Doctors.Say(result.Message);
        }

        return result.Ok;
    }

    private bool _routesBeforeDoctor;

    private void OnDoctorModeChanged(bool playing)
    {
        if (playing)
        {
            ClearSelection();
            _world.Hovered = null;
            _hud.ShowPickTag(null, Vector2.Zero);
            _hud.HideRightPanels();
            _routesBeforeDoctor = _routes.ShowAll;
            _routes.ShowAll = false;
        }
        else
        {
            _routes.ShowAll = _routesBeforeDoctor;
        }

        // Everything for running the hospital steps aside: the map's labels, cursor and outlines, and the main screen.
        _hud.Visible = !playing;
        foreach (var layer in new CanvasItem[] { _overlay, _routes, _cursor, _highlight, _itemHighlight })
        {
            layer.Visible = !playing;
        }

        _cursor.SetProcess(!playing);
        _camera.SetProcess(!playing);
        _camera.SetProcessUnhandledInput(!playing);
    }

    public override void _Ready()
    {
        var manager = GameManager.Instance;

        // Allows running this scene directly from the editor (F6) for quick testing.
        if (manager.Session is null && manager.Database is not null)
        {
            manager.StartNewGameInPlace();
        }

        _session = manager.Session!;
        var settings = manager.Settings;

        IsoDraw.SetSite(_session.Site.Width, _session.Site.Length, _session.Site.FloorStride);
        IsoDraw.SetRotation(0);
        IsoDraw.SetViewFloor(0);

        _showGrid = settings.ShowGridByDefault;

        // The view was picked on the main menu and stays as it is for as long as this game is open.
        ThreeD = GameView.ThreeD;
        IsoDraw.SetPlan(!ThreeD);
        _highlight = new SelectionHighlight { Name = "SelectionHighlight" };
        if (ThreeD)
        {
            // Outline of the selected room or item, on the floor under everything standing on it.
            AddChild(_highlight);
        }

        // Keeps track of the layout and where everyone is between ticks; draws nothing itself.
        _world = new WorldLayer { Name = "World", Visible = false };
        AddChild(_world);
        _world.Initialise(_session.Simulation, _session.Clock);

        if (ThreeD)
        {
            // The hospital in 3D, drawn under everything 2D (labels, cursor and build outlines stay on top).
            _view3D = new BlueprintHospital.World3D.View3D { Name = "World3D" };
            AddChild(_view3D);
            _view3D.Initialise(this, _session.Simulation, _world);
            _view3D.ShowGrid = GridVisible;

            // The 3D world straight from above, with everyone marked by a circle: used while the site is planned.
            _plan = new PlanLayer { Name = "Plan", Visible = false };
            AddChild(_plan);
            _plan.Initialise(_world);
            _view3D.SetShown(true);
        }
        else
        {
            // The hospital from above, drawn under the labels, cursor and build outlines.
            _view = new BlueprintHospital.TopDown.TopDownView { Name = "TopDown" };
            AddChild(_view);
            _view.Initialise(_session.Simulation, _world);
            _view.ShowGrid = GridVisible;

            // Outline of the selected room, on the floor under everything standing on it.
            _view.FloorSlot.AddChild(_highlight);
        }

        // Rain, snow and fog over the hospital, under the HUD.
        WeatherLook.Reset();
        WeatherLook.Update(_session.Simulation);
        _weather = new WeatherOverlay
        {
            Name = "WeatherOverlay",
            Paused = () => _session.Clock.IsPaused,
            Night = () => _view3D?.Night ?? _view?.Night ?? 0f,
        };
        AddChild(_weather);

        _itemHighlight = new SelectionHighlight { Name = "ItemHighlight" };
        AddChild(_itemHighlight);

        _routes = new RouteLayer { Name = "Routes" };
        AddChild(_routes);
        _routes.Initialise(_world);

        _overlay = new OverlayLayer { Name = "Labels" };
        AddChild(_overlay);
        _overlay.Initialise(_world);

        _cursor = new TileCursor { Name = "TileCursor" };
        AddChild(_cursor);
        _cursor.Initialise(_session.Site, _projection);

        _build = new BuildTool { Name = "BuildTool" };
        AddChild(_build);
        _build.Initialise(_session.Simulation, _projection);
        _layoutSubscription = _session.Events.Subscribe<LayoutChanged>(_ => _layoutDirty = true);

        _camera = new IsoCamera
        {
            Name = "Camera",
            PanSpeedMultiplier = settings.CameraPanSpeed,
            EdgeScrolling = settings.EdgeScrolling,
            Bounds = SiteBounds(),
        };
        AddChild(_camera);

        if (_session.InitialCamera is { } saved)
        {
            // Saves keep the camera the way the angled 3D view counts it; turn that into a spot on the grid.
            var (a, b) = (saved.X / 32.0, saved.Y / 16.0);
            _camera.SnapTo(IsoDraw.ToScreenGround((a + b) / 2, (b - a) / 2), (float)saved.Zoom * ZoomScale);
        }
        else
        {
            // Start looking at the emergency department.
            var footprint = StarterSite.MainBuildingFootprint;
            _camera.SnapTo(IsoDraw.ToScreenGround(footprint.X + 22, footprint.Y + 16), 0.56f * ZoomScale);
        }

        _hud = new MainHUD { Name = "HUD" };
        AddChild(_hud);
        _hud.Initialise(_session, _build);

        // Sound: ambience, monitors, machines, chatter, sirens. Only reads the game.
        var audio = new BlueprintHospital.Audio.HospitalAudio { Name = "Audio" };
        AddChild(audio);
        audio.Initialise(_session, _world);
        _hud.RoomInfo.MoveRequested += room =>
        {
            _hud.RoomInfo.Close();
            SetMode(GameMode.Build);
            _build.StartRoom(_session.Database.RoomTemplates[room.TemplateId], room.Id);
        };
        _hud.RoomInfo.DoorMoveRequested += room =>
        {
            _hud.RoomInfo.Close();
            SetMode(GameMode.Build);
            _build.StartRoomDoor(room.Id);
        };
        _hud.ModeRequested += SetMode;

        // Be A Doctor: its own screen, and the controller that turns keys and mouse into walking and looking.
        _doctorHud = new BlueprintHospital.UI.DoctorHud { Name = "DoctorHud", Visible = false };
        AddChild(_doctorHud);
        _doctorHud.Initialise(_session);
        _doctor = new DoctorMode { Name = "DoctorMode" };
        AddChild(_doctor);
        _doctor.Initialise(this, _session, _doctorHud);
        _doctor.Changed += OnDoctorModeChanged;
        _hud.Doctors.PlayRequested += m => EnterDoctorMode(m);
        _hud.StaffInfo.PlayRequested += m => EnterDoctorMode(m);
        _hud.ItemInfo.RoomRequested += room => _hud.ShowRoom(room);
        _hud.ItemInfo.MoveDecorationRequested += id =>
        {
            _hud.HideRightPanels();
            _build.StartDecorationMove(id);
        };
        _hud.ItemInfo.PatientRequested += p => SelectPatient(p, centre: true);
        _hud.GridToggled += ToggleGrid;
        _hud.RoutesToggled += ToggleRoutes;
        _hud.MenuRequested += OpenPauseMenu;
        manager.CameraSource = CaptureCamera;
        _cursor.HoveredTileChanged += (x, y, onSite) => _hud.ShowHoveredTile(x, y, onSite, _session.Site);
        _hud.Record.CloseRequested += ClearSelection;
        _hud.Record.FocusRequested += p => FocusOn(p);
        _hud.Feed.PatientClicked += id =>
        {
            if (_session.Simulation.FindPatient(id) is { } patient)
            {
                SelectPatient(patient, centre: true);
            }
        };
        _hud.Roster.PatientClicked += p => SelectPatient(p, centre: true);
        _hud.Surgery.PatientClicked += p => SelectPatient(p, centre: true);
        _hud.Feedback.PatientClicked += p => SelectPatient(p, centre: true);
        _hud.Crash.FollowRequested += id =>
        {
            if (_session.Simulation.FindPatient(id) is { } patient)
            {
                SelectPatient(patient, centre: true);
                _hud.Crash.Expanded = true;
            }
        };
        _hud.Roster.StaffClicked += m => SelectStaff(m, centre: true);
        _hud.Rota.ShowOnMapRequested += m => SelectStaff(m, centre: true);
        _hud.Clinics.OutpatientClicked += o => SelectOutpatient(o, centre: true);
        _hud.RoomInfo.PatientClicked += p => SelectPatient(p, centre: true);
        _hud.Monitor.RecordRequested += p => SelectPatient(p, centre: true);
        _hud.OutpatientInfo.FindRequested += o => FocusOn(o);
        _hud.OutpatientInfo.CalendarRequested += o =>
        {
            _hud.HideRightPanels();
            _hud.Clinics.SelectedOutpatientId = o.Id;
            _hud.Clinics.ShowToday();
        };
        _hud.RoomInfo.StaffClicked += m => SelectStaff(m, centre: true);
        _hud.RoomInfo.OutpatientClicked += o => SelectOutpatient(o, centre: true);
        _hud.StaffInfo.CloseRequested += ClearSelection;
        _hud.StaffInfo.FocusRequested += m => FocusOn(m);
        _hud.ZoomRequested += factor => _camera.ZoomBy(factor);
        _hud.RotateRequested += RotateView;
        _hud.WallsToggled += ToggleWalls;
        _hud.FloorStepRequested += step => ShowFloor(ViewFloor + step);
        _hud.AddFloorRequested += () =>
        {
            SetMode(GameMode.Build);
            _hud.HideRightPanels();
            _hud.Build.Open("building");
        };
        _hud.SetFloorShown(ViewFloor, _session.Simulation.FloorCount);
        _hud.SetGridShown(_showGrid);
        _hud.SelectionAnchor = () => _world.Selected switch
        {
            Agent a when !_world.OnViewFloor(a) => null,
            Patient p when _world.IsOnMap(p) => (_world.FootPosition(p), p.FullName),
            StaffMember m => (_world.FootPosition(m), m.Name),
            Outpatient o when _session.Simulation.FindAppointment(o.AppointmentId) is { } a => (_world.FootPosition(o), a.FullName),
            _ => null,
        };

        // The tutorial's guide card, and its outline of where to build on the map (both views).
        if (_session.Simulation.IsTutorial && _session.Simulation.TutorialStep != TutorialGuide.Ended)
        {
            Tutorial = new BlueprintHospital.UI.TutorialPanel();
            _hud.AddChild(Tutorial);
            Tutorial.Initialise(this);
            var hint = new BlueprintHospital.UI.TutorialMapHint();
            AddChild(hint);
            hint.Initialise(Tutorial);

            // A new tutorial starts paused with the board folded away: there is nothing to see until A&E opens.
            if (_session.Simulation.TutorialStep == 0 && _session.InitialCamera is null)
            {
                _session.Clock.SetSpeed(SimulationSpeed.Paused);
                if (_hud.BoardShown)
                {
                    _hud.ToggleBoard();
                }

                Callable.From(Tutorial.FrameBuilding).CallDeferred();
            }
        }

        // A new game starts with the site plan: where the main entrance and ambulance bays go.
        if (manager.SitePlanning is not null)
        {
            var planner = new SitePlanner { Name = "SitePlanner" };
            AddChild(planner);
            planner.Initialise(this);
        }
    }

    /// <summary>
    /// Switches between play and build mode. Build mode opens the build menu and lets go of whoever
    /// was selected; play mode closes the build menu and any room or item panel.
    /// </summary>
    public void SetMode(GameMode mode)
    {
        if (mode == Mode)
        {
            return;
        }

        Mode = mode;
        _hud.Mode = mode;
        ApplyGrid();
        _build.Cancel();
        ClearSelection();
        _hud.HideRightPanels();
    }

    /// <summary>Selects a patient and opens their record (switching to play mode).</summary>
    public void SelectPatient(Patient patient, bool centre = false)
    {
        SetMode(GameMode.Play);
        _world.Selected = patient;
        _hud.HideRightPanels();
        _hud.Record.Show(patient);
        if (centre && patient.IsInDepartment)
        {
            FocusOn(patient);
        }
    }

    /// <summary>Selects a member of staff and opens their panel.</summary>
    public void SelectStaff(StaffMember member, bool centre = false)
    {
        SetMode(GameMode.Play);
        _world.Selected = member;
        _hud.ShowStaff(member);
        if (centre)
        {
            FocusOn(member);
        }
    }

    /// <summary>Selects a clinic patient and opens the clinic calendars with them picked out.</summary>
    public void SelectOutpatient(Outpatient outpatient, bool centre = false)
    {
        SetMode(GameMode.Play);
        _world.Selected = outpatient;
        _hud.HideRightPanels();
        _hud.Clinics.SelectedOutpatientId = outpatient.Id;
        _hud.OutpatientInfo.Show(outpatient);
        if (centre)
        {
            FocusOn(outpatient);
        }
    }

    /// <summary>For the smoke test: deselects whoever is selected.</summary>
    public void ClearSelectionForTest() => ClearSelection();

    private void ClearSelection()
    {
        _world.Selected = null;
        _hud.Clinics.SelectedOutpatientId = null;
        _hud.OutpatientInfo.Close();
        _hud.Record.Visible = false;
        _hud.StaffInfo.Visible = false;
    }

    private System.IDisposable? _layoutSubscription;
    private bool _layoutDirty;

    public BuildTool BuildTool => _build;

    public override void _ExitTree()
    {
        _layoutSubscription?.Dispose();
        if (GameManager.Instance.CameraSource == (System.Func<CameraState>)CaptureCamera)
        {
            GameManager.Instance.CameraSource = null;
        }
    }

    public override void _Process(double delta)
    {
        _session.Clock.Advance(delta);
        WeatherLook.Update(_session.Simulation);
        _weather.Visible = _view3D?.FirstPerson is null;
        _highlight.Room = _hud.RoomInfo.Visible && _hud.RoomInfo.RoomId is { } roomId ? _session.Simulation.FindSpace(roomId)?.Rect
            : _hud.Decorate.Visible && _hud.Decorate.RoomId is { } decorId ? _session.Simulation.FindSpace(decorId)?.Rect
            : null;
        _highlight.Hover = _hud.Build.Decorating && GetViewport().GuiGetHoveredControl() is null ? DecorTarget(GetGlobalMousePosition())?.Rect : null;
        var shown = _hud.ItemInfo.Visible && _hud.ItemInfo.Room is { } itemRoom && _hud.ItemInfo.Item is { } item ? (itemRoom, item) : default;
        _itemHighlight.Item = shown.item is null ? null : Footprint(shown.itemRoom, shown.item);
        _itemHighlight.ItemHeight = ThreeD && shown.item is not null && _session.Database.Furniture.TryGetValue(shown.item.ItemId, out var shownDef)
            ? (float)System.Math.Min(System.Math.Max(shownDef.HeightM, 0.3), 1.2) * IsoDraw.PixelsPerMetre
            : 0;
        UpdatePlayHover();
        if (_layoutDirty)
        {
            _layoutDirty = false;
            if (ViewFloor >= _session.Simulation.FloorCount)
            {
                ShowFloor(_session.Simulation.FloorCount - 1);
            }

            _hud.SetFloorShown(ViewFloor, _session.Simulation.FloorCount);
        }
    }

    private Vector2 _hoverMouse = new(float.NaN, float.NaN);
    private int _hoverAge;
    private bool _pointingHand;

    /// <summary>In play mode: whoever or whatever a click would pick right now (for the review shots and the smoke test).</summary>
    public (Agent? Agent, (CareSpace Room, PlacedFurniture Item)? Bed) PlayHover { get; private set; }

    /// <summary>
    /// Play mode's pointer: the person under the mouse gets a blue ring, or failing that the bed gets a
    /// light frame, and a name tag follows the mouse; over bare floor the tile square shows instead.
    /// Looked up again when the mouse moves, and a few times a second while it is still (people walk on).
    /// </summary>
    private void UpdatePlayHover()
    {
        var mouse = GetViewport().GetMousePosition();
        var active = Mode == GameMode.Play && !_doctor.Active && _hud.Visible && !PlanView
            && GetViewport().GuiGetHoveredControl() is null && GetViewport().GetVisibleRect().HasPoint(mouse);
        if (active && mouse == _hoverMouse && ++_hoverAge < 6)
        {
            _hud.MovePickTag(mouse);
            return;
        }

        _hoverMouse = mouse;
        _hoverAge = 0;
        Agent? agent = null;
        ObsMonitorInfo? monitor = null;
        (CareSpace Room, PlacedFurniture Item)? bed = null;
        if (active)
        {
            var world = GetGlobalMousePosition();
            agent = AgentAt(world);
            monitor = agent is null ? MonitorAt(world) : null;
            bed = agent is null && monitor is null ? ItemAt(world, bedsOnly: true) : null;
        }

        PlayHover = (agent, bed);
        _world.Hovered = agent;
        _itemHighlight.HoverItem = bed is { } b ? Footprint(b.Room, b.Item) : null;
        _itemHighlight.HoverItemHeight = ThreeD && bed is { } hb && _session.Database.Furniture.TryGetValue(hb.Item.ItemId, out var def)
            ? (float)System.Math.Min(System.Math.Max(def.HeightM, 0.3), 1.2) * IsoDraw.PixelsPerMetre
            : 0;
        _cursor.OverPick = agent is not null || bed is not null || monitor is not null;
        if (_cursor.OverPick != _pointingHand)
        {
            _pointingHand = _cursor.OverPick;
            Input.SetDefaultCursorShape(_pointingHand ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
        }

        _hud.ShowPickTag(agent is not null && ReferenceEquals(agent, _world.Selected) ? null : monitor is not null ? MonitorTag(monitor) : PickTag(agent, bed), mouse);
    }

    /// <summary>The name tag beside the mouse: who a click would pick, or whose bed it is.</summary>
    private (string Name, string Detail)? PickTag(Agent? agent, (CareSpace Room, PlacedFurniture Item)? bed)
    {
        switch (agent)
        {
            case Patient p:
                var triage = p.Triage is { } t ? $"{t} triage" : "Not triaged yet";
                return (p.FullName, $"Patient · {triage}");
            case StaffMember m:
                return (m.Name, m.Grade);
            case Outpatient o:
                return (_session.Simulation.FindAppointment(o.AppointmentId)?.FullName ?? "Outpatient", "Clinic patient");
        }

        if (bed is not { } b)
        {
            return null;
        }

        if (b.Item.ItemId == "incubator")
        {
            var baby = _session.Simulation.BabyInIncubator(b.Room, b.Item);
            return ($"Incubator · {b.Room.Name}", baby is null ? "Empty · click for details" : $"Baby {baby.FullName}");
        }

        var occupant = ItemPanel.BedOccupant(b.Room, b.Item) is { } id ? _session.Simulation.FindPatient(id) : null;
        return ($"Bed · {b.Room.Name}", occupant is null ? "Empty · click for details" : BedDetail(occupant));
    }

    /// <summary>Who is in a bed: name, what they have and their NEWS2.</summary>
    private string BedDetail(Patient p)
    {
        var illness = p.WorkingDiagnosis is { } d && _session.Database.Conditions.TryGetValue(d.ConditionId, out var c) ? $" · {c.Name}" : string.Empty;
        var news = p.Triage is null ? string.Empty : $" · NEWS2 {p.LiveNews2}";
        return $"{p.FullName}, {p.Age}{illness}{news}";
    }

    /// <summary>The tag beside the mouse over a bedside monitor.</summary>
    private (string Name, string Detail)? MonitorTag(ObsMonitorInfo monitor)
    {
        if (_world.ConnectedPatient(monitor) is not { } p)
        {
            return null;
        }

        var obs = p.CurrentObservations();
        return ($"Monitor · {p.FullName}", $"HR {obs.HeartRate} · BP {obs.BloodPressure} · SpO₂ {obs.OxygenSaturation}% · NEWS2 {p.LiveNews2} · click to open");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_doctor.Active)
        {
            _doctor.HandleInput(@event);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_build.HandleInput(@event))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            ClickAt(GetGlobalMousePosition());
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Escape when _hud.Doctors.Visible || _hud.StaffInfo.Visible || _hud.Roster.Visible || _hud.RoomInfo.Visible || _hud.Decorate.Visible || _hud.ItemInfo.Visible || _hud.Finances.Visible || _hud.Calendar.Visible || _hud.Recruitment.Visible || _hud.Clinics.Visible || _hud.Rota.Visible || _hud.StatsScreen.Visible || _hud.Surgery.Visible || _hud.Journal.Visible || _hud.OutpatientInfo.Visible || _hud.Feedback.Visible:
                ClearSelection();
                _hud.HideRightPanels();
                break;
            case Key.Escape when _hud.Build.PopupOpen:
                _hud.Build.ClosePopup();
                break;
            case Key.Escape when Mode == GameMode.Build:
                SetMode(GameMode.Play);
                break;
            case Key.B:
                SetMode(Mode == GameMode.Build ? GameMode.Play : GameMode.Build);
                break;
            case Key.Escape:
                OpenPauseMenu();
                break;
            case Key.P:
                _hud.ToggleRoster(staff: false);
                break;
            case Key.T:
                _hud.ToggleRota();
                break;
            case Key.F:
                _hud.ToggleFinances();
                break;
            case Key.C when !key.CtrlPressed:
                _hud.ToggleClinics();
                break;
            case Key.K:
                _hud.ToggleCalendar();
                break;
            case Key.H:
                _hud.ToggleRecruitment();
                break;
            case Key.U:
                _hud.ToggleSurgery();
                break;
            case Key.I:
                _hud.ToggleStats();
                break;
            case Key.J:
                _hud.ToggleJournal();
                break;
            case Key.L when _session.Simulation.FeedbackOn:
                _hud.ToggleFeedback();
                break;
            case Key.O:
                _hud.ToggleDoctors();
                break;
            case Key.Space:
                _session.Clock.SetSpeed(_session.Clock.IsPaused ? SimulationSpeed.Normal : SimulationSpeed.Paused);
                break;
            case Key.Key1:
                _session.Clock.SetSpeed(SimulationSpeed.Normal);
                break;
            case Key.Key2:
                _session.Clock.SetSpeed(SimulationSpeed.Fast);
                break;
            case Key.Key3:
                _session.Clock.SetSpeed(SimulationSpeed.VeryFast);
                break;
            case Key.Key4:
                _session.Clock.SetSpeed(SimulationSpeed.Fastest);
                break;
            case Key.G:
                ToggleGrid();
                break;
            case Key.R:
                ToggleRoutes();
                break;
            case Key.X:
                ToggleWalls();
                break;
            case Key.Q:
                RotateView(-1);
                break;
            case Key.E:
                RotateView(1);
                break;
            case Key.Pageup:
                ShowFloor(ViewFloor + 1);
                break;
            case Key.Pagedown:
                ShowFloor(ViewFloor - 1);
                break;
            case Key.F1:
                OpenOverlay(new ControlsPanel());
                break;
            case Key.F5:
                GameManager.Instance.QuickSave();
                break;
            case Key.F9:
                GameManager.Instance.QuickLoad();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// A left click on the map. Play mode picks a person, or failing that a bed; build mode picks a
    /// piece of furniture, or failing that the room. Clicking empty floor closes the panel.
    /// </summary>
    public void ClickAt(Vector2 world)
    {
        if (Mode == GameMode.Play)
        {
            switch (AgentAt(world))
            {
                case Patient patient:
                    SelectPatient(patient);
                    return;
                case StaffMember member:
                    SelectStaff(member);
                    return;
                case Outpatient outpatient:
                    SelectOutpatient(outpatient);
                    return;
            }

            ClearSelection();
            if (MonitorAt(world) is { } monitor)
            {
                OpenMonitor(monitor);
            }
            else if (ItemAt(world, bedsOnly: true) is { } bed)
            {
                _hud.HideRightPanels();
                _hud.ItemInfo.ShowBed(bed.Room, bed.Item);
            }
            else if (PlayRoomAt(world) is { } playRoom)
            {
                _hud.ShowRoom(playRoom, people: true);
            }
            else
            {
                _hud.ItemInfo.Close();
                _hud.RoomInfo.Close();
            }

            return;
        }

        if (_hud.Build.Decorating)
        {
            if (DecorTarget(world) is { } decorRoom)
            {
                _hud.ShowDecorate(decorRoom);
            }
            else
            {
                _hud.HideRightPanels();
            }

            return;
        }

        if (ItemAt(world, bedsOnly: false) is { } hit)
        {
            _hud.HideRightPanels();
            _hud.ItemInfo.ShowItem(hit.Room, hit.Item);
            return;
        }

        var tile = IsoDraw.ScreenToTile(world);
        var room = _session.Simulation.Spaces
            .Where(s => s.Rect.Contains(tile))
            .OrderBy(s => s.Kind == CareSpaceKind.Corridor ? 1 : 0)
            .FirstOrDefault();
        if (room is not null)
        {
            _hud.ShowRoom(room);
        }
        else
        {
            _hud.HideRightPanels();
        }
    }

    /// <summary>The obs monitor under a point on screen with a patient on it (play mode): its screen in 3D, its stand in the 2D view.</summary>
    public ObsMonitorInfo? MonitorAt(Vector2 world)
    {
        ObsMonitorInfo? best = null;
        var bestDistance = float.MaxValue;
        foreach (var monitor in _world.Monitors)
        {
            if (!IsoDraw.OnViewFloor(monitor.Space.Rect.Y) || _world.ConnectedPatient(monitor) is null)
            {
                continue;
            }

            if (ThreeD)
            {
                var mount = IsoDraw.ToScreen(monitor.X, monitor.Y) + new Vector2(0, -Figures.MonitorHeight);
                var casing = new Rect2(mount + new Vector2(-31, -42), new Vector2(62, 42)).Grow(4);
                var distance = world.DistanceTo(casing.GetCenter());
                if (casing.HasPoint(world) && distance < bestDistance)
                {
                    best = monitor;
                    bestDistance = distance;
                }
            }
            else
            {
                var (gx, gy) = IsoDraw.ScreenToGrid(world);
                var distance = (float)System.Math.Sqrt(System.Math.Pow(gx - monitor.X, 2) + System.Math.Pow(gy - monitor.Y, 2));
                if (distance < 0.6f && distance < bestDistance)
                {
                    best = monitor;
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    /// <summary>Opens the big monitor for the patient on a bedside monitor.</summary>
    public void OpenMonitor(ObsMonitorInfo monitor)
    {
        if (_world.ConnectedPatient(monitor) is { } patient)
        {
            _hud.Monitor.Open(patient, monitor.Space, monitor.Bed is { } bed ? monitor.Space.Beds.ToList().IndexOf(bed) : null);
        }
    }

    /// <summary>The room clicked in play mode (not corridors, lifts or stairs): opens on its Patients tab.</summary>
    private CareSpace? PlayRoomAt(Vector2 world)
    {
        var tile = IsoDraw.ScreenToTile(world);
        return _session.Simulation.Spaces
            .Where(s => s.Rect.Contains(tile) && IsoDraw.OnViewFloor(s.Rect.Y) && s.Kind is not (CareSpaceKind.Corridor or CareSpaceKind.Lift or CareSpaceKind.Stairs))
            .FirstOrDefault();
    }

    /// <summary>The room under a point on screen that the Decorate tool can work on: rooms before corridors, never lifts or stairs.</summary>
    public CareSpace? DecorTarget(Vector2 world)
    {
        var tile = IsoDraw.ScreenToTile(world);
        return _session.Simulation.Spaces
            .Where(s => s.Rect.Contains(tile) && IsoDraw.OnViewFloor(s.Rect.Y) && DecorCatalogue.CanDecorate(s))
            .OrderBy(s => s.Kind == CareSpaceKind.Corridor ? 1 : 0)
            .FirstOrDefault();
    }

    /// <summary>
    /// The furniture under a point on screen. In 2D it is the smallest piece whose footprint the point
    /// is on; in 3D its height counts, so clicking the top of a cupboard works.
    /// Beds are the patient beds on wards and in cubicles (not X-ray tables).
    /// </summary>
    public (CareSpace Room, PlacedFurniture Item)? ItemAt(Vector2 world, bool bedsOnly)
    {
        if (ThreeD)
        {
            return ItemAt3D(world, bedsOnly);
        }

        (CareSpace, PlacedFurniture)? best = null;
        var bestArea = double.MaxValue;
        var (gx, gy) = IsoDraw.ScreenToGrid(world);
        const double pad = 0.1;
        bool Hit((double X, double Y, double W, double L) f) => gx >= f.X - pad && gx <= f.X + f.W + pad && gy >= f.Y - pad && gy <= f.Y + f.L + pad;
        foreach (var space in _session.Simulation.Spaces.Where(s => IsoDraw.OnViewFloor(s.Rect.Y)))
        {
            foreach (var item in space.Furniture)
            {
                if (!_session.Database.Furniture.TryGetValue(item.ItemId, out var def))
                {
                    continue;
                }

                var isBed = def.Style == Simulation.Data.Models.FurnitureStyle.Bed && !space.IsServiceRoom;
                if (bedsOnly && !isBed)
                {
                    continue;
                }

                var footprint = Footprint(space, item);
                var area = footprint.W * footprint.L;
                if (Hit(footprint) && area < bestArea)
                {
                    best = (space, item);
                    bestArea = area;
                }
            }
        }

        // Waiting chairs the player has placed, in waiting rooms and along corridors.
        if (!bedsOnly)
        {
            var sim = _session.Simulation;
            foreach (var placed in sim.Chairs.Where(c => IsoDraw.OnViewFloor(c.Tile.Y)))
            {
                var home = sim.Spaces.Where(s => s.Rect.Contains(placed.Tile)).OrderBy(s => s.Kind == CareSpaceKind.Corridor ? 1 : 0).FirstOrDefault();
                if (home is null)
                {
                    continue;
                }

                var chair = new PlacedFurniture(HospitalSimulation.ChairItem, placed.Tile.X + 0.08, placed.Tile.Y + 0.08, 0.84, 0.84);
                if (Hit((chair.X, chair.Y, chair.Width, chair.Length)) && chair.Width * chair.Length < bestArea)
                {
                    best = (home, chair);
                    bestArea = chair.Width * chair.Length;
                }
            }
        }

        // Decorations the player placed; a rug only when nothing standing on it is under the point.
        if (!bedsOnly)
        {
            foreach (var (home, item) in DecorationItems())
            {
                var rug = _session.Simulation.FindDecoration(DecorationId(item) ?? 0)?.Item?.Flat == true;
                var area = (item.Width * item.Length) + (rug ? 1000 : 0);
                if (Hit((item.X, item.Y, item.Width, item.Length)) && area < bestArea)
                {
                    best = (home, item);
                    bestArea = area;
                }
            }
        }

        return best;
    }

    /// <summary>The item id the item panel uses for a placed decoration.</summary>
    public const string DecorationItemPrefix = "decor#";

    /// <summary>The placed decoration an item stands for, if it is one.</summary>
    public static int? DecorationId(PlacedFurniture item) =>
        item.ItemId.StartsWith(DecorationItemPrefix, System.StringComparison.Ordinal) && int.TryParse(item.ItemId[DecorationItemPrefix.Length..], out var id) ? id : null;

    /// <summary>Each decoration on the floor in view as a piece of furniture over its tiles, with the space it stands in.</summary>
    private IEnumerable<(CareSpace Room, PlacedFurniture Item)> DecorationItems()
    {
        var sim = _session.Simulation;
        foreach (var placed in sim.PlacedDecorations.Where(d => d.Item is not null && IsoDraw.OnViewFloor(d.Tile.Y)))
        {
            var tiles = sim.FootprintOf(placed).ToList();
            var home = sim.Spaces.Where(s => s.Rect.Contains(placed.Tile)).OrderBy(s => s.Kind == CareSpaceKind.Corridor ? 1 : 0).FirstOrDefault();
            if (home is null || tiles.Count == 0)
            {
                continue;
            }

            var (x0, y0) = (tiles.Min(t => t.X), tiles.Min(t => t.Y));
            var item = new PlacedFurniture($"{DecorationItemPrefix}{placed.Id}", x0 + 0.05, y0 + 0.05, tiles.Max(t => t.X) - x0 + 0.9, tiles.Max(t => t.Y) - y0 + 0.9);
            yield return (home, item);
        }
    }

    /// <summary>
    /// Where an item is drawn on the floor (X, Y, width, length in tiles). Patient beds are drawn
    /// centred on the bed's patient spot rather than at the layout's footprint.
    /// </summary>
    public (double X, double Y, double W, double L) Footprint(CareSpace space, PlacedFurniture item)
    {
        var isBed = _session.Database.Furniture.TryGetValue(item.ItemId, out var def)
            && def.Style == Simulation.Data.Models.FurnitureStyle.Bed && !space.IsServiceRoom;
        if (!isBed)
        {
            return (item.X, item.Y, item.Width, item.Length);
        }

        var spot = space.IsWard ? item.Tile : space.PatientSpot;
        return ThreeD ? (spot.X + 0.5 - 0.8, spot.Y + 0.5 - 2.1, 1.6, 4.2) : (spot.X + 0.5 - 1.14, spot.Y + 0.5 - 2.45, 2.28, 4.9);
    }

    /// <summary>The furniture under a point on screen in the 3D view, counting its height.</summary>
    private (CareSpace Room, PlacedFurniture Item)? ItemAt3D(Vector2 world, bool bedsOnly)
    {
        (CareSpace, PlacedFurniture)? best = null;
        var bestDepth = float.MinValue;
        foreach (var space in _session.Simulation.Spaces.Where(s => IsoDraw.OnViewFloor(s.Rect.Y)))
        {
            foreach (var item in space.Furniture)
            {
                if (!_session.Database.Furniture.TryGetValue(item.ItemId, out var def))
                {
                    continue;
                }

                var isBed = def.Style == Simulation.Data.Models.FurnitureStyle.Bed && !space.IsServiceRoom;
                if (bedsOnly && !isBed)
                {
                    continue;
                }

                const double pad = 0.1;
                var (x, y, w, l) = Footprint(space, item);
                var lift = new Vector2(0, -(float)System.Math.Max(def.HeightM, 0.3) * IsoDraw.PixelsPerMetre);
                var floor = new[]
                {
                    IsoDraw.ToScreen(x - pad, y - pad), IsoDraw.ToScreen(x + w + pad, y - pad),
                    IsoDraw.ToScreen(x + w + pad, y + l + pad), IsoDraw.ToScreen(x - pad, y + l + pad),
                };
                var hull = Geometry2D.ConvexHull(floor.Concat(floor.Select(p => p + lift)).ToArray());
                if (!Geometry2D.IsPointInPolygon(world, hull))
                {
                    continue;
                }

                // Nearest the viewer wins when two overlap on screen.
                var depth = IsoDraw.ToScreen(x + (w / 2), y + (l / 2)).Y;
                if (depth > bestDepth)
                {
                    best = (space, item);
                    bestDepth = depth;
                }
            }
        }

        // Waiting chairs the player has placed, in waiting rooms and along corridors.
        if (!bedsOnly)
        {
            var sim = _session.Simulation;
            foreach (var placed in sim.Chairs.Where(c => IsoDraw.OnViewFloor(c.Tile.Y)))
            {
                var home = sim.Spaces.Where(s => s.Rect.Contains(placed.Tile)).OrderBy(s => s.Kind == CareSpaceKind.Corridor ? 1 : 0).FirstOrDefault();
                if (home is null)
                {
                    continue;
                }

                const double pad = 0.1;
                var chair = new PlacedFurniture(HospitalSimulation.ChairItem, placed.Tile.X + 0.08, placed.Tile.Y + 0.08, 0.84, 0.84);
                var lift = new Vector2(0, -0.9f * IsoDraw.PixelsPerMetre);
                var floor = new[]
                {
                    IsoDraw.ToScreen(chair.X - pad, chair.Y - pad), IsoDraw.ToScreen(chair.X + chair.Width + pad, chair.Y - pad),
                    IsoDraw.ToScreen(chair.X + chair.Width + pad, chair.Y + chair.Length + pad), IsoDraw.ToScreen(chair.X - pad, chair.Y + chair.Length + pad),
                };
                var hull = Geometry2D.ConvexHull(floor.Concat(floor.Select(p => p + lift)).ToArray());
                var depth = IsoDraw.ToScreen(chair.CentreX, chair.CentreY).Y;
                if (Geometry2D.IsPointInPolygon(world, hull) && depth > bestDepth)
                {
                    best = (home, chair);
                    bestDepth = depth;
                }
            }
        }

        // Decorations the player placed (wall items reach up the wall); a rug only when nothing else is under the point.
        if (!bedsOnly)
        {
            (CareSpace, PlacedFurniture)? rugHit = null;
            foreach (var (home, item) in DecorationItems())
            {
                var placed = _session.Simulation.FindDecoration(DecorationId(item) ?? 0)?.Item;
                const double pad = 0.05;
                var lift = new Vector2(0, -(placed?.OnWall == true ? 2.2f : placed?.Flat == true ? 0.05f : 1.0f) * IsoDraw.PixelsPerMetre);
                var floor = new[]
                {
                    IsoDraw.ToScreen(item.X - pad, item.Y - pad), IsoDraw.ToScreen(item.X + item.Width + pad, item.Y - pad),
                    IsoDraw.ToScreen(item.X + item.Width + pad, item.Y + item.Length + pad), IsoDraw.ToScreen(item.X - pad, item.Y + item.Length + pad),
                };
                var hull = Geometry2D.ConvexHull(floor.Concat(floor.Select(p => p + lift)).ToArray());
                if (!Geometry2D.IsPointInPolygon(world, hull))
                {
                    continue;
                }

                if (placed?.Flat == true)
                {
                    rugHit ??= (home, item);
                    continue;
                }

                var depth = IsoDraw.ToScreen(item.CentreX, item.CentreY).Y;
                if (depth > bestDepth)
                {
                    best = (home, item);
                    bestDepth = depth;
                }
            }

            best ??= rugHit;
        }

        return best;
    }

    /// <summary>How much closer the view from above has to be than the angled 3D view to show the same stretch of hospital.</summary>
    private const float TopDownZoomScale = 1.3f;

    private float ZoomScale => ThreeD ? 1f : TopDownZoomScale;

    /// <summary>
    /// The camera for a save: the spot on the grid in the middle of the screen, written the way saves
    /// have always kept it (as the angled 3D view counts it, not rotated), so a save opens on the
    /// same spot in either view.
    /// </summary>
    public CameraState CaptureCamera()
    {
        var state = _camera.CaptureState();
        if (ThreeD && IsoDraw.Rotation == 0 && !IsoDraw.Plan)
        {
            return state;
        }

        var (gx, gy) = IsoDraw.ScreenToGroundGrid(new Vector2((float)state.X, (float)state.Y));
        return state with { X = (gx - gy) * 32, Y = (gx + gy) * 16, Zoom = state.Zoom / ZoomScale };
    }

    /// <summary>Turns the view a quarter turn (Q anticlockwise, E clockwise), keeping the same spot in the middle of the screen.</summary>
    public void RotateView(int quarterTurns)
    {
        var state = _camera.CaptureState();
        var (gx, gy) = IsoDraw.ScreenToGrid(new Vector2((float)state.X, (float)state.Y));
        IsoDraw.SetRotation(IsoDraw.Rotation + quarterTurns);
        _world.RebuildStatic();
        _camera.Bounds = SiteBounds();
        _camera.SnapTo(IsoDraw.ToScreen(gx, gy), (float)state.Zoom);
    }

    /// <summary>The floor in view (0 = ground).</summary>
    public int ViewFloor => IsoDraw.ViewFloor;

    /// <summary>The patient, visitor or member of staff under a point in the world, if any.</summary>
    public Agent? AgentAt(Vector2 world) => _view is not null ? _view.HitTest(world) : IsoDraw.Plan ? _plan!.HitTest(world) : _world.HitTest(world);

    /// <summary>True when this game is drawn in 3D, false when it is drawn in 2D from above. Fixed when the game opens.</summary>
    public bool ThreeD { get; private set; }

    /// <summary>The drawing of the hospital from above (the 2D game only).</summary>
    public BlueprintHospital.TopDown.TopDownView View => _view ?? throw new System.InvalidOperationException("This game is in 3D.");

    /// <summary>The hospital in 3D (the 3D game only).</summary>
    public BlueprintHospital.World3D.View3D View3D => _view3D ?? throw new System.InvalidOperationException("This game is in 2D.");

    /// <summary>The 3D game only: true while the site is shown flat from above for planning.</summary>
    public bool PlanView => ThreeD && IsoDraw.Plan;

    /// <summary>The 3D game only: shows the site flat from above (for planning it) or goes back to 3D, keeping the same spot in the middle of the screen.</summary>
    public void SetPlanView(bool on)
    {
        if (!ThreeD || on == IsoDraw.Plan)
        {
            return;
        }

        var state = _camera.CaptureState();
        var (gx, gy) = IsoDraw.ScreenToGrid(new Vector2((float)state.X, (float)state.Y));
        IsoDraw.SetPlan(on);
        _overlay.Visible = !on;
        _plan!.Visible = on;
        _world.RebuildStatic();
        _camera.Bounds = SiteBounds();
        _camera.SnapTo(IsoDraw.ToScreen(gx, gy), (float)state.Zoom);
    }

    /// <summary>The 3D game only: cuts the walls down low (or puts them back up) so you can see into every room.</summary>
    public void ToggleWalls()
    {
        if (_view3D is not null)
        {
            _view3D.Cutaway = !_view3D.Cutaway;
        }
    }

    /// <summary>Looks at another floor: only its rooms and people are drawn, over the grounds faded below.</summary>
    public void ShowFloor(int floor)
    {
        floor = System.Math.Clamp(floor, 0, _session.Simulation.FloorCount - 1);
        if (floor == ViewFloor)
        {
            _hud.SetFloorShown(ViewFloor, _session.Simulation.FloorCount);
            return;
        }

        IsoDraw.SetViewFloor(floor);
        _world.RebuildStatic();
        _hud.SetFloorShown(floor, _session.Simulation.FloorCount);
    }

    /// <summary>Moves the view to someone, changing floor first if they are upstairs or down.</summary>
    public void FocusOn(Agent agent)
    {
        ShowFloor(_session.Simulation.FloorOf(agent));
        _camera.GlideTo(_world.FootPosition(agent));
    }

    private void ToggleGrid()
    {
        _showGrid = !_showGrid;
        ApplyGrid();
        _hud.SetGridShown(_showGrid);
    }

    /// <summary>The building grid shows only in Build mode (and only when it is switched on), so floors stay clean in play.</summary>
    private bool GridVisible => _showGrid && Mode == GameMode.Build;

    private void ApplyGrid()
    {
        if (_view is not null)
        {
            _view.ShowGrid = GridVisible;
        }
        else if (_view3D is not null)
        {
            _view3D.ShowGrid = GridVisible;
        }
    }

    /// <summary>Shows or hides everyone's walking route (the selected person's always shows).</summary>
    public void ToggleRoutes()
    {
        _routes.ShowAll = !_routes.ShowAll;
        _hud.SetRoutesShown(_routes.ShowAll);
    }

    public bool RoutesShown => _routes.ShowAll;

    private void OpenPauseMenu()
    {
        if (GetTree().Paused)
        {
            return;
        }

        var menu = PauseMenu.Create(CaptureCamera, _session.HospitalName);
        var layer = new CanvasLayer { Layer = 20, ProcessMode = ProcessModeEnum.Always };
        layer.AddChild(menu);
        menu.Closed += () => layer.QueueFree();
        AddChild(layer);
    }

    /// <summary>Shows a panel (such as Controls) above the game, paused while it is open.</summary>
    private void OpenOverlay(ModalPanel panel)
    {
        if (GetTree().Paused)
        {
            return;
        }

        var layer = new CanvasLayer { Layer = 20, ProcessMode = ProcessModeEnum.Always };
        layer.AddChild(panel);
        panel.Closed += () =>
        {
            GetTree().Paused = false;
            layer.QueueFree();
        };
        AddChild(layer);
        GetTree().Paused = true;
    }

    private Rect2 SiteBounds()
    {
        var site = _session.Site;
        var corners = new[]
        {
            IsoDraw.ToScreenGround(0, 0), IsoDraw.ToScreenGround(site.Width, 0), IsoDraw.ToScreenGround(site.Width, site.Length), IsoDraw.ToScreenGround(0, site.Length),
        };
        var rect = new Rect2(corners[0], Vector2.Zero);
        foreach (var c in corners)
        {
            rect = rect.Expand(c);
        }

        return rect;
    }
}
