namespace BlueprintHospital.Simulation.Hospital;

/// <summary>What a room's floor is laid with. Standard is the plain tinted floor every room had before decorating.</summary>
public enum FloorFinish
{
    Standard,
    Vinyl,
    SafetyVinyl,
    CeramicTiles,
    WoodPlanks,
    Terrazzo,
    CarpetTiles,
    Chequer,
    Parquet,
    Marble,
    StuddedRubber,
}

/// <summary>How a room's walls are finished on the inside. Standard is the plain grey wall.</summary>
public enum WallFinish
{
    Standard,
    Paint,
    TwoTone,
    Stripe,
    Tiles,
    WoodPanel,
    Brick,
    Wallpaper,
    Cladding,
    Mural,
}

/// <summary>What a room's door leaves are made of. Standard is the oak-look door with a vision panel.</summary>
public enum DoorStyle
{
    Standard,
    Painted,
    Glazed,
    Fire,
    Hygienic,
    Walnut,
}

/// <summary>
/// How a room's windows are glazed: the glass front along the corridor and the windows in an outside
/// wall. Standard is clear glass over a low wall; Solid closes the corridor front with plain wall.
/// </summary>
public enum WindowStyle
{
    Standard,
    Tall,
    Frosted,
    Blinds,
    HighLevel,
    Solid,
}

/// <summary>A named colour the player can pick for a floor or walls.</summary>
public sealed record DecorColour(string Name, string Hex);

/// <summary>
/// A room's floor and wall finish. A null colour means the finish's usual colour for that room
/// (the room's own floor tint, oak for wood, the department colour for a stripe, and so on).
/// </summary>
public sealed record RoomDecor(
    FloorFinish Floor = FloorFinish.Standard,
    string? FloorColour = null,
    WallFinish Walls = WallFinish.Standard,
    string? WallColour = null,
    DoorStyle Door = DoorStyle.Standard,
    WindowStyle Windows = WindowStyle.Standard)
{
    public static readonly RoomDecor Standard = new();

    public bool IsStandard => this == Standard;
}

/// <summary>The finishes on offer: names, prices and colours, and the look each kind of room starts with.</summary>
public static class DecorCatalogue
{
    public static readonly IReadOnlyList<FloorFinish> Floors = Enum.GetValues<FloorFinish>();

    public static readonly IReadOnlyList<WallFinish> Walls = Enum.GetValues<WallFinish>();

    public static readonly IReadOnlyList<DoorStyle> Doors = Enum.GetValues<DoorStyle>();

    public static readonly IReadOnlyList<WindowStyle> Windows = Enum.GetValues<WindowStyle>();

    public static readonly IReadOnlyList<DecorColour> FloorColours = new DecorColour[]
    {
        new("Sky", "#CFE0EE"), new("Sage", "#BFDCC8"), new("Mint", "#A9D4CC"), new("Blush", "#E9CDBE"),
        new("Stone", "#E6E1D8"), new("Butter", "#F2E2B8"), new("Ash", "#E3C79F"), new("Oak", "#C99A6B"),
        new("Walnut", "#8E6446"), new("Slate", "#8FA7B8"), new("Lavender", "#B9A3C9"), new("Navy", "#3B4A5A"),
    };

    /// <summary>
    /// Colour schemes for a room's front: the panels either side of its door, its name sign and the
    /// stripes. A room without one uses its department's colour.
    /// </summary>
    public static readonly IReadOnlyList<DecorColour> SchemeColours = new DecorColour[]
    {
        new("Red", "#E53935"), new("Amber", "#F9A825"), new("Green", "#43A047"), new("Teal", "#00897B"), new("Blue", "#1E88E5"),
        new("Indigo", "#3949AB"), new("Purple", "#7E57C2"), new("Pink", "#D46A9F"), new("Brown", "#8D6E63"), new("Slate", "#546E7A"),
    };

    /// <summary>The scheme colour matching <paramref name="hex"/>, or null if it isn't one.</summary>
    public static string? SchemeColour(string? hex) =>
        SchemeColours.FirstOrDefault(c => string.Equals(c.Hex, hex, StringComparison.OrdinalIgnoreCase))?.Hex;

    public static readonly IReadOnlyList<DecorColour> WallColours = new DecorColour[]
    {
        new("White", "#F6F8FA"), new("Sky", "#DCEBF5"), new("Sage", "#E3EFE6"), new("Mint", "#DDF0EC"),
        new("Peach", "#F4DFC9"), new("Butter", "#F7E3B5"), new("Rose", "#F6E1E4"), new("Lilac", "#E9E1F2"),
        new("Sand", "#E9D8B4"), new("Stone", "#DDE2E6"), new("Teal", "#B9DCD8"), new("Navy", "#56677A"),
    };

    public static string Name(FloorFinish finish) => finish switch
    {
        FloorFinish.Standard => "Standard",
        FloorFinish.Vinyl => "Vinyl sheet",
        FloorFinish.SafetyVinyl => "Safety vinyl",
        FloorFinish.CeramicTiles => "Ceramic tiles",
        FloorFinish.WoodPlanks => "Wood planks",
        FloorFinish.Terrazzo => "Terrazzo",
        FloorFinish.CarpetTiles => "Carpet tiles",
        FloorFinish.Chequer => "Chequer",
        FloorFinish.Parquet => "Parquet",
        FloorFinish.Marble => "Marble",
        FloorFinish.StuddedRubber => "Studded rubber",
        _ => finish.ToString(),
    };

    public static string Name(WallFinish finish) => finish switch
    {
        WallFinish.Standard => "Standard",
        WallFinish.Paint => "Paint",
        WallFinish.TwoTone => "Two-tone",
        WallFinish.Stripe => "Stripe",
        WallFinish.Tiles => "Wall tiles",
        WallFinish.WoodPanel => "Wood panelling",
        WallFinish.Brick => "Painted brick",
        WallFinish.Wallpaper => "Wallpaper",
        WallFinish.Cladding => "Hygienic cladding",
        WallFinish.Mural => "Nature mural",
        _ => finish.ToString(),
    };

    public static string Name(DoorStyle style) => style switch
    {
        DoorStyle.Standard => "Oak with vision panel",
        DoorStyle.Painted => "Painted in the room's colour",
        DoorStyle.Glazed => "Fully glazed",
        DoorStyle.Fire => "Steel fire door",
        DoorStyle.Hygienic => "Hygienic with porthole",
        DoorStyle.Walnut => "Walnut",
        _ => style.ToString(),
    };

    /// <summary>A short name for the Decorate panel's swatches.</summary>
    public static string ShortName(DoorStyle style) => style switch
    {
        DoorStyle.Standard => "Oak",
        DoorStyle.Painted => "Painted",
        DoorStyle.Glazed => "Glazed",
        DoorStyle.Fire => "Fire door",
        DoorStyle.Hygienic => "Porthole",
        DoorStyle.Walnut => "Walnut",
        _ => style.ToString(),
    };

    public static string Name(WindowStyle style) => style switch
    {
        WindowStyle.Standard => "Clear glass",
        WindowStyle.Tall => "Floor-to-ceiling glass",
        WindowStyle.Frosted => "Frosted glass",
        WindowStyle.Blinds => "Glass with blinds",
        WindowStyle.HighLevel => "High-level strip",
        WindowStyle.Solid => "No corridor windows",
        _ => style.ToString(),
    };

    /// <summary>A short name for the Decorate panel's swatches.</summary>
    public static string ShortName(WindowStyle style) => style switch
    {
        WindowStyle.Standard => "Clear",
        WindowStyle.Tall => "Tall",
        WindowStyle.Frosted => "Frosted",
        WindowStyle.Blinds => "Blinds",
        WindowStyle.HighLevel => "High strip",
        WindowStyle.Solid => "None",
        _ => style.ToString(),
    };

    /// <summary>Pounds for each doorway to hang new doors of this style.</summary>
    public static int PricePerDoor(DoorStyle style) => style switch
    {
        DoorStyle.Standard => 450,
        DoorStyle.Painted => 500,
        DoorStyle.Glazed => 950,
        DoorStyle.Fire => 800,
        DoorStyle.Hygienic => 700,
        DoorStyle.Walnut => 750,
        _ => 500,
    };

    /// <summary>Pounds per m² of the room's floor area to reglaze its windows.</summary>
    public static int PricePerSquareMetre(WindowStyle style) => style switch
    {
        WindowStyle.Standard => 5,
        WindowStyle.Tall => 9,
        WindowStyle.Frosted => 7,
        WindowStyle.Blinds => 8,
        WindowStyle.HighLevel => 5,
        WindowStyle.Solid => 3,
        _ => 6,
    };

    /// <summary>Pounds per m² of floor to lay it.</summary>
    public static int PricePerSquareMetre(FloorFinish finish) => finish switch
    {
        FloorFinish.Standard => 12,
        FloorFinish.Vinyl => 18,
        FloorFinish.SafetyVinyl => 24,
        FloorFinish.CeramicTiles => 30,
        FloorFinish.WoodPlanks => 40,
        FloorFinish.Terrazzo => 55,
        FloorFinish.CarpetTiles => 22,
        FloorFinish.Chequer => 28,
        FloorFinish.Parquet => 48,
        FloorFinish.Marble => 70,
        FloorFinish.StuddedRubber => 26,
        _ => 20,
    };

    /// <summary>Pounds per m² of the room's floor area to redo its walls.</summary>
    public static int PricePerSquareMetre(WallFinish finish) => finish switch
    {
        WallFinish.Standard => 6,
        WallFinish.Paint => 8,
        WallFinish.TwoTone => 12,
        WallFinish.Stripe => 12,
        WallFinish.Tiles => 25,
        WallFinish.WoodPanel => 30,
        WallFinish.Brick => 16,
        WallFinish.Wallpaper => 14,
        WallFinish.Cladding => 22,
        WallFinish.Mural => 28,
        _ => 10,
    };

    /// <summary>The look a newly built room of this kind starts with.</summary>
    public static RoomDecor StartingLook(CareSpaceKind kind) => kind switch
    {
        CareSpaceKind.Ward or CareSpaceKind.Majors or CareSpaceKind.Minors or CareSpaceKind.Resus or CareSpaceKind.Triage
            or CareSpaceKind.EndoscopyRecovery or CareSpaceKind.TheatreRecovery => new(FloorFinish.SafetyVinyl, null, WallFinish.TwoTone),
        CareSpaceKind.DeliveryRoom => new(FloorFinish.SafetyVinyl, null, WallFinish.TwoTone, null, DoorStyle.Hygienic, WindowStyle.Blinds),
        CareSpaceKind.Theatre or CareSpaceKind.AnaestheticRoom or CareSpaceKind.CathLab
            => new(FloorFinish.StuddedRubber, "#BFDCC8", WallFinish.Cladding, null, DoorStyle.Hygienic),
        CareSpaceKind.Endoscopy or CareSpaceKind.XRay or CareSpaceKind.CT or CareSpaceKind.PlasterRoom
            => new(FloorFinish.SafetyVinyl, null, WallFinish.Tiles, null, DoorStyle.Hygienic),
        CareSpaceKind.Toilets or CareSpaceKind.AccessibleToilet or CareSpaceKind.StaffToilet => new(FloorFinish.CeramicTiles, null, WallFinish.Tiles, null, DoorStyle.Standard, WindowStyle.Frosted),
        CareSpaceKind.CleaningRoom => new(FloorFinish.StuddedRubber, null, WallFinish.Tiles, null, DoorStyle.Fire, WindowStyle.Frosted),
        CareSpaceKind.Waiting or CareSpaceKind.OutpatientReception => new(FloorFinish.Terrazzo, null, WallFinish.Paint, null, DoorStyle.Standard, WindowStyle.Tall),
        CareSpaceKind.Clinic or CareSpaceKind.DoctorsOffice or CareSpaceKind.OutreachOffice or CareSpaceKind.PalsOffice or CareSpaceKind.Echo or CareSpaceKind.Eeg
            or CareSpaceKind.Ultrasound => new(FloorFinish.CarpetTiles, null, WallFinish.Stripe, null, DoorStyle.Standard, WindowStyle.Blinds),
        CareSpaceKind.StaffRoom => new(FloorFinish.WoodPlanks, null, WallFinish.WoodPanel, null, DoorStyle.Walnut),
        CareSpaceKind.Cafeteria => new(FloorFinish.Parquet, null, WallFinish.Brick, null, DoorStyle.Glazed, WindowStyle.Tall),
        CareSpaceKind.PhysioGym => new(FloorFinish.WoodPlanks, "#E3C79F", WallFinish.Stripe, null, DoorStyle.Glazed),
        CareSpaceKind.Pharmacy => new(FloorFinish.Vinyl, null, WallFinish.Paint, null, DoorStyle.Fire),
        CareSpaceKind.NursesStation or CareSpaceKind.VendingPoint => new(FloorFinish.Vinyl, null, WallFinish.Paint),
        _ => RoomDecor.Standard,
    };

    /// <summary>Lifts and stairs keep their steel plate and treads.</summary>
    public static bool CanDecorate(CareSpace space) => !space.IsShaft;
}
