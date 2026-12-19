using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Logbook.Book;

/// <summary>
/// Stretches the book's own meshes to a new width, height and corner radius,
/// so the customized book is still the SAME model (same UVs / texture atlas),
/// just reshaped.
///
/// How the reshape works, for each vertex (x, z) measured from the cover's center:
///   - the straight middle part of each side is scaled to the new length;
///   - the last r0 of each side (the rounded corner, r0 = modeled radius) is
///     scaled to the new radius r1, so corner arcs become arcs of radius r1;
///   - anything past r0 (outline rims, the ribbon tail) is just shifted, so the
///     ink outline keeps its thickness.
/// Heights (y) never change.
/// </summary>
public class BookShape
{
    // Modeled size (tools/gen_models.py: BOOK_W, BOOK_D, corner radius 12 mm), meters.
    public const float W0 = 0.15f, D0 = 0.21f, R0 = 0.012f;

    private class Part
    {
        public MeshInstance3D Mesh;
        public ArrayMesh Original;
        public float Side;   // +1: cover lies at x = 0..W (back, band); -1: x = -W..0 (front, modeled open)
    }

    private readonly List<Part> _parts = new();

    /// <summary>Remember every mesh under a part node (call once, before reshaping).</summary>
    public void AddPart(Node root, float side)
    {
        if (root is MeshInstance3D mi && mi.Mesh is ArrayMesh am)
            _parts.Add(new Part { Mesh = mi, Original = am, Side = side });
        foreach (Node c in root.GetChildren()) AddPart(c, side);
    }

    /// <summary>Rebuilds every mesh for width w, depth d and corner radius r (meters).</summary>
    public void Apply(float w, float d, float r)
    {
        foreach (Part p in _parts)
        {
            var mesh = new ArrayMesh();
            for (int s = 0; s < p.Original.GetSurfaceCount(); s++)
            {
                var arrays = p.Original.SurfaceGetArrays(s);
                Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var moved = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 v = verts[i];
                    float cx = v.X - p.Side * W0 / 2;             // x from the cover's center
                    // Only the FRONT corners (the open edge) get rounded; the two
                    // corners on the spine stay square, so the book never looks bent.
                    float rr = Mathf.Sign(cx) == -p.Side ? 0f : r;
                    float x = Map(cx, W0 / 2, w / 2, rr) + p.Side * w / 2;
                    float z = Map(v.Z, D0 / 2, d / 2, rr);
                    moved[i] = new Vector3(x, v.Y, z);
                }
                arrays[(int)Mesh.ArrayType.Vertex] = moved;
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                mesh.SurfaceSetMaterial(s, p.Original.SurfaceGetMaterial(s));
            }
            // Keep the toon materials that ToonMaterials.Apply put on the instance.
            var overrides = new Material[mesh.GetSurfaceCount()];
            for (int s = 0; s < overrides.Length; s++) overrides[s] = p.Mesh.GetSurfaceOverrideMaterial(s);
            p.Mesh.Mesh = mesh;
            for (int s = 0; s < overrides.Length; s++) p.Mesh.SetSurfaceOverrideMaterial(s, overrides[s]);
        }
    }

    /// <summary>One axis of the reshape. c = coordinate from the center,
    /// half0/half1 = old/new half length, r1 = new corner radius.</summary>
    private static float Map(float c, float half0, float half1, float r1)
    {
        float sign = Mathf.Sign(c), a = Mathf.Abs(c);
        float straight0 = half0 - R0, straight1 = Mathf.Max(0, half1 - r1);
        if (a <= straight0) return sign * a * straight1 / straight0;     // middle of the side
        float o = a - straight0;                                          // distance into the corner zone
        float mapped = o <= R0 ? o * r1 / R0 : r1 + (o - R0);            // corner arc, then rims
        return sign * (straight1 + mapped);
    }
}
