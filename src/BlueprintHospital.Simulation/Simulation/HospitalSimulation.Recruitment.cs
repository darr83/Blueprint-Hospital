using BlueprintHospital.Simulation.Core;
using BlueprintHospital.Simulation.Data.Models;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;

namespace BlueprintHospital.Simulation.Simulation;

/// <summary>Where a member of staff can be based: A&amp;E (no room), a ward or a service room.</summary>
public sealed record StaffPosting(string? RoomId, string Name);

/// <summary>How many of one kind of staff a place needs to run well, and how many it has.</summary>
public sealed record StaffingNeed(string Place, string? RoomId, StaffRole Role, int Recommended, int Have, StaffShift Shift = StaffShift.Day)
{
    public int Short => Math.Max(0, Recommended - Have);
}

/// <summary>
/// Hiring and letting staff go. Rooms come empty: the player hires everyone from a list of
/// candidates that is refreshed every morning. A recommended headcount for each place is a guide
/// only. Specialists (radiographers, surgeons, pharmacists) work in a room of their kind; nurses and
/// doctors work in A&amp;E or on a ward; porters and receptionists work across the hospital.
/// </summary>
public sealed partial class HospitalSimulation
{
    /// <summary>A fresh list of candidates arrives every this many game hours (00:00, 04:00, 08:00 ...).</summary>
    public const int CandidatesEveryHours = 4;

    /// <summary>Extra candidates on top of one of each kind of staff, for the kinds the hospital is short of.</summary>
    public const int ExtraCandidatesForShortages = 4;

    /// <summary>Every kind of staff that can be recruited. Each list of candidates has at least one of each.</summary>
    public static IReadOnlyList<StaffRole> RecruitableRoles { get; } =
        Enum.GetValues<StaffRole>().Where(r => StaffGrades.For(r).Any()).ToArray();

    private readonly List<JobCandidate> _candidates = new();
    private int _nextCandidateId = 1;
    private DateTime? _candidatesDate;
    private GameRandom? _recruitRandom;

    /// <summary>Candidates have their own dice, so a new list every few hours doesn't change what happens to patients.</summary>
    private GameRandom RecruitRandom => _recruitRandom ??= new GameRandom(_options.Seed + 104_729);

    public IReadOnlyList<JobCandidate> Candidates => _candidates;

    /// <summary>When the current list of candidates arrived.</summary>
    public DateTime? CandidatesDate => _candidatesDate;

    /// <summary>The kinds of room a specialist works in.</summary>
    public static IReadOnlyList<CareSpaceKind> RoomKindsFor(StaffRole role) => role switch
    {
        StaffRole.Radiographer => new[] { CareSpaceKind.XRay, CareSpaceKind.CT },
        StaffRole.Surgeon => new[] { CareSpaceKind.Theatre },
        StaffRole.Pharmacist => new[] { CareSpaceKind.Pharmacy },
        StaffRole.CardiacPhysiologist => new[] { CareSpaceKind.Echo, CareSpaceKind.CathLab },
        StaffRole.Neurophysiologist => new[] { CareSpaceKind.Eeg },
        StaffRole.Sonographer => new[] { CareSpaceKind.Ultrasound },
        StaffRole.Endoscopist => new[] { CareSpaceKind.Endoscopy },
        StaffRole.PlasterTechnician => new[] { CareSpaceKind.PlasterRoom },
        StaffRole.Physiotherapist => new[] { CareSpaceKind.PhysioGym },
        StaffRole.Anaesthetist => new[] { CareSpaceKind.Theatre },
        StaffRole.ScrubNurse => new[] { CareSpaceKind.Theatre },
        StaffRole.OutreachNurse => new[] { CareSpaceKind.OutreachOffice },
        StaffRole.Midwife => new[] { CareSpaceKind.DeliveryRoom },
        StaffRole.PlaySpecialist => new[] { CareSpaceKind.PlayRoom },
        StaffRole.MentalHealthNurse => new[] { CareSpaceKind.MentalHealthAssessment, CareSpaceKind.Section136Suite },
        StaffRole.Psychiatrist => new[] { CareSpaceKind.MentalHealthAssessment, CareSpaceKind.Section136Suite },
        StaffRole.PalsOfficer => new[] { CareSpaceKind.PalsOffice },
        StaffRole.OccupationalTherapist => new[] { CareSpaceKind.MentalHealthActivityRoom },
        _ => Array.Empty<CareSpaceKind>(),
    };

    /// <summary>Who runs a service room.</summary>
    public static StaffRole RoleForRoom(CareSpaceKind kind) => kind switch
    {
        CareSpaceKind.Theatre => StaffRole.Surgeon,
        CareSpaceKind.Pharmacy => StaffRole.Pharmacist,
        CareSpaceKind.Echo or CareSpaceKind.CathLab => StaffRole.CardiacPhysiologist,
        CareSpaceKind.Eeg => StaffRole.Neurophysiologist,
        CareSpaceKind.Ultrasound => StaffRole.Sonographer,
        CareSpaceKind.Endoscopy => StaffRole.Endoscopist,
        CareSpaceKind.PlasterRoom => StaffRole.PlasterTechnician,
        CareSpaceKind.PhysioGym => StaffRole.Physiotherapist,
        CareSpaceKind.OutreachOffice => StaffRole.OutreachNurse,
        CareSpaceKind.DeliveryRoom => StaffRole.Midwife,
        CareSpaceKind.MentalHealthAssessment or CareSpaceKind.Section136Suite => StaffRole.MentalHealthNurse,
        CareSpaceKind.PalsOffice => StaffRole.PalsOfficer,
        CareSpaceKind.MentalHealthActivityRoom => StaffRole.OccupationalTherapist,
        _ => StaffRole.Radiographer,
    };

    private static bool IsSpecialist(StaffRole role) => RoomKindsFor(role).Count > 0;

    /// <summary>Whether someone works in the room, so it is open for business.</summary>
    /// <remarks>A theatre also needs an anaesthetic room joined to it (see <see cref="TheatreProblems"/>).</remarks>
    public bool IsStaffed(CareSpace room) => room.Kind == CareSpaceKind.Theatre
        ? TheatreProblems(room).Count == 0
        : _staff.Any(s => s.BaseRoomId == room.Id);

    /// <summary>Where someone in this role could be based.</summary>
    public IReadOnlyList<StaffPosting> PostingsFor(StaffRole role)
    {
        if (IsPaediatricRole(role))
        {
            // Children's nurses and paediatric doctors work on the children's wards.
            var wards = PaediatricWards.Select(w => new StaffPosting(w.Id, w.Name)).ToList();
            wards.AddRange(ClinicsRunBy(role).Select(c => new StaffPosting(c.Id, c.Name)));
            return wards.Count > 0 ? wards : new[] { new StaffPosting(null, "No children's ward yet") };
        }

        if (role is StaffRole.SupportWorker or StaffRole.Psychologist)
        {
            // Support workers work on the mental health wards.
            var wards = MentalHealthWards.Select(w => new StaffPosting(w.Id, w.Name)).ToList();
            return wards.Count > 0 ? wards : new[] { new StaffPosting(null, "No mental health ward yet") };
        }

        if (IsSpecialist(role))
        {
            var rooms = RoomKindsFor(role).SelectMany(SpacesOfKind).Select(r => new StaffPosting(r.Id, r.Name)).ToList();
            if (IsMentalHealthRole(role))
            {
                // Mental health nurses and psychiatrists also run the mental health wards.
                rooms.AddRange(MentalHealthWards.Select(w => new StaffPosting(w.Id, w.Name)));
            }

            if (role == StaffRole.Anaesthetist)
            {
                // Anaesthetists also run intensive care units.
                rooms.AddRange(Wards.Where(w => UnitOf(w) == WardUnit.IntensiveCare).Select(w => new StaffPosting(w.Id, w.Name)));
            }

            if (role == StaffRole.Midwife)
            {
                // Midwives also staff the mother and baby wards.
                rooms.AddRange(MotherAndBabyWards.Select(w => new StaffPosting(w.Id, w.Name)));
            }

            rooms.AddRange(ClinicsRunBy(role).Select(c => new StaffPosting(c.Id, c.Name)));

            return rooms.Count > 0 ? rooms : new[] { new StaffPosting(null, "No room yet") };
        }

        var postings = new List<StaffPosting> { new(null, role is StaffRole.Porter or StaffRole.Receptionist or StaffRole.Cleaner ? "Whole hospital" : "A&E") };
        if (role is StaffRole.Nurse or StaffRole.Doctor or StaffRole.HealthcareAssistant)
        {
            postings.AddRange(Wards.Where(w => (!IsPaediatricWard(w) || CanWorkOnChildrensWard(role)) && !IsMentalHealthWard(w)).Select(w => new StaffPosting(w.Id, w.Name)));
        }

        if (role == StaffRole.Nurse)
        {
            // Recovery nurses watch patients waking up after their operations.
            postings.AddRange(SpacesOfKind(CareSpaceKind.TheatreRecovery).OrderBy(r => r.Id, StringComparer.Ordinal).Select(r => new StaffPosting(r.Id, r.Name)));
        }

        postings.AddRange(ClinicsRunBy(role).Select(c => new StaffPosting(c.Id, c.Name)));

        if (role == StaffRole.Receptionist)
        {
            postings.AddRange(SpacesOfKind(CareSpaceKind.OutpatientReception).OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => new StaffPosting(c.Id, c.Name)));
        }

        return postings;
    }

    /// <summary>
    /// A guide to the staff the hospital needs, place by place and shift by shift (day and night).
    /// Clinics and Outpatients reception only need a day team. The player is free to ignore it.
    /// </summary>
    public IReadOnlyList<StaffingNeed> RecommendedStaffing() =>
        RecommendedForShift(StaffShift.Day).Concat(RecommendedForShift(StaffShift.Night).Where(n => !IsDayOnly(n.RoomId))).Where(n => IsRoleUnlocked(n.Role)).ToList();

    /// <summary>
    /// Someone who could fill <paramref name="need"/> without leaving a gap behind: same kind of staff,
    /// same shift, from a place that has more of them than it needs (or doesn't need them at all).
    /// Free hands first, then the most skilled. Null when nobody can be spared.
    /// </summary>
    public StaffMember? SpareFor(StaffingNeed need)
    {
        var needs = RecommendedStaffing();
        bool Spare(StaffMember s)
        {
            var home = needs.FirstOrDefault(n => n.RoomId == s.BaseRoomId && n.Role == s.Role && n.Shift == s.Shift);
            return home is null || home.Have > home.Recommended;
        }

        return _staff
            .Where(s => s.Role == need.Role && s.Shift == need.Shift && s.BaseRoomId != need.RoomId && !s.HasPendingMove)
            .Where(s => CanMoveTo(s, need.RoomId) && Spare(s))
            .OrderBy(s => s.CurrentTaskId is null ? 0 : 1)
            .ThenByDescending(s => s.Skill)
            .ThenBy(s => s.Id)
            .FirstOrDefault();
    }

    private bool IsDayOnly(string? roomId) =>
        roomId is { } id && FindSpace(id) is { Kind: CareSpaceKind.Clinic or CareSpaceKind.OutpatientReception or CareSpaceKind.PlayRoom or CareSpaceKind.PalsOffice };

    private IEnumerable<StaffingNeed> RecommendedForShift(StaffShift shift)
    {
        int Have(StaffRole role, string? roomId) => _staff.Count(s => s.Role == role && s.BaseRoomId == roomId && s.Shift == shift);

        var treatment = _spaces.Values.Where(s => s.IsTreatmentSpace).Sum(s => s.Places);
        var triage = SpacesOfKind(CareSpaceKind.Triage).Count();
        var needs = new List<StaffingNeed>
        {
            new("A&E", null, StaffRole.Receptionist, 1, Have(StaffRole.Receptionist, null)),
            new("A&E", null, StaffRole.Nurse, Math.Max(2, triage + (int)Math.Ceiling(treatment / 4.0)), Have(StaffRole.Nurse, null)),
            new("A&E", null, StaffRole.Doctor, Math.Max(2, (int)Math.Ceiling(treatment / 5.0)), Have(StaffRole.Doctor, null)),
            new("A&E", null, StaffRole.HealthcareAssistant, Math.Max(1, (int)Math.Ceiling(treatment / 6.0)), Have(StaffRole.HealthcareAssistant, null)),
        };

        var movesTo = _spaces.Values.Count(s => s.IsWard || (s.IsServiceRoom && s.Kind != CareSpaceKind.Pharmacy));
        needs.Add(new("Whole hospital", null, StaffRole.Porter, 1 + (int)Math.Ceiling(movesTo / 2.0), Have(StaffRole.Porter, null)));
        if (CleaningRooms.Any())
        {
            // One cleaner for every 15 rooms and corridors, by day and by night.
            needs.Add(new("Whole hospital", null, StaffRole.Cleaner, Math.Max(1, (int)Math.Ceiling(_spaces.Count / 15.0)), Have(StaffRole.Cleaner, null)));
        }

        foreach (var ward in Wards)
        {
            var unit = UnitOf(ward);
            var perNurse = unit switch
            {
                WardUnit.IntensiveCare => PatientsPerIntensiveCareNurse,
                WardUnit.HighDependency => PatientsPerHighDependencyNurse,
                WardUnit.Neonatal => BabiesPerNeonatalNurse,
                _ => PatientsPerWardNurse,
            };

            // Mother and baby wards are run by midwives rather than nurses, children's wards by children's nurses.
            var children = IsPaediatricWard(ward);
            if (children && unit == WardUnit.None)
            {
                perNurse = PatientsPerChildrensNurse;
            }

            if (IsMentalHealthWard(ward))
            {
                // Run by mental health nurses, a psychiatrist and support workers, who do the close observations.
                needs.Add(new(ward.Name, ward.Id, StaffRole.MentalHealthNurse, Math.Max(1, (ward.Beds.Count + PatientsPerMentalHealthNurse - 1) / PatientsPerMentalHealthNurse), Have(StaffRole.MentalHealthNurse, ward.Id)));
                needs.Add(new(ward.Name, ward.Id, StaffRole.Psychiatrist, 1, Have(StaffRole.Psychiatrist, ward.Id)));
                needs.Add(new(ward.Name, ward.Id, StaffRole.SupportWorker, Math.Max(1, (ward.Beds.Count + PatientsPerSupportWorker - 1) / PatientsPerSupportWorker), Have(StaffRole.SupportWorker, ward.Id)));
                if (shift == StaffShift.Day)
                {
                    // Talking therapy happens by day.
                    needs.Add(new(ward.Name, ward.Id, StaffRole.Psychologist, 1, Have(StaffRole.Psychologist, ward.Id)));
                }

                continue;
            }

            var carer = IsMotherAndBabyWard(ward) ? StaffRole.Midwife : children ? StaffRole.ChildrensNurse : StaffRole.Nurse;
            needs.Add(new(ward.Name, ward.Id, carer, Math.Max(1, (ward.Beds.Count + perNurse - 1) / perNurse), Have(carer, ward.Id)));
            var doctor = children ? StaffRole.Paediatrician : unit == WardUnit.IntensiveCare ? StaffRole.Anaesthetist : StaffRole.Doctor;
            needs.Add(new(ward.Name, ward.Id, doctor, 1, Have(doctor, ward.Id)));
            if (children && unit == WardUnit.IntensiveCare)
            {
                // A children's ICU needs an anaesthetist as well as its paediatric doctor.
                needs.Add(new(ward.Name, ward.Id, StaffRole.Anaesthetist, 1, Have(StaffRole.Anaesthetist, ward.Id)));
            }
            if (unit != WardUnit.Neonatal)
            {
                needs.Add(new(ward.Name, ward.Id, StaffRole.HealthcareAssistant, 1, Have(StaffRole.HealthcareAssistant, ward.Id)));
            }
        }

        foreach (var room in _spaces.Values.Where(s => s.IsServiceRoom).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            var role = RoleForRoom(room.Kind);
            needs.Add(new(room.Name, room.Id, role, 1, Have(role, room.Id)));
            if (room.Kind == CareSpaceKind.Theatre)
            {
                needs.Add(new(room.Name, room.Id, StaffRole.Anaesthetist, 1, Have(StaffRole.Anaesthetist, room.Id)));
                needs.Add(new(room.Name, room.Id, StaffRole.ScrubNurse, 1, Have(StaffRole.ScrubNurse, room.Id)));
            }
        }

        foreach (var recovery in SpacesOfKind(CareSpaceKind.TheatreRecovery).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            needs.Add(new(recovery.Name, recovery.Id, StaffRole.Nurse, Math.Max(1, (recovery.Beds.Count + BaysPerRecoveryNurse - 1) / BaysPerRecoveryNurse), Have(StaffRole.Nurse, recovery.Id)));
        }

        foreach (var reception in SpacesOfKind(CareSpaceKind.OutpatientReception).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            needs.Add(new(reception.Name, reception.Id, StaffRole.Receptionist, 1, Have(StaffRole.Receptionist, reception.Id)));
        }

        foreach (var clinic in ClinicRooms.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            var clinician = ClinicianFor(clinic);
            needs.Add(new(clinic.Name, clinic.Id, clinician, 1, Have(clinician, clinic.Id)));
        }

        foreach (var play in SpacesOfKind(CareSpaceKind.PlayRoom).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            needs.Add(new(play.Name, play.Id, StaffRole.PlaySpecialist, 1, Have(StaffRole.PlaySpecialist, play.Id)));
        }

        foreach (var activity in SpacesOfKind(CareSpaceKind.MentalHealthActivityRoom).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            if (shift == StaffShift.Day)
            {
                // Groups run by day only.
                needs.Add(new(activity.Name, activity.Id, StaffRole.OccupationalTherapist, 1, Have(StaffRole.OccupationalTherapist, activity.Id)));
            }
        }

        foreach (var pals in SpacesOfKind(CareSpaceKind.PalsOffice).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            needs.Add(new(pals.Name, pals.Id, StaffRole.PalsOfficer, 1, Have(StaffRole.PalsOfficer, pals.Id)));
        }

        return needs.Select(n => n with { Shift = shift });
    }

    // ---------------------------------------------------------------- candidates

    /// <summary>
    /// A fresh list of candidates arrives every <see cref="CandidatesEveryHours"/> game hours; anyone not
    /// hired by then has gone elsewhere.
    /// </summary>
    private void RefreshCandidatesIfDue()
    {
        var slot = Now.Date.AddHours(Now.Hour / CandidatesEveryHours * CandidatesEveryHours);
        if (_candidatesDate is { } date && date >= slot)
        {
            return;
        }

        RefreshCandidates(slot);
        if (Now == slot)
        {
            Notifications.Add(Now, NotificationLevel.Info, $"{_candidates.Count} new job candidates are waiting in Recruitment.");
        }
    }

    private void RefreshCandidates(DateTime arrived)
    {
        _candidates.Clear();
        _candidatesDate = arrived;

        // One of every kind of staff, whether or not there is a room for them yet (in a Career game, every kind unlocked so far).
        var roles = RecruitableRoles.Where(IsRoleUnlocked).ToList();
        foreach (var role in roles)
        {
            _candidates.Add(MakeCandidate(PickGrade(GradesOpenFor(role))));
        }

        // Then a second choice for the kinds of staff the hospital is short of.
        var short_ = RecommendedStaffing().Where(n => n.Short > 0 && IsRoleUnlocked(n.Role)).Select(n => n.Role).Distinct();
        foreach (var role in short_.Take(ExtraCandidatesForShortages))
        {
            _candidates.Add(MakeCandidate(PickGrade(GradesOpenFor(role))));
        }

        // The tutorial's list always has enough of A&E's own staff for a day and a night team.
        if (IsTutorial)
        {
            foreach (var (role, count) in TutorialCandidates)
            {
                for (var n = _candidates.Count(c => c.Role == role); n < count; n++)
                {
                    _candidates.Add(MakeCandidate(PickGrade(GradesOpenFor(role))));
                }
            }
        }

        // A Career hospital with only a few kinds of staff still gets a decent list to choose from.
        while (IsCareer && roles.Count > 0 && _candidates.Count < MinimumCandidates)
        {
            _candidates.Add(MakeCandidate(PickGrade(GradesOpenFor(roles[RecruitRandom.Range(0, roles.Count - 1)]))));
        }
    }

    /// <summary>How many of each of A&amp;E's own staff every tutorial list has: enough for both shifts of a small A&amp;E.</summary>
    private static readonly (StaffRole Role, int Count)[] TutorialCandidates =
    {
        (StaffRole.Receptionist, 3), (StaffRole.Nurse, 6), (StaffRole.Doctor, 6), (StaffRole.HealthcareAssistant, 3), (StaffRole.Porter, 3),
    };

    /// <summary>The fewest candidates in each list of a Career game.</summary>
    public const int MinimumCandidates = 8;

    /// <summary>The grades of a role that can be hired now (in a Career game, those unlocked so far).</summary>
    private List<StaffGrades.Grade> GradesOpenFor(StaffRole role)
    {
        var grades = StaffGrades.For(role).ToList();
        var open = grades.Where(IsGradeUnlocked).ToList();
        return open.Count > 0 ? open : grades.Take(1).ToList();
    }

    /// <summary>A new level brings a fresh list straight away, so newly unlocked staff can be hired.</summary>
    private void RefreshCandidatesForNewLevel()
    {
        if (_candidatesDate is { } date)
        {
            RefreshCandidates(date);
        }
    }

    private StaffGrades.Grade PickGrade(IReadOnlyList<StaffGrades.Grade> grades)
    {
        var roll = RecruitRandom.Range(0.0, grades.Sum(g => g.Weight));
        foreach (var grade in grades)
        {
            roll -= grade.Weight;
            if (roll <= 0)
            {
                return grade;
            }
        }

        return grades[^1];
    }

    private JobCandidate MakeCandidate(StaffGrades.Grade grade)
    {
        var (first, surname) = PickName();
        var skill = Math.Min(grade.MaxSkill - 0.01, Math.Round(RecruitRandom.Range(grade.MinSkill, grade.MaxSkill), 2));
        var years = RecruitRandom.Range(grade.MinYears, grade.MaxYears + 1);
        var speed = Math.Round(RecruitRandom.Range(0.85, 1.15), 2);

        // Better people ask for a little more.
        var range = Math.Max(0.01, grade.MaxSkill - grade.MinSkill);
        var salary = (int)(Math.Round(grade.Salary * (0.95 + (0.1 * (skill - grade.MinSkill) / range)) / 100) * 100);
        return new JobCandidate
        {
            Id = _nextCandidateId++,
            Name = $"{(grade.Role is StaffRole.Doctor or StaffRole.Surgeon or StaffRole.Endoscopist or StaffRole.Anaesthetist or StaffRole.Paediatrician ? "Dr " : string.Empty)}{first} {surname}",
            Role = grade.Role,
            Grade = grade.Title,
            Specialty = grade.Role == StaffRole.Surgeon ? PickSpecialty() : null,
            Skill = skill,
            Speed = speed,
            YearsExperience = years,
            Age = 22 + years + RecruitRandom.Range(0, 8),
            Salary = salary,
        };
    }

    private (string First, string Surname) PickName()
    {
        var names = Database.Names.Values.First();
        var female = RecruitRandom.Chance(0.6);
        return (RecruitRandom.Pick(female ? names.FemaleFirstNames : names.MaleFirstNames), RecruitRandom.Pick(names.Surnames));
    }

    // ---------------------------------------------------------------- hiring and letting go

    /// <summary>
    /// "Hire minimum team": fills each post the recommended staffing says is empty with the cheapest
    /// candidate of that kind on the current list. Returns who was hired; posts with no candidate stay empty.
    /// </summary>
    public IReadOnlyList<StaffMember> HireForShortages()
    {
        var hired = new List<StaffMember>();
        foreach (var need in RecommendedStaffing().Where(n => n.Short > 0).ToList())
        {
            for (var i = 0; i < need.Short; i++)
            {
                if (_candidates.Where(c => c.Role == need.Role).OrderBy(c => c.Salary).FirstOrDefault() is not { } candidate
                    || Hire(candidate.Id, need.RoomId, need.Shift) is not { } member)
                {
                    break;
                }

                hired.Add(member);
            }
        }

        return hired;
    }

    /// <summary>
    /// Hires the staff a newly built room adds to the recommended headcount (its own team, day and
    /// night, plus any extra the room means for A&amp;E or the whole hospital, such as porters), so
    /// the room opens straight away. Shortages that were already there are left to the player.
    /// New starters are on the lowest grade open for their role and are paid like anyone else.
    /// </summary>
    private IReadOnlyList<StaffMember> StaffNewRoom(CareSpace room, IReadOnlyList<StaffingNeed> before)
    {
        var had = before.ToDictionary(n => (n.RoomId, n.Role, n.Shift), n => n.Recommended);
        var hired = new List<StaffMember>();
        foreach (var need in RecommendedStaffing().ToList())
        {
            var added = need.Recommended - had.GetValueOrDefault((need.RoomId, need.Role, need.Shift));
            for (var i = 0; i < Math.Min(added, need.Short); i++)
            {
                var grade = GradesOpenFor(need.Role)[0];
                var skill = Math.Min(grade.MaxSkill - 0.01, Math.Round(RecruitRandom.Range(grade.MinSkill, grade.MaxSkill), 2));
                var member = HireStaff(need.Role, need.RoomId, skill, need.Shift);
                Tally(StatKeys.Hired);
                hired.Add(member);
            }
        }

        if (hired.Count > 0)
        {
            var who = string.Join(", ", hired.GroupBy(m => m.Role).Select(g => $"{g.Count()} {StaffGrades.RoleName(g.Key, g.Count() > 1).ToLowerInvariant()}"));
            var pay = hired.Sum(m => m.Salary);
            Notifications.Add(Now, NotificationLevel.Info, $"{room.Name} came with its minimum staff: {who} hired (£{pay:N0} a year in salaries).");
        }

        return hired;
    }

    /// <summary>How many posts "Hire minimum team" could fill from the current list.</summary>
    public int ShortagesHireable()
    {
        var left = _candidates.GroupBy(c => c.Role).ToDictionary(g => g.Key, g => g.Count());
        var n = 0;
        foreach (var need in RecommendedStaffing().Where(n => n.Short > 0))
        {
            var take = Math.Min(need.Short, left.GetValueOrDefault(need.Role));
            left[need.Role] = left.GetValueOrDefault(need.Role) - take;
            n += take;
        }

        return n;
    }

    /// <summary>
    /// Takes on a candidate, based at <paramref name="roomId"/> (null for A&amp;E or the whole hospital), on
    /// <paramref name="shift"/> (by default whichever shift has fewer of their kind there).
    /// </summary>
    public StaffMember? Hire(int candidateId, string? roomId, StaffShift? shift = null)
    {
        if (_candidates.FirstOrDefault(c => c.Id == candidateId) is not { } candidate)
        {
            return null;
        }

        if (!PostingsFor(candidate.Role).Any(p => p.RoomId == roomId))
        {
            roomId = PostingsFor(candidate.Role)[0].RoomId;
        }

        _candidates.Remove(candidate);
        var member = new StaffMember
        {
            Id = _nextStaffId++,
            Name = candidate.Name,
            Role = candidate.Role,
            Grade = candidate.Grade,
            Specialty = candidate.Specialty,
            DepartmentId = EmergencyDepartmentLayout.Department,
            BaseRoomId = roomId,
            Skill = candidate.Skill,
            Speed = candidate.Speed,
            YearsExperience = candidate.YearsExperience,
            Age = candidate.Age,
            Salary = candidate.Salary,
            Fatigue = Random.Range(0.0, 0.1),
            Shift = shift ?? ShorterShift(candidate.Role, roomId),
        };
        Join(member);
        Tally(StatKeys.Hired);
        var place = roomId is { } id && FindSpace(id) is { } room ? room.Name : PostingsFor(member.Role)[0].Name;
        var starts = member.Shift == CurrentShift ? "starting now" : $"starting at {NextStart(member.Shift):HH:mm}";
        Notifications.Add(Now, NotificationLevel.Info, $"{member.Name} ({member.Grade}) has joined the {ShiftName(member.Shift)} team: {place}, {starts}.");
        return member;
    }

    /// <summary>Takes on a new member of staff straight away, without a candidate (starting teams, scenarios and tests).</summary>
    public StaffMember HireStaff(StaffRole role, string? roomId = null, double? skill = null, StaffShift? shift = null)
    {
        var grades = StaffGrades.For(role).ToList();
        // Surgeons taken on without a candidate are consultants unless told otherwise, as they always were.
        var grade = skill is { } s ? StaffGrades.Of(role, s) : role == StaffRole.Surgeon ? grades[^1] : grades[0];
        var candidate = MakeCandidate(grade);
        var member = new StaffMember
        {
            Id = _nextStaffId++,
            Name = candidate.Name,
            Role = role,
            Grade = grade.Title,
            Specialty = role == StaffRole.Surgeon ? SpecialtyForRoom(roomId) : null,
            DepartmentId = EmergencyDepartmentLayout.Department,
            BaseRoomId = roomId,
            Skill = skill ?? candidate.Skill,
            Speed = 1.0,
            YearsExperience = candidate.YearsExperience,
            Age = candidate.Age,
            Salary = grade.Salary,
            Fatigue = Random.Range(0.0, 0.15),
            Shift = shift ?? CurrentShift,
        };
        Join(member);
        return member;
    }

    private void Join(StaffMember member)
    {
        _staff.Add(member);
        if (member.BaseRoomId is null && (IsSpecialist(member.Role) || IsPaediatricRole(member.Role) || member.Role == StaffRole.SupportWorker))
        {
            PostSpecialists();
        }

        member.PlaceAt(HomeTile(member));
        if (member.Shift == CurrentShift)
        {
            PlanBreaks(member, CurrentShiftStart);
        }
        else
        {
            member.Activity = StaffActivity.OffDuty;
            member.StatusText = OffDutyText(member);
        }
    }

    /// <summary>Lets a member of staff go. Whatever they were doing goes back on the board for someone else.</summary>
    public bool Fire(int staffId)
    {
        if (FindStaff(staffId) is not { } member)
        {
            return false;
        }

        if (member.CurrentTaskId is { } taskId && _tasks.TryGetValue(taskId, out var task))
        {
            Unassign(task, member);
        }

        foreach (var patient in _patients.Values.Where(p => p.PushedByStaffId == member.Id))
        {
            EndPush(patient);
        }

        _staff.Remove(member);
        Tally(StatKeys.Left);
        Notifications.Add(Now, NotificationLevel.Info, $"{member.Name} ({member.Grade}) has left the hospital.");
        CancelUnavailableWork();
        return true;
    }

    /// <summary>Puts a task back on the board for someone else to pick up.</summary>
    private void Unassign(ClinicalTask task, StaffMember member)
    {
        if (task.Kind == TaskKind.MovePatient && task.Started)
        {
            // The patient is already on the way; they get there without this porter.
            _tasks.Remove(task.Id);
        }

        task.AssignedStaffId = null;
        task.Started = false;
        if (FindPatient(task.PatientId) is { } patient && patient.BusyWithTaskId == task.Id)
        {
            patient.BusyWithTaskId = null;
        }

        if (task.SpaceId is { } spaceId && FindSpace(spaceId) is { } room && room.ReservedByStaffId == member.Id)
        {
            room.ReservedByStaffId = null;
        }

        member.CurrentTaskId = null;
    }

    // ---------------------------------------------------------------- rooms coming and going

    /// <summary>
    /// Keeps everyone based somewhere that exists. When a room is demolished its staff move to
    /// another room of the same kind, or to A&amp;E (nurses and doctors), or wait for a new room
    /// (specialists). Specialists without a room are posted to a new room of their kind.
    /// </summary>
    private void SyncRoomStaff()
    {
        foreach (var member in _staff.Where(s => s.BaseRoomId is { } id && FindSpace(id) is null).ToList())
        {
            if (member.CurrentTaskId is { } taskId && _tasks.TryGetValue(taskId, out var task))
            {
                Unassign(task, member);
            }

            member.BaseRoomId = null;
            if (member.Role is StaffRole.Nurse or StaffRole.Doctor)
            {
                var ward = Wards.Where(w => !IsPaediatricWard(w) && !IsMentalHealthWard(w)).FirstOrDefault(w => !_staff.Any(s => s.BaseRoomId == w.Id && s.Role == member.Role));
                member.BaseRoomId = ward?.Id;
            }
        }

        PostSpecialists();
        CancelUnavailableWork();
    }

    private void PostSpecialists()
    {
        foreach (var member in _staff.Where(s => s.BaseRoomId is null && IsSpecialist(s.Role)).ToList())
        {
            var room = RoomKindsFor(member.Role).SelectMany(SpacesOfKind)
                .OrderBy(r => _staff.Count(s => s.BaseRoomId == r.Id))
                .FirstOrDefault();
            if (room is not null)
            {
                member.BaseRoomId = room.Id;
            }
        }

        // Mental health staff with no assessment room (and support workers) go to the mental health ward with fewest of them.
        foreach (var member in _staff.Where(s => s.BaseRoomId is null && (IsMentalHealthRole(s.Role) || s.Role == StaffRole.SupportWorker)).ToList())
        {
            var ward = MentalHealthWards
                .OrderBy(w => _staff.Count(s => s.BaseRoomId == w.Id && s.Role == member.Role))
                .ThenBy(w => w.Id, StringComparer.Ordinal)
                .FirstOrDefault();
            if (ward is not null)
            {
                member.BaseRoomId = ward.Id;
            }
        }

        // Children's nurses and paediatric doctors without a ward go to the children's ward with fewest of them.
        foreach (var member in _staff.Where(s => s.BaseRoomId is null && IsPaediatricRole(s.Role)).ToList())
        {
            var ward = PaediatricWards
                .OrderBy(w => UnitOf(w) == WardUnit.None ? 0 : 1)
                .ThenBy(w => _staff.Count(s => s.BaseRoomId == w.Id && s.Role == member.Role))
                .ThenBy(w => w.Id, StringComparer.Ordinal)
                .FirstOrDefault();
            if (ward is not null)
            {
                member.BaseRoomId = ward.Id;
            }
        }
    }

    /// <summary>A ward with nobody of the task's role of its own at work is covered by the A&amp;E team.</summary>
    private bool CoveredByEmergencyTeam(ClinicalTask task, StaffMember member) =>
        member.BaseRoomId is null && TeamFor(task) is { } ward
        && !(FindSpace(ward) is { } wardSpace && (IsPaediatricWard(wardSpace) || IsMentalHealthWard(wardSpace)))
        && !_staff.Any(s => s.BaseRoomId == ward && s.IsOnDuty && (s.Role == task.Role || (task.Role == StaffRole.Doctor && s.Role == StaffRole.Anaesthetist)
                                                                   || (task.Role == StaffRole.Nurse && s.Role == StaffRole.Midwife)));
}
