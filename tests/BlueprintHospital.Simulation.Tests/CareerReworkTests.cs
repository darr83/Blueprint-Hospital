using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.World;

namespace BlueprintHospital.Simulation.Tests;

/// <summary>
/// The reworked Career: an empty plot to start, nine in ten patients the hospital can treat (the rest are seen and
/// transferred out, and counted by what was missing), tests that unlock level by level, many more patients, and old
/// Career saves moving to the matching new level. Also the Sandbox choices of money and patients a day.
/// </summary>
public class CareerReworkTests
{
    private static void Build(SimulationHarness h, string template, GridRect rect)
    {
        var result = h.Sim.BuildRoom(h.Sim.AutoPlan(template, rect));
        Assert.True(result.CanBuild, $"{template}: " + string.Join("; ", result.Problems));
    }

    /// <summary>The tutorial's small A&amp;E: waiting room, corridor, desk, doors, triage and two minors cubicles.</summary>
    private static void BuildSmallEmergency(SimulationHarness h)
    {
        var sim = h.Sim;
        Build(h, "waiting_room", TutorialGuide.Spots.WaitingRoom);
        var corridor = sim.BuildRoom(new RoomPlan("corridor", TutorialGuide.Spots.Corridor, WallSide.South));
        Assert.True(corridor.CanBuild, string.Join("; ", corridor.Problems));
        var room = sim.SpacesOfKind(CareSpaceKind.Waiting).Single();
        Assert.True(sim.PlaceReceptionDesk(room.Id, TutorialGuide.Spots.Desk, WallSide.South).CanBuild);
        Assert.True(sim.PlaceWaitingDoor(room.Id, TutorialGuide.Spots.EntranceDoor).CanBuild);
        Assert.True(sim.PlaceWaitingDoor(room.Id, TutorialGuide.Spots.InnerDoor).CanBuild);
        Build(h, "triage_room", TutorialGuide.Spots.Triage);
        Build(h, "minors_cubicle", TutorialGuide.Spots.Minors1);
        Build(h, "minors_cubicle", TutorialGuide.Spots.Minors2);
    }

    [Fact]
    public void The_starting_money_builds_and_staffs_a_small_a_and_e_with_some_left_over()
    {
        var h = new SimulationHarness(seed: 8, arrivals: true, type: GameType.Career, startWith: StartingHospital.EmptyBuilding);
        BuildSmallEmergency(h);
        Assert.NotEmpty(h.Sim.HireForShortages());

        Assert.True(h.Sim.IsEmergencyOpen, string.Join(", ", h.Sim.ClosedReasons));
        Assert.True(h.Sim.Goals[0].Done);
        Assert.True(h.Sim.Balance >= 100_000, $"Only £{h.Sim.Balance:N0} left after building a small A&E.");

        // Busier than the old walk-in centre: about 50 patients a day.
        h.RunFor(TimeSpan.FromHours(24));
        var came = h.Sim.Patients.Count() + h.Sim.DepartedPatients.Count;
        Assert.InRange(came, 30, 80);
    }

    [Fact]
    public void Patients_the_hospital_cannot_treat_yet_are_seen_then_transferred_and_counted()
    {
        var h = new SimulationHarness(seed: 12, type: GameType.Career);
        h.StaffToRecommended();

        // A broken wrist needs an X-ray room, which a walk-in centre doesn't have.
        var patient = h.Sim.SpawnPatient(ArrivalMethod.WalkIn, "wrist_fracture", age: 40);
        Assert.Equal("an X-ray room", patient.BeyondCare);
        Assert.Equal(2, patient.BeyondCareLevel);

        h.RunUntil(() => patient.LeftAt is not null, TimeSpan.FromHours(12), "the patient to leave");
        Assert.Equal(PatientOutcome.Transferred, patient.Outcome);
        Assert.NotNull(patient.FirstSeenByDoctorAt);
        var count = Assert.Single(h.Sim.BeyondCareToday);
        Assert.Equal(1, count.Patients);
        Assert.Equal(2, count.Level);

        // A sprain needs nothing more, so isn't marked.
        Assert.Null(h.Sim.SpawnPatient(ArrivalMethod.WalkIn, "ankle_sprain", age: 30).BeyondCare);
    }

    [Fact]
    public void Blood_tests_unlock_with_the_emergency_department()
    {
        var h = new SimulationHarness(type: GameType.Career);
        var fbc = h.Database.Investigations["full_blood_count"];
        Assert.False(h.Sim.IsTestUnlocked(fbc.Id));
        Assert.False(h.Sim.CanDo(fbc));
        Assert.True(h.Sim.CanDo(h.Database.Investigations["urine_dipstick"]));
        Assert.Equal("blood tests", h.Sim.CareGap(h.Database.Conditions["cellulitis"]).What);

        h.Sim.SetLevel(3);
        Assert.True(h.Sim.CanDo(fbc));
        Assert.True(h.Sim.CanTreatNow(h.Database.Conditions["cellulitis"]));

        // Sandbox games can do every test.
        Assert.True(new SimulationHarness().Sim.CanDo(fbc));
    }

    [Fact]
    public void Each_level_is_busier_than_the_one_before_from_about_50_to_200_patients_a_day()
    {
        var db = new SimulationHarness().Database;
        var day = db.Arrivals.Values.First(a => a.Department == "emergency").HourlyArrivals.Sum();
        var perDay = db.Levels.Select(l => l.ArrivalRate * day).ToList();
        Assert.InRange(perDay[0], 45, 55);
        Assert.InRange(perDay[^1], 190, 210);
        Assert.All(perDay.Zip(perDay.Skip(1)), p => Assert.True(p.Second > p.First, $"{p.First:0} then {p.Second:0}"));
    }

    [Fact]
    public void An_old_career_save_moves_to_the_matching_new_level()
    {
        var from = new SimulationHarness(type: GameType.Career);
        from.Sim.SetLevel(4);
        var json = SaveSerializer.Serialize(new SaveGame
        {
            Clock = from.Clock.CaptureState(),
            Layout = from.Sim.CaptureLayout(),
            People = from.Sim.CapturePeople(),
        });

        // As the old 10-level Career saved it: on old level 4 (Acute Medicine), with no level set.
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var progression = node["people"]!["progression"]!.AsObject();
        progression["level"] = 4;
        progression.Remove("level_set");
        var old = SaveSerializer.Deserialize(node.ToJsonString());

        var to = new SimulationHarness(seed: 99);
        to.Clock.RestoreState(old.Clock);
        to.Sim.RestoreLayout(old.Layout!);
        to.Sim.RestorePeople(old.People!);
        Assert.True(to.Sim.IsCareer);
        Assert.Equal(5, to.Sim.Level);
        Assert.Equal("Acute Medicine", to.Sim.CurrentLevel!.Name);
        to.RunFor(TimeSpan.FromMinutes(5));
        Assert.Equal(HospitalSimulation.CurrentLevelSet, to.Sim.CapturePeople().Progression!.LevelSet);
        Assert.Equal(5, to.Sim.Level);

        Assert.Equal(13, HospitalSimulation.NewLevelForOldLevel(9));
        Assert.Equal(15, HospitalSimulation.NewLevelForOldLevel(10));
    }

    [Fact]
    public void Sandbox_patients_a_day_and_rich_start_are_kept_with_the_save()
    {
        var events = new EventBus();
        var h = new SimulationHarness();
        var sim = new HospitalSimulation(h.Database, new SimulationClock(events, new DateTime(2027, 1, 4, 10, 0, 0)), events, StarterSite.Create(), new SimulationOptions
        {
            Start = StartingHospital.EmptyBuilding,
            PatientVolume = 6,
            StartingMoney = 5_000_000,
        });
        Assert.Equal(6, sim.PatientVolume);
        Assert.Equal(5_000_000, sim.Balance);

        var to = new SimulationHarness();
        to.Sim.RestorePeople(sim.CapturePeople());
        Assert.Equal(6, to.Sim.PatientVolume);
    }
}
