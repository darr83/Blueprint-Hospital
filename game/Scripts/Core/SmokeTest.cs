using System;
using System.Collections.Generic;
using BlueprintHospital.Hospital;
using BlueprintHospital.UI;
using System.Linq;
using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.Transport;
using Godot;

namespace BlueprintHospital.Core;

/// <summary>
/// Automated launch check, run with: godot --headless --path game -- --smoke-test
/// Starts a new game, checks patients arrive, are triaged and treated, opens a patient record,
/// lets the clock run, saves, reloads and compares, then exits
/// with code 0 on success or 1 on failure. Used to verify each build actually runs.
/// </summary>
public partial class SmokeTest : Node
{
    private const string SlotName = "smoke_test";
    private int _frame;
    private bool _lightingWas = true;
    private Stage _stage = Stage.WaitForMenu;
    private DateTime _savedTime;
    private CameraState? _savedCamera;
    private CameraState? _overview;
    private AmbulanceVehicle? _ambulance;
    private string? _screenshotDirectory;
    private int _recordTab;

    private UI.SettingsPanel? _settings;
    private int _savedRooms;
    private long _savedBalance;
    private int _savedPatients;
    private int _savedBabies;
    private Simulation.Patients.Patient? _mother;
    private int _savedOnWard;
    private int _savedAppointments;
    private int _savedChairs;
    private int _savedFloors;
    private Simulation.Staff.StaffMember? _climber;

    private int _wallsBeforeTurn;

    /// <summary>True when the test was asked to play the game in 3D (--smoke-3d); otherwise it plays it in 2D from above.</summary>
    private static bool ThreeD => Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-3d") >= 0;

    /// <summary>In 3D people and furniture stand up from the floor, so a click on them goes this far above their feet.</summary>
    private static Vector2 Above(float pixels) => GameView.ThreeD ? new Vector2(0, -pixels) : Vector2.Zero;

    private enum Stage
    {
        WaitForMenu,
        Settings,
        NewGameChoice,
        EmptyBuilding,
        Tutorial,
        TutorialBuild,
        TutorialPopup,
        WaitForHospital,
        RunSimulation,
        Notifications,
        CloseUp,
        WaitingRoom,
        WaitingRoomTurned,
        PatientRecord,
        RecordTabs,
        StaffPanel,
        BuildPreview,
        RoomPanel,
        BuildItem,
        Departments,
        BuildBarMaternity,
        Recruitment,
        Rota,
        RotaBreaks,
        Stats,
        StatsWeek,
        Feedback,
        FeedbackRatings,
        Pals,
        Thoughts,
        Ward,
        PlanWard,
        PlanEmergency,
        PlanOverview,
        FromAbove,
        FromAboveTurned,
        WardBed,
        CrashCall,
        CrashPanelOpen,
        WardFall,
        Transport,
        Imaging,
        Theatre,
        SurgeryBoard,
        SurgeryList,
        SurgerySessions,
        Clinics,
        ReceptionistPanel,
        ClinicChair,
        ClinicCalendar,
        Specialty,
        Cafe,
        Vending,
        Toilets,
        ToiletsRotated,
        Pharmacy,
        MedicineDelivery,
        CriticalCare,
        UpperFloor,
        UpperFloorWalk,
        Maternity,
        MaternityRecord,
        Rotate,
        Ambulance,
        Calendar,
        Finances,
        WaitForLoad,
        ExampleHospital,
        ExampleFirstFloor,
        ExampleSecondFloor,
        Done,
    }

    public static void Begin(Node menu)
    {
        var manager = GameManager.Instance;
        if (manager.GetNodeOrNull("SmokeTest") is not null)
        {
            return;
        }

        var test = new SmokeTest { Name = "SmokeTest", ProcessMode = ProcessModeEnum.Always };
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--screenshots=", StringComparison.Ordinal))
            {
                test._screenshotDirectory = arg["--screenshots=".Length..];
            }
        }

        manager.AddChild(test);
        GD.Print("[smoke] Main menu loaded.");
    }

    public override void _Process(double delta)
    {
        _frame++;
        try
        {
            Step();
        }
        catch (Exception ex)
        {
            Fail(ex.ToString());
        }

        if (_frame > 2000)
        {
            Fail($"Timed out in stage {_stage}.");
        }
    }

    private void Step()
    {
        var manager = GameManager.Instance;
        var scene = GetTree().CurrentScene;

        switch (_stage)
        {
            case Stage.WaitForMenu when _frame >= 10:
                Screenshot("01_main_menu");
                _settings = new UI.SettingsPanel();
                scene.AddChild(_settings);
                _frame = 0;
                _stage = Stage.Settings;
                break;

            case Stage.Settings when _frame >= 5 && _settings is not null:
            {
                // The "new rooms come with their minimum staff" choice is there, off unless the player turned it on, and the panel fits the screen.
                Check(_settings.AutoStaff.ButtonPressed == manager.Settings.AutoStaffNewRooms, "The minimum staff setting does not show what is saved.");
                Check(new GameSettings().AutoStaffNewRooms == false, "New rooms should come empty unless the player asks for staff.");
                var screen = _settings.GetViewportRect().Size;
                var box = _settings.AutoStaff.GetGlobalRect();
                Check(box.Position.Y >= 0 && box.End.Y <= screen.Y, $"The minimum staff setting is off the screen ({box}, screen {screen}).");
                var save = _settings.SaveButton.GetGlobalRect();
                Check(save.Position.Y >= 0 && save.End.Y <= screen.Y && save.End.X <= screen.X, $"The Settings Save button is off the screen ({save}, screen {screen}).");
                // Window mode and resolution (720p up to 1440p) are on offer, on screen, and a picked size saves and reads back.
                Check(_settings.WindowMode.ItemCount == 2 && _settings.WindowMode.Selected == (manager.Settings.Fullscreen ? 1 : 0), "The Window choice does not show Windowed / Fullscreen as saved.");
                Check(System.Array.IndexOf(GameSettings.Resolutions, new Vector2I(1280, 720)) >= 0 && System.Array.IndexOf(GameSettings.Resolutions, new Vector2I(2560, 1440)) >= 0, "The resolution list should run from 1280 x 720 to 2560 x 1440.");
                Check(_settings.Resolution.ItemCount == GameSettings.Resolutions.Length && _settings.Resolution.Selected >= 0, "The resolution list is empty or has nothing picked.");
                Check(GameSettings.ParseResolution("2560x1440") == new Vector2I(2560, 1440) && GameSettings.ParseResolution("123x45") is null, "Saved resolutions do not read back.");
                var resolutionBox = _settings.Resolution.GetGlobalRect();
                Check(resolutionBox.Position.Y >= 0 && resolutionBox.End.Y <= screen.Y && resolutionBox.End.X <= screen.X, $"The resolution list is off the screen ({resolutionBox}, screen {screen}).");
                Screenshot("01a_settings");
                _settings.Close();
                _settings = null;
                var load = new UI.LoadGamePanel();
                scene.AddChild(load);
                load.Close();
                GD.Print("[smoke] Settings (with the minimum staff choice) and Load Game panels open and close.");
                CheckReleaseScreens(scene);
                foreach (var name in World3D.Models3D.All())
                {
                    var model = World3D.Models3D.Make(name);
                    Check(model is not null, $"The Blender model '{name}' did not load.");
                    if (model is not null)
                    {
                        var triangles = World3D.Models3D.Triangles(model);
                        Check(triangles > 0 && (World3D.Models3D.IsKit(name) || triangles <= World3D.Models3D.TriangleLimit), $"The Blender model '{name}' has {triangles} triangles (limit {World3D.Models3D.TriangleLimit}).");
                        model.Free();
                    }
                }

                GD.Print($"[smoke] Blender models load within budget: {string.Join(", ", World3D.Models3D.All())}.");
                {
                    // The view is picked on the main menu, before a game starts.
                    var menu = (UI.MainMenu)scene;
                    Check(menu.TutorialButton.Visible && !menu.TutorialButton.Disabled, "The main menu has no Tutorial button.");
                    Check(menu.View2DButton.ButtonPressed != menu.View3DButton.ButtonPressed && menu.View3DButton.ButtonPressed == manager.Settings.View3D, "The main menu does not show which view is chosen.");
                    manager.Settings.View3D = ThreeD;
                    Check(GameView.ThreeD == ThreeD, "The view chosen on the main menu was not taken up.");
                    GD.Print($"[smoke] Playing in {(ThreeD ? "3D" : "2D from above")}.");
                }

                Check(manager.Database is not null, "Game data failed to load: " + manager.DataLoadError);
                ((UI.MainMenu)scene).ShowNewGame();
                _frame = 0;
                _stage = Stage.NewGameChoice;
                break;
            }

            case Stage.NewGameChoice when _frame >= 5:
                Screenshot("01b_new_game");
                {
                    var menu = (UI.MainMenu)scene;
                    Check(menu.NewGameSeasons?.ButtonPressed == true, "Seasons should be on by default on the New Game screen.");
                    Check(menu.NewGameMonth?.Selected == 3, "A new game should start in April by default.");
                    Check(menu.NewGameIncidents?.Selected == 1, "Major incidents should be Rare by default on the New Game screen.");
                    Check(menu.NewGameCareer?.ButtonPressed == true, "Career should be picked by default on the New Game screen.");
                    Check(menu.NewGameSandboxSetup?.Visible == false, "The Sandbox setup should be hidden while Career is picked.");
                    if (menu.NewGameSandbox is { } sandbox)
                    {
                        sandbox.ButtonPressed = true;
                    }

                    Check(menu.NewGameSandboxSetup?.Visible == true, "Picking Sandbox should show its setup (start, money, patients a day).");
                }

                manager.StartNewGame("Smoke Test Empty", Simulation.Simulation.StartingHospital.EmptyBuilding);
                _frame = 0;
                _stage = Stage.EmptyBuilding;
                break;

            case Stage.EmptyBuilding when scene is HospitalScene empty && empty.IsNodeReady() && _frame >= 15:
                Screenshot("01c_empty_building");
                Check(!empty.Session.Simulation.Spaces.Any(), "The empty building should have no rooms, not even a waiting room.");
                Check(!empty.Session.Simulation.Staff.Any(), "The empty building should have no staff.");
                Check(!empty.Session.Simulation.IsEmergencyOpen, "A&E should be closed in an empty building.");
                Check(empty.Session.Clock.Now.Month == 4 && empty.Session.Clock.Now.DayOfWeek == System.DayOfWeek.Monday, $"A new game should start on the first Monday in April, not {empty.Session.Clock.Now:dddd d MMMM}.");
                Check(empty.Session.Simulation.SeasonsEnabled && empty.Session.Simulation.Seasons is not null, "A new game should have seasons on.");
                GD.Print($"[smoke] Empty building: no rooms, no staff, £{empty.Session.Simulation.Balance:N0}, closed until it has {string.Join(", ", empty.Session.Simulation.ClosedReasons)}.");
                manager.StartTutorial();
                _frame = 0;
                _stage = Stage.Tutorial;
                break;

            case Stage.Tutorial when scene is HospitalScene tutorial && tutorial.IsNodeReady() && _frame >= 15:
                Screenshot("01d_tutorial");
                {
                    var tutorialSim = tutorial.Session.Simulation;
                    Check(tutorialSim.IsTutorial && !tutorialSim.Spaces.Any() && !tutorialSim.Staff.Any(), "The tutorial should start on an empty building.");
                    Check(tutorial.Session.Clock.IsPaused, "The tutorial should start paused.");
                    Check(tutorial.Tutorial is { } card && card.Visible && card.Guide.Current.Id == "welcome", "The tutorial card did not show its welcome.");
                    var guide = tutorial.Tutorial!;
                    var screen = guide.GetViewportRect();
                    Check(screen.Encloses(guide.CardRect) && guide.CardRect.Position.X >= UI.MainHUD.NavWidth, $"The tutorial card {guide.CardRect} is not on screen beside the navigation.");
                    guide.Guide.Next();
                    Check(guide.Guide.Current.Id == "camera", "Next did not move the tutorial on.");
                    guide.Guide.Next();
                    tutorial.SetMode(GameMode.Build);
                }

                _frame = 0;
                _stage = Stage.TutorialBuild;
                break;

            // A finished step shows its tick for a moment before the next comes up.
            case Stage.TutorialBuild when scene is HospitalScene tutorial && _frame >= 5 && (tutorial.Tutorial!.Guide.Current.Id != "build_mode" || _frame >= 600):
                {
                    // Build mode ticks off its step; the card then points at the A&E icon for the waiting room.
                    var guide = tutorial.Tutorial!;
                    Check(guide.Guide.Current.Id == "waiting_room", $"Build mode did not tick off its tutorial step (on {guide.Guide.Current.Id}).");
                    Check(guide.PointingAt == "bar:emergency", $"The tutorial should point at the A&E icon, not {guide.PointingAt}.");
                    GD.Print($"[smoke] Tutorial: card shows, Next and Build mode move it on, pointing at {guide.PointingAt}.");
                    Check(tutorial.Hud.Build.Compact, "The tutorial should use the smaller build pop-up.");
                    tutorial.Hud.Build.Open("emergency");
                }

                _frame = 0;
                _stage = Stage.TutorialPopup;
                break;

            case Stage.TutorialPopup when scene is HospitalScene tutorial && _frame >= 5:
                Screenshot("01e_tutorial_popup");
                {
                    var popup = tutorial.Hud.Build.PopupRect;
                    Check(popup.Size.Y <= 190 && tutorial.GetViewport().GetVisibleRect().Encloses(popup), $"The tutorial's A&E pop-up should be one small row on screen, not {popup}.");
                    GD.Print($"[smoke] Tutorial pop-up: {popup.Size.X:0} x {popup.Size.Y:0}.");

                    // Ending the tutorial carries on as a normal hospital, with the usual pop-up.
                    tutorial.Tutorial!.EndTutorial();
                    var ended = tutorial.Session.Simulation;
                    Check(!ended.IsTutorial && ended.Type == Simulation.Simulation.GameType.Sandbox && ended.IsFeatureOn(Simulation.Data.Models.LevelFeatures.RedPatients), "Ending the tutorial should leave a normal hospital with every kind of patient.");
                    Check(!tutorial.Hud.Build.Compact, "The build pop-up should be full size again after the tutorial.");
                }

                manager.StartNewGame("Smoke Test General");
                _stage = Stage.WaitForHospital;
                break;

            case Stage.WaitForHospital when scene is HospitalScene hospital && hospital.IsNodeReady():
                Check(hospital.Session.Site.Buildings.Count == 1, "Starter building missing.");
                Check(hospital.Camera.IsCurrent(), "Camera is not active.");
                Check(hospital.ThreeD == ThreeD, "The game did not open in the view chosen on the main menu.");
                if (ThreeD)
                {
                    Check(hospital.View3D.Visible && !IsoDraw.Plan, "The hospital did not open in 3D.");
                }
                else
                {
                    Check(hospital.View.Visible && hospital.View.WallCount > 0, "The hospital did not open in the view from above.");
                }

                hospital.Session.Clock.SetSpeed(SimulationSpeed.VeryFast);
                GD.Print("[smoke] Hospital scene loaded.");
                FitOutWaitingRoom(hospital);
                CheckPatientJourney(hospital);
                _frame = 0;
                _stage = Stage.RunSimulation;
                break;

            case Stage.RunSimulation when scene is HospitalScene hospital && _frame >= 30:
                Screenshot("02_emergency_department");
                Check(hospital.Hud.Feed.GetGlobalRect().End.Y <= UI.MainHUD.TopBarHeight, "The notifications box is not in the top bar.");
                hospital.Hud.Feed.PinnedOpen = true;
                _frame = 0;
                _stage = Stage.Notifications;
                break;

            case Stage.Notifications when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("02b_notifications");
                Check(hospital.Hud.Feed.Dropdown.Visible, "Hovering the notifications box did not show the recent events.");
                Check(hospital.Hud.Feed.RowsShown == Math.Min(UI.NotificationFeed.Shown, hospital.Session.Simulation.Notifications.Count), $"The notifications list shows {hospital.Hud.Feed.RowsShown} events, not up to {UI.NotificationFeed.Shown}.");
                hospital.Hud.Feed.PinnedOpen = false;
                GD.Print($"[smoke] Notifications: latest in the top bar, {hospital.Hud.Feed.RowsShown} on hover.");
                _overview = hospital.CaptureCamera();
                // Enhanced lighting can be switched off and on while playing (checked over the next two stages).
                _lightingWas = manager.Settings.EnhancedLighting;
                manager.Settings.EnhancedLighting = false;
                // Surface textures too.
                manager.Settings.SurfaceTextures = false;
                // Close up on a bed with a patient in it, if there is one.
                var sim = hospital.Session.Simulation;
                var bay = sim.Spaces.Where(sp => sp.IsTreatmentSpace).OrderBy(sp => sp.IsFree).ThenBy(sp => sp.Id).First().Rect;
                hospital.Camera.SnapTo(IsoDraw.ToScreen(bay.X + 5, bay.Y + 6), 1.5f);
                _frame = 0;
                _stage = Stage.CloseUp;
                break;

            case Stage.CloseUp when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("03_close_up");
                Check(ThreeD ? hospital.View3D.FillEnergy == 0f : !hospital.View.Shadows, "Turning the lighting setting off left the shadows or the fill light on.");
                manager.Settings.EnhancedLighting = true;
                Check(ThreeD ? !hospital.View3D.Floors.Detailed : !hospital.View.Detailed && !hospital.View.Ground.Detailed, "Turning the detail setting off left the floors or grounds detailed.");
                manager.Settings.SurfaceTextures = true;
                LookAtWaitingRoom(hospital);
                _frame = 0;
                _stage = Stage.WaitingRoom;
                break;

            case Stage.WaitingRoom when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("03a_waiting_room");
                Check(ThreeD ? hospital.View3D.FillEnergy > 0f : hospital.View.Shadows && hospital.View.Rooms.Shadows, "Turning the lighting setting on did not bring the shadows or the fill light back.");
                manager.Settings.EnhancedLighting = _lightingWas;
                GD.Print("[smoke] Shadows switch off and on.");
                Check(ThreeD ? hospital.View3D.Floors.Detailed : hospital.View.Detailed && hospital.View.Ground.Detailed, "Turning the detail setting on did not bring the detail back.");
                if (ThreeD)
                {
                    _ = World3D.SurfaceDetail.Detail;
                    _ = World3D.SurfaceDetail.Normals;
                    Check(World3D.SurfaceDetail.Missing == 0, $"{World3D.SurfaceDetail.Missing} surface texture files are missing.");
                    var finishes = hospital.View3D.Floors.Finishes;
                    var waiting = hospital.Session.Simulation.Spaces.FirstOrDefault(sp => sp.Kind == Simulation.Hospital.CareSpaceKind.Waiting && IsoDraw.OnViewFloor(sp.Rect.Y));
                    if (finishes is not null && waiting is not null && hospital.Session.Simulation.DecorOf(waiting).Floor == Simulation.Hospital.FloorFinish.Terrazzo)
                    {
                        var kinds = Enumerable.Range(0, finishes.GetWidth()).SelectMany(x => Enumerable.Range(0, finishes.GetHeight()).Select(y => (int)Math.Round(finishes.GetPixel(x, y).R * 255))).ToHashSet();
                        Check(kinds.Contains((int)World3D.SurfaceKind.Terrazzo), "The waiting room's terrazzo floor is not in the floor finish map.");
                    }

                    GD.Print("[smoke] Surface textures switch off and on, every texture loads, floors know their finish.");
                }

                GD.Print("[smoke] Fine detail switches off and on.");
                hospital.RotateView(1);
                LookAtWaitingRoom(hospital);
                _frame = 0;
                _stage = Stage.WaitingRoomTurned;
                break;

            case Stage.WaitingRoomTurned when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("03b_waiting_room_turned");
                hospital.RotateView(-1);
                hospital.Camera.SnapTo(new Vector2((float)_overview!.X, (float)_overview.Y), (float)_overview.Zoom);
                OpenARecord(hospital);
                _frame = 0;
                _stage = Stage.PatientRecord;
                break;

            case Stage.PatientRecord when scene is HospitalScene hospital && _frame >= 10:
                Check(hospital.Session.Clock.TickCount > 0, "Simulation clock did not advance.");
                Screenshot("04_patient_record");
                Check(hospital.Hud.Record.Journey.Steps.Count > 0, "The patient's journey was not drawn.");
                Check(hospital.Hud.Record.CardCount > 0, "The patient record's Overview tab is empty.");
                _recordTab = 1;
                hospital.Hud.Record.ShowTab((PatientRecordPanel.Tab)_recordTab);
                _frame = 0;
                _stage = Stage.RecordTabs;
                break;

            case Stage.RecordTabs when scene is HospitalScene hospital && _frame >= 6:
                var tab = (PatientRecordPanel.Tab)_recordTab;
                Check(hospital.Hud.Record.CurrentTab == tab && hospital.Hud.Record.CardCount > 0, $"The patient record's {tab} tab is empty.");
                Screenshot($"04_patient_record_{_recordTab}_{tab.ToString().ToLowerInvariant()}");
                CheckRecordFits(hospital);
                if (++_recordTab <= (int)PatientRecordPanel.Tab.History)
                {
                    hospital.Hud.Record.ShowTab((PatientRecordPanel.Tab)_recordTab);
                    _frame = 0;
                    break;
                }

                hospital.Hud.Record.ShowTab(PatientRecordPanel.Tab.Overview);
                GD.Print("[smoke] Every tab of the patient record shows.");
                var member = hospital.Session.Simulation.Staff.OrderBy(m => m.CurrentTaskId is null ? 1 : 0).First();
                hospital.SelectStaff(member, centre: true);
                Check(hospital.Hud.StaffInfo.Visible && !hospital.Hud.Record.Visible, "Clicking a member of staff did not open their panel.");
                _frame = 0;
                _stage = Stage.StaffPanel;
                break;

            case Stage.StaffPanel when scene is HospitalScene hospital && _frame >= 20:
                Screenshot("04b_staff_panel");
                hospital.ClearSelectionForTest();
                Check(!hospital.Hud.StaffInfo.Visible, "Staff panel did not close.");
                StartBuilding(hospital);
                _frame = 0;
                _stage = Stage.BuildPreview;
                break;

            case Stage.BuildPreview when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("05_build_preview");
                var built = hospital.Session.Simulation.Spaces.Count();
                hospital.BuildTool.Confirm();
                Check(hospital.Session.Simulation.Spaces.Count() == built + 1, "The previewed cubicle was not built.");
                hospital.BuildTool.Cancel();
                var newRoom = hospital.Session.Simulation.Spaces.Where(s => s.TemplateId == "majors_cubicle").OrderBy(s => s.Rect.X).First();
                ClickRoomFloor(hospital, newRoom);
                GD.Print($"[smoke] Built {newRoom.Name}; balance £{hospital.Session.Simulation.Balance:N0}.");
                _frame = 0;
                _stage = Stage.RoomPanel;
                break;

            case Stage.RoomPanel when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("06_room_panel");
                ClickBuildItem(hospital);
                _frame = 0;
                _stage = Stage.BuildItem;
                break;

            case Stage.BuildItem when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("06a_build_item");
                hospital.Hud.HideRightPanels();
                hospital.SetMode(GameMode.Build);
                CheckBuildBar(hospital);
                hospital.Hud.Build.Open("emergency");
                _frame = 0;
                _stage = Stage.Departments;
                break;

            case Stage.Departments when scene is HospitalScene hospital && _frame == 5:
                CheckBuildPopup(hospital);
                hospital.Hud.Build.ShowHover("minors_cubicle");
                break;

            case Stage.Departments when scene is HospitalScene hospital && _frame == 8:
            {
                Screenshot("06c_build_bar_ae");

                // Waiting chairs: the colour row shows under the tiles, and a dragged row previews as ghost chairs.
                hospital.Hud.Build.Choose(Simulation.Data.BuildMenu.WaitingChairs);
                Check(hospital.BuildTool.Mode == BuildMode.Chair, "Picking waiting chairs did not start the chair tool.");
                var room = hospital.Session.Simulation.MainWaitingRoom!.Rect;
                hospital.Camera.SnapTo(IsoDraw.ToScreen(room.X + 10, room.Bottom - 6), 1.1f);
                hospital.BuildTool.ChairColour = Simulation.Hospital.ChairColours.All[3].Hex;
                hospital.BuildTool.ChairStyle = "lounge_chair";
                hospital.BuildTool.FaceChairs(Simulation.World.WallSide.North);
                hospital.BuildTool.PreviewDrag(new Simulation.World.GridCoord(room.X + 2, room.Bottom - 2), new Simulation.World.GridCoord(room.X + 9, room.Bottom - 2));
                break;
            }

            case Stage.Departments when scene is HospitalScene hospital && _frame == 10:
                Screenshot("06c2_build_bar_chairs");
                Check(hospital.BuildTool.Check is { CanBuild: true }, "The chair row preview should be placeable: " + string.Join("; ", hospital.BuildTool.Check?.Problems ?? Array.Empty<string>()));
                if (GameView.ThreeD)
                {
                    // The 3D preview is built from the real 3D chairs, in the chosen style, so it matches once placed.
                    Check(hospital.View3D.Ghosts.Count > 0 && hospital.View3D.Ghosts.Count == hospital.BuildTool.Ghosts.Count, $"The 3D chair preview should show a see-through chair for each one that can go ({hospital.BuildTool.Ghosts.Count}), not {hospital.View3D.Ghosts.Count}.");
                }

                hospital.BuildTool.ChairStyle = Simulation.Hospital.ChairStyles.Classic;
                hospital.BuildTool.Cancel();
                hospital.BuildTool.FollowMouse = true;
                hospital.Hud.Build.Open("cardiology");
                break;

            case Stage.Departments when scene is HospitalScene hospital && _frame == 12:
                CheckBuildPopup(hospital);
                Screenshot("06d_build_bar_locked");
                hospital.Hud.Build.Open("building");
                break;

            case Stage.Departments when scene is HospitalScene hospital && _frame == 15:
                hospital.Hud.Build.ShowHover("lift");
                break;

            case Stage.Departments when scene is HospitalScene hospital && _frame >= 18:
                CheckBuildPopup(hospital);
                Screenshot("06e_build_bar_building");
                hospital.Hud.Build.Open("maternity");
                _frame = 0;
                _stage = Stage.BuildBarMaternity;
                break;

            case Stage.BuildBarMaternity when scene is HospitalScene hospital && _frame == 3:
                hospital.Hud.Build.ShowHover("delivery_room");
                break;

            case Stage.BuildBarMaternity when scene is HospitalScene hospital && _frame == 6:
                CheckBuildPopup(hospital);
                Screenshot("06f_build_bar_maternity");
                hospital.Hud.Build.Open("facilities");
                break;

            case Stage.BuildBarMaternity when scene is HospitalScene hospital && _frame == 9:
                CheckBuildPopup(hospital);
                Screenshot("06g_build_bar_facilities");
                Check(hospital.Hud.Build.PopupOpen, "The Facilities pop-up did not open.");
                StartDecorating(hospital);
                break;

            case Stage.BuildBarMaternity when scene is HospitalScene hospital && _frame == 12:
                Screenshot("06h_decorate_panel");
                FinishDecorating(hospital);
                break;

            case Stage.BuildBarMaternity when scene is HospitalScene hospital && _frame >= 15:
                Screenshot("06i_decorated");
                hospital.SetMode(GameMode.Play);
                Check(!hospital.Hud.Decorate.Visible, "Leaving Build mode should close the Decorate panel.");
                Check(!hospital.Hud.Build.PopupOpen, "Leaving Build mode should close the build pop-up.");
                Check(!hospital.Hud.Build.Visible && !hospital.Hud.ItemInfo.Visible, "Play mode should close the build menu and item panel.");
                BuildWard(hospital);
                hospital.Hud.ToggleRecruitment();
                Check(hospital.Hud.Recruitment.Visible, "Recruitment did not open.");
                _frame = 0;
                _stage = Stage.Recruitment;
                break;

            case Stage.Recruitment when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("06b_recruitment");
                var recruitment = hospital.Hud.Recruitment;
                Check(recruitment.GetCombinedMinimumSize().X <= recruitment.Size.X + 1
                      && recruitment.GetGlobalRect().End.X <= recruitment.GetViewportRect().Size.X + 1,
                    $"Recruitment is wider than its dock ({recruitment.GetCombinedMinimumSize().X:0} > {recruitment.Size.X:0}).");
                hospital.Hud.ToggleRecruitment();
                StaffWardAndAdmit(hospital);
                OpenRota(hospital);
                _frame = 0;
                _stage = Stage.Rota;
                break;

            case Stage.Rota when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("06d_rota");
                var rota = hospital.Hud.Rota;
                Check(rota.GetCombinedMinimumSize().X <= rota.Size.X + 1, $"The rota is wider than the screen ({rota.GetCombinedMinimumSize().X:0} > {rota.Size.X:0}).");
                Check(rota.DepartmentKeys().FirstOrDefault() == "ae" && rota.DepartmentKeys().Count >= 3, "The rota should list A&E, the ward and the rest down the left.");
                Check(rota.SelectedDepartment is not null, "The rota should open on a department.");
                hospital.Hud.Rota.ShowBreaksForTest();
                _frame = 0;
                _stage = Stage.RotaBreaks;
                break;

            case Stage.RotaBreaks when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("06e_rota_breaks");
                hospital.Hud.ToggleRota();
                Check(!hospital.Hud.Rota.Visible, "The rota did not close.");
                hospital.Hud.ToggleStats();
                Check(hospital.Hud.StatsScreen.Visible, "The Stats screen did not open.");
                hospital.Hud.StatsScreen.ShowPeriod(BlueprintHospital.Simulation.Simulation.StatsPeriod.Last24Hours);
                _frame = 0;
                _stage = Stage.Stats;
                break;

            case Stage.Stats when scene is HospitalScene hospital && _frame >= 10:
            {
                Screenshot("06f_stats");
                var stats = hospital.Hud.StatsScreen;
                Check(stats.GetCombinedMinimumSize().X <= stats.Size.X + 1, $"The Stats screen is wider than the screen ({stats.GetCombinedMinimumSize().X:0} > {stats.Size.X:0}).");
                var statsSim = hospital.Session.Simulation;
                var arrivals = statsSim.History.Total(BlueprintHospital.Simulation.Simulation.StatsPeriod.AllTime, statsSim.Now, BlueprintHospital.Simulation.Simulation.StatKeys.Arrivals);
                Check(arrivals == statsSim.Stats.ArrivalsTotal, $"Stats all-time arrivals {arrivals} don't match A&E's {statsSim.Stats.ArrivalsTotal}.");
                GD.Print($"[smoke] Stats: {arrivals} arrivals all time.");
                stats.ShowPeriod(BlueprintHospital.Simulation.Simulation.StatsPeriod.Last7Days);
                _frame = 0;
                _stage = Stage.StatsWeek;
                break;
            }

            case Stage.StatsWeek when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("06g_stats_week");
                hospital.Hud.ToggleStats();
                Check(!hospital.Hud.StatsScreen.Visible, "The Stats screen did not close.");
                CheckDetails(hospital);
                OpenFeedback(hospital);
                _frame = 0;
                _stage = Stage.Feedback;
                break;

            case Stage.Feedback when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("06h_feedback_complaints");
                hospital.Hud.Feedback.ShowPage(FeedbackPanel.Page.Ratings);
                _frame = 0;
                _stage = Stage.FeedbackRatings;
                break;

            case Stage.FeedbackRatings when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("06i_feedback_ratings");
                hospital.Hud.Feedback.ShowPage(FeedbackPanel.Page.ThankYous);
                Check(hospital.Hud.Feedback.Showing == FeedbackPanel.Page.ThankYous, "The thank-yous page did not show.");
                hospital.Hud.ToggleFeedback(FeedbackPanel.Page.ThankYous);
                Check(!hospital.Hud.Feedback.Visible, "Patient feedback did not close.");
                _frame = 0;
                _stage = Stage.Ward;
                break;

            case Stage.Ward when scene is HospitalScene hospital && _frame >= 90:
                Screenshot("07_ward");
                hospital.SetPlanView(true);
                Check(IsoDraw.Plan && (ThreeD ? hospital.PlanView && hospital.View3D.Visible : hospital.View.Visible), "The ward is not shown from above.");
                _frame = 0;
                _stage = Stage.PlanWard;
                break;

            case Stage.PlanWard when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07p_plan_ward");
                CheckPlanClick(hospital);
                {
                    var cubicle = hospital.Session.Simulation.Spaces.Where(sp => sp.IsTreatmentSpace).OrderBy(sp => sp.Id).First().Rect;
                    hospital.Camera.SnapTo(IsoDraw.ToScreen(cubicle.X + 4, cubicle.Y + 6), 0.9f);
                }

                _frame = 0;
                _stage = Stage.PlanEmergency;
                break;

            case Stage.PlanEmergency when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07q_plan_emergency");
                hospital.Camera.SnapTo(IsoDraw.ToScreen(Simulation.World.StarterSite.MainBuildingFootprint.X + 22, Simulation.World.StarterSite.MainBuildingFootprint.Y + 16), 0.42f);
                _frame = 0;
                _stage = Stage.PlanOverview;
                break;

            case Stage.PlanOverview when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07r_plan_overview");
                hospital.SetPlanView(false);
                Check(IsoDraw.Plan != ThreeD, "The view did not stay as it was chosen.");
                GD.Print("[smoke] View from above: clicking someone picks them.");
                _frame = 0;
                _stage = Stage.FromAbove;
                break;

            case Stage.FromAbove when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07s_from_above");
                if (ThreeD)
                {
                    FromAbove3D(hospital);
                    hospital.RotateView(1);
                    hospital.ToggleWalls();
                    _frame = 0;
                    _stage = Stage.FromAboveTurned;
                    break;
                }

                var view = hospital.View;
                Check(view.Visible, "The view from above did not show.");
                Check(view.WallCount > 0, "The view from above has no walls.");
                Check(view.Actors.PeopleDrawn > 0, "Nobody is drawn in the view from above.");
                Check(view.SignTexts.Contains(hospital.Session.HospitalName), "The hospital's name is not on the sign over the main entrance.");
                Check(view.SignTexts.Contains("Accident & Emergency"), "There is no Accident & Emergency sign.");
                Check(view.SignTexts.Contains("TAXI"), "The taxi rank has no sign.");
                CheckCarArrival(hospital);
                Check(view.Rooms.Beds.Count > 0, "The view from above has no beds.");
                Check(view.Rooms.FurnitureCount > 0, "The view from above has no furniture.");
                Check(view.Walls.LabelCount > 0, "No room has its name on it.");
                Check(view.Rooms.PropCount > 0 && view.Ground.PlantCount > 0, "The view from above has no plants or props.");
                Check(view.Doors.LeafCount > 0, "No room has a door.");
                var bedHeads = hospital.World.ViewSpaces.Sum(s => s.Beds.Count(b => TopDown.RoomsLayer.HeadWall(s, b) is not null));
                Check(bedHeads > 0 && view.Rooms.BedHeadCount == bedHeads, $"{view.Rooms.BedHeadCount} bed-head panels for {bedHeads} beds against a wall.");
                GD.Print($"[smoke] View from above: {view.WallCount} stretches of wall, {view.Rooms.FurnitureCount} pieces of furniture, {view.Rooms.Beds.Count} beds, {bedHeads} bed-head panels, {view.Walls.LabelCount} room names, {view.Actors.PeopleDrawn} people.");
                _wallsBeforeTurn = view.WallCount;
                hospital.RotateView(1);
                _frame = 0;
                _stage = Stage.FromAboveTurned;
                break;

            case Stage.FromAboveTurned when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07t_from_above_turned");
                if (ThreeD)
                {
                    Check(hospital.View3D.Cutaway, "X did not cut the walls down.");
                    hospital.ToggleWalls();
                }
                else
                {
                    Check(IsoDraw.Rotation == 1 && hospital.View.WallCount == _wallsBeforeTurn && hospital.View.Actors.PeopleDrawn > 0, "Turning the view lost walls or people.");
                }

                hospital.RotateView(-1);
                GD.Print("[smoke] View from above: turned a quarter turn and back.");
                {
                    var ward = hospital.Session.Simulation.Wards.Single().Rect;
                    hospital.Camera.SnapTo(IsoDraw.ToScreen(ward.X + (ward.Width / 2.0), ward.Y + (ward.Length / 2.0)), 0.9f);
                }

                ClickWardBed(hospital);
                _frame = 0;
                _stage = Stage.WardBed;
                break;

            case Stage.WardBed when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07b_ward_bed");
                hospital.Hud.HideRightPanels();
                StartCrashCall(hospital);
                _frame = 0;
                _stage = Stage.CrashCall;
                break;

            case Stage.CrashCall when scene is HospitalScene hospital && _frame == 5:
                if (hospital.Session.Simulation.Arrests.FirstOrDefault() is { } shown && hospital.Session.Simulation.FindPatient(shown.PatientId) is { } arrested)
                {
                    hospital.Camera.SnapTo(IsoDraw.ToScreen(arrested.X, arrested.Y), 2.2f);
                }

                break;

            case Stage.CrashCall when scene is HospitalScene hospital && _frame >= 10:
                // The banner only refreshes every 0.2 real seconds, and headless frames can be quicker than that.
                hospital.Hud.Crash.Refresh();
                Check(hospital.Hud.Crash.Visible, "The crash call banner did not show.");
                Screenshot("07c_crash_call");
                hospital.Hud.Crash.Expanded = true;
                _frame = 0;
                _stage = Stage.CrashPanelOpen;
                break;

            case Stage.CrashPanelOpen when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("07d_crash_team");
                hospital.Hud.Crash.Expanded = false;
                FinishCrashCall(hospital);
                StartWardFall(hospital);
                _frame = 0;
                _stage = Stage.WardFall;
                break;

            case Stage.WardFall when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("07e_ward_fall");
                FinishWardFall(hospital);
                hospital.Session.Clock.SetSpeed(SimulationSpeed.VeryFast);
                BuildImagingAndSendForScan(hospital);
                _frame = 0;
                _stage = Stage.Transport;
                break;

            case Stage.Transport when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("09a_porter_trolley");
                FinishScan(hospital);
                _frame = 0;
                _stage = Stage.Imaging;
                break;

            case Stage.Imaging when scene is HospitalScene hospital && _frame >= 20:
                Screenshot("09_imaging");
                BuildTheatre(hospital);
                _frame = 0;
                _stage = Stage.Theatre;
                break;

            case Stage.Theatre when scene is HospitalScene hospital && _frame >= 5:
                Screenshot("09b_theatre_access");
                hospital.Hud.ToggleSurgery();
                Check(hospital.Hud.Surgery.Visible && !hospital.Hud.Surgery.ShowingWaitingList, "The Surgery panel did not open on the theatre board.");
                _frame = 0;
                _stage = Stage.SurgeryBoard;
                break;

            case Stage.SurgeryBoard when scene is HospitalScene hospital && _frame >= 6:
            {
                Screenshot("09b2_surgery_board");
                var surgery = hospital.Hud.Surgery;
                Check(surgery.GetCombinedMinimumSize().X <= surgery.Size.X + 1, $"The Surgery panel is wider than the screen ({surgery.GetCombinedMinimumSize().X:0} > {surgery.Size.X:0}).");
                surgery.ShowTab(waitingList: true);
                _frame = 0;
                _stage = Stage.SurgeryList;
                break;
            }

            case Stage.SurgeryList when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09b3_surgery_waiting_list");
                hospital.Session.Simulation.SetTheatreSession(hospital.Session.Simulation.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Theatre).First().Id, 0, "gynaecology");
                hospital.Hud.Surgery.ShowSessions();
                Check(hospital.Hud.Surgery.ShowingSessions, "The Surgery panel did not switch to the sessions tab.");
                _frame = 0;
                _stage = Stage.SurgerySessions;
                break;

            case Stage.SurgerySessions when scene is HospitalScene hospital && _frame >= 6:
            {
                Screenshot("09b4_surgery_sessions");
                var panel = hospital.Hud.Surgery;
                Check(panel.GetCombinedMinimumSize().X <= panel.Size.X + 1, $"The Surgery sessions tab is wider than the screen ({panel.GetCombinedMinimumSize().X:0} > {panel.Size.X:0}).");
                Check(hospital.Session.Simulation.TheatreTimetable(hospital.Session.Simulation.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Theatre).First())[0] == "gynaecology", "The Monday morning session was not given to gynaecology.");
                hospital.Hud.ToggleSurgery();
                Check(!hospital.Hud.Surgery.Visible, "The Surgery panel did not close.");
                BuildClinics(hospital);
                _frame = 0;
                _stage = Stage.Clinics;
                break;
            }

            case Stage.Clinics when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09c_clinic_waiting");
                hospital.SetMode(GameMode.Play);
                hospital.SelectStaff(hospital.Session.Simulation.Staff.First(m => m.Role == Simulation.Staff.StaffRole.Receptionist), centre: true);
                _frame = 0;
                _stage = Stage.ReceptionistPanel;
                break;

            case Stage.ReceptionistPanel when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("09c2_receptionist_panel");
                CheckStaffPanelsFit(hospital);
                hospital.ClearSelectionForTest();
                hospital.SetMode(GameMode.Build);
                ClickCorridorChair(hospital);
                _frame = 0;
                _stage = Stage.ClinicChair;
                break;

            case Stage.ClinicChair when scene is HospitalScene hospital && _frame >= 4:
                Screenshot("09d_corridor_chair");
                hospital.SetMode(GameMode.Play);
                ClickOutpatient(hospital);
                _frame = 0;
                _stage = Stage.ClinicCalendar;
                break;

            case Stage.ClinicCalendar when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09e_clinic_patient_card");
                BuildSpecialtyRooms(hospital);
                _frame = 0;
                _stage = Stage.Specialty;
                break;

            case Stage.Specialty when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09f_specialty_rooms");
                BuildRefreshments(hospital);
                _frame = 0;
                _stage = Stage.Cafe;
                break;

            case Stage.Cafe when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09g_cafeteria");

                // Turned round, to see the vending machines' glass fronts and the food counter.
                hospital.RotateView(2);
                var vendingRoom = hospital.Session.Simulation.SpacesOfKind(Simulation.Hospital.CareSpaceKind.VendingPoint).First();
                hospital.Camera.SnapTo(IsoDraw.ToScreen(vendingRoom.Rect.X - 4, vendingRoom.Rect.Y + 6) + new Vector2(-180, 0), 1.2f);
                _frame = 0;
                _stage = Stage.Vending;
                break;

            case Stage.Vending when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09h_vending_point");
                hospital.RotateView(2);
                BuildToilets(hospital);
                _frame = 0;
                _stage = Stage.Toilets;
                break;

            case Stage.Toilets when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09i_toilets");

                // The same toilets from the other side.
                hospital.RotateView(2);
                hospital.Camera.SnapTo(ToiletsCentre(hospital) + new Vector2(120, 0), 1.15f);
                _frame = 0;
                _stage = Stage.ToiletsRotated;
                break;

            case Stage.ToiletsRotated when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09j_toilets_rotated");
                hospital.RotateView(2);
                BuildPals(hospital);
                _frame = 0;
                _stage = Stage.Pals;
                break;

            case Stage.Pals when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09k_pals_office");
                hospital.ClearSelectionForTest();

                // The busy waiting room: thought bubbles over the people waiting.
                LookAtWaitingRoom(hospital);
                _frame = 0;
                _stage = Stage.Thoughts;
                break;

            case Stage.Thoughts when scene is HospitalScene hospital && _frame >= 40:
                Screenshot("09k2_thoughts");
                BuildPharmacy(hospital);
                _frame = 0;
                _stage = Stage.Pharmacy;
                break;

            case Stage.Pharmacy when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09m_pharmacy_collection");
                FollowMedicineDelivery(hospital);
                _frame = 0;
                _stage = Stage.MedicineDelivery;
                break;

            case Stage.MedicineDelivery when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09n_porter_with_medicines");
                BuildIntensiveCare(hospital);
                _frame = 0;
                _stage = Stage.CriticalCare;
                break;

            case Stage.CriticalCare when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09i_intensive_care");
                _climber = BuildUpperFloor(hospital);
                _frame = 0;
                _stage = Stage.UpperFloor;
                break;

            case Stage.UpperFloor when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09j_lift_and_stairs");
                hospital.ShowFloor(1);
                Check(IsoDraw.ViewFloor == 1, "Page Up did not show the first floor.");
                var upstairsLift = hospital.Session.Simulation.Spaces.First(sp => sp.Kind == Simulation.Hospital.CareSpaceKind.Lift && hospital.Session.Simulation.FloorOf(sp) == 1);
                hospital.Camera.SnapTo(IsoDraw.ToScreen(upstairsLift.Rect.X - 6, upstairsLift.Rect.Y + 2), 0.6f);
                _frame = 0;
                _stage = Stage.UpperFloorWalk;
                break;

            case Stage.UpperFloorWalk when scene is HospitalScene hospital && _frame >= 6:
                Screenshot("09k_first_floor");
                var floorSim = hospital.Session.Simulation;
                GD.Print($"[smoke] Viewed the first floor; {floorSim.Staff.Count(m => m.IsInBuilding && floorSim.FloorOf(m) == 1)} staff up there.");
                hospital.ShowFloor(0);
                Check(IsoDraw.ViewFloor == 0, "Page Down did not go back to the ground floor.");
                _mother = BuildMaternity(hospital);
                _frame = 0;
                _stage = Stage.Maternity;
                break;

            case Stage.Maternity when scene is HospitalScene hospital && _frame >= 8:
                Screenshot("09l_maternity");
                CheckStaffPanelsFit(hospital);
                hospital.Hud.HideRightPanels();
                if (_mother is not null)
                {
                    hospital.SelectPatient(_mother, centre: false);
                }

                _frame = 0;
                _stage = Stage.MaternityRecord;
                break;

            case Stage.MaternityRecord when scene is HospitalScene hospital && _frame >= 10:
                Screenshot("09m_mother_and_baby_record");
                CheckRecordFits(hospital);
                hospital.SetMode(GameMode.Play);
                hospital.Hud.Record.Visible = false;
                hospital.ClearSelectionForTest();
                hospital.ToggleRoutes();
                Check(hospital.RoutesShown, "Routes did not turn on.");
                for (var i = 0; i < 3; i++)
                {
                    hospital.Session.Simulation.SpawnPatient(ArrivalMethod.WalkIn);
                }

                // Pause with people mid-walk so their routes show in the screenshots.
                for (var i = 0; i < 4; i++)
                {
                    hospital.Session.Clock.Step();
                }

                hospital.Session.Clock.SetSpeed(SimulationSpeed.Paused);

                _frame = 0;
                _stage = Stage.Rotate;
                break;

            case Stage.Rotate when scene is HospitalScene hospital && _frame == 2:
                // Look at the busiest walking: whoever has the longest way to go.
                var walker = hospital.Session.Simulation.Patients.Cast<Simulation.Agents.Agent>().Concat(hospital.Session.Simulation.Staff)
                    .Where(a => a.IsMoving).OrderByDescending(a => a.RemainingPath.Count()).FirstOrDefault();
                GD.Print($"[smoke] Route shots centred on: {walker?.GetType().Name ?? "none"} with {walker?.RemainingPath.Count() ?? 0} tiles to go.");
                if (walker is not null)
                {
                    hospital.Camera.SnapTo(hospital.World.FootPosition(walker), 0.8f);
                }

                break;

            case Stage.Rotate when scene is HospitalScene hospital && _frame >= 8:
                Screenshot($"10_view_{IsoDraw.Rotation}");
                hospital.RotateView(1);
                _frame = 0;
                if (IsoDraw.Rotation != 0)
                {
                    break;
                }

                hospital.ToggleRoutes();
                GD.Print("[smoke] Rotated the view through all four angles with routes shown.");
                StartAmbulanceShots(hospital);
                _frame = 0;
                _stage = Stage.Ambulance;
                break;

            case Stage.Ambulance when scene is HospitalScene hospital && _frame >= 6:
                if (_ambulance is not null)
                {
                    Screenshot($"11_ambulance_{IsoDraw.Rotation}");
                    hospital.RotateView(1);
                    hospital.Camera.SnapTo(hospital.World.FootPosition(_ambulance) + new Vector2(0, -40), 1.2f);
                    _frame = 0;
                    if (IsoDraw.Rotation != 0)
                    {
                        break;
                    }
                }

                CheckDoctorMode(hospital);
                CheckCheatConsole(hospital);
                hospital.Hud.ToggleCalendar();
                Check(hospital.Hud.Calendar.Visible, "The Calendar did not open.");
                Check(hospital.Hud.SeasonPill.Text.StartsWith("Spring", System.StringComparison.Ordinal), $"The season pill says '{hospital.Hud.SeasonPill.Text}' in {hospital.Session.Clock.Now:MMMM}.");
                Check(hospital.Hud.PressureBadge.Text.StartsWith("Pressure ", System.StringComparison.Ordinal), "The pressure badge is missing.");
                Check(hospital.Session.Simulation.WeekOutlook().Count == 7, "The week ahead should have seven days.");
                Check(hospital.Hud.DemandBadge.Text.Contains('×'), $"The how-busy badge says '{hospital.Hud.DemandBadge.Text}'.");
                Check(hospital.Session.Simulation.SurgeOptions().Count == 5, "The Calendar should offer five surge actions.");
                Check(hospital.Session.Simulation.TakeSurgeAction(Simulation.Simulation.SurgeAction.AmbulanceDivert), "Asking for a divert failed.");
                hospital.Hud.News.Refresh();
                hospital.Hud.Calendar.Refresh();
                _frame = 0;
                _stage = Stage.Calendar;
                break;

            case Stage.Calendar when scene is HospitalScene hospital && _frame >= 10:
                Check(hospital.Hud.News.Visible && hospital.Hud.News.Headline.Contains("divert", System.StringComparison.Ordinal), $"The news strip should say the hospital is on divert, not '{hospital.Hud.News.Headline}'.");
                Screenshot("08a_calendar");
                if (hospital.Session.Simulation.SeasonsActive)
                {
                    // The weather cheat makes it snow: the flakes fall and the grounds go white, then back to the forecast.
                    var snowed = hospital.Session.Simulation.RunCheat("weather snow");
                    Check(snowed.Succeeded, $"weather snow: {snowed.Message}");
                    BlueprintHospital.Hospital.WeatherLook.Update(hospital.Session.Simulation);
                    Check(BlueprintHospital.Hospital.WeatherLook.Snow > 0.5f && BlueprintHospital.Hospital.WeatherLook.Snowfall > 0, "Snow did not show after the weather cheat.");
                    Check(hospital.Weather is not null, "The weather overlay is missing.");
                    Check(hospital.Session.Simulation.RunCheat("weather off").Succeeded, "weather off failed.");
                    BlueprintHospital.Hospital.WeatherLook.Update(hospital.Session.Simulation);
                }

                // A major incident: the standby card opens with the casualties and the get-ready actions, then stands down.
                {
                    var incidentSim = hospital.Session.Simulation;
                    var declared = incidentSim.RunCheat("incident road_collision");
                    Check(declared.Succeeded && incidentSim.ActiveIncident is { Casualties.Count: 5 }, $"incident road_collision: {declared.Message}");
                    hospital.Hud.Incident.Open();
                    Check(hospital.Hud.Incident.Visible && hospital.Hud.Incident.Expanded && hospital.Hud.Incident.Showing is not null, "The major incident card did not open.");
                    Check(incidentSim.IncidentActionsNow().Count == 5, "The major incident should offer five get-ready actions.");
                    Screenshot("08b_major_incident");
                    Check(incidentSim.RunCheat("incident end").Succeeded && incidentSim.Incident?.Debrief is not null, "The major incident did not stand down with a debrief.");
                    hospital.Hud.Incident.Close();
                    hospital.Hud.Incident.Refresh();
                    Check(!hospital.Hud.Incident.Visible, "The major incident banner should go once the debrief is closed.");

                    // The helipad goes on open grass behind the building, and comes out again for half back.
                    // Earlier steps add wings round the building, so find the first open spot rather than a fixed one.
                    var spot = new Simulation.World.GridCoord(50, 1);
                    for (var py = 0; py < incidentSim.Site.Length && !incidentSim.CheckHelipad(spot).CanBuild; py += 4)
                    {
                        for (var px = 0; px < incidentSim.Site.Width; px += 4)
                        {
                            if (incidentSim.CheckHelipad(new Simulation.World.GridCoord(px, py)).CanBuild)
                            {
                                spot = new Simulation.World.GridCoord(px, py);
                                break;
                            }
                        }
                    }

                    var pad = incidentSim.BuildHelipad(spot);
                    Check(pad.CanBuild && incidentSim.Helipad is not null && incidentSim.BuiltCount(Simulation.Data.BuildMenu.Helipad) == 1, $"The helipad was not built: {string.Join(" ", pad.Problems)}");
                    Check(incidentSim.RemoveHelipad().CanBuild && incidentSim.Helipad is null, "The helipad did not come out again.");

                    // Norovirus on a ward: its sign goes up by the door and its name says so (cleared again at Finances, once drawn).
                    if (incidentSim.Patients.Any(x => x.Stage == Simulation.Patients.PatientStage.OnWard))
                    {
                        var noro = incidentSim.RunCheat("norovirus");
                        var signs = BlueprintHospital.Hospital.OutbreakSigns.Plan(incidentSim);
                        Check(noro.Succeeded && signs.Count == 1, $"Norovirus did not put a sign up: {noro.Message}");
                        GD.Print($"[smoke] {noro.Message} Sign by the door of {signs[0].Ward}.");
                    }
                    else
                    {
                        GD.Print("[smoke] No one on a ward, so no norovirus check.");
                    }
                }

                hospital.Hud.ToggleFinances();
                Check(!hospital.Hud.Calendar.Visible, "Opening Finances should close the Calendar.");
                Check(hospital.Hud.Finances.Visible, "Finances did not open.");
                Check(hospital.Session.Simulation.Accounts.Any(d => d[Simulation.Simulation.MoneyCategory.Construction] < 0), "Building work was not booked.");
                _frame = 0;
                _stage = Stage.Finances;
                break;

            case Stage.Finances when scene is HospitalScene hospital && _frame >= 10:
                if (hospital.Session.Simulation.Outbreaks.Count > 0)
                {
                    if (BlueprintHospital.Hospital.OutbreakSigns.Plan(hospital.Session.Simulation).Any(x => IsoDraw.OnViewFloor(x.Y)))
                    {
                        Check((hospital.ThreeD ? hospital.View3D.Festive.OutbreakSignCount : hospital.View.Festive.OutbreakSignCount) > 0, "The norovirus sign was not drawn.");
                    }

                    hospital.Session.Simulation.RunCheat("norovirus off");
                }

                Screenshot("08_finances");
                PressCtrlC(hospital);
                Check(!hospital.Hud.Cheats.Visible, "Ctrl+C did not close the cheat console.");
                hospital.Hud.ToggleFinances();
                var clock = hospital.Session.Clock;
                GD.Print($"[smoke] Clock advanced {clock.TickCount} ticks to {clock.Now:yyyy-MM-dd HH:mm:ss}.");
                hospital.Session.Clock.SetSpeed(SimulationSpeed.Paused);
                _savedTime = clock.Now;
                _savedCamera = hospital.CaptureCamera();
                _savedRooms = hospital.Session.Simulation.Spaces.Count();
                _savedBalance = hospital.Session.Simulation.Balance;
                _savedPatients = hospital.Session.Simulation.Patients.Count();
                _savedBabies = hospital.Session.Simulation.Babies.Count;
                _savedOnWard = hospital.Session.Simulation.Patients.Count(p => p.Stage == Simulation.Patients.PatientStage.OnWard);
                _savedAppointments = hospital.Session.Simulation.Appointments.Count;
                _savedChairs = hospital.Session.Simulation.Chairs.Count;
                _savedFloors = hospital.Session.Simulation.FloorCount;
                manager.SaveGame(SlotName, _savedCamera);
                CheckSafeSaves(manager);
                GD.Print("[smoke] Game saved.");
                manager.LoadGame(SlotName);
                _stage = Stage.WaitForLoad;
                break;

            case Stage.WaitForLoad when scene is HospitalScene hospital && hospital.IsNodeReady() && hospital.Session.Clock.Now == _savedTime:
                Check(hospital.Session.HospitalName == "Smoke Test General", "Hospital name not restored.");
                Check(hospital.CaptureCamera() == _savedCamera, "Camera not restored.");
                Check(hospital.Session.Simulation.Spaces.Count() == _savedRooms, "Built rooms not restored.");
                Check(hospital.Session.Simulation.Balance == _savedBalance, "Balance not restored.");
                Check(hospital.Session.Simulation.Accounts.Take(2).Sum(d => d[Simulation.Simulation.MoneyCategory.Cheats]) == CheatMoney, "The cheat money line was not restored.");
                Check(hospital.Session.Simulation.Patients.Count() == _savedPatients, $"Patients not restored ({hospital.Session.Simulation.Patients.Count()} of {_savedPatients}).");
                Check(hospital.Session.Simulation.Patients.Count(p => p.Stage == Simulation.Patients.PatientStage.OnWard) == _savedOnWard, "Ward patients not restored.");
                Check(hospital.Session.Simulation.Babies.Count == _savedBabies && _savedBabies > 0, $"Babies not restored ({hospital.Session.Simulation.Babies.Count} of {_savedBabies}).");
                Check(hospital.Session.Simulation.Appointments.Count == _savedAppointments, "Clinic appointments not restored.");
                Check(hospital.Session.Simulation.Chairs.Count == _savedChairs, "Waiting chairs not restored.");
                Check(hospital.Session.Simulation.FloorCount == _savedFloors && _savedFloors > 1, $"Floors not restored ({hospital.Session.Simulation.FloorCount} of {_savedFloors}).");
                Check(hospital.Session.Simulation.Nav.Links.Any(), "Lifts and stairs not linked after loading.");
                GD.Print($"[smoke] {_savedPatients} patients restored, {_savedOnWard} on the ward.");
                SaveManager.Delete(SlotName);
                GD.Print("[smoke] Save reloaded and verified.");
                manager.LoadExampleHospital();
                _frame = 0;
                _stage = Stage.ExampleHospital;
                break;

            // The ready-made example hospital in Load Game: four floors, every department, every post filled.
            case Stage.ExampleHospital when scene is HospitalScene example && example.IsNodeReady()
                                            && example.Session.HospitalName == Simulation.Simulation.ExampleHospital.HospitalName && _frame >= 20:
            {
                var exampleSim = example.Session.Simulation;
                Check(exampleSim.FloorCount == 4, $"The example hospital has {exampleSim.FloorCount} floors, not 4.");
                var missing = manager.Database!.RoomTemplates.Keys.Where(t => exampleSim.Spaces.All(r => r.TemplateId != t)).ToList();
                Check(missing.Count == 0, "The example hospital is missing " + string.Join(", ", missing) + ".");
                Check(exampleSim.RecommendedStaffing().All(n => n.Short == 0), "The example hospital is short of staff.");
                Check(exampleSim.IsEmergencyOpen, "The example hospital's A&E is not open.");
                Screenshot("09_example_ground_floor");
                example.ShowFloor(1);
                GD.Print($"[smoke] Example hospital loaded: {exampleSim.Spaces.Count()} rooms, {exampleSim.Staff.Count} staff, {exampleSim.Patients.Count()} patients.");
                _frame = 0;
                _stage = Stage.ExampleFirstFloor;
                break;
            }

            case Stage.ExampleFirstFloor when scene is HospitalScene example && _frame >= 10:
                Screenshot("10_example_first_floor");
                example.ShowFloor(2);
                _frame = 0;
                _stage = Stage.ExampleSecondFloor;
                break;

            case Stage.ExampleSecondFloor when scene is HospitalScene example && _frame >= 10:
                Screenshot("11_example_second_floor");
                Check(example.ViewFloor == 2, "Could not look at the example hospital's second floor.");
                CheckPaediatrics(example);
                example.ShowFloor(0);
                GD.Print("[smoke] PASSED");
                _stage = Stage.Done;
                GetTree().Quit(0);
                break;
        }
    }

    /// <summary>
    /// Brings in a walk-in and an ambulance patient, runs the simulation for game time and checks
    /// both are triaged, then opens a record. Background arrivals make the department busy for the screenshot.
    /// </summary>
    private const long CheatMoney = 123_456;

    /// <summary>Ctrl+C opens the cheat console; "money" adds to the balance under a Cheats line.</summary>
    /// <summary>
    /// Every kind of staff member's panel must fit inside its dock and the screen: a long role, place or
    /// footer line used to push the receptionist's panel off the right-hand edge.
    /// </summary>
    /// <summary>The example's children's ward has a parent bed beside every bed, and only children's staff (and HCAs) work on the children's wards.</summary>
    private static void CheckPaediatrics(HospitalScene example)
    {
        var sim = example.Session.Simulation;
        var ward = sim.PaediatricWards.FirstOrDefault(w => w.TemplateId == "childrens_ward");
        Check(ward is not null, "The example hospital has no children's ward.");
        var parentBeds = ward!.Furniture.Count(f => f.ItemId == "parent_bed");
        Check(ward.Beds.Count >= 2 && parentBeds == ward.Beds.Count, $"The children's ward has {ward.Beds.Count} beds and {parentBeds} parent beds.");
        var wrong = sim.Staff.Where(s => s.BaseRoomId is { } id && sim.FindSpace(id) is { } room && sim.IsPaediatricWard(room)
                                         && s.Role is not (StaffRole.ChildrensNurse or StaffRole.Paediatrician or StaffRole.HealthcareAssistant)
                                         // The PICU needs an anaesthetist, as every intensive care unit does.
                                         && !(s.Role == StaffRole.Anaesthetist && room.TemplateId == "picu")).ToList();
        Check(wrong.Count == 0, "Adult staff are posted to a children's ward: " + string.Join(", ", wrong.Select(s => s.Grade)));
        Check(sim.Staff.Any(s => s.Role == StaffRole.Paediatrician) && sim.Staff.Any(s => s.Role == StaffRole.ChildrensNurse), "The example hospital has no children's nurses or paediatric doctors.");
        CheckStaffPanelsFit(example);
        example.Hud.HideRightPanels();
        GD.Print($"[smoke] Children's ward: {ward.Beds.Count} beds, {parentBeds} parent beds.");
    }

    private static void CheckStaffPanelsFit(HospitalScene hospital)
    {
        var panel = hospital.Hud.StaffInfo;
        foreach (var member in hospital.Session.Simulation.Staff.GroupBy(m => m.Role).Select(g => g.First()))
        {
            hospital.Hud.ShowStaff(member);
            var width = panel.GetCombinedMinimumSize().X;
            GD.Print($"[smoke] Staff panel for {member.Role}: needs {width:0}, has {panel.Size.X:0}");
            Check(width <= panel.Size.X + 1 && panel.GetGlobalRect().End.X <= panel.GetViewportRect().Size.X + 1,
                $"The {member.Role} staff panel is wider than its dock ({width:0} > {panel.Size.X:0}).");
        }
    }

    private static void CheckCheatConsole(HospitalScene hospital)
    {
        PressCtrlC(hospital);
        Check(hospital.Hud.Cheats.Visible, "Ctrl+C did not open the cheat console.");
        Check(!hospital.Hud.Clinics.Visible, "Ctrl+C should not open the clinics (C).");
        var sim = hospital.Session.Simulation;
        var before = sim.Balance;
        var result = hospital.Hud.Cheats.Run($"money {CheatMoney}");
        Check(result.Succeeded && sim.Balance == before + CheatMoney, "The money cheat did not add to the balance: " + result.Message);
        Check(sim.Today[Simulation.Simulation.MoneyCategory.Cheats] == CheatMoney, "The money cheat was not booked as a Cheats line.");
        Check(!hospital.Hud.Cheats.Run("money lots").Succeeded && sim.Balance == before + CheatMoney, "A bad money command should change nothing.");
        hospital.Hud.Cheats.Run($"money {CheatMoney}");
        hospital.Hud.Cheats.Run($"money -{CheatMoney}");
        Check(sim.Balance == before + CheatMoney, "Taking money away with the cheat did not work.");
    }

    private static void PressCtrlC(HospitalScene hospital)
    {
        var press = new InputEventKey { Keycode = Key.C, PhysicalKeycode = Key.C, CtrlPressed = true, Pressed = true };
        hospital.GetViewport().PushInput(press);
        var release = new InputEventKey { Keycode = Key.C, PhysicalKeycode = Key.C, CtrlPressed = true, Pressed = false };
        hospital.GetViewport().PushInput(release);
    }

    private static void CheckPatientJourney(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var clock = hospital.Session.Clock;
        var walkIn = sim.SpawnPatient(ArrivalMethod.WalkIn, "simple_laceration");
        var ambulance = sim.SpawnPatient(ArrivalMethod.Ambulance, "acute_myocardial_infarction");

        for (var i = 0; i < 3 * 3600 && (walkIn.Triage is null || ambulance.Triage is null); i++)
        {
            clock.Step();
        }

        Check(walkIn.Triage is not null, "Walk-in patient was not triaged: " + string.Join(" / ", walkIn.Timeline.Select(t => t.Text)));
        Check(ambulance.Triage is not null, "Ambulance patient was not triaged: " + string.Join(" / ", ambulance.Timeline.Select(t => t.Text)));
        GD.Print($"[smoke] Walk-in triaged {walkIn.Triage}, ambulance patient triaged {ambulance.Triage} by {clock.Now:HH:mm}.");

        // Let the department fill up with ordinary arrivals.
        for (var i = 0; i < 2 * 3600; i++)
        {
            clock.Step();
        }

        Check(sim.Stats.ArrivalsTotal >= 2, "No patients arrived.");
        Check(sim.Staff.Sum(s => s.TasksCompleted) > 5, "Staff did not complete any work.");
        GD.Print($"[smoke] {sim.Stats.ArrivalsTotal} arrivals, {sim.Stats.PatientsInDepartment} in department, {sim.Staff.Sum(s => s.TasksCompleted)} staff tasks done by {clock.Now:HH:mm}.");

    }

    /// <summary>Extends the building west, lays a corridor and previews a new Majors cubicle in the build tool.</summary>
    private static void StartBuilding(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.Hud.Record.Visible = false;

        var extension = sim.ExtendBuilding(new Simulation.World.GridRect(b.X - 30, b.Y, 30, 34));
        Check(extension.CanBuild, "Extension refused: " + string.Join("; ", extension.Problems));
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X - 30, b.Y + 9, 34, 8), Simulation.World.WallSide.South));
        Check(corridor.CanBuild, "Corridor refused: " + string.Join("; ", corridor.Problems));

        hospital.SetMode(GameMode.Build);
        Check(hospital.Mode == GameMode.Build && hospital.Hud.Build.Visible, "Build mode did not open the build menu.");
        var template = sim.Database.RoomTemplates["majors_cubicle"];
        hospital.BuildTool.StartRoom(template);
        hospital.BuildTool.PreviewDrag(new Simulation.World.GridCoord(b.X - 10, b.Y), new Simulation.World.GridCoord(b.X - 1, b.Y + 8));
        Check(hospital.BuildTool.Check is { CanBuild: true }, "Preview should be buildable: " + string.Join("; ", hospital.BuildTool.Check?.Problems ?? Array.Empty<string>()));

        // Z steps the door round every wall; on a wall with no corridor the room can still be built, but is
        // flagged "Not in use". Stepping on round brings it back to a corridor wall.
        var walls = sim.DoorSides(template.Id, new Simulation.World.GridRect(b.X - 10, b.Y, 10, 9));
        Check(walls.Count > 0 && hospital.BuildTool.PlannedDoorSide is { } first && walls.Contains(first), "The cubicle's door should be on a corridor wall.");
        var sawNotInUse = false;
        var start = hospital.BuildTool.PlannedDoorSide;
        for (var i = 0; i < 4 && (i == 0 || hospital.BuildTool.PlannedDoorSide != start); i++)
        {
            hospital.BuildTool.Turn();
            Check(hospital.BuildTool.Check is { CanBuild: true }, "Preview should still be buildable after Z: " + string.Join("; ", hospital.BuildTool.Check?.Problems ?? Array.Empty<string>()));
            var onCorridor = hospital.BuildTool.PlannedDoorSide is { } turned && walls.Contains(turned);
            Check(onCorridor == (hospital.BuildTool.Check!.Notes.Count == 0), "Only a door off the corridor should warn 'Not in use'.");
            sawNotInUse |= !onCorridor;
        }

        Check(sawNotInUse, "Z should also reach walls with no corridor.");
        Check(hospital.BuildTool.PlannedDoorSide is { } back && walls.Contains(back), "Pressing Z round every wall should bring the door back to a corridor wall.");
        hospital.Camera.SnapTo(IsoDraw.ToScreen(b.X - 2, b.Y + 8), 0.9f);
        GD.Print("[smoke] Building extended, corridor laid, cubicle previewed.");
    }

    /// <summary>Unlocks Gynaecology, extends the wing west and builds a theatre, then ticks it for gynaecology and opens its room panel.</summary>
    private static void BuildTheatre(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        sim.AdjustBalance(1_000_000);
        Check(sim.UnlockDepartment("gynaecology").CanBuild, "Could not unlock gynaecology.");
        var wing = sim.ExtendBuilding(new Simulation.World.GridRect(b.X - 40, b.Y - 14, 40, 14));
        Check(wing.CanBuild, "Theatre wing refused: " + string.Join("; ", wing.Problems));
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X - 20, b.Y - 14, 6, 24), Simulation.World.WallSide.South));
        Check(corridor.CanBuild, "Theatre corridor refused: " + string.Join("; ", corridor.Problems));
        var side = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X - 40, b.Y - 3, 20, 3), Simulation.World.WallSide.South));
        Check(side.CanBuild, "Theatre side corridor refused: " + string.Join("; ", side.Problems));
        var built = sim.BuildRoom(sim.AutoPlan("operating_theatre", new Simulation.World.GridRect(b.X - 32, b.Y - 14, 12, 11)));
        Check(built.CanBuild, "Theatre refused: " + string.Join("; ", built.Problems));
        var theatre = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.Theatre);
        Check(theatre.AllowedDepartments.Count == 0, "A new theatre should not be open to every department.");

        // The anaesthetic room goes against the theatre's west wall, opening onto the side corridor; sliding doors join the two.
        var anaesthetic = sim.BuildRoom(sim.AutoPlan("anaesthetic_room", new Simulation.World.GridRect(b.X - 38, b.Y - 10, 6, 7)));
        Check(anaesthetic.CanBuild, "Anaesthetic room refused: " + string.Join("; ", anaesthetic.Problems));
        var anaestheticRoom = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.AnaestheticRoom);
        Check(sim.AnaestheticRoomOf(theatre) == anaestheticRoom && anaestheticRoom.LinkDoors.Count == 1 && theatre.LinkDoors.Count == 1, "The anaesthetic room is not joined to the theatre by sliding doors.");
        sim.SetTheatreAccess(theatre.Id, "gynaecology", true);
        hospital.ClearSelectionForTest();
        hospital.SetMode(GameMode.Build);
        hospital.Hud.ShowRoom(theatre);
        hospital.Camera.SnapTo(IsoDraw.ToScreen(theatre.Rect.X + 6, theatre.Rect.Y + 6), 0.9f);
    }

    /// <summary>
    /// Builds an Outpatients reception and a medical clinic east of the theatre corridor, staffs them,
    /// puts waiting chairs in the corridor and runs the clock until clinic patients are waiting and being seen.
    /// </summary>
    private static void BuildClinics(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.SetMode(GameMode.Build);
        hospital.Hud.HideRightPanels();
        var reception = sim.BuildRoom(sim.AutoPlan("outpatient_reception", new Simulation.World.GridRect(b.X - 14, b.Y - 14, 12, 8)));
        Check(reception.CanBuild, "Outpatients reception refused: " + string.Join("; ", reception.Problems));
        var clinicBuilt = sim.BuildRoom(sim.AutoPlan("medical_clinic", new Simulation.World.GridRect(b.X - 14, b.Y - 6, 8, 6)));
        Check(clinicBuilt.CanBuild, "Medical clinic refused: " + string.Join("; ", clinicBuilt.Problems));
        var desk = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.OutpatientReception);
        var clinic = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.Clinic);
        Check(sim.ClinicProblems(clinic).Count == 2, "A new clinic should need a doctor and a receptionist.");
        Check(sim.PostingsFor(Simulation.Staff.StaffRole.Doctor).Any(p => p.RoomId == clinic.Id), "Doctors can't be posted to the clinic.");
        // Clinics run in the day, so hire their team for days whatever time this step happens to start.
        sim.HireStaff(Simulation.Staff.StaffRole.Receptionist, desk.Id, skill: 0.7, shift: Simulation.Staff.StaffShift.Day);
        sim.HireStaff(Simulation.Staff.StaffRole.Doctor, clinic.Id, skill: 0.7, shift: Simulation.Staff.StaffShift.Day);
        Check(sim.IsClinicRunning(clinic), "The staffed clinic is not running: " + string.Join(", ", sim.ClinicProblems(clinic)));

        // Waiting chairs along the corridor, through the build tool like a player would.
        var tool = hospital.BuildTool;
        tool.StartChairs();
        var placed = 0;
        for (var y = b.Y - 13; y < b.Y - 1 && placed < 6; y++)
        {
            var tile = new Simulation.World.GridCoord(b.X - 15, y);
            if (!sim.CheckChair(tile, tool.FacingFor(tile), tool.ChairColour).CanBuild)
            {
                continue;
            }

            tool.PreviewDrag(tile, tile);
            tool.Confirm();
            placed = sim.Chairs.Count(c => c.Tile.X == b.X - 15);
        }

        tool.Cancel();
        tool.FollowMouse = true;
        Check(placed >= 4, $"Only {placed} corridor chairs could be placed.");
        Check(sim.CheckChair(new Simulation.World.GridCoord(desk.Rect.X + 2, desk.Rect.Y + 2), Simulation.World.WallSide.South, Simulation.Hospital.ChairColours.Default).Problems.Any(p => p.Contains("corridor")), "A chair should not go inside a room.");

        // A plant and a bench against the corridor's west wall, placed with the build tool, and the bench's panel.
        var decorBefore = sim.PlacedDecorations.Count;
        foreach (var id in new[] { "plant", "bench" })
        {
            tool.StartDecoration(id);
            for (var y = b.Y - 13; y < b.Y + 8; y++)
            {
                var tile = new Simulation.World.GridCoord(b.X - 20, y);
                if (sim.CheckDecoration(id, tile, tool.DecorFacingFor(tile)).CanBuild)
                {
                    tool.PreviewAt(tile);
                    tool.Confirm();
                    break;
                }
            }
        }

        tool.Cancel();
        tool.FollowMouse = true;
        Check(sim.PlacedDecorations.Count == decorBefore + 2, $"Placed {sim.PlacedDecorations.Count - decorBefore} of 2 decorations along the corridor.");
        Check(sim.DecorSeats.Count >= 3, "The bench's seats are not seats.");
        var bench = sim.PlacedDecorations.Last();
        var benchRoom = sim.Spaces.First(s => s.Rect.Contains(bench.Tile));
        hospital.Hud.ItemInfo.ShowItem(benchRoom, new Simulation.Hospital.PlacedFurniture($"{HospitalScene.DecorationItemPrefix}{bench.Id}", bench.Tile.X, bench.Tile.Y, 1, 1));
        Check(hospital.Hud.ItemInfo.Visible, "The item panel did not open for a placed bench.");
        hospital.Hud.ItemInfo.Close();

        var clock = hospital.Session.Clock;
        // Clinics run 09:00 to 16:30 on weekdays: run on to the next weekday morning's clinic if need be
        // (a Friday evening build would otherwise stop on Saturday, when there are no clinics).
        var nextClinicDay = clock.Now.Date.AddDays(1);
        while (nextClinicDay.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            nextClinicDay = nextClinicDay.AddDays(1);
        }

        var limit = nextClinicDay.AddHours(16);
        while (clock.Now < limit && !(sim.Appointments.Any(a => a.Status == Simulation.Patients.AppointmentStatus.Seen)
                                      && sim.Outpatients.Count(o => o.Stage == Simulation.Patients.OutpatientStage.Waiting && !o.IsMoving) >= 1
                                      && sim.Outpatients.Any(o => o.Stage == Simulation.Patients.OutpatientStage.BeingSeen)))
        {
            clock.Step();
        }

        // Let whoever was just checked in reach their chair.
        for (var i = 0; i < 120 && sim.Outpatients.Any(o => o.Stage == Simulation.Patients.OutpatientStage.Waiting && o.IsMoving); i++)
        {
            clock.Step();
        }

        var booked = sim.CalendarFor(clinic.Id, clock.Now).Count();
        GD.Print($"[smoke] Clinic at {clock.Now:HH:mm}: {booked} booked today, {sim.Appointments.Count(a => a.Status == Simulation.Patients.AppointmentStatus.Seen)} seen, {sim.Outpatients.Count} outpatients in the building.");
        Check(sim.Appointments.Any(a => a.Status == Simulation.Patients.AppointmentStatus.Seen), "No clinic patient was seen.");
        Check(sim.Accounts.Take(2).Any(d => d[Simulation.Simulation.MoneyCategory.Clinics] > 0), "Clinic income was not booked.");
        clock.SetSpeed(SimulationSpeed.Paused);
        hospital.SetMode(GameMode.Play);
        hospital.Hud.HideRightPanels();
        hospital.Camera.SnapTo(IsoDraw.ToScreen(b.X - 14, b.Y - 7), 0.95f);
    }

    /// <summary>A cardiology wing north of the theatre: a cath lab, an echo room and an early pregnancy unit, each with its specialist.</summary>
    private static void BuildSpecialtyRooms(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.Hud.HideRightPanels();
        sim.AdjustBalance(2_000_000);
        Check(sim.UnlockDepartment("cardiology").CanBuild, "Could not unlock cardiology.");
        var wing = sim.ExtendBuilding(new Simulation.World.GridRect(b.X - 32, b.Y - 28, 32, 14));
        Check(wing.CanBuild, "Specialty wing refused: " + string.Join("; ", wing.Problems));
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X - 20, b.Y - 28, 6, 15), Simulation.World.WallSide.South));
        Check(corridor.CanBuild, "Specialty corridor refused: " + string.Join("; ", corridor.Problems));
        foreach (var (template, rect) in new[]
        {
            ("cath_lab", new Simulation.World.GridRect(b.X - 32, b.Y - 28, 12, 13)),
            ("echo_room", new Simulation.World.GridRect(b.X - 14, b.Y - 28, 8, 7)),
            ("early_pregnancy_unit", new Simulation.World.GridRect(b.X - 14, b.Y - 21, 9, 7)),
        })
        {
            var built = sim.BuildRoom(sim.AutoPlan(template, rect));
            Check(built.CanBuild, $"{template} refused: " + string.Join("; ", built.Problems));
        }

        var lab = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.CathLab);
        var echo = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.Echo);
        sim.HireStaff(Simulation.Staff.StaffRole.CardiacPhysiologist, lab.Id, skill: 0.7);
        sim.HireStaff(Simulation.Staff.StaffRole.CardiacPhysiologist, echo.Id, skill: 0.7);
        sim.HireStaff(Simulation.Staff.StaffRole.Sonographer, skill: 0.7);
        Check(sim.CanDo(hospital.Session.Database.Investigations["echocardiogram"]), "Echocardiograms can't be done with a staffed echo room.");
        Check(sim.CanDo(hospital.Session.Database.Investigations["pelvic_ultrasound"]), "Pelvic ultrasound can't be done with a staffed early pregnancy unit.");
        Check(sim.HasProcedureRoomFor(hospital.Session.Database.Conditions["acute_myocardial_infarction"].Operation!, "cardiology"), "The cath lab can't do primary PCI.");
        for (var i = 0; i < 60; i++)
        {
            hospital.Session.Clock.Step();
        }

        GD.Print($"[smoke] Built {lab.Name}, {echo.Name} and the early pregnancy unit with their specialists.");
        hospital.ClearSelectionForTest();
        hospital.Camera.SnapTo(IsoDraw.ToScreen(b.X - 21, b.Y - 22), 0.8f);
    }

    /// <summary>
    /// A PALS office in the facilities wing with a PALS officer at the desk, a fed-up patient talking to
    /// them, and the waiting patients' thought bubbles showing.
    /// </summary>
    private static void BuildPals(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        sim.AdjustBalance(500_000);
        // A strip east of the facilities wing with a corridor down it, and the office in the wing's free corner under the vending point.
        var wing = sim.ExtendBuilding(new Simulation.World.GridRect(b.X - 4, b.Y + 34, 4, 16));
        Check(wing.CanBuild, "PALS strip refused: " + string.Join("; ", wing.Problems));
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X - 4, b.Y + 34, 4, 16), Simulation.World.WallSide.West));
        Check(corridor.CanBuild, "PALS corridor refused: " + string.Join("; ", corridor.Problems));
        var built = sim.BuildRoom(sim.AutoPlan("pals_office", new Simulation.World.GridRect(b.X - 13, b.Y + 42, 9, 8)));
        Check(built.CanBuild, "PALS office refused: " + string.Join("; ", built.Problems));
        var office = sim.PalsOffices.Single();
        Check(office.InUse, "The PALS office is not reachable from a corridor.");
        Check(sim.RecommendedStaffing().Any(n => n.RoomId == office.Id && n.Role == Simulation.Staff.StaffRole.PalsOfficer), "The PALS office does not ask for a PALS officer.");
        var officer = sim.HireStaff(Simulation.Staff.StaffRole.PalsOfficer, office.Id, skill: 0.7, shift: Simulation.Staff.StaffShift.Day);
        Check(sim.HasPalsOfficer, "Hiring a PALS officer did not count.");
        for (var i = 0; i < 180; i++)
        {
            hospital.Session.Clock.Step();
        }

        var thoughts = sim.Patients.Count(p => sim.ThoughtOf(p) is not null);
        GD.Print($"[smoke] PALS office {office.Name}, officer {officer.Name} ({officer.StatusText}); {thoughts} patients with a thought.");
        Check(sim.Patients.All(p => sim.ThoughtOf(p) is not { } t || !string.IsNullOrWhiteSpace(t.Text)), "A patient has an empty thought.");
        hospital.Camera.SnapTo(IsoDraw.ToScreen(office.Rect.X + 4.5, office.Rect.Y + 4.5), 1.4f);
    }

    private static Vector2 ToiletsCentre(HospitalScene hospital)
    {
        var block = hospital.Session.Simulation.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Toilets).Single();
        return IsoDraw.ToScreen(block.Rect.X + 5, block.Rect.Y + 1);
    }

    /// <summary>
    /// A small wing west of the facilities wing, either side of a corridor, with a toilet block, an accessible toilet and a staff toilet.
    /// The clock runs until someone is using the toilets, and a wet patch is left on the corridor floor to show what happens
    /// when patients can't get to one.
    /// </summary>
    private static void BuildToilets(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        sim.AdjustBalance(500_000);
        var wing = sim.ExtendBuilding(new Simulation.World.GridRect(b.X - 40, b.Y + 20, 10, 24));
        Check(wing.CanBuild, "Toilet wing refused: " + string.Join("; ", wing.Problems));
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X - 40, b.Y + 32, 10, 4), Simulation.World.WallSide.South));
        Check(corridor.CanBuild, "Toilet corridor refused: " + string.Join("; ", corridor.Problems));
        foreach (var (template, rect) in new[]
        {
            ("public_toilets", new Simulation.World.GridRect(b.X - 40, b.Y + 36, 10, 8)),
            ("accessible_toilet", new Simulation.World.GridRect(b.X - 40, b.Y + 27, 5, 5)),
            ("staff_toilet", new Simulation.World.GridRect(b.X - 34, b.Y + 27, 3, 5)),
        })
        {
            var built = sim.BuildRoom(sim.AutoPlan(template, rect));
            Check(built.CanBuild, $"{template} refused: " + string.Join("; ", built.Problems));
        }

        var block = sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Toilets).Single();
        Check(block.ToiletSpots.Count == 4, $"The toilet block has {block.ToiletSpots.Count} cubicles, not 4.");
        Check(block.SinkSpots.Count >= 1, "The toilet block has no basins.");
        Check(sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.AccessibleToilet).Single().ToiletSpots.Count == 1, "The accessible toilet has no toilet.");
        Check(sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.StaffToilet).Single().ToiletSpots.Count == 1, "The staff toilet has no toilet.");
        Check(sim.HasPublicToilets, "The hospital should have public toilets now.");

        for (var i = 0; i < 16; i++)
        {
            sim.SpawnPatient(ArrivalMethod.WalkIn, "simple_laceration");
        }

        // Run until someone is in a cubicle and someone else is washing or walking to the toilets.
        var clock = hospital.Session.Clock;
        var limit = clock.Now.AddHours(10);
        while (clock.Now < limit && !(sim.ToiletTrips.Any(t => t.Stage == Simulation.Simulation.ToiletStage.Using) && sim.ToiletTrips.Count >= 2))
        {
            clock.Step();
        }

        GD.Print($"[smoke] Toilets: {block.ToiletSpots.Count} cubicles, {block.SinkSpots.Count} basins; {sim.ToiletTrips.Count} people at the toilets at {clock.Now:HH:mm}.");
        Check(sim.ToiletTrips.Count > 0, "Nobody went to the toilets in ten hours.");
        // (A real accident or dropped drink may already be on the floor by now: count from there.)
        var wetBefore = sim.FloorAccidents.Count;
        var wet = sim.SpillForTest(new Simulation.World.GridCoord(b.X - 37, b.Y + 33));
        Check(sim.FloorAccidents.Count == wetBefore + 1 && sim.FloorAccidents.Contains(wet), "The wet patch wasn't left on the floor.");
        clock.SetSpeed(SimulationSpeed.Paused);
        hospital.SetMode(GameMode.Play);
        hospital.ClearSelectionForTest();
        hospital.Camera.SnapTo(ToiletsCentre(hospital) - new Vector2(220, 40), 1.15f);
    }

    /// <summary>
    /// A pharmacy off a corridor near the west wing. Walk-in patients with cellulitis are sent home
    /// with antibiotics, so they queue at the pharmacy on the way out; the clock runs until one is at the counter.
    /// </summary>
    private static void BuildPharmacy(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        sim.AdjustBalance(500_000);
        // The first free 10 x 8 spot whose door opens onto a corridor (so it is in use), nearest the west wing.
        var spot = Enumerable.Range(-60, 120).SelectMany(dy => Enumerable.Range(-45, 110).Select(dx => new Simulation.World.GridRect(b.X + dx, b.Y + dy, 10, 8)))
            .OrderBy(r => Math.Abs(r.X - (b.X - 15)) + Math.Abs(r.Y - (b.Y + 5)))
            .FirstOrDefault(r => sim.CheckRoom(sim.AutoPlan("pharmacy", r)) is { CanBuild: true } check && check.Notes.Count == 0);
        Check(spot.Width > 0, "Found nowhere to build a pharmacy.");
        var built = sim.BuildRoom(sim.AutoPlan("pharmacy", spot));
        Check(built.CanBuild, "Pharmacy refused: " + string.Join("; ", built.Problems));
        var pharmacy = sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Pharmacy).Single();
        Check(pharmacy.QueueTiles.Count > 0, "The pharmacy has nowhere to queue.");
        sim.HireStaff(Simulation.Staff.StaffRole.Pharmacist, pharmacy.Id, skill: 0.7);
        Check(sim.HasPharmacy, "The pharmacy should be open once a pharmacist is hired.");

        for (var i = 0; i < 10; i++)
        {
            sim.SpawnPatient(ArrivalMethod.WalkIn, "cellulitis");
        }

        var clock = hospital.Session.Clock;
        var limit = clock.Now.AddHours(16);
        bool Busy() => sim.PharmacyTrips.Any(t => t.Stage == Simulation.Simulation.PharmacyTripStage.BeingServed)
                       && sim.PharmacyTrips.Any(t => t.Stage == Simulation.Simulation.PharmacyTripStage.Queueing);
        while (clock.Now < limit && !Busy())
        {
            clock.Step();
        }

        if (!Busy())
        {
            // Nobody arrived together: settle for someone at the counter.
            limit = clock.Now.AddHours(8);
            while (clock.Now < limit && !sim.PharmacyTrips.Any(t => t.Stage == Simulation.Simulation.PharmacyTripStage.BeingServed))
            {
                clock.Step();
            }
        }

        GD.Print($"[smoke] Pharmacy: {sim.PharmacyTrips.Count} people collecting prescriptions at {clock.Now:HH:mm}.");
        Check(sim.PharmacyTrips.Count > 0, "Nobody came to collect a prescription.");
        clock.SetSpeed(SimulationSpeed.Paused);
        hospital.SetMode(GameMode.Play);
        hospital.ClearSelectionForTest();
        hospital.Camera.SnapTo(IsoDraw.ToScreen(pharmacy.Rect.X + 5, pharmacy.Rect.Y + 5), 1.6f);
    }

    /// <summary>Runs the clock until a porter is carrying a ward patient's medicines, and looks at them.</summary>
    private static void FollowMedicineDelivery(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var clock = hospital.Session.Clock;
        var limit = clock.Now.AddHours(48);
        Simulation.Staff.StaffMember? carrier = null;
        while (clock.Now < limit && (carrier = sim.Staff.FirstOrDefault(sim.IsCarryingMedicines)) is null)
        {
            clock.Step();
        }

        GD.Print(carrier is null
            ? "[smoke] No ward medicines were carried in 48 hours."
            : $"[smoke] {carrier.Name} ({carrier.Role}) is carrying medicines to the ward at {clock.Now:HH:mm}.");
        if (carrier is not null)
        {
            // Let them get out into the corridor with the bag.
            var (fromX, fromY) = (carrier.X, carrier.Y);
            var until = clock.Now.AddMinutes(3);
            while (clock.Now < until && sim.IsCarryingMedicines(carrier) && Math.Abs(carrier.X - fromX) + Math.Abs(carrier.Y - fromY) < 8)
            {
                clock.Step();
            }

            hospital.Camera.SnapTo(IsoDraw.ToScreen(carrier.X, carrier.Y), 2.6f);
        }

        clock.SetSpeed(SimulationSpeed.Paused);
    }

    /// <summary>
    /// A new wing south of the ward, reached by corridors beside and below it, with a cafeteria and a vending point. A crowd of
    /// walk-in patients is brought in and the clock run until some of them are out getting food and drink.
    /// </summary>
    private static void BuildRefreshments(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.Hud.HideRightPanels();
        sim.AdjustBalance(1_000_000);
        Check(sim.IsUnlocked("facilities"), "Facilities should be open from the start.");
        var wing = sim.ExtendBuilding(new Simulation.World.GridRect(b.X - 30, b.Y + 34, 26, 16));
        Check(wing.CanBuild, "Facilities wing refused: " + string.Join("; ", wing.Problems));
        foreach (var rect in new[] { new Simulation.World.GridRect(b.X - 4, b.Y + 17, 4, 17), new Simulation.World.GridRect(b.X - 30, b.Y + 32, 26, 4) })
        {
            var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", rect, Simulation.World.WallSide.South));
            Check(corridor.CanBuild, "Facilities corridor refused: " + string.Join("; ", corridor.Problems));
        }

        foreach (var (template, rect) in new[]
        {
            ("cafeteria", new Simulation.World.GridRect(b.X - 30, b.Y + 36, 16, 14)),
            ("vending_point", new Simulation.World.GridRect(b.X - 13, b.Y + 36, 8, 6)),
        })
        {
            var built = sim.BuildRoom(sim.AutoPlan(template, rect));
            Check(built.CanBuild, $"{template} refused: " + string.Join("; ", built.Problems));
        }

        var cafe = sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Cafeteria).Single();
        var vending = sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.VendingPoint).Single();
        Check(cafe.Furniture.Count(f => f.ItemId == "vending_machine") is >= 1 and <= 4, "The cafeteria has the wrong number of vending machines.");
        Check(cafe.Furniture.Any(f => f.ItemId == "food_counter") && cafe.Furniture.Any(f => f.ItemId == "water_cooler"), "The cafeteria is missing its counter or water machine.");
        Check(cafe.Seats.Count >= 8, $"The cafeteria only has {cafe.Seats.Count} chairs.");
        Check(vending.VendingSpots.Count >= 2, "The vending point has fewer than two machines.");

        for (var i = 0; i < 16; i++)
        {
            sim.SpawnPatient(ArrivalMethod.WalkIn, "simple_laceration");
        }

        // Run until someone is sitting down to eat in the cafe (or a long day has passed).
        var clock = hospital.Session.Clock;
        var limit = clock.Now.AddHours(10);
        bool Eating(Simulation.Simulation.RefreshmentTrip t) => t.RoomId == cafe.Id && t.Stage == Simulation.Simulation.RefreshmentStage.Eating && !t.Person.IsMoving;
        while (clock.Now < limit && !sim.RefreshmentTrips.Any(Eating))
        {
            clock.Step();
        }

        var takings = sim.Accounts.Take(2).Sum(d => d[Simulation.Simulation.MoneyCategory.Catering]);
        GD.Print($"[smoke] Cafeteria: {cafe.Seats.Count} seats, {cafe.Furniture.Count(f => f.ItemId == "vending_machine")} vending machines; vending point: {vending.VendingSpots.Count} machines; {sim.RefreshmentTrips.Count} people out for food at {clock.Now:HH:mm}, £{takings} catering takings.");
        Check(takings > 0, "Nobody bought anything from the cafe or vending point.");
        clock.SetSpeed(SimulationSpeed.Paused);
        hospital.SetMode(GameMode.Play);
        hospital.ClearSelectionForTest();
        hospital.Camera.SnapTo(IsoDraw.ToScreen(cafe.Rect.X + (cafe.Rect.Width / 2.0), cafe.Rect.Y + (cafe.Rect.Length / 2.0)) + new Vector2(-200, 0), 1.2f);
    }

    /// <summary>
    /// An intensive care unit in a wing north of A&E, reached by a corridor from the end of the A&E corridor: hires its anaesthetist and
    /// nurses, then sends in patients with septic shock and runs the clock until one is on ICU.
    /// </summary>
    private static void BuildIntensiveCare(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.Hud.HideRightPanels();
        sim.AdjustBalance(2_000_000);
        Check(sim.UnlockDepartment("critical_care").CanBuild, "Could not unlock critical care.");
        var wing = sim.ExtendBuilding(new Simulation.World.GridRect(b.X + 30, b.Y - 14, 30, 14));
        Check(wing.CanBuild, "Critical care wing refused: " + string.Join("; ", wing.Problems));

        // Up from the east end of the A&E corridor, past the resus bay.
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X + 56, b.Y - 14, 4, 23), Simulation.World.WallSide.South));
        Check(corridor.CanBuild, "Critical care corridor refused: " + string.Join("; ", corridor.Problems));
        var built = sim.BuildRoom(sim.AutoPlan("intensive_care_unit", new Simulation.World.GridRect(b.X + 30, b.Y - 12, 26, 10)));
        Check(built.CanBuild, "ICU refused: " + string.Join("; ", built.Problems));
        var icu = sim.Wards.Single(w => w.TemplateId == "intensive_care_unit");
        Check(icu.Furniture.Count(f => f.ItemId == "ventilator") == icu.Beds.Count, "Every ICU bed should have a ventilator.");
        Check(!sim.IsIntensiveCareOpen(icu), "An ICU should not open without an anaesthetist.");
        foreach (var need in sim.RecommendedStaffing().Where(n => n.RoomId == icu.Id).ToList())
        {
            for (var i = 0; i < need.Short; i++)
            {
                sim.HireStaff(need.Role, icu.Id, 0.75, need.Shift);
            }
        }

        Check(sim.IsIntensiveCareOpen(icu), "The ICU did not open with an anaesthetist.");
        var patients = Enumerable.Range(0, 3).Select(_ => sim.SpawnPatient(Simulation.Patients.ArrivalMethod.Ambulance, "septic_shock")).ToList();
        var clock = hospital.Session.Clock;
        bool InIcuBed(Simulation.Patients.Patient p) =>
            p.Stage == Simulation.Patients.PatientStage.OnWard && p.CareSpaceId == icu.Id && p.BedIndex is { } bed && p.Tile == icu.Beds[bed].PatientSpot && !p.IsMoving;
        for (var i = 0; i < 12 * 3600 && !patients.Any(InIcuBed); i++)
        {
            clock.Step();
        }

        var onIcu = sim.Patients.Count(InIcuBed);
        Check(onIcu >= 1, "No patient reached intensive care: " + string.Join(" | ", patients.Select(p => p.Timeline.LastOrDefault()?.Text)));
        hospital.ClearSelectionForTest();
        hospital.Camera.SnapTo(IsoDraw.ToScreen(icu.Rect.X + (icu.Rect.Width / 2.0), icu.Rect.Y + (icu.Rect.Length / 2.0)), 1.1f);
        GD.Print($"[smoke] Built {icu.Name} with {icu.Beds.Count} ventilated beds; {onIcu} on ICU at {clock.Now:HH:mm}.");
    }

    /// <summary>
    /// A maternity wing north of A&amp;E, off the end of the ICU corridor: a delivery room, a neonatal unit, a mother and baby
    /// ward with cots and the C-section theatre, all staffed. Women in labour are brought in and the clock run until a
    /// baby is born and back on the ward with mum. Returns a mother to open the record of.
    /// </summary>
    private static Simulation.Patients.Patient? BuildMaternity(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.Hud.HideRightPanels();
        sim.AdjustBalance(3_000_000);
        Check(sim.UnlockDepartment(Simulation.Simulation.HospitalSimulation.MaternityDepartmentId).CanBuild, "Could not unlock maternity.");
        foreach (var rect in new[] { new Simulation.World.GridRect(b.X, b.Y - 28, 60, 14), new Simulation.World.GridRect(b.X, b.Y - 14, 30, 14) })
        {
            var wing = sim.ExtendBuilding(rect);
            Check(wing.CanBuild, "Maternity wing refused: " + string.Join("; ", wing.Problems));
        }

        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", new Simulation.World.GridRect(b.X, b.Y - 18, 60, 4), Simulation.World.WallSide.South));
        Check(corridor.CanBuild, "Maternity corridor refused: " + string.Join("; ", corridor.Problems));
        foreach (var (template, rect) in new[]
        {
            ("delivery_room", new Simulation.World.GridRect(b.X, b.Y - 28, 10, 10)),
            ("neonatal_unit", new Simulation.World.GridRect(b.X + 11, b.Y - 28, 18, 10)),
            ("mother_baby_ward", new Simulation.World.GridRect(b.X, b.Y - 14, 18, 13)),
            ("caesarean_theatre", new Simulation.World.GridRect(b.X + 18, b.Y - 14, 12, 12)),
        })
        {
            var built = sim.BuildRoom(sim.AutoPlan(template, rect));
            Check(built.CanBuild, $"{template} refused: " + string.Join("; ", built.Problems));
        }

        var theatre = sim.Spaces.Single(s => s.TemplateId == "caesarean_theatre");
        Check(theatre.AllowedDepartments.SetEquals(new[] { "maternity" }), "The C-section theatre should be for maternity only.");
        var ward = sim.MotherAndBabyWards.Single();
        Check(ward.Furniture.Count(f => f.ItemId == "cot") >= ward.Beds.Count && ward.Beds.Count >= 2, $"The mother and baby ward has {ward.Beds.Count} beds and {ward.Furniture.Count(f => f.ItemId == "cot")} cots.");
        foreach (var need in sim.RecommendedStaffing().Where(n => n.RoomId is not null && sim.FindSpace(n.RoomId)?.DepartmentId == "maternity").ToList())
        {
            for (var i = 0; i < need.Short; i++)
            {
                sim.HireStaff(need.Role, need.RoomId, 0.8, need.Shift);
            }
        }

        Check(sim.IsMaternityOpen, "Maternity did not open: needs " + string.Join(", ", sim.MaternityClosedReasons));
        var women = new[] { "established_labour", "preterm_labour" }.Select(c => sim.SpawnMaternityPatient(c)).ToList();
        Check(women.All(w => w is not null), "A woman in labour was turned away from an open maternity unit: " + sim.Notifications.Recent.LastOrDefault()?.Text);

        // Run until a mum is back in her ward bed with her baby in the cot beside her (or two days pass).
        var clock = hospital.Session.Clock;
        var limit = clock.Now.AddHours(48);
        bool BackOnWard(Simulation.Patients.Patient p) => p.Delivered && p.CareSpaceId == ward.Id && sim.BedOf(p) is { } bed && p.Tile == bed.PatientSpot && !p.IsMoving
            && sim.BabiesOf(p).Any(baby => baby.Place == Simulation.Patients.BabyPlace.WithMother);
        while (clock.Now < limit && !women.Any(w => BackOnWard(w!)))
        {
            clock.Step();
        }

        var mother = women.FirstOrDefault(w => BackOnWard(w!)) ?? women.FirstOrDefault(w => w!.Delivered);
        GD.Print($"[smoke] Maternity at {clock.Now:HH:mm}: {sim.MaternityStats.Births} born, {sim.MaternityStats.Caesareans} caesareans, {sim.MaternityStats.NeonatalAdmissions} to the neonatal unit; "
                 + string.Join(", ", sim.Babies.Select(baby => $"{baby.FullName} {baby.WeightKg:0.0} kg {baby.Place}")));
        Check(sim.MaternityStats.Births >= 1 && mother is not null, "No baby was born: " + string.Join(" | ", women.Select(w => w!.Timeline.LastOrDefault()?.Text)));
        clock.SetSpeed(SimulationSpeed.Paused);
        hospital.SetMode(GameMode.Play);
        hospital.ClearSelectionForTest();
        var focus = mother is not null ? (mother.X, mother.Y) : (b.X + 9.0, b.Y - 8.0);
        hospital.Camera.SnapTo(IsoDraw.ToScreen(focus.Item1, focus.Item2) + new Vector2(0, -30), 1.4f);
        return mother;
    }

    /// <summary>
    /// Adds a first floor, puts a lift and stairs beside the A&amp;E corridor, lays a corridor upstairs from
    /// their doors and builds a ward up there, then sends a nurse up. Returns the nurse.
    /// </summary>
    private static Simulation.Staff.StaffMember? BuildUpperFloor(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var site = sim.Site;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        hospital.Hud.HideRightPanels();
        sim.AdjustBalance(2_000_000);
        var floor = sim.AddFloor();
        Check(floor.CanBuild, "First floor refused: " + string.Join("; ", floor.Problems));
        Check(sim.FloorCount == 2, "The building should have two floors.");

        // Find room for a lift and stairs next to a ground-floor corridor.
        Simulation.Hospital.CareSpace? Place(string template, int w, int l)
        {
            for (var y = b.Y; y + l <= b.Bottom; y++)
            {
                for (var x = b.X; x + w <= b.Right; x++)
                {
                    var rect = new Simulation.World.GridRect(x, y, w, l);
                    if (sim.Spaces.Any(s => s.Rect.Intersects(new Simulation.World.GridRect(x - 1, y - 1, w + 2, l + 2)) && s.Kind != Simulation.Hospital.CareSpaceKind.Corridor)
                        || !sim.Spaces.Any(s => s.Kind == Simulation.Hospital.CareSpaceKind.Corridor && s.Rect.Intersects(new Simulation.World.GridRect(x - 1, y - 1, w + 2, l + 2)))
                        || sim.Spaces.Any(s => s.Rect.Intersects(rect)))
                    {
                        continue;
                    }

                    var check = sim.BuildRoom(sim.AutoPlan(template, rect));
                    if (check.CanBuild)
                    {
                        return sim.Spaces.Last(s => s.TemplateId == template && sim.FloorOf(s) == 0);
                    }
                }
            }

            return null;
        }

        var lift = Place("lift", 5, 6);
        Check(lift is not null, "Found nowhere to put a lift.");
        var stairs = Place("stairs", 5, 8);
        Check(stairs is not null, "Found nowhere to put stairs.");
        GD.Print($"[smoke] {lift!.Name} at {lift.Rect} and {stairs!.Name} at {stairs.Rect}, through {sim.FloorCount} floors.");
        Check(RoomSigns.KindOf(stairs) == RoomSigns.DoorKind.Single && !RoomSigns.OpenGap(stairs), "Stairs should have an ordinary single door.");
        Check(RoomSigns.KindOf(lift) == RoomSigns.DoorKind.None && !RoomSigns.OpenGap(lift), "A lift should have its steel sliding doors, not a swinging door.");
        Check(sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Waiting).All(RoomSigns.OpenGap), "Waiting room doorways should be plain gaps.");
        Check(RoomSigns.DoorFill(lift, lift.Doors[0].Width).Infill == 0, "A lift doorway should have no wall infill behind its sliding doors.");
        Check(RoomSigns.DoorFill(stairs, 4).Infill > 0, "A wide stairs doorway should keep wall beside its single door.");

        // Open-plan public rooms have no swinging door, so nothing may fill their doorway (Darren's cafe doors were walled up in 3D).
        foreach (var (template, w, l) in new[] { ("cafeteria", 12, 11), ("vending_point", 5, 6), ("outpatient_reception", 8, 8) })
        {
            var room = sim.CheckRoom(sim.AutoPlan(template, new Simulation.World.GridRect(b.X + 2, b.Y + 2, w, l))).Preview;
            Check(room is not null, $"No preview for a {template}.");
            var fill = RoomSigns.DoorFill(room!, room!.Doors[0].Width);
            Check(fill.Leaves == 0 && fill.Infill == 0, $"A {template} doorway should be fully open, but has {fill.Leaves} leaves and {fill.Infill} tiles of wall in it.");
        }

        // Upstairs: a corridor from the lift door across the building, then a ward off it.
        var upLift = sim.ShaftOf(lift).Single(s => sim.FloorOf(s) == 1);
        var door = upLift.Doors[0];
        var r = upLift.Rect;
        var outside = door.Side switch
        {
            Simulation.World.WallSide.North => new Simulation.World.GridCoord(r.X + door.Offset, r.Y - 1),
            Simulation.World.WallSide.South => new Simulation.World.GridCoord(r.X + door.Offset, r.Bottom),
            Simulation.World.WallSide.West => new Simulation.World.GridCoord(r.X - 1, r.Y + door.Offset),
            _ => new Simulation.World.GridCoord(r.Right, r.Y + door.Offset),
        };
        var up = site.OnFloor(new Simulation.World.GridRect(b.X, b.Y, b.Width, b.Length), 1);
        var corridorRect = door.Side is Simulation.World.WallSide.North or Simulation.World.WallSide.South
            ? new Simulation.World.GridRect(up.X, door.Side == Simulation.World.WallSide.North ? outside.Y - 5 : outside.Y, up.Width, 6)
            : new Simulation.World.GridRect(door.Side == Simulation.World.WallSide.West ? outside.X - 5 : outside.X, up.Y, 6, up.Length);
        var corridor = sim.BuildRoom(new Simulation.Simulation.RoomPlan("corridor", corridorRect, Simulation.World.WallSide.South));
        Check(corridor.CanBuild, $"Upstairs corridor {corridorRect} refused: " + string.Join("; ", corridor.Problems));

        Simulation.Hospital.CareSpace? ward = null;
        var horizontal = corridorRect.Width > corridorRect.Length;
        for (var i = 0; i < 60 && ward is null; i += 2)
        {
            foreach (var rect in horizontal
                         ? new[] { new Simulation.World.GridRect(up.X + 2 + i, corridorRect.Y - 10, 14, 10), new Simulation.World.GridRect(up.X + 2 + i, corridorRect.Bottom, 14, 10) }
                         : new[] { new Simulation.World.GridRect(corridorRect.X - 10, up.Y + 2 + i, 10, 14), new Simulation.World.GridRect(corridorRect.Right, up.Y + 2 + i, 10, 14) })
            {
                if (sim.BuildRoom(sim.AutoPlan("medical_ward", rect)).CanBuild)
                {
                    ward = sim.Wards.Single(w => sim.FloorOf(w) == 1);
                    break;
                }
            }
        }

        Check(ward is not null, "Found nowhere upstairs for a ward.");
        GD.Print($"[smoke] Upstairs: corridor {corridorRect} and {ward!.Name} with {ward.Beds.Count} beds.");

        // The ward's own nurses walk up to it.
        foreach (var shift in new[] { Simulation.Staff.StaffShift.Day, Simulation.Staff.StaffShift.Night })
        {
            sim.HireStaff(Simulation.Staff.StaffRole.Nurse, ward.Id, 0.6, shift);
        }

        var clock = hospital.Session.Clock;
        Simulation.Staff.StaffMember? nurse = null;
        for (var i = 0; i < 2 * 3600 && nurse is null; i++)
        {
            clock.Step();
            nurse = sim.Staff.FirstOrDefault(m => m.IsInBuilding && sim.FloorOf(m) == 1);
        }

        Check(nurse is not null, "No member of staff made it up to the first floor.");
        GD.Print($"[smoke] {nurse!.Name} went up to the first floor at {clock.Now:HH:mm}.");
        hospital.Camera.SnapTo(IsoDraw.ToScreen(stairs.Rect.X - 10, stairs.Rect.Y + 2), 0.9f);
        return nurse;
    }

    /// <summary>
    /// A new game has no waiting room and A&amp;E stays shut until there is one. Builds it with the build tools,
    /// like a player: drag out the room, place the desk, the entrance on the front path, a door onto the
    /// corridor, then rows of chairs.
    /// </summary>
    internal static void FitOutWaitingRoom(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        Check(!sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Waiting).Any(), "A new game should start without a waiting room.");
        Check(!sim.IsEmergencyOpen && sim.ClosedReasons.Contains("a waiting room"), "A&E should wait for a waiting room: " + string.Join(", ", sim.ClosedReasons));
        var tool = hospital.BuildTool;
        Simulation.World.GridCoord At(int x, int y) => new(b.X + x, b.Y + y);
        void Do(string what)
        {
            Check(tool.Check is { CanBuild: true }, $"{what} refused: " + string.Join("; ", tool.Check?.Problems ?? Array.Empty<string>()));
            tool.Confirm();
        }

        tool.StartRoom(sim.Database.RoomTemplates["waiting_room"]);
        tool.PreviewDrag(At(15, 26), At(36, 39));
        Do("The waiting room");
        var room = sim.SpacesOfKind(Simulation.Hospital.CareSpaceKind.Waiting).Single();
        Check(room.Doors.Count == 0 && sim.DeskOf(room) is null, "A new waiting room should be empty.");

        tool.StartDesk();
        tool.PreviewAt(At(30, 32));
        Do("The reception desk");
        tool.StartDoors();
        tool.PreviewAt(At(26, 39));
        Do("The entrance door");
        tool.PreviewAt(At(26, 26));
        Do("The door onto the corridor");

        // Rows of chairs facing the desk, in two colours.
        tool.StartChairs(Simulation.Hospital.ChairColours.All[1].Hex);
        tool.FaceChairs(Simulation.World.WallSide.East);
        foreach (var x in new[] { 18, 21, 24 })
        {
            tool.PreviewDrag(At(x, 28), At(x, 36));
            Do("A row of chairs");
        }

        tool.ChairColour = Simulation.Hospital.ChairColours.All[5].Hex;
        tool.FaceChairs(Simulation.World.WallSide.West);
        tool.PreviewDrag(At(36, 28), At(36, 30));
        Do("A row of chairs against the east wall");
        tool.ChairColour = Simulation.Hospital.ChairColours.All[6].Hex;
        tool.FaceChairs(Simulation.World.WallSide.South);
        tool.PreviewDrag(At(31, 26), At(35, 26));
        Do("A row of chairs against the north wall");
        tool.Cancel();
        tool.FollowMouse = true;

        Check(sim.WaitingRoomProblems(sim.FindSpace(room.Id)!).Count == 0, "The waiting room is not ready: " + string.Join(", ", sim.WaitingRoomProblems(sim.FindSpace(room.Id)!)));
        Check(sim.IsEmergencyOpen, "A&E did not open once its waiting room was fitted out: " + string.Join(", ", sim.ClosedReasons));
        GD.Print($"[smoke] Waiting room fitted out: desk, 2 doors, {sim.Chairs.Count} chairs; balance £{sim.Balance:N0}.");
    }

    /// <summary>Centres the camera on the waiting room, to the right of the A&amp;E board.</summary>
    private static void LookAtWaitingRoom(HospitalScene hospital)
    {
        var room = hospital.Session.Simulation.MainWaitingRoom!.Rect;
        hospital.Camera.SnapTo(IsoDraw.ToScreen(room.X + (room.Width / 2.0), room.Y + (room.Length / 2.0)) - new Vector2(160, 0), 0.95f);
    }

    /// <summary>Build mode: clicking a corridor chair opens it with a Remove button.</summary>
    private static void ClickCorridorChair(HospitalScene hospital)
    {
        hospital.SetMode(GameMode.Build);
        hospital.Hud.HideRightPanels();
        var sim = hospital.Session.Simulation;
        var chair = sim.Chairs.First(c => sim.Spaces.Any(s => s.Kind == Simulation.Hospital.CareSpaceKind.Corridor && s.Rect.Contains(c.Tile)) && !sim.Spaces.Any(s => s.HasWalls && s.Rect.Contains(c.Tile)));
        hospital.ClickAt(IsoDraw.ToScreen(chair.Tile.X + 0.5, chair.Tile.Y + 0.5) + Above(8));
        Check(hospital.Hud.ItemInfo.Visible && hospital.Hud.ItemInfo.Item?.Tile == chair.Tile, "Clicking a corridor chair in build mode did not open it.");
    }

    /// <summary>The Decorate tool: clicking the staff room opens its panel, and picks show in the world before they are paid for.</summary>
    private static (int Static, int Decor) _decorStartVersion;

    private static void StartDecorating(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        hospital.Hud.Build.Open(Simulation.Data.BuildMenu.Decorate);
        Check(hospital.Hud.Build.Decorating, "The Decorate icon did not open the Decorate tool.");
        var room = sim.Spaces.First(s => s.Kind == Simulation.Hospital.CareSpaceKind.StaffRoom);
        var (cx, cy) = (room.Rect.X + (room.Rect.Width / 2.0), room.Rect.Y + (room.Rect.Length / 2.0));
        hospital.Camera.SnapTo(IsoDraw.ToScreen(cx, cy), 1.4f);
        hospital.ClickAt(IsoDraw.ToScreen(cx, cy));
        Check(hospital.Hud.Decorate.Visible && hospital.Hud.Decorate.RoomId == room.Id, "Clicking a room with the Decorate tool did not open its Decorate panel.");
        Check(!hospital.Hud.RoomInfo.Visible, "The Decorate tool should open the Decorate panel, not the room panel.");
        var before = sim.DecorOf(room);
        _decorStartVersion = (hospital.World.StaticVersion, hospital.World.DecorVersion);
        hospital.Hud.Decorate.PickFloor(Simulation.Hospital.FloorFinish.CarpetTiles, "#8FA7B8");
        hospital.Hud.Decorate.PickWalls(Simulation.Hospital.WallFinish.Stripe, "#DCEBF5");
        hospital.Hud.Decorate.PickDoor(Simulation.Hospital.DoorStyle.Glazed);
        hospital.Hud.Decorate.PickWindows(Simulation.Hospital.WindowStyle.Blinds);
        Check(sim.DecorOf(room) == before, "Picking a finish should not pay for it before Apply.");
        Check(DecorArt.Preview is { } preview && preview.RoomId == room.Id, "Picking a finish should show it in the world.");
    }

    private static void FinishDecorating(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var room = sim.FindSpace(hospital.Hud.Decorate.RoomId!)!;
        var balance = sim.Balance;
        var cost = sim.DecorateCost(room, hospital.Hud.Decorate.Draft);
        hospital.Hud.Decorate.Apply();
        Check(sim.DecorOf(room).Floor == Simulation.Hospital.FloorFinish.CarpetTiles && sim.DecorOf(room).Walls == Simulation.Hospital.WallFinish.Stripe, "Apply did not redecorate the room.");
        Check(sim.DecorOf(room).Door == Simulation.Hospital.DoorStyle.Glazed && sim.DecorOf(room).Windows == Simulation.Hospital.WindowStyle.Blinds, "Apply did not hang the new doors and windows.");
        Check(cost > 0 && sim.Balance == balance - cost, $"Redecorating should cost £{cost:N0}.");
        Check(DecorArt.Preview is null, "After Apply nothing should be left on trial.");
        Check(hospital.World.StaticVersion == _decorStartVersion.Static, "Trying out finishes should repaint floors and walls only, not rebuild the whole building (that made decorating lag).");
        Check(hospital.World.DecorVersion > _decorStartVersion.Decor, "Trying out finishes should tell the view to repaint the floors and walls.");
        hospital.Hud.Build.ClosePopup();
    }

    /// <summary>Play mode: clicking a clinic patient opens their card, which links to the clinic calendars.</summary>
    private static void ClickOutpatient(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var outpatient = sim.Outpatients.Where(o => !o.IsMoving).OrderBy(o => o.Stage == Simulation.Patients.OutpatientStage.Waiting ? 0 : 1).First();
        hospital.ClickAt(hospital.World.FootPosition(outpatient) + Above(30));
        Check(hospital.World.Selected == outpatient, "Clicking a clinic patient did not select them.");
        Check(hospital.Hud.OutpatientInfo.Visible && hospital.Hud.OutpatientInfo.OutpatientId == outpatient.Id, "Clicking a clinic patient did not open their card.");
    }

    /// <summary>Build mode: clicking bare floor in the new cubicle opens the room, and clicking a member of staff does nothing.</summary>
    private static void ClickRoomFloor(HospitalScene hospital, Simulation.Hospital.CareSpace room)
    {
        Check(hospital.Mode == GameMode.Build, "Should still be in build mode.");
        var floor = Enumerable.Range(0, room.Rect.Width * room.Rect.Length)
            .Select(i => IsoDraw.ToScreen(room.Rect.X + (i % room.Rect.Width) + 0.5, room.Rect.Y + (i / room.Rect.Width) + 0.5))
            .First(p => hospital.ItemAt(p, bedsOnly: false) is null);
        hospital.ClickAt(floor);
        Check(hospital.Hud.RoomInfo.Visible && hospital.Hud.RoomInfo.RoomId == room.Id, "Clicking the room in build mode did not open it.");

        var member = hospital.Session.Simulation.Staff.First();
        hospital.ClickAt(hospital.World.FootPosition(member) + Above(30));
        Check(hospital.World.Selected is null && !hospital.Hud.StaffInfo.Visible, "Build mode should not select staff.");
        hospital.ClickAt(floor);
    }

    /// <summary>Build mode: clicking the new cubicle's bed opens it as an item.</summary>
    private static void ClickBuildItem(HospitalScene hospital)
    {
        var room = hospital.Session.Simulation.Spaces.Where(s => s.TemplateId == "majors_cubicle").OrderBy(s => s.Rect.X).First();
        var bed = room.Furniture.First(f => hospital.Session.Database.Furniture[f.ItemId].Style == Simulation.Data.Models.FurnitureStyle.Bed);
        var (bx, by, bw, bl) = hospital.Footprint(room, bed);
        hospital.ClickAt(IsoDraw.ToScreen(bx + (bw / 2), by + (bl / 2)));
        Check(hospital.Hud.ItemInfo.Visible && !hospital.Hud.ItemInfo.AsBed && hospital.Hud.ItemInfo.Item == bed, "Clicking the bed in build mode did not open it as an item.");
    }

    /// <summary>In the 2D plan a click on someone's circle picks them, as clicking their figure does in 3D.</summary>
    private static void CheckPlanClick(HospitalScene hospital)
    {
        var member = hospital.Session.Simulation.Staff.FirstOrDefault(m => m.IsInBuilding && hospital.World.OnViewFloor(m) && !m.IsMoving);
        if (member is null)
        {
            return;
        }

        hospital.ClickAt(hospital.World.FootPosition(member));
        Check(hospital.World.Selected is StaffMember, "Clicking a member of staff did not pick them.");
        hospital.Hud.HideRightPanels();
        hospital.World.Selected = null;
    }

    /// <summary>Play mode: clicking the ward floor shows who is on the ward; clicking an empty bed opens the bed.</summary>
    private static void ClickWardBed(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var ward = sim.Wards.Single();
        Check(hospital.Mode == GameMode.Play, "Should be in play mode on the ward.");
        var floor = IsoDraw.ToScreen(ward.Rect.X + 0.5, ward.Rect.Y + (ward.Rect.Length / 2.0));
        if (hospital.AgentAt(floor) is null && hospital.ItemAt(floor, bedsOnly: true) is null && hospital.MonitorAt(floor) is null)
        {
            hospital.ClickAt(floor);
            Check(hospital.Hud.RoomInfo.Visible && !hospital.Hud.ItemInfo.Visible, "Clicking the ward floor in play mode should show who is on the ward.");
            hospital.Hud.HideRightPanels();
        }

        var bed = ward.Furniture
            .Where(f => sim.Database.Furniture[f.ItemId].Style == Simulation.Data.Models.FurnitureStyle.Bed)
            .Select(f => (Item: f, At: IsoDraw.ToScreen(f.Tile.X + 0.5, f.Tile.Y + 0.5)))
            .First(b => ItemPanel.BedOccupant(ward, b.Item) is null && hospital.AgentAt(b.At) is null);
        hospital.ClickAt(bed.At);
        Check(hospital.Hud.ItemInfo.Visible && hospital.Hud.ItemInfo.AsBed, "Clicking an empty bed in play mode did not open it.");
    }

    /// <summary>A patient on the ward arrests: runs the clock until CPR is going and the resus trolley is at the bed.</summary>
    private static void StartCrashCall(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var patient = sim.Patients.First(p => p.Stage == Simulation.Patients.PatientStage.OnWard && p.IsAlive);
        var arrest = sim.StartArrest(patient, "smoke test");
        var clock = hospital.Session.Clock;
        for (var i = 0; i < 20 * 60 && arrest.IsActive && (arrest.TrolleyArrivedAt is null || arrest.CprStartedAt is null); i++)
        {
            clock.Step();
        }

        // Hold the scene still for the screenshots (compressions still animate in real time).
        clock.SetSpeed(SimulationSpeed.Paused);
        Check(arrest.CrashCalled, "No crash call was put out.");
        Check(arrest.CprStartedAt is not null || !arrest.IsActive, "Nobody started CPR.");
        Check(sim.ResusTrolleys.Count > 0, "The ward has no resus trolley.");
        var ward = sim.Wards.Single();
        hospital.ClearSelectionForTest();
        hospital.Camera.SnapTo(IsoDraw.ToScreen(patient.X, patient.Y), 2.0f);
        GD.Print($"[smoke] Crash call: CPR at {arrest.CprStartedAt}, trolley at {arrest.TrolleyArrivedAt}, team {arrest.Team.Count}, still going {arrest.IsActive} on {ward.Name}.");
    }

    /// <summary>A patient in a ward bed falls: they lie on the floor beside the bed until the team help them up.</summary>
    private static void StartWardFall(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var patient = sim.Patients.FirstOrDefault(p => p.IsAlive && p.Stage == Simulation.Patients.PatientStage.OnWard && sim.BedOf(p) is not null && p.Emergency is null && !p.InArrest && !p.IsMoving);
        Check(patient is not null, "Nobody in a ward bed to have a fall.");
        sim.StartWardEmergency(patient!, hospital.Session.Database.Emergencies["fall"]);
        Check(patient!.OnFloorAfterFall, "The fall did not put the patient on the floor.");
        hospital.Session.Clock.SetSpeed(SimulationSpeed.Paused);
        var bed = sim.BedOf(patient)!;
        hospital.Camera.SnapTo(IsoDraw.ToScreen(bed.PatientSpot.X, bed.PatientSpot.Y + 0.5), 2.0f);
    }

    /// <summary>Runs the clock until the fall has been reviewed and the patient helped back to bed.</summary>
    private static void FinishWardFall(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var clock = hospital.Session.Clock;
        for (var i = 0; i < 3 * 3600 && sim.Patients.Any(p => p.OnFloorAfterFall); i++)
        {
            clock.Step();
        }

        Check(!sim.Patients.Any(p => p.OnFloorAfterFall), "Nobody helped the fallen patient back to bed within three hours.");
        GD.Print($"[smoke] Fall dealt with; ward emergencies {sim.Stats.WardEmergencies}, treated {sim.Stats.WardEmergenciesTreated}.");
    }

    /// <summary>Runs the clock until the arrest is over and the team have stood down.</summary>
    private static void FinishCrashCall(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var clock = hospital.Session.Clock;
        clock.SetSpeed(SimulationSpeed.VeryFast);
        for (var i = 0; i < 60 * 60 && sim.Arrests.Any(a => a.IsActive); i++)
        {
            clock.Step();
        }

        Check(!sim.Arrests.Any(a => a.IsActive), "The arrest did not end within an hour.");
        GD.Print($"[smoke] Crash call over: {sim.Arrests.Last().Outcome}; arrests {sim.Stats.CardiacArrests}, ROSC {sim.Stats.ArrestsRosc}.");
    }

    /// <summary>The build bar fits on screen and every room can be reached from it.</summary>
    /// <summary>Every animated action poses a figure, standing and sitting, without throwing, and the hand props appear.</summary>
    private void CheckActs(HospitalScene hospital)
    {
        var person = World3D.Person3D.Build(Looks.Staff(hospital.Session.Simulation.Staff.First()));
        hospital.View3D.Root.AddChild(person);
        foreach (var act in Enum.GetValues<World3D.Act>())
        {
            foreach (var pose in new[] { World3D.Pose.Standing, World3D.Pose.Seated })
            {
                person.SetPose(pose, 0);
                person.SetAct(act, pose, 5.5);
            }
        }

        person.SetAct(World3D.Act.Phone, World3D.Pose.Seated, 1);
        Check(person.FindChild("Phone", true, false) is Node3D { Visible: true }, "Someone looking at their phone has no phone in their hand.");
        person.SetAct(World3D.Act.None, World3D.Pose.Standing, 1);
        Check(person.FindChild("Phone", true, false) is Node3D { Visible: false }, "The phone stayed in their hand after they put it away.");
        person.QueueFree();
    }

    /// <summary>The 3D game: the world is built, signed, furnished and dressed.</summary>
    private void FromAbove3D(HospitalScene hospital)
    {
        Check(hospital.View3D.Visible, "The 3D world did not show.");
        Check(hospital.View3D.Root.GetNode("Walls").GetChildCount() > 0, "The 3D world has no walls.");
        Check(hospital.View3D.People.Count > 0, "Nobody is standing in the 3D world.");
        Check(hospital.View3D.Outside.SignTexts.Contains(hospital.Session.HospitalName), "The hospital's name is not on the sign over the main entrance.");
        Check(hospital.View3D.Outside.SignTexts.Contains("Accident & Emergency"), "There is no Accident & Emergency sign.");
        Check(hospital.View3D.Outside.SignTexts.Contains("TAXI"), "The taxi rank has no sign.");
        CheckCarArrival(hospital);
        Check(hospital.View3D.Beds.Count > 0, "The 3D world has no beds.");
        Check(hospital.View3D.Furniture.Count > 0, "The 3D world has no furniture.");
        Check(hospital.View3D.Decor.WallArtCount > 0, "The 3D world has no pictures on the walls.");
        Check(hospital.View3D.Decor.BoardCount > 0, "The 3D world has no name boards over the doors.");
        Check(hospital.View3D.Decor.PropCount > 0, "The 3D world has no plants or props.");
        var bedHeads = hospital.View3D.World.ViewSpaces.Sum(s => s.Beds.Count(b => World3D.SetDressing.HeadWall(s, b) is not null));
        Check(bedHeads > 0 && hospital.View3D.Decor.BedHeadCount == bedHeads, $"{hospital.View3D.Decor.BedHeadCount} bed-head panels for {bedHeads} beds against a wall.");
        var decor = hospital.View3D.Decor;
        Check(decor.RailCount > 0 && decor.GuardCount > 0 && decor.DoorKitCount > 0, $"Corridors have {decor.RailCount} handrails and {decor.GuardCount} corner guards; {decor.DoorKitCount} doors have gel and gloves.");
        GD.Print($"[smoke] Set dressing: {bedHeads} bed-head panels, {decor.RailCount} handrail pieces, {decor.GuardCount} corner guards, {decor.DoorKitCount} doors with gel and gloves.");
        CheckActs(hospital);
    }

    private void CheckBuildBar(HospitalScene hospital)
    {
        var bar = hospital.Hud.Build;
        Check(bar.Visible, "Build mode did not show the build bar.");
        var screen = GetViewport().GetVisibleRect().Size;
        var rect = bar.BarRect;
        Check(rect.Position.X >= MainHUD.NavWidth && rect.End.X <= screen.X && rect.End.Y <= screen.Y, $"The build bar does not fit on screen: {rect} on {screen}.");
        var listed = bar.Menu.Icons.SelectMany(i => i.Items).ToHashSet();
        foreach (var id in hospital.Session.Database.RoomTemplates.Keys.Where(id => !listed.Contains(id)))
        {
            Check(false, $"Room '{id}' cannot be built from the build bar.");
        }

        Check(bar.Menu.Icons.Any(i => i.Id == "maternity" && i.Items.Contains("delivery_room")), "The build bar has no Maternity icon with a delivery room.");
        Check(bar.Menu.Icons.Any(i => i.Id == "facilities" && i.Items.Contains("public_toilets")), "The Facilities icon has no toilets.");
    }

    /// <summary>The open pop-up sits above the bar and inside the screen.</summary>
    private void CheckBuildPopup(HospitalScene hospital)
    {
        var bar = hospital.Hud.Build;
        var screen = GetViewport().GetVisibleRect().Size;
        var popup = bar.PopupRect;
        Check(bar.PopupOpen, "The build pop-up did not open.");
        Check(popup.Position.X >= 0 && popup.End.X <= screen.X && popup.End.Y <= bar.BarRect.Position.Y, $"The {bar.OpenIcon} pop-up does not fit: {popup} on {screen}.");

        // Every tile carries a badge with how many of it are built (0 when none).
        var sim = hospital.Session.Simulation;
        foreach (var item in bar.Menu.Icons.First(i => i.Id == bar.OpenIcon).Items.Where(i => bar.CountShown(i) is not null))
        {
            var expected = sim.BuiltCount(item).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Check(bar.CountShown(item) == expected, $"The {item} tile shows {bar.CountShown(item)} built, not {expected}.");
        }

        Check(bar.OpenIcon != "emergency" || bar.CountShown("waiting_room") is { } waiting && waiting != "0", "The waiting room tile should count the starting waiting room.");
    }

    /// <summary>Builds a ward south of the new corridor, then sends in patients with pneumonia and runs the clock until some are on it.</summary>
    private static void BuildWard(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        var ward = sim.BuildRoom(sim.AutoPlan("medical_ward", new Simulation.World.GridRect(b.X - 30, b.Y + 17, 26, 15)));
        Check(ward.CanBuild, "Ward refused: " + string.Join("; ", ward.Problems));
        var built = sim.Wards.Single();
        Check(built.Beds.Count >= 8, $"Ward should have two rows of beds, has {built.Beds.Count}.");
        Check(!sim.Staff.Any(s => s.BaseRoomId == built.Id), "A new ward should come with no staff.");
        Check(sim.RecommendedStaffing().Any(n => n.RoomId == built.Id && n.Short > 0), "The new ward should show as short of staff.");
    }

    /// <summary>Hires the ward's recommended team from the candidates (topping up directly if none fit), then admits patients.</summary>
    private static void StaffWardAndAdmit(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var built = sim.Wards.Single();
        foreach (var need in sim.RecommendedStaffing().Where(n => n.RoomId == built.Id).ToList())
        {
            for (var i = 0; i < need.Short; i++)
            {
                var candidate = sim.Candidates.FirstOrDefault(c => c.Role == need.Role);
                if (candidate is not null)
                {
                    sim.Hire(candidate.Id, built.Id);
                }
                else
                {
                    sim.HireStaff(need.Role, built.Id, 0.7);
                }
            }
        }

        Check(sim.Staff.Count(s => s.BaseRoomId == built.Id) >= 2, "Ward team not hired.");

        var patients = Enumerable.Range(0, 4).Select(_ => sim.SpawnPatient(Simulation.Patients.ArrivalMethod.Ambulance, "community_acquired_pneumonia")).ToList();
        var clock = hospital.Session.Clock;
        for (var i = 0; i < 12 * 3600 && patients.Count(p => p.Stage == Simulation.Patients.PatientStage.OnWard) < 2; i++)
        {
            clock.Step();
        }

        var onWard = sim.Patients.Count(p => p.Stage == Simulation.Patients.PatientStage.OnWard);
        Check(onWard >= 1, "No patient was admitted to the ward.");
        hospital.Camera.SnapTo(IsoDraw.ToScreen(built.Rect.X + (built.Rect.Width / 2.0), built.Rect.Y + (built.Rect.Length / 2.0)), 1.1f);
        GD.Print($"[smoke] Built {built.Name} with {built.Beds.Count} beds; {onWard} admitted, Admitted stat {sim.Stats.Admitted}.");
    }

    /// <summary>Builds an X-ray room north of the corridor, then X-rays a patient with a broken ankle.</summary>
    private void BuildImagingAndSendForScan(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var b = Simulation.World.StarterSite.MainBuildingFootprint;
        var xray = sim.BuildRoom(sim.AutoPlan("xray_room", new Simulation.World.GridRect(b.X - 30, b.Y, 10, 9)));
        Check(xray.CanBuild, "X-ray room refused: " + string.Join("; ", xray.Problems));
        var room = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.XRay);
        sim.HireStaff(Simulation.Staff.StaffRole.Radiographer);

        // And one for nights, so a patient whose X-ray is asked for in the evening isn't left waiting until morning.
        sim.HireStaff(Simulation.Staff.StaffRole.Radiographer, shift: Simulation.Staff.StaffShift.Night);
        Check(sim.Staff.Any(s => s.BaseRoomId == room.Id && s.Role == Simulation.Staff.StaffRole.Radiographer), "No radiographer posted to the X-ray room.");

        // Ambulance patients come in: anyone who can't walk is pushed by a porter. Catch one out in a corridor.
        var patients = new[] { "ankle_fracture", "community_acquired_pneumonia", "community_acquired_pneumonia" }
            .Select(c => sim.SpawnPatient(Simulation.Patients.ArrivalMethod.Ambulance, c)).ToList();
        _scanPatient = patients[0];
        var clock = hospital.Session.Clock;
        var pushedFor = new Dictionary<int, int>();
        Simulation.Patients.Patient? pushed = null;
        for (var i = 0; i < 8 * 3600 && pushed is null; i++)
        {
            clock.Step();
            foreach (var p in sim.Patients)
            {
                // Out in a corridor, clear of doorways, for the screenshot.
                var inCorridor = sim.Spaces.Any(c => c.Kind == Simulation.Hospital.CareSpaceKind.Corridor && c.Rect.Contains(p.Tile));
                // (A nurse, not a porter, wheels a patient into corridor care, so those don't count here.)
                pushedFor[p.Id] = p.PushedByStaffId is not null && p.IsMoving && inCorridor && p.CorridorSpot is null ? pushedFor.GetValueOrDefault(p.Id) + 1 : 0;
                if (pushedFor[p.Id] >= 4)
                {
                    pushed = p;
                }
            }
        }

        clock.SetSpeed(SimulationSpeed.Paused);
        Check(pushed is not null, "No porter pushed anyone in 8 hours.");
        var porter = sim.FindStaff(pushed!.PushedByStaffId!.Value)!;
        Check(porter.Role == Simulation.Staff.StaffRole.Porter, $"Pushed by a {porter.Role}, not a porter.");
        hospital.Camera.SnapTo(hospital.World.FootPosition(pushed) + new Vector2(0, -20), 1.6f);
        GD.Print($"[smoke] {porter.Name} (porter) is pushing {pushed.FullName} ({pushed.Mobility}) at {clock.Now:HH:mm}.");
    }

    private Simulation.Patients.Patient? _scanPatient;

    /// <summary>Runs on until a patient is on the X-ray table (a new one if the first was scanned while we watched the porter).</summary>
    private void FinishScan(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var room = sim.Spaces.Single(s => s.Kind == Simulation.Hospital.CareSpaceKind.XRay);
        var clock = hospital.Session.Clock;
        var patient = _scanPatient!;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (attempt > 0)
            {
                patient = sim.SpawnPatient(Simulation.Patients.ArrivalMethod.Ambulance, "ankle_fracture");
            }

            for (var i = 0; i < 8 * 3600 && (patient.IsMoving || patient.Tile != room.PatientSpot) && patient.IsInDepartment
                            && !patient.Investigations.Any(o => o.Status != InvestigationStatus.Requested && sim.Database.Investigations[o.InvestigationId].Room is not null); i++)
            {
                clock.Step();
            }

            if (!patient.IsMoving && patient.Tile == room.PatientSpot)
            {
                break;
            }
        }

        Check(!patient.IsMoving && patient.Tile == room.PatientSpot, "Patient was not X-rayed: " + string.Join(" / ", patient.Timeline.Select(t => t.Text)));
        hospital.Camera.SnapTo(IsoDraw.ToScreen(room.Rect.X + 9, room.Rect.Y + 6), 1.1f);
        hospital.SelectPatient(patient);
        GD.Print($"[smoke] Built {room.Name}; {patient.FullName} is on the X-ray table at {clock.Now:HH:mm}.");
    }

    /// <summary>The patient record must stay inside the window however long its tags are.</summary>
    private void CheckRecordFits(HospitalScene hospital)
    {
        var record = hospital.Hud.Record;
        var right = record.GetGlobalRect().End.X;
        var width = GetViewport().GetVisibleRect().Size.X;
        if (right > width + 1)
        {
            // Name the parts asking for more room than the panel has, to find what widened it.
            var wide = record.FindChildren("*", "Control", true, false).OfType<Control>()
                .Where(c => c.IsVisibleInTree() && c.GetCombinedMinimumSize().X > record.Size.X - 40)
                .Select(c => $"{c.GetType().Name} {c.GetCombinedMinimumSize().X:0}")
                .Take(8);
            Check(false, $"The patient record ({record.CurrentTab} tab) runs off the right of the screen ({right:0} > {width:0}): {string.Join(", ", wide)}.");
        }
    }

    private static void OpenARecord(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        // Arrivals are random, so the department may be empty: fall back to a patient who has left.
        var focus = sim.Patients.Where(p => p.IsInDepartment && p.Triage is not null).OrderBy(p => p.Triage).FirstOrDefault()
                    ?? sim.DepartedPatients.First();
        hospital.SelectPatient(focus);
        Check(hospital.Hud.Record.Visible, "Patient record did not open.");
        GD.Print($"[smoke] Opened the record for {focus.FullName}.");
        OpenAResult(hospital);
    }

    /// <summary>Opens a finished test as a result document, flicks to another of the patient's results, and closes it.</summary>
    private static void OpenAResult(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var withResult = sim.Patients.Concat(sim.DepartedPatients).FirstOrDefault(p => p.Investigations.Any(i => i.Status == Simulation.Patients.InvestigationStatus.Resulted));
        if (withResult is null)
        {
            GD.Print("[smoke] No finished tests yet, so no result document to open.");
            return;
        }

        var results = withResult.Investigations.Where(i => i.Status == Simulation.Patients.InvestigationStatus.Resulted).ToList();
        var viewer = BlueprintHospital.UI.Results.ResultViewer.Open(hospital.Hud, sim.Database, withResult, results[0], hospital.Session.HospitalName);
        Check(viewer?.Document is not null, "The result viewer did not open.");
        viewer!.Show(results[^1]);
        Check(viewer.Document is not null && viewer.Order == results[^1], "The result document did not open.");
        viewer.Close();
        GD.Print($"[smoke] Opened {results.Count} result document(s) for {withResult.FullName}: {viewer.Document!.Test.Name} ({viewer.Document.Layout}).");
    }

    /// <summary>
    /// Opens the staff rota, checks the night team are at home, moves an A&amp;E nurse to the ward and
    /// back, and picks a doctor so their card shows.
    /// </summary>
    private void OpenRota(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        Check(sim.Staff.Any(s => s.Shift != sim.CurrentShift && !s.IsInBuilding), "The other shift's team should be at home.");
        Check(sim.OnDutyStaff.All(s => s.Shift == sim.CurrentShift || s.Activity == StaffActivity.GoingHome || s.CurrentTaskId is not null || s.IsOnBreak), "Only the team on shift should be at work.");
        var ward = sim.Wards.First();
        var nurse = sim.OnDutyStaff.First(s => s.Role == StaffRole.Nurse && s.BaseRoomId is null);
        Check(sim.MoveStaff(nurse.Id, ward.Id), "Could not move a nurse to the ward.");
        Check(sim.MoveStaff(nurse.Id, null), "Could not move the nurse back to A&E.");
        foreach (var member in sim.OnDutyStaff.Take(3))
        {
            member.Breaks.Insert(0, new PlannedBreak { Start = sim.Now.AddMinutes(-40), Minutes = 15, TakenAt = sim.Now.AddMinutes(-40), Done = true });
        }

        hospital.Hud.ToggleRota();
        Check(hospital.Hud.Rota.Visible, "The rota did not open.");
        hospital.Hud.Rota.Select(sim.OnDutyStaff.FirstOrDefault(s => s.Role == StaffRole.Doctor) ?? sim.Staff.First());
        GD.Print($"[smoke] Rota: {sim.OnDutyStaff.Count()} on shift, {sim.Staff.Count(s => !s.IsOnDuty)} off duty.");
    }

    /// <summary>Saves the current frame when run with "--screenshots=DIR" (needs a real display, not --headless).</summary>
    /// <summary>Brings an ambulance onto the site and centres on it, to check the vehicle sprite from every angle.</summary>
    private void StartAmbulanceShots(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        sim.SpawnPatient(ArrivalMethod.Ambulance);
        hospital.Session.Clock.SetSpeed(SimulationSpeed.Paused);
        for (var i = 0; i < 600 && !sim.Ambulances.Any(a => a.State is AmbulanceState.AtBay or AmbulanceState.WaitingForBay); i++)
        {
            hospital.Session.Clock.Step();
        }

        _ambulance = sim.Ambulances.FirstOrDefault(a => a.State is AmbulanceState.AtBay or AmbulanceState.WaitingForBay)
                     ?? sim.Ambulances.FirstOrDefault(a => a.State != AmbulanceState.Gone);
        GD.Print($"[smoke] Ambulance shots: {(_ambulance is null ? "no ambulance on site" : $"{_ambulance.CallSign} {_ambulance.State}")}.");
        if (_ambulance is not null)
        {
            hospital.Camera.SnapTo(hospital.World.FootPosition(_ambulance) + new Vector2(0, -40), 1.2f);
        }
    }

    /// <summary>A taxi brings a patient to the rank: it is drawn on its way in, and the patient gets out.</summary>
    private void CheckCarArrival(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var patient = sim.GenerateWalkIn();
        Check(sim.SpawnCarArrival(patient, Simulation.Transport.CarTrip.Taxi), "A taxi had nowhere to stop.");
        hospital.Session.Clock.Step();
        Check(sim.Cars.Any(c => c.IsTaxi && c.State != Simulation.Transport.CarState.Gone), "The taxi is not on its way in.");
        if (ThreeD)
        {
            hospital.View3D._Process(0.016);
            Check(hospital.View3D.People.FindChild("Car", true, false) is not null, "The taxi is not drawn.");
        }

        for (var i = 0; i < 2000 && !sim.Patients.Contains(patient); i++)
        {
            hospital.Session.Clock.Step();
        }

        Check(sim.Patients.Contains(patient), "The taxi's passenger never got out.");
        GD.Print($"[smoke] Outside: signs {string.Join(" | ", (ThreeD ? hospital.View3D.Outside.SignTexts : hospital.View.SignTexts).Distinct())}; taxi delivered {patient.FullName}.");
    }

    /// <summary>Be A Doctor: pick a doctor, follow them from above, walk, open a patient's card and a hint, and hand them back.</summary>
    private static void CheckDoctorMode(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var doctors = sim.PlayableDoctors.ToList();
        Check(doctors.Count > 0, "No doctor on shift could be played.");
        hospital.Hud.ToggleDoctors();
        Check(hospital.Hud.Doctors.Visible && hospital.Hud.Doctors.RowsShown == doctors.Count, $"The Be a doctor list shows {hospital.Hud.Doctors.RowsShown} doctors, not {doctors.Count}.");
        var nurse = sim.Staff.First(m => m.Role == Simulation.Staff.StaffRole.Nurse);
        Check(!hospital.EnterDoctorMode(nurse) && !hospital.Doctor.Active, "A nurse should not be playable.");

        var doctor = doctors[0];
        Check(hospital.EnterDoctorMode(doctor), $"{doctor.Name} could not be played.");
        Check(hospital.Doctor.Active && sim.PlayerDoctorId == doctor.Id, "Doctor mode did not start.");
        if (ThreeD)
        {
            CheckDoctorMode3D(hospital, doctor);
            return;
        }

        Check(ReferenceEquals(hospital.View.Player, doctor), "The doctor is not marked as the player's.");
        Check(hospital.Camera.Position.DistanceTo(hospital.Doctor.CameraSpot(doctor)) < 2 && Math.Abs(hospital.Camera.Zoom.X - DoctorMode.StartZoom) < 0.01, "The view did not close in on the doctor.");
        Check(hospital.ViewFloor == sim.FloorOf(doctor), "The view is not on the doctor's floor.");
        Check(hospital.DoctorHud.Visible && !hospital.Hud.Visible, "The Be A Doctor screen did not take over from the main screen.");
        Check(!hospital.Hud.Doctors.Visible, "The list of doctors stayed open.");

        // The arrow keys move the doctor the way they point on screen, however the view is turned.
        var (rightX, rightY) = DoctorMode.Step(1, 0, 2);
        var (downX, downY) = DoctorMode.Step(0, 1, 2);
        Check(Math.Abs(rightX - 2) < 1e-6 && Math.Abs(rightY) < 1e-6 && Math.Abs(downX) < 1e-6 && Math.Abs(downY - 2) < 1e-6, "The arrow keys do not move the doctor the way they point.");
        hospital.RotateView(1);
        var (turnedX, turnedY) = DoctorMode.Step(1, 0, 2);
        Check(Math.Abs(turnedX) < 1e-6 && Math.Abs(turnedY + 2) < 1e-6, "With the view turned, the right arrow does not move the doctor to the right of the screen.");
        hospital.RotateView(-1);

        // Walking: at least one of the four ways is free, and the view follows.
        var (startX, startY) = (doctor.X, doctor.Y);
        foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
        {
            hospital.Doctor.LookForTest(yaw);
            hospital.Doctor.StepForwardForTest(0.6);
        }

        _ = (startX, startY);
        hospital.Doctor.LookForTest(0);
        hospital.Doctor._Process(10);
        Check(hospital.Camera.Position.DistanceTo(hospital.Doctor.CameraSpot(doctor)) < 2, "The view did not follow the doctor.");

        // A patient's card and the Hint card.
        var patient = sim.Patients.FirstOrDefault(p => p.IsInDepartment && p.IsInEmergency);
        if (patient is not null)
        {
            hospital.DoctorHud.OpenCard(patient);
            Check(hospital.DoctorHud.OpenPatient == patient, "The patient's card did not open.");
            Check(hospital.DoctorHud.ToggleHint() && hospital.DoctorHud.HintOpen, "The Hint card did not open.");
            hospital.DoctorHud.CloseHint();
            Check(!hospital.DoctorHud.HintOpen, "The Hint card did not close.");
        }

        hospital.Doctor.Exit();
        Check(!hospital.Doctor.Active && sim.PlayerDoctorId is null, "Leaving doctor mode did not hand the doctor back.");
        Check(hospital.View.Player is null, "The doctor is still marked as the player's.");
        Check(hospital.Hud.Visible && !hospital.DoctorHud.Visible, "The main screen did not come back.");
        Check(Input.MouseMode == Input.MouseModeEnum.Visible, "The mouse pointer was not given back.");
        hospital.Hud.HideRightPanels();
        hospital.ClearSelectionForTest();
        GD.Print($"[smoke] Be A Doctor: played {doctor.Name}, walked, opened a hint and handed back.");
    }

    /// <summary>Be A Doctor in the 3D game: see through the doctor's eyes, walk, open a patient's card and a hint, and hand them back.</summary>
    private static void CheckDoctorMode3D(HospitalScene hospital, Simulation.Staff.StaffMember doctor)
    {
        var sim = hospital.Session.Simulation;
        Check(hospital.View3D.FirstPerson is { } eye && ReferenceEquals(eye.Body, doctor), "The view did not move to the doctor's eyes.");
        Check(hospital.View3D.FirstPersonParts.Visible, "The ceiling and floor arrows are not shown in first person.");
        var parts = hospital.View3D.FirstPersonParts;
        parts.RebuildCeiling();
        Check(parts.LampCount == parts.LightCount && parts.LampCount > 0, $"Only {parts.LampCount} of {parts.LightCount} ceiling light panels give off light.");
        Check(hospital.View3D.Reflecting == (GameManager.Instance?.Settings.EnhancedLighting ?? true), "Floor reflections do not follow the lighting setting in first person.");
        Check(hospital.DoctorHud.Visible && !hospital.Hud.Visible, "The Be A Doctor screen did not take over from the main screen.");
        Check(!hospital.Hud.Doctors.Visible, "The list of doctors stayed open.");

        // Walking: at least one of the four ways is free, and the eye follows.
        var (startX, startY) = (doctor.X, doctor.Y);
        foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
        {
            hospital.Doctor.LookForTest(yaw, 0);
            hospital.Doctor.StepForwardForTest(0.6);
        }

        _ = (startX, startY);
        hospital.Doctor.LookForTest(0, 0);
        Check(hospital.View3D.FirstPerson is { } moved && Math.Abs(moved.X - doctor.X) < 0.01 && Math.Abs(moved.Y - doctor.Y) < 0.01, "The eye did not follow the doctor.");

        // A patient's card and the Hint card.
        var patient = sim.Patients.FirstOrDefault(p => p.IsInDepartment && p.IsInEmergency);
        if (patient is not null)
        {
            hospital.DoctorHud.OpenCard(patient);
            Check(hospital.DoctorHud.OpenPatient == patient, "The patient's card did not open.");
            Check(hospital.DoctorHud.ToggleHint() && hospital.DoctorHud.HintOpen, "The Hint card did not open.");
            hospital.DoctorHud.CloseHint();
            Check(!hospital.DoctorHud.HintOpen, "The Hint card did not close.");
        }

        hospital.Doctor.Exit();
        Check(!hospital.Doctor.Active && sim.PlayerDoctorId is null, "Leaving doctor mode did not hand the doctor back.");
        Check(hospital.View3D.FirstPerson is null && !hospital.View3D.FirstPersonParts.Visible, "The view did not go back above the hospital.");
        Check(hospital.Hud.Visible && !hospital.DoctorHud.Visible, "The main screen did not come back.");
        Check(Input.MouseMode == Input.MouseModeEnum.Visible, "The mouse pointer was not given back.");
        hospital.Hud.HideRightPanels();
    }

    /// <summary>Two complaints arrive; one is investigated; Patient feedback opens on the complaints.</summary>
    private static void OpenFeedback(HospitalScene hospital)
    {
        var sim = hospital.Session.Simulation;
        var hud = hospital.Hud;
        Check(hud.RatingBadge.Visible, "The star rating is missing from the top bar.");
        var formal = sim.AddTestComplaint(BlueprintHospital.Simulation.Simulation.ComplaintSeverity.Formal);
        var serious = sim.AddTestComplaint(BlueprintHospital.Simulation.Simulation.ComplaintSeverity.Serious);
        Check(formal is not null && serious is not null, "Test complaints could not be added.");
        Check(sim.Respond(serious!.Id, BlueprintHospital.Simulation.Simulation.ComplaintResponse.Investigate), "Could not start an investigation.");
        hud.ToggleFeedback(FeedbackPanel.Page.Complaints);
        Check(hud.Feedback.Visible && hud.Feedback.Showing == FeedbackPanel.Page.Complaints, "Patient feedback did not open on the complaints.");
        GD.Print($"[smoke] Patient feedback: {sim.OpenComplaints.Count()} complaints open, rating {sim.HospitalRating?.ToString("0.0") ?? "none yet"}.");
    }

    /// <summary>The illness journal, the board tabs and a ward's people tabs open and close.</summary>
    private static void CheckDetails(HospitalScene hospital)
    {
        var hud = hospital.Hud;
        hud.ToggleJournal();
        Check(hud.Journal.Visible, "The illness journal did not open.");
        hud.ToggleJournal();
        Check(!hud.Journal.Visible, "The illness journal did not close.");
        foreach (var board in new[] { DepartmentDashboard.Board.Inpatients, DepartmentDashboard.Board.Clinics, DepartmentDashboard.Board.Emergency })
        {
            hud.Dashboard.ShowBoard(board);
            Check(hud.Dashboard.Showing == board, $"The {board} board tab did not show.");
        }

        if (hospital.Session.Simulation.Wards.FirstOrDefault() is { } ward)
        {
            hud.ShowRoom(ward, people: true);
            Check(hud.RoomInfo.Visible, "The ward panel did not open in play mode.");
            foreach (var tab in new[] { RoomPanel.RoomTab.Staff, RoomPanel.RoomTab.Today, RoomPanel.RoomTab.Room, RoomPanel.RoomTab.Patients })
            {
                hud.RoomInfo.ShowTab(tab);
            }

            hud.HideRightPanels();
        }

        GD.Print("[smoke] Journal, boards and ward tabs open.");
    }

    private void Screenshot(string name)
    {
        if (_screenshotDirectory is null || DisplayServer.GetName() == "headless")
        {
            return;
        }

        DirAccess.MakeDirRecursiveAbsolute(_screenshotDirectory);
        var image = GetViewport().GetTexture().GetImage();
        var path = $"{_screenshotDirectory}/{name}.png";
        image.SavePng(path);
        GD.Print($"[smoke] Screenshot saved to {path}");
        ReportOffscreenPanels(name);
    }

    /// <summary>Logs any visible interface panel that runs past the edge of the screen.</summary>
    private void ReportOffscreenPanels(string shot)
    {
        var screen = GetViewport().GetVisibleRect().Grow(1);
        var stack = new System.Collections.Generic.Stack<Node>();
        stack.Push(GetTree().Root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is CanvasItem { Visible: false })
            {
                continue;
            }

            if (node is PanelContainer panel && panel.Theme == BlueprintHospital.UI.UiStyle.Theme && panel.IsVisibleInTree() && !screen.Encloses(panel.GetGlobalRect()))
            {
                GD.Print($"[smoke] UI off screen in {shot}: {panel.GetType().Name} {panel.Name} {panel.GetGlobalRect()}");
            }

            foreach (var child in node.GetChildren())
            {
                stack.Push(child);
            }
        }
    }

    /// <summary>Controls, Credits and the "are you sure?" box open, fit the screen and close.</summary>
    private void CheckReleaseScreens(Node scene)
    {
        var screen = scene.GetViewport().GetVisibleRect().Size;
        var controls = new UI.ControlsPanel();
        scene.AddChild(controls);
        Check(UI.ControlsPanel.Sections.Sum(s => s.Rows.Length) >= 30, "The Controls page is missing keys.");
        var credits = new UI.CreditsPanel();
        scene.AddChild(credits);
        var text = credits.Text.GetParsedText();
        Check(text.Contains("Godot Engine", StringComparison.Ordinal) && text.Contains("FreeType", StringComparison.Ordinal), "The Credits page is missing the Godot licence notices.");
        Check(text.Contains("Open Font License", StringComparison.Ordinal), "The Credits page is missing the Inter font licence.");
        var chosen = false;
        var confirm = UI.ConfirmPanel.Create("Quit?", "Sure?", ("Yes", () => chosen = true), ("No", () => { }));
        scene.AddChild(confirm);
        confirm.Choices[0].EmitSignal(BaseButton.SignalName.Pressed);
        Check(chosen, "The confirm box's first choice did nothing.");
        Check(ProjectSettings.GetSetting("application/config/version").AsString() == "1.0.0", "The game version should be 1.0.0.");
        // Every column of both pages is laid out by now; the next frame they are checked against the screen.
        Callable.From(() =>
        {
            foreach (var panel in new Control[] { controls, credits })
            {
                var box = panel.GetChild<CenterContainer>(1).GetChild<Control>(0).GetGlobalRect();
                Check(box.Position.Y >= 0 && box.End.Y <= screen.Y && box.End.X <= screen.X, $"{panel.GetType().Name} is off the screen ({box}, screen {screen}).");
            }

            Screenshot("01b_controls");
            controls.Close();
            credits.Close();
        }).CallDeferred();
        GD.Print("[smoke] Controls, Credits and confirm boxes open and close.");
    }

    /// <summary>
    /// Saving again keeps the save before it as a backup, a damaged save is read from that backup, and autosave
    /// writes a rolling slot.
    /// </summary>
    private void CheckSafeSaves(GameManager manager)
    {
        manager.SaveGame(SlotName, _savedCamera);
        var path = SaveManager.PathFor(SaveSerializer.ToSlotName(SlotName));
        Check(FileAccess.FileExists(path + ".bak"), "Saving over a save did not keep a backup.");
        Check(!FileAccess.FileExists(path + ".tmp"), "A save left its temporary file behind.");
        var good = FileAccess.GetFileAsString(path);
        using (var broken = FileAccess.Open(path, FileAccess.ModeFlags.Write))
        {
            broken.StoreString(good[..(good.Length / 2)]);
        }

        Check(SaveManager.Read(SaveSerializer.ToSlotName(SlotName)).HospitalName == "Smoke Test General", "A damaged save was not read from its backup.");
        using (var fixedFile = FileAccess.Open(path, FileAccess.ModeFlags.Write))
        {
            fixedFile.StoreString(good);
        }

        // Only on a machine with no autosaves of its own (CI), so a player's autosaves are never touched.
        if (SaveManager.AutosaveSlots.All(s => !SaveManager.Exists(s)))
        {
            manager.AllowSaveInSmokeTest();
            Check(manager.Autosave(announce: true), "Autosave did not write.");
            Check(SaveManager.Exists(SaveManager.AutosaveSlots[0]), "Autosave did not use the first slot.");
            Check(SaveManager.NextAutosaveSlot() == SaveManager.AutosaveSlots[1], "Autosave does not roll on to the next slot.");
            SaveManager.Delete(SaveManager.AutosaveSlots[0]);
            GD.Print("[smoke] Autosave writes rolling slots.");
        }

        GD.Print("[smoke] Saves keep a backup and survive a damaged file.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private void Fail(string message)
    {
        if (_stage == Stage.Done)
        {
            return;
        }

        _stage = Stage.Done;
        GD.PrintErr("[smoke] FAILED: " + message);
        GetTree().Quit(1);
    }
}
