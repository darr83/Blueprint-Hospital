using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintHospital.Simulation.Hospital;
using BlueprintHospital.Simulation.Simulation;
using Godot;

namespace BlueprintHospital.Hospital;

/// <summary>
/// Draws the floor and wall finishes the player chose in the Decorate panel: seven floors and
/// five wall styles, each in a colour. The standard finish is drawn by <see cref="DepartmentRenderer"/>
/// and <see cref="WorldLayer"/> as before. The same drawing makes the swatches in the panel.
/// </summary>
public static class DecorArt
{
    /// <summary>The look being tried out in the Decorate panel before it is paid for, shown in the world.</summary>
    public static (string RoomId, RoomDecor Look)? Preview { get; set; }

    /// <summary>The finish a room shows: the one being tried out, or the one it has.</summary>
    public static RoomDecor LookOf(HospitalSimulation sim, CareSpace space) =>
        Preview is { } p && p.RoomId == space.Id ? p.Look : sim.DecorOf(space);

    private static readonly Color Cream = new("#F2EEE6");
    private static readonly Color Navy = new("#3B4A5A");
    private static readonly Color Oak = new("#C99A6B");
    private static readonly Color PanelOak = new("#B88655");

    // ------------------------------------------------------------------ colours

    /// <summary>The floor colour: the one picked, or the finish's usual colour in this room.</summary>
    public static Color FloorColour(CareSpace space, RoomDecor look)
    {
        if (look.FloorColour is { } hex)
        {
            return new Color(hex);
        }

        var tint = DepartmentRenderer.FloorColourOf(space);
        return look.Floor switch
        {
            FloorFinish.WoodPlanks => Oak,
            FloorFinish.Chequer => Navy,
            FloorFinish.CarpetTiles => tint.Darkened(0.3f),
            FloorFinish.SafetyVinyl => tint.Darkened(0.06f),
            FloorFinish.Parquet => new Color("#C4935F"),
            FloorFinish.Marble => new Color("#EEEDEA"),
            FloorFinish.StuddedRubber => tint.Darkened(0.12f),
            _ => tint,
        };
    }

    /// <summary>The wall colour: the one picked, or the finish's usual colour.</summary>
    public static Color WallColour(RoomDecor look) =>
        look.WallColour is { } hex ? new Color(hex) : look.Walls switch
        {
            WallFinish.WoodPanel => new Color("#F3E9D6"),
            WallFinish.Tiles => new Color("#F4F7F8"),
            WallFinish.Paint => new Color("#EEF3F6"),
            WallFinish.Brick => new Color("#F1EEE9"),
            WallFinish.Wallpaper => new Color("#EEF2EC"),
            WallFinish.Cladding => new Color("#F5F8FA"),
            WallFinish.Mural => new Color("#E7F1F7"),
            _ => new Color("#F1F4F6"),
        };

    /// <summary>The second colour on a wall: the dado, stripe or tile band, in the room's wayfinding colour where it has one.</summary>
    public static Color? WallAccent(CareSpace? space, RoomDecor look)
    {
        var way = space is null ? null : DepartmentRenderer.WayfindingColour(space);
        return look.Walls switch
        {
            WallFinish.TwoTone => way is { } w ? w.Lightened(0.35f) : WallColour(look).Darkened(0.22f),
            WallFinish.Stripe => way ?? new Color("#5C6BC0"),
            WallFinish.Tiles => way,
            WallFinish.WoodPanel => PanelOak,
            WallFinish.Wallpaper => way is { } p ? p.Lightened(0.45f) : new Color("#B9CBBE"),
            WallFinish.Cladding => way,
            WallFinish.Mural => new Color("#7DB46C"),
            _ => null,
        };
    }

    // ------------------------------------------------------------------ floors

    /// <summary>Lays a floor finish over a rectangle of tiles, mapped to the screen by <paramref name="map"/>.</summary>
    public static void DrawFloor(CanvasItem c, double x, double y, double w, double l, FloorFinish finish, Color colour, Func<double, double, Vector2> map, int seed)
    {
        void Quad(double qx, double qy, double qw, double ql, Color col) =>
            c.DrawColoredPolygon(new[] { map(qx, qy), map(qx + qw, qy), map(qx + qw, qy + ql), map(qx, qy + ql) }, col);
        void Line(double x0, double y0, double x1, double y1, Color col, float width = 1f) =>
            c.DrawLine(map(x0, y0), map(x1, y1), col, width, true);

        var rng = new Random(seed);
        Quad(x, y, w, l, colour);
        var (right, bottom) = (x + w, y + l);
        switch (finish)
        {
            case FloorFinish.Standard:
            case FloorFinish.Vinyl:
                // Calm floors: no per-tile chequer (the 3D floor shader lays soft metre tiles). Sheet vinyl
                // keeps a faint welded seam every two metres.
                if (finish == FloorFinish.Vinyl)
                {
                    for (var sx = Math.Ceiling(x / 4) * 4; sx < right; sx += 4)
                    {
                        Line(sx, y, sx, bottom, new Color(colour.Darkened(0.15f), 0.35f));
                    }
                }

                break;

            case FloorFinish.CeramicTiles:
            {
                var grout = colour.Darkened(0.13f);
                for (var tx = x; tx < right; tx++)
                {
                    for (var ty = y; ty < bottom; ty++)
                    {
                        Quad(tx, ty, Math.Min(1, right - tx), Math.Min(1, bottom - ty), colour.Darkened((float)(rng.NextDouble() * 0.03)));
                    }
                }

                for (var tx = x + 1; tx < right; tx++)
                {
                    Line(tx, y, tx, bottom, grout, 1.5f);
                }

                for (var ty = y + 1; ty < bottom; ty++)
                {
                    Line(x, ty, right, ty, grout, 1.5f);
                }

                break;
            }

            case FloorFinish.WoodPlanks:
            {
                var seam = colour.Darkened(0.25f);
                for (var py = 0.0; py < l - 0.001; py += 0.25)
                {
                    var row = (int)Math.Round(py * 4);
                    var px = -(row * 0.37 % 1.6);
                    var depth = Math.Min(0.25, l - py);
                    while (px < w)
                    {
                        var len = 1.2 + (rng.NextDouble() * 0.8);
                        var x0 = Math.Max(0, px);
                        var x1 = Math.Min(w, px + len);
                        Quad(x + x0, y + py, x1 - x0, depth, colour.Darkened((float)(rng.NextDouble() * 0.09) - 0.02f));
                        if (x1 < w)
                        {
                            Line(x + x1, y + py, x + x1, y + py + depth, seam);
                        }

                        px += len;
                    }

                    if (py > 0)
                    {
                        Line(x, y + py, right, y + py, seam);
                    }
                }

                break;
            }

            case FloorFinish.Terrazzo:
            case FloorFinish.SafetyVinyl:
            {
                var terrazzo = finish == FloorFinish.Terrazzo;
                var size = (map(1, 0) - map(0, 0)).Length() / 45f;
                var count = (int)(w * l * (terrazzo ? 9 : 35));
                var flecks = terrazzo
                    // Quiet chips close to the floor's own colour, so the finish reads as stone, not confetti.
                    ? new[] { colour.Darkened(0.16f), colour.Lightened(0.5f), colour.Darkened(0.09f), colour.Lerp(new Color("#C9A27E"), 0.3f) }
                    // Safety vinyl: fine, quiet grit close to the floor's colour, not dark dots.
                    : new[] { colour.Darkened(0.12f), colour.Lightened(0.3f), colour.Darkened(0.07f) };
                // Thousands of flecks in a big room: drawn as small hexagons in one batch, not a
                // separately drawn circle each, so the floor costs little to draw every frame.
                var points = new Vector2[count * 7];
                var colours = new Color[count * 7];
                var indices = new int[count * 18];
                for (var i = 0; i < count; i++)
                {
                    var p = map(x + (rng.NextDouble() * w), y + (rng.NextDouble() * l));
                    var r = (terrazzo ? 0.9f + (float)(rng.NextDouble() * 1.8) : 0.8f + (float)(rng.NextDouble() * 0.7)) * size * (terrazzo ? 1f : 0.6f);
                    var fleck = flecks[rng.Next(flecks.Length)];
                    var at = i * 7;
                    points[at] = p;
                    colours[at] = fleck;
                    for (var k = 0; k < 6; k++)
                    {
                        points[at + 1 + k] = p + (Hexagon[k] * r);
                        colours[at + 1 + k] = fleck;
                        indices[(i * 18) + (k * 3)] = at;
                        indices[(i * 18) + (k * 3) + 1] = at + 1 + k;
                        indices[(i * 18) + (k * 3) + 2] = at + 1 + ((k + 1) % 6);
                    }
                }

                if (count > 0)
                {
                    RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), indices, points, colours);
                }

                if (terrazzo)
                {
                    // Brass strips in a two-metre grid.
                    var strip = new Color(colour.Darkened(0.22f), 0.6f);
                    for (var sx = Math.Ceiling((x + 0.01) / 4) * 4; sx < right; sx += 4)
                    {
                        Line(sx, y, sx, bottom, strip);
                    }

                    for (var sy = Math.Ceiling((y + 0.01) / 4) * 4; sy < bottom; sy += 4)
                    {
                        Line(x, sy, right, sy, strip);
                    }
                }

                break;
            }

            case FloorFinish.CarpetTiles:
            {
                for (var tx = x; tx < right; tx++)
                {
                    for (var ty = y; ty < bottom; ty++)
                    {
                        // A gentle turn between tiles, no pile stripes, so carpet reads calm from above.
                        var turned = ((int)Math.Floor(tx) + (int)Math.Floor(ty)) % 2 == 0;
                        Quad(tx, ty, Math.Min(1, right - tx), Math.Min(1, bottom - ty), turned ? colour : colour.Darkened(0.025f));
                    }
                }

                break;
            }

            case FloorFinish.Parquet:
            {
                // Oak parquet: short blocks in staggered rows, every other block marked as a pair of narrow strips.
                var seam = colour.Darkened(0.28f);
                const double b = 0.25;
                for (var by = Math.Floor(y / b) * b; by < bottom - 0.001; by += b)
                {
                    var row = (int)Math.Round(by / b);
                    for (var bx = (Math.Floor(x / (b * 2)) * b * 2) + (row % 2 * b); bx < right - 0.001; bx += b * 2)
                    {
                        var x0 = Math.Max(x, bx);
                        var x1 = Math.Min(right, bx + (b * 2));
                        var y0 = Math.Max(y, by);
                        var y1 = Math.Min(bottom, by + b);
                        if (x1 <= x0 || y1 <= y0)
                        {
                            continue;
                        }

                        var turned = ((row / 2) + (int)Math.Round(bx / (b * 2))) % 2 == 0;
                        Quad(x0, y0, x1 - x0, y1 - y0, colour.Darkened((float)(rng.NextDouble() * 0.1) - (turned ? 0.04f : 0f)));
                        Line(x0, y0, x0, y1, seam);
                        if (turned)
                        {
                            Line((x0 + x1) / 2, y0, (x0 + x1) / 2, y1, new Color(seam, 0.6f));
                        }
                    }

                    if (by > y)
                    {
                        Line(x, by, right, by, seam);
                    }
                }

                break;
            }

            case FloorFinish.Marble:
            {
                // Big polished slabs with fine joints and soft grey veins.
                var joint = colour.Darkened(0.12f);
                var vein = new Color(colour.Darkened(0.2f), 0.45f);
                for (var tx = Math.Floor(x / 2) * 2; tx < right; tx += 2)
                {
                    for (var ty = Math.Floor(y / 2) * 2; ty < bottom; ty += 2)
                    {
                        var x0 = Math.Max(x, tx);
                        var y0 = Math.Max(y, ty);
                        var x1 = Math.Min(right, tx + 2);
                        var y1 = Math.Min(bottom, ty + 2);
                        Quad(x0, y0, x1 - x0, y1 - y0, colour.Darkened((float)(rng.NextDouble() * 0.04)));
                        for (var v = 0; v < 2; v++)
                        {
                            var (vx, vy) = (x0 + (rng.NextDouble() * (x1 - x0)), y0);
                            var steps = 5;
                            for (var k = 0; k < steps; k++)
                            {
                                var (nx, ny) = (Math.Clamp(vx + ((rng.NextDouble() - 0.4) * 0.6), x0, x1), Math.Min(y1, vy + ((y1 - y0) / steps)));
                                Line(vx, vy, nx, ny, vein, 1f);
                                (vx, vy) = (nx, ny);
                            }
                        }
                    }
                }

                for (var tx = (Math.Floor(x / 2) * 2) + 2; tx < right; tx += 2)
                {
                    Line(tx, y, tx, bottom, joint);
                }

                for (var ty = (Math.Floor(y / 2) * 2) + 2; ty < bottom; ty += 2)
                {
                    Line(x, ty, right, ty, joint);
                }

                break;
            }

            case FloorFinish.StuddedRubber:
            {
                // Hard-wearing rubber with raised round studs on a quarter-metre grid.
                var stud = colour.Lightened(0.12f);
                var shade = colour.Darkened(0.14f);
                var size = (map(1, 0) - map(0, 0)).Length();
                var radius = Math.Max(0.6f, size * 0.035f);
                for (var tx = x + 0.125; tx < right; tx += 0.25)
                {
                    for (var ty = y + 0.125; ty < bottom; ty += 0.25)
                    {
                        var at = map(tx, ty);
                        c.DrawCircle(at + new Vector2(0, radius * 0.35f), radius, shade);
                        c.DrawCircle(at, radius, stud);
                    }
                }

                break;
            }

            case FloorFinish.Chequer:
            {
                var other = colour.Luminance > 0.55f ? Navy : Cream;
                Quad(x, y, w, l, other);
                for (var tx = x; tx < right; tx++)
                {
                    for (var ty = y; ty < bottom; ty++)
                    {
                        if (((int)Math.Floor(tx) + (int)Math.Floor(ty)) % 2 == 0)
                        {
                            Quad(tx, ty, Math.Min(1, right - tx), Math.Min(1, bottom - ty), colour);
                        }
                    }
                }

                break;
            }
        }
    }

    /// <summary>The corners of a hexagon of radius one, for the flecks in terrazzo and safety flooring.</summary>
    private static readonly Vector2[] Hexagon = Enumerable.Range(0, 6).Select(k => Vector2.FromAngle(k * Mathf.Pi / 3)).ToArray();

    /// <summary>A room's floor in the world, in its finish.</summary>
    public static void DrawRoomFloor(CanvasItem c, CareSpace space, RoomDecor look)
    {
        var r = space.Rect;
        DrawFloor(c, r.X, r.Y, r.Width, r.Length, look.Floor, FloorColour(space, look), IsoDraw.ToScreen, (r.X * 73856093) ^ (r.Y * 19349663));
    }

    // ------------------------------------------------------------------ walls

    /// <summary>
    /// Paints one face of a wall: <paramref name="a"/> and <paramref name="b"/> are its two ends on
    /// the floor (left to right on screen) and it rises <paramref name="height"/> pixels.
    /// </summary>
    public static void DrawWallFace(CanvasItem c, Vector2 a, Vector2 b, float height, float shade, WallFinish finish, Color colour, Color? accent, Color skirting, float scale = 1f)
    {
        if (finish == WallFinish.Standard)
        {
            return;
        }

        Vector2 At(float t, float h) => a.Lerp(b, t) + new Vector2(0, -h);
        void Band(float from, float to, Color col) =>
            c.DrawColoredPolygon(new[] { a + new Vector2(0, -from), b + new Vector2(0, -from), b + new Vector2(0, -to), a + new Vector2(0, -to) }, col.Darkened(shade));

        Band(0, height, colour);
        var length = a.DistanceTo(b);
        switch (finish)
        {
            case WallFinish.TwoTone:
            {
                var lower = accent ?? colour.Darkened(0.22f);
                Band(0, height * 0.42f, lower);
                Band(height * 0.42f, height * 0.46f, lower.Lightened(0.4f));
                break;
            }

            case WallFinish.Stripe:
            {
                var stripe = accent ?? colour.Darkened(0.4f);
                Band(height * 0.5f, height * 0.6f, stripe);
                Band(height * 0.63f, height * 0.66f, stripe);
                break;
            }

            case WallFinish.Tiles:
            {
                var grout = colour.Darkened(0.12f).Darkened(shade);
                var row = 9f * scale;
                for (var h = row; h < height - 2; h += row)
                {
                    c.DrawLine(At(0, h), At(1, h), grout, 1f, true);
                }

                var n = Math.Max(1, (int)Math.Round(length / (13f * scale)));
                for (var i = 1; i < n; i++)
                {
                    c.DrawLine(At(i / (float)n, 0), At(i / (float)n, height - 2), grout, 1f, true);
                }

                if (accent is { } band)
                {
                    Band(height * 0.5f, (height * 0.5f) + row, band);
                }

                break;
            }

            case WallFinish.WoodPanel:
            {
                var wood = accent ?? PanelOak;
                var top = height * 0.45f;
                Band(0, top, wood);
                var n = Math.Max(1, (int)Math.Round(length / (9f * scale)));
                for (var i = 1; i < n; i++)
                {
                    c.DrawLine(At(i / (float)n, 0), At(i / (float)n, top), wood.Darkened(0.18f).Darkened(shade), 1f, true);
                }

                Band(top, top + (3 * scale), wood.Darkened(0.25f));
                break;
            }
        }

        if (finish is WallFinish.Brick or WallFinish.Wallpaper or WallFinish.Cladding or WallFinish.Mural)
        {
            DrawMoreWalls(c, a, b, height, shade, finish, colour, accent, scale);
        }

        var s = new Vector2(0, -4f * scale);
        c.DrawColoredPolygon(new[] { a, b, b + s, a + s }, skirting.Darkened(shade));
    }

    /// <summary>The finishes added later: painted brick, wallpaper, hygienic cladding and a nature mural.</summary>
    private static void DrawMoreWalls(CanvasItem c, Vector2 a, Vector2 b, float height, float shade, WallFinish finish, Color colour, Color? accent, float scale)
    {
        Vector2 At(float t, float h) => a.Lerp(b, t) + new Vector2(0, -h);
        void Band(float from, float to, Color col) =>
            c.DrawColoredPolygon(new[] { a + new Vector2(0, -from), b + new Vector2(0, -from), b + new Vector2(0, -to), a + new Vector2(0, -to) }, col.Darkened(shade));
        void Patch(float t0, float t1, float h0, float h1, Color col) =>
            c.DrawColoredPolygon(new[] { At(t0, h0), At(t1, h0), At(t1, h1), At(t0, h1) }, col.Darkened(shade));

        var length = Math.Max(1f, a.DistanceTo(b));
        switch (finish)
        {
            case WallFinish.Brick:
            {
                // Painted blockwork: staggered courses with soft mortar lines, a shade warmer low down.
                var mortar = new Color(colour.Darkened(0.1f), 0.9f).Darkened(shade);
                var course = 4.5f * scale;
                var brick = 11f * scale / length;
                var row = 0;
                for (var h = course; h < height - 1; h += course, row++)
                {
                    c.DrawLine(At(0, h), At(1, h), mortar, 1f, true);
                    var offset = row % 2 == 0 ? 0f : brick / 2;
                    for (var t = offset; t < 1f; t += brick)
                    {
                        if (t > 0.001f)
                        {
                            c.DrawLine(At(t, h - course), At(t, h), mortar, 1f, true);
                        }
                    }
                }

                break;
            }

            case WallFinish.Wallpaper:
            {
                // A calm leaf print above a plain lower band and a slim rail.
                var print = (accent ?? colour.Darkened(0.18f)).Lerp(colour, 0.45f);
                var rail = height * 0.4f;
                Band(0, rail, colour.Darkened(0.06f));
                Band(rail, rail + (2.5f * scale), print.Darkened(0.2f));
                var step = 7f * scale / length;
                var rowH = 7f * scale;
                var n = 0;
                for (var h = rail + (6f * scale); h < height - (3f * scale); h += rowH, n++)
                {
                    for (var t = (n % 2 == 0 ? step / 2 : 0f) + (step / 4); t < 1f - (step / 4); t += step)
                    {
                        var centre = At(t, h);
                        c.DrawColoredPolygon(new[] { centre + new Vector2(0, -2.2f * scale), centre + new Vector2(1.3f * scale, 0), centre + new Vector2(0, 2.2f * scale), centre + new Vector2(-1.3f * scale, 0) }, print.Darkened(shade));
                    }
                }

                break;
            }

            case WallFinish.Cladding:
            {
                // Wipe-clean sheets from floor to ceiling, welded seams every metre and a coloured guard rail.
                var seam = colour.Darkened(0.09f).Darkened(shade);
                var n = Math.Max(1, (int)Math.Round(length / (18f * scale)));
                for (var i = 1; i < n; i++)
                {
                    c.DrawLine(At(i / (float)n, 0), At(i / (float)n, height), seam, 1f, true);
                }

                // A soft sheen down each sheet.
                for (var i = 0; i < n; i++)
                {
                    var t0 = (i + 0.15f) / n;
                    Patch(t0, t0 + (0.12f / n), 6f * scale, height - (4f * scale), new Color(1, 1, 1, 0.22f));
                }

                var guard = accent ?? new Color("#90A4AE");
                Band(height * 0.3f, (height * 0.3f) + (4f * scale), guard);
                Band((height * 0.3f) + (4f * scale), (height * 0.3f) + (5f * scale), guard.Darkened(0.3f));
                break;
            }

            case WallFinish.Mural:
            {
                // A gentle landscape low on the wall: rolling hills, trees and birds under a pale sky.
                var hill = accent ?? new Color("#7DB46C");
                var far = hill.Lightened(0.35f);
                var segments = Math.Max(6, (int)(length / (4f * scale)));
                var pointsFar = new List<Vector2> { At(0, 0) };
                var pointsNear = new List<Vector2> { At(0, 0) };
                for (var i = 0; i <= segments; i++)
                {
                    var t = i / (float)segments;
                    var u = t * length / (40f * scale);
                    pointsFar.Add(At(t, height * (0.5f + (0.08f * Mathf.Sin(u * 5.1f + 1.3f)))));
                    pointsNear.Add(At(t, height * (0.32f + (0.07f * Mathf.Sin(u * 7.3f)))));
                }

                pointsFar.Add(At(1, 0));
                pointsNear.Add(At(1, 0));
                c.DrawColoredPolygon(pointsFar.ToArray(), far.Darkened(shade));
                c.DrawColoredPolygon(pointsNear.ToArray(), hill.Darkened(shade));
                var trees = Math.Max(1, (int)(length / (22f * scale)));
                var rng = new Random(trees * 31);
                for (var i = 0; i < trees; i++)
                {
                    var t = (i + 0.3f + ((float)rng.NextDouble() * 0.4f)) / trees;
                    var foot = height * 0.34f;
                    var trunk = At(t, foot);
                    c.DrawLine(trunk, At(t, foot + (7f * scale)), new Color("#8D6E63").Darkened(shade), 1.5f * scale, true);
                    c.DrawCircle(At(t, foot + (10f * scale)), 4.2f * scale, hill.Darkened(0.25f).Darkened(shade));
                    var bird = At(Math.Clamp(t + 0.08f, 0, 1), height * 0.8f);
                    c.DrawPolyline(new[] { bird + new Vector2(-2 * scale, -1 * scale), bird, bird + new Vector2(2 * scale, -1 * scale) }, new Color("#5D7180").Darkened(shade), 0.8f * scale, true);
                }

                break;
            }
        }
    }

    // ------------------------------------------------------------------ doors and windows

    /// <summary>The colours of a room's door leaves in its chosen style: face, edge lipping and trim.</summary>
    public static (Color Face, Color Edge, Color Trim) DoorColours(CareSpace? space, DoorStyle style)
    {
        var scheme = space is null ? new Color("#1E88E5") : RoomSigns.Colour(space);
        return style switch
        {
            DoorStyle.Painted => (scheme.Lightened(0.08f), scheme.Darkened(0.25f), new Color("#C9D1D7")),
            DoorStyle.Glazed => (new Color("#9AA6B0"), new Color("#6E7B85"), new Color("#C9D1D7")),
            DoorStyle.Fire => (new Color("#A7B1B9"), new Color("#7C8790"), new Color("#5D6872")),
            DoorStyle.Hygienic => (new Color("#EEF2F4"), new Color("#B8C3CB"), new Color("#9DB1C0")),
            DoorStyle.Walnut => (new Color("#7A5136"), new Color("#5A3A26"), new Color("#C9A77A")),
            _ => (new Color("#D8B88A"), new Color("#A9844F"), new Color("#C9D1D7")),
        };
    }

    /// <summary>A door style drawn flat, as a pair of doors in a frame, for the Decorate panel.</summary>
    public static void DrawDoorSwatch(CanvasItem c, Rect2 box, CareSpace? space, DoorStyle style)
    {
        var (face, edge, trim) = DoorColours(space, style);
        c.DrawRect(box, new Color("#EEF2F5"));
        var frame = new Color("#55626D");
        var w = box.Size.X * 0.7f;
        var h = box.Size.Y * 0.74f;
        var x0 = box.Position.X + ((box.Size.X - w) / 2);
        var y0 = box.Position.Y + 4;
        c.DrawRect(new Rect2(x0 - 3, y0 - 3, w + 6, h + 3), frame);
        var leaf = (w - 2) / 2;
        for (var i = 0; i < 2; i++)
        {
            var lx = x0 + (i * (leaf + 2));
            var r = new Rect2(lx, y0, leaf, h);
            c.DrawRect(r, face);
            c.DrawRect(new Rect2(lx, y0, 2, h), edge);
            c.DrawRect(new Rect2(lx + leaf - 2, y0, 2, h), edge);
            var glass = new Color("#A9D2E6");
            switch (style)
            {
                case DoorStyle.Glazed:
                    c.DrawRect(new Rect2(lx + 3, y0 + 3, leaf - 6, h - 9), glass);
                    c.DrawRect(new Rect2(lx + 3, y0 + (h * 0.5f), leaf - 6, 2), edge);
                    break;
                case DoorStyle.Hygienic:
                    c.DrawCircle(new Vector2(lx + (leaf / 2), y0 + (h * 0.35f)), leaf * 0.24f, trim);
                    c.DrawCircle(new Vector2(lx + (leaf / 2), y0 + (h * 0.35f)), leaf * 0.18f, glass);
                    c.DrawRect(new Rect2(lx + 2, y0 + h - 7, leaf - 4, 6), trim);
                    break;
                case DoorStyle.Fire:
                    c.DrawRect(new Rect2(lx + (leaf * 0.3f), y0 + (h * 0.12f), leaf * 0.4f, h * 0.3f), glass);
                    c.DrawRect(new Rect2(lx + (leaf * 0.3f), y0 + (h * 0.5f), leaf * 0.4f, 4), trim);
                    c.DrawRect(new Rect2(lx + 2, y0 + h - 7, leaf - 4, 6), new Color("#C9D1D7"));
                    break;
                default:
                    c.DrawRect(new Rect2(lx + (leaf * 0.28f), y0 + (h * 0.15f), leaf * 0.3f, h * 0.45f), glass);
                    c.DrawRect(new Rect2(lx + 2, y0 + h - 7, leaf - 4, 6), trim);
                    break;
            }

            c.DrawRect(new Rect2(lx + (i == 0 ? leaf - 6 : 4), y0 + (h * 0.5f), 2, 6), new Color("#4B5660"));
        }
    }

    /// <summary>A window style drawn flat, as a stretch of corridor front, for the Decorate panel.</summary>
    public static void DrawWindowSwatch(CanvasItem c, Rect2 box, WindowStyle style)
    {
        var wall = new Color("#F1F3F5");
        var frame = new Color("#55626D");
        c.DrawRect(box, wall);
        var (x0, w) = (box.Position.X + 4, box.Size.X - 8);
        var bottom = box.Position.Y + box.Size.Y - 4;
        var (sill, head) = style switch
        {
            WindowStyle.Tall => (bottom - 2, box.Position.Y + 4),
            WindowStyle.HighLevel => (box.Position.Y + (box.Size.Y * 0.42f), box.Position.Y + 6),
            _ => (box.Position.Y + (box.Size.Y * 0.68f), box.Position.Y + 6),
        };
        c.DrawRect(new Rect2(x0, bottom - 3, w, 3), new Color("#3E4A54"));
        if (style == WindowStyle.Solid)
        {
            c.DrawRect(new Rect2(x0, box.Position.Y + 6, w, bottom - box.Position.Y - 9), wall.Darkened(0.03f));
            return;
        }

        var pane = new Rect2(x0, head, w, sill - head);
        var glass = style == WindowStyle.Frosted ? new Color("#E4EEF3") : new Color("#BFE3F2");
        c.DrawRect(pane, glass);
        if (style == WindowStyle.Frosted)
        {
            c.DrawRect(new Rect2(x0, head + ((sill - head) * 0.25f), w, 2), new Color("#C9DCE6"));
        }

        if (style == WindowStyle.Blinds)
        {
            for (var y = head + 2; y < sill - 1; y += 3)
            {
                c.DrawRect(new Rect2(x0, y, w, 1.5f), new Color("#E9EDF0"));
            }
        }
        else
        {
            c.DrawLine(new Vector2(x0 + 3, head + 3), new Vector2(x0 + 9, head + 3 + 9), new Color(1, 1, 1, 0.7f), 2);
        }

        c.DrawRect(pane, frame, false, 2);
        c.DrawLine(new Vector2(x0 + (w / 2), head), new Vector2(x0 + (w / 2), sill), frame, 2);
    }
}
