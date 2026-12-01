using BlueprintHospital.Simulation.Data;
using BlueprintHospital.Simulation.Medical;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Simulation;

namespace BlueprintHospital.Simulation.Tests;

/// <summary>Children are scored, triaged and dosed for their age, not as small adults.</summary>
public class ChildrenScoringTests
{
    private static GameDatabase Database => GameDatabase.Load(new FileSystemDataSource(TestData.GameDataDirectory()));

    private static Observations Obs(int hr, int rr, int sbp, int? age, double temp = 37.0, int spo2 = 98) =>
        new(hr, sbp, sbp - 35, rr, spo2, temp, Consciousness.Alert, 1, AgeYears: age);

    [Fact]
    public void A_babys_normal_heart_and_breathing_rates_are_not_scored_as_danger()
    {
        var baby = Obs(hr: 150, rr: 40, sbp: 85, age: 0);
        Assert.Equal(0, News2.Calculate(baby).Total);

        // The same numbers in an adult are an emergency.
        Assert.True(News2.Calculate(baby with { AgeYears = 40 }).Total >= 7);
        Assert.True(News2.Calculate(baby with { AgeYears = null }).Total >= 7);
    }

    [Fact]
    public void A_really_sick_baby_still_scores_high()
    {
        var septic = Obs(hr: 195, rr: 65, sbp: 58, age: 0, temp: 39.5, spo2: 92);
        Assert.Equal(News2Risk.High, News2.Calculate(septic).Risk);
        Assert.True(News2.Calculate(Obs(hr: 185, rr: 55, sbp: 85, age: 0)).Total >= 5);
    }

    [Theory]
    [InlineData(3, 120, 30, 90)]
    [InlineData(8, 100, 22, 100)]
    public void Normal_obs_for_a_young_child_score_nothing(int age, int hr, int rr, int sbp) =>
        Assert.Equal(0, News2.Calculate(Obs(hr, rr, sbp, age)).Total);

    [Fact]
    public void Twelve_and_over_are_scored_on_adult_bands()
    {
        var o = Obs(hr: 120, rr: 26, sbp: 100, age: 12);
        Assert.Equal(News2.Calculate(o with { AgeYears = null }), News2.Calculate(o));
    }

    [Fact]
    public void A_baby_with_a_normal_blood_pressure_for_their_age_is_not_triaged_red()
    {
        var decision = TriageSystem.Assess(Obs(hr: 150, rr: 38, sbp: 82, age: 0), Array.Empty<string>(), Database);
        Assert.NotEqual(TriageCategory.Red, decision.Category);
    }

    [Fact]
    public void A_baby_with_a_urine_infection_does_not_keep_a_red_monitor_and_gets_a_childs_dose()
    {
        var h = new SimulationHarness(31);
        var baby = h.Sim.SpawnPatient(ArrivalMethod.WalkIn, "infant_uti", age: 0);
        Assert.True(baby.BaselineObservations.IsChild);
        h.RunUntil(() => baby.TreatmentPlan.Any(r => r.Done) || baby.Stage == PatientStage.Gone, TimeSpan.FromHours(8), "the baby's first medicine");

        Assert.False(baby.MonitorRed, h.Journey(baby));
        Assert.DoesNotContain(baby.Timeline, t => t.Text.Contains(" 1.2 g", StringComparison.Ordinal) || t.Text.Contains("Paracetamol 1 g", StringComparison.Ordinal));
        Assert.Contains(baby.Timeline, t => t.Text.Contains("mg/kg", StringComparison.Ordinal));
    }

    [Fact]
    public void Children_get_childrens_doses_and_adults_the_usual_dose()
    {
        var paracetamol = Database.Medications["paracetamol"];
        Assert.Equal("15 mg/kg", paracetamol.DoseFor(4));
        Assert.Equal(paracetamol.TypicalDose, paracetamol.DoseFor(30));
        Assert.Equal(Database.Medications["entonox"].TypicalDose, Database.Medications["entonox"].DoseFor(6));
    }

    [Fact]
    public void A_child_under_12_with_a_broken_wrist_is_never_given_codeine()
    {
        var h = new SimulationHarness(74);
        var child = h.Sim.SpawnPatient(ArrivalMethod.Ambulance, "wrist_fracture", age: 8);
        h.RunUntil(() => child.TreatmentPlan.Count > 0 || child.Stage == PatientStage.Gone, TimeSpan.FromHours(6), "the wrist fracture's treatment to be planned");

        Assert.DoesNotContain(child.TreatmentPlan, r => r.Step.Medication == "codeine" && !r.Withheld);
        Assert.DoesNotContain(h.Sim.Tasks, t => t.PatientId == child.Id && t.Label.Contains("codeine", StringComparison.OrdinalIgnoreCase));
        h.RunFor(TimeSpan.FromHours(3));
        Assert.DoesNotContain(child.Timeline, t => t.Text.StartsWith("Codeine", StringComparison.Ordinal) && t.Text.Contains("given by", StringComparison.Ordinal));
    }

    [Fact]
    public void Physio_is_only_booked_in_the_daytime()
    {
        Assert.True(HospitalSimulation.PhysioFirstHour >= 8);
        Assert.True(HospitalSimulation.PhysioLastHour <= 18);
    }
}

/// <summary>In a busy A&amp;E, jobs for the least urgent patients still get done in the end.</summary>
public class TaskStarvationTests
{
    [Fact]
    public void A_busy_department_does_not_leave_minor_jobs_waiting_all_day()
    {
        // The starter A&E with half as many patients again as usual: before the fix, minors patients
        // waited over ten hours in a cubicle for a urine dipstick while nurses did repeat obs on Amber patients.
        var h = new SimulationHarness(seed: 1, arrivals: true, start: new DateTime(2027, 1, 4, 8, 0, 0), arrivalMultiplier: 1.5, seasons: true, incidents: Simulation.MajorIncidentFrequency.Realistic);
        var longest = TimeSpan.Zero;
        string? worst = null;
        for (var halfHour = 0; halfHour < 60; halfHour++)
        {
            h.RunFor(TimeSpan.FromMinutes(30));
            foreach (var task in h.Sim.Tasks.Where(t => !t.Started && t.Kind is not (Staff.TaskKind.Register or Staff.TaskKind.Surgery)))
            {
                var waited = h.Clock.Now - task.CreatedAt;
                if (waited > longest)
                {
                    longest = waited;
                    worst = $"{task.Label} for patient {task.PatientId}";
                }
            }
        }

        Assert.True(longest < TimeSpan.FromHours(5), $"{worst} waited {longest.TotalHours:0.0} hours.");
    }
}
