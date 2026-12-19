using System;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Base class of the 4 Customize menus. A menu is a full-window 2D layer over
/// the top-down mat view, and EVERYTHING it shows sits on the cutting mat:
/// positions are given as fractions of the mat (see <see cref="M"/>).
/// It edits <see cref="Look"/> and <see cref="Paint"/> (copies made by the hub);
/// the hub saves them when DONE (or Esc) is pressed.
///
/// Shared parts, made here:
///   - the washi-tape title with the "Esc back to hub" key, and the 1-2-3-4 steps;
///   - bottom right: Undo (Ctrl+Z), Redo (Ctrl+Y), Discard changes, DONE seal;
///   - the COVER SIDE switch (FRONT | BACK): clicking it flips the logbook.
/// </summary>
public abstract partial class CustomMenu : Control
{
    /// <summary>DONE pressed: save and go back to the hub.</summary>
    public event Action Done;

    protected CustomizeHub Hub;
    protected LogbookLook Look => Hub.Editing;
    protected CoverPaint Paint => Hub.EditingPaint;

    /// <summary>The cutting mat on screen.</summary>
    protected Rect2 Mat => Hub.MatScreenRect();
    /// <summary>UI scale: 1 when the mat is 690 px tall (a 720 p window).</summary>
    protected float S => Mathf.Max(0.3f, Mathf.Min(Mat.Size.Y / 690f, Mat.Size.X / 1180f));
    /// <summary>Screen point at a fraction of the mat (0,0 top-left, 1,1 bottom-right).</summary>
    protected Vector2 M(float fx, float fy) => Mat.Position + new Vector2(fx, fy) * Mat.Size;

    protected virtual string Number => "1";
    protected virtual string Title => "";
    protected virtual int Step => 0;
    /// <summary>Does this menu show the COVER SIDE switch?</summary>
    protected virtual bool HasSideSwitch => false;
    /// <summary>Where the COVER SIDE switch is centered (mat fractions).</summary>
    protected virtual Vector2 SideSwitchAt => new(0.85f, 0.42f);

    private Control _title;
    private DoneSeal _seal;
    private Button _undo, _redo, _discard, _esc;

    public void Init(CustomizeHub hub) => Hub = hub;

    /// <summary>Top-left corner of the closed book on the mat (x, z meters) in this menu.</summary>
    public abstract Vector2 BookTopLeft(LogbookLook look);

    /// <summary>Called by the hub each time the menu opens.</summary>
    public virtual void Begin() => QueueRedraw();

    /// <summary>Called after Undo / Redo / Discard changed the look under the menu.</summary>
    public virtual void Restored() => QueueRedraw();

    /// <summary>Called by the hub when the menu closes.</summary>
    public virtual void End() => Cursors.Reset();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _title = CustomizeUi.TitleTape(Number, Title);
        AddChild(_title);
        _esc = CustomizeUi.KeyChip("Esc", "back to hub", FireDone);
        AddChild(_esc);

        _undo = CustomizeUi.Chip("↶", () => Hub.Undo());
        _redo = CustomizeUi.Chip("↷", () => Hub.Redo());
        _discard = CustomizeUi.Chip("✕  Discard changes", () => Hub.Discard());
        foreach (Button b in new[] { _undo, _redo })
        {
            b.AddThemeFontSizeOverride("font_size", 26);
            b.CustomMinimumSize = new Vector2(48, 44);
        }
        _discard.CustomMinimumSize = new Vector2(0, 44);
        AddChild(_undo);
        AddChild(_redo);
        AddChild(_discard);
        _seal = new DoneSeal();
        _seal.Pressed += FireDone;
        AddChild(_seal);
    }

    public void FireDone() => Done?.Invoke();

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        float s = S;
        _title.Scale = Vector2.One * s;
        _title.Position = M(0.015f, 0.025f);
        _esc.Scale = Vector2.One * s;
        _esc.Position = _title.Position + new Vector2(_title.Size.X + 18, 12) * s;

        // bottom-right cluster: undo, redo, discard, DONE (all on the mat)
        _seal.Scale = Vector2.One * 0.62f * s;
        _seal.Position = new Vector2(Mat.End.X, Mat.End.Y) - new Vector2(112, 112) * s;
        _discard.Scale = _undo.Scale = _redo.Scale = Vector2.One * s;
        _discard.Position = _seal.Position + new Vector2(-_discard.Size.X - 10, 34) * s;
        _redo.Position = _discard.Position + new Vector2(-58, 0) * s;
        _undo.Position = _redo.Position + new Vector2(-56, 0) * s;
        _undo.Disabled = !Hub.CanUndo;
        _redo.Disabled = !Hub.CanRedo;
        Layout(s);
        QueueRedraw();
    }

    /// <summary>Per-frame placement of the menu's own controls.</summary>
    protected virtual void Layout(float s) { }

    /// <summary>Shared drawing: steps, key captions under undo / redo, COVER SIDE switch.
    /// Menus call it first in their _Draw.</summary>
    protected void DrawCommon(float s)
    {
        CustomizeUi.DrawSteps(this, Step, s, new Vector2(Mat.End.X - 30 * s, Mat.Position.Y + 34 * s));
        Font f = PaperStyle.Jost;
        DrawString(f, _undo.Position + new Vector2(0, 58 * s), "CTRL+Z", HorizontalAlignment.Center, 48 * s, (int)(10 * s), CustomizeUi.Chalk);
        DrawString(f, _redo.Position + new Vector2(0, 58 * s), "CTRL+Y", HorizontalAlignment.Center, 48 * s, (int)(10 * s), CustomizeUi.Chalk);
        if (HasSideSwitch) DrawSideSwitch(s);
    }

    // ---- COVER SIDE switch (FRONT | BACK) -----------------------------------------
    private Rect2 SideRect(int i, float s)
    {
        Vector2 c = M(SideSwitchAt.X, SideSwitchAt.Y);
        return new Rect2(c + new Vector2(-92 + i * 92, -18) * s, new Vector2(92, 36) * s);
    }

    private void DrawSideSwitch(float s)
    {
        Vector2 c = M(SideSwitchAt.X, SideSwitchAt.Y);
        DrawString(PaperStyle.Jost, c + new Vector2(-92, -30) * s, "COVER SIDE", HorizontalAlignment.Center, 184 * s, (int)(12 * s), CustomizeUi.Chalk);
        var track = new StyleBoxFlat { BgColor = new Color("F3E9D6"), BorderColor = PaperStyle.Ink, ShadowColor = new Color(0, 0, 0, 0.3f), ShadowOffset = new Vector2(3, 4) * s, ShadowSize = 1 };
        track.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
        track.SetCornerRadiusAll((int)(20 * s));
        DrawStyleBox(track, new Rect2(SideRect(0, s).Position - new Vector2(4, 4) * s, new Vector2(192, 44) * s));
        string[] names = { "FRONT", "BACK" };
        for (int i = 0; i < 2; i++)
        {
            Rect2 r = SideRect(i, s);
            bool on = (i == 1) == Hub.Flipped;
            if (on)
            {
                var knob = new StyleBoxFlat { BgColor = PaperStyle.Coral, BorderColor = PaperStyle.Ink };
                knob.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
                knob.SetCornerRadiusAll((int)(17 * s));
                DrawStyleBox(knob, r);
            }
            // little book icon: the color of that side
            var icon = new Rect2(r.Position + new Vector2(12, 10) * s, new Vector2(12, 16) * s);
            DrawRect(icon, SideColor(i));
            DrawRect(icon, PaperStyle.Ink, false, 1.5f * s);
            DrawString(PaperStyle.Jost, r.Position + new Vector2(28 * s, 24 * s), names[i], HorizontalAlignment.Center, r.Size.X - 32 * s, (int)(14 * s), on ? CustomizeUi.Chalk : PaperStyle.Ink);
        }
        var hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");
        DrawString(hand, c + new Vector2(-92, 50) * s, "click to flip the logbook", HorizontalAlignment.Center, 184 * s, (int)(13 * s), CustomizeUi.Chalk);
    }

    /// <summary>The color a cover side mostly shows: its paint in the middle, else its base color.</summary>
    protected Color SideColor(int side)
    {
        Image img = Paint.Images[side];
        Color c = img.GetPixel(img.GetWidth() / 2, img.GetHeight() / 2);
        return c.A > 0.5f ? new Color(c, 1f) : new Color(side == 0 ? Look.FrontColor : Look.BackColor);
    }

    /// <summary>Handles a click on the COVER SIDE switch; true if it was hit.</summary>
    protected bool ClickSideSwitch(Vector2 p)
    {
        if (!HasSideSwitch) return false;
        float s = S;
        for (int i = 0; i < 2; i++)
            if (SideRect(i, s).Grow(4 * s).HasPoint(p))
            {
                Hub.SetFlipped(i == 1);
                return true;
            }
        return false;
    }
}
