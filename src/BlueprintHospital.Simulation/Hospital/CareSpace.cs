using BlueprintHospital.Simulation.World;

namespace BlueprintHospital.Simulation.Hospital;

/// <summary>What a room or area is used for.</summary>
public enum CareSpaceKind
{
    Waiting,
    Triage,
    Minors,
    Majors,
    Resus,
    NursesStation,
    DoctorsOffice,
    StaffRoom,
    Corridor,
    Ward,

    /// <summary>Plain X-rays, done by a radiographer.</summary>
    XRay,

    /// <summary>CT scanner, done by a radiographer.</summary>
    CT,

    /// <summary>Operating theatre, run by a surgeon.</summary>
    Theatre,

    /// <summary>Dispenses medicines; run by a pharmacist.</summary>
    Pharmacy,

    /// <summary>An outpatient clinic room: a doctor sees booked patients at set times.</summary>
    Clinic,

    /// <summary>Where clinic patients check in and wait; run by a receptionist.</summary>
    OutpatientReception,

    /// <summary>Echocardiograms (heart ultrasound), done by a cardiac physiologist.</summary>
    Echo,

    /// <summary>EEG (brain wave recording), done by a neurophysiologist.</summary>
    Eeg,

    /// <summary>Early pregnancy unit: pelvic ultrasound scans, done by a sonographer.</summary>
    Ultrasound,

    /// <summary>Endoscopy (camera tests of the gut), done by an endoscopist.</summary>
    Endoscopy,

    /// <summary>Cardiac catheter lab: primary PCI for heart attacks, run by a cardiac physiologist with the cardiology team.</summary>
    CathLab,

    /// <summary>Plaster room: casts for broken bones, put on by a plaster technician.</summary>
    PlasterRoom,

    /// <summary>Physiotherapy gym: base for physiotherapists, who get ward patients moving again.</summary>
    PhysioGym,

    /// <summary>Recovery bay where patients come round after sedation for endoscopy.</summary>
    EndoscopyRecovery,

    /// <summary>Critical care outreach office: base for outreach nurses, who find ward patients getting worse and move them up to HDU or ICU.</summary>
    OutreachOffice,

    /// <summary>Cafe for patients and visitors: food counter, vending machines, water machine and tables.</summary>
    Cafeteria,

    /// <summary>A small alcove of vending machines and a water machine.</summary>
    VendingPoint,

    /// <summary>Public toilets for patients and visitors: a row of cubicles, wash basins and a hand dryer.</summary>
    Toilets,

    /// <summary>A single accessible toilet with grab rails and an emergency pull cord, for anyone (older patients first).</summary>
    AccessibleToilet,

    /// <summary>A single toilet for staff only.</summary>
    StaffToilet,

    /// <summary>A bed lift through every floor. Wheelchairs and trolleys change floor only by lift.</summary>
    Lift,

    /// <summary>Stairs through every floor, for people on foot.</summary>
    Stairs,

    /// <summary>Delivery room on the labour ward: a midwife stays with one woman through labour and the birth.</summary>
    DeliveryRoom,

    /// <summary>Cleaning room: where cleaners keep their mops, buckets and brushes, and fill up at the sink.</summary>
    CleaningRoom,

    /// <summary>
    /// Anaesthetic room, built against an operating theatre's wall and joined to it by automatic doors:
    /// the anaesthetist puts the patient to sleep here, then they are wheeled straight through into theatre.
    /// </summary>
    AnaestheticRoom,

    /// <summary>Theatre recovery: bays where patients wake up after an operation, watched by recovery nurses.</summary>
    TheatreRecovery,

    /// <summary>
    /// A children's play room or teenage room, run by a play specialist: children waiting in A&amp;E come in
    /// to play with their parent, which keeps them happier while they wait.
    /// </summary>
    PlayRoom,

    /// <summary>A parents' room on the children's wards: a sofa, a kettle and a table, where parents take a break.</summary>
    ParentsRoom,

    /// <summary>
    /// Mental health assessment room, off A&amp;E: the liaison team (a mental health nurse or psychiatrist) see
    /// people in crisis here once A&amp;E has treated their body. Soft seats fixed down, nothing loose, a second door.
    /// </summary>
    MentalHealthAssessment,

    /// <summary>
    /// PALS office (Patient Advice and Liaison Service), run by a PALS officer: unhappy patients who have waited
    /// a long time come here to raise a concern, and are listened to on the spot.
    /// </summary>
    PalsOffice,

    /// <summary>The lounge on a mental health ward: sofas, a television and a table, where patients spend the day out of their bedrooms.</summary>
    MentalHealthLounge,

    /// <summary>A garden courtyard for the mental health wards: planters, a tree and benches in the fresh air.</summary>
    MentalHealthGarden,

    /// <summary>
    /// Section 136 suite: a place of safety where the police bring someone they have detained under Section 136,
    /// so they can hand over and leave, and the person waits there (not in A&amp;E) for their Mental Health Act assessment.
    /// </summary>
    Section136Suite,

    /// <summary>
    /// Activity room for the mental health wards, run by an occupational therapist: art, cooking and life-skills
    /// groups by day. Patients who join a group settle faster than in the lounge.
    /// </summary>
    MentalHealthActivityRoom,

    /// <summary>
    /// Quiet room on the mental health wards: soft chairs, low light, nothing else. Patients who are unsettled
    /// come here for some calm, and settle faster. Needs no staff.
    /// </summary>
    MentalHealthQuietRoom,
}

/// <summary>A doorway in a room wall. <see cref="Offset"/> counts tiles along the wall from the room's corner.</summary>
public sealed record Doorway(WallSide Side, int Offset, int Width);

/// <summary>
/// One bed on a ward. <see cref="PatientSpot"/> is the middle of the bed, <see cref="StaffSpot"/> where
/// staff stand (at the foot of the bed) and <see cref="HeadSouth"/> says which way the bed points.
/// </summary>
public sealed class WardBed
{
    public required GridCoord PatientSpot { get; init; }

    public required GridCoord StaffSpot { get; init; }

    public bool HeadSouth { get; init; }

    /// <summary>The patient in (or on their way to) this bed.</summary>
    public int? OccupantId { get; set; }
}

/// <summary>
/// A piece of furniture standing in a room. <see cref="X"/>/<see cref="Y"/> is its corner on the
/// site grid and <see cref="Width"/>/<see cref="Length"/> its footprint along X and Y, all in tiles.
/// </summary>
public sealed record PlacedFurniture(string ItemId, double X, double Y, double Width, double Length)
{
    public double CentreX => X + (Width / 2);

    public double CentreY => Y + (Length / 2);

    /// <summary>The tile under the middle of the item.</summary>
    public GridCoord Tile => new((int)Math.Floor(CentreX), (int)Math.Floor(CentreY));

    public bool Overlaps(double x, double y, double w, double l, double gap = 0) =>
        X < x + w + gap && x < X + Width + gap && Y < y + l + gap && y < Y + Length + gap;
}

/// <summary>
/// A room or area in the hospital. Treatment spaces hold one patient at a time;
/// the waiting room holds many on its seats.
/// </summary>
public sealed class CareSpace
{
    public required string Id { get; init; }

    /// <summary>Shown on the room's sign. The player can rename rooms.</summary>
    public required string Name { get; set; }

    public required CareSpaceKind Kind { get; init; }

    public required string DepartmentId { get; init; }

    /// <summary>Footprint on the site grid.</summary>
    public required GridRect Rect { get; init; }

    /// <summary>Walls are drawn and block movement, except at the door. Open areas (corridors) have none.</summary>
    public bool HasWalls { get; init; } = true;

    public IReadOnlyList<Doorway> Doors { get; init; } = Array.Empty<Doorway>();

    /// <summary>
    /// False while the room's door doesn't open onto a corridor (or the waiting room) that people can reach:
    /// it can be built like that, but nobody is sent to it and it shows a red "Not in use" sign until it is joined up.
    /// Worked out again whenever the layout changes; never saved.
    /// </summary>
    public bool InUse { get; set; } = true;

    /// <summary>The room template it was built from.</summary>
    public string TemplateId { get; init; } = string.Empty;

    /// <summary>Which wall the main door is in.</summary>
    public WallSide DoorSide { get; init; } = WallSide.South;

    /// <summary>Furniture and equipment, placed by <see cref="RoomLayoutEngine"/> (less anything standing in a linking doorway).</summary>
    public IReadOnlyList<PlacedFurniture> Furniture { get; set; } = Array.Empty<PlacedFurniture>();

    /// <summary>The furniture as laid out, before anything in the way of a linking doorway was taken out.</summary>
    public IReadOnlyList<PlacedFurniture> LaidOutFurniture { get; init; } = Array.Empty<PlacedFurniture>();

    /// <summary>
    /// Doorways through a shared wall into a neighbouring room: the automatic doors between a theatre and
    /// its anaesthetic room. Worked out by the simulation whenever the layout changes.
    /// </summary>
    public List<Doorway> LinkDoors { get; } = new();

    /// <summary>The room joined to this one by <see cref="LinkDoors"/>: a theatre's anaesthetic room, or an anaesthetic room's theatre.</summary>
    public string? LinkedRoomId { get; set; }

    /// <summary>Where patients queue (the reception queue in a waiting room), nearest the desk first.</summary>
    public IReadOnlyList<GridCoord> QueueTiles { get; init; } = Array.Empty<GridCoord>();

    /// <summary>What the room cost to build, in pounds (used for refunds).</summary>
    public int BuildCost { get; init; }

    /// <summary>Where the patient lies or sits (bed, trolley or chair).</summary>
    public GridCoord PatientSpot { get; init; }

    /// <summary>Where staff stand when working with the patient.</summary>
    public GridCoord StaffSpot { get; init; }

    /// <summary>Seats for waiting patients.</summary>
    public IReadOnlyList<GridCoord> Seats { get; init; } = Array.Empty<GridCoord>();

    /// <summary>The beds on a ward, in a stable order. Empty for every other kind of room.</summary>
    public IReadOnlyList<WardBed> Beds { get; init; } = Array.Empty<WardBed>();

    /// <summary>In a cafeteria or vending point: the tile in front of each vending machine, where customers stand to buy.</summary>
    public IReadOnlyList<GridCoord> VendingSpots { get; init; } = Array.Empty<GridCoord>();

    /// <summary>In a toilet room: where someone stands to use each toilet (inside each cubicle, or by the single toilet).</summary>
    public IReadOnlyList<GridCoord> ToiletSpots { get; init; } = Array.Empty<GridCoord>();

    /// <summary>In a toilet room: the tile in front of each wash basin.</summary>
    public IReadOnlyList<GridCoord> SinkSpots { get; init; } = Array.Empty<GridCoord>();

    /// <summary>Public toilets, an accessible toilet or a staff toilet.</summary>
    public bool IsToilet => Kind is CareSpaceKind.Toilets or CareSpaceKind.AccessibleToilet or CareSpaceKind.StaffToilet;

    /// <summary>A cafeteria or vending point, where waiting patients can get something to eat and drink.</summary>
    public bool IsRefreshments => Kind is CareSpaceKind.Cafeteria or CareSpaceKind.VendingPoint;

    public bool IsWard => Kind == CareSpaceKind.Ward;

    /// <summary>A room with a row of beds: a ward, or a minors room (each bed behind its own curtains).</summary>
    public bool HasBeds => Beds.Count > 0;

    /// <summary>A minors (or other treatment) room with several beds, each working like a cubicle of its own.</summary>
    public bool IsMultiBed => IsTreatmentSpace && HasBeds;

    /// <summary>A lift or stairs: one of these stands in the same spot on every floor.</summary>
    public bool IsShaft => Kind is CareSpaceKind.Lift or CareSpaceKind.Stairs;

    /// <summary>For an operating theatre: the departments whose patients may be operated on in it.</summary>
    public HashSet<string> AllowedDepartments { get; } = new();

    /// <summary>A room with its own staff who come and go with it: imaging, theatres and pharmacy.</summary>
    public bool IsServiceRoom => Kind is CareSpaceKind.XRay or CareSpaceKind.CT or CareSpaceKind.Theatre or CareSpaceKind.Pharmacy
        or CareSpaceKind.Echo or CareSpaceKind.Eeg or CareSpaceKind.Ultrasound or CareSpaceKind.Endoscopy or CareSpaceKind.CathLab
        or CareSpaceKind.PlasterRoom or CareSpaceKind.PhysioGym or CareSpaceKind.OutreachOffice or CareSpaceKind.DeliveryRoom
        or CareSpaceKind.MentalHealthAssessment or CareSpaceKind.Section136Suite;

    /// <summary>A room where tests are done by its own specialist: the patient is brought to it (X-ray, CT, echo, EEG, ultrasound, endoscopy).</summary>
    public static bool IsTestRoom(CareSpaceKind kind) =>
        kind is CareSpaceKind.XRay or CareSpaceKind.CT or CareSpaceKind.Echo or CareSpaceKind.Eeg or CareSpaceKind.Ultrasound or CareSpaceKind.Endoscopy;

    /// <summary>Patient currently in (or on their way to) this space.</summary>
    public int? OccupantId { get; set; }

    /// <summary>Staff member using a room that is staff-led, e.g. the triage nurse.</summary>
    public int? ReservedByStaffId { get; set; }

    public bool IsTreatmentSpace => Kind is CareSpaceKind.Minors or CareSpaceKind.Majors or CareSpaceKind.Resus;

    /// <summary>Not booked for anyone; a multi-bed room is free while any of its beds is.</summary>
    public bool IsFree => IsMultiBed ? Beds.Any(b => b.OccupantId is null) : OccupantId is null;

    /// <summary>Patient places in this space: one per bed in a multi-bed room, otherwise one.</summary>
    public int Places => IsMultiBed ? Beds.Count : 1;

    /// <summary>Patient places in use.</summary>
    public int PlacesUsed => IsMultiBed ? Beds.Count(b => b.OccupantId is not null) : OccupantId is null ? 0 : 1;

    public double AreaSquareMetres => Units.AreaSquareMetres(Rect.Width, Rect.Length);

    /// <summary>True if the edge from <paramref name="inside"/> outward on <paramref name="side"/> is a doorway.</summary>
    public bool IsDoor(GridCoord inside, WallSide side)
    {
        foreach (var door in Doors.Concat(LinkDoors).Where(d => d.Side == side))
        {
            var along = side is WallSide.North or WallSide.South ? inside.X - Rect.X : inside.Y - Rect.Y;
            if (along >= door.Offset && along < door.Offset + door.Width)
            {
                return true;
            }
        }

        return false;
    }
}
