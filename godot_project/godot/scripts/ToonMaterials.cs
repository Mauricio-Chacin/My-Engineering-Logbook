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

    // Cache: one toon material per source material, so identical colors share
    // a material (fewer state changes on the GPU = faster).
    private static readonly Dictionary<Material, ShaderMaterial> Cache = new();

    public static void Apply(Node root)
    {
        if (root is MeshInstance3D mesh)
            ConvertMesh(mesh);

        foreach (Node child in root.GetChildren())
            Apply(child);   // recursion walks the whole tree
    }

    private static void ConvertMesh(MeshInstance3D mi)
    {
        if (mi.Mesh == null)
            return;

        for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
        {
            // An override set in the editor wins over the mesh's own material.
            Material src = mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i);
            if (src is not StandardMaterial3D std)
                continue;               // already custom: leave it alone
            if (std.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded)
                continue;               // e.g. the window view: keep it flat and bright

            mi.SetSurfaceOverrideMaterial(i, GetToon(std));
        }
    }

    private static ShaderMaterial GetToon(StandardMaterial3D std)
    {
        if (Cache.TryGetValue(std, out ShaderMaterial cached))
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

        Cache[std] = toon;
        return toon;
    }
}
