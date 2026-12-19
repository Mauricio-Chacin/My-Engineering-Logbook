using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Logbook.Book;

/// <summary>
/// A thin "skin" lying on the outside of one cover (front or back). It carries
/// everything the Customize menus put on the cover: the base color, the paint
/// strokes, the material grain, and the stickers.
///
/// Coordinates: the skin works in "view space" = the closed book seen from
/// above with that cover on top: x from 0 (left edge) to W (right edge),
/// z from -D/2 (top) to +D/2 (bottom), y = the top of the closed book.
/// A point on the cover is also given as (u, v) from 0 to 1 (u left -> right,
/// v top -> bottom), which is how paint and stickers are stored, so they
/// stretch with the book when its shape changes.
///
/// The node's own transform turns view space into the cover part's space
/// (see <see cref="ViewToPart"/>), so the skin moves with the cover when the
/// book opens or turns over.
/// </summary>
public partial class CoverSkin : Node3D
{
    private static readonly Shader CoverShader = GD.Load<Shader>("res://shaders/cover.gdshader");
    private static readonly Shader ToonShader = GD.Load<Shader>("res://shaders/toon.gdshader");

    public const float Lift = 0.0004f;         // skin floats this far above the cover
    private readonly bool _back;               // true = back cover
    private readonly float _top;               // height of the closed book's top (2 x half stack)
    private readonly MeshInstance3D _mesh = new() { Name = "Skin", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly ShaderMaterial _mat = new() { Shader = CoverShader };
    private readonly Node3D _stickers = new() { Name = "Stickers" };
    private float _w = BookShape.W0, _d = BookShape.D0, _r = BookShape.R0;
    private List<StickerSpec> _specs = new();

    /// <summary>What a sticker on the cover needs to be drawn.</summary>
    public record StickerSpec(Texture2D Texture, float U, float V, float SizeCm, float Rotation, string Text);

    public CoverSkin() { }   // Godot needs an empty constructor; not used

    public CoverSkin(bool back, float top)
    {
        _back = back;
        _top = top;
        Name = back ? "BackSkin" : "FrontSkin";
    }

    public override void _Ready()
    {
        _mesh.MaterialOverride = _mat;
        AddChild(_mesh);
        AddChild(_stickers);
        Rebuild(_w, _d, _r);
    }

    /// <summary>View space -> cover part space. The cover is turned upside down
    /// around the book's long axis, so this is a half turn around Z plus a
    /// shift; it is its own inverse.</summary>
    public static Transform3D ViewToPart(bool back, float width, float top)
        => new(new Basis(Vector3.Back, Mathf.Pi), new Vector3(back ? width : 0f, top, 0));

    // ------------------------------------------------------------- appearance
    public void SetBaseColor(Color c) => _mat.SetShaderParameter("base_color", c);
    public void SetPaint(Texture2D paint) => _mat.SetShaderParameter("paint_tex", paint);

    public void SetGrain(Texture2D grain, float strength, Vector2 tiles)
    {
        _mat.SetShaderParameter("grain_tex", grain);
        _mat.SetShaderParameter("grain_strength", strength);
        _mat.SetShaderParameter("grain_scale", tiles);
    }

    public void SetStickers(List<StickerSpec> specs)
    {
        _specs = specs;
        BuildStickers();
    }

    // ------------------------------------------------------------------ shape
    /// <summary>Rebuilds the skin for a book of width w, depth d, corner r (meters).</summary>
    public void Rebuild(float w, float d, float r)
    {
        _w = w; _d = d; _r = r;
        Transform = ViewToPart(_back, w, _top);
        if (!IsInsideTree()) return;

        // Rounded rectangle, 0.6 mm inside the cover edge, as a triangle fan.
        float inset = 0.0006f, hw = w / 2 - inset, hd = d / 2 - inset;
        float rr = Mathf.Clamp(r - inset, 0f, Mathf.Min(hw, hd));
        var outline = new List<Vector2>();
        (float cx, float cz, float a0)[] corners = { (hw - rr, hd - rr, 0), (-hw + rr, hd - rr, 90), (-hw + rr, -hd + rr, 180), (hw - rr, -hd + rr, 270) };
        foreach (var (cx, cz, a0) in corners)
            for (int k = 0; k <= 6; k++)
            {
                float a = Mathf.DegToRad(a0 + 90f * k / 6f);
                outline.Add(new Vector2(cx + rr * Mathf.Cos(a), cz + rr * Mathf.Sin(a)));
            }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 center = new(w / 2, _top + Lift, 0);
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 p = outline[i], q = outline[(i + 1) % outline.Count];
            // wound so the face points up (+Y) in view space
            AddVertex(st, center, w, d);
            AddVertex(st, new Vector3(w / 2 + q.X, _top + Lift, q.Y), w, d);
            AddVertex(st, new Vector3(w / 2 + p.X, _top + Lift, p.Y), w, d);
        }
        _mesh.Mesh = st.Commit();
        BuildStickers();
    }

    private static void AddVertex(SurfaceTool st, Vector3 v, float w, float d)
    {
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(v.X / w, (v.Z + d / 2) / d));
        st.AddVertex(v);
    }

    /// <summary>View-space point of a cover point (u, v), a little above the skin.</summary>
    public Vector3 ViewPoint(float u, float v, float lift = 0.0003f)
        => new(u * _w, _top + Lift + lift, -_d / 2 + v * _d);

    private void BuildStickers()
    {
        if (!IsInsideTree()) return;
        foreach (Node c in _stickers.GetChildren()) { _stickers.RemoveChild(c); c.QueueFree(); }
        int n = 0;
        foreach (StickerSpec s in _specs)
        {
            if (s.Texture == null) continue;
            Vector2 px = s.Texture.GetSize();
            float side = s.SizeCm / 100f;
            Vector2 size = px * (side / Mathf.Max(px.X, px.Y));
            var mat = new ShaderMaterial { Shader = ToonShader };
            mat.SetShaderParameter("albedo_texture", s.Texture);
            mat.SetShaderParameter("alpha_cut", 0.5f);
            var quad = new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = size },    // PlaneMesh lies flat, facing up
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = ViewPoint(s.U, s.V, 0.0002f + 0.00005f * n++),   // later stickers on top
                Rotation = new Vector3(0, -s.Rotation, 0),
            };
            _stickers.AddChild(quad);
            if (!string.IsNullOrEmpty(s.Text))
            {
                // Hand-written text on the string tag, lying flat on the sticker.
                var label = new Label3D
                {
                    Text = s.Text,
                    Font = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf"),
                    FontSize = 64,
                    PixelSize = size.X * 0.075f / 64f,          // text about 7.5 % of the tag width tall
                    Modulate = new Color("29282A"),
                    OutlineSize = 0,
                    Position = new Vector3(size.X * 0.08f, 0.0002f, 0),
                    Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
                    Width = 600,
                    AlphaCut = Label3D.AlphaCutMode.Discard,
                };
                quad.AddChild(label);
            }
        }
    }
}
