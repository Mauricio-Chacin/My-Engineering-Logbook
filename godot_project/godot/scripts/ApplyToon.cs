using Godot;

namespace MyEngineeringLogbook;

/// <summary>
/// Drop this on any Node3D to turn everything under it into toon materials
/// when the scene starts. Handy for test scenes (see scenes/dev/).
/// </summary>
public partial class ApplyToon : Node3D
{
    public override void _Ready() => ToonMaterials.Apply(this);
}
