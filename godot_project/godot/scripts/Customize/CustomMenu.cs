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

    /// <summary>The area the 2D parts are laid out in: the cutting mat on screen, or the
    /// whole window when the window is narrow (split screen) and the view zooms in.</summary>
    protected Rect2 Mat => Hub.UiFrame();
    /// <summary>Narrow window: side panels are pull-out drawers.</summary>
    protected bool Narrow => Hub.Narrow;
    /// <summary>UI scale: 1 when the mat is 690 px tall (a 720 p window).</summary>
    protected float S => Narrow
        ? Mathf.Max(0.3f, Mathf.Min(Mat.Size.Y / 690f, Mat.Size.X / 900f))
        : Mathf.Max(0.3f, Mathf.Min(Mat.Size.Y / 690f, Mat.Size.X / 1180f));
    /// <summary>Screen point at a fraction of the mat (0,0 top-left, 1,1 bottom-right).</summary>
    protected Vector2 M(float fx, float fy) => Mat.Position + new Vector2(fx, fy) * Mat.Size;

    protected virtual string Number => "1";
    protected virtual string Title => "";
    protected virtual int Step => 0;
    /// <summary>Does this menu show the COVER SIDE switch?</summary>
    protected virtual bool HasSideSwitch => false;
    /// <summary>Where the COVER SIDE switch is centered (mat fractions).</summary>
    protected virtual Vector2 SideSwitchAt => new(0.85f, 0.42f);
    /// <summary>The drawer the COVER SIDE switch belongs to in narrow windows (-1 = none).</summary>
    protected virtual int SideSwitchDrawer => -1;
    private Vector2 SideCenter => M(SideSwitchAt.X, SideSwitchAt.Y) + Shift(SideSwitchDrawer);

    private Control _title;
    private DoneSeal _seal;
    private Button _undo, _redo, _discard, _esc;

    public void Init(CustomizeHub hub) => Hub = hub;

    /// <summary>Top-left corner of the closed book on the mat (x, z meters) in this menu.</summary>
    public abstract Vector2 BookTopLeft(LogbookLook look);

    /// <summary>The part of the mat (x, z meters) a narrow window zooms in on:
    /// the book plus a small border. Menus with things around the book add room.</summary>
    public virtual Rect2 FocusRect(LogbookLook look)
        => new Rect2(BookTopLeft(look), new Vector2(look.WidthCm, look.HeightCm) / 100f).Grow(0.012f);

    // ---- Drawers: side panels that slide in from the window edge (narrow windows) ----

    /// <summary>A side panel. In a wide window it is simply shown; in a narrow one it
    /// hides behind the window edge with only a tab showing, and slides out when
    /// the tab is clicked. Side: -1 = left edge, +1 = right edge.
    /// Content = where the panel's parts are when fully out (screen rectangle).</summary>
    protected class Drawer
    {
        public int Side;
        public string Label;
        public Func<Rect2> Content;
        public Func<bool> Shown = () => true;
        public float Open, Target;     // 0 = hidden, 1 = out
    }

    protected readonly System.Collections.Generic.List<Drawer> Drawers = new();
    private DrawerTabs _tabs;

    protected int AddDrawer(int side, string label, Func<Rect2> content, Func<bool> shown = null)
    {
        Drawers.Add(new Drawer { Side = side, Label = label, Content = content, Shown = shown ?? (() => true) });
        return Drawers.Count - 1;
    }

    /// <summary>The panel behind a drawer's parts (its content plus a border).</summary>
    private Rect2 PanelRect(Drawer d)
    {
        Rect2 r = d.Content().Grow(16 * S);
        // stretch it to the window edge it slides from
        if (d.Side < 0) r = new Rect2(Mat.Position.X, r.Position.Y, r.End.X - Mat.Position.X, r.Size.Y);
        else r = new Rect2(r.Position.X, r.Position.Y, Mat.End.X - r.Position.X, r.Size.Y);
        return r;
    }

    /// <summary>How far a drawer's parts are moved right now (zero in wide windows
    /// and when the drawer is out). Add it to every position of the drawer's parts.</summary>
    protected Vector2 Shift(int id)
    {
        if (!Narrow || id < 0 || id >= Drawers.Count) return Vector2.Zero;
        Drawer d = Drawers[id];
        Rect2 r = PanelRect(d);
        float hidden = d.Side < 0 ? -(r.End.X - Mat.Position.X) : Mat.End.X - r.Position.X;
        return new Vector2(hidden * (1f - d.Open), 0);
    }

    /// <summary>The part of the window that no drawer covers (narrow windows).
    /// The book is framed inside it, so an open drawer pushes the book aside
    /// instead of covering it. In wide windows it is the whole mat.</summary>
    public Rect2 FreeRect()
    {
        Rect2 m = Mat;
        float left = 0, right = 0, tab = 40 * S;      // keep the drawer's tab clear too
        if (Narrow)
            foreach (Drawer d in Drawers)
            {
                if (!d.Shown() || d.Open <= 0f) continue;
                Rect2 r = PanelRect(d);
                if (d.Side < 0) left = Mathf.Max(left, (r.End.X + tab - m.Position.X) * d.Open);
                else right = Mathf.Max(right, (m.End.X - r.Position.X + tab) * d.Open);
            }
        return new Rect2(m.Position.X + left, m.Position.Y, m.Size.X - left - right, m.Size.Y);
    }

    /// <summary>Is the drawer out (or the window wide, where everything shows)?</summary>
    protected bool DrawerOut(int id) => !Narrow || (id >= 0 && id < Drawers.Count && Drawers[id].Open > 0.98f);

    /// <summary>Slides a drawer in (open = false) or out; only one is out at a time.</summary>
    protected void SetDrawer(int id, bool open)
    {
        for (int i = 0; i < Drawers.Count; i++) Drawers[i].Target = i == id && open ? 1f : 0f;
    }

    /// <summary>Demo / screenshots: slide drawer i out (or all in with -1).</summary>
    public void DemoDrawer(int i) { SetDrawer(i, i >= 0); }

    private Rect2 TabRect(Drawer d)
    {
        Rect2 panel = PanelRect(d);
        int i = Drawers.IndexOf(d);
        Vector2 shift = Shift(i);
        float w = 36 * S, h = Mathf.Max(120, d.Label.Length * 13 + 50) * S;
        float y = Mat.Position.Y + Mat.Size.Y * 0.3f + Drawers.FindAll(x => x.Side == d.Side && Drawers.IndexOf(x) < i).Count * (h + 16 * S);
        float x = d.Side < 0 ? panel.End.X + shift.X : panel.Position.X + shift.X - w;
        return new Rect2(x, y, w, h);
    }

    /// <summary>The tabs live on their own layer on top, so a click on a tab (or,
    /// with a drawer out, anywhere outside it, which slides it back) never
    /// reaches the menu below.</summary>
    private partial class DrawerTabs : Control
    {
        public CustomMenu Menu;

        public override bool _HasPoint(Vector2 p)
        {
            if (!Menu.Narrow) return false;
            foreach (Drawer d in Menu.Drawers)
            {
                if (!d.Shown()) continue;
                if (Menu.TabRect(d).HasPoint(p)) return true;
                if (d.Target > 0.5f && !Menu.PanelRect(d).HasPoint(p)) return true;   // click outside: close
            }
            return false;
        }

        public override void _GuiInput(InputEvent ev)
        {
            if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
            for (int i = 0; i < Menu.Drawers.Count; i++)
            {
                Drawer d = Menu.Drawers[i];
                if (d.Shown() && Menu.TabRect(d).HasPoint(mb.Position)) { Menu.SetDrawer(i, d.Target < 0.5f); AcceptEvent(); return; }
            }
            Menu.SetDrawer(-1, false);           // clicked outside the open drawer
            AcceptEvent();
        }

        public override void _Draw()
        {
            if (!Menu.Narrow) return;
            float s = Menu.S;
            foreach (Drawer d in Menu.Drawers)
            {
                if (!d.Shown()) continue;
                Rect2 t = Menu.TabRect(d);
                var box = new StyleBoxFlat { BgColor = PaperStyle.Coral, BorderColor = PaperStyle.Ink, ShadowColor = new Color(0, 0, 0, 0.3f), ShadowOffset = new Vector2(3, 3) * s, ShadowSize = 1 };
                box.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
                if (d.Side < 0) { box.CornerRadiusTopRight = box.CornerRadiusBottomRight = (int)(10 * s); }
                else { box.CornerRadiusTopLeft = box.CornerRadiusBottomLeft = (int)(10 * s); }
                DrawStyleBox(box, t);
                // label written along the tab, with an arrow showing which way it slides
                bool open = d.Target > 0.5f;
                string arrow = (d.Side < 0) == open ? "‹" : "›";
                DrawSetTransform(t.GetCenter(), d.Side < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2, Vector2.One);
                this.Write(PaperStyle.Jost, new Vector2(-t.Size.Y / 2, 5 * s), $"{arrow}  {d.Label}", HorizontalAlignment.Center, t.Size.Y, (int)(14 * s), CustomizeUi.Chalk);
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            }
        }
    }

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
        _esc = CustomizeUi.KeyChip("back to hub", FireDone, "back");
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

    public override void _EnterTree()
    {
        // drawer tabs: added once, kept as the top-most child (see DrawerTabs)
        if (_tabs != null) return;
        _tabs = new DrawerTabs { Menu = this };
        _tabs.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        CallDeferred(Node.MethodName.AddChild, _tabs);
    }

    public void FireDone() => Done?.Invoke();

    /// <summary>Shortcuts of this menu only; true if this was one of them.</summary>
    public virtual bool UseKey(InputEvent ev) => false;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        foreach (Drawer d in Drawers) d.Open = Mathf.MoveToward(d.Open, Narrow ? d.Target : 0f, (float)delta * 6f);
        if (_tabs != null) { MoveChild(_tabs, -1); _tabs.QueueRedraw(); }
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
        // narrow window: the panel behind each drawer that is (partly) out
        if (Narrow)
            for (int i = 0; i < Drawers.Count; i++)
            {
                if (Drawers[i].Open <= 0.001f || !Drawers[i].Shown()) continue;
                Rect2 r = PanelRect(Drawers[i]);
                r.Position += Shift(i);
                var bg = new StyleBoxFlat { BgColor = new Color("2F4A3C"), BorderColor = PaperStyle.Ink, ShadowColor = new Color(0, 0, 0, 0.35f), ShadowOffset = new Vector2(0, 4) * s, ShadowSize = 8 };
                bg.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
                bg.SetCornerRadiusAll((int)(12 * s));
                DrawStyleBox(bg, r);
            }
        // the 1-2-3-4 steps need room: only in wide windows
        if (!Narrow)
            CustomizeUi.DrawSteps(this, Step, s, new Vector2(Mat.End.X - 72 * s, Mat.Position.Y + 34 * s));
        Font f = PaperStyle.Jost;
        this.Write(f, _undo.Position + new Vector2(0, 58 * s), Shortcuts.Label("undo").ToUpperInvariant(), HorizontalAlignment.Center, 48 * s, (int)(10 * s), CustomizeUi.Chalk);
        this.Write(f, _redo.Position + new Vector2(0, 58 * s), Shortcuts.Label("redo").ToUpperInvariant(), HorizontalAlignment.Center, 48 * s, (int)(10 * s), CustomizeUi.Chalk);
        if (HasSideSwitch) DrawSideSwitch(s);
    }

    // ---- COVER SIDE switch (FRONT | BACK) -----------------------------------------
    private Rect2 SideRect(int i, float s)
    {
        Vector2 c = SideCenter;
        return new Rect2(c + new Vector2(-92 + i * 92, -18) * s, new Vector2(92, 36) * s);
    }

    private void DrawSideSwitch(float s)
    {
        Vector2 c = SideCenter;
        this.Write(PaperStyle.Jost, c + new Vector2(-92, -30) * s, "COVER SIDE", HorizontalAlignment.Center, 184 * s, (int)(12 * s), CustomizeUi.Chalk);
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
            this.Write(PaperStyle.Jost, r.Position + new Vector2(28 * s, 24 * s), names[i], HorizontalAlignment.Center, r.Size.X - 32 * s, (int)(14 * s), on ? CustomizeUi.Chalk : PaperStyle.Ink);
        }
        var hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");
        this.Write(hand, c + new Vector2(-92, 50) * s, "click to flip the logbook", HorizontalAlignment.Center, 184 * s, (int)(13 * s), CustomizeUi.Chalk);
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
