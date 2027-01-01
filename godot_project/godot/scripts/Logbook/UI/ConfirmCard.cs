using System;
using Godot;
using MyEngineeringLogbook.Achievements;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// "Are you sure?" on a paper card: a title, what it is about, what will happen,
/// [Esc] keep it and one big button. Used for sealing an entry and for deleting a logbook.
/// </summary>
public partial class ConfirmCard : Curtain
{
    private const float Width = 720;
    private Vector2 _card = new(Width, 350);
    private Rect2 YesButton => new(_card.X - 290, _card.Y - 108, 246, 68);
    private Rect2 KeepButton => new(36, _card.Y - 100, 230, 54);

    private string _title, _name, _keep, _yes;
    private string[] _lines;
    private Action<CanvasItem, Vector2, float> _icon;
    private Action _confirmed;
    private bool _hoverYes, _hoverKeep;

    /// <summary>Card scale: in a narrow window (split screen) it takes more of the width.</summary>
    private float S => Mathf.Min(Size.X / 1200f, Size.Y / 1080f);
    private Vector2 Origin => new((Size.X - _card.X * S) / 2, Size.Y * 0.4f - _card.Y * S / 2);
    private Vector2 Design(Vector2 p) => (p - Origin) / S;

    /// <summary>Shows the card. icon draws a picture around a point of the window, about 60 x 70 times the scale.</summary>
    public void Ask(string title, string name, string[] lines, string keep, string yes, Action<CanvasItem, Vector2, float> icon, Action confirmed)
    {
        (_title, _name, _lines, _keep, _yes, _icon, _confirmed) = (title, name, lines, keep, yes, icon, confirmed);
        _card.Y = 316 + 34 * lines.Length;
        Open();
    }

    /// <summary>The big button (also used by the developer drives).</summary>
    public void Confirm()
    {
        if (!Visible) return;
        Close();
        _confirmed?.Invoke();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 d = Design(GetLocalMousePosition());
        bool yes = YesButton.HasPoint(d), keep = KeepButton.HasPoint(d);
        if (yes != _hoverYes || keep != _hoverKeep) { _hoverYes = yes; _hoverKeep = keep; QueueRedraw(); }
        MouseDefaultCursorShape = yes || keep ? CursorShape.PointingHand : CursorShape.Arrow;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        Vector2 d = Design(mb.Position);
        if (YesButton.HasPoint(d)) Confirm();
        else if (KeepButton.HasPoint(d) || !new Rect2(Vector2.Zero, _card).HasPoint(d)) Close();
    }

    public override void _Draw()
    {
        if (_title == null) return;
        DrawDim();
        DrawSetTransform(Origin, 0, Vector2.One * S);
        AchArt.Card(this, new Rect2(Vector2.Zero, _card), AchArt.Snow, 26, 4, new Vector2(10, 12), 0.4f);


        float x = 166, w = _card.X - x - 40;
        this.Write(PaperStyle.Abril, new Vector2(x, 88), _title, HorizontalAlignment.Left, -1, 42, AchArt.Ink, scale: S);
        this.Write(AchArt.JostBold, new Vector2(x + 2, 132), _name, HorizontalAlignment.Left, w, 26, AchArt.Teal, scale: S);
        for (int i = 0; i < _lines.Length; i++)
            this.Write(PaperStyle.Jost, new Vector2(x + 2, 180 + 34 * i), _lines[i], HorizontalAlignment.Left, w, 24, AchArt.Ink, scale: S);

        // [Esc] keep it
        DrawStyleBox(PaperStyle.Box(PaperStyle.Paper, 2, 2), new Rect2(KeepButton.Position + new Vector2(8, 9), new Vector2(58, 36)));
        this.Write(PaperStyle.Jost, KeepButton.Position + new Vector2(8, 34), Shortcuts.Label("back"), HorizontalAlignment.Center, 58, 19, AchArt.Ink, scale: S);
        this.Write(AchArt.JostSpaced, KeepButton.Position + new Vector2(80, 35), _keep, HorizontalAlignment.Left, -1, 21, _hoverKeep ? AchArt.Ink : AchArt.Brown, scale: S);

        AchArt.Card(this, YesButton, _hoverYes ? AchArt.Coral : AchArt.Red, 14, 3, new Vector2(4, 7), 1f);
        this.Write(AchArt.JostSpaced, YesButton.Position + new Vector2(0, 44), _yes, HorizontalAlignment.Center, YesButton.Size.X, 25, AchArt.Snow, scale: S);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        _icon(this, Origin + new Vector2(92, 98) * S, S);
    }
}
