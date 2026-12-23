using System;
using Godot;
using MyEngineeringLogbook.Logbook.Pages;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 4, "Paper & cover" (the paper organizer; everything on the cutting mat):
///   - PAPER / COVER tabs at the bottom of the left panel switch what it offers;
///   - PAPER: Graph, Lined, Dotted, Blank. The preview is an open book (two
///     pages drawn with that pattern), and the log pages use it too;
///   - COVER: Leather, Faux leather, Vinyl, Fabric. The preview is the real
///     3D book with that material (the material never changes the color,
///     color only comes from the Paint menu). The COVER SIDE switch shows
///     the back.
/// </summary>
public partial class MaterialsMenu : CustomMenu
{
    protected override string Number => "4";
    protected override string Title => "PAPER & COVER";
    protected override int Step => 3;
    protected override bool HasSideSwitch => _cover;      // only the cover has two sides

    private bool _cover;                 // false = PAPER, true = COVER
    private Button _paperBtn, _coverBtn;
    private Button[] _options = new Button[4];

    public override Vector2 BookTopLeft(LogbookLook look)
        => new(-look.WidthCm / 200f + 0.03f, -look.HeightCm / 200f - 0.01f);

    public override void _Ready()
    {
        base._Ready();
        // narrow window: the panel slides in from the left, the cover side from the right
        _panelDrawer = AddDrawer(-1, "PAPER & COVER", () => PanelAt);
        _sideDrawer = AddDrawer(+1, "COVER SIDE", () =>
        {
            Vector2 a = M(SideSwitchAt.X, SideSwitchAt.Y);
            return new Rect2(a - new Vector2(100, 40) * S, new Vector2(200, 100) * S);
        }, () => _cover);
        _paperBtn = CustomizeUi.Chip("PAPER", () => SetMode(false));
        _coverBtn = CustomizeUi.Chip("COVER", () => SetMode(true));
        _paperBtn.ToggleMode = _coverBtn.ToggleMode = true;
        AddChild(_paperBtn);
        AddChild(_coverBtn);
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            _options[i] = CustomizeUi.Chip("", () => Choose(k));
            _options[i].ToggleMode = true;
            _options[i].Alignment = HorizontalAlignment.Left;
            _options[i].AddThemeFontSizeOverride("font_size", 22);
            AddChild(_options[i]);
            var swatch = new DrawBox { Position = new Vector2(12, 12), Size = new Vector2(54, 54), OnDraw = b => DrawSwatch(b, k) };
            _options[i].AddChild(swatch);
        }
    }

    public override void Begin()
    {
        base.Begin();
        SetMode(false);
    }

    public override void End()
    {
        base.End();
        PaperPattern.Kind = Hub.Look.Paper;   // the log uses the saved paper
        Hub.Book.Visible = true;              // paper mode hid the 3D book: show it again
    }

    public override void Restored() => Refresh();

    /// <summary>Switches between PAPER (false) and COVER (true).</summary>
    public void SetMode(bool cover)
    {
        _cover = cover;
        _paperBtn.SetPressedNoSignal(!cover);
        _coverBtn.SetPressedNoSignal(cover);
        var list = cover ? Materials.Covers : Materials.Papers;
        for (int i = 0; i < 4; i++) _options[i].Text = new string(' ', 14) + list[i].Name;   // room for the sample square
        Hub.Book.Visible = cover;              // the paper preview is drawn in 2D instead
        if (!cover && Hub.Flipped) Hub.SetFlipped(false);
        Refresh();
    }

    /// <summary>Picks option i of the current mode (also used by the demo).</summary>
    public void Choose(int i)
    {
        string id = (_cover ? Materials.Covers : Materials.Papers)[i].Id;
        if (id == (_cover ? Look.Cover : Look.Paper)) return;
        Hub.Checkpoint();                          // undo step: before the change
        if (_cover) Look.Cover = Materials.Covers[i].Id;
        else Look.Paper = Materials.Papers[i].Id;
        Refresh();
    }

    private void Refresh()
    {
        string cur = _cover ? Look.Cover : Look.Paper;
        var list = _cover ? Materials.Covers : Materials.Papers;
        for (int i = 0; i < 4; i++) _options[i].SetPressedNoSignal(list[i].Id == cur);
        Hub.RefreshBook();
        QueueRedraw();
    }

    /// <summary>Clicks on the COVER SIDE switch (cover mode) flip the book.</summary>
    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
            ClickSideSwitch(mb.Position);
    }

    // ------------------------------------------------------------------ layout
    private int _panelDrawer = -1, _sideDrawer = -1;
    protected override int SideSwitchDrawer => _sideDrawer;
    private Rect2 PanelAt => new(M(0.015f, 0.15f), new Vector2(330, 500) * S);
    private Rect2 Panel => new(PanelAt.Position + Shift(_panelDrawer), PanelAt.Size);

    protected override void Layout(float s)
    {
        Rect2 p = Panel;
        for (int i = 0; i < 4; i++)
        {
            _options[i].Scale = Vector2.One * s;
            _options[i].Size = new Vector2(290, 78);
            _options[i].Position = p.Position + new Vector2(20, 60 + i * 88) * s;
        }
        _paperBtn.Scale = _coverBtn.Scale = Vector2.One * s;
        _paperBtn.Size = _coverBtn.Size = new Vector2(150, 46);
        // the PAPER / COVER tabs sit inside the panel, at its bottom
        _paperBtn.Position = new Vector2(p.Position.X + 12 * s, p.End.Y - 60 * s);
        _coverBtn.Position = new Vector2(p.Position.X + 168 * s, p.End.Y - 60 * s);
    }

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Size.Y < 10 || Look == null) return;
        float s = S;
        DrawCommon(s);
        Rect2 p = Panel;
        var box = PaperStyle.Box(new Color("B79B8C"), 3, 6);       // the organizer's brown pocket
        box.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(box, p);
        this.Write(PaperStyle.Abril, p.Position + new Vector2(20, 44) * s, _cover ? "COVERS" : "PAPER", HorizontalAlignment.Left, -1, (int)(28 * s), CustomizeUi.Chalk);
        if (_cover) DrawCoverNote(s);
        else DrawOpenBook(s);
    }

    /// <summary>Small sample square at the left of each option button (drawn by its DrawBox).</summary>
    private void DrawSwatch(DrawBox box, int i)
    {
        if (Look == null) return;
        var r = new Rect2(Vector2.Zero, box.Size);
        if (_cover)
        {
            Color col = SideColor(Hub.Side);
            var (tex, strength, _) = Materials.Grain(Materials.Covers[i].Id);
            box.DrawRect(r, col);
            // grain sample: light / dark shading from the grain picture
            box.DrawTextureRect(tex, r, true, new Color(1, 1, 1, Mathf.Min(0.9f, strength * 2.2f)));
        }
        else
        {
            box.DrawRect(r, new Color("FFFDF8"));
            DrawPattern(box, Materials.Papers[i].Id, r, 8f);
        }
        box.DrawRect(r, PaperStyle.Ink, false, 1.5f);
    }

    /// <summary>A paper pattern inside a rectangle, with a given grid step.</summary>
    private static void DrawPattern(CanvasItem c, string kind, Rect2 r, float step)
    {
        Color rule = new(0.5f, 0.69f, 0.74f, 0.8f);
        if (kind is "lined" or "graph")
            for (float y = r.Position.Y + step; y < r.End.Y; y += step) c.DrawLine(new Vector2(r.Position.X, y), new Vector2(r.End.X, y), rule, 1f);
        if (kind == "graph")
            for (float x = r.Position.X + step; x < r.End.X; x += step) c.DrawLine(new Vector2(x, r.Position.Y), new Vector2(x, r.End.Y), rule, 1f);
        if (kind == "dotted")
            for (float y = r.Position.Y + step; y < r.End.Y; y += step)
                for (float x = r.Position.X + step; x < r.End.X; x += step) c.DrawCircle(new Vector2(x, y), 1.3f, rule);
    }

    /// <summary>Paper preview: an open book with two pages of the chosen paper.</summary>
    private void DrawOpenBook(float s)
    {
        // two pages side by side, as big as fits between the panel and the right column
        float h = Mat.Size.Y * 0.6f, w = h * PageGeometry.Width / PageGeometry.Height;
        // narrow window: the pages fill the part of the window no drawer covers
        Rect2 free = FreeRect();
        float maxW = Narrow ? free.Size.X * 0.42f : Mat.Size.X * 0.25f;
        if (w > maxW) { w = maxW; h = w * PageGeometry.Height / PageGeometry.Width; }
        var center = Narrow ? new Vector2(free.GetCenter().X, M(0.5f, 0.5f).Y) : M(0.57f, 0.47f);
        var cover = new Rect2(center - new Vector2(w + 14 * s, h / 2 + 10 * s), new Vector2(2 * w + 28 * s, h + 20 * s));
        var cb = new StyleBoxFlat { BgColor = new Color(Look.FrontColor), BorderColor = PaperStyle.Ink, ShadowColor = new Color(0, 0, 0, 0.3f), ShadowOffset = new Vector2(6, 8) * s, ShadowSize = 1 };
        cb.SetBorderWidthAll((int)(2 * s));
        cb.SetCornerRadiusAll((int)(Look.CornerMm * 1.2f * s));
        DrawStyleBox(cb, cover);
        float k = h / PageGeometry.Height;
        for (int side = 0; side < 2; side++)
        {
            var origin = new Vector2(side == 0 ? center.X - w : center.X, center.Y - h / 2);
            DrawRect(new Rect2(origin, new Vector2(w, h)), new Color("FFFDF8"));
            // the same lines and dots the log pages use, scaled down
            foreach (var (a, b) in PaperPattern.Lines(Look.Paper))
                DrawLine(origin + a * k, origin + b * k, new Color(0.5f, 0.69f, 0.74f, 0.6f), 1f, true);
            foreach (Vector2 d in PaperPattern.Dots(Look.Paper))
                DrawCircle(origin + d * k, 1.2f * s, new Color(0.5f, 0.69f, 0.74f, 0.9f));
            if (PaperPattern.HasMargin(Look.Paper))
                DrawLine(origin + new Vector2(PageGeometry.MarginX, PageGeometry.FirstRuleY - PageGeometry.Rule) * k,
                         origin + new Vector2(PageGeometry.MarginX, PageGeometry.LastRuleY) * k, new Color(0.85f, 0.46f, 0.53f, 0.7f), 1.2f);
            DrawRect(new Rect2(origin, new Vector2(w, h)), PaperStyle.Ink, false, 1.2f * s);
        }
        DrawLine(new Vector2(center.X, center.Y - h / 2), new Vector2(center.X, center.Y + h / 2), new Color(0, 0, 0, 0.35f), 3 * s);
        string name = Array.Find(Materials.Papers, p => p.Id == Look.Paper).Name;
        CustomizeUi.Tag(this, new Vector2(center.X, cover.End.Y + 26 * s), $"{name} paper · used by your log pages", s);
    }

    /// <summary>Cover mode: a small note under the 3D book naming the material.</summary>
    private void DrawCoverNote(float s)
    {
        string[] notes = { "Soft grain · stitched edge", "Smooth · fine grain", "Glossy", "Woven" };
        int i = Array.FindIndex(Materials.Covers, c => c.Id == Look.Cover);
        if (i < 0) return;
        Vector2 bottom = Hub.CoverToScreen(new Vector2(0.5f, 1f));
        CustomizeUi.Tag(this, bottom + new Vector2(0, 30 * s), $"{Materials.Covers[i].Name} · {notes[i]}", s);
    }
}
