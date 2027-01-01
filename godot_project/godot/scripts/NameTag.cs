using Godot;

namespace MyEngineeringLogbook;

/// <summary>A small paper tag in the room with the name of a logbook and a dot of its
/// color: over the Log button, and under the stack of the desk.</summary>
public partial class NameTag : Label3D
{
    private const float Px = 0.0003f, High = 0.043f;
    private static readonly Color Ink = new("29282A");

    private readonly QuadMesh _ink = new(), _paper = new();
    private readonly MeshInstance3D _ring, _dot;

    public NameTag()
    {
        PixelSize = Px;
        FontSize = 74;
        OutlineSize = 0;
        RenderPriority = 2;
        Modulate = Ink;
        Font = GD.Load<FontFile>("res://assets/fonts/Jost-Variable.ttf");
        Card(_ink, Ink, -0.003f);
        Card(_paper, new Color("F5EAD4"), -0.002f);
        _ring = Card(Round(0.0078f), Ink, 0);
        _dot = Card(Round(0.0056f), Ink, 0);
        _ring.RotationDegrees = _dot.RotationDegrees = new Vector3(90, 0, 0);
    }

    /// <summary>In meters.</summary>
    public float Wide => _paper.Size.X;

    private static CylinderMesh Round(float radius) => new() { TopRadius = radius, BottomRadius = radius, Height = 0.0005f, RadialSegments = 20, Rings = 0 };

    private MeshInstance3D Card(Mesh mesh, Color color, float z)
    {
        var card = new MeshInstance3D
        {
            Mesh = mesh, Position = new Vector3(0, 0, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        AddChild(card);
        return card;
    }

    /// <summary>most = the widest it can be, in meters. No text = no tag.</summary>
    public void Show(string text, Color dot, float most)
    {
        Visible = !string.IsNullOrEmpty(text);
        if (!Visible) return;
        float WideOf(string s) => Font.GetStringSize(s, HorizontalAlignment.Left, -1, FontSize).X * Px + 0.05f;
        string shown = text;
        while (WideOf(shown) > most && shown.Length > 1) shown = shown.TrimEnd('…')[..^1].TrimEnd() + "…";
        Text = shown;
        float wide = WideOf(shown);
        Offset = new Vector2(0.01f / Px, 0);                  // room for the dot
        _paper.Size = new Vector2(wide, High);
        _ink.Size = _paper.Size + Vector2.One * 0.005f;
        _ring.Position = new Vector3(-wide / 2 + 0.018f, 0, 0);
        _dot.Position = _ring.Position + new Vector3(0, 0, 0.0008f);
        ((StandardMaterial3D)_dot.MaterialOverride).AlbedoColor = dot;
    }
}
