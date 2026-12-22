using BlueprintHospital.Simulation.World;
using BlueprintHospital.Simulation.Agents;
using BlueprintHospital.Simulation.Data.Models;
using BlueprintHospital.Simulation.Medical;

namespace BlueprintHospital.Simulation.Patients;

public enum Sex
{
    Female,
    Male,
}

public enum ArrivalMethod
{
    WalkIn,
    Ambulance,
}

/// <summary>Where a patient is in their A&amp;E journey.</summary>
public enum PatientStage
{
    WalkingIn,
    WaitingToRegister,
    WaitingForTriage,
    InAmbulanceQueue,
    WaitingForSpace,
    InTreatmentSpace,
    AwaitingTransfer,

    /// <summary>Treated in A&amp;E and referred for admission; waiting in their cubicle for a ward bed.</summary>
    AwaitingBed,

    /// <summary>Admitted to a ward bed.</summary>
    OnWard,

    /// <summary>Treated in A&amp;E and waiting in their cubicle for theatre.</summary>
    AwaitingSurgery,
    Leaving,
    Gone,
}

/// <summary>How a patient gets about: on their own feet, in a wheelchair, or lying on a trolley.</summary>
public enum Mobility
{
    Walking,
    Wheelchair,
    Trolley,
}

public enum PatientOutcome
{
    None,
    Discharged,
    Transferred,
    Admitted,
    LeftWithoutBeingSeen,
    Died,
}

public sealed record TimelineEntry(DateTime Time, string Text, bool Important = false);

public enum InvestigationStatus
{
    Requested,
    SampleTaken,
    Resulted,
}

/// <summary>An investigation ordered for a patient and, once back, its result.</summary>
public sealed class InvestigationOrder
{
    public required string InvestigationId { get; init; }

    public required DateTime RequestedAt { get; init; }

    public InvestigationStatus Status { get; set; } = InvestigationStatus.Requested;

    public DateTime? SampleTakenAt { get; set; }

    public DateTime? ResultDueAt { get; set; }

    public DateTime? ResultedAt { get; set; }

    public bool Abnormal { get; set; }

    public double? Value { get; set; }

    public string Summary { get; set; } = string.Empty;

    /// <summary>True once the doctor has seen this result.</summary>
    public bool Reviewed { get; set; }
}

/// <summary>A patient's working diagnosis, set by a doctor. May be wrong.</summary>
public sealed record Diagnosis(string ConditionId, double Confidence, DateTime MadeAt, int DoctorId);

/// <summary>A treatment step planned or given.</summary>
public sealed class TreatmentRecord
{
    public required TreatmentStep Step { get; init; }

    public bool Done { get; set; }

    public bool Withheld { get; set; }

    public string Note { get; set; } = string.Empty;
}

/// <summary>
/// One patient: who they are, their hidden condition and physiology, and their medical record.
/// The player and staff see only what has been observed or tested.
/// </summary>
public sealed class Patient : Agent
{
    private readonly List<TimelineEntry> _timeline = new();
    private readonly List<(DateTime Time, Observations Obs, News2Score News2)> _observationHistory = new();

    public required string HospitalNumber { get; init; }

    public required string FirstName { get; set; }

    public required string Surname { get; set; }

    public string FullName => $"{FirstName} {Surname}";

    public required Sex Sex { get; init; }

    public required DateTime DateOfBirth { get; init; }

    public int AgeAt(DateTime date) => date.Year - DateOfBirth.Year - (date.DayOfYear < DateOfBirth.DayOfYear ? 1 : 0);

    public required int Age { get; init; }

    /// <summary>How happy they are, from 0 (miserable) to 1 (cheerful). Visits lift it a little; it drifts back to 0.6.</summary>
    public double Happiness { get; set; } = 0.6;

    /// <summary>How many visitors have come to see them on the ward.</summary>
    public int VisitsReceived { get; set; }

    /// <summary>
    /// On a mental health ward: how settled they are, from 0 (very distressed) to 1 (settled and ready for home).
    /// Null for everyone else. It shows on the bed's monitor instead of the NEWS2 colour (see <see cref="MonitorColour"/>).
    /// </summary>
    public double? Wellbeing { get; set; }

    /// <summary>On a mental health ward: how closely staff watch them. The top two levels need someone with them all the time.</summary>
    public ObservationLevel ObservationLevel { get; set; }

    /// <summary>When the next routine observation check is due (general and intermittent observations).</summary>
    public DateTime? NextObsCheckAt { get; set; }

    /// <summary>When the psychiatrist last reviewed them on the ward.</summary>
    public DateTime? LastMentalHealthReviewAt { get; set; }

    /// <summary>When a psychologist last gave them a talking therapy session on the ward.</summary>
    public DateTime? LastTalkingTherapyAt { get; set; }

    /// <summary>After an overdose: the liaison team have seen them on the ward, so they can go home.</summary>
    public bool LiaisonReviewed { get; set; }

    /// <summary>Brought in by the police under Section 136 of the Mental Health Act (a place of safety for up to 24 hours).</summary>
    public bool Section136 { get; set; }

    /// <summary>Was handed over in a Section 136 suite (the police have left); they wait there until they go to a ward or home.</summary>
    public bool InSection136Suite { get; set; }

    /// <summary>Their Section 136 ran past 24 hours without a Mental Health Act assessment (counted once).</summary>
    public bool Section136Overran { get; set; }

    /// <summary>Where they are with the Mental Health Act.</summary>
    public MentalHealthActStatus MentalHealthAct { get; set; }

    /// <summary>When the AMHP is due, while one is on the way.</summary>
    public DateTime? AmhpDueAt { get; set; }

    /// <summary>Detained under Section 2 of the Mental Health Act.</summary>
    public bool Detained => MentalHealthAct == MentalHealthActStatus.Detained;

    /// <summary>The wellbeing band they are in, on a mental health ward.</summary>
    public WellbeingBand? WellbeingBand => Wellbeing is { } w ? BandFor(w) : null;

    /// <summary>Settled from 0.6, unsettled from 0.3, distressed below that.</summary>
    public static WellbeingBand BandFor(double wellbeing) =>
        wellbeing >= SettledWellbeing ? Patients.WellbeingBand.Settled : wellbeing >= UnsettledWellbeing ? Patients.WellbeingBand.Unsettled : Patients.WellbeingBand.Distressed;

    public const double SettledWellbeing = 0.6;

    public const double UnsettledWellbeing = 0.3;

    /// <summary>Minutes spent on a trolley in the corridor over the whole visit (for their feedback).</summary>
    public double CorridorMinutes { get; set; }

    /// <summary>Couldn't get to a toilet in time during this visit.</summary>
    public bool HadToiletAccident { get; set; }

    /// <summary>A PALS officer has listened to their concerns this visit.</summary>
    public bool PalsListened { get; set; }

    /// <summary>Why their planned operation was cancelled on the day, if it was.</summary>
    public string? OperationCancelledWhy { get; set; }

    /// <summary>The star rating (1 to 5) they gave their stay as they left, once they have.</summary>
    public int? Stars { get; set; }

    public required IReadOnlyList<string> PastHistory { get; init; }

    public required IReadOnlyList<string> RegularMedications { get; init; }

    /// <summary>Allergy display names, e.g. "Penicillin (rash)".</summary>
    public required IReadOnlyList<string> Allergies { get; init; }

    /// <summary>Allergy groups used for prescribing checks.</summary>
    public required IReadOnlyList<string> AllergyGroups { get; init; }

    public required int PreviousVisits { get; init; }

    public required ArrivalMethod ArrivalMethod { get; init; }

    public required DateTime ArrivedAt { get; init; }

    public required string PresentingComplaint { get; init; }

    /// <summary>All symptoms the patient has. Staff learn them through history taking.</summary>
    public required IReadOnlyList<string> Symptoms { get; init; }

    /// <summary>The true diagnosis. Hidden from staff and the player until the patient's journey is reviewed.</summary>
    public required ConditionDefinition Condition { get; init; }

    /// <summary>Observations the patient would have at their starting severity.</summary>
    public required Observations BaselineObservations { get; init; }

    public required double InitialSeverity { get; init; }

    /// <summary>0 = well, 1 = peri-arrest. Driven by the condition and the care received.</summary>
    public double Severity { get; set; }

    /// <summary>Handover notes from the ambulance crew, if they came by ambulance.</summary>
    public string? AmbulanceHandover { get; set; }

    public PatientStage Stage { get; set; } = PatientStage.WalkingIn;

    public PatientOutcome Outcome { get; set; } = PatientOutcome.None;

    public string OutcomeNote { get; set; } = string.Empty;

    public DateTime? LeftAt { get; set; }

    public TriageCategory? Triage { get; set; }

    public string TriageReason { get; set; } = string.Empty;

    public DateTime? TriagedAt { get; set; }

    /// <summary>Symptoms staff know about. Starts with the presenting complaint.</summary>
    public HashSet<string> KnownSymptoms { get; } = new();

    public bool HistoryTaken { get; set; }

    public DateTime? FirstSeenByDoctorAt { get; set; }

    public List<InvestigationOrder> Investigations { get; } = new();

    public Diagnosis? WorkingDiagnosis { get; set; }

    public List<TreatmentRecord> TreatmentPlan { get; } = new();

    /// <summary>True when every essential step for the true condition has been given.</summary>
    public bool EffectiveTreatmentGiven { get; set; }

    /// <summary>Fraction of pain relieved by analgesia (0..0.7).</summary>
    public double Analgesia { get; set; }

    public DateTime? LastObservationsAt { get; set; }

    /// <summary>Care space currently occupied (or reserved), if any.</summary>
    public string? CareSpaceId { get; set; }

    /// <summary>The waiting-room seat the patient has taken, if any.</summary>
    public GridCoord? Seat { get; set; }

    /// <summary>Id of the task currently being done to this patient, so two staff don't treat them at once.</summary>
    public int? BusyWithTaskId { get; set; }

    /// <summary>Walking, wheelchair or trolley. Patients who can't walk wait for a porter to move them.</summary>
    public Mobility Mobility { get; set; } = Mobility.Walking;

    /// <summary>Where the patient is waiting to be pushed to, while they wait for a porter.</summary>
    public GridCoord? PendingMove { get; set; }

    /// <summary>The porter (or nurse) pushing the patient's wheelchair or trolley right now.</summary>
    public int? PushedByStaffId { get; set; }

    /// <summary>When the patient joined their current queue (for ordering by waiting time).</summary>
    public DateTime QueuedSince { get; set; }

    public DateTime? TransferAmbulanceDueAt { get; set; }

    /// <summary>The corridor space their trolley is parked in (or being wheeled to) while no cubicle is free.</summary>
    public GridCoord? CorridorSpot { get; set; }

    /// <summary>When they went into corridor care this visit.</summary>
    public DateTime? CorridorSince { get; set; }

    public bool IsAlive => Outcome != PatientOutcome.Died;

    public bool IsInDepartment => Stage is not (PatientStage.Gone or PatientStage.Leaving) && IsAlive;

    /// <summary>NEWS2 from the live observations the bedside monitor shows right now.</summary>
    public int LiveNews2 => News2.Calculate(CurrentObservations()).Total;

    /// <summary>
    /// The monitor shows red (patients in a bed, cubicle or bay only): it turns red at NEWS2 7 and
    /// stays red until NEWS2 is back to 5 or less. While it is red they only get better with someone sitting with them
    /// (a healthcare assistant) and once a doctor has reviewed them. Set by the simulation each tick.
    /// </summary>
    public bool MonitorIsRed => MonitorRed && IsInDepartment;

    /// <summary>A sudden emergency in bed (heart attack, fall, bleed...) that is still going on.</summary>
    public Data.Models.InpatientEmergencyDefinition? Emergency { get; set; }

    public DateTime? EmergencyStartedAt { get; set; }

    /// <summary>How unwell the emergency made them at its worst (the monitor changes fade from here as they settle).</summary>
    public double EmergencyPeak { get; set; }

    /// <summary>The doctor (or nurse) has seen them at the bedside.</summary>
    public bool EmergencyReviewed { get; set; }

    /// <summary>The treatment for the emergency is in; they are settling.</summary>
    public bool EmergencyTreated { get; set; }

    /// <summary>How many emergencies they have had this stay.</summary>
    public int EmergencyCount { get; set; }

    /// <summary>On the floor beside their bed after a fall, until someone helps them up.</summary>
    public bool OnFloorAfterFall => Emergency is { Fall: true } && !EmergencyTreated && IsAlive;

    /// <summary>How strongly the emergency still shows on the monitor: 1 until treated, fading to 0 as they settle.</summary>
    public double EmergencyIntensity
    {
        get
        {
            if (Emergency is not { } emergency)
            {
                return 0;
            }

            if (!EmergencyTreated)
            {
                return 1;
            }

            var span = EmergencyPeak - emergency.SettledSeverity;
            return span <= 0.01 ? 0 : Math.Clamp((Severity - emergency.SettledSeverity) / span, 0, 1);
        }
    }

    /// <summary>When their heart stopped, while a cardiac arrest is going on (null otherwise).</summary>
    public DateTime? ArrestStartedAt { get; set; }

    /// <summary>In cardiac arrest right now: the crash team are (or should be) resuscitating them.</summary>
    public bool InArrest => ArrestStartedAt is not null && IsAlive;

    /// <summary>Cardiac arrests they have had on this visit.</summary>
    public int ArrestCount { get; set; }

    /// <summary>After the heart restarts, the team keep them stable for a while: they don't get worse until then.</summary>
    public DateTime? StabilisedUntil { get; set; }

    /// <summary>
    /// Hidden: their heart restarted but the arrest did too much damage, and they will die then, on intensive
    /// care, however well they are looked after. Null for those who will pull through.
    /// </summary>
    public DateTime? PostArrestDeathAt { get; set; }

    /// <summary>The stored red-monitor state (see <see cref="MonitorIsRed"/>).</summary>
    public bool MonitorRed { get; set; }

    /// <summary>A doctor has reviewed them since the monitor last turned red.</summary>
    public bool RedReviewed { get; set; }

    /// <summary>
    /// Works out whether the monitor is red now, from the live NEWS2 and whether it was red a moment ago.
    /// Only a patient with a bed, cubicle or bay of their own is on a monitor; the waiting room and the
    /// ambulance queue have none.
    /// </summary>
    public bool UpdateMonitorRed()
    {
        if (Triage is null || !IsInDepartment || CareSpaceId is null)
        {
            return MonitorRed = false;
        }

        var news = LiveNews2;
        var was = MonitorRed;
        MonitorRed = news >= RedMonitorNews2
            || (MonitorRed && news > MonitorClearNews2 && !SettledBelowRed);
        if (MonitorRed && !was)
        {
            RedReviewed = false;
        }

        return MonitorRed;
    }

    /// <summary>
    /// The colour the monitor's border shows, from the live NEWS2 (not the triage category): red while
    /// <see cref="MonitorIsRed"/> (NEWS2 7 or more, until it settles), amber for medium risk (5 or 6, or a 3 in any
    /// single parameter), green for low risk (0 to 4). Null before triage, when nobody has looked at them yet.
    /// </summary>
    public TriageCategory? MonitorColour => Triage is null ? null
        : MonitorIsRed ? TriageCategory.Red
        : WellbeingBand is { } band ? band switch
        {
            Patients.WellbeingBand.Settled => TriageCategory.Green,
            Patients.WellbeingBand.Unsettled => TriageCategory.Amber,
            _ => TriageCategory.Red,
        }
        : MonitorColourFor(News2.Calculate(CurrentObservations()));

    /// <summary>The NHS NEWS2 colour band for a score: green 0-4, amber 5-6 or any single 3, red 7+.</summary>
    public static TriageCategory MonitorColourFor(News2Score score) => score.Risk switch
    {
        News2Risk.High => TriageCategory.Red,
        News2Risk.Medium or News2Risk.LowMedium => TriageCategory.Amber,
        _ => TriageCategory.Green,
    };

    /// <summary>The NEWS2 at which the monitor turns red and a doctor must come to the bedside.</summary>
    public const int RedMonitorNews2 = 7;

    /// <summary>
    /// Under 7 and as well as their illness lets them be: clearly better than on arrival, or nearly recovered.
    /// Some patients' usual NEWS2 is 6 (e.g. a fast heart rate that settles slowly); the monitor clears for them too.
    /// </summary>
    public bool SettledBelowRed => Severity <= Math.Max(0.05, InitialSeverity - 0.15);

    /// <summary>A red monitor goes back to normal once NEWS2 is this or lower.</summary>
    public const int MonitorClearNews2 = 5;

    /// <summary>Still in A&amp;E (in the hospital and not yet on a ward).</summary>
    public bool IsInEmergency => IsInDepartment && Stage != PatientStage.OnWard && LeftEmergencyAt is null;

    /// <summary>The ward bed (index into the ward's beds) when the patient is on, or going to, a ward.</summary>
    public int? BedIndex { get; set; }

    /// <summary>A ward bed held for the patient while they wait to be taken up.</summary>
    public string? ReservedWardId { get; set; }

    public int? ReservedBedIndex { get; set; }

    /// <summary>Has had an operation this stay (so can recover on the A&amp;E ward if their specialty has no ward).</summary>
    public bool HadSurgery { get; set; }

    /// <summary>Going to the A&amp;E ward only to be observed for a few hours before going home.</summary>
    public bool ForObservation { get; set; }

    /// <summary>Treated in the ambulatory care unit and going home the same day, instead of being admitted.</summary>
    public bool SameDay { get; set; }

    /// <summary>
    /// The level of care the patient needs now: 0 for a ward, 2 for high dependency (HDU), 3 for
    /// intensive care (ICU). Set on admission, after a big operation, by outreach and on ward rounds.
    /// </summary>
    public int CareLevel { get; set; }

    /// <summary>Had a day case operation: comes round on a day surgery unit and goes home the same day.</summary>
    public bool DayCase { get; set; }

    /// <summary>Waiting for theatre on an assessment unit (e.g. the surgical assessment unit) rather than in A&amp;E.</summary>
    public bool PreOp { get; set; }

    /// <summary>When the patient was booked for an operation in theatre (null if not booked).</summary>
    public DateTime? SurgeryBookedAt { get; set; }

    /// <summary>How soon their operation must be done.</summary>
    public SurgeryUrgency? SurgeryUrgency { get; set; }

    /// <summary>When the surgeon takes (or took) their consent for the operation.</summary>
    public DateTime? ConsentAt { get; set; }

    /// <summary>When their group and save blood sample is back from the lab (null: not needed).</summary>
    public DateTime? GroupAndSaveAt { get; set; }

    /// <summary>When they last had anything to eat, for the 6-hour nil by mouth rule before an anaesthetic.</summary>
    public DateTime? LastAteAt { get; set; }

    /// <summary>Their operation started later than its urgency allows.</summary>
    public bool SurgeryBreached { get; set; }

    /// <summary>Going back to theatre to stop bleeding after their operation.</summary>
    public bool ReturningToTheatre { get; set; }

    /// <summary>A complication after their operation (bleeding, infection or critical_care), for their record.</summary>
    public string? Complication { get; set; }

    /// <summary>Extra hours on the ward, e.g. for a wound infection.</summary>
    public double ExtraStayHours { get; set; }

    /// <summary>Already on a ward but needs a bed on another (up to ICU/HDU, down from them, or out of an assessment unit).</summary>
    public DateTime? WardMoveRequestedAt { get; set; }

    /// <summary>Hours spent on an intensive care unit this stay (paid for at the critical care rate).</summary>
    public double IntensiveCareHours { get; set; }

    /// <summary>Hours spent on a high dependency unit this stay.</summary>
    public double HighDependencyHours { get; set; }

    /// <summary>Came straight to the maternity unit (in labour or with a pregnancy emergency) rather than through A&amp;E.</summary>
    public bool Maternity { get; set; }

    /// <summary>Brought in by the police, and a police officer stays with them while they are in A&amp;E.</summary>
    public bool PoliceEscort { get; set; }

    /// <summary>
    /// Career: came with something the hospital can't treat yet; what it is missing ("Acute Medicine", "an X-ray room").
    /// They are seen and kept safe, then transferred out. Null for everyone else.
    /// </summary>
    public string? BeyondCare { get; set; }

    /// <summary>Career: the level that unlocks what <see cref="BeyondCare"/> names (the current level or lower if it is unlocked but not built).</summary>
    public int BeyondCareLevel { get; set; }

    /// <summary>Came in with a firefighter (a major incident casualty brought out by the fire service), who stays until the handover.</summary>
    public bool FireCrewEscort { get; set; }

    /// <summary>
    /// Brought by the air ambulance: its paramedic stays with them until the handover. With a helipad they
    /// land at the hospital and wheel them in; without one they land nearby and come with a road ambulance.
    /// </summary>
    public bool AirAmbulance { get; set; }

    /// <summary>Has norovirus, caught on (or brought onto) a ward: barrier nursed in their bed, and staying a day longer.</summary>
    public bool Norovirus { get; set; }

    /// <summary>Weeks pregnant when she arrived (maternity patients only).</summary>
    public int GestationWeeks { get; set; }

    /// <summary>Has had her baby (or babies) here.</summary>
    public bool Delivered { get; set; }

    /// <summary>Physiotherapy sessions on the ward this stay.</summary>
    public int PhysioSessions { get; set; }

    public DateTime? LastPhysioAt { get; set; }

    /// <summary>When they last got something to eat or drink from a cafe or vending machine; it keeps them patient for a while.</summary>
    public DateTime? LastRefreshmentAt { get; set; }

    /// <summary>When the doctor asked for a ward bed.</summary>
    public DateTime? BedRequestedAt { get; set; }

    /// <summary>When the patient left A&amp;E for a ward (this ends the A&amp;E 4-hour clock).</summary>
    public DateTime? LeftEmergencyAt { get; set; }

    /// <summary>When the patient arrived on the ward.</summary>
    public DateTime? AdmittedAt { get; set; }

    /// <summary>The earliest the ward team expect the patient to be ready to go home.</summary>
    public DateTime? DischargeDueAt { get; set; }

    /// <summary>When the medicines to take home will be ready; set once the ward round says they can go.</summary>
    public DateTime? MedicinesReadyAt { get; set; }

    public IReadOnlyList<TimelineEntry> Timeline => _timeline;

    public IReadOnlyList<(DateTime Time, Observations Obs, News2Score News2)> ObservationHistory => _observationHistory;

    public (Observations Obs, News2Score News2)? LatestObservations =>
        _observationHistory.Count == 0 ? null : (_observationHistory[^1].Obs, _observationHistory[^1].News2);

    /// <summary>
    /// Time on the A&amp;E 4-hour clock. It stops when the patient leaves A&amp;E for a ward (admission),
    /// or when they leave the hospital straight from A&amp;E.
    /// </summary>
    public TimeSpan TimeInEmergency(DateTime now) => (LeftEmergencyAt ?? LeftAt ?? now) - ArrivedAt;

    /// <summary>Same as <see cref="TimeInEmergency"/>: the A&amp;E clock, frozen once they are admitted.</summary>
    public TimeSpan TimeInDepartment(DateTime now) => TimeInEmergency(now);

    /// <summary>The A&amp;E clock is still running (in A&amp;E and not yet admitted).</summary>
    public bool EmergencyClockRunning => IsInEmergency && !Maternity;

    /// <summary>Over the A&amp;E 4-hour standard while still in A&amp;E.</summary>
    public bool OverFourHours(DateTime now) => EmergencyClockRunning && TimeInEmergency(now) > FourHours;

    /// <summary>The A&amp;E standard: admitted, transferred or discharged within four hours of arrival.</summary>
    public static readonly TimeSpan FourHours = TimeSpan.FromHours(4);

    /// <summary>Has been admitted to a ward bed this stay (an inpatient or day case).</summary>
    public bool IsAdmitted => AdmittedAt is not null;

    /// <summary>"Day case" for same-day surgery or ambulatory care, otherwise "Inpatient". Null until admitted.</summary>
    public string? AdmissionType => !IsAdmitted ? null : DayCase || SameDay ? "Day case" : "Inpatient";

    /// <summary>Time since admission to a ward (to discharge, once they have gone). Null until admitted.</summary>
    public TimeSpan? LengthOfStay(DateTime now) => AdmittedAt is { } admitted ? (LeftAt ?? now) - admitted : null;

    public void Log(DateTime time, string text, bool important = false) => _timeline.Add(new TimelineEntry(time, text, important));

    /// <summary>Puts back a saved timeline (loading a game).</summary>
    internal void RestoreTimeline(IEnumerable<TimelineEntry> entries) => _timeline.AddRange(entries);

    public void RecordObservations(DateTime time, Observations obs)
    {
        obs = obs.AgeYears is null ? obs with { AgeYears = Age } : obs;
        var score = News2.Calculate(obs);
        _observationHistory.Add((time, obs, score));
        LastObservationsAt = time;
    }

    /// <summary>The patient's true observations right now, from their condition and severity.</summary>
    public Observations CurrentObservations()
    {
        var b = BaselineObservations;
        var e = Condition.DeteriorationEffects;
        var delta = Severity - InitialSeverity;

        var consciousness = Severity switch
        {
            >= 0.95 => Consciousness.Pain,
            >= 0.85 => Consciousness.Voice,
            >= 0.75 => Consciousness.NewConfusion,
            _ => b.Consciousness,
        };

        // A sudden emergency shows on the monitor on top of whatever they came in with.
        var k = EmergencyIntensity;
        var x = Emergency?.Observations ?? new Data.Models.EmergencyObservations();
        if (k > 0.3 && x.Confused && consciousness == b.Consciousness)
        {
            consciousness = Consciousness.NewConfusion;
        }

        var pain = (int)Math.Round(b.PainScore * (1 - Analgesia) * (Severity < 0.05 && EffectiveTreatmentGiven ? 0.5 : 1));

        return new Observations(
            HeartRate: Clamp(b.HeartRate + (e.HeartRate * delta) + (x.HeartRate * k), 25, 220),
            SystolicBp: Clamp(b.SystolicBp + (e.SystolicBp * delta) + (x.SystolicBp * k), 40, 240),
            DiastolicBp: Clamp(b.DiastolicBp + (((e.SystolicBp * delta) + (x.SystolicBp * k)) * 0.5), 20, 140),
            RespiratoryRate: Clamp(b.RespiratoryRate + (e.RespiratoryRate * delta) + (x.RespiratoryRate * k), 6, 50),
            OxygenSaturation: Clamp(b.OxygenSaturation + (e.OxygenSaturation * delta) + (x.OxygenSaturation * k), 60, 100),
            Temperature: Math.Round(Math.Clamp(b.Temperature + (e.Temperature * delta) + (x.Temperature * k), 33, 42.5), 1),
            Consciousness: consciousness,
            PainScore: Math.Clamp(pain, 0, 10),
            AgeYears: Age);
    }

    private static int Clamp(double value, int min, int max) => (int)Math.Round(Math.Clamp(value, min, max));
}

/// <summary>How settled a patient on a mental health ward is: the wellbeing meter on their monitor.</summary>
public enum WellbeingBand
{
    Settled,
    Unsettled,
    Distressed,
}

/// <summary>
/// The four levels of observation on a mental health ward. The top two tie up a member of staff one-to-one.
/// </summary>
public enum ObservationLevel
{
    /// <summary>Level 1: checked on about once an hour.</summary>
    General,

    /// <summary>Level 2: checked on every 15 minutes.</summary>
    Intermittent,

    /// <summary>Level 3: someone keeps them in sight at all times.</summary>
    WithinEyesight,

    /// <summary>Level 4: someone stays within arm's reach.</summary>
    ArmsLength,
}

/// <summary>Where a patient is with the Mental Health Act.</summary>
public enum MentalHealthActStatus
{
    /// <summary>Not needed.</summary>
    None,

    /// <summary>An assessment has been asked for: the approved mental health professional (AMHP) is on their way.</summary>
    AwaitingAmhp,

    /// <summary>The AMHP is here and the assessment is under way.</summary>
    Assessing,

    /// <summary>Detained under Section 2 of the Mental Health Act.</summary>
    Detained,

    /// <summary>Agreed to come into hospital after the assessment, so not detained.</summary>
    Informal,
}
