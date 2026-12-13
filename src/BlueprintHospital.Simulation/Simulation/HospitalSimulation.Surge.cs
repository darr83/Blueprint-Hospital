using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>The surge actions a hospital can take on a busy day.</summary>
public enum SurgeAction
{
    /// <summary>Four bank nurses and two bank doctors join A&amp;E for this shift.</summary>
    BankStaff,

    /// <summary>One agency member of staff of any kind for 24 hours, at a high day rate.</summary>
    AgencyStaff,

    /// <summary>Ward patients nearly ready to go home are sent home now, freeing their beds.</summary>
    DischargePush,

    /// <summary>Tomorrow's planned operations and procedures are put off, keeping theatres and beds for emergencies.</summary>
    PostponePlanned,

    /// <summary>Ambulance control sends most new ambulances to other hospitals for four hours.</summary>
    AmbulanceDivert,
}

/// <summary>Whether a surge action can be taken now, what it costs and why not.</summary>
public sealed record SurgeOption(SurgeAction Action, string Name, string Detail, long Cost, bool Available, string? Reason);

/// <summary>
/// Surge actions for busy days: call in bank or agency staff (paid by the shift, a lot more than staff of
/// your own), push discharges, put off tomorrow's planned lists or ask ambulance control for a short divert.
/// No fines: they cost money, income or goodwill, and each has a limit.
/// </summary>
public sealed partial class HospitalSimulation
{
    public const long BankStaffCost = 4_800;

    public const long AgencyStaffCost = 2_100;

    public const long DischargePushCost = 1_500;

    /// <summary>How long a divert lasts.</summary>
    public static readonly TimeSpan DivertLength = TimeSpan.FromHours(4);

    /// <summary>The share of new ambulances sent elsewhere while on divert (the sickest still come here).</summary>
    public const double DivertShare = 0.7;

    /// <summary>Ward patients due home within this long go now in a discharge push.</summary>
    public static readonly TimeSpan DischargePushWindow = TimeSpan.FromHours(24);

    /// <summary>The roles agency staff can be booked for.</summary>
    public static readonly IReadOnlyList<StaffRole> AgencyRoles = new[]
    {
        StaffRole.Nurse, StaffRole.Doctor, StaffRole.HealthcareAssistant, StaffRole.Porter, StaffRole.Radiographer, StaffRole.Midwife, StaffRole.Anaesthetist,
    };

    private DateTime? _divertUntil;
    private DateTime? _lastDivertDay;
    private DateTime? _lastDischargePushDay;
    private DateTime? _postponedPlannedDay;

    /// <summary>Ambulances are being sent elsewhere until then, if on divert.</summary>
    public DateTime? DivertUntil => _divertUntil is { } until && until > Now ? until : null;

    /// <summary>The surge actions, and whether each can be taken now.</summary>
    public IReadOnlyList<SurgeOption> SurgeOptions()
    {
        var list = new List<SurgeOption>();
        var emergencyOpen = IsEmergencyOpen;
        list.Add(new SurgeOption(SurgeAction.BankStaff, "Call in bank staff", $"4 nurses and 2 doctors join A&E until the end of this {ShiftName(CurrentShift)} shift.",
            BankStaffCost, emergencyOpen && CanAfford(BankStaffCost), !emergencyOpen ? "A&E isn't open yet." : !CanAfford(BankStaffCost) ? "Not enough money." : null));
        list.Add(new SurgeOption(SurgeAction.AgencyStaff, "Book agency staff", "One member of staff of any kind for 24 hours, wherever they are needed.",
            AgencyStaffCost, CanAfford(AgencyStaffCost), CanAfford(AgencyStaffCost) ? null : "Not enough money."));

        var pushable = DischargePushPatients().Count;
        var pushedToday = _lastDischargePushDay == Now.Date;
        list.Add(new SurgeOption(SurgeAction.DischargePush, "Discharge push", $"Send home the {pushable} ward patient{(pushable == 1 ? "" : "s")} due to go in the next 24 hours, freeing their beds. Once a day.",
            DischargePushCost, pushable > 0 && !pushedToday && CanAfford(DischargePushCost),
            pushedToday ? "Already done today." : pushable == 0 ? "Nobody on the wards is nearly ready to go." : !CanAfford(DischargePushCost) ? "Not enough money." : null));

        var tomorrow = Now.Date.AddDays(1);
        var hasLists = IsFeatureOn(Data.Models.LevelFeatures.PlannedLists) && PlannedProcedures.Any(p => PlannedListProblems(p).Count == 0);
        var postponed = _postponedPlannedDay == tomorrow;
        list.Add(new SurgeOption(SurgeAction.PostponePlanned, "Postpone tomorrow's planned lists", "Keep theatres and beds free for emergencies. You lose tomorrow's planned income.",
            0, hasLists && !postponed && tomorrow.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday),
            postponed ? "Already postponed." : !hasLists ? "No planned lists running." : tomorrow.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "No lists at the weekend." : null));

        var divertedToday = _lastDivertDay == Now.Date;
        var hasAmbulances = IsFeatureOn(Data.Models.LevelFeatures.Ambulances);
        list.Add(new SurgeOption(SurgeAction.AmbulanceDivert, "Ask for a 4-hour divert", "Ambulance control sends most new ambulances to other hospitals. The sickest still come. Once a day.",
            0, hasAmbulances && !divertedToday && DivertUntil is null,
            !hasAmbulances ? "No ambulances yet." : DivertUntil is not null ? "On divert now." : divertedToday ? "Already used today." : null));
        return list;
    }

    /// <summary>Takes a surge action. For agency staff, <paramref name="role"/> says who to book (a nurse if not given).</summary>
    public bool TakeSurgeAction(SurgeAction action, StaffRole? role = null)
    {
        if (SurgeOptions().FirstOrDefault(o => o.Action == action) is not { Available: true } option)
        {
            return false;
        }

        switch (action)
        {
            case SurgeAction.BankStaff:
            {
                var until = CurrentShiftStart.AddHours(12);
                for (var i = 0; i < 6; i++)
                {
                    TemporaryStaff(i < 4 ? StaffRole.Nurse : StaffRole.Doctor, until, "bank");
                }

                Book(MoneyCategory.Surge, -option.Cost);
                Notifications.Add(Now, NotificationLevel.Info, $"Bank staff are on their way: 4 nurses and 2 doctors for A&E until {until:HH:mm} (£{option.Cost:N0}).");
                break;
            }

            case SurgeAction.AgencyStaff:
            {
                var who = role is { } r && AgencyRoles.Contains(r) ? r : StaffRole.Nurse;
                var member = TemporaryStaff(who, Now.AddHours(24), "agency");
                Book(MoneyCategory.Surge, -option.Cost);
                Notifications.Add(Now, NotificationLevel.Info, $"{member.Name} ({StaffGrades.RoleName(who, false).ToLowerInvariant()}, agency) is here for 24 hours (£{option.Cost:N0}).");
                break;
            }

            case SurgeAction.DischargePush:
            {
                var patients = DischargePushPatients();
                foreach (var patient in patients)
                {
                    patient.DischargeDueAt = Now.AddMinutes(Random.Range(10, 90));
                }

                _lastDischargePushDay = Now.Date;
                Book(MoneyCategory.Surge, -option.Cost);
                Notifications.Add(Now, NotificationLevel.Info, $"Discharge push: {patients.Count} ward patient{(patients.Count == 1 ? " is" : "s are")} going home in the next hour or so.");
                break;
            }

            case SurgeAction.PostponePlanned:
            {
                var tomorrow = Now.Date.AddDays(1);
                _postponedPlannedDay = tomorrow;
                _bookedPlannedDays.Add(tomorrow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                Notifications.Add(Now, NotificationLevel.Info, $"Tomorrow's planned lists are postponed: theatres and beds are kept for emergencies on {tomorrow:dddd}.");
                break;
            }

            case SurgeAction.AmbulanceDivert:
                _divertUntil = Now + DivertLength;
                _lastDivertDay = Now.Date;
                Notifications.Add(Now, NotificationLevel.Warning, $"On divert until {_divertUntil:HH:mm}: ambulance control is sending most ambulances to other hospitals. The sickest still come here.");
                break;
        }

        return true;
    }

    /// <summary>A new ambulance patient is sent elsewhere because the hospital is on divert (the sickest still come).</summary>
    private bool DivertingAmbulances(Patient patient)
    {
        if (DivertUntil is null || (patient.Condition.InitialSeverity.Length > 1 && patient.Condition.InitialSeverity[1] > 0.6))
        {
            return false;
        }

        return Random.NextDouble() < DivertShare;
    }

    /// <summary>Ward patients who could go home in a discharge push: due home in the next day and not unwell.</summary>
    private List<Patient> DischargePushPatients() =>
        _patients.Values.Where(p => p.DischargeDueAt is { } due && due > Now.AddMinutes(90) && due <= Now + DischargePushWindow && !p.MonitorRed && p.LiveNews2 < 5)
            .ToList();

    /// <summary>A bank or agency member of staff, who leaves at <paramref name="until"/> once they have finished what they are doing.</summary>
    private StaffMember TemporaryStaff(StaffRole role, DateTime until, string kind)
    {
        var posting = PostingsFor(role).FirstOrDefault();
        var member = HireStaff(role, posting?.RoomId, shift: CurrentShift);
        member.TemporaryUntil = until;
        member.TemporaryKind = kind;
        return member;
    }

    /// <summary>Bank and agency staff go home when their time is up (after finishing the job in hand).</summary>
    private void UpdateTemporaryStaff()
    {
        var leaving = _staff.Where(s => s.TemporaryUntil is { } until && Now >= until && s.CurrentTaskId is null && s.BedsidePatientId is null && s.AssistingTaskId is null
                                        && !_patients.Values.Any(p => p.PushedByStaffId == s.Id)).ToList();
        foreach (var member in leaving)
        {
            _staff.Remove(member);
        }

        if (leaving.Count > 0)
        {
            CancelUnavailableWork();
        }
    }
}
