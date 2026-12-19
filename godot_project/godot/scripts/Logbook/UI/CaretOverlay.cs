using System;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// The blinking text caret, drawn on the screen ON TOP of the 3D page instead
/// of inside the page picture. Blinking used to redraw both whole pages twice a
/// second (every dot, line, word and drawing), which caused small frame drops
/// on big logbooks. Now a blink only redraws this one short line.
/// </summary>
public partial class CaretOverlay : Control
{
    /// <summary>Asked every frame: should the caret show, and its top / bottom on screen.</summary>
    public Func<(bool show, Vector2 top, Vector2 bottom)> Where;
    public bool BlinkOn = true;

    private (bool, Vector2, Vector2) _drawn;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        var w = Where?.Invoke() ?? (false, Vector2.Zero, Vector2.Zero);
        w.show &= BlinkOn;
        if (w != _drawn) { _drawn = w; QueueRedraw(); }   // redraw only when it changed
    }

    public override void _Draw()
    {
        var (show, top, bottom) = _drawn;
        if (!show) return;
        float width = Mathf.Clamp(top.DistanceTo(bottom) * 0.07f, 1.5f, 3f);   // thicker when zoomed in
        DrawLine(top, bottom, new Color("A93A38"), width, true);
    }
}
