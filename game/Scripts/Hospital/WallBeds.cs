using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintHospital.Simulation.World;

namespace BlueprintHospital.Hospital;

/// <summary>
/// The planted beds along the foot of the building's outside walls: wherever a wall stands on grass or
/// paving, clear of the ways in, with a gap at every pier. One plan, drawn by both the 2D and 3D views.
/// </summary>
public static class WallBeds
{
    /// <summary>How far a bed stands out from the wall, in tiles.</summary>
    public const double Depth = 0.62;

    /// <summary>A bed one tile long against the wall edge at (X, Y); Outward is -1 or +1 across the wall.</summary>
    public readonly record struct Bed(int X, int Y, bool Horizontal, int Outward);

    /// <summary>Every sixth tile of outside wall carries a pier, not a window or a bed.</summary>
    public static bool Pier(int x, int y, bool horizontal) => ((((horizontal ? x : y) % 6) + 6) % 6) == 5;

    /// <summary>Whether the outside wall edge at (x, y), facing <paramref name="outward"/>, has a bed at its foot.</summary>
    public static bool Wanted(SiteMap site, int x, int y, bool horizontal, int outward)
    {
        if (Pier(x, y, horizontal))
        {
            return false;
        }

        var tile = horizontal ? new GridCoord(x, y + (outward < 0 ? -1 : 0)) : new GridCoord(x + (outward < 0 ? -1 : 0), y);
        if (!site.InBounds(tile) || site[tile] is not (TileKind.Grass or TileKind.Paving))
        {
            return false;
        }

        return !site.Buildings.SelectMany(b => b.Entrances).Any(e => Math.Abs(e.Tile.X - x) < 7 && Math.Abs(e.Tile.Y - y) < 7);
    }

    /// <summary>The beds along the outside walls among <paramref name="wallEdges"/> (as in <see cref="WorldLayer.WallEdges"/>).</summary>
    public static IEnumerable<Bed> Of(SiteMap site, IEnumerable<(int X, int Y, bool Horizontal)> wallEdges)
    {
        bool Inside(int x, int y) => site.InBounds(new GridCoord(x, y)) && site[new GridCoord(x, y)] == TileKind.BuildingFloor;
        foreach (var (x, y, horizontal) in wallEdges)
        {
            var near = Inside(x, y);
            var far = horizontal ? Inside(x, y - 1) : Inside(x - 1, y);
            if (near == far)
            {
                continue;
            }

            var outward = near ? -1 : 1;
            if (Wanted(site, x, y, horizontal, outward))
            {
                yield return new Bed(x, y, horizontal, outward);
            }
        }
    }

    /// <summary>A steady 0..1 number for a plant, so both views pick the same leaves and flowers.</summary>
    public static float Pick(int x, int y, int i)
    {
        unchecked
        {
            var h = (uint)(((x * 3) + i) * 73856093) ^ (uint)(y * 5 * 19349663) ^ 0x9E3779B9u;
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }
    }
}
