using System.Linq;
using BlueprintHospital.Hospital;
using BlueprintHospital.Simulation.Simulation;
using BlueprintHospital.Simulation.World;
using Godot;

namespace BlueprintHospital.World3D;

/// <summary>
/// The grounds: grass, paths, roads, parking and the ambulance bay, as one vertex-coloured mesh.
/// When an upper floor is in view the grounds fade under a pale wash, with the building's slab on top.
/// </summary>
public partial class Ground3D : Node3D
{
    private HospitalSimulation _sim = null!;

    // Ground kinds for the ground shader (outside the SurfaceKind range the other shaders use).
    private const int GroundGrass = 20;
    private const int GroundTarmac = 21;
    private const int GroundPaving = 22;
    private const int GroundScreed = 23;

    private static ShaderMaterial? _material;

    private static ShaderMaterial Material => _material ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/ground.gdshader") };

    public void Initialise(HospitalSimulation simulation) => _sim = simulation;

    public void Rebuild()
    {
        foreach (var child in GetChildren())
        {
            child.QueueFree();
        }

        var site = _sim.Site;
        var ground = new MeshBatch();
        // Each tile's plain colour; the ground shader lays soft grass, tarmac grain, block paving and screed
        // joints over it in world space, so nothing looks tiled. The kind of ground rides in UV.x.
        foreach (var tile in site.Bounds.Tiles())
        {
            ground.Kind = (SurfaceKind)(site[tile] switch
            {
                TileKind.Grass => GroundGrass,
                TileKind.Road or TileKind.Parking or TileKind.TaxiRank or TileKind.AmbulanceBay => GroundTarmac,
                TileKind.Paving => GroundPaving,
                _ => GroundScreed,
            });
            ground.Floor(tile.X, tile.Y, 1, 1, 0, SiteRenderer.SmoothTileColour(site, tile));
        }

        if (ground.AddTo(this, shadow: false) is { } mesh)
        {
            mesh.MaterialOverride = Material;
        }

        var marks = new MeshBatch();
        if (IsoDraw.ViewFloor == 0)
        {
            // Entrance mats: blue at the front doors, red at the ambulance doors.
            foreach (var entrance in site.Buildings.SelectMany(b => b.Entrances))
            {
                var colour = entrance.IsAmbulanceEntrance ? new Color("#E53935") : new Color("#005EB8");
                var (x, y, w, l) = entrance.Side switch
                {
                    WallSide.North or WallSide.South => (entrance.Tile.X, entrance.Tile.Y, entrance.WidthTiles, 1),
                    _ => (entrance.Tile.X, entrance.Tile.Y, 1, entrance.WidthTiles),
                };
                marks.Floor(x, y, w, l, 0.006f, colour.Lerp(SiteRenderer.TileColour(site, entrance.Tile), 0.45f));
            }
        }
        else
        {
            // Upstairs: the grounds below fade, and the floor slab is the building's outline.
            var wash = new MeshBatch();
            wash.Floor(0, 0, site.Width, site.Length, 0.01f, SiteRenderer.UpperFloorGround);
            wash.AddTo(this, alpha: true, shadow: false);
            foreach (var r in site.Buildings.SelectMany(b => b.Areas))
            {
                marks.Floor(r.X, r.Y, r.Width, r.Length, 0.02f, SiteRenderer.UpperFloorSlab);
            }
        }

        marks.AddTo(this, shadow: false);
    }
}
