using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Agents;
using BlueprintHospital.Simulation.Data.Models;
using BlueprintHospital.Simulation.Medical;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.Transport;
using BlueprintHospital.Simulation.World;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>Where an agent stands and where it was walking to.</summary>
public sealed record PositionState(int X, int Y, int? ToX = null, int? ToY = null);

public sealed record ObservationState(DateTime Time, Observations Obs);

/// <summary>Everything about one patient, including their hidden condition and full record.</summary>
public sealed class PatientState
{
    public int Id { get; init; }

    public string HospitalNumber { get; init; } = string.Empty;

    public string FirstName { get; init; } = string.Empty;

    public string Surname { get; init; } = string.Empty;

    public Sex Sex { get; init; }

    public DateTime DateOfBirth { get; init; }

    public int Age { get; init; }

    public List<string> PastHistory { get; init; } = new();

    public List<string> RegularMedications { get; init; } = new();

    public List<string> Allergies { get; init; } = new();

    public List<string> AllergyGroups { get; init; } = new();

    public int PreviousVisits { get; init; }

    public ArrivalMethod ArrivalMethod { get; init; }

    public DateTime ArrivedAt { get; init; }

    public string PresentingComplaint { get; init; } = string.Empty;

    public List<string> Symptoms { get; init; } = new();

    public string Condition { get; init; } = string.Empty;

    public Observations Baseline { get; init; } = null!;

    public double InitialSeverity { get; init; }

    public double Severity { get; init; }

    public string? AmbulanceHandover { get; init; }

    public PatientStage Stage { get; init; }

    public PatientOutcome Outcome { get; init; }

    public string OutcomeNote { get; init; } = string.Empty;

    public DateTime? LeftAt { get; init; }

    public TriageCategory? Triage { get; init; }

    public string TriageReason { get; init; } = string.Empty;

    public DateTime? TriagedAt { get; init; }

    public List<string> KnownSymptoms { get; init; } = new();

    public bool HistoryTaken { get; init; }

    public DateTime? FirstSeenByDoctorAt { get; init; }

    public List<InvestigationOrder> Investigations { get; init; } = new();

    public Diagnosis? WorkingDiagnosis { get; init; }

    public List<TreatmentRecord> TreatmentPlan { get; init; } = new();

    public bool EffectiveTreatmentGiven { get; init; }


    public bool MonitorRed { get; init; }

    public bool RedReviewed { get; init; }

    public DateTime? ArrestStartedAt { get; init; }

    public int ArrestCount { get; init; }

    public DateTime? StabilisedUntil { get; init; }

    public DateTime? PostArrestDeathAt { get; init; }

    public string? EmergencyId { get; init; }

    public DateTime? EmergencyStartedAt { get; init; }

    public double EmergencyPeak { get; init; }

    public bool EmergencyReviewed { get; init; }

    public bool EmergencyTreated { get; init; }

    public int EmergencyCount { get; init; }

    public double Analgesia { get; init; }

    public string? CareSpaceId { get; init; }

    public GridCoord? Seat { get; init; }

    public int? BusyWithTaskId { get; init; }

    public Mobility Mobility { get; init; }

    public GridCoord? PendingMove { get; init; }

    public int? PushedByStaffId { get; init; }

    public DateTime QueuedSince { get; init; }

    public DateTime? TransferAmbulanceDueAt { get; init; }

    public GridCoord? CorridorSpot { get; init; }

    public DateTime? CorridorSince { get; init; }

    public int? BedIndex { get; init; }

    public string? ReservedWardId { get; init; }

    public bool ForObservation { get; init; }

    public bool HadSurgery { get; init; }

    public int? ReservedBedIndex { get; init; }

    public DateTime? BedRequestedAt { get; init; }

    public DateTime? LeftEmergencyAt { get; init; }

    public DateTime? AdmittedAt { get; init; }

    public DateTime? DischargeDueAt { get; init; }

    public DateTime? MedicinesReadyAt { get; init; }

    public bool SameDay { get; init; }

    public int CareLevel { get; init; }

    public bool DayCase { get; init; }

    public bool PreOp { get; init; }

    public DateTime? SurgeryBookedAt { get; init; }

    public SurgeryUrgency? SurgeryUrgency { get; init; }

    public DateTime? ConsentAt { get; init; }

    public DateTime? GroupAndSaveAt { get; init; }

    public DateTime? LastAteAt { get; init; }

    public bool SurgeryBreached { get; init; }

    public bool ReturningToTheatre { get; init; }

    public string? Complication { get; init; }

    public double ExtraStayHours { get; init; }

    public DateTime? WardMoveRequestedAt { get; init; }

    public double IntensiveCareHours { get; init; }

    public double HighDependencyHours { get; init; }

    public int PhysioSessions { get; init; }

    public DateTime? LastPhysioAt { get; init; }

    public DateTime? LastRefreshmentAt { get; init; }

    public double? Happiness { get; init; }

    public int VisitsReceived { get; init; }

    public double CorridorMinutes { get; init; }

    public double? Wellbeing { get; init; }

    public ObservationLevel ObservationLevel { get; init; }

    public DateTime? NextObsCheckAt { get; init; }

    public DateTime? LastMentalHealthReviewAt { get; init; }

    public DateTime? LastTalkingTherapyAt { get; init; }

    public bool LiaisonReviewed { get; init; }

    public bool Section136 { get; init; }

    public bool InSection136Suite { get; init; }

    public bool Section136Overran { get; init; }

    public MentalHealthActStatus MentalHealthAct { get; init; }

    public DateTime? AmhpDueAt { get; init; }

    public bool HadToiletAccident { get; init; }

    public bool PalsListened { get; init; }

    public string? OperationCancelledWhy { get; init; }

    public int? Stars { get; init; }

    public bool Maternity { get; init; }

    public bool PoliceEscort { get; init; }

    public string? BeyondCare { get; init; }

    public int BeyondCareLevel { get; init; }

    public bool FireCrewEscort { get; init; }

    public bool AirAmbulance { get; init; }

    public bool Norovirus { get; init; }

    public int GestationWeeks { get; init; }

    public bool Delivered { get; init; }

    public List<TimelineEntry> Timeline { get; init; } = new();

    public List<ObservationState> ObservationHistory { get; init; } = new();

    public PositionState Position { get; init; } = new(0, 0);
}

public sealed class StaffState
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public StaffRole Role { get; init; }

    public string Grade { get; init; } = string.Empty;

    public string? Specialty { get; init; }

    public string DepartmentId { get; init; } = string.Empty;

    public string? WardId { get; init; }

    public int Age { get; init; }

    public int YearsExperience { get; init; }

    public double Skill { get; init; }

    public double Speed { get; init; }

    public int Salary { get; init; }

    public double Fatigue { get; init; }

    public double Morale { get; init; }

    public StaffActivity Activity { get; init; }

    public int? CurrentTaskId { get; init; }

    public double WorkRemainingSeconds { get; init; }

    public DateTime? BreakEndsAt { get; init; }

    public string StatusText { get; init; } = string.Empty;

    public List<int> Caseload { get; init; } = new();

    public int TasksCompleted { get; init; }

    public PositionState Position { get; init; } = new(0, 0);

    /// <summary>Day or night team. Missing in saves from before shifts: those staff are split between the teams.</summary>
    public StaffShift? Shift { get; init; }

    public List<BreakState> Breaks { get; init; } = new();

    public bool HasPendingMove { get; init; }

    public string? PendingRoomId { get; init; }

    /// <summary>The operation an anaesthetist is giving the anaesthetic for.</summary>
    public int? AssistingTaskId { get; init; }

    /// <summary>The red-monitor patient a doctor is staying with.</summary>
    public int? BedsidePatientId { get; init; }

    /// <summary>Bank or agency staff leave at this time.</summary>
    public DateTime? TemporaryUntil { get; init; }

    public string? TemporaryKind { get; init; }
}

/// <summary>Surge actions in a save.</summary>
public sealed record SurgeState(DateTime? DivertUntil, DateTime? LastDivertDay, DateTime? LastDischargePushDay, DateTime? PostponedPlannedDay);

public sealed class BreakState
{
    public DateTime Start { get; init; }

    public int Minutes { get; init; }

    public DateTime? TakenAt { get; init; }

    public bool Done { get; init; }

    public bool Requested { get; init; }
}

/// <summary>A visitor's car or taxi on the site, with the patient still inside it if it has not stopped yet.</summary>
public sealed class CarSave
{
    public int Id { get; init; }

    public CarTrip Trip { get; init; }

    public int PatientId { get; init; }

    public PatientState? Passenger { get; init; }

    public CarState State { get; init; }

    public int Slot { get; init; }

    public DateTime? StoppedAt { get; init; }

    public PositionState Position { get; init; } = new(0, 0);
}

public sealed class AmbulanceSave
{
    public int Id { get; init; }

    public string CallSign { get; init; } = string.Empty;

    public AmbulancePurpose Purpose { get; init; }

    public int PatientId { get; init; }

    public AmbulanceState State { get; init; }

    public int? BaySlot { get; init; }

    public DateTime? ArrivedAtBayAt { get; init; }

    public DateTime? HandoverCompletedAt { get; init; }

    public PositionState Position { get; init; } = new(0, 0);
}

/// <summary>Who is in each room and bed.</summary>
public sealed record SpaceUseState(string Id, int? OccupantId, int? ReservedByStaffId, List<int?> Beds);

public sealed record OutcomeReviewState(DateTime Due, int PatientId);

public sealed record DayAccountsState(DateTime Date, Dictionary<MoneyCategory, long> Amounts);

public sealed class StatsState
{
    public Dictionary<string, long> Counters { get; init; } = new();

    public Dictionary<TriageCategory, int> TriagedTotal { get; init; } = new();

    public List<double> RecentTimeToDoctor { get; init; } = new();

    public List<double> RecentHandoverMinutes { get; init; } = new();

    public List<double> RecentCorridorMinutes { get; init; } = new();

    public int CorridorCareTotal { get; init; }
}

/// <summary>A clinic patient walking around the hospital.</summary>
public sealed class OutpatientState
{
    public int Id { get; init; }

    public int AppointmentId { get; init; }

    public string ClinicId { get; init; } = string.Empty;

    public OutpatientStage Stage { get; init; }

    public GridCoord? Seat { get; init; }

    public DateTime? BusyUntil { get; init; }

    public string StatusText { get; init; } = string.Empty;

    public double WalkSpeed { get; init; }

    public PositionState Position { get; init; } = new(0, 0);
}

/// <summary>Everyone and everything happening in the hospital, for saving (format 3 onwards).</summary>
public sealed class PeopleState
{
    public List<PatientState> Patients { get; init; } = new();

    /// <summary>Recent patients who have left, kept so their records can still be read.</summary>
    public List<PatientState> Departed { get; init; } = new();

    public List<StaffState> Staff { get; init; } = new();

    public List<ClinicalTask> Tasks { get; init; } = new();

    public List<AmbulanceSave> Ambulances { get; init; } = new();

    public List<CarSave> Cars { get; init; } = new();

    public List<HelicopterSave> Helicopters { get; init; } = new();

    public int NextHelicopterId { get; init; }

    public int NextCarId { get; init; }

    public List<int> ReceptionQueue { get; init; } = new();

    public List<OutcomeReviewState> OutcomeReviews { get; init; } = new();

    public List<SpaceUseState> Spaces { get; init; } = new();

    public List<string> CapacityAlerts { get; init; } = new();

    public StatsState Stats { get; init; } = new();

    public List<DayAccountsState> Accounts { get; init; } = new();

    public double UnpaidWages { get; init; }

    /// <summary>The game was started with unlimited money (spending can go into the red).</summary>
    public bool UnlimitedMoney { get; init; }

    /// <summary>A Sandbox game's "Patients a day" choice, as a multiple of the usual day (left out of older saves: 1).</summary>
    public double PatientVolume { get; init; } = 1;

    /// <summary>How often patients in bed have sudden emergencies (left out of older saves: Realistic).</summary>
    public WardEmergencyFrequency WardEmergencies { get; init; } = WardEmergencyFrequency.Realistic;

    /// <summary>The time of year changes who comes in (left out of older saves: on).</summary>
    public bool Seasons { get; init; } = true;

    /// <summary>Sets when each year's flu and RSV come (left out of older saves: made from the game's seed).</summary>
    public int? SeasonSeed { get; init; }

    /// <summary>How much patient numbers swing from day to day (left out of older saves: Steady, as they were).</summary>
    public DemandSwings Swings { get; init; } = DemandSwings.Steady;

    /// <summary>Sandbox: outbreaks beyond the yearly winter bugs (left out of older saves: on).</summary>
    public bool Epidemics { get; init; } = true;

    /// <summary>Surge actions in force: divert, and what has been used today.</summary>
    public SurgeState? Surge { get; init; }

    public double UnpaidUpkeep { get; init; }

    public List<Notification> Notifications { get; init; } = new();

    public int NextNotificationId { get; init; }

    public int NextPatientId { get; init; }

    public int NextStaffId { get; init; }

    public int NextTaskId { get; init; }

    public int NextAmbulanceId { get; init; }

    public List<JobCandidate> Candidates { get; init; } = new();

    public DateTime? CandidatesDate { get; init; }

    public int NextCandidateId { get; init; }

    /// <summary>Departments paid for (null in older saves: just the ones open from the start).</summary>
    public List<string>? UnlockedDepartments { get; init; }

    /// <summary>Each theatre's ticked departments (null in older saves: every theatre takes everyone).</summary>
    public Dictionary<string, List<string>>? TheatreAccess { get; init; }

    /// <summary>Visiting hours the player has set, by ward id.</summary>
    public Dictionary<string, VisitingHours>? VisitingHours { get; init; }

    /// <summary>Each room's floor and wall finish (null in older saves: every room standard).</summary>
    public Dictionary<string, RoomDecor>? Decor { get; init; }

    /// <summary>The look the player chose for new rooms, by room template (null in older saves).</summary>
    public Dictionary<string, RoomDecor>? DecorDefaults { get; init; }

    /// <summary>Colour schemes picked for room fronts, by room id (null in older saves: department colours).</summary>
    public Dictionary<string, string>? RoomColours { get; init; }

    public List<Appointment> Appointments { get; init; } = new();

    public List<OutpatientState> Outpatients { get; init; } = new();

    public List<ClinicConsult> Consults { get; init; } = new();

    /// <summary>Clinic days already booked, as "clinic|yyyy-MM-dd".</summary>
    public List<string> BookedClinicDays { get; init; } = new();

    public int NextAppointmentId { get; init; }

    /// <summary>Patients booked onto planned lists (absent in older saves).</summary>
    public List<PlannedBooking>? PlannedBookings { get; init; }

    /// <summary>Weekdays whose planned lists are already booked, as "yyyy-MM-dd".</summary>
    public List<string>? BookedPlannedDays { get; init; }

    public int NextPlannedId { get; init; }

    public int NextOutpatientId { get; init; }

    /// <summary>Patients coming round after endoscopy, and mothers having skin-to-skin after a birth.</summary>
    public List<RecoveryState> Recovering { get; init; } = new();

    /// <summary>Babies born here (absent in older saves).</summary>
    public List<BabyState> Babies { get; init; } = new();

    public int NextBabyId { get; init; }

    public MaternityStats? Maternity { get; init; }

    /// <summary>Resus trolleys and where they are kept (absent in older saves: each room gets its own).</summary>
    public List<ResusTrolleyState>? ResusTrolleys { get; init; }

    /// <summary>Cardiac arrests going on when the game was saved.</summary>
    public List<CardiacArrest>? Arrests { get; init; }

    /// <summary>How often major incidents happen (left out of older saves: Rare).</summary>
    public MajorIncidentFrequency MajorIncidents { get; init; } = MajorIncidentFrequency.Rare;

    /// <summary>The major incident on (or the last one, with its debrief).</summary>
    public MajorIncident? Incident { get; init; }

    public int NextIncidentId { get; init; } = 1;

    public DateTime? NoIncidentBefore { get; init; }

    /// <summary>Norovirus outbreaks on the wards (absent in older saves).</summary>
    public List<WardOutbreak>? Outbreaks { get; init; }

    /// <summary>The Stats screen's figures (absent in older saves).</summary>
    public StatsHistoryState? History { get; init; }

    /// <summary>Career level and goal progress (absent from Sandbox games and older saves).</summary>
    public ProgressionState? Progression { get; init; }

    /// <summary>Theatres: cleaning between cases, today's operations and the day's figures (absent in older saves).</summary>
    public SurgeryState? Surgery { get; init; }

    /// <summary>The illness journal and room logs (absent in older saves).</summary>
    public DetailsState? Details { get; init; }

    /// <summary>Complaints, thank-yous and comments (null in older saves: none yet).</summary>
    public FeedbackState? Feedback { get; init; }
}

/// <summary>Saving and loading everyone in the hospital.</summary>
public sealed partial class HospitalSimulation
{
    /// <summary>Departed patients kept in a save.</summary>
    private const int DepartedKeptInSave = 100;

    public PeopleState CapturePeople() => new()
    {
        Patients = _patients.Values.OrderBy(p => p.Id).Select(SavePatient).ToList(),
        Departed = _departed.Take(DepartedKeptInSave).Select(SavePatient).ToList(),
        Staff = _staff.Select(SaveStaff).ToList(),
        Tasks = _tasks.Values.OrderBy(t => t.Id).ToList(),
        Ambulances = _ambulances.Select(a => new AmbulanceSave
        {
            Id = a.Id, CallSign = a.CallSign, Purpose = a.Purpose, PatientId = a.PatientId, State = a.State, BaySlot = a.BaySlot,
            ArrivedAtBayAt = a.ArrivedAtBayAt, HandoverCompletedAt = a.HandoverCompletedAt, Position = PositionOf(a),
        }).ToList(),
        Cars = _cars.Select(c => new CarSave
        {
            Id = c.Id, Trip = c.Trip, PatientId = c.PatientId, Passenger = c.Passenger is { } inside ? SavePatient(inside) : null,
            State = c.State, Slot = c.Slot, StoppedAt = c.StoppedAt, Position = PositionOf(c),
        }).ToList(),
        NextCarId = _nextCarId,
        Helicopters = SaveHelicopters(),
        NextHelicopterId = _nextHelicopterId,
        ReceptionQueue = _receptionQueue.ToList(),
        OutcomeReviews = _pendingOutcomeReviews.Select(r => new OutcomeReviewState(r.Due, r.Patient.Id)).ToList(),
        Spaces = _spaces.Values.OrderBy(s => s.Id, StringComparer.Ordinal)
            .Select(s => new SpaceUseState(s.Id, s.OccupantId, s.ReservedByStaffId, s.Beds.Select(b => b.OccupantId).ToList()))
            .ToList(),
        CapacityAlerts = _activeCapacityAlerts.ToList(),
        Stats = CaptureStats(),
        Accounts = _days.Select(d => new DayAccountsState(d.Date, new Dictionary<MoneyCategory, long>(d.Amounts))).ToList(),
        UnpaidWages = _unpaidWages,
        UnlimitedMoney = UnlimitedMoney,
        PatientVolume = PatientVolume,
        WardEmergencies = WardEmergencies,
        Seasons = SeasonsEnabled,
        SeasonSeed = SeasonSeed,
        Swings = SwingChoice,
        Epidemics = EpidemicsChoice,
        Surge = new SurgeState(_divertUntil, _lastDivertDay, _lastDischargePushDay, _postponedPlannedDay),
        UnpaidUpkeep = _unpaidUpkeep,
        Notifications = Notifications.Recent.Take(60).ToList(),
        NextNotificationId = Notifications.NextId,
        NextPatientId = _generator.NextId,
        NextStaffId = _nextStaffId,
        NextTaskId = _nextTaskId,
        NextAmbulanceId = _nextAmbulanceId,
        Candidates = _candidates.ToList(),
        CandidatesDate = _candidatesDate,
        NextCandidateId = _nextCandidateId,
        UnlockedDepartments = _unlockedDepartments.OrderBy(d => d, StringComparer.Ordinal).ToList(),
        TheatreAccess = SpacesOfKind(CareSpaceKind.Theatre).ToDictionary(t => t.Id, t => t.AllowedDepartments.OrderBy(d => d, StringComparer.Ordinal).ToList()),
        VisitingHours = CaptureVisitingHours(),
        Decor = CaptureDecor(),
        RoomColours = CaptureRoomColours(),
        DecorDefaults = _decorDefaults.OrderBy(d => d.Key, StringComparer.Ordinal).ToDictionary(d => d.Key, d => d.Value),
        Appointments = _appointments.ToList(),
        Outpatients = _outpatients.Select(o => new OutpatientState
        {
            Id = o.Id, AppointmentId = o.AppointmentId, ClinicId = o.ClinicId, Stage = o.Stage, Seat = o.Seat, BusyUntil = o.BusyUntil,
            StatusText = o.StatusText, WalkSpeed = o.WalkSpeed, Position = PositionOf(o),
        }).ToList(),
        Consults = _consults.Values.OrderBy(c => c.ClinicId, StringComparer.Ordinal).ToList(),
        BookedClinicDays = _bookedClinicDays.OrderBy(d => d, StringComparer.Ordinal).ToList(),
        NextAppointmentId = _nextAppointmentId,
        PlannedBookings = _plannedBookings.ToList(),
        BookedPlannedDays = _bookedPlannedDays.OrderBy(d => d, StringComparer.Ordinal).ToList(),
        NextPlannedId = _nextPlannedId,
        NextOutpatientId = _nextOutpatientId,
        Recovering = _recovering.Values.OrderBy(r => r.PatientId).ToList(),
        Babies = CaptureBabies(),
        NextBabyId = NextBabyId,
        Maternity = MaternityStats,
        History = HistoryStore.Capture(),
        ResusTrolleys = SaveTrolleys(),
        Arrests = _arrests.Where(a => a.IsActive).ToList(),
        MajorIncidents = MajorIncidents,
        Incident = SaveIncident().Incident,
        NextIncidentId = SaveIncident().NextId,
        NoIncidentBefore = SaveIncident().NoneBefore,
        Outbreaks = SaveOutbreaks(),
        Progression = CaptureProgression(),
        Surgery = CaptureSurgery(),
        Details = CaptureDetails(),
        Feedback = CaptureFeedback(),
    };

    /// <summary>
    /// Puts back everyone from a save. Call after <see cref="RestoreLayout"/> and before the game runs.
    /// Anything that refers to a room, condition or test that no longer exists is dropped.
    /// </summary>
    public void RestorePeople(PeopleState state)
    {
        _patients.Clear();
        _departed.Clear();
        _staff.Clear();
        _tasks.Clear();
        _ambulances.Clear();
        _cars.Clear();
        _receptionQueue.Clear();
        _pendingOutcomeReviews.Clear();
        _activeCapacityAlerts.Clear();

        foreach (var saved in state.Patients)
        {
            if (LoadPatient(saved) is { } patient)
            {
                _patients[patient.Id] = patient;
            }
        }

        RestoreAmhps();

        foreach (var saved in state.Departed)
        {
            if (LoadPatient(saved) is { } patient)
            {
                _departed.Add(patient);
            }
        }

        foreach (var saved in state.Staff)
        {
            _staff.Add(LoadStaff(saved));
        }

        foreach (var task in state.Tasks.Where(t => _patients.ContainsKey(t.PatientId)))
        {
            _tasks[task.Id] = task;
        }

        foreach (var saved in state.Ambulances.Where(a => _patients.ContainsKey(a.PatientId) || a.State == AmbulanceState.Departing))
        {
            var ambulance = new AmbulanceVehicle
            {
                Id = saved.Id, CallSign = saved.CallSign, Purpose = saved.Purpose, PatientId = saved.PatientId, State = saved.State,
                BaySlot = saved.BaySlot, ArrivedAtBayAt = saved.ArrivedAtBayAt, HandoverCompletedAt = saved.HandoverCompletedAt,
            };
            ambulance.PlaceAt(new GridCoord(saved.Position.X, saved.Position.Y));
            _ambulances.Add(ambulance);
            ResumeAmbulance(ambulance);
        }

        _nextCarId = Math.Max(state.NextCarId, 1);
        foreach (var saved in state.Cars)
        {
            ResumeCar(saved);
        }

        _receptionQueue.AddRange(state.ReceptionQueue.Where(_patients.ContainsKey));
        foreach (var review in state.OutcomeReviews)
        {
            if (FindPatient(review.PatientId) is { } patient)
            {
                _pendingOutcomeReviews.Add((review.Due, patient));
            }
        }

        foreach (var use in state.Spaces)
        {
            if (FindSpace(use.Id) is not { } space)
            {
                continue;
            }

            space.OccupantId = use.OccupantId is { } o && _patients.ContainsKey(o) ? o : null;
            space.ReservedByStaffId = use.ReservedByStaffId is { } s && _staff.Any(m => m.Id == s) ? s : null;
            for (var i = 0; i < Math.Min(space.Beds.Count, use.Beds.Count); i++)
            {
                space.Beds[i].OccupantId = use.Beds[i] is { } b && _patients.ContainsKey(b) ? b : null;
            }
        }

        foreach (var alert in state.CapacityAlerts)
        {
            _activeCapacityAlerts.Add(alert);
        }

        RestoreStats(state.Stats);
        _days.Clear();
        foreach (var day in state.Accounts)
        {
            var accounts = new DayAccounts { Date = day.Date };
            foreach (var (category, amount) in day.Amounts)
            {
                accounts.Add(category, amount);
            }

            _days.Add(accounts);
        }

        _unpaidWages = state.UnpaidWages;
        UnlimitedMoney = state.UnlimitedMoney;
        PatientVolume = state.PatientVolume > 0 ? state.PatientVolume : 1;
        WardEmergencies = state.WardEmergencies;
        MajorIncidents = state.MajorIncidents;
        SetUpIncidents(state.SeasonSeed ?? _options.Seed);
        SwingChoice = state.Swings;
        EpidemicsChoice = state.Epidemics;
        SetUpSeasons(state.Seasons, state.SeasonSeed ?? _options.Seed);
        (_divertUntil, _lastDivertDay, _lastDischargePushDay, _postponedPlannedDay) = state.Surge is { } surge
            ? (surge.DivertUntil, surge.LastDivertDay, surge.LastDischargePushDay, surge.PostponedPlannedDay)
            : ((DateTime?)null, (DateTime?)null, (DateTime?)null, (DateTime?)null);
        _unpaidUpkeep = state.UnpaidUpkeep;
        Notifications.Restore(state.Notifications, state.NextNotificationId);
        _generator.SetNextId(state.NextPatientId);
        _nextStaffId = Math.Max(state.NextStaffId, _staff.Count == 0 ? 1 : _staff.Max(s => s.Id) + 1);
        _nextTaskId = Math.Max(state.NextTaskId, _tasks.Count == 0 ? 1 : _tasks.Keys.Max() + 1);
        _nextAmbulanceId = Math.Max(state.NextAmbulanceId, 1);
        _candidates.Clear();
        _candidates.AddRange(state.Candidates.Where(c => Enum.IsDefined(c.Role)));
        _candidatesDate = state.CandidatesDate;
        _nextCandidateId = Math.Max(state.NextCandidateId, _candidates.Count == 0 ? 1 : _candidates.Max(c => c.Id) + 1);
        RestoreProgression(state.Progression);
        RestoreSurgery(state.Surgery);
        if (state.UnlockedDepartments is { } unlocked)
        {
            _unlockedDepartments.Clear();
            _unlockedDepartments.UnionWith(unlocked.Where(Database.Departments.ContainsKey));

            // Departments that are always open (such as Facilities, added after some games were saved).
            UnlockStartingDepartments();
        }

        foreach (var theatre in SpacesOfKind(CareSpaceKind.Theatre))
        {
            theatre.AllowedDepartments.Clear();
            if (FixedTheatreDepartments(theatre) is { Count: > 0 } fixedFor)
            {
                theatre.AllowedDepartments.UnionWith(fixedFor);
            }
            else if (state.TheatreAccess is null)
            {
                theatre.AllowedDepartments.UnionWith(SurgicalDepartments.Select(d => d.Id));
            }
            else if (state.TheatreAccess.TryGetValue(theatre.Id, out var allowed))
            {
                theatre.AllowedDepartments.UnionWith(allowed.Where(Database.Departments.ContainsKey));
            }
        }

        RestoreVisitingHours(state.VisitingHours);
        RestoreDecor(state.Decor, state.DecorDefaults);
        RestoreRoomColours(state.RoomColours);

        // A saved game can't carry on the old random sequence, so start a new one. The mix is fixed (not
        // HashCode.Combine, which changes every time the program runs) so a loaded game plays the same way each time.
        Random.Reseed(unchecked((int)((Random.Seed * 1_000_003L) ^ Now.Ticks ^ (Now.Ticks >> 32))));

        // Anything a dropped room or person left behind is cleaned up, and walkers set off again.
        foreach (var patient in _patients.Values)
        {
            if (patient.CareSpaceId is { } id && FindSpace(id) is null)
            {
                patient.CareSpaceId = null;
                patient.BedIndex = null;
            }

            if (patient.BusyWithTaskId is { } taskId && !_tasks.ContainsKey(taskId))
            {
                patient.BusyWithTaskId = null;
            }
        }

        foreach (var member in _staff.Where(m => m.CurrentTaskId is { } t && !_tasks.ContainsKey(t)))
        {
            member.CurrentTaskId = null;
            member.Activity = StaffActivity.Idle;
            member.StatusText = "Available";
        }

        RestoreClinics(state);
        SyncRoomStaff();
        if (state.Staff.Count > 0 && state.Staff.All(s => s.Shift is null))
        {
            SplitIntoTeams();
        }

        Resume(state.Patients.Select(p => (p.Id, p.Position)), id => _patients.GetValueOrDefault(id));
        Resume(state.Outpatients.Select(o => (o.Id, o.Position)), id => FindOutpatient(id));
        Resume(state.Staff.Select(s => (s.Id, s.Position)), id => FindStaff(id));

        foreach (var patient in _patients.Values)
        {
            // Whoever was pushing carries on at pushing pace.
            if (patient.PushedByStaffId is { } pusherId && FindStaff(pusherId) is { } pusher && patient.IsMoving)
            {
                pusher.PushingPatientId = patient.Id;
                patient.WalkSpeed = pusher.WalkSpeed = Agent.DefaultWalkSpeed * PushSpeedFactor;
            }
            else
            {
                patient.PushedByStaffId = null;
            }
        }
    }

    /// <summary>
    /// A saved outpatient's walking pace. Saves from before people slowed down hold real-life speeds
    /// (up to 1.2 m/s), which are scaled back to the game's slower pace.
    /// </summary>
    private static double SavedWalkSpeed(double saved) =>
        saved <= 0 ? Agent.DefaultWalkSpeed
        : saved > Agent.DefaultWalkSpeed * 1.001 ? saved * Agent.WalkPaceFactor
        : saved;

    private void RestoreClinics(PeopleState state)
    {
        _appointments.Clear();
        _outpatients.Clear();
        _consults.Clear();
        _bookedClinicDays.Clear();
        _appointments.AddRange(state.Appointments.Where(a => FindSpace(a.ClinicId) is not null || a.Status is AppointmentStatus.Seen or AppointmentStatus.DidNotAttend or AppointmentStatus.Cancelled));
        foreach (var saved in state.Outpatients.Where(o => FindAppointment(o.AppointmentId) is not null))
        {
            var outpatient = new Outpatient
            {
                Id = saved.Id, AppointmentId = saved.AppointmentId, ClinicId = saved.ClinicId, Stage = saved.Stage, Seat = saved.Seat,
                BusyUntil = saved.BusyUntil, StatusText = saved.StatusText, WalkSpeed = SavedWalkSpeed(saved.WalkSpeed),
            };
            outpatient.PlaceAt(new GridCoord(saved.Position.X, saved.Position.Y));
            _outpatients.Add(outpatient);
        }

        foreach (var consult in state.Consults.Where(c => FindOutpatient(c.OutpatientId) is not null && FindStaff(c.StaffId) is not null))
        {
            _consults[consult.ClinicId] = consult;
        }

        _bookedClinicDays.UnionWith(state.BookedClinicDays);
        _nextAppointmentId = Math.Max(state.NextAppointmentId, _appointments.Count == 0 ? 1 : _appointments.Max(a => a.Id) + 1);
        _nextOutpatientId = Math.Max(state.NextOutpatientId, _outpatients.Count == 0 ? 1 : _outpatients.Max(o => o.Id) + 1);

        foreach (var recovery in state.Recovering.Where(r => _patients.ContainsKey(r.PatientId) && FindSpace(r.RoomId) is not null))
        {
            _recovering[recovery.PatientId] = recovery;
        }

        RestorePlannedLists(state.PlannedBookings, state.BookedPlannedDays, state.NextPlannedId);
        RestoreBabies(state.Babies, state.NextBabyId, state.Maternity);
        RestoreHistory(state.History);
        RestoreTrolleys(state.ResusTrolleys, state.Arrests);
        RestoreHelicopters(state.Helicopters, state.NextHelicopterId);
        RestoreIncident(state.Incident, state.NextIncidentId, state.NoIncidentBefore);
        RestoreOutbreaks(state.Outbreaks);
        RestoreDetails(state.Details);
        RestoreFeedback(state.Feedback);
    }

    // ------------------------------------------------------------------ patients

    private PatientState SavePatient(Patient p) => new()
    {
        Id = p.Id, HospitalNumber = p.HospitalNumber, FirstName = p.FirstName, Surname = p.Surname, Sex = p.Sex,
        DateOfBirth = p.DateOfBirth, Age = p.Age, PastHistory = p.PastHistory.ToList(), RegularMedications = p.RegularMedications.ToList(),
        Allergies = p.Allergies.ToList(), AllergyGroups = p.AllergyGroups.ToList(), PreviousVisits = p.PreviousVisits,
        ArrivalMethod = p.ArrivalMethod, ArrivedAt = p.ArrivedAt, PresentingComplaint = p.PresentingComplaint, Symptoms = p.Symptoms.ToList(),
        Condition = p.Condition.Id, Baseline = p.BaselineObservations, InitialSeverity = p.InitialSeverity, Severity = p.Severity,
        AmbulanceHandover = p.AmbulanceHandover, Stage = p.Stage, Outcome = p.Outcome, OutcomeNote = p.OutcomeNote, LeftAt = p.LeftAt,
        Triage = p.Triage, TriageReason = p.TriageReason, TriagedAt = p.TriagedAt, KnownSymptoms = p.KnownSymptoms.ToList(),
        HistoryTaken = p.HistoryTaken, FirstSeenByDoctorAt = p.FirstSeenByDoctorAt, Investigations = p.Investigations.ToList(),
        WorkingDiagnosis = p.WorkingDiagnosis, TreatmentPlan = p.TreatmentPlan.ToList(), EffectiveTreatmentGiven = p.EffectiveTreatmentGiven, MonitorRed = p.MonitorRed, RedReviewed = p.RedReviewed,
        ArrestStartedAt = p.ArrestStartedAt, ArrestCount = p.ArrestCount, StabilisedUntil = p.StabilisedUntil, PostArrestDeathAt = p.PostArrestDeathAt,
        EmergencyId = p.Emergency?.Id, EmergencyStartedAt = p.EmergencyStartedAt, EmergencyPeak = p.EmergencyPeak, EmergencyReviewed = p.EmergencyReviewed, EmergencyTreated = p.EmergencyTreated, EmergencyCount = p.EmergencyCount,
        Analgesia = p.Analgesia, CareSpaceId = p.CareSpaceId, Seat = p.Seat, BusyWithTaskId = p.BusyWithTaskId,
        Mobility = p.Mobility, PendingMove = p.PendingMove, PushedByStaffId = p.PushedByStaffId, QueuedSince = p.QueuedSince,
        TransferAmbulanceDueAt = p.TransferAmbulanceDueAt, CorridorSpot = p.CorridorSpot, CorridorSince = p.CorridorSince, BedIndex = p.BedIndex, ReservedWardId = p.ReservedWardId,
        ForObservation = p.ForObservation, HadSurgery = p.HadSurgery,
        ReservedBedIndex = p.ReservedBedIndex, BedRequestedAt = p.BedRequestedAt, LeftEmergencyAt = p.LeftEmergencyAt,
        AdmittedAt = p.AdmittedAt, DischargeDueAt = p.DischargeDueAt, MedicinesReadyAt = p.MedicinesReadyAt, Timeline = p.Timeline.ToList(),
        SameDay = p.SameDay, PhysioSessions = p.PhysioSessions, LastPhysioAt = p.LastPhysioAt,
        CareLevel = p.CareLevel, DayCase = p.DayCase, PreOp = p.PreOp, SurgeryBookedAt = p.SurgeryBookedAt, SurgeryUrgency = p.SurgeryUrgency, ConsentAt = p.ConsentAt, GroupAndSaveAt = p.GroupAndSaveAt, LastAteAt = p.LastAteAt, SurgeryBreached = p.SurgeryBreached, ReturningToTheatre = p.ReturningToTheatre, Complication = p.Complication, ExtraStayHours = p.ExtraStayHours, WardMoveRequestedAt = p.WardMoveRequestedAt,
        IntensiveCareHours = p.IntensiveCareHours, HighDependencyHours = p.HighDependencyHours,
        LastRefreshmentAt = p.LastRefreshmentAt, Happiness = p.Happiness, VisitsReceived = p.VisitsReceived, CorridorMinutes = p.CorridorMinutes, Wellbeing = p.Wellbeing, ObservationLevel = p.ObservationLevel, NextObsCheckAt = p.NextObsCheckAt, LastMentalHealthReviewAt = p.LastMentalHealthReviewAt, LastTalkingTherapyAt = p.LastTalkingTherapyAt, LiaisonReviewed = p.LiaisonReviewed, Section136 = p.Section136, InSection136Suite = p.InSection136Suite, Section136Overran = p.Section136Overran, MentalHealthAct = p.MentalHealthAct, AmhpDueAt = p.AmhpDueAt, HadToiletAccident = p.HadToiletAccident, PalsListened = p.PalsListened, OperationCancelledWhy = p.OperationCancelledWhy, Stars = p.Stars, Maternity = p.Maternity, PoliceEscort = p.PoliceEscort, BeyondCare = p.BeyondCare, BeyondCareLevel = p.BeyondCareLevel, FireCrewEscort = p.FireCrewEscort, AirAmbulance = p.AirAmbulance, Norovirus = p.Norovirus, GestationWeeks = p.GestationWeeks, Delivered = p.Delivered,
        ObservationHistory = p.ObservationHistory.Select(o => new ObservationState(o.Time, o.Obs)).ToList(),
        Position = PositionOf(p),
    };

    private Patient? LoadPatient(PatientState s)
    {
        if (!Database.Conditions.TryGetValue(s.Condition, out var condition))
        {
            return null;
        }

        var p = new Patient
        {
            Id = s.Id, HospitalNumber = s.HospitalNumber, FirstName = s.FirstName, Surname = s.Surname, Sex = s.Sex,
            DateOfBirth = s.DateOfBirth, Age = s.Age, PastHistory = s.PastHistory, RegularMedications = s.RegularMedications,
            Allergies = s.Allergies, AllergyGroups = s.AllergyGroups, PreviousVisits = s.PreviousVisits, ArrivalMethod = s.ArrivalMethod,
            ArrivedAt = s.ArrivedAt, PresentingComplaint = s.PresentingComplaint, Symptoms = s.Symptoms, Condition = condition,
            BaselineObservations = s.Baseline.AgeYears is null ? s.Baseline with { AgeYears = s.Age } : s.Baseline, InitialSeverity = s.InitialSeverity,
        };
        p.Severity = s.Severity;
        p.AmbulanceHandover = s.AmbulanceHandover;
        p.Stage = s.Stage;
        p.Outcome = s.Outcome;
        p.OutcomeNote = s.OutcomeNote;
        p.LeftAt = s.LeftAt;
        p.Triage = s.Triage;
        p.TriageReason = s.TriageReason;
        p.TriagedAt = s.TriagedAt;
        p.KnownSymptoms.UnionWith(s.KnownSymptoms);
        p.HistoryTaken = s.HistoryTaken;
        p.FirstSeenByDoctorAt = s.FirstSeenByDoctorAt;
        p.Investigations.AddRange(s.Investigations.Where(i => Database.Investigations.ContainsKey(i.InvestigationId)));
        p.WorkingDiagnosis = s.WorkingDiagnosis is { } d && Database.Conditions.ContainsKey(d.ConditionId) ? d : null;
        p.TreatmentPlan.AddRange(s.TreatmentPlan);
        p.EffectiveTreatmentGiven = s.EffectiveTreatmentGiven;
        p.MonitorRed = s.MonitorRed;
        p.RedReviewed = s.RedReviewed;
        p.ArrestCount = s.ArrestCount;
        p.StabilisedUntil = s.StabilisedUntil;
        p.PostArrestDeathAt = s.PostArrestDeathAt;
        p.Emergency = s.EmergencyId is { } emergencyId && Database.Emergencies.TryGetValue(emergencyId, out var emergency) ? emergency : null;
        p.EmergencyStartedAt = s.EmergencyStartedAt;
        p.EmergencyPeak = s.EmergencyPeak;
        p.EmergencyReviewed = s.EmergencyReviewed;
        p.EmergencyTreated = s.EmergencyTreated;
        p.EmergencyCount = s.EmergencyCount;
        p.Analgesia = s.Analgesia;
        p.CareSpaceId = s.CareSpaceId;
        p.Seat = s.Seat;
        p.BusyWithTaskId = s.BusyWithTaskId;
        p.Mobility = s.Mobility;
        p.PendingMove = s.PendingMove;
        p.PushedByStaffId = s.PushedByStaffId;
        p.QueuedSince = s.QueuedSince;
        p.TransferAmbulanceDueAt = s.TransferAmbulanceDueAt;
        p.CorridorSpot = s.CorridorSpot;
        p.CorridorSince = s.CorridorSince;
        p.BedIndex = s.BedIndex;
        p.ReservedWardId = s.ReservedWardId;
        p.ForObservation = s.ForObservation;
        p.HadSurgery = s.HadSurgery;
        p.ReservedBedIndex = s.ReservedBedIndex;
        p.BedRequestedAt = s.BedRequestedAt;
        p.LeftEmergencyAt = s.LeftEmergencyAt;
        p.AdmittedAt = s.AdmittedAt;
        p.DischargeDueAt = s.DischargeDueAt;
        p.MedicinesReadyAt = s.MedicinesReadyAt;
        p.SameDay = s.SameDay;
        p.CareLevel = s.CareLevel;
        p.DayCase = s.DayCase;
        p.PreOp = s.PreOp;
        p.SurgeryBookedAt = s.SurgeryBookedAt;
        p.SurgeryUrgency = s.SurgeryUrgency;
        p.ConsentAt = s.ConsentAt;
        p.GroupAndSaveAt = s.GroupAndSaveAt;
        p.LastAteAt = s.LastAteAt;
        p.SurgeryBreached = s.SurgeryBreached;
        p.ReturningToTheatre = s.ReturningToTheatre;
        p.Complication = s.Complication;
        p.ExtraStayHours = s.ExtraStayHours;
        p.WardMoveRequestedAt = s.WardMoveRequestedAt;
        p.IntensiveCareHours = s.IntensiveCareHours;
        p.HighDependencyHours = s.HighDependencyHours;
        p.PhysioSessions = s.PhysioSessions;
        p.LastPhysioAt = s.LastPhysioAt;
        p.LastRefreshmentAt = s.LastRefreshmentAt;
        p.Happiness = s.Happiness ?? UsualHappiness;
        p.VisitsReceived = s.VisitsReceived;
        p.CorridorMinutes = s.CorridorMinutes;
        p.Wellbeing = s.Wellbeing;
        p.ObservationLevel = s.ObservationLevel;
        p.NextObsCheckAt = s.NextObsCheckAt;
        p.LastMentalHealthReviewAt = s.LastMentalHealthReviewAt;
        p.LastTalkingTherapyAt = s.LastTalkingTherapyAt;
        p.LiaisonReviewed = s.LiaisonReviewed;
        p.Section136 = s.Section136;
        p.InSection136Suite = s.InSection136Suite;
        p.Section136Overran = s.Section136Overran;
        p.MentalHealthAct = s.MentalHealthAct;
        p.AmhpDueAt = s.AmhpDueAt;
        p.HadToiletAccident = s.HadToiletAccident;
        p.PalsListened = s.PalsListened;
        p.OperationCancelledWhy = s.OperationCancelledWhy;
        p.Stars = s.Stars;
        p.Maternity = s.Maternity;
        p.PoliceEscort = s.PoliceEscort;
        p.BeyondCare = s.BeyondCare;
        p.BeyondCareLevel = s.BeyondCareLevel;
        p.FireCrewEscort = s.FireCrewEscort;
        p.AirAmbulance = s.AirAmbulance;
        p.Norovirus = s.Norovirus;
        p.GestationWeeks = s.GestationWeeks;
        p.Delivered = s.Delivered;
        p.RestoreTimeline(s.Timeline);
        foreach (var o in s.ObservationHistory)
        {
            p.RecordObservations(o.Time, o.Obs);
        }

        p.PlaceAt(new GridCoord(s.Position.X, s.Position.Y));
        return p;
    }

    // ------------------------------------------------------------------ staff

    private static StaffState SaveStaff(StaffMember m) => new()
    {
        Id = m.Id, Name = m.Name, Role = m.Role, Grade = m.Grade, Specialty = m.Specialty, DepartmentId = m.DepartmentId, WardId = m.BaseRoomId, Age = m.Age,
        YearsExperience = m.YearsExperience, Skill = m.Skill, Speed = m.Speed, Salary = m.Salary, Fatigue = m.Fatigue, Morale = m.Morale,
        Activity = m.Activity, CurrentTaskId = m.CurrentTaskId, WorkRemainingSeconds = m.WorkRemainingSeconds, BreakEndsAt = m.BreakEndsAt,
        StatusText = m.StatusText, Caseload = m.Caseload.ToList(), TasksCompleted = m.TasksCompleted, Position = PositionOf(m),
        Shift = m.Shift, HasPendingMove = m.HasPendingMove, PendingRoomId = m.PendingRoomId, AssistingTaskId = m.AssistingTaskId, BedsidePatientId = m.BedsidePatientId,
        TemporaryUntil = m.TemporaryUntil, TemporaryKind = m.TemporaryKind,
        Breaks = m.Breaks.Select(b => new BreakState { Start = b.Start, Minutes = b.Minutes, TakenAt = b.TakenAt, Done = b.Done, Requested = b.Requested }).ToList(),
    };

    private static StaffMember LoadStaff(StaffState s)
    {
        var m = new StaffMember
        {
            Id = s.Id, Name = s.Name, Role = s.Role, Grade = s.Grade, Specialty = s.Specialty, DepartmentId = s.DepartmentId, BaseRoomId = s.WardId, Age = s.Age,
            YearsExperience = s.YearsExperience, Skill = s.Skill, Speed = s.Speed, Salary = s.Salary,
        };
        m.Fatigue = s.Fatigue;
        m.Morale = s.Morale;
        m.Activity = s.Activity;
        m.CurrentTaskId = s.CurrentTaskId;
        m.WorkRemainingSeconds = s.WorkRemainingSeconds;
        m.BreakEndsAt = s.BreakEndsAt;
        m.StatusText = s.StatusText;
        m.Caseload.UnionWith(s.Caseload);
        m.TasksCompleted = s.TasksCompleted;
        m.Shift = s.Shift ?? StaffShift.Day;
        m.HasPendingMove = s.HasPendingMove;
        m.PendingRoomId = s.PendingRoomId;
        m.AssistingTaskId = s.AssistingTaskId;
        m.BedsidePatientId = s.BedsidePatientId;
        m.TemporaryUntil = s.TemporaryUntil;
        m.TemporaryKind = s.TemporaryKind;
        m.Breaks.AddRange(s.Breaks.Select(b => new PlannedBreak { Start = b.Start, Minutes = b.Minutes, TakenAt = b.TakenAt, Done = b.Done, Requested = b.Requested }));
        m.PlaceAt(new GridCoord(s.Position.X, s.Position.Y));
        return m;
    }

    // ------------------------------------------------------------------ positions and statistics

    private static PositionState PositionOf(Agent agent) =>
        new(agent.Tile.X, agent.Tile.Y, agent.Destination?.X, agent.Destination?.Y);

    /// <summary>Sets walkers off again towards where they were going.</summary>
    private void Resume(IEnumerable<(int Id, PositionState Position)> saved, Func<int, Agent?> find)
    {
        foreach (var (id, position) in saved)
        {
            if (find(id) is not { } agent || position.ToX is not { } x || position.ToY is not { } y)
            {
                continue;
            }

            var path = PathFor(agent, new GridCoord(x, y));
            if (path.Count > 0)
            {
                agent.FollowPath(path);
            }
            else
            {
                agent.PlaceAt(new GridCoord(x, y));
            }
        }
    }

    /// <summary>Puts a saved car back where it was: on its way in, parked, or driving off.</summary>
    private void ResumeCar(CarSave saved)
    {
        var parks = saved.Trip == CarTrip.Parks;
        if (CarLane is null || saved.Slot < 0 || saved.Slot >= (parks ? ParkingBays.Count : TaxiStands.Count))
        {
            return;
        }

        var passenger = saved.Passenger is { } inside ? LoadPatient(inside) : null;
        var car = new CarVehicle { Id = saved.Id, Trip = saved.Trip, PatientId = saved.PatientId, Passenger = passenger, State = saved.State, Slot = saved.Slot, StoppedAt = saved.StoppedAt };
        car.PlaceAt(new GridCoord(saved.Position.X, saved.Position.Y));
        switch (car.State)
        {
            case CarState.Arriving when passenger is not null:
                DriveIn(car);
                break;
            case CarState.Parked:
                var stop = StoppingTile(car);
                var road = CarLane.Beside(stop);
                var (dx, dy) = parks ? (Math.Sign(stop.X - road.X), Math.Sign(stop.Y - road.Y)) : StarterSite.CarDirection(Site.Layout!.Plan.EntranceSide);
                car.PlaceAt(stop);
                car.FollowAt(stop.X + 0.5, stop.Y + 0.5, (dx, dy));
                break;
            case CarState.BackingOut or CarState.Leaving:
                car.State = CarState.Leaving;
                car.FollowPath(StraightRoute(car.Tile, new[] { CarLane.Beside(car.Tile), CarLane.Exit }));
                break;
            default:
                return;
        }

        _cars.Add(car);
    }

    /// <summary>Puts an ambulance back on the road it was taking.</summary>
    private void ResumeAmbulance(AmbulanceVehicle ambulance)
    {
        switch (ambulance.State)
        {
            case AmbulanceState.Driving when ambulance.BaySlot is { } slot:
                DriveToBay(ambulance, slot);
                break;
            case AmbulanceState.AtBay when ambulance.BaySlot is { } slot:
                // Parked in its bay, nose out (older saves parked it elsewhere).
                var parking = AmbulanceParkingTiles[slot];
                var rear = AmbulanceBayPatientTiles[slot];
                ambulance.FollowAt(parking.X + 0.5, parking.Y + 0.5, (Math.Sign(rear.X - parking.X), Math.Sign(rear.Y - parking.Y)));
                ambulance.Reversing = true;
                break;
            case AmbulanceState.Driving:
                RouteAmbulanceToBay(ambulance);
                break;
            case AmbulanceState.Departing:
                ambulance.FollowPath(RouteOffSite(ambulance.Tile));
                break;
        }
    }

    private StatsState CaptureStats()
    {
        var s = Stats;
        return new StatsState
        {
            Counters = new Dictionary<string, long>
            {
                ["arrivals"] = s.ArrivalsTotal, ["ambulance_arrivals"] = s.AmbulanceArrivalsTotal, ["departed"] = s.DepartedTotal,
                ["within_four_hours"] = s.DepartedWithinFourHours, ["discharged"] = s.Discharged, ["transferred"] = s.Transferred,
                ["admitted"] = s.Admitted, ["ward_discharges"] = s.WardDischarges, ["ward_deaths"] = s.WardDeaths,
                ["ward_corrections"] = s.WardDiagnosesCorrected, ["deaths"] = s.Deaths, ["left_unseen"] = s.LeftWithoutBeingSeen,
                ["diagnoses"] = s.DiagnosesMade, ["diagnoses_correct"] = s.DiagnosesCorrect, ["missed"] = s.MissedDiagnoses,
                ["reputation_penalties"] = s.ReputationPenalties, ["investigation_cost"] = s.InvestigationCost, ["medication_cost"] = s.MedicationCost,
                ["scans"] = s.ScansDone, ["operations"] = s.OperationsDone, ["planned_done"] = s.PlannedDone, ["planned_cancelled"] = s.PlannedCancelled,
                ["minutes_in_department"] = s.MinutesInDepartmentTotal, ["seen_by_doctor"] = s.SeenByDoctorTotal,
                ["minutes_to_doctor"] = s.MinutesToDoctorTotal, ["handovers"] = s.HandoversTotal, ["handover_minutes"] = s.HandoverMinutesTotal,
                ["cardiac_arrests"] = s.CardiacArrests, ["arrests_rosc"] = s.ArrestsRosc, ["arrest_survivors"] = s.ArrestSurvivors,
                ["seconds_to_cpr"] = s.SecondsToCprTotal, ["cpr_starts"] = s.CprStarts, ["seconds_to_shock"] = s.SecondsToShockTotal, ["first_shocks"] = s.FirstShocks,
                ["ward_emergencies"] = s.WardEmergencies, ["ward_emergencies_treated"] = s.WardEmergenciesTreated, ["ward_emergencies_settled"] = s.WardEmergenciesSettled,
                ["seconds_to_emergency_treatment"] = s.SecondsToEmergencyTreatmentTotal,
            },
            TriagedTotal = new Dictionary<TriageCategory, int>(s.TriagedTotal),
            RecentTimeToDoctor = s.RecentTimeToDoctor.ToList(),
            RecentHandoverMinutes = s.RecentHandoverMinutes.ToList(),
            RecentCorridorMinutes = s.RecentCorridorMinutes.ToList(),
            CorridorCareTotal = s.CorridorCareTotal,
        };
    }

    private void RestoreStats(StatsState state)
    {
        var s = Stats;
        int I(string key) => (int)state.Counters.GetValueOrDefault(key);
        s.ArrivalsTotal = I("arrivals");
        s.AmbulanceArrivalsTotal = I("ambulance_arrivals");
        s.DepartedTotal = I("departed");
        s.DepartedWithinFourHours = I("within_four_hours");
        s.Discharged = I("discharged");
        s.Transferred = I("transferred");
        s.Admitted = I("admitted");
        s.WardDischarges = I("ward_discharges");
        s.WardDeaths = I("ward_deaths");
        s.WardDiagnosesCorrected = I("ward_corrections");
        s.ScansDone = I("scans");
        s.OperationsDone = I("operations");
        s.PlannedDone = I("planned_done");
        s.PlannedCancelled = I("planned_cancelled");
        s.Deaths = I("deaths");
        s.LeftWithoutBeingSeen = I("left_unseen");
        s.DiagnosesMade = I("diagnoses");
        s.DiagnosesCorrect = I("diagnoses_correct");
        s.MissedDiagnoses = I("missed");
        s.ReputationPenalties = I("reputation_penalties");
        s.InvestigationCost = state.Counters.GetValueOrDefault("investigation_cost");
        s.MedicationCost = state.Counters.GetValueOrDefault("medication_cost");
        s.MinutesInDepartmentTotal = state.Counters.GetValueOrDefault("minutes_in_department");
        s.SeenByDoctorTotal = I("seen_by_doctor");
        s.MinutesToDoctorTotal = state.Counters.GetValueOrDefault("minutes_to_doctor");
        s.HandoversTotal = I("handovers");
        s.HandoverMinutesTotal = state.Counters.GetValueOrDefault("handover_minutes");
        s.CardiacArrests = I("cardiac_arrests");
        s.ArrestsRosc = I("arrests_rosc");
        s.ArrestSurvivors = I("arrest_survivors");
        s.SecondsToCprTotal = state.Counters.GetValueOrDefault("seconds_to_cpr");
        s.CprStarts = I("cpr_starts");
        s.SecondsToShockTotal = state.Counters.GetValueOrDefault("seconds_to_shock");
        s.FirstShocks = I("first_shocks");
        s.WardEmergencies = I("ward_emergencies");
        s.WardEmergenciesTreated = I("ward_emergencies_treated");
        s.WardEmergenciesSettled = I("ward_emergencies_settled");
        s.SecondsToEmergencyTreatmentTotal = state.Counters.GetValueOrDefault("seconds_to_emergency_treatment");
        foreach (var (category, count) in state.TriagedTotal)
        {
            s.TriagedTotal[category] = count;
        }

        s.RecentTimeToDoctor.Clear();
        foreach (var v in state.RecentTimeToDoctor)
        {
            s.RecentTimeToDoctor.Enqueue(v);
        }

        s.RecentHandoverMinutes.Clear();
        foreach (var v in state.RecentHandoverMinutes)
        {
            s.RecentHandoverMinutes.Enqueue(v);
        }

        s.RecentCorridorMinutes.Clear();
        foreach (var v in state.RecentCorridorMinutes)
        {
            s.RecentCorridorMinutes.Enqueue(v);
        }

        s.CorridorCareTotal = state.CorridorCareTotal;
    }
}
