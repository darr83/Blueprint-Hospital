namespace BlueprintHospital.Simulation.Staff;

/// <summary>Where a patient has got to on the way to an operation.</summary>
public enum SurgeryPhase
{
    /// <summary>Not started (or a theatre without an anaesthetic room).</summary>
    Waiting,

    /// <summary>Being brought to the anaesthetic room and put to sleep there.</summary>
    Anaesthetic,

    /// <summary>Asleep, being wheeled through the automatic doors onto the operating table.</summary>
    IntoTheatre,

    /// <summary>On the table: the surgeon operates.</summary>
    Operating,
}

/// <summary>Kinds of work staff can pick up.</summary>
public enum TaskKind
{
    Register,
    Triage,
    AmbulanceHandover,
    Observations,
    DoctorAssessment,
    TakeBloods,
    BedsideTest,
    DoctorReview,
    GiveMedication,
    Procedure,
    Discharge,
    EscortToTransfer,
    EscortToWard,
    WardClerking,
    WardRound,
    WardDischarge,

    /// <summary>An X-ray or CT scan in the imaging room; the patient goes there and back.</summary>
    Imaging,

    /// <summary>An operation in theatre.</summary>
    Surgery,

    /// <summary>The pharmacist prepares medicines to take home before a ward discharge.</summary>
    DispenseMedicines,

    /// <summary>A porter pushes a patient's wheelchair or trolley to where they need to be.</summary>
    MovePatient,

    /// <summary>A physiotherapy session at a ward patient's bedside.</summary>
    Physio,

    /// <summary>The critical care outreach nurse reviews a ward patient who is getting worse.</summary>
    OutreachReview,

    /// <summary>A healthcare assistant sits one-to-one with a patient whose monitor is red until it isn't.</summary>
    StayWithPatient,

    /// <summary>A doctor reviews a patient whose monitor has gone red, at the bedside.</summary>
    RedReview,

    /// <summary>
    /// A neonatal nurse carries a newborn between mum and the neonatal unit. The task's patient is the
    /// mother; <see cref="ClinicalTask.Detail"/> is the baby's id (with ":mother" when going back to her).
    /// </summary>
    CarryBaby,

    /// <summary>
    /// A porter (or, without porters, a ward nurse) carries a ward patient's medicines to take home from
    /// the pharmacy counter to their bed. <see cref="ClinicalTask.Detail"/> is the pharmacy's room id.
    /// </summary>
    DeliverMedicines,

    /// <summary>A doctor (or nurse) reviews a patient in bed who has had a sudden emergency. <see cref="ClinicalTask.Detail"/> is the emergency id.</summary>
    EmergencyReview,

    /// <summary>The treatment for a ward emergency, at the bedside. <see cref="ClinicalTask.Detail"/> is the emergency id.</summary>
    EmergencyTreatment,

    /// <summary>A routine observation check on a mental health ward: someone looks in on the patient wherever they are.</summary>
    ObservationCheck,

    /// <summary>The psychiatrist's daily review of a patient on a mental health ward.</summary>
    MentalHealthReview,

    /// <summary>The liaison team see a patient on a medical ward after an overdose, before they go home.</summary>
    LiaisonReview,

    /// <summary>A Mental Health Act assessment: a psychiatrist (or an A&amp;E doctor) and the visiting AMHP decide whether the patient must be detained.</summary>
    MentalHealthActAssessment,

    /// <summary>A psychologist's one-to-one talking therapy session with a patient on a mental health ward, in their bedroom.</summary>
    TalkingTherapy,
}

/// <summary>
/// A piece of work on the task board. Tasks are plain data (no callbacks), so the board can be saved
/// and the simulation decides what each kind of task does when it completes.
/// </summary>
public sealed class ClinicalTask
{
    public required int Id { get; init; }

    public required TaskKind Kind { get; init; }

    public required StaffRole Role { get; init; }

    public required int PatientId { get; init; }

    public required DateTime CreatedAt { get; init; }

    /// <summary>Base minutes the work takes for an average, rested member of staff.</summary>
    public required double Minutes { get; init; }

    /// <summary>What the task is about: an investigation id, a treatment step index, etc.</summary>
    public string? Detail { get; init; }

    /// <summary>Plain-English label, e.g. "Take bloods" or "Give aspirin".</summary>
    public required string Label { get; init; }

    public int? AssignedStaffId { get; set; }

    /// <summary>True once staff and patient are both in place and the work timer has started.</summary>
    public bool Started { get; set; }

    /// <summary>The room the task is done in, when it needs one of its own (triage, imaging, theatre or pharmacy).</summary>
    public string? SpaceId { get; set; }

    /// <summary>For an operation in a theatre with an anaesthetic room: how far the patient has got.</summary>
    public SurgeryPhase Phase { get; set; }

    /// <summary>Seconds left of the anaesthetic, once it has begun.</summary>
    public double? AnaestheticSecondsLeft { get; set; }

    /// <summary>When the operation itself began (the patient on the table).</summary>
    public DateTime? OperationStartedAt { get; set; }

    /// <summary>Calculated priority; higher is more urgent.</summary>
    public double Priority { get; set; }
}
