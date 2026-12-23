using System;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>The red wax-seal "DONE" button at the end of the tape.</summary>
public partial class DoneSeal : Control
{
    public event Action Pressed;
    private bool _hover;

    public override void _Ready()
    {
        CustomMinimumSize = Size = new Vector2(130, 130);
        PivotOffset = Size / 2;
        Rotation = -0.18f;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => { _hover = true; Scale = Vector2.One * 1.06f; };
        MouseExited += () => { _hover = false; Scale = Vector2.One; };
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            Pressed?.Invoke();
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        Vector2 c = Size / 2;
        var pts = new Vector2[48];
        for (int i = 0; i < 48; i++)
        {
            float r = i % 2 == 0 ? 62 : 55, a = i * Mathf.Tau / 48;
            pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        DrawColoredPolygon(Array.ConvertAll(pts, p => p + new Vector2(4, 5)), new Color(0, 0, 0, 0.3f));
        DrawColoredPolygon(pts, _hover ? PaperStyle.Coral : PaperStyle.Red);
        DrawArc(c, 46, 0, Mathf.Tau, 48, new Color(1, 0.95f, 0.88f, 0.8f), 2.5f, true);
        Font abril = SharpText.For(PaperStyle.Abril, SharpText.PixelsPerUnit(this));
        Vector2 s = abril.GetStringSize("DONE", HorizontalAlignment.Left, -1, 34);
        DrawString(abril, c + new Vector2(-s.X / 2, 12), "DONE", HorizontalAlignment.Left, -1, 34, new Color("F5EAD4"));
    }
}
