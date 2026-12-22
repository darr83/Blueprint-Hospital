using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Data;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.World;

namespace BlueprintHospital.Simulation.Tests;

/// <summary>Mental health stage 4: the activity room and occupational therapists, the quiet room, and psychologists' talking therapy.</summary>
public class MentalHealthExtrasTests
{
    private static readonly GridRect B = StarterSite.MainBuildingFootprint;

    /// <summary>A west wing: a corridor with the assessment room and a mental health ward, a lounge, an activity room and a quiet room, fully staffed.</summary>
    private static SimulationHarness Wing(int seed, bool activity = true, bool quiet = true)
    {
        var h = new SimulationHarness(seed);
        h.Sim.AdjustBalance(5_000_000);
        Build(h.Sim.UnlockDepartment(HospitalSimulation.MentalHealthDepartmentId), "unlock");
        Build(h.Sim.ExtendBuilding(new GridRect(B.X - 40, B.Y, 40, 34)), "extension");
        Build(h.Sim.BuildRoom(new RoomPlan("corridor", new GridRect(B.X - 40, B.Y + 12, 44, 6), WallSide.South)), "corridor");
        Build(h.Sim.BuildRoom(h.Sim.AutoPlan("mental_health_assessment_room", new GridRect(B.X - 40, B.Y + 18, 8, 8))), "assessment room");
        Build(h.Sim.BuildRoom(h.Sim.AutoPlan("mental_health_ward", new GridRect(B.X - 31, B.Y + 18, 30, 11))), "ward");
        Build(h.Sim.BuildRoom(new RoomPlan("mental_health_lounge", new GridRect(B.X - 40, B.Y, 14, 12), WallSide.South)), "lounge");
        if (activity)
        {
            Build(h.Sim.BuildRoom(new RoomPlan("mental_health_activity_room", new GridRect(B.X - 26, B.Y, 12, 12), WallSide.South)), "activity room");
        }

        if (quiet)
        {
            Build(h.Sim.BuildRoom(new RoomPlan("mental_health_quiet_room", new GridRect(B.X - 14, B.Y + 4, 8, 8), WallSide.South)), "quiet room");
        }

        h.StaffToRecommended();
        return h;
    }

    private static void Build(BuildCheck result, string what) => Assert.True(result.CanBuild, $"{what}: {string.Join("; ", result.Problems)}");

    private static CareSpace Ward(SimulationHarness h) => h.Sim.Wards.Single(h.Sim.IsMentalHealthWard);

    private static Patient Admit(SimulationHarness h, string condition, int age)
    {
        var patient = h.Sim.SpawnPatient(ArrivalMethod.WalkIn, condition, age);
        h.RunUntil(() => patient.Stage == PatientStage.OnWard && patient.Wellbeing is not null, TimeSpan.FromHours(24), $"{condition} to be admitted");
        return patient;
    }

    [Fact]
    public void The_new_rooms_and_staff_exist_and_are_recommended_by_day()
    {
        var db = GameDatabase.Load(new FileSystemDataSource(TestData.GameDataDirectory()));
        Assert.Equal(CareSpaceKind.MentalHealthActivityRoom, db.RoomTemplates["mental_health_activity_room"].Kind);
        Assert.Equal(CareSpaceKind.MentalHealthQuietRoom, db.RoomTemplates["mental_health_quiet_room"].Kind);
        Assert.NotEmpty(StaffGrades.For(StaffRole.OccupationalTherapist));
        Assert.NotEmpty(StaffGrades.For(StaffRole.Psychologist));

        var h = Wing(1);
        var ward = Ward(h);
        var activity = h.Sim.ActivityRooms.Single();
        Assert.True(activity.Seats.Count > 0, "The activity room has no seats.");
        Assert.True(h.Sim.QuietRooms.Single().Seats.Count > 0, "The quiet room has no seats.");
        var needs = h.Sim.RecommendedStaffing();
        Assert.Contains(needs, n => n.RoomId == activity.Id && n.Role == StaffRole.OccupationalTherapist && n.Shift == StaffShift.Day);
        Assert.DoesNotContain(needs, n => n.Role is StaffRole.OccupationalTherapist or StaffRole.Psychologist && n.Shift == StaffShift.Night);
        Assert.Contains(needs, n => n.RoomId == ward.Id && n.Role == StaffRole.Psychologist);
        Assert.Contains(h.Sim.PostingsFor(StaffRole.Psychologist), p => p.RoomId == ward.Id);
        Assert.Contains(h.Sim.PostingsFor(StaffRole.OccupationalTherapist), p => p.RoomId == activity.Id);
        Assert.Contains(h.Sim.Staff, s => s.Role == StaffRole.OccupationalTherapist && s.BaseRoomId == activity.Id);
        Assert.Empty(h.Sim.ActivityRoomProblems(activity));
    }

    [Fact]
    public void The_activity_room_runs_groups_only_by_day_with_its_occupational_therapist()
    {
        var h = Wing(2);
        var activity = h.Sim.ActivityRooms.Single();
        h.RunUntil(() => h.Sim.Now.Hour == 10, TimeSpan.FromDays(1), "10 in the morning");
        Assert.True(h.Sim.IsActivityRoomOpen(activity));
        h.RunUntil(() => h.Sim.Now.Hour == 18, TimeSpan.FromDays(1), "6 in the evening");
        Assert.False(h.Sim.IsActivityRoomOpen(activity));

        var bare = Wing(3, activity: true, quiet: false);
        var room = bare.Sim.ActivityRooms.Single();
        foreach (var ot in bare.Sim.Staff.Where(s => s.Role == StaffRole.OccupationalTherapist).ToList())
        {
            bare.Sim.Fire(ot.Id);
        }

        bare.RunUntil(() => bare.Sim.Now.Hour == 11, TimeSpan.FromDays(1), "11 in the morning");
        Assert.False(bare.Sim.IsActivityRoomOpen(room));
        Assert.Contains("an occupational therapist posted to it", bare.Sim.ActivityRoomProblems(room));
    }

    [Fact]
    public void Patients_join_groups_in_the_activity_room()
    {
        var h = Wing(4, quiet: false);
        var patients = new[] { ("severe_depression", 40), ("mania", 30), ("first_episode_psychosis", 28) }.Select(c => Admit(h, c.Item1, c.Item2)).ToList();
        h.RunUntil(() => patients.Any(p => h.Journey(p).Contains("group in")), TimeSpan.FromDays(4), "a patient to join a group");
        Assert.Contains(patients, p => h.Journey(p).Contains("group in"));
    }

    [Fact]
    public void Unsettled_patients_use_the_quiet_room()
    {
        var h = Wing(5, activity: false);
        var patients = new[] { ("severe_depression", 40), ("mania", 30), ("first_episode_psychosis", 28) }.Select(c => Admit(h, c.Item1, c.Item2)).ToList();
        foreach (var p in patients)
        {
            // Unsettled, but not so distressed that someone has to stay with them.
            p.Wellbeing = 0.45;
            p.ObservationLevel = ObservationLevel.Intermittent;
        }

        h.RunUntil(() => patients.Any(p => h.Journey(p).Contains("quiet room")), TimeSpan.FromDays(3), "an unsettled patient to use the quiet room");
    }

    [Fact]
    public void Psychologists_give_talking_therapy_by_day()
    {
        var h = Wing(6, activity: false, quiet: false);
        var patient = Admit(h, "severe_depression", 40);
        h.RunUntil(() => patient.LastTalkingTherapyAt is not null || patient.Stage == PatientStage.Gone, TimeSpan.FromDays(3), "a talking therapy session");
        Assert.NotNull(patient.LastTalkingTherapyAt);
        Assert.InRange(patient.LastTalkingTherapyAt!.Value.Hour, HospitalSimulation.ActivityGroupsFrom, HospitalSimulation.ActivityGroupsUntil);
        Assert.Contains("Talking therapy with", h.Journey(patient));

        // Saved and loaded.
        var json = SaveSerializer.Serialize(new SaveGame { Clock = h.Clock.CaptureState(), Layout = h.Sim.CaptureLayout(), People = h.Sim.CapturePeople() });
        var save = SaveSerializer.Deserialize(json);
        var to = new SimulationHarness(seed: 99);
        to.Clock.RestoreState(save.Clock);
        to.Sim.RestoreLayout(save.Layout!);
        to.Sim.RestorePeople(save.People!);
        Assert.Equal(patient.LastTalkingTherapyAt, to.Sim.Patients.Concat(to.Sim.DepartedPatients).Single(p => p.Id == patient.Id).LastTalkingTherapyAt);
    }

    [Fact]
    public void Without_a_psychologist_there_is_no_talking_therapy_and_the_ward_still_works()
    {
        var h = Wing(7, activity: false, quiet: false);
        foreach (var psychologist in h.Sim.Staff.Where(s => s.Role == StaffRole.Psychologist).ToList())
        {
            h.Sim.Fire(psychologist.Id);
        }

        var patient = Admit(h, "severe_depression", 40);
        h.RunUntil(() => patient.Stage == PatientStage.Gone, TimeSpan.FromDays(14), "the patient to go home");
        Assert.Null(patient.LastTalkingTherapyAt);
        Assert.DoesNotContain(h.Sim.Tasks, t => t.Kind == TaskKind.TalkingTherapy);
    }
}
