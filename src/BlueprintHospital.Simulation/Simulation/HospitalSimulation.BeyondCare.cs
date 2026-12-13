using BlueprintHospital.Simulation.Patients;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>A day's count of Career patients transferred out because the hospital couldn't treat them yet, by what was missing.</summary>
/// <param name="What">What the hospital was missing, e.g. "Acute Medicine", "X-ray Room", "blood tests".</param>
/// <param name="Level">The level that unlocks it (the current level or lower if it is unlocked but not built yet).</param>
public sealed record BeyondCareCount(string What, int Level, int Patients);

/// <summary>
/// Career patients the hospital can't treat yet. About one Career patient in ten comes with something the hospital
/// has no department, room or test for yet. They are triaged, seen and kept safe like anyone else, then transferred
/// to another hospital; the goals card counts them by what was missing, so the player can see what to unlock next.
/// </summary>
public sealed partial class HospitalSimulation
{
    private readonly List<(DateTime At, string What, int Level)> _beyondCareTransfers = new();

    /// <summary>
    /// How busy A&amp;E is, as a multiple of the arrival profile's usual day (about 34 patients). A Sandbox game's
    /// "Patients a day" choice; Career games use their level's rate instead and leave this at 1.
    /// </summary>
    public double PatientVolume { get; set; } = 1;

    /// <summary>Applies a Sandbox game's New Game choices to a hospital loaded ready-made (the example hospital).</summary>
    public void ApplySandboxChoices(double patientVolume, long? startingMoney, bool unlimitedMoney, DemandSwings? swings = null, bool? epidemics = null)
    {
        if (IsCareer || IsTutorial)
        {
            return;
        }

        if (swings is not null || epidemics is not null)
        {
            SetUpSwings(swings ?? SwingChoice, epidemics ?? EpidemicsChoice);
        }

        PatientVolume = patientVolume > 0 ? patientVolume : 1;
        if (startingMoney is { } money && money > Balance)
        {
            Balance = money;
        }

        UnlimitedMoney |= unlimitedMoney;
    }

    /// <summary>About how many A&amp;E patients a day a Career level brings (before seasons), rounded to 5.</summary>
    public double PatientsPerDayAt(Data.Models.LevelDefinition level) =>
        _arrivalProfile is null ? 0 : Math.Round(_arrivalProfile.HourlyArrivals.Sum() * level.ArrivalRate / 5) * 5;

    /// <summary>Patients transferred out today because the hospital couldn't treat them yet, most common first.</summary>
    public IReadOnlyList<BeyondCareCount> BeyondCareToday =>
        _beyondCareTransfers.Where(t => t.At.Date == Now.Date)
            .GroupBy(t => (t.What, t.Level))
            .Select(g => new BeyondCareCount(g.Key.What, g.Key.Level, g.Count()))
            .OrderByDescending(c => c.Patients).ThenBy(c => c.Level).ToList();

    /// <summary>Notes on a new Career arrival what the hospital is missing to treat them, if anything.</summary>
    private void MarkBeyondCare(Patient patient)
    {
        if (!IsCareer || patient.BeyondCare is not null || patient.Condition.IsMaternity || patient.Condition.IsPlanned || CanTreatNow(patient.Condition))
        {
            return;
        }

        var (level, what) = CareGap(patient.Condition);
        if (what.Length == 0)
        {
            return;
        }

        patient.BeyondCare = what;
        patient.BeyondCareLevel = level;
    }

    /// <summary>A patient the hospital still can't treat (the player may have built what they need since they came in).</summary>
    private bool NeedsBeyondCareTransfer(Patient patient) =>
        patient.BeyondCare is not null && IsCareer && !CanTreatNow(patient.Condition);

    /// <summary>Counts a transfer for the goals card, if it was one the hospital couldn't avoid yet.</summary>
    private void CountBeyondCareTransfer(Patient patient)
    {
        if (patient.BeyondCare is not { } what)
        {
            return;
        }

        _beyondCareTransfers.Add((Now, what, patient.BeyondCareLevel));
        _beyondCareTransfers.RemoveAll(t => t.At < Now.AddDays(-2));
    }
}
