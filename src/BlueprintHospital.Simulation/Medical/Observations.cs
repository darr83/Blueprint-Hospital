namespace BlueprintHospital.Simulation.Medical;

/// <summary>ACVPU consciousness scale used by NEWS2.</summary>
public enum Consciousness
{
    Alert,
    NewConfusion,
    Voice,
    Pain,
    Unresponsive,
}

/// <summary>A set of vital signs taken at one moment.</summary>
public sealed record Observations(
    int HeartRate,
    int SystolicBp,
    int DiastolicBp,
    int RespiratoryRate,
    int OxygenSaturation,
    double Temperature,
    Consciousness Consciousness,
    int PainScore,
    bool OnSupplementalOxygen = false,
    int? AgeYears = null)
{
    /// <summary>Under 12s are scored on children's bands (heart rate, breathing and blood pressure change with age).</summary>
    public bool IsChild => AgeYears is < News2.ChildBandsBelowAge;

    public string BloodPressure => $"{SystolicBp}/{DiastolicBp}";

    public override string ToString() =>
        $"HR {HeartRate}, BP {BloodPressure}, RR {RespiratoryRate}, SpO2 {OxygenSaturation}%, T {Temperature:0.0}°C, {Consciousness}, pain {PainScore}/10";
}

/// <summary>A NEWS2 score with the per-parameter breakdown.</summary>
public sealed record News2Score(int Total, int RespiratoryRate, int OxygenSaturation, int SupplementalOxygen, int SystolicBp, int HeartRate, int Consciousness, int Temperature)
{
    /// <summary>True if any single parameter scores 3 (a "red score"), which needs urgent review.</summary>
    public bool HasRedScore => new[] { RespiratoryRate, OxygenSaturation, SystolicBp, HeartRate, Consciousness, Temperature }.Any(s => s >= 3);

    public News2Risk Risk => Total >= 7 ? News2Risk.High
        : Total >= 5 ? News2Risk.Medium
        : HasRedScore ? News2Risk.LowMedium
        : News2Risk.Low;
}

public enum News2Risk
{
    Low,
    LowMedium,
    Medium,
    High,
}

/// <summary>
/// National Early Warning Score 2 (Royal College of Physicians, 2017), using SpO2 scale 1.
/// </summary>
public static class News2
{
    /// <summary>Under this age the heart rate, breathing rate and blood pressure are scored on children's bands.</summary>
    public const int ChildBandsBelowAge = 12;

    /// <summary>
    /// The NEWS2 score, or for a child under 12 the same 0-3 points per vital sign scored against what is normal for
    /// their age (a paediatric early warning score, as UK children's wards use), so a baby's heart rate of 150 or
    /// breathing rate of 40 is not counted as dangerous. The totals mean the same in both: 5+ medium risk, 7+ high.
    /// </summary>
    public static News2Score Calculate(Observations o)
    {
        if (o.AgeYears is { } age && age < ChildBandsBelowAge)
        {
            return CalculateChild(o, age);
        }

        var rr = o.RespiratoryRate switch
        {
            <= 8 => 3,
            <= 11 => 1,
            <= 20 => 0,
            <= 24 => 2,
            _ => 3,
        };

        var spo2 = o.OxygenSaturation switch
        {
            <= 91 => 3,
            <= 93 => 2,
            <= 95 => 1,
            _ => 0,
        };

        var air = o.OnSupplementalOxygen ? 2 : 0;

        var sbp = o.SystolicBp switch
        {
            <= 90 => 3,
            <= 100 => 2,
            <= 110 => 1,
            <= 219 => 0,
            _ => 3,
        };

        var pulse = o.HeartRate switch
        {
            <= 40 => 3,
            <= 50 => 1,
            <= 90 => 0,
            <= 110 => 1,
            <= 130 => 2,
            _ => 3,
        };

        var conscious = o.Consciousness == Consciousness.Alert ? 0 : 3;

        // Temperature bands are defined to one decimal place.
        var t = Math.Round(o.Temperature, 1);
        var temp = t switch
        {
            <= 35.0 => 3,
            <= 36.0 => 1,
            <= 38.0 => 0,
            <= 39.0 => 1,
            _ => 2,
        };

        return new News2Score(rr + spo2 + air + sbp + pulse + conscious + temp, rr, spo2, air, sbp, pulse, conscious, temp);
    }

    private static News2Score CalculateChild(Observations o, int age)
    {
        var (hr, rr, sbp) = age switch
        {
            < 1 => (Score(o.HeartRate, (80, 3), (100, 2), (109, 1), (160, 0), (170, 1), (180, 2), (int.MaxValue, 3)),
                    Score(o.RespiratoryRate, (20, 3), (29, 1), (45, 0), (50, 1), (60, 2), (int.MaxValue, 3)),
                    Score(o.SystolicBp, (60, 3), (69, 2), (74, 1), (int.MaxValue, 0))),
            < 5 => (Score(o.HeartRate, (70, 3), (89, 1), (140, 0), (150, 1), (170, 2), (int.MaxValue, 3)),
                    Score(o.RespiratoryRate, (15, 3), (19, 1), (35, 0), (40, 1), (50, 2), (int.MaxValue, 3)),
                    Score(o.SystolicBp, (65, 3), (74, 2), (79, 1), (int.MaxValue, 0))),
            _ => (Score(o.HeartRate, (60, 3), (69, 1), (120, 0), (130, 1), (150, 2), (int.MaxValue, 3)),
                  Score(o.RespiratoryRate, (12, 3), (15, 1), (25, 0), (30, 1), (40, 2), (int.MaxValue, 3)),
                  Score(o.SystolicBp, (75, 3), (84, 2), (89, 1), (int.MaxValue, 0))),
        };

        var adult = Calculate(o with { AgeYears = null });
        return new News2Score(rr + adult.OxygenSaturation + adult.SupplementalOxygen + sbp + hr + adult.Consciousness + adult.Temperature,
            rr, adult.OxygenSaturation, adult.SupplementalOxygen, sbp, hr, adult.Consciousness, adult.Temperature);
    }

    private static int Score(int value, params (int UpTo, int Points)[] bands) => bands.First(b => value <= b.UpTo).Points;

    /// <summary>The middle of the normal range for this person's age, to say whether a vital sign is high or low.</summary>
    public static (int HeartRate, int RespiratoryRate, int SystolicBp) Typical(Observations o) => o.AgeYears switch
    {
        < 1 => (135, 37, 85),
        < 5 => (115, 27, 90),
        < ChildBandsBelowAge => (95, 20, 100),
        _ => (90, 20, 200),
    };

    /// <summary>A systolic blood pressure low enough to be critical on its own (90 for an adult, lower for a child).</summary>
    public static bool CriticallyLowBp(Observations o) => o.SystolicBp <= (o.AgeYears switch
    {
        < 1 => 60,
        < 5 => 65,
        < ChildBandsBelowAge => 75,
        _ => 90,
    });

    /// <summary>How often observations should be repeated in A&amp;E for this score.</summary>
    public static TimeSpan ObservationInterval(News2Score score) => score.Risk switch
    {
        News2Risk.High => TimeSpan.FromMinutes(15),
        News2Risk.Medium => TimeSpan.FromMinutes(30),
        News2Risk.LowMedium => TimeSpan.FromMinutes(60),
        _ => TimeSpan.FromMinutes(120),
    };
}
