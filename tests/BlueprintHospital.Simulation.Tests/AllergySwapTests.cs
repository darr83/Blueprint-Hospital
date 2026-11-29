using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.Staff;

namespace BlueprintHospital.Simulation.Tests;

/// <summary>Allergies on the record are checked when treatment is written up, not after the nurse has walked over with the drug.</summary>
public class AllergySwapTests
{
    private static Patient WristFractureAllergicTo(SimulationHarness h, params string[] groups)
    {
        var patient = h.Sim.SpawnPatient(ArrivalMethod.Ambulance, "wrist_fracture");
        ((List<string>)patient.AllergyGroups).AddRange(groups);
        h.RunUntil(() => patient.TreatmentPlan.Count > 0 || patient.Stage == PatientStage.Gone, TimeSpan.FromHours(6), "the wrist fracture's treatment to be planned");
        return patient;
    }

    [Fact]
    public void A_codeine_allergy_gets_a_safe_painkiller_instead_and_codeine_is_never_given()
    {
        var h = new SimulationHarness(71);
        var patient = WristFractureAllergicTo(h, "opioid");
        var meds = patient.TreatmentPlan.Select(r => r.Step.Medication).OfType<string>().ToList();

        Assert.DoesNotContain("codeine", meds);
        Assert.Contains("ibuprofen", meds);
        Assert.Contains("paracetamol", meds);
        Assert.Equal(meds.Count, meds.Distinct().Count());
        Assert.DoesNotContain(h.Sim.Tasks, t => t.PatientId == patient.Id && t.Label.Contains("codeine", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(patient.Timeline, t => t.Text.Contains("ibuprofen prescribed instead", StringComparison.Ordinal));
    }

    [Fact]
    public void With_no_safe_swap_left_the_drug_is_left_off_the_chart_and_no_one_is_sent_to_give_it()
    {
        // Opioid and NSAID allergies: paracetamol and gas and air are already on the plan, ibuprofen and morphine are out.
        var h = new SimulationHarness(72);
        var patient = WristFractureAllergicTo(h, "opioid", "nsaid");
        var codeine = patient.TreatmentPlan.Single(r => r.Step.Medication == "codeine");

        Assert.True(codeine.Withheld);
        Assert.True(codeine.Done);
        Assert.DoesNotContain(h.Sim.Tasks, t => t.PatientId == patient.Id && t.Label.Contains("codeine", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(patient.TreatmentPlan, r => r.Step.Medication is "ibuprofen" or "morphine");
    }

    [Fact]
    public void A_patient_being_treated_does_not_repeat_the_staff_members_task_label()
    {
        var h = new SimulationHarness(73);
        var patient = h.Sim.SpawnPatient(ArrivalMethod.Ambulance, "wrist_fracture");
        h.RunUntil(() => patient.BusyWithTaskId is not null, TimeSpan.FromHours(6), "a member of staff to be busy with the patient");
        var task = h.Sim.Tasks.First(t => t.Id == patient.BusyWithTaskId);
        var thought = h.Sim.ThoughtOf(patient);
        Assert.True(thought is null || !thought.Text.Contains(task.Label[..Math.Min(8, task.Label.Length)], StringComparison.Ordinal), thought?.Text);
    }
}
