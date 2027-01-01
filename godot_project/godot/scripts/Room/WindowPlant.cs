using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Room;

/// <summary>
/// The 3D plant on the right end of the window sill. It grows with the days the
/// app is opened (<see cref="PlantDays"/>): a sprout, a small plant (7), a vine on
/// the window frame (30), half of the frame with flowers (90), the whole window (180).
///
/// It is built once, when its size changes, and never moves. All the leaves are one
/// MultiMesh and all the flowers another one: a few draw calls for the whole plant.
/// Everything stays behind z = -1.42, so the paper buttons are always in front of it.
/// </summary>
public partial class WindowPlant : Node3D
{
    private static readonly Vector3 PotAt = new(1.04f, 0.98f, -1.59f);      // on the sill, against the right side
    private static readonly Color[] Greens = { new("9CA372"), new("5E8258"), new("3A5849"), new("7E9A62") };
    private static readonly Color[] Petals = { new("D97688"), new("F5EAD4"), new("CE6B59"), new("F3D46B") };
    private const float LeafEvery = 0.036f, FlowersFrom = 0.3f;

    /// <summary>A vine: its way, and between which growths (0..1) it goes from nothing to its end.</summary>
    private record Vine(float From, float To, Vector3[] Way);
    private static readonly List<Vine> Vines = MakeVines();

    private static List<Vine> MakeVines()
    {
        const float front = -1.5f, top = 2.2f, left = -1.07f, right = 1.07f;
        Vector3 soil = PotAt + new Vector3(0, 0.11f, 0);
        var all = new List<Vine>
        {
            // up the right side and along the top
            new(0, 0.8f, new[] { soil, new(1.0f, 1.2f, -1.53f), new(right, 1.36f, front), new(1.05f, 1.6f, front), new(right + 0.02f, 1.9f, front), new(right - 0.02f, top, front),
                                 new(0.7f, top + 0.03f, front), new(0.3f, top - 0.01f, front), new(-0.2f, top + 0.03f, front), new(-0.7f, top, front), new(left, top + 0.02f, front) }),
            // along the sill and up the left side
            new(0.1f, 0.85f, new[] { soil, new(0.95f, 1.11f, -1.51f), new(0.87f, 1.0f, front), new(0.6f, 0.985f, front), new(0.25f, 1.0f, front), new(-0.15f, 0.985f, front),
                                     new(-0.6f, 1.0f, front), new(-0.98f, 0.99f, front), new(left - 0.01f, 1.15f, front), new(left + 0.03f, 1.45f, front), new(left - 0.01f, 1.8f, front), new(left, 2.15f, front) }),
            // the bar in the middle of the window
            new(0.75f, 1, new[] { new Vector3(0, 0.99f, front), new(0.02f, 1.2f, -1.59f), new(-0.02f, 1.5f, -1.59f), new(0.02f, 1.85f, -1.59f), new(0, top, -1.59f) }),
        };
        // the ones that hang from the top: from the chair, they are the top of the window
        foreach (var (x, length, from) in new[] { (0.9f, 1.0f, 0.4f), (0.68f, 0.86f, 0.46f), (0.44f, 0.94f, 0.52f), (0.2f, 0.8f, 0.58f), (-0.22f, 0.84f, 0.64f), (-0.46f, 0.96f, 0.68f), (-0.7f, 0.85f, 0.72f), (-0.92f, 1.0f, 0.76f) })
            all.Add(new(from, from + 0.24f, new[] { new Vector3(x, top, front), new(x + 0.025f, top - length * 0.35f, front), new(x - 0.025f, top - length * 0.7f, front), new(x + 0.01f, top - length, front) }));
        return all;
    }

    /// <summary>How far the vines are (0 = none, 1 = all around the window) at a size in days.</summary>
    public static float GrowthOf(float days) => days switch
    {
        < 10 => 0,
        < 30 => Mathf.Lerp(0, 0.17f, (days - 10) / 20),
        < 90 => Mathf.Lerp(0.17f, 0.55f, (days - 30) / 60),
        _ => Mathf.Min(1, Mathf.Lerp(0.55f, 1, (days - 90) / 90)),
    };

    public void Grow(float days)
    {
        foreach (Node c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
        var dice = new RandomNumberGenerator { Seed = 11 };                   // always the same plant
        var leaves = new List<(Transform3D At, Color Tint)>();
        var flowers = new List<(Transform3D At, Color Tint)>();
        var stem = new Solid();
        float grown = GrowthOf(days);

        foreach (Vine v in Vines)
        {
            float part = Mathf.Clamp((grown - v.From) / (v.To - v.From), 0, 1);
            if (part > 0) Climb(v, part, grown, stem, leaves, flowers, dice);
        }

        // the leaves that stand in the pot
        float young = Mathf.Clamp(days / 14, 0, 1);
        int many = 2 + (int)(young * 9);
        for (int i = 0; i < many; i++)
        {
            float angle = (i + 0.5f) / many * 2.6f - 1.3f, size = Mathf.Lerp(0.055f, 0.1f, young) * (0.8f + 0.1f * (i * 2 % 5));
            float right = Mathf.Max(0, Mathf.Sin(angle));                     // the curtain is there: those come forward
            Vector3 foot = PotAt + new Vector3(0, 0.1f, 0), tip = foot + new Vector3(Mathf.Sin(angle) * 0.045f - right * 0.02f, 0.03f + 0.07f * young * Mathf.Cos(angle) * (0.5f + i % 3 * 0.25f), 0.012f * (i % 3) + right * 0.085f);
            stem.Tube(new[] { foot, tip }, _ => 0.0035f, 5);
            leaves.Add((new Transform3D(LeafBasis(-angle, 0.5f, size), tip), Greens[i % Greens.Length]));
        }

        stem.AddTo(this, "Stem", new Color("3A5849"));
        var pot = new Solid();
        pot.Tube(Along(0, 0.075f, 0.075f, 0.105f, 0.105f, 0.095f), i => new[] { 0.036f, 0.05f, 0.058f, 0.058f, 0.05f, 0.05f }[i], 20, caps: true);
        pot.AddTo(this, "Pot", new Color("CE6B59"));
        Scatter("Leaves", LeafMesh, leaves);
        Scatter("Flowers", FlowerMesh, flowers);
    }

    private static Vector3[] Along(params float[] heights) => Array.ConvertAll(heights, h => PotAt + new Vector3(0, h, 0));

    private static void Climb(Vine v, float part, float grown, Solid stem, List<(Transform3D, Color)> leaves, List<(Transform3D, Color)> flowers, RandomNumberGenerator dice)
    {
        using var way = new Curve3D { BakeInterval = 0.05f };
        for (int i = 0; i < v.Way.Length; i++)
        {
            Vector3 bend = (v.Way[Math.Min(i + 1, v.Way.Length - 1)] - v.Way[Math.Max(i - 1, 0)]) / 6;
            way.AddPoint(v.Way[i], -bend, bend);
        }
        float end = way.GetBakedLength() * part;
        int steps = Math.Max(2, (int)(end / 0.05f));
        var line = new Vector3[steps + 1];
        for (int i = 0; i <= steps; i++) line[i] = way.SampleBaked(end * i / steps, true);
        stem.Tube(line, i => Mathf.Lerp(0.0065f, 0.003f, i / (float)steps), 5);

        int n = 0;
        for (float at = 0.05f; at < end; at += LeafEvery, n++)
        {
            Vector3 p = way.SampleBaked(at, true), ahead = way.SampleBaked(at + 0.01f, true) - p;
            float side = n % 2 == 0 ? 1 : -1, tip = Mathf.Min(1, 0.45f + (end - at) * 2);     // small leaves at the young end
            float turn = Mathf.Atan2(-ahead.X, ahead.Y) + side * dice.RandfRange(0.7f, 1.25f);
            leaves.Add((new Transform3D(LeafBasis(turn, dice.RandfRange(0.1f, 0.6f), dice.RandfRange(0.05f, 0.072f) * tip), p + new Vector3(0, 0, 0.006f)), Greens[dice.RandiRange(0, 3)]));
            bool open = dice.Randf() < Mathf.Lerp(0.05f, 0.22f, grown);
            Color color = Petals[dice.RandiRange(0, 3)];
            if (open && grown > FlowersFrom && end - at > 0.12f)
                flowers.Add((new Transform3D(LeafBasis(dice.RandfRange(0, 6), 0.2f, dice.RandfRange(0.021f, 0.029f)), p + new Vector3(0, side * 0.012f, 0.03f)), color));
        }
    }

    /// <summary>Turned on the wall by "turn", the tip "lean" towards the room.</summary>
    private static Basis LeafBasis(float turn, float lean, float size)
        => (new Basis(Vector3.Back, turn) * new Basis(Vector3.Right, lean)).Scaled(Vector3.One * size);

    private void Scatter(string name, Mesh mesh, List<(Transform3D At, Color Tint)> where)
    {
        if (where.Count == 0) return;
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = where.Count };
        for (int i = 0; i < where.Count; i++)
        {
            many.SetInstanceTransform(i, where[i].At);
            many.SetInstanceColor(i, where[i].Tint);
        }
        AddChild(new MultiMeshInstance3D { Name = name, Multimesh = many, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    // ------------------------------------------------------------ meshes (1 long, looking at +Z)

    private static Mesh LeafMesh => _leaf ??= MakeLeaf();
    private static Mesh FlowerMesh => _flower ??= MakeFlower();
    private static Mesh _leaf, _flower;

    /// <summary>A leaf folded along its middle: one half in the light, one in the shade.</summary>
    private static Mesh MakeLeaf()
    {
        Vector3[] edge = { new(0, 0, 0), new(0.3f, 0.28f, 0.06f), new(0.27f, 0.62f, 0.06f), new(0, 1, 0) };
        var green = new SurfaceTool();
        green.Begin(Mesh.PrimitiveType.Triangles);
        var ink = new SurfaceTool();
        ink.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int half in new[] { -1, 1 })
            for (int i = 1; i < 3; i++)
            {
                Vector3 Put(Vector3 p, float grow, float z) => new(p.X * half * grow, (p.Y - 0.5f) * grow + 0.5f, p.Z + z);
                Triangle(green, Put(edge[0], 1, 0), Put(edge[i], 1, 0), Put(edge[i + 1], 1, 0), half < 0 ? new Vector3(-0.3f, 0.95f, 0) : new Vector3(0.2f, -0.4f, 0.9f));
                Triangle(ink, Put(edge[0], 1.17f, -0.05f), Put(edge[i], 1.3f, -0.05f), Put(edge[i + 1], i == 2 ? 1.17f : 1.3f, -0.05f), Vector3.Back);
            }
        return Finish((green, ToonMaterials.Tinted), (ink, ToonMaterials.Ink));
    }

    private static Mesh MakeFlower()
    {
        var petals = new SurfaceTool();
        var heart = new SurfaceTool();
        var ink = new SurfaceTool();
        foreach (SurfaceTool st in new[] { petals, heart, ink }) st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.Tau / 5;
            var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.1f) * 0.62f;
            Disc(petals, c, 0.46f, 8, a);
            Disc(ink, c - new Vector3(0, 0, 0.12f), 0.6f, 8, a);
        }
        Disc(heart, new Vector3(0, 0, 0.3f), 0.32f, 8, 0);
        Disc(ink, new Vector3(0, 0, 0.27f), 0.42f, 8, 0);
        return Finish((petals, ToonMaterials.Tinted), (heart, ToonMaterials.Of(new Color("F3D46B"))), (ink, ToonMaterials.Ink));
    }

    private static void Disc(SurfaceTool st, Vector3 c, float radius, int sides, float turn)
    {
        for (int i = 0; i < sides; i++)
        {
            Vector3 Rim(int k) => c + new Vector3(Mathf.Cos(turn + k * Mathf.Tau / sides), Mathf.Sin(turn + k * Mathf.Tau / sides), 0) * radius;
            Triangle(st, c, Rim(i), Rim(i + 1), new Vector3(-0.3f, 0.95f, 0));
        }
    }

    /// <summary>A triangle that is seen from the room (+Z), whatever the order of its corners.</summary>
    private static void Triangle(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        if ((b - a).Cross(c - a).Z > 0) (b, c) = (c, b);
        foreach (Vector3 p in new[] { a, b, c }) { st.SetNormal(normal.Normalized()); st.AddVertex(p); }
    }

    private static ArrayMesh Finish(params (SurfaceTool Tool, Material Look)[] parts)
    {
        var mesh = new ArrayMesh();
        foreach (var (tool, look) in parts)
        {
            tool.Commit(mesh);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, look);
        }
        return mesh;
    }

    /// <summary>Round things along a line (stems, the pot) with the ink outline of the other models.</summary>
    private class Solid
    {
        private const float Line = 0.0022f;
        private readonly SurfaceTool _body = new(), _ink = new();
        private bool _any;

        public Solid() { _body.Begin(Mesh.PrimitiveType.Triangles); _ink.Begin(Mesh.PrimitiveType.Triangles); }

        public void Tube(IReadOnlyList<Vector3> path, Func<int, float> radius, int sides, bool caps = false)
        {
            _any = true;
            Shell(_body, path, radius, sides, caps, false);
            Shell(_ink, path, i => radius(i) + Line, sides, caps, true);        // seen from the inside: a line around it
        }

        private static void Shell(SurfaceTool st, IReadOnlyList<Vector3> path, Func<int, float> radius, int sides, bool caps, bool inside)
        {
            (Vector3 P, Vector3 N) At(int i, int k)
            {
                Vector3 along = (path[Math.Min(i + 1, path.Count - 1)] - path[Math.Max(i - 1, 0)]).Normalized();
                Vector3 u = along.Cross(Vector3.Back).Normalized(), v = along.Cross(u);
                float a = k * Mathf.Tau / sides;
                Vector3 n = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                return (path[i] + n * radius(i), n);
            }
            void Put(params (Vector3 P, Vector3 N)[] corners)
            {
                if (inside) Array.Reverse(corners);
                foreach (var (p, n) in corners) { st.SetNormal(n); st.AddVertex(p); }
            }
            for (int i = 0; i + 1 < path.Count; i++)
                for (int k = 0; k < sides; k++)
                {
                    Put(At(i, k), At(i + 1, k), At(i + 1, k + 1));
                    Put(At(i, k), At(i + 1, k + 1), At(i, k + 1));
                }
            if (!caps) return;
            int last = path.Count - 1;
            for (int k = 0; k < sides; k++) Put((path[last], Vector3.Up), (At(last, k + 1).P, Vector3.Up), (At(last, k).P, Vector3.Up));
        }

        public void AddTo(Node3D parent, string name, Color color)
        {
            if (!_any) return;
            parent.AddChild(new MeshInstance3D { Name = name, Mesh = Finish((_body, ToonMaterials.Of(color)), (_ink, ToonMaterials.Ink)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }
}
