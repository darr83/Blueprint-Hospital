using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintHospital.Hospital;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.World;
using Godot;

namespace BlueprintHospital.World3D;

/// <summary>
/// Walls and doorways of the floor in view. Wall runs are merged into one mesh; each named room's
/// doorway has a frame and door leaves that swing open as people come near.
/// </summary>
public partial class Walls3D : Node3D
{
    /// <summary>Dark slate wall tops, so every room is outlined clearly from above.</summary>
    public static readonly Color WallTop = new("#4E5D6A");
    public static readonly Color WallFace = new("#F1F3F5");
    public static readonly Color Skirting = new("#3E4A54");
    public static readonly Color FrameFace = new("#55626D");
    public static readonly Color FrameTop = new("#C7D2DB");
    private static readonly Color LeafFace = new("#D8B88A");
    private static readonly Color LeafEdge = new("#A9844F");
    private static readonly Color Glass = new("#9FC7DA", 0.8f);
    private static readonly Color KickPlate = new("#C9D1D7");
    private static readonly Color Handle = new("#4B5660");

    /// <summary>Brushed stainless steel for lift doors, and the darker steel surround they slide in.</summary>
    private static readonly Color LiftSteel = new("#C2CCD4");
    private static readonly Color LiftSteelLight = new("#DCE3E9");
    private static readonly Color LiftSurround = new("#6F7C87");

    private View3D _view = null!;
    private readonly List<(CareSpace Space, double Mx, double My, Node3D[] Hinges, float[] Closed)> _doors = new();
    private readonly List<Sliding> _sliding = new();

    /// <summary>
    /// A pair of sliding doors: a lift's steel landing doors (with the call button beside them) or the
    /// glass front doors at an entrance. They part as people come near and close again behind them.
    /// </summary>
    private sealed class Sliding
    {
        public required Node3D[] Panels { get; init; }
        public required Vector3[] Closed { get; init; }
        public required Vector3 Along { get; init; }
        public required float Travel { get; init; }
        public required double Mx { get; init; }
        public required double My { get; init; }
        public required float Reach { get; init; }

        /// <summary>How far either side of the middle along the doorway still counts as near (defaults to <see cref="Reach"/>).</summary>
        public float? Span { get; init; }

        /// <summary>Whether the doorway runs along x (so "across" it is y).</summary>
        public bool Horizontal { get; init; }
        public Node3D? Button { get; init; }
        public Simulation.World.GridRect? Inside { get; init; }
        public float Open { get; set; }
    }

    /// <summary>Full wall height.</summary>
    public static float FullHeight => Kit3D.H(WorldLayer.WallHeight);

    /// <summary>Walls cut down to a low skirting height, so every room can be seen into (X).</summary>
    public bool Cutaway { get; set; }

    private float Height => Cutaway ? Kit3D.H(12) : FullHeight;

    public void Initialise(View3D view) => _view = view;

    private static readonly Color Pane = new("#BFE3F2", 0.38f);

    /// <summary>One tile of glass front: a low wall, frame rails, and a pane up to a header (the wall posts between tiles are the mullions).</summary>
    private static void GlassFront(MeshBatch walls, MeshBatch panes, int x, int y, bool horizontal, float t, float h)
    {
        var (gx, gy, gw, gl) = horizontal ? ((double)x, y - (t / 2.0), 1.0, (double)t) : (x - (t / 2.0), (double)y, (double)t, 1.0);
        var sill = h * 0.3f;
        walls.Block(gx, gy, gw, gl, sill, WallFace);
        walls.Block(gx, gy, gw, gl, h * 0.12f, WallFace, h * 0.88f);
        walls.Block(gx - (horizontal ? 0 : 0.01), gy - (horizontal ? 0.01 : 0), gw + (horizontal ? 0 : 0.02), gl + (horizontal ? 0.02 : 0), h * 0.025f, FrameFace, sill);
        walls.Block(gx - (horizontal ? 0 : 0.01), gy - (horizontal ? 0.01 : 0), gw + (horizontal ? 0 : 0.02), gl + (horizontal ? 0.02 : 0), h * 0.02f, FrameFace, h * 0.86f);
        panes.Block(gx + (horizontal ? 0 : t * 0.4), gy + (horizontal ? t * 0.4 : 0), horizontal ? 1 : t * 0.2, horizontal ? t * 0.2 : 1, h * 0.58f, Pane, sill);
    }

    public void Rebuild()
    {
        foreach (var child in GetChildren())
        {
            child.QueueFree();
        }

        _doors.Clear();
        _sliding.Clear();
        var world = _view.World;
        var h = Height;
        const float t = (float)WorldLayer.WallThickness;
        var skirt = Kit3D.H(7);

        var walls = new MeshBatch { Kind = SurfaceKind.Paint };
        var points = new HashSet<(int X, int Y)>();

        // Room fronts: a panel in the department's colour either side of each door, glass along the rest
        // (low walls in the cutaway keep plain fronts).
        var fronts = Cutaway ? new RoomFronts.Fronts() : RoomFronts.Of(_view.Simulation, world.ViewSpaces);
        var panes = new MeshBatch { Kind = SurfaceKind.Glaze };
        foreach (var (x, y, horizontal) in world.WallEdges)
        {
            if (fronts.Glass.ContainsKey((x, y, horizontal)))
            {
                GlassFront(walls, panes, x, y, horizontal, t, h);
                points.Add((x, y));
                points.Add(horizontal ? (x + 1, y) : (x, y + 1));
                continue;
            }

            if (fronts.Panels.TryGetValue((x, y, horizontal), out var panel))
            {
                // A thin coloured facing on the corridor side, above the skirting.
                var off = (t / 2) + 0.012;
                var centre = horizontal
                    ? new Vector3(x + 0.5f, skirt + ((h - skirt) / 2), (float)(y + (panel.OutY * off)))
                    : new Vector3((float)(x + (panel.OutX * off)), skirt + ((h - skirt) / 2), y + 0.5f);
                walls.Box(centre, horizontal ? new Vector3(1.0f, h - skirt, 0.02f) : new Vector3(0.02f, h - skirt, 1.0f), panel.Colour);
            }

            if (horizontal)
            {
                walls.Block(x, y - (t / 2), 1, t, h, WallFace);
                walls.Block(x, y - (t / 2) - 0.012, 1, t + 0.024, skirt, Skirting);
                points.Add((x, y));
                points.Add((x + 1, y));
            }
            else
            {
                walls.Block(x - (t / 2), y, t, 1, h, WallFace);
                walls.Block(x - (t / 2) - 0.012, y, t + 0.024, 1, skirt, Skirting);
                points.Add((x, y));
                points.Add((x, y + 1));
            }
        }

        // A post at every point a wall reaches closes corners and ends; posts beside doorways are frame trim,
        // except where a doorway is a plain gap (a waiting room's), whose wall ends stay plain wall.
        var gaps = _view.Simulation.Spaces
            .Where(s => IsoDraw.OnViewFloor(s.Rect.Y) && RoomSigns.OpenGap(s))
            .SelectMany(s => s.Doors.Where(d => !_view.Simulation.IsEntranceDoor(s, d)).SelectMany(d => RoomSigns.DoorwayEdges(s.Rect, d)))
            .ToHashSet();
        var doorPoints = new HashSet<(int X, int Y)>();
        foreach (var (x, y, horizontal) in world.DoorEdges.Where(e => !gaps.Contains(e)))
        {
            doorPoints.Add((x, y));
            doorPoints.Add(horizontal ? (x + 1, y) : (x, y + 1));
        }

        foreach (var (x, y) in points)
        {
            var frame = doorPoints.Contains((x, y));
            walls.Block(x - (t / 2) - (frame ? 0.02 : 0), y - (t / 2) - (frame ? 0.02 : 0), t + (frame ? 0.04 : 0), t + (frame ? 0.04 : 0), h, frame ? FrameFace : WallFace);
        }

        // The tops of the walls, a shade lighter, so runs read clearly from above.
        foreach (var (x, y, horizontal) in world.WallEdges)
        {
            if (horizontal)
            {
                walls.Floor(x - (t / 2), y - (t / 2), 1 + t, t, h + 0.002f, WallTop);
            }
            else
            {
                walls.Floor(x - (t / 2), y - (t / 2), t, 1 + t, h + 0.002f, WallTop);
            }
        }

        // Lifts and stairwells are roofed over at wall height (or the cut-down height in the cutaway).
        foreach (var space in _view.Simulation.Spaces.Where(s => IsoDraw.OnViewFloor(s.Rect.Y) && RoomSigns.Roofed(s)))
        {
            AddRoof(walls, space.Rect, h);
        }

        walls.AddTo(this);
        if (panes.AddTo(this, alpha: true, shadow: false) is { } glass)
        {
            glass.Name = "Windows";
        }

        if (Cutaway)
        {
            return;
        }

        foreach (var space in _view.Simulation.Spaces.Where(s => IsoDraw.OnViewFloor(s.Rect.Y) && RoomSigns.Named(s)))
        {
            AddDoorway(space);
        }

        // The automatic doors between each theatre and its anaesthetic room.
        foreach (var space in _view.Simulation.Spaces.Where(s => IsoDraw.OnViewFloor(s.Rect.Y) && s.Kind == CareSpaceKind.AnaestheticRoom))
        {
            foreach (var link in space.LinkDoors)
            {
                AddLinkDoors(space, link);
            }
        }

        if (IsoDraw.ViewFloor == 0)
        {
            foreach (var entrance in _view.Simulation.Site.Buildings.SelectMany(b => b.Entrances))
            {
                AddEntrance(entrance);
            }
        }
    }

    private static readonly Color RoofFace = new("#CDD5DC");
    private static readonly Color RoofTrim = new("#B8C2CB");
    private static readonly Color HatchFace = new("#E2E7EC");

    /// <summary>
    /// A flat roof over a lift or stairwell, a touch under the wall tops so they frame it, with a small
    /// raised access hatch in the middle when the room is big enough to take one.
    /// </summary>
    private static void AddRoof(MeshBatch m, Simulation.World.GridRect r, float h)
    {
        m.Block(r.X, r.Y, r.Width, r.Length, 0.02f, RoofFace, h - 0.03f);
        if (r.Width >= 2 && r.Length >= 2)
        {
            var (cx, cy) = (r.X + (r.Width / 2.0), r.Y + (r.Length / 2.0));
            m.Block(cx - 0.42, cy - 0.42, 0.84, 0.84, 0.05f, RoofTrim, h - 0.01f);
            m.Block(cx - 0.36, cy - 0.36, 0.72, 0.72, 0.07f, HatchFace, h - 0.01f);
        }
    }

    /// <summary>Swings each door open or shut, following whoever is near it, and slides the lift and entrance doors.</summary>
    public void Animate(double delta = 1.0 / 60)
    {
        foreach (var (space, mx, my, hinges, rest) in _doors)
        {
            var open = _view.World.DoorOpenness(space, mx, my) * (float)(Math.PI * 0.45);
            for (var i = 0; i < hinges.Length; i++)
            {
                hinges[i].Rotation = new Vector3(0, rest[i] + (open * (float)hinges[i].GetMeta("swing", 1f)), 0);
            }
        }

        if (_sliding.Count == 0)
        {
            return;
        }

        var sim = _view.Simulation;
        var people = sim.Patients.Cast<Simulation.Agents.Agent>().Concat(sim.Staff.Where(m => m.IsInBuilding)).Concat(sim.Outpatients)
            .Select(a => _view.World.Interpolated(a))
            .ToList();
        var step = sim.Clock.IsPaused ? 0f : (float)Math.Min(1, delta * 2.2);
        foreach (var door in _sliding)
        {
            var (alongR, acrossR) = (door.Span ?? door.Reach, door.Reach);
            var near = people.Any(p => (Math.Abs((door.Horizontal ? p.X : p.Y) - (door.Horizontal ? door.Mx : door.My)) < alongR
                                        && Math.Abs((door.Horizontal ? p.Y : p.X) - (door.Horizontal ? door.My : door.Mx)) < acrossR)
                || (door.Inside is { } r && p.X >= r.X && p.X < r.Right && p.Y >= r.Y && p.Y < r.Bottom));
            door.Open = Math.Clamp(door.Open + (near ? step : -step), 0, 1);
            var u = door.Open * door.Open * (3 - (2 * door.Open));
            for (var i = 0; i < door.Panels.Length; i++)
            {
                door.Panels[i].Position = door.Closed[i] + (door.Along * (i == 0 ? -1 : 1) * door.Travel * u);
            }

            if (door.Button is { } button)
            {
                // The call button lights while someone is waiting and the doors are still opening.
                button.Visible = near && door.Open < 0.98f;
            }
        }
    }

    /// <summary>
    /// The glass sliding doors at a building entrance, in a steel frame with a header over them, on the
    /// ground floor only (and only while the entrance is open, not built over).
    /// </summary>
    private void AddEntrance(Simulation.World.Entrance entrance)
    {
        var horizontal = entrance.Side is WallSide.North or WallSide.South;
        var line = entrance.Side switch
        {
            WallSide.North => entrance.Tile.Y,
            WallSide.South => entrance.Tile.Y + 1,
            WallSide.West => entrance.Tile.X,
            _ => entrance.Tile.X + 1,
        };
        var start = horizontal ? entrance.Tile.X : entrance.Tile.Y;
        var firstEdge = horizontal ? (start, line, true) : (line, start, false);
        if (!_view.World.DoorEdges.Contains(firstEdge))
        {
            return;
        }

        var width = entrance.WidthTiles;
        var doorH = Kit3D.H(RoomSigns.DoorHeight);
        var wallH = FullHeight;
        var steel = new Color("#7F8C96");
        var frame = new MeshBatch { Kind = SurfaceKind.Laminate };
        void Along(double s0, double len, double thick, float from, float to, Color colour)
        {
            if (horizontal)
            {
                frame.Block(s0, line - (thick / 2), len, thick, to - from, colour, from);
            }
            else
            {
                frame.Block(line - (thick / 2), s0, thick, len, to - from, colour, from);
            }
        }

        const double post = 0.12;
        Along(start, post, 0.34, 0, doorH, steel);
        Along(start + width - post, post, 0.34, 0, doorH, steel);
        Along(start, width, 0.34, doorH, doorH + Kit3D.H(3), steel);
        Along(start, width, WorldLayer.WallThickness, doorH + Kit3D.H(3), wallH, WallFace);
        // The sensor box over the middle.
        Along(start + (width / 2) - 0.2, 0.4, 0.4, doorH - Kit3D.H(2), doorH, new Color("#37474F"));
        frame.AddTo(this);

        var unit = horizontal ? new Vector3(1, 0, 0) : new Vector3(0, 0, 1);
        var leaf = (float)((width - (post * 2)) / 2);
        var panels = new Node3D[2];
        var closed = new Vector3[2];
        for (var i = 0; i < 2; i++)
        {
            var mid = (float)(start + post + (leaf * (i + 0.5f)));
            closed[i] = horizontal ? new Vector3(mid, 0, (float)line) : new Vector3((float)line, 0, mid);
            var node = new Node3D { Name = $"Entrance{i}", Position = closed[i], Rotation = new Vector3(0, horizontal ? 0 : Mathf.Pi / 2, 0) };
            AddChild(node);
            var b = new MeshBatch();
            // A steel frame round the glass, with a push bar across it.
            var rail = new Color("#6E7B85");
            b.Box(new Vector3(0, 0.04f, 0), new Vector3(leaf, 0.08f, 0.07f), rail);
            b.Box(new Vector3(0, doorH - 0.04f, 0), new Vector3(leaf, 0.08f, 0.07f), rail);
            b.Box(new Vector3(-(leaf / 2) + 0.03f, doorH / 2, 0), new Vector3(0.06f, doorH, 0.07f), rail);
            b.Box(new Vector3((leaf / 2) - 0.03f, doorH / 2, 0), new Vector3(0.06f, doorH, 0.07f), rail);
            b.Box(new Vector3(0, doorH * 0.5f, 0), new Vector3(leaf - 0.1f, 0.04f, 0.08f), rail);
            b.AddTo(node);
            Kit3D.Box(node, new Vector3(0, doorH / 2, 0), new Vector3(leaf - 0.1f, doorH - 0.12f, 0.03f), new Color("#9FD3EA", 0.55f), Finish.Gloss, shadow: false);
            panels[i] = node;
        }

        var middle = start + (width / 2.0);
        var (mx, my) = horizontal ? (middle, (double)line) : ((double)line, middle);
        _sliding.Add(new Sliding { Panels = panels, Closed = closed, Along = unit, Travel = leaf * 0.92f, Mx = mx, My = my, Reach = 1.6f, Span = (float)(width / 2.0) + 0.3f, Horizontal = horizontal });
    }

    /// <summary>
    /// Automatic doors through the wall between a theatre and its anaesthetic room: a steel frame with a
    /// sensor over it and two glass panels with steel edges that part from the middle as a trolley comes up.
    /// </summary>
    private void AddLinkDoors(CareSpace room, Doorway d)
    {
        var r = room.Rect;
        var (a, horizontal) = d.Side switch
        {
            WallSide.North => ((X: (double)r.X + d.Offset, Y: (double)r.Y), true),
            WallSide.South => ((r.X + d.Offset, r.Bottom), true),
            WallSide.West => ((r.X, r.Y + d.Offset), false),
            _ => ((r.Right, r.Y + d.Offset), false),
        };
        var start = horizontal ? a.X : a.Y;
        var line = horizontal ? a.Y : a.X;
        var width = (double)d.Width;
        var doorH = Kit3D.H(RoomSigns.DoorHeight);
        var steel = new Color("#7F8C96");
        var frame = new MeshBatch { Kind = SurfaceKind.Laminate };
        void Along(double s0, double len, double thick, float from, float to, Color colour)
        {
            if (horizontal)
            {
                frame.Block(s0, line - (thick / 2), len, thick, to - from, colour, from);
            }
            else
            {
                frame.Block(line - (thick / 2), s0, thick, len, to - from, colour, from);
            }
        }

        const double post = 0.12;
        var wallT = WorldLayer.WallThickness;
        Along(start, post, wallT + 0.06, 0, doorH, steel);
        Along(start + width - post, post, wallT + 0.06, 0, doorH, steel);
        Along(start, width, wallT + 0.06, doorH, doorH + Kit3D.H(2), steel);
        if (Height > doorH + Kit3D.H(2))
        {
            Along(start, width, wallT, doorH + Kit3D.H(2), Height, WallFace);
        }

        // The sensor box over the middle, on both faces.
        Along(start + (width / 2) - 0.18, 0.36, wallT + 0.2, doorH - Kit3D.H(1.6f), doorH, new Color("#37474F"));
        frame.AddTo(this);

        var unit = horizontal ? new Vector3(1, 0, 0) : new Vector3(0, 0, 1);
        var leaf = (float)((width - (post * 2)) / 2);
        var panels = new Node3D[2];
        var closed = new Vector3[2];
        for (var i = 0; i < 2; i++)
        {
            var mid = (float)(start + post + (leaf * (i + 0.5f)));
            closed[i] = horizontal ? new Vector3(mid, 0, (float)line) : new Vector3((float)line, 0, mid);
            var node = new Node3D { Name = $"TheatreDoor{i}", Position = closed[i], Rotation = new Vector3(0, horizontal ? 0 : Mathf.Pi / 2, 0) };
            AddChild(node);
            var b = new MeshBatch();
            var rail = new Color("#6E7B85");
            b.Box(new Vector3(0, 0.05f, 0), new Vector3(leaf, 0.1f, 0.07f), rail);
            b.Box(new Vector3(0, doorH - 0.04f, 0), new Vector3(leaf, 0.08f, 0.07f), rail);
            b.Box(new Vector3(-(leaf / 2) + 0.03f, doorH / 2, 0), new Vector3(0.06f, doorH, 0.07f), rail);
            b.Box(new Vector3((leaf / 2) - 0.03f, doorH / 2, 0), new Vector3(0.06f, doorH, 0.07f), rail);
            // A frosted band at eye level, and a kick plate along the bottom for trolleys.
            b.Box(new Vector3(0, doorH * 0.55f, 0), new Vector3(leaf - 0.1f, doorH * 0.12f, 0.075f), new Color("#E3ECF1"));
            b.Box(new Vector3(0, 0.22f, 0), new Vector3(leaf - 0.1f, 0.25f, 0.075f), KickPlate);
            b.AddTo(node);
            Kit3D.Box(node, new Vector3(0, doorH / 2, 0), new Vector3(leaf - 0.1f, doorH - 0.12f, 0.03f), new Color("#9FD3EA", 0.5f), Finish.Gloss, shadow: false);
            panels[i] = node;
        }

        var middle = start + (width / 2.0);
        var (mx, my) = horizontal ? (middle, line) : (line, middle);
        _sliding.Add(new Sliding { Panels = panels, Closed = closed, Along = unit, Travel = leaf * 0.92f, Mx = mx, My = my, Reach = 1.4f, Span = (float)(width / 2.0) + 0.2f, Horizontal = horizontal });
    }

    /// <summary>A lift's landing doors: two steel panels that part from the middle, with the call button beside them.</summary>
    private void AddLiftDoors(CareSpace lift, double openFrom, double openTo, double line, bool horizontal, (int X, int Y) outward, double mx, double my)
    {
        var doorH = Kit3D.H(RoomSigns.DoorHeight);
        var unit = horizontal ? new Vector3(1, 0, 0) : new Vector3(0, 0, 1);
        var out3 = new Vector3(outward.X, 0, outward.Y);
        var face = (float)(WorldLayer.WallThickness / 2) + 0.04f;
        const double post = 0.14;
        var leaf = (float)((openTo - openFrom - (post * 2)) / 2);
        var panels = new Node3D[2];
        var closed = new Vector3[2];
        for (var i = 0; i < 2; i++)
        {
            var mid = (float)(openFrom + post + (leaf * (i + 0.5f)));
            closed[i] = (horizontal ? new Vector3(mid, 0, (float)line) : new Vector3((float)line, 0, mid)) + (out3 * face);
            var node = new Node3D { Name = $"LiftDoor{i}", Position = closed[i], Rotation = new Vector3(0, horizontal ? 0 : Mathf.Pi / 2, 0) };
            AddChild(node);
            // A brushed steel leaf (a real metal finish, so it catches the light), with fine vertical
            // brushing lines on both faces and a dark rubber strip where the two leaves meet.
            Kit3D.Box(node, new Vector3(0, doorH / 2, 0), new Vector3(leaf, doorH - 0.02f, 0.05f), LiftSteel, Finish.Metal);
            var b = new MeshBatch();
            foreach (var z in new[] { 0.027f, -0.027f })
            {
                for (var k = 1; k < 5; k++)
                {
                    b.Box(new Vector3((leaf * k / 5f) - (leaf / 2), doorH / 2, z), new Vector3(0.012f, doorH * 0.92f, 0.004f), LiftSteelLight);
                }

                b.Box(new Vector3((i == 0 ? 1 : -1) * ((leaf / 2) - 0.012f), doorH / 2, z), new Vector3(0.024f, doorH - 0.04f, 0.006f), new Color("#3D464E"));
            }

            b.AddTo(node);
            panels[i] = node;
        }

        // A floor indicator over the doors: a dark panel with the floor number lit in amber.
        var midS = (float)((openFrom + openTo) / 2);
        var indicator = (horizontal ? new Vector3(midS, 0, (float)line) : new Vector3((float)line, 0, midS)) + (out3 * (face + 0.01f));
        var ib = new MeshBatch();
        ib.Box(indicator + new Vector3(0, doorH + Kit3D.H(3), 0), horizontal ? new Vector3(0.5f, Kit3D.H(4), 0.03f) : new Vector3(0.03f, Kit3D.H(4), 0.5f), new Color("#1F262C"));
        ib.AddTo(this, shadow: false);
        var lit = new MeshBatch();
        lit.Box(indicator + (out3 * 0.02f) + new Vector3(0, doorH + Kit3D.H(3), 0), horizontal ? new Vector3(0.16f, Kit3D.H(2.4f), 0.01f) : new Vector3(0.01f, Kit3D.H(2.4f), 0.16f), new Color("#FFB300"));
        if (lit.AddTo(this, shadow: false) is { } litMesh)
        {
            litMesh.MaterialOverride = Kit3D.VertexColoursUnshadedAlpha;
        }

        // The call button plate on the wall beside the doors, and the button's light.
        var plateS = openTo + 0.28;
        var plate = (horizontal ? new Vector3((float)plateS, 0, (float)line) : new Vector3((float)line, 0, (float)plateS)) + (out3 * (face - 0.01f));
        var pb = new MeshBatch();
        pb.Box(plate + new Vector3(0, doorH * 0.55f, 0), horizontal ? new Vector3(0.16f, 0.32f, 0.03f) : new Vector3(0.03f, 0.32f, 0.16f), new Color("#9AA6B0"));
        pb.Ball(plate + (out3 * 0.02f) + new Vector3(0, doorH * 0.59f, 0), new Vector3(0.07f, 0.07f, 0.07f), new Color("#5A6670"), small: true);
        pb.Ball(plate + (out3 * 0.02f) + new Vector3(0, doorH * 0.51f, 0), new Vector3(0.07f, 0.07f, 0.07f), new Color("#5A6670"), small: true);
        pb.AddTo(this);
        var gb = new MeshBatch();
        gb.Ball(plate + (out3 * 0.03f) + new Vector3(0, doorH * 0.59f, 0), new Vector3(0.09f, 0.09f, 0.09f), new Color("#FFC94D"), small: true);
        gb.Ball(plate + (out3 * 0.03f) + new Vector3(0, doorH * 0.59f, 0), new Vector3(0.24f, 0.24f, 0.24f), new Color("#FFC94D", 0.35f), small: true);
        var glow = gb.AddTo(this, alpha: true, shadow: false)!;
        glow.MaterialOverride = Kit3D.VertexColoursUnshadedAlpha;
        glow.Name = "LiftButton";
        glow.Visible = false;

        _sliding.Add(new Sliding { Panels = panels, Closed = closed, Along = unit, Travel = leaf * 0.95f, Mx = mx, My = my, Reach = 0.9f, Button = glow, Inside = lift.Rect, Horizontal = horizontal });
    }

    /// <summary>A room's doorway: infill either side, frame and lintel, and one or two leaves swinging into the room.</summary>
    private void AddDoorway(CareSpace space)
    {
        if (RoomSigns.OpenGap(space))
        {
            // Just a gap in the wall: no frame, lintel or doors (the front entrance has its own glass doors).
            return;
        }

        var r = space.Rect;
        var d = space.Doors[0];
        var (a, b, o) = d.Side switch
        {
            WallSide.North => ((X: (double)r.X + d.Offset, Y: (double)r.Y), (X: (double)r.X + d.Offset + d.Width, Y: (double)r.Y), (X: 0, Y: -1)),
            WallSide.South => ((r.X + d.Offset, r.Bottom), (r.X + d.Offset + d.Width, r.Bottom), (0, 1)),
            WallSide.West => ((r.X, r.Y + d.Offset), (r.X, r.Y + d.Offset + d.Width), (-1, 0)),
            _ => ((r.Right, r.Y + d.Offset), (r.Right, r.Y + d.Offset + d.Width), (1, 0)),
        };
        var horizontal = o.X == 0;
        var start = horizontal ? Math.Min(a.X, b.X) : Math.Min(a.Y, b.Y);
        var doorTiles = horizontal ? Math.Abs(b.X - a.X) : Math.Abs(b.Y - a.Y);
        var line = horizontal ? a.Y : a.X;
        var wallT = WorldLayer.WallThickness;

        var batch = new MeshBatch();
        void Along(double s, double len, double thick, float from, float to, Color colour)
        {
            if (horizontal)
            {
                batch.Block(s, line - (thick / 2), len, thick, to - from, colour, from);
            }
            else
            {
                batch.Block(line - (thick / 2), s, thick, len, to - from, colour, from);
            }
        }

        // Rooms with no swinging door (cafes, vending points, clinic receptions, lifts) get no infill: the whole doorway stays open.
        var (leaves, leafTiles, spare) = RoomSigns.DoorFill(space, doorTiles);
        var gapStart = start + (spare / 2);
        var wallH = Height;
        var frameH = Kit3D.H(RoomSigns.FrameHeight);
        var doorH = Kit3D.H(RoomSigns.DoorHeight);

        if (spare > 0.01)
        {
            Along(start, spare / 2, wallT, 0, wallH, WallFace);
            Along(gapStart + (leafTiles * leaves), spare / 2, wallT, 0, wallH, WallFace);
        }

        const double post = 0.14;
        var openFrom = leaves == 0 ? start : gapStart;
        var openTo = leaves == 0 ? start + doorTiles : gapStart + (leafTiles * leaves);
        var frame = space.Kind == CareSpaceKind.Lift ? LiftSurround : FrameFace;
        Along(openFrom, post, wallT + 0.04, 0, frameH, frame);
        Along(openTo - post, post, wallT + 0.04, 0, frameH, frame);
        Along(openFrom, openTo - openFrom, wallT + 0.04, doorH, frameH, frame);
        if (wallH > frameH)
        {
            Along(start, doorTiles, wallT, frameH, wallH, WallFace);
        }

        batch.AddTo(this);
        if (space.Kind == CareSpaceKind.Lift)
        {
            var (lmx, lmy) = RoomSigns.DoorMiddle(space);
            AddLiftDoors(space, openFrom, openTo, line, horizontal, o, lmx, lmy);
            return;
        }

        if (leaves == 0)
        {
            return;
        }

        // Leaves hinge at the frame and swing into the room (away from the outward side).
        var unit = horizontal ? new Vector3(1, 0, 0) : new Vector3(0, 0, 1);
        var inward = new Vector3(-o.X, 0, -o.Y);
        var hinges = new Node3D[leaves];
        var rest = new float[leaves];
        for (var i = 0; i < leaves; i++)
        {
            var hingeS = i == 0 ? openFrom + post : openTo - post;
            var dir = i == 0 ? 1f : -1f;
            var width = (float)(leafTiles - post);
            var hingeAt = horizontal ? new Vector3((float)hingeS, 0, (float)line) : new Vector3((float)line, 0, (float)hingeS);
            var hinge = new Node3D { Name = $"Leaf{i}", Position = hingeAt };
            AddChild(hinge);

            // The leaf is built along the hinge's local +x; the hinge turns it to lie along the door line.
            var closed = unit * dir;
            var yaw = Mathf.Atan2(-closed.Z, closed.X);
            var openYaw = Mathf.Atan2(-inward.Z, inward.X);
            var sign = Mathf.Wrap(openYaw - yaw, -Mathf.Pi, Mathf.Pi) > 0 ? 1f : -1f;
            hinge.SetMeta("swing", sign);
            rest[i] = yaw;
            hinge.Rotation = new Vector3(0, yaw, 0);

            var leafH = doorH - Kit3D.H(2);
            var leaf = new MeshBatch { Kind = SurfaceKind.Laminate };
            // Oak-look leaves with lipped edges, a steel kick plate and push plate, and a tall vision panel.
            leaf.Box(new Vector3(width / 2, leafH / 2, 0), new Vector3(width, leafH, 0.07f), LeafFace);
            leaf.Box(new Vector3(width / 2, Kit3D.H(7), 0), new Vector3(width * 0.88f, Kit3D.H(12), 0.08f), KickPlate);
            leaf.Box(new Vector3(width - 0.03f, leafH / 2, 0), new Vector3(0.05f, leafH, 0.075f), LeafEdge);
            leaf.Box(new Vector3(0.03f, leafH / 2, 0), new Vector3(0.05f, leafH, 0.075f), LeafEdge);
            leaf.Box(new Vector3(width * 0.8f, leafH * 0.52f, 0), new Vector3(0.08f, Kit3D.H(9), 0.09f), KickPlate);
            leaf.Box(new Vector3(width * 0.8f, leafH * 0.5f, 0), new Vector3(0.035f, Kit3D.H(7), 0.15f), Handle);
            leaf.Box(new Vector3(width * 0.4f, leafH * 0.6f, 0), new Vector3(width * 0.3f, leafH * 0.52f, 0.078f), LeafEdge.Darkened(0.2f));
            leaf.AddTo(hinge);
            Kit3D.Box(hinge, new Vector3(width * 0.4f, leafH * 0.6f, 0), new Vector3(width * 0.24f, leafH * 0.47f, 0.085f), Glass, Finish.Gloss, shadow: false);
            hinges[i] = hinge;
        }

        var (mx, my) = RoomSigns.DoorMiddle(space);
        _doors.Add((space, mx, my, hinges, rest));
    }
}
