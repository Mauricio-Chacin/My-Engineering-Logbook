using Godot;
using MyEngineeringLogbook.Achievements;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>A full-window pop-up over a dimmed app. A click beside it closes it.
/// (<see cref="ConfirmCard"/> and <see cref="PictureView"/> are two of them.)</summary>
public abstract partial class Curtain : Control
{
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    protected void Open()
    {
        Visible = true;
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.18f);
        QueueRedraw();
    }

    public virtual void Close() => Visible = false;

    protected void DrawDim() => DrawRect(new Rect2(Vector2.Zero, Size), new Color(AchArt.Ink, 0.62f));
}
