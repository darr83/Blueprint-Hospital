using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Medical;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.World;
using Xunit.Abstractions;

namespace BlueprintHospital.Simulation.Tests;

/// <summary>
/// The balance pass of 2026-12-22: the changes that stop a busy A&amp;E from tipping into a spiral of waits and
/// deaths once Career reaches 120 or more patients a day.
/// </summary>
public class BalanceTests(ITestOutputHelper output)
{
    private static readonly GridRect B = StarterSite.MainBuildingFootprint;

    [Fact]
    public void Healthcare_assistants_take_routine_observations_when_no_nurse_is_free()
    {
        var h = new SimulationHarness(seed: 31);
        h.StaffToRecommended();
        var patient = h.Sim.SpawnPatient(ArrivalMethod.WalkIn, "cellulitis");
        h.RunUntil(() => patient.Stage == PatientStage.InTreatmentSpace && patient.Triage.HasValue, TimeSpan.FromHours(3), "a cubicle");
        Assert.NotEqual(TriageCategory.Red, patient.Triage);

        // No nurses left: only the healthcare assistants can do the repeat observations.
        foreach (var nurse in h.Sim.Staff.Where(s => s.Role == StaffRole.Nurse).ToList())
        {
            h.Sim.Fire(nurse.Id);
        }

        var before = patient.LastObservationsAt;
        h.RunFor(TimeSpan.FromHours(4));
        output.WriteLine(h.Journey(patient));
        Assert.True(patient.LastObservationsAt > before, "Nobody repeated the observations.");
    }

    [Fact]
    public void A_stable_amber_patient_starts_in_a_free_minors_cubicle_when_majors_is_full()
    {
        var h = new SimulationHarness(seed: 32);
        h.StaffToRecommended();
        foreach (var space in h.Sim.Spaces.Where(s => s.Kind is CareSpaceKind.Majors or CareSpaceKind.Resus))
        {
            space.OccupantId = -1;
        }

        var amber = Enumerable.Range(0, 20)
            .Select(_ => h.Sim.SpawnPatient(ArrivalMethod.WalkIn, "renal_colic"))
            .ToList();
        h.RunFor(TimeSpan.FromHours(3));

        var stable = amber.Where(p => p.Triage == TriageCategory.Amber && p.CareSpaceId is { } id && h.Sim.Spaces.First(s => s.Id == id).Kind == CareSpaceKind.Minors).ToList();
        output.WriteLine(string.Join(Environment.NewLine, amber.Select(p => $"{p.FullName}: {p.Triage} {p.Stage} {p.CareSpaceId}")));
        Assert.NotEmpty(stable);
    }

    [Fact]
    public void Ward_stays_are_shortened_so_beds_turn_over()
    {
        var h = new SimulationHarness(seed: 5);
        Assert.True(h.Sim.ExtendBuilding(new GridRect(B.X - 30, B.Y, 30, 34)).CanBuild);
        Assert.True(h.Sim.BuildRoom(new RoomPlan("corridor", new GridRect(B.X - 30, B.Y + 9, 34, 8), WallSide.South)).CanBuild);
        Assert.True(h.Sim.BuildRoom(h.Sim.AutoPlan("medical_ward", new GridRect(B.X - 30, B.Y + 17, 26, 15))).CanBuild);
        h.StaffToRecommended();

        var patient = h.Sim.SpawnPatient(ArrivalMethod.Ambulance, "community_acquired_pneumonia");
        h.RunUntil(() => patient.Stage is PatientStage.OnWard or PatientStage.Gone, TimeSpan.FromHours(12), "the ward");
        Assert.True(patient.Stage == PatientStage.OnWard, h.Journey(patient));

        // Pneumonia's data says 30 to 96 hours; the game uses a share of that.
        var planned = (patient.DischargeDueAt!.Value - patient.AdmittedAt!.Value).TotalHours - patient.ExtraStayHours;
        Assert.InRange(planned, (30 * HospitalSimulation.WardStayScale) - 1, (96 * HospitalSimulation.WardStayScale) + 1);
    }

    [Fact]
    public void The_recommended_team_has_a_nurse_for_every_three_aande_spaces_and_fewer_porters()
    {
        var h = new SimulationHarness();
        var places = h.Sim.Spaces.Where(s => s.IsTreatmentSpace).Sum(s => s.Places);
        var triage = h.Sim.Spaces.Count(s => s.Kind == CareSpaceKind.Triage);
        var nurses = h.Sim.RecommendedStaffing().Where(n => n.Role == StaffRole.Nurse && n.RoomId is null && n.Shift == StaffShift.Day).Sum(n => n.Recommended);
        Assert.Equal(Math.Max(2, triage + (int)Math.Ceiling(places / 3.0)), nurses);

        var movesTo = h.Sim.Spaces.Count(s => s.IsWard || (s.IsServiceRoom && s.Kind != CareSpaceKind.Pharmacy));
        var porters = h.Sim.RecommendedStaffing().Where(n => n.Role == StaffRole.Porter && n.Shift == StaffShift.Day).Sum(n => n.Recommended);
        Assert.Equal(1 + (int)Math.Ceiling(movesTo / 4.0), porters);
    }

    [Fact]
    public void One_search_gives_the_same_walking_distances_as_a_path_per_walker()
    {
        var h = new SimulationHarness(seed: 33);
        h.Sim.AddFloor();
        var nav = h.Sim.Nav;
        var goal = h.Sim.Spaces.First(s => s.Kind == CareSpaceKind.Resus).PatientSpot;
        var field = nav.StepsTo(goal);
        var random = new Random(4);
        var checkedTiles = 0;
        for (var i = 0; i < 4000 && checkedTiles < 150; i++)
        {
            var from = new GridCoord(random.Next(nav.Width), random.Next(nav.Length));
            if (!nav.IsWalkable(from))
            {
                continue;
            }

            checkedTiles++;
            Assert.Equal(nav.FindPath(from, goal).Count, field.From(from));
        }

        Assert.True(checkedTiles > 50);
    }

    [Fact]
    public void Staff_arrive_for_their_shift_over_the_first_two_minutes()
    {
        var h = new SimulationHarness(seed: 34, start: new DateTime(2027, 1, 4, 19, 59, 0));
        h.StaffToRecommended();
        var night = h.Sim.Staff.Where(s => s.Shift == StaffShift.Night).ToList();
        h.RunFor(TimeSpan.FromSeconds(61));
        var early = night.Count(s => s.IsOnDuty);
        h.RunFor(TimeSpan.FromMinutes(2));
        Assert.InRange(early, 1, night.Count - 1);
        Assert.All(night, s => Assert.True(s.IsOnDuty, s.Name));
    }
}
