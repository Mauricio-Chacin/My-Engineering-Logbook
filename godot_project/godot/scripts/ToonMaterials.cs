using Godot;
using System.Collections.Generic;

namespace MyEngineeringLogbook;

/// <summary>
/// Swaps every StandardMaterial3D in a node tree for the toon shader.
///
/// Why: models (GLB) and room parts are authored with plain colors. Instead of
/// setting up a toon material by hand on every mesh, we call
/// ToonMaterials.Apply(root) once and it converts them all.
///
/// C note: "static class" = a bag of functions, like a .c file with no globals
/// exposed. There is no object to create.
/// </summary>
public static class ToonMaterials
{
    private static readonly Shader ToonShader = GD.Load<Shader>("res://shaders/toon.gdshader");

    /// <summary>Nodes in this group (and everything under them) get the
    /// monochromatic shading. Add a node to it in the editor: Node tab > Groups.</summary>
    public const string MonoGroup = "mono_shading";

    // Cache: one toon material per (source material, mono), so identical
    // materials are shared (fewer GPU state changes = faster).
    private static readonly Dictionary<(Material, bool), Material> Cache = new();

    // Outline hulls (surfaces whose material is named "outline") are drawn in
    // flat ink, with no lighting at all.
    private static readonly StandardMaterial3D OutlineMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color("29282a"),
    };

    public static Material Ink => OutlineMaterial;
    /// <summary>A plain color, with shadows of the same color.</summary>
    public static Material Of(Color color) => GetToon(new StandardMaterial3D { AlbedoColor = color }, true);
    /// <summary>For a MultiMesh: every copy has its own color.</summary>
    public static Material Tinted
    {
        get
        {
            if (_tinted != null) return _tinted;
            _tinted = new ShaderMaterial { Shader = ToonShader };
            _tinted.SetShaderParameter("mono", 1f);
            _tinted.SetShaderParameter("tinted", 1f);
            return _tinted;
        }
    }
    private static ShaderMaterial _tinted;

    public static void Apply(Node root, bool mono = false)
    {
        mono |= root.IsInGroup(MonoGroup);
        if (root is MeshInstance3D mesh)
            ConvertMesh(mesh, mono);

        foreach (Node child in root.GetChildren())
            Apply(child, mono);   // recursion walks the whole tree
    }

    private static void ConvertMesh(MeshInstance3D mi, bool mono)
    {
        if (mi.Mesh == null)
            return;
        if (mi.MaterialOverride is StandardMaterial3D { ShadingMode: not BaseMaterial3D.ShadingModeEnum.Unshaded } whole)
            mi.MaterialOverride = GetToon(whole, mono);          // it covers the materials of the mesh

        for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
        {
            // An override set in the editor wins over the mesh's own material.
            Material src = mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i);
            if (src != null && src.ResourceName == "outline")
            {
                mi.SetSurfaceOverrideMaterial(i, OutlineMaterial);
                continue;
            }
            if (src is not StandardMaterial3D std)
                continue;               // already custom: leave it alone
            if (std.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded)
                continue;               // e.g. the window view: keep it flat and bright

            mi.SetSurfaceOverrideMaterial(i, GetToon(std, mono));
        }
    }

    private static Material GetToon(StandardMaterial3D std, bool mono)
    {
        if (Cache.TryGetValue((std, mono), out Material cached))
            return cached;

        var toon = new ShaderMaterial { Shader = ToonShader };
        toon.SetShaderParameter("albedo", std.AlbedoColor);
        if (std.AlbedoTexture != null)
        {
            toon.SetShaderParameter("albedo_texture", std.AlbedoTexture);
            toon.SetShaderParameter("uv_scale", new Vector2(std.Uv1Scale.X, std.Uv1Scale.Y));
        }
        if (std.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor)
            toon.SetShaderParameter("alpha_cut", std.AlphaScissorThreshold);

        toon.SetShaderParameter("mono", mono ? 1.0f : 0.0f);

        Cache[(std, mono)] = toon;
        return toon;
    }
}
