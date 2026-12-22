using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintHospital.Core;
using BlueprintHospital.Hospital;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.World;
using Godot;

namespace BlueprintHospital.TopDown;

/// <summary>
/// The walls seen from above, over everything that walks about: wall tops with a darker edge, the
/// windows in the outer wall, door thresholds in each department's colour, the glass doors and
/// canopies of the ways in with their signs, and each room's name. Drawn once and kept until the
/// layout changes; the door leaves that swing are drawn by the <see cref="DoorsLayer"/>.
/// </summary>
public partial class WallsLayer : Node2D
{
    public static readonly Color WallEdge = new("#5A6877");
    /// <summary>Dark slate wall tops, as in 3D, so every room is outlined clearly; the outer wall is capped darker still.</summary>
    private static readonly Color InnerTop = new("#4E5D6A");
    private static readonly Color ShellTop = new("#3F4A54");
    private static readonly Color TopOutline = new("#2C3640");
    private static readonly Color Glass = new("#A9D8EF");
    private static readonly Color FrostedGlass = new("#E2EEF4");
    private static readonly Color BlindSlats = new("#F4F6F8", 0.85f);
    private const double EdgeWidth = 0.045;

    private HospitalSimulation _sim = null!;
    private WorldLayer _world = null!;

    public bool Shadows { get; set; } = true;

    /// <summary>Room names are left off while the player walks about as a doctor only if they ask; on by default.</summary>
    public bool ShowLabels { get; set; } = true;

    public WallPlan Plan { get; set; } = new();

    /// <summary>The words on the signs over the ways in, as last drawn.</summary>
    public List<string> SignTexts { get; } = new();

    /// <summary>How many room names were drawn.</summary>
    public int LabelCount { get; private set; }

    /// <summary>How many "norovirus" notes went under ward names last frame.</summary>
    public int NoteCount { get; private set; }

    public static string HospitalName => GameManager.Instance?.Session?.HospitalName is { Length: > 0 } name ? name : "Hospital";

    private static readonly Color RoofFill = new("#CDD5DC");
    private static readonly Color RoofTrim = new("#B8C2CB");
    private static readonly Color HatchFill = new("#E2E7EC");

    /// <summary>A flat roof over a lift or stairwell, with a small access hatch in the middle when it fits.</summary>
    private static void Roof(Pen p, GridRect r)
    {
        p.Rect(r.X, r.Y, r.Width, r.Length, RoofFill);
        if (r.Width >= 2 && r.Length >= 2)
        {
            var (cx, cy) = (r.X + (r.Width / 2.0), r.Y + (r.Length / 2.0));
            p.Rect(cx - 0.42, cy - 0.42, 0.84, 0.84, RoofTrim);
            p.Rect(cx - 0.36, cy - 0.36, 0.72, 0.72, HatchFill);
        }
    }

    private string _outbreaks = string.Empty;

    /// <summary>Redraws when a ward's norovirus note changes (the walls themselves only change with the layout).</summary>
    public override void _Process(double delta)
    {
        if (_world?.Simulation is { } sim && OutbreakSigns.Key(sim) is var key && key != _outbreaks)
        {
            _outbreaks = key;
            QueueRedraw();
        }
    }

    public void Initialise(HospitalSimulation simulation, WorldLayer world)
    {
        _sim = simulation;
        _world = world;
    }

    public override void _Draw()
    {
        if (_sim is null)
        {
            return;
        }

        var p = new Pen(this, Shadows);
        SignTexts.Clear();
        LabelCount = 0;
        NoteCount = 0;

        // Lifts and stairwells are roofed over, hiding whoever is inside; walls, doors and names go on top.
        foreach (var space in _world.ViewSpaces.Where(RoomSigns.Roofed))
        {
            Roof(p, space.Rect);
        }

        if (IsoDraw.ViewFloor == 0)
        {
            Beds(p);
        }

        foreach (var (x, y, w, h) in Plan.ShellRects.Concat(Plan.InnerRects))
        {
            p.Rect(x - EdgeWidth, y - EdgeWidth, w + (2 * EdgeWidth), h + (2 * EdgeWidth), TopOutline);
        }

        foreach (var (x, y, w, h) in Plan.InnerRects)
        {
            p.Rect(x, y, w, h, InnerTop);
        }

        foreach (var (x, y, w, h) in Plan.ShellRects)
        {
            p.Rect(x, y, w, h, ShellTop);
        }

        // A soft highlight along one side of every inside wall.
        foreach (var (x, y, w, h) in Plan.InnerRects)
        {
            p.Rect(x, y, w > h ? w : 0.06, w > h ? 0.06 : h, new Color(1, 1, 1, 0.14f));
        }

        Windows(p);
        Fronts(p);
        foreach (var door in Plan.Doors)
        {
            Jambs(p, door);
        }

        foreach (var door in Plan.Doors.Where(d => d.Entrance is not null))
        {
            Canopy(p, door);
        }

        if (ShowLabels)
        {
            foreach (var space in _world.ViewSpaces.Where(RoomSigns.Named))
            {
                Label(p, space);
            }
        }

        // A room built with no corridor to its door yet: a red sign in the middle of it.
        NotInUseCount = 0;
        foreach (var sign in NotInUseSigns.Plan(_sim).Where(s => IsoDraw.OnViewFloor(s.Y)))
        {
            p.Pill(NotInUseSigns.Text, sign.X, sign.Y, 15, NotInUseSigns.Red, Pen.Dark(NotInUseSigns.Red, 0.4f), Colors.White, 10, 6);
            NotInUseCount++;
        }
    }

    /// <summary>How many "Not in use" signs were drawn.</summary>
    public int NotInUseCount { get; private set; }

    /// <summary>
    /// Room fronts on the wall tops: the department's colour either side of each door, and glass along
    /// the rest of the front (the same fronts the 3D view builds, from <see cref="RoomFronts"/>).
    /// </summary>
    private void Fronts(Pen p)
    {
        const double t = WallPlan.InnerThickness;
        var fronts = RoomFronts.Of(_sim, _world.ViewSpaces);
        foreach (var ((x, y, horizontal), panel) in fronts.Panels)
        {
            if (horizontal)
            {
                p.Rect(x, y - (t / 2), 1, t, panel.Colour);
            }
            else
            {
                p.Rect(x - (t / 2), y, t, 1, panel.Colour);
            }
        }

        foreach (var ((x, y, horizontal), panel) in fronts.Glass)
        {
            // Seen from above the window style shows as the glass's tint and width, with blinds as fine slats.
            var style = panel.Windows;
            var half = style switch { WindowStyle.Tall => 0.12, WindowStyle.HighLevel => 0.07, _ => 0.1 };
            var glass = style == WindowStyle.Frosted ? FrostedGlass : Glass;
            if (horizontal)
            {
                p.Rect(x, y - half, 1, 2 * half, glass);
                p.Line(x, y - half, x + 1, y - half, WallEdge, 0.025);
                p.Line(x, y + half, x + 1, y + half, WallEdge, 0.025);
                p.Line(x + 0.5, y - half, x + 0.5, y + half, WallEdge, 0.025);
                if (style == WindowStyle.Blinds)
                {
                    for (var k = 1; k < 8; k++)
                    {
                        p.Line(x + (k / 8.0), y - half, x + (k / 8.0), y + half, BlindSlats, 0.02);
                    }
                }
            }
            else
            {
                p.Rect(x - half, y, 2 * half, 1, glass);
                p.Line(x - half, y, x - half, y + 1, WallEdge, 0.025);
                p.Line(x + half, y, x + half, y + 1, WallEdge, 0.025);
                p.Line(x - half, y + 0.5, x + half, y + 0.5, WallEdge, 0.025);
                if (style == WindowStyle.Blinds)
                {
                    for (var k = 1; k < 8; k++)
                    {
                        p.Line(x - half, y + (k / 8.0), x + half, y + (k / 8.0), BlindSlats, 0.02);
                    }
                }
            }
        }
    }

    private static readonly Color[] BedLeaves = { new("#4E9443"), new("#5BA24C"), new("#3F8440"), new("#6DAE52") };
    private static readonly Color[] BedFlowers = { new("#E8536B"), new("#F2C230"), new("#F5F5F0"), new("#B56BD6") };

    /// <summary>How many planted beds were drawn along the outside walls, for checks.</summary>
    public int BedCount { get; private set; }

    /// <summary>Planted beds along the foot of the outside walls (the same plan the 3D view builds, from <see cref="WallBeds"/>).</summary>
    private void Beds(Pen p)
    {
        BedCount = 0;
        const double d = WallBeds.Depth;
        const double t = WallPlan.ShellThickness / 2;
        foreach (var bed in WallBeds.Of(_sim.Site, _world.WallEdges))
        {
            BedCount++;
            var off = bed.Outward < 0 ? -(t + d) : t;
            var (x, y, w, h) = bed.Horizontal ? (bed.X, bed.Y + off, 1.0, d) : (bed.X + off, (double)bed.Y, d, 1.0);
            p.Rect(x, y, w, h, new Color("#8A8F92"));
            p.Rect(x + (bed.Horizontal ? 0 : 0.05), y + (bed.Horizontal ? 0.05 : 0), w - (bed.Horizontal ? 0 : 0.1), h - (bed.Horizontal ? 0.1 : 0), new Color("#5A4636"));
            for (var i = 0; i < 2; i++)
            {
                var r = WallBeds.Pick(bed.X, bed.Y, i);
                var leaf = r < 0.22f ? BedFlowers[(int)(r * 40) % BedFlowers.Length] : Pen.Dark(BedLeaves[(int)(r * 20) % BedLeaves.Length], 0.04f);
                var (cx, cy) = bed.Horizontal ? (x + 0.25 + (i * 0.5), y + (h / 2)) : (x + (w / 2), y + 0.25 + (i * 0.5));
                p.Ellipse(cx, cy, 0.25, 0.25, leaf, Pen.Dark(leaf, 0.25f), 0.03);
                p.Ellipse(cx - 0.06, cy - 0.06, 0.1, 0.1, Pen.Light(leaf, 0.25f));
            }
        }
    }

    /// <summary>How many tiles of outside window were drawn, for checks.</summary>
    public int WindowCount { get; private set; }

    /// <summary>
    /// The windows in the outside walls: the same tiles that have windows in 3D, glazed in the style of
    /// the room behind them (frosted, with blinds, or none), so both views match.
    /// </summary>
    private void Windows(Pen p)
    {
        WindowCount = 0;
        var site = _sim.Site;
        var spaces = _world.ViewSpaces.ToList();
        var shift = (int)Math.Round(IsoDraw.FloorShift);
        bool Inside(int x, int y) => World3D.Outside3D.IsBuildingFloor(site, x, y - shift);
        CareSpace? RoomAt(int x, int y) => spaces.Where(s => x >= s.Rect.X && x < s.Rect.Right && y >= s.Rect.Y && y < s.Rect.Bottom).OrderBy(s => s.Rect.Area).FirstOrDefault();
        const double half = 0.13;
        foreach (var (x, y, horizontal) in _world.WallEdges)
        {
            var (inA, inB) = horizontal ? (Inside(x, y - 1), Inside(x, y)) : (Inside(x - 1, y), Inside(x, y));
            if (inA == inB || World3D.Outside3D.WindowSpan(horizontal ? x : y) is not { } span)
            {
                continue;
            }

            var (rx, ry) = horizontal ? (x, inB ? y : y - 1) : (inB ? x : x - 1, y);
            var room = RoomAt(rx, ry);
            var toilet = room is { Kind: CareSpaceKind.Toilets or CareSpaceKind.AccessibleToilet or CareSpaceKind.StaffToilet };
            if (room is not null && (room.IsShaft || (RoomFronts.KeepsSolid(room) && !toilet)))
            {
                continue;
            }

            var style = toilet ? WindowStyle.Frosted : room is null ? WindowStyle.Standard : DecorArt.LookOf(_sim, room).Windows;
            if (style == WindowStyle.Solid)
            {
                continue;
            }

            WindowCount++;
            var glass = style == WindowStyle.Frosted ? FrostedGlass : Glass;
            var (a0, a1) = span;
            if (horizontal)
            {
                p.Rect(x + a0, y - half, a1 - a0, 2 * half, glass);
                p.Line(x + a0, y - half, x + a1, y - half, WallEdge, 0.03);
                p.Line(x + a0, y + half, x + a1, y + half, WallEdge, 0.03);
                if (style == WindowStyle.Blinds)
                {
                    for (var k = 1; k < 6; k++)
                    {
                        p.Line(x + a0 + ((a1 - a0) * k / 6), y - half, x + a0 + ((a1 - a0) * k / 6), y + half, BlindSlats, 0.02);
                    }
                }
            }
            else
            {
                p.Rect(x - half, y + a0, 2 * half, a1 - a0, glass);
                p.Line(x - half, y + a0, x - half, y + a1, WallEdge, 0.03);
                p.Line(x + half, y + a0, x + half, y + a1, WallEdge, 0.03);
                if (style == WindowStyle.Blinds)
                {
                    for (var k = 1; k < 6; k++)
                    {
                        p.Line(x - half, y + a0 + ((a1 - a0) * k / 6), x + half, y + a0 + ((a1 - a0) * k / 6), BlindSlats, 0.02);
                    }
                }
            }
        }
    }

    /// <summary>The colour a doorway is marked in: its room's department colour, or a plain grey.</summary>
    public static Color DoorColour(DoorRun door) => door.Room is { } room ? RoomSigns.Colour(room) : new Color("#90A4AE");

    /// <summary>The strip of floor in a doorway, under the wall line.</summary>
    public static void Threshold(Pen p, DoorRun door)
    {
        var run = door.Run;
        var w = run.Shell ? WallPlan.ShellThickness : WallPlan.InnerThickness;
        if (door.Entrance is not null)
        {
            // A dark mat well under the glass doors.
            Along(p, run, 0, -w / 2, run.Length, w, new Color("#39434E", 0.55f));
            return;
        }

        if (door.Room is { } room && RoomSigns.OpenGap(room))
        {
            return;
        }

        var colour = DoorColour(door);
        Along(p, run, 0, -w / 2, run.Length, w, Pen.Light(colour, 0.55f));
        Along(p, run, 0, -0.06, run.Length, 0.12, colour);
    }

    /// <summary>A rectangle given along and across a run: <paramref name="a"/> tiles from its start, <paramref name="c"/> tiles off the wall line.</summary>
    private static void Along(Pen p, WallRun run, double a, double c, double length, double width, Color colour)
    {
        if (run.Horizontal)
        {
            p.Rect(run.X + a, run.Y + c, length, width, colour);
        }
        else
        {
            p.Rect(run.X + c, run.Y + a, width, length, colour);
        }
    }

    private static void Jambs(Pen p, DoorRun door)
    {
        var run = door.Run;
        var w = (run.Shell ? WallPlan.ShellThickness : WallPlan.InnerThickness) + (2 * EdgeWidth);
        if (door.Room is { } room && RoomSigns.OpenGap(room) && door.Entrance is null)
        {
            return;
        }

        Along(p, run, -0.06, -w / 2, 0.12, w, WallEdge);
        Along(p, run, run.Length - 0.06, -w / 2, 0.12, w, WallEdge);
        if (door.Entrance is not null)
        {
            // Glass sliding doors, standing part open.
            var len = (double)run.Length;
            Along(p, run, 0, -0.09, len * 0.24, 0.18, Glass);
            Along(p, run, len * 0.76, -0.09, len * 0.24, 0.18, Glass);
            Along(p, run, len * 0.2, 0.06, len * 0.2, 0.14, new Color(Glass, 0.8f));
            Along(p, run, len * 0.6, 0.06, len * 0.2, 0.14, new Color(Glass, 0.8f));
        }
        else if (door.Room is { Kind: CareSpaceKind.Lift })
        {
            // A lift's steel landing doors.
            Along(p, run, 0.06, -0.08, run.Length - 0.12, 0.16, new Color("#AEB8C2"));
            Along(p, run, (run.Length / 2.0) - 0.02, -0.08, 0.04, 0.16, new Color("#5D6B79"));
        }
    }

    /// <summary>
    /// The glass canopy over a way in, with its sign along the outer edge: the hospital's name in blue
    /// over the main entrance, Accident and Emergency in red where the ambulances come.
    /// </summary>
    private void Canopy(Pen p, DoorRun door)
    {
        var entrance = door.Entrance!;
        var run = door.Run;
        (int X, int Y) outward = entrance.Side switch { WallSide.North => (0, -1), WallSide.South => (0, 1), WallSide.West => (-1, 0), _ => (1, 0) };
        var (mx, my) = door.Middle;
        var angle = FurnitureKit.FrontAngle(outward);
        var len = run.Length + 2.0;
        var y0 = WallPlan.ShellThickness / 2;

        // Is the frame upside down on screen? Then the two lines of the sign swap, so the name stays on top.
        var onScreen = Mathf.Wrap(angle + (IsoDraw.Rotation * Math.PI / 2), -Math.PI, Math.PI);
        var flipped = Math.Abs(onScreen) > (Math.PI / 2) + 0.01;

        p.Push(mx, my, angle);
        p.Shadow(c => p.Round(-len / 2, y0, len, 3.6, 0.2, c), 0.2, 0.3, 0.6f);
        p.Round(-len / 2, y0, len, 2.5, 0.1, Pen.A("#CFEAF7", 0.38f), new Color(WallEdge, 0.8f), 0.06);
        for (var i = 1; i < 5; i++)
        {
            p.Line((-len / 2) + (len * i / 5), y0, (-len / 2) + (len * i / 5), y0 + 2.5, new Color(WallEdge, 0.45f), 0.04);
        }

        var board = len + 0.6;
        var mid = y0 + 3.05;

        // The solid piers that carry the sign, at each end of it.
        foreach (var px in new[] { (-board / 2) - 0.3, (board / 2) - 0.25 })
        {
            p.Round(px, y0 + 2.2, 0.55, 1.7, 0.05, new Color("#F3F4F1"), TopOutline, 0.05);
        }

        if (entrance.IsAmbulanceEntrance)
        {
            const string text = "Accident & Emergency";
            p.Round(-board / 2, y0 + 2.3, board, 1.5, 0.25, new Color("#C62828"), new Color("#8E1B1B"), 0.05);
            p.Text(text, 0, mid, Fit(text, 18, board - 0.6), Colors.White);
            SignTexts.Add(text);
        }
        else
        {
            var name = HospitalName;
            p.Round(-board / 2, y0 + 2.3, board, 1.5, 0.25, new Color("#1F5FBF"), new Color("#143F80"), 0.05);
            p.Text(name, 0, mid + (flipped ? 0.3 : -0.24), Fit(name, 19, board - 0.6), Colors.White);
            p.Text("MAIN ENTRANCE", 0, mid + (flipped ? -0.36 : 0.38), Fit("MAIN ENTRANCE", 11, board - 0.6), new Color(1, 1, 1, 0.85f), spacing: 1);
            SignTexts.Add(name);
            SignTexts.Add("MAIN ENTRANCE");
        }

        p.Pop();
    }

    /// <summary>The biggest text size up to <paramref name="size"/> that fits in <paramref name="tiles"/>.</summary>
    private static int Fit(string text, int size, double tiles)
    {
        while (size > 7 && Pen.TextWidth(text, size) > tiles * Pen.T)
        {
            size--;
        }

        return size;
    }

    /// <summary>A room's name on a pill just inside its wall on the side nearest the bottom of the screen.</summary>
    private void Label(Pen p, CareSpace space)
    {
        var r = space.Rect;
        if (Math.Min(r.Width, r.Length) < 3)
        {
            return;
        }

        var (cx, cy) = (r.X + (r.Width / 2.0), r.Y + (r.Length / 2.0));
        var inset = space.IsWard ? 1.6 : 0.95;
        var spots = new[]
        {
            (X: cx, Y: r.Bottom - inset, Room: (double)r.Width), (X: cx, Y: r.Y + inset, Room: r.Width),
            (X: r.Right - inset, Y: cy, Room: r.Length), (X: r.X + inset, Y: cy, Room: r.Length),
        };
        var spot = spots.MaxBy(s => IsoDraw.ToScreen(s.X, s.Y).Y);
        var text = space.Name.ToUpperInvariant();
        var size = 14;
        while (size > 9 && Pen.TextWidth(text, size) + 14 > (spot.Room - 0.5) * Pen.T)
        {
            size--;
        }

        var colour = DepartmentRenderer.WayfindingColour(space) ?? new Color("#607D8B");
        p.Pill(text, spot.X, spot.Y, size, new Color(1, 1, 1, 0.84f), new Color(colour, 0.9f), Pen.Dark(colour, 0.45f));
        LabelCount++;

        // A ward with norovirus says so under its name, in yellow (red once it is closed).
        if (space.IsWard && _world.Simulation is { } sim && OutbreakSigns.LabelNote(sim, space) is { } note)
        {
            var closed = sim.IsWardClosed(space.Id);
            var (dx, dy) = (cx - spot.X, cy - spot.Y);
            var len = Math.Max(0.001, Math.Sqrt((dx * dx) + (dy * dy)));
            p.Pill(note, spot.X + (dx / len * 1.3), spot.Y + (dy / len * 1.3), Math.Max(9, size - 2),
                closed ? OutbreakSigns.Red : OutbreakSigns.Yellow, Pen.Dark(closed ? OutbreakSigns.Red : OutbreakSigns.Yellow, 0.35f), closed ? Colors.White : OutbreakSigns.Ink);
            NoteCount++;
        }
    }
}

/// <summary>
/// The doors themselves: each leaf swings into its room as someone comes up to it and closes behind
/// them, with the dashed arc of its swing on the floor. Redrawn every frame.
/// </summary>
public partial class DoorsLayer : Node2D
{
    /// <summary>The widest doorway that still gets door leaves, in tiles.</summary>
    public const int MaxDoorTiles = 4;

    private WorldLayer _world = null!;

    public WallPlan Plan { get; set; } = new();

    /// <summary>How many door leaves were drawn last frame.</summary>
    public int LeafCount { get; private set; }

    public void Initialise(WorldLayer world) => _world = world;

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null)
        {
            return;
        }

        var p = new Pen(this, false);
        LeafCount = 0;
        foreach (var door in Plan.Doors)
        {
            if (door.Sliding)
            {
                SlidingDoors(p, door);
                continue;
            }

            if (door.Room is not { } room || door.Entrance is not null || RoomSigns.OpenGap(room))
            {
                continue;
            }

            var kind = RoomSigns.KindOf(room);
            if (kind == RoomSigns.DoorKind.None)
            {
                continue;
            }

            var run = door.Run;
            var r = room.Rect;
            var into = run.Horizontal ? (run.Y == r.Y ? 1 : -1) : (run.X == r.X ? 1 : -1);
            var (mx, my) = door.Middle;
            var open = _world.DoorOpenness(room, mx, my);
            if (run.Length > MaxDoorTiles)
            {
                // A wide opening (a counter front, an open bay) has no door across it.
                continue;
            }

            var leaves = (kind == RoomSigns.DoorKind.Double && run.Length >= 2) || run.Length > 2 ? 2 : 1;
            var length = (double)run.Length / leaves;
            var style = DecorArt.LookOf(_world.Simulation, room).Door;
            var (face, edge, _) = DecorArt.DoorColours(room, style);
            Swing(p, run, run.X, run.Y, 1, into, length, open, face, edge, style);
            if (leaves == 2)
            {
                Swing(p, run, run.Horizontal ? run.X + run.Length : run.X, run.Horizontal ? run.Y : run.Y + run.Length, -1, into, length, open, face, edge, style);
            }
        }
    }

    private static readonly Color SlideGlass = new("#9FD3EA");
    private static readonly Color SlideFrame = new("#6E7B85");
    private readonly Dictionary<(int, int), (float Open, double At)> _slides = new();

    /// <summary>
    /// The automatic doors between a theatre and its anaesthetic room: two glass panels in steel frames
    /// that part from the middle into the wall as someone (or a trolley) comes up to them.
    /// </summary>
    private void SlidingDoors(Pen p, DoorRun door)
    {
        var run = door.Run;
        var (mx, my) = door.Middle;
        static bool Near(Simulation.Agents.Agent a, double x, double y) => Math.Abs(a.X - x) < 1.8 && Math.Abs(a.Y - y) < 1.8;
        var sim = _world.Simulation;
        var near = sim.Patients.Any(a => Near(a, mx, my)) || sim.Staff.Any(a => Near(a, mx, my));
        var now = Time.GetTicksMsec() / 1000.0;
        var (open, at) = _slides.GetValueOrDefault((run.X, run.Y), (0f, now));
        var step = (float)Math.Clamp((now - at) * 2.5, 0, 1);
        open = Math.Clamp(open + (near ? step : -step), 0, 1);
        _slides[(run.X, run.Y)] = (open, now);

        var half = run.Length / 2.0;
        var shift = half * 0.92 * open;
        foreach (var dir in new[] { -1, 1 })
        {
            // Each panel sits in its half of the doorway and slides outwards into the wall.
            var from = half + (dir < 0 ? -half : 0) + (dir * shift);
            var (ax, ay) = run.Horizontal ? (run.X + from + 0.04, (double)run.Y) : (run.X, run.Y + from + 0.04);
            var (bx, by) = run.Horizontal ? (ax + half - 0.08, ay) : (ax, ay + half - 0.08);
            p.Line(ax, ay, bx, by, SlideFrame, 0.2);
            p.Line(ax, ay, bx, by, SlideGlass, 0.11);
        }

        // The sensor box over the middle of the doorway.
        p.Rect(mx - 0.12, my - 0.12, 0.24, 0.24, new Color("#37474F"));
        LeafCount++;
    }

    /// <summary>One leaf hinged at (hx, hy), closed along the wall in direction <paramref name="along"/>, swinging into the room.</summary>
    private void Swing(Pen p, WallRun run, double hx, double hy, int along, int into, double length, float open, Color face, Color edge, DoorStyle style)
    {
        var closed = run.Horizontal ? (along > 0 ? 0 : Math.PI) : (along > 0 ? Math.PI / 2 : -Math.PI / 2);
        var turn = (run.Horizontal ? 1 : -1) * along * into;
        var a = closed + (turn * 1.4 * open);
        if (open > 0.02f)
        {
            p.Arc(hx, hy, length, Math.Min(closed, a), Math.Max(closed, a), new Color("#22303C", 0.25f), 1.0 / Pen.T, dashed: true);
        }

        var (ex, ey) = (hx + (Math.Cos(a) * length), hy + (Math.Sin(a) * length));
        p.Line(hx, hy, ex, ey, Pen.Outline(edge), 0.17);
        p.Line(hx + (Math.Cos(a) * 0.03), hy + (Math.Sin(a) * 0.03), hx + (Math.Cos(a) * (length - 0.03)), hy + (Math.Sin(a) * (length - 0.03)), face, 0.11);
        if (style == DoorStyle.Glazed)
        {
            // A glass leaf: the pane runs down the middle of its aluminium frame.
            p.Line(hx + (Math.Cos(a) * 0.1), hy + (Math.Sin(a) * 0.1), hx + (Math.Cos(a) * (length - 0.1)), hy + (Math.Sin(a) * (length - 0.1)), SlideGlass, 0.05);
        }
        else if (style == DoorStyle.Hygienic)
        {
            p.Circle(hx + (Math.Cos(a) * length * 0.5), hy + (Math.Sin(a) * length * 0.5), 0.05, SlideGlass);
        }
        p.Circle(hx, hy, 0.07, WallsLayer.WallEdge);
        LeafCount++;
    }
}
