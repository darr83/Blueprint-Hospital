using BlueprintHospital.Simulation.Data.Models;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Medical;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.World;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>Staff AI: the task board, priorities, choosing work, walking to it and doing it.</summary>
public sealed partial class HospitalSimulation
{
    private const double FatigueWhenWorkingPerHour = 0.10;
    private const double FatigueWhenIdlePerHour = 0.02;
    private const double BreakThreshold = 0.75;
    private static readonly TimeSpan BreakLength = TimeSpan.FromMinutes(20);

    // Priority bands, highest first (see the specification's staff priorities).
    private const double RedImmediate = 1000;
    private const double AmberDeteriorating = 800;
    private const double RedOngoing = 700;
    private const double Handover = 650;
    private const double TriageBand = 600;
    private const double AmberRoutine = 500;
    private const double GreenRoutine = 300;
    private const double Administrative = 100;

    internal ClinicalTask AddTask(TaskKind kind, StaffRole role, Patient patient, double minutes, string label, string? detail = null)
    {
        var task = new ClinicalTask
        {
            Id = _nextTaskId++,
            Kind = kind,
            Role = role,
            PatientId = patient.Id,
            CreatedAt = Now,
            Minutes = minutes,
            Label = label,
            Detail = detail,
        };
        if (kind == TaskKind.Surgery && OperationRoom(detail) == CareSpaceKind.Theatre)
        {
            BookSurgery(patient, detail);
        }

        task.Priority = PriorityOf(task, patient);
        _tasks[task.Id] = task;
        _tasksAdded[role] = TasksAddedFor(role) + 1;
        return task;
    }

    internal bool HasTask(Patient patient, TaskKind kind) =>
        _tasks.Values.Any(t => t.PatientId == patient.Id && t.Kind == kind);

    internal void CancelTasksFor(Patient patient)
    {
        foreach (var task in _tasks.Values.Where(t => t.PatientId == patient.Id).ToList())
        {
            RemoveTask(task);
        }

        patient.BusyWithTaskId = null;
    }

    private void RemoveTask(ClinicalTask task)
    {
        _tasks.Remove(task.Id);
        if (task.AssignedStaffId is { } staffId && FindStaff(staffId) is { } member && member.CurrentTaskId == task.Id)
        {
            member.CurrentTaskId = null;
            member.Activity = StaffActivity.Idle;
            member.StatusText = "Available";
        }

        if (FindPatient(task.PatientId) is { } patient && patient.BusyWithTaskId == task.Id)
        {
            patient.BusyWithTaskId = null;
        }

        if (task.Kind == TaskKind.MovePatient && FindPatient(task.PatientId) is { } pushed && pushed.PushedByStaffId is { } pusher && pusher == task.AssignedStaffId)
        {
            EndPush(pushed);
        }

        if (task.SpaceId is { } spaceId && FindSpace(spaceId) is { } room && room.ReservedByStaffId == task.AssignedStaffId)
        {
            room.ReservedByStaffId = null;
        }
    }

    /// <summary>
    /// Clinical urgency first: Red emergencies, deteriorating Amber patients, ongoing Red care,
    /// then other Amber, Green and finally administrative work. Within a band, longer waits come first.
    /// </summary>
    private double PriorityOf(ClinicalTask task, Patient patient)
    {
        double band;
        switch (task.Kind)
        {
            case TaskKind.Register:
                band = Administrative;
                break;
            case TaskKind.AmbulanceHandover:
                band = Handover;
                break;
            case TaskKind.Triage:
                band = TriageBand;
                break;
            case TaskKind.StayWithPatient or TaskKind.RedReview or TaskKind.EmergencyReview or TaskKind.EmergencyTreatment:
                band = BedsideBand;
                break;
            default:
                var news = patient.LatestObservations?.News2.Total ?? 0;
                band = patient.Triage switch
                {
                    TriageCategory.Red when patient.FirstSeenByDoctorAt is null || task.Kind == TaskKind.Observations => RedImmediate,
                    TriageCategory.Red => RedOngoing,
                    TriageCategory.Amber when news >= 5 => AmberDeteriorating,
                    TriageCategory.Amber => AmberRoutine,
                    _ => GreenRoutine,
                };

                if (task.Kind is TaskKind.Discharge or TaskKind.WardDischarge)
                {
                    band -= 50;
                }

                if (task.Kind == TaskKind.Observations && patient.Triage != TriageCategory.Red && news < 5 && IsWaitingForCare(patient))
                {
                    // Repeat obs on someone stable who is still waiting come after the care of patients already in a
                    // cubicle, so a full waiting room can't take every nurse off treatment and stall A&E altogether.
                    band = Math.Min(band, GreenRoutine) - 30;
                }

                if (task.Kind == TaskKind.Surgery && patient.Condition.IsPlanned && patient.Triage != TriageCategory.Red)
                {
                    // Planned lists wait behind every emergency, however long they have waited.
                    band = GreenRoutine - 160;
                }

                if (task.Kind == TaskKind.Surgery && patient.SurgeryUrgency == SurgeryUrgency.Immediate)
                {
                    // Life, limb or organ at risk: ahead of everything else in theatre.
                    band = Math.Max(band, RedImmediate);
                }

                break;
        }

        var waitedMinutes = (Now - task.CreatedAt).TotalMinutes;
        var priority = band + Math.Min(waitedMinutes, 150);

        // A job that has waited over two and a half hours keeps climbing (up to just below ongoing Red care), so a
        // busy department can't leave a minors patient's 2-minute test behind every fresh Amber obs round forever.
        // Planned lists and paperwork stay at the back.
        if (waitedMinutes > 150 && band >= GreenRoutine - 50 && band < RedOngoing)
        {
            priority = Math.Max(priority, Math.Min(priority + ((waitedMinutes - 150) * 1.5), RedOngoing - 1));
        }

        return priority;
    }

    private static bool IsWaitingForCare(Patient patient) =>
        patient.Stage is PatientStage.WaitingForSpace or PatientStage.InAmbulanceQueue;

    private void UpdateTaskPriorities()
    {
        foreach (var task in _tasks.Values)
        {
            if (FindPatient(task.PatientId) is { } patient)
            {
                task.Priority = PriorityOf(task, patient);
            }
        }
    }

    // ---------------------------------------------------------------- staff loop

    /// <summary>Shifts change at 08:00 and 20:00: the outgoing team hand over and go home (see the shifts file).</summary>
    private static readonly int[] ShiftChangeHours = { DayShiftStartHour, NightShiftStartHour };

    private void HandleShiftChange()
    {
        if (Now.Minute != 0 || Now.Second != 0 || !ShiftChangeHours.Contains(Now.Hour))
        {
            return;
        }

        var coming = _staff.Count(s => s.Shift == CurrentShift);
        Notifications.Add(Now, NotificationLevel.Info, Now.Hour == DayShiftStartHour
            ? $"Day shift has started: {coming} staff are coming in and the night team are handing over."
            : $"Night shift has started: {coming} staff are coming in and the day team are handing over.");
    }

    /// <summary>
    /// How long an idle member of staff waits before looking through the job list again when nothing new has
    /// been added. With 300 staff and hundreds of jobs, looking every game second was most of the game's work.
    /// </summary>
    private static readonly TimeSpan IdleJobLookEvery = TimeSpan.FromSeconds(5);

    private readonly Dictionary<int, DateTime> _nextJobLook = new();
    private readonly Dictionary<int, long> _tasksAddedAtLook = new();

    /// <summary>Jobs added so far for each kind of staff, so idle staff know when there is something new for them.</summary>
    private readonly Dictionary<StaffRole, long> _tasksAdded = new();

    private long TasksAddedFor(StaffRole role) => _tasksAdded.GetValueOrDefault(role);

    private void UpdateStaff(double dt)
    {
        HandleShiftChange();
        if (PlayerDoctorId is not null && PlayerDoctor is null)
        {
            // The doctor being played has been let go.
            ReleaseControl();
        }

        RescueUndecidedPatients();
        foreach (var member in _staff)
        {
            if (UpdatePlayerDoctor(member, dt))
            {
                continue;
            }

            if (UpdateCrashResponder(member))
            {
                continue;
            }

            if (UpdateTraumaResponder(member))
            {
                continue;
            }

            if (UpdateAssisting(member))
            {
                continue;
            }

            if (UpdateDuty(member))
            {
                if (!member.IsOnDuty)
                {
                    StopCleaning(member);
                }

                continue;
            }

            var working = member.CurrentTaskId is not null || member.Activity == StaffActivity.Working;
            member.Fatigue = Math.Clamp(member.Fatigue + ((working ? FatigueWhenWorkingPerHour : FatigueWhenIdlePerHour) * dt / 3600.0), 0, 1);

            switch (member.Activity)
            {
                case StaffActivity.WalkingToBreak when !member.IsMoving:
                    member.Activity = StaffActivity.OnBreak;
                    member.StatusText = $"On a break · back at {member.BreakEndsAt:HH:mm}";
                    continue;

                case StaffActivity.OnBreak:
                    member.Fatigue = Math.Max(0.1, member.Fatigue - (dt / BreakLength.TotalSeconds * 0.7));
                    if (Now >= member.BreakEndsAt)
                    {
                        FinishBreak(member);
                        member.Activity = StaffActivity.Idle;
                        member.StatusText = "Available";
                        member.BreakEndsAt = null;
                    }

                    continue;
            }

            if (member.Activity is StaffActivity.WalkingToBreak)
            {
                continue;
            }

            if (member.PagedUntil is { } paged)
            {
                if (Now < paged && member.CurrentTaskId is not null)
                {
                    continue;
                }

                member.PagedUntil = null;
            }

            if (UpdateCleaner(member))
            {
                continue;
            }

            if (IsClinicStaff(member))
            {
                UpdateClinicStaff(member);
                continue;
            }

            if (ServePharmacyCounter(member))
            {
                continue;
            }

            if (member.CurrentTaskId is { } taskId && _tasks.TryGetValue(taskId, out var task))
            {
                ProgressTask(member, task, dt);
            }
            else
            {
                member.CurrentTaskId = null;
                if (member.BedsidePatientId is null && _nextJobLook.TryGetValue(member.Id, out var look) && Now < look && TasksAddedFor(member.Role) == _tasksAddedAtLook.GetValueOrDefault(member.Id))
                {
                    // Nothing for them a moment ago and no new job since: look again in a few seconds.
                    continue;
                }

                ChooseTask(member);
                if (member.CurrentTaskId is null && member.Activity == StaffActivity.Idle)
                {
                    _nextJobLook[member.Id] = Now + IdleJobLookEvery;
                    _tasksAddedAtLook[member.Id] = TasksAddedFor(member.Role);
                }
                else
                {
                    _nextJobLook.Remove(member.Id);
                }
            }
        }
    }

    private void ChooseTask(StaffMember member)
    {
        // Someone sitting with a red-monitor patient only works on that patient, and takes no breaks.
        var bedside = member.BedsidePatientId is { } bedsideId ? FindPatient(bedsideId) : null;
        var candidates = _tasks.Values
            .Where(t => t.AssignedStaffId is null && (bedside is not null
                ? IsBedsideWork(t, member, bedside) && CanStart(t)
                : (t.Role == member.Role || NurseCanCover(t, member) || AssistantCanCover(t, member) || NurseCanSit(t, member) || AnaesthetistCanCover(t, member) || MidwifeCanCover(t, member) || ChildrensNurseCanCover(t, member) || PaediatricianCanCover(t, member) || PsychiatristCanCover(t, member) || MentalHealthNurseCanCover(t, member) || SupportWorkerCanCover(t, member) || MentalHealthActDoctorCanCover(t, member)) && CanStart(t) && IsForMember(t, member)))
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.Id);

        var best = candidates.FirstOrDefault();

        if (bedside is not null && best is null)
        {
            StayAtBedside(member, bedside);
            return;
        }

        if (bedside is null && DueBreak(member) is { } due && CanTakeBreak(member, due, best))
        {
            TakeBreak(member, due);
            return;
        }

        if (bedside is null && member.Role != StaffRole.Receptionist && member.Fatigue >= BreakThreshold && (best is null || best.Priority < RedOngoing))
        {
            TakeBreak(member);
            return;
        }

        if (best is null)
        {
            member.Activity = StaffActivity.Idle;
            if (IdleWalkabout(member))
            {
                return;
            }

            member.StatusText = "Available";
            WalkTo(member, HomeTile(member));
            return;
        }

        if (_walkabouts.TryGetValue(member.Id, out var walkabout))
        {
            walkabout.To = null;
            walkabout.Until = null;
        }

        best.AssignedStaffId = member.Id;
        member.CurrentTaskId = best.Id;
        member.Activity = StaffActivity.WalkingToTask;
        var patient = _patients[best.PatientId];
        member.StatusText = $"{best.Label}: {patient.FullName}";
        if (best.Kind == TaskKind.MovePatient)
        {
            WalkTo(member, StaffPositionFor(best, patient));
            return;
        }

        if (best.Kind == TaskKind.DeliverMedicines)
        {
            // The patient isn't tied up while their medicines are on the way.
            member.StatusText = $"Collecting medicines for {patient.FullName}";
            return;
        }

        if (best.Kind == TaskKind.CarryBaby)
        {
            // Mum isn't tied up while a nurse fetches (or brings back) her baby.
            member.StatusText = best.Label;
            return;
        }

        if (best.Kind == TaskKind.StayWithPatient)
        {
            // Sitting with them doesn't stop nurses and doctors treating the patient at the same time.
            member.StatusText = $"Going to sit with {patient.FullName}";
            WalkTo(member, BedsideSpot(patient));
            return;
        }

        patient.BusyWithTaskId = best.Id;

        if (best.Kind == TaskKind.Triage && patient.CorridorSpot is null && FreeTriageRoom() is { } triage)
        {
            triage.ReservedByStaffId = member.Id;
            best.SpaceId = triage.Id;
            ReleaseSeat(patient);
            WalkTo(patient, triage.PatientSpot);
            patient.Log(Now, "Called through to triage.");
        }
        else if (ServiceRoomKind(best) is not null)
        {
            StartServiceTask(member, best, patient);
        }
        else if (best.Kind == TaskKind.EscortToWard)
        {
            StartEscortToWard(patient);
        }
        else if (best.Kind == TaskKind.EscortToTransfer && AmbulanceFor(patient) is { BaySlot: { } slot })
        {
            ReleaseSpace(patient);
            WalkTo(patient, AmbulanceBayPatientTiles[slot]);
        }

        if (best.Kind == TaskKind.DoctorAssessment)
        {
            member.Caseload.Add(patient.Id);
        }

        // Paged doctors wait for the tannoy call to finish; ProgressTask walks them over afterwards.
        if (!PageForResus(member, best, patient))
        {
            WalkTo(member, StaffPositionFor(best, patient));
        }
    }

    /// <summary>Midwives do the nursing work for mothers on their ward (observations, discharge).</summary>
    private bool MidwifeCanCover(ClinicalTask task, StaffMember member) =>
        member.Role == StaffRole.Midwife && task.Role == StaffRole.Nurse && task.Kind is not (TaskKind.MovePatient or TaskKind.CarryBaby or TaskKind.StayWithPatient);

    /// <summary>
    /// Healthcare assistants take routine observations and do bedside tests (ECGs, blood sugars, urine dips)
    /// and take blood samples for nurses, as they do in NHS A&amp;Es and wards. Red patients' observations stay with a registered nurse.
    /// </summary>
    private bool AssistantCanCover(ClinicalTask task, StaffMember member) =>
        member.Role == StaffRole.HealthcareAssistant && task.Role == StaffRole.Nurse
        && task.Kind is TaskKind.Observations or TaskKind.BedsideTest or TaskKind.TakeBloods
        && FindPatient(task.PatientId) is { } patient && patient.Triage != TriageCategory.Red;

    /// <summary>A nurse pushes a patient themselves when the move has waited too long for a porter.</summary>
    private bool NurseCanCover(ClinicalTask task, StaffMember member) =>
        task.Kind is TaskKind.MovePatient or TaskKind.DeliverMedicines && member.Role == StaffRole.Nurse && Now - task.CreatedAt >= NurseCoversPorterAfter;

    /// <summary>Goes to the staff room for a planned break, or (with none given) an extra break because they're worn out.</summary>
    private void TakeBreak(StaffMember member, PlannedBreak? planned = null)
    {
        if (planned is null)
        {
            planned = new PlannedBreak { Start = Now, Minutes = (int)BreakLength.TotalMinutes + RotaRandom.Range(0, 5) };
            member.Breaks.Add(planned);
            member.Breaks.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        planned.TakenAt = Now;
        var seats = SpacesOfKind(CareSpaceKind.StaffRoom).SelectMany(s => s.Seats).ToList();
        var seat = seats.Count > 0 ? FreeSpot(member, seats[(member.Id - 1) % seats.Count]) : HomeTile(member);
        member.Activity = StaffActivity.WalkingToBreak;
        member.BreakEndsAt = Now + TimeSpan.FromMinutes(planned.Minutes);
        member.StatusText = planned.IsMeal ? $"Meal break · back at {member.BreakEndsAt:HH:mm}" : $"Tea break · back at {member.BreakEndsAt:HH:mm}";
        WalkTo(member, seat);
    }

    /// <summary>Whether the task can be picked up now (patient free and not walking, room available).</summary>
    private bool CanStart(ClinicalTask task)
    {
        if (!_patients.TryGetValue(task.PatientId, out var patient) || !patient.IsInDepartment && patient.Stage != PatientStage.WalkingIn)
        {
            return false;
        }

        // Nothing else happens to a patient in cardiac arrest.
        if (patient.InArrest)
        {
            return false;
        }

        // Up for a walk on the ward: they are on their way back to bed.
        if (OutOfBedForWalk(patient))
        {
            return false;
        }

        // In the lounge or garden: only a look-in happens there; anything else waits until they are back in their room.
        if (InDayRoom(patient) && task.Kind is not (TaskKind.ObservationCheck or TaskKind.StayWithPatient))
        {
            return false;
        }

        if (task.Kind == TaskKind.MovePatient)
        {
            return patient.PendingMove is not null;
        }

        // Coming round after an operation: nothing else until they are awake (except going back to theatre).
        if (_theatreRecovery.TryGetValue(patient.Id, out var waking) && !(waking.Returning && task.Kind == TaskKind.Surgery))
        {
            return false;
        }

        if (task.Kind is TaskKind.StayWithPatient or TaskKind.CarryBaby or TaskKind.DeliverMedicines)
        {
            return true;
        }

        if (patient.BusyWithTaskId is not null && patient.BusyWithTaskId != task.Id)
        {
            return false;
        }

        return task.Kind switch
        {
            TaskKind.Register => patient.Stage == PatientStage.WaitingToRegister && _receptionQueue.Count > 0 && _receptionQueue[0] == patient.Id,
            TaskKind.Triage => FreeTriageRoom() is not null && !patient.IsMoving,
            TaskKind.Surgery when !ReadyForTheatre(patient) => false,
            // With every bay taken, the transfer crew come in and collect the patient from their cubicle,
            // so a full ambulance bay can't leave transfer patients (and their cubicles) stuck for good.
            TaskKind.EscortToTransfer => AmbulanceFor(patient) is { State: Transport.AmbulanceState.AtBay or Transport.AmbulanceState.WaitingForBay },
            _ => !patient.IsMoving || patient.Stage == PatientStage.InTreatmentSpace,
        };
    }

    /// <summary>Where staff stand to do the task.</summary>
    private GridCoord StaffPositionFor(ClinicalTask task, Patient patient)
    {
        switch (task.Kind)
        {
            case TaskKind.Register:
                return MainWaitingRoom?.StaffSpot ?? EntranceTile;
            case TaskKind.Triage when task.SpaceId is { } triageId && FindSpace(triageId) is { } triage:
                return triage.StaffSpot;
            case TaskKind.Imaging or TaskKind.Surgery or TaskKind.DispenseMedicines or TaskKind.Procedure when task.SpaceId is { } roomId && FindSpace(roomId) is { IsServiceRoom: true } room:
                return room.StaffSpot;
            case TaskKind.MovePatient:
                // Beside the patient where they are now, not where they are going.
                if (patient.CareSpaceId is { } here && FindSpace(here) is { } current && current.PatientSpot == patient.Tile)
                {
                    return current.StaffSpot;
                }

                if (BedOf(patient) is { } lyingIn && lyingIn.PatientSpot == patient.Tile)
                {
                    return lyingIn.StaffSpot;
                }

                if (_spaces.Values.FirstOrDefault(s => s.IsServiceRoom && s.PatientSpot == patient.Tile) is { } table)
                {
                    return table.StaffSpot;
                }

                return BesideTile(patient.Tile);
        }

        if (task.Kind == TaskKind.ObservationCheck && BedOf(patient) is { } own && patient.Tile != own.PatientSpot)
        {
            // Looked in on wherever they are: the lounge, the garden or walking about.
            return BesideTile(patient.Tile);
        }

        if (patient.CorridorSpot is { } parked && patient.Tile == parked && !patient.IsMoving)
        {
            return CorridorStaffSpot(parked);
        }

        if (BedOf(patient) is { } bed)
        {
            // A mother still in the delivery room after the birth is seen where she is, not at her empty ward bed.
            return patient.Maternity && !patient.IsMoving && patient.Tile != bed.PatientSpot && _recovering.ContainsKey(patient.Id)
                ? BesideTile(patient.Tile)
                : bed.StaffSpot;
        }

        if (patient.CareSpaceId is { } spaceId && task.Kind != TaskKind.EscortToTransfer && FindSpace(spaceId) is { } space)
        {
            return space.StaffSpot;
        }

        return BesideTile(patient.Destination ?? patient.Tile);
    }

    private GridCoord BesideTile(GridCoord target)
    {
        // Standing beside someone, not on the chair next to theirs (where someone else may be sitting).
        var steps = new[] { (1, 0), (0, 1), (-1, 0), (0, -1) }
            .Select(d => new GridCoord(target.X + d.Item1, target.Y + d.Item2))
            .Where(t => Nav.CanStep(target, t))
            .ToList();
        return steps.Cast<GridCoord?>().FirstOrDefault(t => !IsSeat(t!.Value)) ?? steps.Cast<GridCoord?>().FirstOrDefault() ?? target;
    }

    /// <summary>
    /// A triage room no nurse is using, with nobody still in its chair (someone triaged who needs a wheelchair
    /// waits there for the porter, and the next patient isn't sat on top of them).
    /// </summary>
    private CareSpace? FreeTriageRoom() => SpacesOfKind(CareSpaceKind.Triage).FirstOrDefault(t => t.ReservedByStaffId is null && !SomeoneLyingOn(t.PatientSpot));

    private GridCoord PatientPositionFor(ClinicalTask task, Patient patient) => task.Kind switch
    {
        TaskKind.Register => QueueTile(0),
        TaskKind.Triage when task.SpaceId is { } id && FindSpace(id) is { } triage => triage.PatientSpot,
        TaskKind.Surgery when task.Phase is SurgeryPhase.Waiting or SurgeryPhase.Anaesthetic && !task.Started && AnaestheticRoomFor(task) is { } anaesthetic => anaesthetic.PatientSpot,
        TaskKind.Imaging or TaskKind.Surgery or TaskKind.Procedure when task.SpaceId is { } id && FindSpace(id) is { IsServiceRoom: true } room => room.PatientSpot,
        _ => patient.PendingMove ?? patient.Destination ?? patient.Tile,
    };

    private void ProgressTask(StaffMember member, ClinicalTask task, double dt)
    {
        if (!_patients.TryGetValue(task.PatientId, out var patient) || (!patient.IsInDepartment && task.Kind != TaskKind.Register))
        {
            RemoveTask(task);
            return;
        }

        if (task.Kind == TaskKind.MovePatient)
        {
            ProgressPush(member, task, patient);
            return;
        }

        if (task.Kind == TaskKind.StayWithPatient)
        {
            ProgressBedsideCall(member, task, patient);
            return;
        }

        if (task.Kind == TaskKind.CarryBaby)
        {
            ProgressCarryBaby(member, task, patient);
            return;
        }

        if (task.Kind == TaskKind.DeliverMedicines)
        {
            ProgressDeliverMedicines(member, task, patient);
            return;
        }

        if (ProgressAnaesthetic(member, task, patient, dt))
        {
            return;
        }

        if (!task.Started)
        {
            var staffSpot = StaffPositionFor(task, patient);
            if (!member.IsMoving && member.Tile != staffSpot)
            {
                WalkTo(member, staffSpot);
            }

            var patientInPlace = !patient.IsMoving && patient.PendingMove is null && patient.Tile == PatientPositionFor(task, patient);
            if (member.IsMoving || !patientInPlace)
            {
                return;
            }

            task.Started = true;
            member.Activity = StaffActivity.Working;
            member.WorkRemainingSeconds = task.Minutes * 60 * member.DurationFactor * Random.Range(0.85, 1.15);
            if (task.Kind == TaskKind.Surgery && member.Role == StaffRole.Surgeon)
            {
                // Consultants are quickest; anyone operating outside their specialty is slower.
                member.WorkRemainingSeconds *= OperatingPace(member, SurgeryDepartment(task.Detail));
            }

            OperationStarted(task, patient);
        }

        member.WorkRemainingSeconds -= dt;
        if (member.WorkRemainingSeconds > 0)
        {
            return;
        }

        _tasks.Remove(task.Id);
        member.CurrentTaskId = null;
        member.Activity = StaffActivity.Idle;
        member.StatusText = "Available";
        member.TasksCompleted++;
        if (patient.BusyWithTaskId == task.Id)
        {
            patient.BusyWithTaskId = null;
        }

        if (task.SpaceId is { } spaceId && FindSpace(spaceId) is { } usedRoom && usedRoom.ReservedByStaffId == member.Id)
        {
            usedRoom.ReservedByStaffId = null;
        }

        CompleteTask(member, task, patient);
    }
}
