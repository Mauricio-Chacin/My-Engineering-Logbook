using System;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// The menu at the bottom of the bookshelf, styled like a library ID card:
///   - photo, member name and how many logbooks are on the shelf;
///   - search bar (filters the shelf as you type);
///   - sort: NEW TO OLD, OLD TO NEW, FAVORITES;
///   - collections dropdown (show only one collection);
///   - EXP DATE, ID No. and a barcode, for the look.
/// The MENU tab on top slides the card down out of the way (and back).
/// Designed at 980 x 300 and scaled with the window.
/// </summary>
public partial class LibraryCard : Control
{
    private const float W = 980, H = 300;
    private readonly BookshelfScreen _shelf;
    private LineEdit _search;
    private Button[] _sort = new Button[3];
    private CollectionDropdown _collections;
    private float _hidden;                         // 0 = shown, 1 = slid down
    private bool _hide;
    private readonly string _member;
    private readonly int _idNo;

    public LibraryCard(BookshelfScreen shelf)
    {
        _shelf = shelf;
        string user = OS.GetEnvironment("USERNAME");
        if (user == "") user = OS.GetEnvironment("USER");
        _member = user == "" ? "ENGINEER" : user.ToUpper();
        _idNo = Math.Abs(_member.GetHashCode()) % 10000;
    }

    public bool DropdownOpen => _collections.IsOpen;
    public CollectionDropdown Collections => _collections;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(W, H);
        Rotation = -0.01f;
        _search = new LineEdit { PlaceholderText = "Search by name or course code...", Position = new Vector2(262, 124), Size = new Vector2(680, 54), ClearButtonEnabled = true };
        CollectionDropdown.StyleField(_search, 21);
        var pill = (StyleBoxFlat)_search.GetThemeStylebox("normal").Duplicate();
        pill.SetCornerRadiusAll(27);
        pill.ContentMarginLeft = 54;
        _search.AddThemeStyleboxOverride("normal", pill);
        var pillFocus = (StyleBoxFlat)_search.GetThemeStylebox("focus").Duplicate();
        pillFocus.SetCornerRadiusAll(27);
        pillFocus.ContentMarginLeft = 54;
        _search.AddThemeStyleboxOverride("focus", pillFocus);
        _search.TextChanged += t => { _shelf.Query = t; _shelf.Rebuild(); };
        AddChild(_search);

        string[] names = { "NEW TO OLD", "OLD TO NEW", "FAVORITES" };
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            _sort[i] = CustomizeUi.Chip(names[i], () => SetSort((BookshelfScreen.SortMode)k));
            _sort[i].ToggleMode = true;
            _sort[i].AddThemeFontSizeOverride("font_size", 14);
            _sort[i].Position = new Vector2(330 + i * 140, 196);
            _sort[i].Size = new Vector2(130, 40);
            AddChild(_sort[i]);
        }
        _collections = new CollectionDropdown { OpensUp = true, Position = new Vector2(756, 192), Size = new Vector2(186, 46) };
        _collections.Changed += c => { _shelf.CollectionFilter = c; _shelf.Rebuild(); };
        AddChild(_collections);
        Refresh();
    }

    public void SetSort(BookshelfScreen.SortMode m)
    {
        _shelf.Sort = m;
        Refresh();
        _shelf.Rebuild();
    }

    /// <summary>Puts the controls in step with the shelf's filters.</summary>
    public void Refresh()
    {
        if (_search == null) return;
        for (int i = 0; i < 3; i++) _sort[i].SetPressedNoSignal((int)_shelf.Sort == i);
        _search.Text = _shelf.Query;
        _collections.Value = _shelf.CollectionFilter;
        bool empty = _shelf.Lib.IsEmpty;
        _search.Editable = !empty;
        foreach (Button b in _sort) b.Disabled = empty;
        _collections.MouseFilter = empty ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        Modulate = Colors.White;
        QueueRedraw();
    }

    /// <summary>Is a screen point on the card (so the books behind it don't react)?</summary>
    public bool Covers(Vector2 p) => GetGlobalRect().Grow(10).HasPoint(p);

    public void Place(float s, Vector2 view)
    {
        Scale = Vector2.One * s;
        float shown = view.Y - (H - 12) * s, hidden = view.Y - 14 * s;
        Position = new Vector2((view.X - W * s) / 2, Mathf.Lerp(shown, hidden, _hidden));
    }

    public override void _Process(double delta)
    {
        _hidden = Mathf.MoveToward(_hidden, _hide ? 1f : 0f, (float)delta * 5f);
        QueueRedraw();
    }

    private Rect2 MenuTab => new(W / 2 - 70, -44, 140, 50);

    public override bool _HasPoint(Vector2 p) => new Rect2(Vector2.Zero, Size).HasPoint(p) || MenuTab.HasPoint(p);

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            if (MenuTab.HasPoint(mb.Position)) { _hide = !_hide; _collections.Close(); }
            AcceptEvent();
        }
    }

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        Font caps = new FontVariation { BaseFont = PaperStyle.Jost, SpacingGlyph = 4, VariationEmbolden = 0.5f };
        // MENU tab (teal, striped like the washi tape)
        var tab = PaperStyle.Box(new Color("2F7690"), 3, 0);
        tab.SetCornerRadiusAll(10);
        DrawStyleBox(tab, MenuTab);
        DrawString(caps, MenuTab.Position + new Vector2(0, 32), "MENU", HorizontalAlignment.Center, MenuTab.Size.X, 18, CustomizeUi.Chalk);

        // the card
        DrawRect(new Rect2(10, 12, W, H), new Color(0, 0, 0, 0.45f));
        var card = PaperStyle.Box(new Color("F5EAD4"), 3, 0);
        card.SetCornerRadiusAll(26);
        DrawStyleBox(card, new Rect2(0, 0, W, H));
        // wavy security lines
        for (int k = 0; k < 6; k++)
        {
            var pts = new Vector2[40];
            for (int i = 0; i < 40; i++) pts[i] = new Vector2(250 + i * 18, 92 + k * 30 + Mathf.Sin(i * 0.5f + k) * 6);
            DrawPolyline(pts, new Color("7FB1BD", 0.3f), 1.2f, true);
        }
        // red header
        var head = new StyleBoxFlat { BgColor = PaperStyle.Red, BorderColor = PaperStyle.Ink, CornerRadiusTopLeft = 26, CornerRadiusTopRight = 26 };
        head.SetBorderWidthAll(3);
        DrawStyleBox(head, new Rect2(0, 0, W, 60));
        DrawRect(new Rect2(W / 2 - 40, 16, 80, 16), new Color("4A2A1F"));
        DrawString(PaperStyle.Abril, new Vector2(28, 44), "Library Card", HorizontalAlignment.Left, -1, 30, CustomizeUi.Chalk);
        DrawString(caps, new Vector2(W - 400, 40), "ROOM SHELF · MEMBER ID", HorizontalAlignment.Right, 370, 15, CustomizeUi.Chalk);

        DrawPhoto(new Rect2(26, 78, 200, 196));

        DrawString(caps, new Vector2(262, 106), "MEMBER", HorizontalAlignment.Left, -1, 13, PaperStyle.Ink);
        DrawString(PaperStyle.Abril, new Vector2(342, 108), _member, HorizontalAlignment.Left, 300, 22, PaperStyle.Ink);
        DrawString(caps, new Vector2(660, 106), "LOGBOOKS", HorizontalAlignment.Left, -1, 13, PaperStyle.Ink);
        DrawString(PaperStyle.Abril, new Vector2(782, 108), _shelf.Lib.Books.Count.ToString(), HorizontalAlignment.Left, -1, 22, PaperStyle.Red);

        // magnifier inside the search pill
        Vector2 g = _search.Position + new Vector2(30, 25);
        DrawArc(g, 10, 0, Mathf.Tau, 20, PaperStyle.Ink, 3, true);
        DrawLine(g + new Vector2(7, 7), g + new Vector2(15, 15), PaperStyle.Ink, 4);

        DrawString(caps, new Vector2(262, 222), "SORT", HorizontalAlignment.Left, -1, 13, PaperStyle.Ink);
        // star on the FAVORITES chip
        Vector2 sc = _sort[2].Position + new Vector2(16, 20);
        var star = ShelfOverlay.StarPoints(sc, 8);
        var o = new Vector2[11];
        star.CopyTo(o, 0);
        o[10] = star[0];
        DrawPolyline(o, PaperStyle.Ink, 1.5f, true);

        DrawLine(new Vector2(262, 250), new Vector2(W - 36, 250), PaperStyle.Red, 1.5f);
        DrawString(caps, new Vector2(262, 280), "EXP DATE", HorizontalAlignment.Left, -1, 13, PaperStyle.Ink);
        DrawString(PaperStyle.Jost, new Vector2(352, 282), $"12 / {DateTime.Now.Year + 4}", HorizontalAlignment.Left, -1, 19, PaperStyle.Ink);
        DrawString(caps, new Vector2(470, 280), "ID No.", HorizontalAlignment.Left, -1, 13, PaperStyle.Ink);
        DrawString(PaperStyle.Jost, new Vector2(536, 282), _idNo.ToString("0000"), HorizontalAlignment.Left, -1, 19, PaperStyle.Ink);
        // barcode
        var rng = new RandomNumberGenerator { Seed = (ulong)_idNo + 7 };
        float x = 720;
        while (x < W - 40)
        {
            float bw = rng.RandiRange(1, 4);
            DrawRect(new Rect2(x, 260, bw, 26), PaperStyle.Ink);
            x += bw + rng.RandiRange(2, 4);
        }
    }

    /// <summary>The member photo: a smiling engineer in a cap and sunglasses.</summary>
    private void DrawPhoto(Rect2 r)
    {
        DrawRect(r, new Color("7FB1BD"));
        DrawRect(new Rect2(r.Position + new Vector2(0, r.Size.Y * 0.62f), new Vector2(r.Size.X, r.Size.Y * 0.38f)), new Color("3C89A4", 0.5f));
        Vector2 c = r.Position + new Vector2(r.Size.X / 2, r.Size.Y * 0.46f);
        // shoulders
        var body = new Vector2[16];
        for (int i = 0; i < 16; i++)
        {
            float a = Mathf.Pi + i * Mathf.Pi / 15;
            body[i] = new Vector2(c.X + Mathf.Cos(a) * 74, r.End.Y + Mathf.Sin(a) * 62);
        }
        DrawColoredPolygon(body, new Color("2F7690"));
        DrawPolyline(body, PaperStyle.Ink, 3, true);
        DrawColoredPolygon(new[] { new Vector2(c.X - 18, r.End.Y - 52), new Vector2(c.X, r.End.Y - 30), new Vector2(c.X + 18, r.End.Y - 52) }, new Color("F5EAD4"));
        // face
        DrawCircle(c, 50, new Color("D6B395"));
        DrawArc(c, 50, 0, Mathf.Tau, 40, PaperStyle.Ink, 3, true);
        // cap: dome + brim
        var cap = new Vector2[18];
        for (int i = 0; i < 17; i++)
        {
            float a = Mathf.Pi + i * Mathf.Pi / 16;
            cap[i] = new Vector2(c.X + Mathf.Cos(a) * 52, c.Y - 12 + Mathf.Sin(a) * 44);
        }
        cap[17] = cap[0];
        DrawColoredPolygon(cap[..17], PaperStyle.Red);
        DrawPolyline(cap, PaperStyle.Ink, 3, true);
        var brim = new[] { new Vector2(c.X + 30, c.Y - 14), new Vector2(c.X + 82, c.Y - 8), new Vector2(c.X + 48, c.Y - 4) };
        DrawColoredPolygon(brim, PaperStyle.Red);
        DrawPolyline(new[] { brim[0], brim[1], brim[2], brim[0] }, PaperStyle.Ink, 3, true);
        // sunglasses and smile
        DrawRect(new Rect2(c + new Vector2(-38, -2), new Vector2(32, 18)), PaperStyle.Ink);
        DrawRect(new Rect2(c + new Vector2(6, -2), new Vector2(32, 18)), PaperStyle.Ink);
        DrawLine(c + new Vector2(-6, 4), c + new Vector2(6, 4), PaperStyle.Ink, 3);
        DrawArc(c + new Vector2(0, 20), 16, 0.3f, Mathf.Pi - 0.3f, 12, PaperStyle.Ink, 3, true);
        DrawRect(r, PaperStyle.Ink, false, 3);
        // gold star badge in the corner
        Vector2 b = r.End - new Vector2(14, 16);
        DrawCircle(b, 24, new Color("E2B65A"));
        DrawArc(b, 24, 0, Mathf.Tau, 24, PaperStyle.Ink, 2, true);
        var st = ShelfOverlay.StarPoints(b, 14);
        var o = new Vector2[11];
        st.CopyTo(o, 0);
        o[10] = st[0];
        DrawPolyline(o, PaperStyle.Ink, 2, true);
    }
}
