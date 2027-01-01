using System;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// The 2D parts of the bookshelf menu, drawn over the 3D shelf:
///   - "THE BOOKSHELF" tape and the [A / Esc] back to desk chip (top left);
///   - row up / down buttons and "ROW 1/2" (right side);
///   - hover: a gold glow around the spine, its tag at the top with a star;
///   - the + slot where the next logbook will stand (click: new logbook tag);
///   - the library card at the bottom (search, sort, collections);
///   - the new-logbook tag popup.
/// Sizes are designed for a 1920 x 1080 window and scaled by S.
/// </summary>
public partial class ShelfOverlay : Control
{
    private static readonly Color Gold = new("E2B65A");
    private static readonly Font Hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");

    private readonly BookshelfScreen _shelf;
    private Control _title;
    private Button _back;
    private LibraryCard _card;
    private TagPopup _popup;
    private Achievements.FinishPopup _finish;
    private DeletePopup _delete;
    private bool _lockHover, _trashHover;

    private BookshelfScreen.Spine _hover;          // spine under the mouse (or whose tag the mouse is on)
    private bool _plusHover;
    private string _flashId;                        // a logbook just placed: glow for a moment
    private float _flash;

    public ShelfOverlay(BookshelfScreen shelf) => _shelf = shelf;

    public float S
    {
        get
        {
            Vector2 v = GetViewportRect().Size;
            return v.X / v.Y < 1.25f ? v.X / 1250f : Mathf.Min(v.X / 1920f, v.Y / 1080f);        // split screen: bigger, to be readable
        }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        _title = new WashiTape { Size = new Vector2(330, 56), Rotation = -0.012f, MouseFilter = MouseFilterEnum.Ignore };
        var label = new Label { Text = "THE BOOKSHELF", Position = new Vector2(22, 8), Size = new Vector2(300, 40), VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontOverride("font", new FontVariation { BaseFont = PaperStyle.Jost, SpacingGlyph = 6, VariationEmbolden = 0.6f });
        label.AddThemeFontSizeOverride("font_size", 24);
        label.AddThemeColorOverride("font_color", CustomizeUi.Chalk);
        _title.AddChild(label);
        AddChild(_title);
        _back = CustomizeUi.KeyChip("back to desk", () => _shelf.Close(), "left", "back");
        AddChild(_back);

        _card = new LibraryCard(_shelf);
        AddChild(_card);
        _popup = new TagPopup(_shelf) { Visible = false };
        AddChild(_popup);
        _finish = new Achievements.FinishPopup();
        _finish.Confirmed += b => _shelf.Finish(b);
        AddChild(_finish);
        _delete = new DeletePopup();
        _delete.Confirmed += b => _shelf.Delete(b);
        AddChild(_delete);
        GetViewport().SizeChanged += () => { _shelf.Reframe(); QueueRedraw(); };
    }

    public bool PopupOpen => _popup.Visible || _finish.Visible || _delete.Visible;
    public TagPopup Popup => _popup;
    public Achievements.FinishPopup Finish => _finish;
    public DeletePopup Delete => _delete;
    public LibraryCard Card => _card;
    public void ClosePopup()
    {
        if (_finish.Visible) _finish.Close();
        else if (_delete.Visible) _delete.Close();
        else _popup.Close();
    }

    /// <summary>Called when the camera arrives at the shelf.</summary>
    public void Appear()
    {
        _card.Refresh();
        Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(this, "modulate:a", 1f, 0.25f);
    }

    /// <summary>Back to the plain state (no hover, popup closed).</summary>
    public void Reset()
    {
        _hover = null;
        _plusHover = false;
        if (_popup.Visible) _popup.Close();
        _finish.Close();
        _delete.Close();
    }

    /// <summary>A logbook was just put on the shelf: make it glow for a moment.</summary>
    public void Flash(string id) { _flashId = id; _flash = 2.2f; }

    // ------------------------------------------------------------ layout

    private Rect2 UpButton => new(new Vector2(Size.X - 105 * S, Size.Y * 0.31f), new Vector2(88, 88) * S);
    private Rect2 DownButton => new(new Vector2(Size.X - 105 * S, Size.Y * 0.31f + 230 * S), new Vector2(88, 88) * S);
    private Rect2 RowCard => new(new Vector2(Size.X - 108 * S, Size.Y * 0.31f + 125 * S), new Vector2(94, 62) * S);

    /// <summary>The hover tag at the top: above the spine, kept inside the window.</summary>
    private Rect2 TagRect(Rect2 spine)
    {
        float s = S, w = 430 * s, h = 84 * s;
        float x = Mathf.Clamp(spine.GetCenter().X - w / 2, 20 * s, Size.X - w - 350 * s);
        float y = Mathf.Max(70 * s, spine.Position.Y - h - 30 * s);
        return new Rect2(x, y, w, h);
    }
    private Rect2 StarRect(Rect2 tag) => new(tag.End + new Vector2(12, -tag.Size.Y / 2 - 36) * S, new Vector2(72, 72) * S);
    /// <summary>The "frequent" tab, in the middle of the top edge of the tag.</summary>
    private Rect2 FrequentRect(Rect2 tag) => new(tag.Position + new Vector2(tag.Size.X / 2 - 86 * S, -34 * S), new Vector2(172, 40) * S);

    /// <summary>The mouse is on the tag of the hovered logbook, on its buttons, or on the way up from the
    /// spine: a taller logbook behind them does not take the mouse.</summary>
    private bool OnTag(Vector2 m)
    {
        Rect2 spine = _shelf.SpineRect(_hover), tag = TagRect(spine);
        var way = new Rect2(spine.Position.X, tag.End.Y, spine.Size.X, Mathf.Max(0, spine.Position.Y - tag.End.Y));
        return tag.Merge(StarRect(tag)).Merge(LockRect(tag)).Merge(TrashRect(tag)).HasPoint(m) || FrequentRect(tag).Grow(8 * S).HasPoint(m) || way.HasPoint(m);
    }
    /// <summary>The padlock DONE button (finish the whole logbook), right of the star.</summary>
    private Rect2 LockRect(Rect2 tag) => new(tag.End + new Vector2(96, -tag.Size.Y / 2 - 52) * S, new Vector2(96, 100) * S);
    /// <summary>The trash can (delete the logbook), right of the padlock.</summary>
    private Rect2 TrashRect(Rect2 tag) => new(tag.End + new Vector2(208, -tag.Size.Y / 2 - 36) * S, new Vector2(72, 72) * S);

    /// <summary>Middle of the trash can of the hovered logbook (for the developer screenshots).</summary>
    public Vector2 TrashCenter => TrashRect(TagRect(_shelf.SpineRect(_hover))).GetCenter();

    /// <summary>A mouse of its own for the developer drives (null = the real one).</summary>
    public Vector2? Pointer;
    public Vector2 FrequentCenter => _hover == null ? Vector2.Zero : FrequentRect(TagRect(_shelf.SpineRect(_hover))).GetCenter();

    public override void _Process(double delta)
    {
        if (!_shelf.IsOpen) return;
        float s = S;
        _title.Scale = Vector2.One * s;
        _title.Position = new Vector2(150, 14) * s;
        _back.Scale = Vector2.One * s;
        _back.Position = new Vector2(150 + 350, 26) * s;
        _card.Place(s, Size);
        _popup.Place(s, Size);

        // hover: the spine under the mouse; keep it while the mouse is on its tag / star
        Vector2 m = Pointer ?? GetLocalMousePosition();
        BookshelfScreen.Spine hit = null;
        bool overUi = PopupOpen || _card.Covers(m) || _card.DropdownOpen;
        if (_hover != null) _hover = _shelf.Spines.Find(x => x.Book == _hover.Book) ?? _hover;       // the shelf was built again
        if (!overUi && !_shelf.Moving && _hover?.Row == _shelf.Row && OnTag(m)) hit = _hover;
        else if (!overUi && !_shelf.Moving)
            foreach (var sp in _shelf.Spines)
                if (sp.Row == _shelf.Row && _shelf.SpineRect(sp).Grow(4).HasPoint(m)) { hit = sp; break; }
        if (hit == null && _hover != null && !PopupOpen)
        {
            Rect2 tag = TagRect(_shelf.SpineRect(_hover));
            if (tag.Merge(FrequentRect(tag)).Merge(StarRect(tag)).Merge(LockRect(tag)).Merge(TrashRect(tag)).Grow(10 * s).HasPoint(m) || _shelf.SpineRect(_hover).Merge(tag).HasPoint(m)) hit = _hover;
        }
        if (hit != _hover) { _hover = hit; }
        _lockHover = _hover != null && LockRect(TagRect(_shelf.SpineRect(_hover))).HasPoint(m);
        _trashHover = _hover != null && TrashRect(TagRect(_shelf.SpineRect(_hover))).HasPoint(m);
        _plusHover = !overUi && _hover == null && _shelf.HasPlusSlot && _shelf.PlusRow == _shelf.Row && _shelf.PlusRect().Grow(10).HasPoint(m);
        _shelf.SetHover(_hover, (float)delta);
        MouseDefaultCursorShape = (_hover != null && (!_hover.Book.Pinned || !_lockHover)) || _plusHover ? CursorShape.PointingHand : CursorShape.Arrow;
        if (_flash > 0) _flash -= (float)delta;
        QueueRedraw();
    }

    // ------------------------------------------------------------ input

    public override void _GuiInput(InputEvent ev)
    {
        if (PopupOpen) return;
        if (ev is InputEventMouseButton { Pressed: true } mb)
        {
            if (_card.DropdownOpen) { _card.Collections.Close(); AcceptEvent(); return; }   // click outside the list: close it
            if (_shelf.UseKey(mb)) { AcceptEvent(); return; }          // the wheel: another row
            if (mb.ButtonIndex != MouseButton.Left) return;
            Vector2 p = mb.Position;
            if (UpButton.HasPoint(p)) { _shelf.GoToRow(_shelf.Row - 1); AcceptEvent(); return; }
            if (DownButton.HasPoint(p)) { _shelf.GoToRow(_shelf.Row + 1); AcceptEvent(); return; }
            if (_hover != null)
            {
                Rect2 tag = TagRect(_shelf.SpineRect(_hover));
                if (StarRect(tag).HasPoint(p)) { _shelf.ToggleFavorite(_hover.Book); AcceptEvent(); return; }
                if (FrequentRect(tag).HasPoint(p)) { _shelf.ToggleFrequent(_hover.Book); AcceptEvent(); return; }
                if (TrashRect(tag).HasPoint(p)) { _delete.Open(_hover.Book); _hover = null; AcceptEvent(); return; }   // confirm first
                if (LockRect(tag).HasPoint(p))
                {
                    if (!_hover.Book.Locked) { _finish.Open(_hover.Book); _hover = null; }   // confirm first
                    else if (!_hover.Book.Pinned) _shelf.Finish(_hover.Book);              // locked, story not pinned yet: carry on
                    AcceptEvent();
                    return;
                }
                if (mb.DoubleClick && _shelf.SpineRect(_hover).Grow(4).HasPoint(p)) { _shelf.Choose(_hover.Book); AcceptEvent(); return; }
            }
            if (_plusHover) { OpenPopup(); AcceptEvent(); }
        }
    }

    /// <summary>Opens the new-logbook tag (also used by the demo).</summary>
    public void OpenPopup()
    {
        _hover = null;
        _popup.Open();
    }

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        if (!_shelf.IsOpen) return;
        float s = S;
        DrawRowButtons(s);

        // + slot: the place where the next logbook will stand
        if (_shelf.HasPlusSlot && _shelf.PlusRow == _shelf.Row && !_shelf.Moving)
            DrawPlusSlot(_shelf.PlusRect(), s);

        // first launch: point at the + slot
        if (_shelf.Lib.IsEmpty && !_shelf.Moving)
        {
            Rect2 r = _shelf.PlusRect();
            Vector2 at = new(r.End.X + 40 * s, r.Position.Y + 10 * s);
            this.Write(Hand, at, "start here: add your first logbook", HorizontalAlignment.Left, -1, (int)(34 * s), CustomizeUi.Chalk);
            this.Write(Hand, new Vector2(Size.X * 0.42f, r.GetCenter().Y + 40 * s), "books stand here, left to right, oldest first", HorizontalAlignment.Left, -1, (int)(22 * s), new Color(CustomizeUi.Chalk, 0.6f));
        }
        else if (_shelf.Spines.Count == 0 && _shelf.Filtering)
            this.Write(Hand, new Vector2(Size.X * 0.3f, Size.Y * 0.35f), "no logbook matches", HorizontalAlignment.Left, -1, (int)(34 * s), CustomizeUi.Chalk);

        // a logbook just placed on the shelf glows for a moment
        if (_flash > 0 && _flashId != null)
        {
            var sp = _shelf.Spines.Find(x => x.Book.Id == _flashId);
            if (sp != null && sp.Row == _shelf.Row) DrawGlow(_shelf.SpineRect(sp), s, Mathf.Clamp(_flash, 0, 1));
        }

        if (_hover != null)
        {
            Rect2 spine = _shelf.SpineRect(_hover);
            DrawGlow(spine, s, 1f);
            DrawHoverTag(_hover.Book, TagRect(spine), spine, s);
        }
    }

    private void DrawGlow(Rect2 r, float s, float a)
    {
        r = r.Grow(10 * s);
        var box = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = new Color(Gold, 0.85f * a), ShadowColor = new Color(Gold, 0.45f * a), ShadowSize = (int)(18 * s) };
        box.SetBorderWidthAll((int)Mathf.Max(2, 5 * s));
        box.SetCornerRadiusAll((int)(14 * s));
        DrawStyleBox(box, r);
    }

    private void DrawRowButtons(float s)
    {
        int rows = _shelf.RowCount, row = _shelf.Row;
        DrawRound(UpButton, row > 0, true, s);
        DrawRound(DownButton, row < rows - 1, false, s);
        Rect2 c = RowCard;
        DrawStyleBox(PaperStyle.Box(PaperStyle.Paper, 2, 3), c);
        this.Write(PaperStyle.Jost, c.Position + new Vector2(0, 22 * s), "ROW", HorizontalAlignment.Center, c.Size.X, (int)(14 * s), PaperStyle.Ink);
        this.Write(PaperStyle.Abril, c.Position + new Vector2(0, 52 * s), $"{row + 1} / {rows}", HorizontalAlignment.Center, c.Size.X, (int)(24 * s), PaperStyle.Red);
    }

    private void DrawRound(Rect2 r, bool on, bool up, float s)
    {
        Vector2 c = r.GetCenter();
        float rad = r.Size.X / 2;
        float a = on ? 1f : 0.38f;
        DrawCircle(c + new Vector2(5, 7) * s, rad, new Color(0, 0, 0, 0.4f * a));
        DrawCircle(c, rad, new Color(PaperStyle.Paper, a));
        DrawArc(c, rad, 0, Mathf.Tau, 40, new Color(PaperStyle.Ink, a), 3.5f * s, true);
        float k = 16 * s, d = up ? -1 : 1;
        DrawPolyline(new[] { c + new Vector2(-k, -d * k * 0.45f), c + new Vector2(0, d * k * 0.55f), c + new Vector2(k, -d * k * 0.45f) }, new Color(PaperStyle.Ink, a), 5 * s, true);
    }

    private void DrawPlusSlot(Rect2 r, float s)
    {
        if (_plusHover) DrawGlow(r, s, 0.8f);
        var box = new StyleBoxFlat { BgColor = new Color(CustomizeUi.Chalk, 0.12f), BorderColor = new Color(CustomizeUi.Chalk, 0.8f) };
        box.SetBorderWidthAll((int)Mathf.Max(2, 3 * s));
        box.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(box, r);
        Vector2 c = r.GetCenter() - new Vector2(0, r.Size.Y * 0.1f);
        float rad = Mathf.Min(r.Size.X * 0.36f, 40 * s);
        DrawCircle(c + new Vector2(4, 5) * s, rad, new Color(0, 0, 0, 0.35f));
        DrawCircle(c, rad, _plusHover ? Gold : CustomizeUi.Chalk);
        DrawArc(c, rad, 0, Mathf.Tau, 32, PaperStyle.Ink, 3 * s, true);
        DrawLine(c - new Vector2(rad * 0.5f, 0), c + new Vector2(rad * 0.5f, 0), PaperStyle.Ink, 4 * s);
        DrawLine(c - new Vector2(0, rad * 0.5f), c + new Vector2(0, rad * 0.5f), PaperStyle.Ink, 4 * s);
        int fs = (int)Mathf.Max(9, 13 * s);
        this.Write(PaperStyle.Jost, new Vector2(r.Position.X - 20 * s, c.Y + rad + 26 * s), "NEW", HorizontalAlignment.Center, r.Size.X + 40 * s, fs, CustomizeUi.Chalk);
        this.Write(PaperStyle.Jost, new Vector2(r.Position.X - 20 * s, c.Y + rad + 26 * s + Letters.Size(this, fs) * 1.15f), "LOGBOOK", HorizontalAlignment.Center, r.Size.X + 40 * s, fs, CustomizeUi.Chalk);
    }

    private void DrawHoverTag(ShelfBook b, Rect2 tag, Rect2 spine, float s)
    {
        // string from the tag down to the spine
        DrawLine(new Vector2(tag.GetCenter().X, tag.End.Y), new Vector2(spine.GetCenter().X, spine.Position.Y - 12 * s), new Color(PaperStyle.Red, 0.8f), 2 * s, true);
        // the "frequent" tab stands behind the tag: colored = it is in the stack on the desk
        Rect2 fr = FrequentRect(tag);
        var tab = PaperStyle.Box(b.Frequent ? new Color("2F7690") : new Color("E3D3B5"), 3, 3);
        tab.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(tab, fr);
        Color on = b.Frequent ? PaperStyle.Paper : PaperStyle.Ink;
        for (int i = 0; i < 3; i++)
            DrawRect(new Rect2(fr.Position + new Vector2(16 + i % 2 * 3, 9 + i * 7) * s, new Vector2(24, 5) * s), on);
        this.Write(PaperStyle.Jost, fr.Position + new Vector2(50, 25) * s, "frequent", HorizontalAlignment.Left, fr.Size.X - 60 * s, (int)(19 * s), on);

        var box = PaperStyle.Box(PaperStyle.Paper, 3, 5);
        box.SetCornerRadiusAll((int)(14 * s));
        DrawStyleBox(box, tag);
        DrawCircle(tag.Position + new Vector2(26, tag.Size.Y / 2) * new Vector2(s, 1), 9 * s, PaperStyle.Ink);
        DrawCircle(tag.Position + new Vector2(26, tag.Size.Y / 2) * new Vector2(s, 1), 5 * s, new Color("5C3526"));
        Font bold = PaperStyle.Jost;
        float x = tag.Position.X + 50 * s;
        this.Write(bold, new Vector2(x, tag.Position.Y + 38 * s), b.Name, HorizontalAlignment.Left, tag.Size.X - 64 * s, (int)(24 * s), PaperStyle.Ink);
        string sub = $"Tag No. {b.Tag:000}";
        float sx = x;
        if (b.Collection != "")
        {
            DrawCircle(new Vector2(x + 8 * s, tag.Position.Y + 63 * s), 7 * s, _shelf.Lib.ColorOf(b.Collection));
            DrawArc(new Vector2(x + 8 * s, tag.Position.Y + 63 * s), 7 * s, 0, Mathf.Tau, 16, PaperStyle.Ink, 1.5f * s, true);
            sx += 22 * s;
            sub = $"{b.Collection} · {sub}";
        }
        this.Write(bold, new Vector2(sx, tag.Position.Y + 70 * s), sub, HorizontalAlignment.Left, tag.Size.X - 80 * s, (int)(17 * s), new Color(PaperStyle.Ink, 0.75f));

        // favorite star (click to toggle)
        Rect2 st = StarRect(tag);
        Vector2 c = st.GetCenter();
        float rad = st.Size.X / 2;
        DrawCircle(c + new Vector2(3, 4) * s, rad, new Color(0, 0, 0, 0.35f));
        DrawCircle(c, rad, PaperStyle.Paper);
        DrawArc(c, rad, 0, Mathf.Tau, 32, PaperStyle.Ink, 3 * s, true);
        Vector2[] star = StarPoints(c, rad * 0.62f);
        if (b.Favorite) DrawColoredPolygon(star, Gold);
        var outline = new Vector2[star.Length + 1];
        star.CopyTo(outline, 0);
        outline[^1] = star[0];
        DrawPolyline(outline, PaperStyle.Ink, 2.5f * s, true);

        // the padlock DONE button: finish the whole logbook (brass, not the round red entry seal)
        Rect2 lr = LockRect(tag);
        Vector2 lc = lr.GetCenter() + new Vector2(0, 4 * s);
        if (b.Pinned)
        {
            Achievements.AchArt.Padlock(this, lc, 0.55f * s, false, false);
            this.Write(Hand, new Vector2(lr.Position.X - 30 * s, lr.End.Y + 22 * s), "on your board", HorizontalAlignment.Center, lr.Size.X + 60 * s, (int)(18 * s), CustomizeUi.Chalk);
        }
        else Achievements.AchArt.Padlock(this, lc, 0.62f * s, _lockHover);
        // the trash can: delete the logbook
        Rect2 tr = TrashRect(tag);
        Vector2 tc = tr.GetCenter();
        float trad = tr.Size.X / 2;
        DrawCircle(tc + new Vector2(3, 4) * s, trad, new Color(0, 0, 0, 0.35f));
        DrawCircle(tc, trad, _trashHover ? PaperStyle.Red : PaperStyle.Paper);
        DrawArc(tc, trad, 0, Mathf.Tau, 32, PaperStyle.Ink, 3 * s, true);
        DeletePopup.TrashCan(this, tc, s, _trashHover ? PaperStyle.Paper : PaperStyle.Coral);

        if (_lockHover) DrawLockTip(new Vector2(lr.End.X + 10 * s, lr.Position.Y + 120 * s), s, b);
    }

    /// <summary>Dark tooltip next to the padlock: what it does.</summary>
    private void DrawLockTip(Vector2 at, float s, ShelfBook b)
    {
        string[] lines = b.Pinned ? new[] { "Finished", "This logbook is locked and", "pinned on your achievements board." }
            : b.Locked ? new[] { "Pin it to your board", "Locked. Write its story, add a", "photo and pin it to Achievements." }
            : new[] { "Finish this logbook", "Locks the whole book. You can", "still read it, never write in it.", "Then pin it to Achievements." };
        float w = 0;
        foreach (string l in lines) w = Mathf.Max(w, PaperStyle.Jost.GetStringSize(l, HorizontalAlignment.Left, -1, (int)(19 * s)).X);
        w += 40 * s;
        float h = (lines.Length * 28 + 24) * s;
        at.X = Mathf.Min(at.X, Size.X - w - 10 * s);
        var r = new Rect2(at, new Vector2(w, h));
        var sh = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f) };
        sh.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(sh, new Rect2(at + new Vector2(6, 7) * s, r.Size));
        var bg = new StyleBoxFlat { BgColor = PaperStyle.Ink };
        bg.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(bg, r);
        for (int i = 0; i < lines.Length; i++)
            this.Write(i == 0 ? Achievements.AchArt.JostBold : PaperStyle.Jost, at + new Vector2(20, 38 + i * 28) * s, lines[i], HorizontalAlignment.Left, -1, (int)(19 * s), i == 0 ? Gold : new Color("E8D9C0"));
    }

    /// <summary>A 5-pointed star around c.</summary>
    public static Vector2[] StarPoints(Vector2 c, float r)
    {
        var p = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = -Mathf.Pi / 2 + i * Mathf.Pi / 5;
            float k = i % 2 == 0 ? r : r * 0.45f;
            p[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * k;
        }
        return p;
    }
}
