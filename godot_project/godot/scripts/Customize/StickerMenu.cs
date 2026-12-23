using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 2, "Stickers" (everything on the cutting mat):
///   - a sticker pack on the left of the mat with 4 tabs
///     (MINE, BASICS, TAGS, EE), pages and prev / next buttons, plus an
///     Upload slot in MINE (same sticker library as the logbook);
///   - drag a sticker (the pointer is a hand) onto the cover; drag a placed sticker to
///     move it, or off the book to remove it;
///   - the string tag: drop it (or click a placed one) and type its text;
///   - the COVER SIDE switch (FRONT | BACK) flips the book.
/// </summary>
public partial class StickerMenu : CustomMenu
{
    protected override string Number => "2";
    protected override string Title => "STICKERS";
    protected override int Step => 1;
    protected override bool HasSideSwitch => true;

    private const int Cols = 3, Rows = 4, PerPage = Cols * Rows;
    private const string UploadSlot = "+upload";

    private int _tab = 1, _page;
    private string _dragId;              // sticker being dragged from the pack
    private CoverSticker _moving;        // placed sticker being moved
    private Vector2 _pressAt;
    private bool _moved;
    private LineEdit _tagEdit;
    private CoverSticker _editingTag;
    private FileDialog _upload;
    private Button _prev, _next;
    private Button _smaller, _bigger;    // resize the selected sticker
    private CoverSticker _selected;      // last sticker dropped / clicked (the one − / + resize)
    private const float MinCm = 1.5f, MaxCm = 10f, StepCm = 0.5f;

    public override Vector2 BookTopLeft(LogbookLook look)
        => new(-0.07f, -look.HeightCm / 200f - 0.01f);

    public override void _Ready()
    {
        base._Ready();
        // narrow window: the pack slides in from the left, side + size from the right
        _packDrawer = AddDrawer(-1, "STICKERS", () => PackAt.Grow(0).Merge(new Rect2(PackAt.Position, PackAt.Size + new Vector2(50 * S, 0))));
        _sideDrawer = AddDrawer(+1, "SIDE & SIZE", () =>
        {
            Vector2 a = M(SideSwitchAt.X, SideSwitchAt.Y), b = M(0.85f, 0.62f);
            return new Rect2(a - new Vector2(100, 40) * S, new Vector2(200 * S, b.Y - a.Y + 120 * S));
        });
        _prev = CustomizeUi.Chip("  <  ", () => TurnPage(-1));
        _next = CustomizeUi.Chip("  >  ", () => TurnPage(+1));
        AddChild(_prev);
        AddChild(_next);

        _smaller = CustomizeUi.Chip("  −  ", () => Resize(-StepCm));
        _bigger = CustomizeUi.Chip("  +  ", () => Resize(+StepCm));
        AddChild(_smaller);
        AddChild(_bigger);

        // Text field for the string tag.
        _tagEdit = new LineEdit { PlaceholderText = "Type to write on the tag", Visible = false, MaxLength = 28 };
        _tagEdit.AddThemeFontOverride("font", PaperStyle.Jost);
        _tagEdit.AddThemeStyleboxOverride("normal", PaperStyle.Box(PaperStyle.Paper));
        _tagEdit.AddThemeColorOverride("font_color", PaperStyle.Ink);
        _tagEdit.TextSubmitted += _ => FinishTag();
        _tagEdit.FocusExited += FinishTag;
        AddChild(_tagEdit);

        _upload = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            Filters = new[] { "*.png, *.jpg, *.jpeg, *.webp ; Pictures" },
            Title = "Choose a sticker picture",
            UseNativeDialog = true,
        };
        _upload.FileSelected += path =>
        {
            StickerLibrary.Import(path);
            _tab = 0;
            _page = Math.Max(0, (Items().Count - 1) / PerPage);
        };
        AddChild(_upload);
    }

    public override void Begin()
    {
        base.Begin();
        Cursors.Triangle();      // the same triangular pointer as the Log
        _page = 0;
    }

    /// <summary>Undo / Redo replaced the sticker list: forget the old objects.</summary>
    public override void Restored()
    {
        _editingTag = null;
        _tagEdit.Visible = false;
        _moving = null;
        _selected = null;
        base.Restored();
    }

    public override void End()
    {
        base.End();
        FinishTag();
        _dragId = null;
        _moving = null;
    }

    /// <summary>Stickers shown in the current tab (MINE ends with the Upload slot).</summary>
    private List<string> Items()
    {
        var list = Stickers.InTab(_tab);
        if (_tab == 0) list.Add(UploadSlot);
        return list;
    }

    private int Pages => Math.Max(1, (Items().Count + PerPage - 1) / PerPage);
    private void TurnPage(int d) => _page = Mathf.Clamp(_page + d, 0, Pages - 1);

    // ----------------------------------------------------------- screen layout
    // The pack sits on the left of the mat (its tabs stick out on its right edge).
    private int _packDrawer = -1, _sideDrawer = -1;
    protected override int SideSwitchDrawer => _sideDrawer;
    private Rect2 PackAt => new(M(0.015f, 0.15f), new Vector2(300, 530) * S);
    private Rect2 Pack => new(PackAt.Position + Shift(_packDrawer), PackAt.Size);
    private Rect2 PageArea => new(Pack.Position + new Vector2(16, 90) * S, new Vector2(Pack.Size.X - 32 * S, 350 * S));
    private Rect2 TabRect(int i) => new(new Vector2(Pack.End.X - 4 * S, Pack.Position.Y + (120 + i * 96) * S), new Vector2(40, 88) * S);

    private Rect2 Cell(int k)
    {
        Rect2 a = PageArea;
        var size = new Vector2(a.Size.X / Cols, a.Size.Y / Rows);
        return new Rect2(a.Position + new Vector2(k % Cols, k / Cols) * size, size);
    }

    protected override void Layout(float s)
    {
        _prev.Scale = _next.Scale = Vector2.One * s;
        _prev.Position = new Vector2(Pack.Position.X + 20 * s, Pack.End.Y - 66 * s);
        _next.Position = new Vector2(Pack.End.X - 20 * s - _next.Size.X * s, Pack.End.Y - 66 * s);
        _prev.Disabled = _page == 0;
        _next.Disabled = _page >= Pages - 1;
        // STICKER SIZE  [−] [+]  under the COVER SIDE switch
        Vector2 c = M(0.85f, 0.62f) + Shift(_sideDrawer);
        _smaller.Scale = _bigger.Scale = Vector2.One * s;
        _smaller.Position = c + new Vector2(-92, -2) * s;
        _bigger.Position = c + new Vector2(92 - _bigger.Size.X, -2) * s;
        bool has = _selected != null && Look.Stickers.Contains(_selected) && _selected.Side == Hub.Side;
        if (!has) _selected = null;
        _smaller.Disabled = !has || _selected.SizeCm <= MinCm;
        _bigger.Disabled = !has || _selected.SizeCm >= MaxCm;
        if (_editingTag != null)
        {
            _tagEdit.Scale = Vector2.One * s;
            _tagEdit.Size = new Vector2(240, 34);
            _tagEdit.Position = Hub.CoverToScreen(new Vector2(_editingTag.U, _editingTag.V)) + new Vector2(-120, -70) * s;
        }
    }

    // ------------------------------------------------------------------ input
    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed) Press(mb.Position);
            else Release(mb.Position);
        }
        else if (Hub.UseKey(ev)) AcceptEvent();
        else if (ev is InputEventMouseMotion mm && _moving != null)
        {
            if (mm.Position.DistanceTo(_pressAt) > 4) _moved = true;
            Vector2 uv = Hub.ScreenToCover(mm.Position);
            _moving.U = uv.X;
            _moving.V = uv.Y;
            Hub.RefreshBook();
        }
    }

    /// <summary>The wheel (or a key) over a placed sticker: bigger / smaller.</summary>
    public override bool UseKey(InputEvent ev)
    {
        bool bigger = Shortcuts.Hit(ev, "sticker.bigger", true);
        if (!bigger && !Shortcuts.Hit(ev, "sticker.smaller", true)) return false;
        CoverSticker under = StickerAt(ev is InputEventMouse m ? m.Position : GetLocalMousePosition());
        if (under == null) return false;
        _selected = under;
        Resize(bigger ? StepCm : -StepCm);
        return true;
    }

    private void Press(Vector2 p)
    {
        FinishTag();
        if (ClickSideSwitch(p)) return;
        for (int i = 0; i < Stickers.Tabs.Length; i++)
            if (TabRect(i).HasPoint(p)) { _tab = i; _page = 0; return; }
        var items = Items();
        for (int k = 0; k < PerPage; k++)
        {
            int idx = _page * PerPage + k;
            if (idx >= items.Count || !Cell(k).HasPoint(p)) continue;
            if (items[idx] == UploadSlot) { _upload.PopupCentered(new Vector2I(800, 500)); return; }
            _dragId = items[idx];             // start dragging a new sticker
            SetDrawer(-1, false);              // narrow window: the pack slides away so you can drop it
            return;
        }
        // A sticker already on the cover? (topmost first)
        Vector2 uv = Hub.ScreenToCover(p);
        for (int i = Look.Stickers.Count - 1; i >= 0; i--)
        {
            CoverSticker st = Look.Stickers[i];
            if (st.Side != Hub.Side) continue;
            Vector2 d = (uv - new Vector2(st.U, st.V)) * new Vector2(Look.WidthCm, Look.HeightCm);
            if (d.Length() < st.SizeCm * 0.45f)
            {
                Hub.Checkpoint();                  // undo step: before the move / removal
                _moving = st;
                _selected = st;
                _pressAt = p;
                _moved = false;
                Look.Stickers.RemoveAt(i);        // move it to the top of the pile
                Look.Stickers.Add(st);
                return;
            }
        }
    }

    private void Release(Vector2 p)
    {
        Vector2 uv = Hub.ScreenToCover(p);
        bool onBook = uv.X is >= 0 and <= 1 && uv.Y is >= 0 and <= 1;
        if (_dragId != null)
        {
            if (onBook) Drop(_dragId, uv);
            _dragId = null;
        }
        else if (_moving != null)
        {
            if (!onBook) Look.Stickers.Remove(_moving);         // dragged off the book: removed
            else if (!_moved && _moving.Id == Stickers.TagId) EditTag(_moving);
            _moving = null;
            Hub.RefreshBook();
        }
    }

    /// <summary>Adds a sticker to the cover facing up (also used by the demo).</summary>
    public CoverSticker Drop(string id, Vector2 uv)
    {
        Hub.Checkpoint();                          // undo step: before the new sticker
        var st = new CoverSticker
        {
            Side = Hub.Side, Id = id, U = uv.X, V = uv.Y,
            SizeCm = id == Stickers.TagId ? 7f : 3.5f,
            Rotation = id == Stickers.TagId ? -0.08f : (float)GD.RandRange(-0.15, 0.15),
        };
        Look.Stickers.Add(st);
        _selected = st;
        Hub.RefreshBook();
        if (id == Stickers.TagId) EditTag(st);
        return st;
    }

    private void EditTag(CoverSticker st)
    {
        _editingTag = st;
        _tagEdit.Text = st.Text;
        _tagEdit.Visible = true;
        _tagEdit.GrabFocus();
    }

    /// <summary>Puts the typed text on the tag (also used by the demo).</summary>
    public void FinishTag()
    {
        if (_editingTag == null) return;
        string text = _tagEdit.Text.Trim();
        CoverSticker tag = _editingTag;
        _editingTag = null;
        _tagEdit.Visible = false;
        if (text == tag.Text) return;
        Hub.Checkpoint();                          // undo step: before the new text
        // the checkpoint copied the list; edit the same tag in the live list
        tag.Text = text;
        Hub.RefreshBook();
    }

    /// <summary>Topmost placed sticker under a screen point (on the side facing up), or null.</summary>
    private CoverSticker StickerAt(Vector2 p)
    {
        Vector2 uv = Hub.ScreenToCover(p);
        for (int i = Look.Stickers.Count - 1; i >= 0; i--)
        {
            CoverSticker st = Look.Stickers[i];
            if (st.Side != Hub.Side) continue;
            Vector2 d = (uv - new Vector2(st.U, st.V)) * new Vector2(Look.WidthCm, Look.HeightCm);
            if (d.Length() < st.SizeCm * 0.45f) return st;
        }
        return null;
    }

    /// <summary>Makes the selected sticker bigger (+) or smaller (−), in cm (also used by the demo).</summary>
    public void Resize(float deltaCm)
    {
        if (_selected == null) return;
        float size = Mathf.Clamp(_selected.SizeCm + deltaCm, MinCm, MaxCm);
        if (Mathf.IsEqualApprox(size, _selected.SizeCm)) return;
        Hub.Checkpoint();                          // undo step: before the resize
        _selected.SizeCm = size;
        Hub.RefreshBook();
    }

    public void DemoType(string text) => _tagEdit.Text = text;
    public void DemoTab(int tab) { _tab = tab; _page = 0; }

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Size.Y < 10 || Look == null) return;
        float s = S;
        DrawCommon(s);
        DrawSizeControl(s);
        DrawPack(s);
        Vector2 m = GetLocalMousePosition();
        if (_dragId != null && Stickers.Texture(_dragId) is { } tex)
        {
            // Sticker under the hand, at about the size it will have on the cover.
            float cm = _dragId == Stickers.TagId ? 7f : 3.5f;
            float px = Hub.CoverToScreen(new Vector2(cm / Look.WidthCm, 0)).X - Hub.CoverToScreen(Vector2.Zero).X;
            DrawTextureRect(tex, new Rect2(m - new Vector2(px, px) / 2, new Vector2(px, px)), false);
        }
    }

    private void DrawPack(float s)
    {
        Rect2 pk = Pack;
        // tabs behind the pack edge
        Color[] tabColors = { new("3C89A4"), new("D9A93C"), new("9CA372"), new("D97688") };
        for (int i = 0; i < 4; i++)
        {
            Rect2 t = TabRect(i);
            if (i == _tab) t.Size += new Vector2(8 * s, 0);
            var tb = PaperStyle.Box(tabColors[i], 2, 3);
            tb.SetCornerRadiusAll((int)(6 * s));
            DrawStyleBox(tb, t);
            DrawSetTransform(t.GetCenter(), Mathf.Pi / 2, Vector2.One);
            this.Write(PaperStyle.Jost, new Vector2(-40 * s, 5 * s), Stickers.Tabs[i], HorizontalAlignment.Center, 80 * s, (int)(13 * s), CustomizeUi.Chalk);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
        var bg = PaperStyle.Box(PaperStyle.Coral, 3, 6);
        bg.SetCornerRadiusAll((int)(10 * s));
        DrawStyleBox(bg, pk);
        // spiral rings along the top
        int rings = (int)(pk.Size.X / (34 * s));
        for (int i = 0; i < rings; i++)
        {
            Vector2 c = pk.Position + new Vector2(24 * s + i * 34 * s, 0);
            DrawRect(new Rect2(c + new Vector2(-5, -16) * s, new Vector2(10, 30) * s), new Color("897D92"), false, 3 * s);
        }
        this.Write(PaperStyle.Abril, pk.Position + new Vector2(22, 66) * s, "STICKERS", HorizontalAlignment.Left, -1, (int)(34 * s), CustomizeUi.Chalk);
        this.Write(PaperStyle.Jost, new Vector2(pk.End.X - 120 * s, pk.Position.Y + 62 * s), Stickers.Tabs[_tab], HorizontalAlignment.Right, 100 * s, (int)(14 * s), CustomizeUi.Chalk);

        // white page with a dashed border
        Rect2 page = PageArea.Grow(6 * s);
        DrawStyleBox(PaperStyle.Box(new Color("FFFDF8"), 2, 3), page);
        DrawDashedLine(page.Position + new Vector2(8, 8) * s, new Vector2(page.End.X - 8 * s, page.Position.Y + 8 * s), new Color(0.6f, 0.5f, 0.4f, 0.5f), 1.2f, 6);
        var items = Items();
        for (int k = 0; k < PerPage; k++)
        {
            int idx = _page * PerPage + k;
            if (idx >= items.Count) break;
            Rect2 cell = Cell(k);
            Rect2 pic = new(cell.GetCenter() - Vector2.One * cell.Size.Y * 0.38f, Vector2.One * cell.Size.Y * 0.76f);
            if (items[idx] == UploadSlot)
            {
                Color dash = new(0.45f, 0.4f, 0.35f);
                DrawRect(pic, dash, false, 1.5f * s);
                this.Write(PaperStyle.Jost, pic.GetCenter() + new Vector2(-pic.Size.X / 2, -2 * s), "+", HorizontalAlignment.Center, pic.Size.X, (int)(30 * s), dash);
                this.Write(PaperStyle.Jost, new Vector2(pic.Position.X, pic.End.Y - 6 * s), "UPLOAD", HorizontalAlignment.Center, pic.Size.X, (int)(11 * s), dash);
                continue;
            }
            if (Stickers.Texture(items[idx]) is { } tex) DrawTextureRect(tex, pic, false);
            if (items[idx] == Stickers.TagId)
                this.Write(GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf"), pic.Position + new Vector2(pic.Size.X * 0.3f, pic.Size.Y * 0.56f), "Write...", HorizontalAlignment.Left, -1, (int)(12 * s), new Color(0.4f, 0.3f, 0.25f));
        }
        if (items.Count == 1 && _tab == 0)
            this.Write(PaperStyle.Jost, PageArea.Position + new Vector2(0, PageArea.Size.Y * 0.62f), "Your uploaded stickers live here", HorizontalAlignment.Center, PageArea.Size.X, (int)(13 * s), new Color(0.45f, 0.4f, 0.35f));
        var serif = new FontVariation { BaseFont = GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf"), VariationTransform = new Transform2D(1, 0, 0.22f, 1, 0, 0) };
        this.Write(serif, new Vector2(pk.Position.X, pk.End.Y - 36 * s), $"Page {_page + 1} / {Pages}", HorizontalAlignment.Center, pk.Size.X, (int)(22 * s), CustomizeUi.Chalk);
    }

    /// <summary>"STICKER SIZE" caption and value between the − / + buttons, and a
    /// dashed ring around the selected sticker.</summary>
    private void DrawSizeControl(float s)
    {
        Vector2 c = M(0.85f, 0.62f) + Shift(_sideDrawer);
        this.Write(PaperStyle.Jost, c + new Vector2(-92, -12) * s, "STICKER SIZE", HorizontalAlignment.Center, 184 * s, (int)(12 * s), CustomizeUi.Chalk);
        string value = _selected != null ? $"{_selected.SizeCm:0.0} cm" : "pick one";
        this.Write(PaperStyle.Jost, c + new Vector2(-50, 26) * s, value, HorizontalAlignment.Center, 100 * s, (int)(15 * s), CustomizeUi.Chalk);
        var hand = GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf");
        this.Write(hand, c + new Vector2(-92, 66) * s, "or mouse wheel on a sticker", HorizontalAlignment.Center, 184 * s, (int)(12 * s), CustomizeUi.Chalk);
        if (_selected == null || _moving != null) return;
        Vector2 center = Hub.CoverToScreen(new Vector2(_selected.U, _selected.V));
        float r = Hub.CoverToScreen(new Vector2(_selected.U + _selected.SizeCm * 0.55f / Look.WidthCm, _selected.V)).X - center.X;
        for (int k = 0; k < 24; k += 2)
            DrawArc(center, r, Mathf.Tau * k / 24f, Mathf.Tau * (k + 1) / 24f, 6, PaperStyle.Coral, 2f * s, true);
    }
}
