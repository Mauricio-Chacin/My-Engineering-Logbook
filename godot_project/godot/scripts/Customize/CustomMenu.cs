using System;
using Godot;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Base class of the 4 Customize menus. A menu is a full-window 2D layer over
/// the top-down mat view. It edits <see cref="Look"/> and <see cref="Paint"/>
/// (copies made by the hub); the hub saves them when <see cref="Done"/> fires.
/// Shared parts: the DONE seal, and the FRONT / BACK flip control.
/// </summary>
public abstract partial class CustomMenu : Control
{
    /// <summary>DONE pressed: save and go back to the hub.</summary>
    public event Action Done;

    protected CustomizeHub Hub;
    protected LogbookLook Look => Hub.Editing;
    protected CoverPaint Paint => Hub.EditingPaint;
    protected float S => Size.Y / 720f;           // UI scale: 1 at 720 p

    private DoneSeal _seal;
    private Button _save;
    private Button _flip;

    public void Init(CustomizeHub hub) => Hub = hub;

    /// <summary>Top-left corner of the closed book on the mat (x, z meters) in this menu.</summary>
    public abstract Vector2 BookTopLeft(LogbookLook look);

    /// <summary>Called by the hub each time the menu opens.</summary>
    public virtual void Begin() => QueueRedraw();

    /// <summary>Called by the hub when the menu closes.</summary>
    public virtual void End() { }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>Adds the DONE seal and its label chip (bottom-right).</summary>
    protected void AddDone(string label)
    {
        _seal = new DoneSeal();
        _seal.Pressed += FireDone;
        AddChild(_seal);
        _save = CustomizeUi.Chip(label, FireDone);
        AddChild(_save);
    }

    /// <summary>Adds the round "Flip cover" button (front / back).</summary>
    protected void AddFlip()
    {
        _flip = CustomizeUi.Chip("⟲  Flip cover", () => Hub.SetFlipped(!Hub.Flipped));
        AddChild(_flip);
    }

    public void FireDone() => Done?.Invoke();

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        float s = S;
        if (_seal != null)
        {
            _seal.Scale = Vector2.One * 0.8f * s;
            _seal.Position = new Vector2(Size.X - 150 * s, Size.Y - 200 * s);
            _save.Scale = Vector2.One * s;
            _save.Position = new Vector2(Size.X - 170 * s, Size.Y - 62 * s);
        }
        if (_flip != null)
        {
            _flip.Scale = Vector2.One * s;
            _flip.Position = FlipAnchor + new Vector2(-70, 30) * s;
        }
        Layout(s);
        QueueRedraw();
    }

    /// <summary>Per-frame placement of the menu's own controls.</summary>
    protected virtual void Layout(float s) { }

    /// <summary>Where the FRONT / BACK pills sit (the flip button goes under them).</summary>
    protected virtual Vector2 FlipAnchor => new(Size.X - 190 * S, Size.Y * 0.42f);

    /// <summary>FRONT / BACK pills; the visible side is filled red.</summary>
    protected void DrawSidePills(float s)
    {
        if (_flip == null) return;
        Vector2 p = FlipAnchor;
        string[] names = { "FRONT", "BACK" };
        for (int i = 0; i < 2; i++)
        {
            bool on = (i == 1) == Hub.Flipped;
            var r = new Rect2(p + new Vector2(-72 + i * 74, -14) * s, new Vector2(70, 26) * s);
            var box = new StyleBoxFlat { BgColor = on ? PaperStyle.Coral : new Color(0, 0, 0, 0), BorderColor = CustomizeUi.Chalk };
            box.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
            box.SetCornerRadiusAll((int)(13 * s));
            DrawStyleBox(box, r);
            DrawString(PaperStyle.Jost, r.Position + new Vector2(0, 18 * s), names[i], HorizontalAlignment.Center, r.Size.X, (int)(13 * s), CustomizeUi.Chalk);
        }
    }

    /// <summary>Is the screen point over the menu's 2D panels (not the book)?
    /// Used so painting / dropping only happens on the book.</summary>
    protected bool OverControl(Vector2 p)
    {
        foreach (Node c in GetChildren())
            if (c is Control ctl && ctl.Visible && ctl.GetGlobalRect().HasPoint(p)) return true;
        return false;
    }
}
