using BlueprintHospital.Simulation.Data.Models;
using BlueprintHospital.Simulation.Hospital;

namespace BlueprintHospital.Simulation.Data;

/// <summary>
/// All data-driven game content, loaded and validated once at startup.
/// New content types are added here as each milestone introduces them.
/// </summary>
public sealed class GameDatabase
{
    public const string DepartmentsFolder = "Departments";
    public const string SymptomsFolder = "Symptoms";
    public const string ConditionsFolder = "Conditions";
    public const string InvestigationsFolder = "Investigations";
    public const string MedicationsFolder = "Medications";
    public const string NamesFolder = "Names";
    public const string ArrivalsFolder = "Arrivals";
    public const string PatientBackgroundsFolder = "PatientBackgrounds";
    public const string FurnitureFolder = "Furniture";
    public const string RoomTemplatesFolder = "RoomTemplates";
    public const string ClinicsFolder = "Clinics";
    public const string EmergenciesFolder = "Emergencies";
    public const string LevelsFolder = "Levels";
    public const string SeasonsFolder = "Seasons";
    public const string EventsFolder = "Events";
    public const string IncidentsFolder = "Incidents";

    private GameDatabase()
    {
    }

    public IReadOnlyDictionary<string, DepartmentDefinition> Departments { get; private init; } = null!;

    public IReadOnlyDictionary<string, SymptomDefinition> Symptoms { get; private init; } = null!;

    public IReadOnlyDictionary<string, ConditionDefinition> Conditions { get; private init; } = null!;

    public IReadOnlyDictionary<string, InvestigationDefinition> Investigations { get; private init; } = null!;

    public IReadOnlyDictionary<string, MedicationDefinition> Medications { get; private init; } = null!;

    public IReadOnlyDictionary<string, NamePool> Names { get; private init; } = null!;

    public IReadOnlyDictionary<string, ArrivalProfile> Arrivals { get; private init; } = null!;

    public IReadOnlyDictionary<string, PatientBackground> PatientBackgrounds { get; private init; } = null!;

    public IReadOnlyDictionary<string, FurnitureDefinition> Furniture { get; private init; } = null!;

    public IReadOnlyDictionary<string, RoomTemplate> RoomTemplates { get; private init; } = null!;

    /// <summary>How each clinic room runs its appointments, by room template id.</summary>
    public IReadOnlyDictionary<string, ClinicDefinition> Clinics { get; private init; } = null!;

    /// <summary>Sudden emergencies for patients already in a bed (heart attack, fall, bleed after surgery...).</summary>
    public IReadOnlyDictionary<string, InpatientEmergencyDefinition> Emergencies { get; private init; } = null!;

    /// <summary>Career levels, lowest first. Empty if the data has none (then only Sandbox games can be played).</summary>
    public IReadOnlyList<LevelDefinition> Levels { get; private init; } = Array.Empty<LevelDefinition>();

    /// <summary>How the year changes who comes in (by month, and the flu and RSV waves). Empty if the data has none.</summary>
    public IReadOnlyDictionary<string, SeasonProfile> Seasons { get; private init; } = new Dictionary<string, SeasonProfile>();

    /// <summary>The days in the year that change A&amp;E (New Year's Eve, bank holidays, big matches). Empty if the data has none.</summary>
    public IReadOnlyDictionary<string, CalendarEventDefinition> CalendarEvents { get; private init; } = new Dictionary<string, CalendarEventDefinition>();

    /// <summary>The kinds of major incident (road collisions, fires...).</summary>
    public IReadOnlyDictionary<string, IncidentDefinition> Incidents { get; private init; } = new Dictionary<string, IncidentDefinition>();

    /// <summary>The department every new hospital starts with.</summary>
    public DepartmentDefinition StartingDepartment => Departments.Values.Single(d => d.StartsUnlocked);

    /// <summary>Loads every data folder. Throws <see cref="DataLoadException"/> listing every problem if anything is invalid.</summary>
    public static GameDatabase Load(IDataSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var errors = new List<DataValidationError>();

        var db = new GameDatabase
        {
            Departments = RecordLoader.LoadFolder<DepartmentDefinition>(source, DepartmentsFolder, errors),
            Symptoms = RecordLoader.LoadFolder<SymptomDefinition>(source, SymptomsFolder, errors),
            Conditions = RecordLoader.LoadFolder<ConditionDefinition>(source, ConditionsFolder, errors),
            Investigations = RecordLoader.LoadFolder<InvestigationDefinition>(source, InvestigationsFolder, errors),
            Medications = RecordLoader.LoadFolder<MedicationDefinition>(source, MedicationsFolder, errors),
            Names = RecordLoader.LoadFolder<NamePool>(source, NamesFolder, errors),
            Arrivals = RecordLoader.LoadFolder<ArrivalProfile>(source, ArrivalsFolder, errors),
            PatientBackgrounds = RecordLoader.LoadFolder<PatientBackground>(source, PatientBackgroundsFolder, errors),
            Furniture = RecordLoader.LoadFolder<FurnitureDefinition>(source, FurnitureFolder, errors),
            RoomTemplates = RecordLoader.LoadFolder<RoomTemplate>(source, RoomTemplatesFolder, errors),
            Clinics = RecordLoader.LoadFolder<ClinicDefinition>(source, ClinicsFolder, errors),
            Emergencies = RecordLoader.LoadFolder<InpatientEmergencyDefinition>(source, EmergenciesFolder, errors),
            Levels = RecordLoader.LoadFolder<LevelDefinition>(source, LevelsFolder, errors).Values.OrderBy(l => l.Number).ToList(),
            Seasons = RecordLoader.LoadFolder<SeasonProfile>(source, SeasonsFolder, errors),
            CalendarEvents = RecordLoader.LoadFolder<CalendarEventDefinition>(source, EventsFolder, errors),
            Incidents = RecordLoader.LoadFolder<IncidentDefinition>(source, IncidentsFolder, errors),
        };

        db.CheckDatabaseRules(errors);

        if (errors.Count > 0)
        {
            throw new DataLoadException(errors);
        }

        return db;
    }

    private void CheckDatabaseRules(List<DataValidationError> errors)
    {
        // Skip if any department failed to load: the record that was rejected may be the starting one.
        if (!errors.Any(e => e.File.StartsWith(DepartmentsFolder + "/", StringComparison.Ordinal)))
        {
            var starting = Departments.Values.Where(d => d.StartsUnlocked).Select(d => d.Id).ToArray();
            if (starting.Length != 1)
            {
                errors.Add(new DataValidationError(
                    DepartmentsFolder,
                    null,
                    "starts_unlocked",
                    starting.Length == 0
                        ? "exactly one department must have starts_unlocked set to true; none do."
                        : $"exactly one department must have starts_unlocked set to true; found {string.Join(", ", starting)}."));
            }
        }

        CheckLevels(errors);
        CheckSeasons(errors);
        CheckCalendarEvents(errors);
        CheckIncidents(errors);

        foreach (var template in RoomTemplates.Values.Where(t => t.Kind == CareSpaceKind.Clinic && !Clinics.ContainsKey(t.Id)))
        {
            errors.Add(new DataValidationError(RoomTemplatesFolder, template.Id, "kind", $"clinic room '{template.Id}' needs an entry with the same id in {ClinicsFolder}."));
        }

        foreach (var condition in Conditions.Values)
        {
            var file = $"{ConditionsFolder}/";
            void Missing(string field, string kind, string id) =>
                errors.Add(new DataValidationError(file, condition.Id, field, $"refers to unknown {kind} '{id}'."));

            if (!Departments.ContainsKey(condition.Department))
            {
                Missing("department", "department", condition.Department);
            }

            foreach (var s in condition.Symptoms.Where(s => !Symptoms.ContainsKey(s.Symptom)))
            {
                Missing("symptoms", "symptom", s.Symptom);
            }

            foreach (var i in condition.KeyInvestigations.Where(i => !Investigations.ContainsKey(i)))
            {
                Missing("key_investigations", "investigation", i);
            }

            foreach (var m in condition.Treatment.Where(t => t.Type == TreatmentStepType.Medication && !Medications.ContainsKey(t.Medication!)))
            {
                Missing("treatment", "medication", m.Medication!);
            }

            if (condition.Maternity?.EmergencyCaesarean is { Length: > 0 } section)
            {
                if (!Conditions.TryGetValue(section, out var target))
                {
                    Missing("maternity.emergency_caesarean", "condition", section);
                }
                else if (target.Maternity is null || target.Operation?.Room != CareSpaceKind.Theatre)
                {
                    errors.Add(new DataValidationError(file, condition.Id, "maternity.emergency_caesarean", $"'{section}' must be a maternity condition operated on in theatre."));
                }
            }
        }

        foreach (var template in RoomTemplates.Values)
        {
            foreach (var d in template.TheatreDepartments.Where(d => !Departments.ContainsKey(d)))
            {
                errors.Add(new DataValidationError($"{RoomTemplatesFolder}/", template.Id, "theatre_departments", $"refers to unknown department '{d}'."));
            }
        }

        foreach (var symptom in Symptoms.Values)
        {
            foreach (var i in symptom.TriageInvestigations.Where(i => !Investigations.ContainsKey(i)))
            {
                errors.Add(new DataValidationError($"{SymptomsFolder}/", symptom.Id, "triage_investigations", $"refers to unknown investigation '{i}'."));
            }
        }

        foreach (var investigation in Investigations.Values)
        {
            foreach (var a in investigation.Abnormal.Where(a => !Conditions.ContainsKey(a.Condition)))
            {
                errors.Add(new DataValidationError($"{InvestigationsFolder}/", investigation.Id, "abnormal.condition", $"refers to unknown condition '{a.Condition}'."));
            }

            foreach (var key in investigation.NormalPictures.Keys.Where(k => !Conditions.ContainsKey(k) && !Symptoms.ContainsKey(k)))
            {
                errors.Add(new DataValidationError($"{InvestigationsFolder}/", investigation.Id, "normal_pictures", $"'{key}' is not an illness or symptom."));
            }
        }

        foreach (var profile in Arrivals.Values.Where(p => !Departments.ContainsKey(p.Department)))
        {
            errors.Add(new DataValidationError($"{ArrivalsFolder}/", profile.Id, "department", $"refers to unknown department '{profile.Department}'."));
        }

        foreach (var template in RoomTemplates.Values)
        {
            var file = $"{RoomTemplatesFolder}/";
            if (!Departments.ContainsKey(template.Department))
            {
                errors.Add(new DataValidationError(file, template.Id, "department", $"refers to unknown department '{template.Department}'."));
            }

            foreach (var item in template.Furniture.Where(f => !Furniture.ContainsKey(f)))
            {
                errors.Add(new DataValidationError(file, template.Id, "furniture", $"refers to unknown furniture '{item}'."));
            }

            foreach (var item in Hospital.RoomLayoutEngine.RequiredFurniture(template.Layout).Where(f => !template.Furniture.Contains(f)))
            {
                errors.Add(new DataValidationError(file, template.Id, "furniture", $"must include '{item}', which the {template.Layout} layout needs."));
            }
        }
    }

    /// <summary>Creates a database directly from records. For tests.</summary>
    public static GameDatabase FromRecords(
        IEnumerable<DepartmentDefinition>? departments = null,
        IEnumerable<SymptomDefinition>? symptoms = null,
        IEnumerable<ConditionDefinition>? conditions = null,
        IEnumerable<InvestigationDefinition>? investigations = null,
        IEnumerable<MedicationDefinition>? medications = null,
        IEnumerable<NamePool>? names = null,
        IEnumerable<ArrivalProfile>? arrivals = null,
        IEnumerable<PatientBackground>? backgrounds = null,
        IEnumerable<FurnitureDefinition>? furniture = null,
        IEnumerable<RoomTemplate>? roomTemplates = null) => new()
    {
        Departments = (departments ?? Array.Empty<DepartmentDefinition>()).ToDictionary(r => r.Id),
        Symptoms = (symptoms ?? Array.Empty<SymptomDefinition>()).ToDictionary(r => r.Id),
        Conditions = (conditions ?? Array.Empty<ConditionDefinition>()).ToDictionary(r => r.Id),
        Investigations = (investigations ?? Array.Empty<InvestigationDefinition>()).ToDictionary(r => r.Id),
        Medications = (medications ?? Array.Empty<MedicationDefinition>()).ToDictionary(r => r.Id),
        Names = (names ?? Array.Empty<NamePool>()).ToDictionary(r => r.Id),
        Arrivals = (arrivals ?? Array.Empty<ArrivalProfile>()).ToDictionary(r => r.Id),
        PatientBackgrounds = (backgrounds ?? Array.Empty<PatientBackground>()).ToDictionary(r => r.Id),
        Furniture = (furniture ?? Array.Empty<FurnitureDefinition>()).ToDictionary(r => r.Id),
        RoomTemplates = (roomTemplates ?? Array.Empty<RoomTemplate>()).ToDictionary(r => r.Id),
    };

    /// <summary>Levels are numbered 1, 2, 3... and only refer to rooms and departments that exist.</summary>
    private void CheckSeasons(List<DataValidationError> errors)
    {
        foreach (var profile in Seasons.Values)
        {
            var named = profile.ConditionMonths.Keys
                .Concat(profile.Waves.SelectMany(w => w.Conditions.Keys))
                .Concat(profile.WeatherEffects.Values.SelectMany(e => e.Conditions.Keys))
                .Where(id => !Conditions.ContainsKey(id))
                .Distinct();
            foreach (var id in named)
            {
                errors.Add(new DataValidationError($"{SeasonsFolder}/", profile.Id, "condition_months", $"refers to unknown condition '{id}'."));
            }
        }
    }

    private void CheckCalendarEvents(List<DataValidationError> errors)
    {
        foreach (var e in CalendarEvents.Values)
        {
            foreach (var id in e.Conditions.Keys.Concat(e.Police.Keys).Where(id => !Conditions.ContainsKey(id)).Distinct())
            {
                errors.Add(new DataValidationError($"{EventsFolder}/", e.Id, "conditions", $"refers to unknown condition '{id}'."));
            }
        }
    }

    private void CheckIncidents(List<DataValidationError> errors)
    {
        foreach (var incident in Incidents.Values)
        {
            foreach (var id in incident.Casualties.SelectMany(c => c.Conditions).Where(id => !Conditions.ContainsKey(id)).Distinct())
            {
                errors.Add(new DataValidationError($"{IncidentsFolder}/", incident.Id, "casualties", $"refers to unknown condition '{id}'."));
            }
        }
    }

    private void CheckLevels(List<DataValidationError> errors)
    {
        for (var i = 0; i < Levels.Count; i++)
        {
            if (Levels[i].Number != i + 1)
            {
                errors.Add(new DataValidationError(LevelsFolder, Levels[i].Id, "number", $"levels must be numbered 1, 2, 3... with no gaps or repeats; expected {i + 1}, found {Levels[i].Number}."));
            }
        }

        foreach (var level in Levels)
        {
            void Unknown(string field, string kind, string id) =>
                errors.Add(new DataValidationError(LevelsFolder, level.Id, field, $"refers to unknown {kind} '{id}'."));

            foreach (var d in level.Departments.Where(d => !Departments.ContainsKey(d)))
            {
                Unknown("departments", "department", d);
            }

            foreach (var r in level.Rooms.Where(r => !RoomTemplates.ContainsKey(r) && !BuildMenu.SpecialItems.Contains(r) && r != BuildMenu.Decorate && r != BuildMenu.Decorations))
            {
                Unknown("rooms", "room", r);
            }

            foreach (var t in level.Tests.Where(t => !Investigations.ContainsKey(t)))
            {
                Unknown("tests", "investigation", t);
            }

            foreach (var t in level.Tests.Where(t => Investigations.TryGetValue(t, out var test) && test.Room is not null))
            {
                errors.Add(new DataValidationError(LevelsFolder, level.Id, "tests", $"'{t}' needs a room, so it comes with that room; list only tests with no room."));
            }

            if (level.ScriptedIncident is { } incident && Incidents.Count > 0 && !Incidents.ContainsKey(incident))
            {
                Unknown("scripted_incident", "major incident", incident);
            }

            foreach (var goal in level.Goals)
            {
                if (goal.Room is { } room && !RoomTemplates.ContainsKey(room))
                {
                    Unknown("goals", "room", room);
                }

                foreach (var d in goal.Departments.Where(d => !Departments.ContainsKey(d)))
                {
                    Unknown("goals", "department", d);
                }
            }
        }
    }
}
