using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>
/// The extras for the mental health wards (stage 4): the activity room, where an occupational therapist runs groups
/// by day; the quiet room, where unsettled patients go for some calm; and psychologists, who give each patient on
/// their ward a one-to-one talking therapy session most days. All three help patients settle sooner, so they go home
/// sooner. None is needed for the ward to open.
/// </summary>
public sealed partial class HospitalSimulation
{
    /// <summary>The hours the activity room runs its groups (while its occupational therapist is at work).</summary>
    public const int ActivityGroupsFrom = 9;

    /// <summary>Groups finish at this hour.</summary>
    public const int ActivityGroupsUntil = 17;

    /// <summary>How much an hour in the lounge or garden helps (on top of the slow drift towards settled).</summary>
    private const double LoungeWellbeingPerHour = 0.015;

    /// <summary>An hour in an activity group helps twice as much as the lounge.</summary>
    private const double ActivityWellbeingPerHour = 0.03;

    /// <summary>An hour in the quiet room helps an unsettled patient as much as a group (a settled one no more than the lounge).</summary>
    private const double QuietRoomWellbeingPerHour = 0.03;

    /// <summary>What one talking therapy session does for wellbeing, for a psychologist of middling skill.</summary>
    private const double TalkingTherapyBoost = 0.08;

    /// <summary>How long a talking therapy session takes, in minutes.</summary>
    public const double TalkingTherapyMinutes = 45;

    /// <summary>The sessions run from 09:00 to 17:00, at most one a day for each patient.</summary>
    private static readonly TimeSpan TalkingTherapyEvery = TimeSpan.FromHours(20);

    /// <summary>Activity rooms.</summary>
    public IEnumerable<CareSpace> ActivityRooms => SpacesOfKind(CareSpaceKind.MentalHealthActivityRoom);

    /// <summary>Quiet rooms.</summary>
    public IEnumerable<CareSpace> QuietRooms => SpacesOfKind(CareSpaceKind.MentalHealthQuietRoom);

    /// <summary>Whether the activity room is running a group now: by day, with an occupational therapist based there at work.</summary>
    public bool IsActivityRoomOpen(CareSpace room) =>
        Now.Hour is >= ActivityGroupsFrom and < ActivityGroupsUntil
        && _staff.Any(s => s.BaseRoomId == room.Id && s.Role == StaffRole.OccupationalTherapist && s.IsOnDuty
                           && s.Activity is not (StaffActivity.OffDuty or StaffActivity.GoingHome));

    /// <summary>What an activity room still needs before it can run groups (empty when it can).</summary>
    public IReadOnlyList<string> ActivityRoomProblems(CareSpace room)
    {
        var problems = new List<string>();
        if (!_staff.Any(s => s.BaseRoomId == room.Id && s.Role == StaffRole.OccupationalTherapist))
        {
            problems.Add("an occupational therapist posted to it");
        }

        if (room.Seats.Count == 0)
        {
            problems.Add("room for chairs");
        }

        return problems;
    }

    /// <summary>Whether a patient may use this day room now: the activity room only while a group runs.</summary>
    private bool DayRoomWelcomes(CareSpace room, Patient patient) =>
        room.Kind != CareSpaceKind.MentalHealthActivityRoom || IsActivityRoomOpen(room);

    /// <summary>
    /// Narrows the day rooms a patient could go to: an unsettled or distressed patient usually picks the quiet room,
    /// and half the time a patient joins a group in the activity room if one is running.
    /// </summary>
    private List<CareSpace> PreferredDayRooms(List<CareSpace> rooms, Patient patient)
    {
        var quiet = rooms.Where(r => r.Kind == CareSpaceKind.MentalHealthQuietRoom).ToList();
        var unsettled = patient.WellbeingBand is { } band && band != WellbeingBand.Settled;
        if (unsettled && quiet.Count > 0 && MentalHealthRandom.Chance(0.7))
        {
            return quiet;
        }

        var groups = rooms.Where(r => r.Kind == CareSpaceKind.MentalHealthActivityRoom).ToList();
        if (groups.Count > 0 && MentalHealthRandom.Chance(0.5))
        {
            return groups;
        }

        // Otherwise the lounge or the garden, if there is one; the quiet room is kept for those who need it.
        var rest = rooms.Where(r => r.Kind is CareSpaceKind.MentalHealthLounge or CareSpaceKind.MentalHealthGarden).ToList();
        return rest.Count > 0 ? rest : unsettled ? rooms : rooms.Where(r => r.Kind != CareSpaceKind.MentalHealthQuietRoom).ToList();
    }

    /// <summary>How much an hour in this day room helps this patient settle.</summary>
    private double DayRoomBoostPerHour(CareSpace room, Patient patient) => room.Kind switch
    {
        CareSpaceKind.MentalHealthActivityRoom => ActivityWellbeingPerHour,
        CareSpaceKind.MentalHealthQuietRoom when patient.WellbeingBand != WellbeingBand.Settled => QuietRoomWellbeingPerHour,
        _ => LoungeWellbeingPerHour,
    };

    /// <summary>What the group in the activity room is doing this hour, for the patient's notes.</summary>
    private string ActivityGroupName(CareSpace room) => (Now.Hour % 4) switch
    {
        0 => $"joined the art group in {room.Name}",
        1 => $"joined the cooking group in {room.Name} and made scones",
        2 => $"joined a life-skills group in {room.Name}",
        _ => $"played board games with the group in {room.Name}",
    };

    // ---------------------------------------------------------------- talking therapy

    /// <summary>A psychologist on the patient's ward and at work: the first one there, or null.</summary>
    private StaffMember? WardPsychologist(Patient patient) =>
        _staff.FirstOrDefault(s => s.Role == StaffRole.Psychologist && s.BaseRoomId == patient.CareSpaceId && s.IsOnDuty
                                   && s.Activity is not (StaffActivity.OffDuty or StaffActivity.GoingHome));

    /// <summary>By day, once a day, a ward with a psychologist on books each patient a talking therapy session.</summary>
    private void ScheduleTalkingTherapy(Patient patient)
    {
        var due = patient.LastTalkingTherapyAt is not { } last || Now - last >= TalkingTherapyEvery;
        if (!due || Now.Hour is < ActivityGroupsFrom or >= ActivityGroupsUntil - 1 || HasTask(patient, TaskKind.TalkingTherapy)
            || patient.AdmittedAt is not { } admitted || Now - admitted < TimeSpan.FromHours(4)
            || patient.ObservationLevel >= ObservationLevel.WithinEyesight || WardPsychologist(patient) is null)
        {
            return;
        }

        AddTask(TaskKind.TalkingTherapy, StaffRole.Psychologist, patient, TalkingTherapyMinutes, "Talking therapy");
    }

    private void CompleteTalkingTherapy(StaffMember member, Patient patient)
    {
        patient.LastTalkingTherapyAt = Now;
        if (patient.Wellbeing is not { } w)
        {
            return;
        }

        patient.Wellbeing = Math.Min(1, w + (TalkingTherapyBoost * (0.5 + member.Skill)));
        var topic = ((patient.Id + Now.DayOfYear) % 3) switch
        {
            0 => "worked on ways to cope when things feel overwhelming",
            1 => "talked through what led up to coming into hospital",
            _ => "made a plan for staying well at home",
        };
        patient.Log(Now, $"Talking therapy with {member.Name}: {topic}.");
    }
}
