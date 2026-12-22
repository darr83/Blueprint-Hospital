namespace BlueprintHospital.Simulation.Staff;

/// <summary>
/// Grades and pay. Nurses are on bands 5 to 9 by how good they are; doctors are Junior Doctor,
/// Doctor, Registrar or Consultant. Other roles have one grade each.
/// </summary>
public static class StaffGrades
{
    public sealed record Grade(StaffRole Role, string Title, double MinSkill, double MaxSkill, int MinYears, int MaxYears, int Salary, double Weight);

    /// <summary>Every grade, lowest first within each role. Weight is how often a candidate of that grade applies.</summary>
    public static readonly IReadOnlyList<Grade> All = new[]
    {
        new Grade(StaffRole.Nurse, "Band 5 nurse", 0.45, 0.60, 0, 3, 31_000, 5),
        new Grade(StaffRole.Nurse, "Band 6 nurse", 0.60, 0.70, 3, 7, 39_000, 4),
        new Grade(StaffRole.Nurse, "Band 7 nurse", 0.70, 0.80, 6, 12, 48_000, 3),
        new Grade(StaffRole.Nurse, "Band 8 nurse", 0.80, 0.90, 10, 18, 60_000, 1.5),
        new Grade(StaffRole.Nurse, "Band 9 nurse", 0.90, 0.97, 15, 25, 100_000, 0.5),
        new Grade(StaffRole.Doctor, "Junior Doctor", 0.45, 0.60, 0, 2, 38_000, 4),
        new Grade(StaffRole.Doctor, "Doctor", 0.60, 0.72, 2, 5, 55_000, 3),
        new Grade(StaffRole.Doctor, "Registrar", 0.72, 0.85, 4, 9, 66_000, 2),
        new Grade(StaffRole.Doctor, "Consultant", 0.85, 0.97, 9, 25, 110_000, 1),
        new Grade(StaffRole.Radiographer, "Radiographer", 0.60, 0.85, 1, 15, 37_000, 2),
        new Grade(StaffRole.Surgeon, "Core surgical trainee", 0.55, 0.70, 2, 4, 52_000, 2.5),
        new Grade(StaffRole.Surgeon, "Surgical registrar", 0.70, 0.82, 4, 9, 68_000, 2),
        new Grade(StaffRole.Surgeon, "Consultant surgeon", 0.82, 0.97, 10, 25, 112_000, 1),
        new Grade(StaffRole.Pharmacist, "Pharmacist", 0.60, 0.85, 1, 15, 46_000, 1.5),
        new Grade(StaffRole.Porter, "Porter", 0.30, 0.50, 0, 15, 24_000, 2.5),
        new Grade(StaffRole.CardiacPhysiologist, "Cardiac physiologist", 0.55, 0.85, 1, 15, 38_000, 1),
        new Grade(StaffRole.Neurophysiologist, "Clinical neurophysiologist", 0.55, 0.85, 1, 15, 38_000, 1),
        new Grade(StaffRole.Sonographer, "Sonographer", 0.55, 0.85, 1, 15, 42_000, 1),
        new Grade(StaffRole.Endoscopist, "Consultant endoscopist", 0.75, 0.95, 6, 25, 95_000, 0.8),
        new Grade(StaffRole.PlasterTechnician, "Plaster technician", 0.50, 0.80, 0, 20, 28_000, 1),
        new Grade(StaffRole.Physiotherapist, "Physiotherapist", 0.55, 0.85, 1, 15, 37_000, 1.2),
        new Grade(StaffRole.Anaesthetist, "Anaesthetic registrar", 0.70, 0.85, 4, 9, 68_000, 1),
        new Grade(StaffRole.Anaesthetist, "Consultant anaesthetist", 0.85, 0.97, 9, 25, 112_000, 0.6),
        new Grade(StaffRole.OutreachNurse, "Outreach nurse", 0.65, 0.90, 5, 20, 49_000, 0.8),
        new Grade(StaffRole.HealthcareAssistant, "Healthcare assistant (Band 3)", 0.35, 0.60, 0, 15, 25_000, 2.5),
        new Grade(StaffRole.Receptionist, "Receptionist", 0.40, 0.60, 0, 15, 24_000, 1.5),
        new Grade(StaffRole.Cleaner, "Cleaner", 0.30, 0.55, 0, 20, 23_000, 2),
        new Grade(StaffRole.ScrubNurse, "Band 5 scrub nurse", 0.45, 0.65, 0, 4, 31_000, 3),
        new Grade(StaffRole.ScrubNurse, "Band 6 senior scrub nurse", 0.65, 0.85, 3, 12, 39_000, 2),
        new Grade(StaffRole.ScrubNurse, "Band 7 theatre sister", 0.85, 0.97, 8, 25, 48_000, 0.6),
        new Grade(StaffRole.Midwife, "Band 5 midwife", 0.45, 0.60, 0, 3, 31_000, 3),
        new Grade(StaffRole.Midwife, "Band 6 midwife", 0.60, 0.72, 2, 8, 39_000, 3),
        new Grade(StaffRole.Midwife, "Band 7 midwife", 0.72, 0.85, 6, 15, 48_000, 1.5),
        new Grade(StaffRole.Midwife, "Band 8 consultant midwife", 0.85, 0.97, 12, 30, 62_000, 0.5),
        new Grade(StaffRole.ChildrensNurse, "Band 5 children's nurse", 0.45, 0.60, 0, 3, 31_000, 3),
        new Grade(StaffRole.ChildrensNurse, "Band 6 children's nurse", 0.60, 0.72, 3, 7, 39_000, 3),
        new Grade(StaffRole.ChildrensNurse, "Band 7 children's sister", 0.72, 0.85, 6, 12, 48_000, 1.5),
        new Grade(StaffRole.ChildrensNurse, "Band 8 children's matron", 0.85, 0.97, 10, 25, 60_000, 0.5),
        new Grade(StaffRole.Paediatrician, "Paediatric junior doctor", 0.45, 0.60, 0, 2, 38_000, 3),
        new Grade(StaffRole.Paediatrician, "Paediatric doctor", 0.60, 0.72, 2, 5, 55_000, 2.5),
        new Grade(StaffRole.Paediatrician, "Paediatric registrar", 0.72, 0.85, 4, 9, 66_000, 1.5),
        new Grade(StaffRole.Paediatrician, "Consultant paediatrician", 0.85, 0.97, 9, 25, 110_000, 0.8),
        new Grade(StaffRole.MentalHealthNurse, "Band 5 mental health nurse", 0.45, 0.60, 0, 3, 31_000, 3),
        new Grade(StaffRole.MentalHealthNurse, "Band 6 mental health nurse", 0.60, 0.72, 3, 7, 39_000, 3),
        new Grade(StaffRole.MentalHealthNurse, "Band 7 ward manager", 0.72, 0.85, 6, 12, 48_000, 1.5),
        new Grade(StaffRole.MentalHealthNurse, "Band 8 mental health matron", 0.85, 0.97, 10, 25, 60_000, 0.5),
        new Grade(StaffRole.SupportWorker, "Support worker (Band 3)", 0.35, 0.60, 0, 15, 24_500, 2.5),
        new Grade(StaffRole.SupportWorker, "Senior support worker (Band 4)", 0.60, 0.80, 5, 20, 27_000, 1),
        new Grade(StaffRole.Psychiatrist, "Psychiatry trainee", 0.45, 0.60, 0, 2, 38_000, 2.5),
        new Grade(StaffRole.Psychiatrist, "Specialty doctor in psychiatry", 0.60, 0.72, 2, 6, 55_000, 2),
        new Grade(StaffRole.Psychiatrist, "Psychiatry registrar", 0.72, 0.85, 4, 9, 66_000, 1.5),
        new Grade(StaffRole.Psychiatrist, "Consultant psychiatrist", 0.85, 0.97, 9, 25, 110_000, 0.8),
        new Grade(StaffRole.PlaySpecialist, "Band 3 play assistant", 0.35, 0.60, 0, 10, 24_000, 1.5),
        new Grade(StaffRole.PlaySpecialist, "Band 4 play specialist", 0.55, 0.80, 2, 15, 28_000, 2),
        new Grade(StaffRole.PlaySpecialist, "Band 5 senior play specialist", 0.75, 0.95, 6, 25, 32_000, 0.8),
        new Grade(StaffRole.PalsOfficer, "Band 4 PALS officer", 0.50, 0.80, 1, 15, 27_000, 1.5),
        new Grade(StaffRole.PalsOfficer, "Band 6 PALS manager", 0.75, 0.95, 6, 25, 38_000, 0.6),
        new Grade(StaffRole.OccupationalTherapist, "Band 5 occupational therapist", 0.45, 0.65, 0, 4, 31_000, 2),
        new Grade(StaffRole.OccupationalTherapist, "Band 6 occupational therapist", 0.62, 0.80, 3, 10, 39_000, 1.5),
        new Grade(StaffRole.OccupationalTherapist, "Band 7 lead occupational therapist", 0.78, 0.95, 7, 25, 48_000, 0.6),
        new Grade(StaffRole.Psychologist, "Assistant psychologist (Band 5)", 0.40, 0.60, 0, 3, 31_000, 1.5),
        new Grade(StaffRole.Psychologist, "Clinical psychologist (Band 7)", 0.62, 0.85, 3, 12, 48_000, 1.5),
        new Grade(StaffRole.Psychologist, "Consultant clinical psychologist (Band 8c)", 0.82, 0.97, 10, 25, 72_000, 0.5),
    };

    public static IEnumerable<Grade> For(StaffRole role) => All.Where(g => g.Role == role);

    /// <summary>The grade that fits someone in <paramref name="role"/> with this skill.</summary>
    public static Grade Of(StaffRole role, double skill)
    {
        var grades = For(role).ToList();
        return grades.LastOrDefault(g => skill >= g.MinSkill) ?? grades[0];
    }

    /// <summary>Senior nurses (Band 7 and above) wear navy.</summary>
    public static bool IsSeniorNurse(StaffMember member) =>
        member.Role == StaffRole.Nurse && member.Grade is "Band 7 nurse" or "Band 8 nurse" or "Band 9 nurse";

    /// <summary>The role in plain words, e.g. "nurse" or "radiographer".</summary>
    public static string RoleName(StaffRole role, bool plural = false) => (role, plural) switch
    {
        (StaffRole.Receptionist, false) => "receptionist",
        (StaffRole.Receptionist, true) => "receptionists",
        (StaffRole.Nurse, false) => "nurse",
        (StaffRole.Nurse, true) => "nurses",
        (StaffRole.Doctor, false) => "doctor",
        (StaffRole.Doctor, true) => "doctors",
        (StaffRole.Radiographer, false) => "radiographer",
        (StaffRole.Radiographer, true) => "radiographers",
        (StaffRole.Surgeon, false) => "surgeon",
        (StaffRole.Surgeon, true) => "surgeons",
        (StaffRole.Pharmacist, false) => "pharmacist",
        (StaffRole.Pharmacist, true) => "pharmacists",
        (StaffRole.Porter, false) => "porter",
        (StaffRole.Porter, true) => "porters",
        (StaffRole.CardiacPhysiologist, false) => "cardiac physiologist",
        (StaffRole.CardiacPhysiologist, true) => "cardiac physiologists",
        (StaffRole.Neurophysiologist, false) => "neurophysiologist",
        (StaffRole.Neurophysiologist, true) => "neurophysiologists",
        (StaffRole.Sonographer, false) => "sonographer",
        (StaffRole.Sonographer, true) => "sonographers",
        (StaffRole.Endoscopist, false) => "endoscopist",
        (StaffRole.Endoscopist, true) => "endoscopists",
        (StaffRole.PlasterTechnician, false) => "plaster technician",
        (StaffRole.PlasterTechnician, true) => "plaster technicians",
        (StaffRole.Physiotherapist, false) => "physiotherapist",
        (StaffRole.Physiotherapist, true) => "physiotherapists",
        (StaffRole.Anaesthetist, false) => "anaesthetist",
        (StaffRole.Anaesthetist, true) => "anaesthetists",
        (StaffRole.OutreachNurse, false) => "outreach nurse",
        (StaffRole.OutreachNurse, true) => "outreach nurses",
        (StaffRole.HealthcareAssistant, false) => "healthcare assistant",
        (StaffRole.Midwife, false) => "midwife",
        (StaffRole.Midwife, true) => "midwives",
        (StaffRole.Cleaner, false) => "cleaner",
        (StaffRole.Cleaner, true) => "cleaners",
        (StaffRole.ScrubNurse, false) => "scrub nurse",
        (StaffRole.ScrubNurse, true) => "scrub nurses",
        (StaffRole.ChildrensNurse, false) => "children's nurse",
        (StaffRole.ChildrensNurse, true) => "children's nurses",
        (StaffRole.Paediatrician, false) => "paediatric doctor",
        (StaffRole.Paediatrician, true) => "paediatric doctors",
        (StaffRole.PlaySpecialist, false) => "play specialist",
        (StaffRole.PlaySpecialist, true) => "play specialists",
        (StaffRole.MentalHealthNurse, false) => "mental health nurse",
        (StaffRole.MentalHealthNurse, true) => "mental health nurses",
        (StaffRole.Psychiatrist, false) => "psychiatrist",
        (StaffRole.Psychiatrist, true) => "psychiatrists",
        (StaffRole.PalsOfficer, false) => "PALS officer",
        (StaffRole.PalsOfficer, true) => "PALS officers",
        (StaffRole.SupportWorker, false) => "support worker",
        (StaffRole.SupportWorker, true) => "support workers",
        (StaffRole.OccupationalTherapist, false) => "occupational therapist",
        (StaffRole.OccupationalTherapist, true) => "occupational therapists",
        (StaffRole.Psychologist, false) => "psychologist",
        (StaffRole.Psychologist, true) => "psychologists",
        _ => "healthcare assistants",
    };
}

/// <summary>Someone applying for a job. A fresh list arrives every morning.</summary>
public sealed class JobCandidate
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required StaffRole Role { get; init; }

    public required string Grade { get; init; }

    /// <summary>For a surgeon: the department they specialise in (see <see cref="StaffMember.Specialty"/>).</summary>
    public string? Specialty { get; init; }

    public required double Skill { get; init; }

    public required double Speed { get; init; }

    public required int YearsExperience { get; init; }

    public required int Age { get; init; }

    /// <summary>Annual salary in pounds. Each hire covers one 12-hour shift a day (see the finances).</summary>
    public required int Salary { get; init; }
}
