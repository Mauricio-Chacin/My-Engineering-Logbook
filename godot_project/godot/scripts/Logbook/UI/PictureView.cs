using Godot;
using MyEngineeringLogbook.Achievements;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>A picture of the page, as big as the window allows (double click on it).
/// The X, a click beside it, or Esc closes it.</summary>
public partial class PictureView : Curtain
{
    private const float Border = 18;
    private Texture2D _picture;
    private bool _hover;

    private float Unit => Letters.Unit(Size);

    private Rect2 Frame
    {
        get
        {
            Vector2 room = Size * 0.9f - Vector2.One * 2 * Border * Unit, px = _picture.GetSize();
            Vector2 size = px * Mathf.Min(Mathf.Min(room.X / px.X, room.Y / px.Y), 4) + Vector2.One * 2 * Border * Unit;   // tiny pictures: 4 x at most
            return new Rect2((Size - size) / 2, size);
        }
    }

    private float Radius => 30 * Unit;
    private Vector2 X => new(Mathf.Min(Frame.End.X, Size.X - Radius - 8), Mathf.Max(Frame.Position.Y, Radius + 8));

    public void Open(Texture2D picture)
    {
        if (picture?.GetImage() is not { } img) return;
        if (img.IsCompressed()) img.Decompress();
        img.GenerateMipmaps();                       // a big photo stays smooth when it is shown smaller
        _picture = ImageTexture.CreateFromImage(img);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Open();
    }

    public override void Close()
    {
        base.Close();
        _picture = null;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        bool hover = GetLocalMousePosition().DistanceTo(X) < Radius;
        if (hover == _hover) return;
        _hover = hover;
        MouseDefaultCursorShape = hover ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        if (mb.Position.DistanceTo(X) < Radius || !Frame.HasPoint(mb.Position)) Close();
    }

    public override void _Draw()
    {
        if (_picture == null) return;
        DrawDim();
        float u = Unit;
        AchArt.Card(this, Frame, AchArt.Snow, 10 * u, 3 * u, new Vector2(10, 12) * u, 0.4f);
        DrawTextureRect(_picture, Frame.Grow(-Border * u), false);
        DrawCircle(X + new Vector2(3, 4) * u, Radius, new Color(0, 0, 0, 0.35f));
        DrawCircle(X, Radius, _hover ? PaperStyle.Coral : PaperStyle.Paper);
        DrawArc(X, Radius, 0, Mathf.Tau, 40, PaperStyle.Ink, 3 * u, true);
        foreach (float side in new[] { -1f, 1f })
            DrawLine(X - new Vector2(10 * side, 10) * u, X + new Vector2(10 * side, 10) * u, PaperStyle.Ink, 4 * u, true);
    }
}
