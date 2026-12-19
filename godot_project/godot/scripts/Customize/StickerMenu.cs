using System;
using System.Collections.Generic;
using Godot;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Menu 2, "Stickers":
///   - a sticker pack on the left (about a quarter of the screen) with 4 tabs
///     (MINE, BASICS, TAGS, EE), pages and prev / next buttons, plus an
///     Upload slot in MINE (same sticker library as the logbook);
///   - drag a sticker with the glove onto the cover; drag a placed sticker to
///     move it, or off the book to remove it;
///   - the string tag: drop it (or click a placed one) and type its text;
///   - Flip cover (front / back), and DONE.
/// </summary>
public partial class StickerMenu : CustomMenu
{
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

    public override Vector2 BookTopLeft(LogbookLook look)
        => new(0.01f, -look.HeightCm / 200f - 0.01f);

    public override void _Ready()
    {
        base._Ready();
        AddChild(CustomizeUi.TitleTape("2", "STICKERS"));
        AddDone("Save & exit");
        AddFlip();

        _prev = CustomizeUi.Chip("  <  ", () => TurnPage(-1));
        _next = CustomizeUi.Chip("  >  ", () => TurnPage(+1));
        AddChild(_prev);
        AddChild(_next);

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
        Input.MouseMode = Input.MouseModeEnum.Hidden;     // the glove is drawn instead
        _page = 0;
    }

    public override void End()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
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
    private Rect2 Pack => new(new Vector2(36, 96) * S, new Vector2(Mathf.Max(300 * S, Size.X * 0.25f), 580 * S));
    private Rect2 PageArea => new(Pack.Position + new Vector2(16, 96) * S, new Vector2(Pack.Size.X - 32 * S, 390 * S));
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
        else if (ev is InputEventMouseMotion mm && _moving != null)
        {
            if (mm.Position.DistanceTo(_pressAt) > 4) _moved = true;
            Vector2 uv = Hub.ScreenToCover(mm.Position);
            _moving.U = uv.X;
            _moving.V = uv.Y;
            Hub.RefreshBook();
        }
    }

    private void Press(Vector2 p)
    {
        FinishTag();
        for (int i = 0; i < Stickers.Tabs.Length; i++)
            if (TabRect(i).HasPoint(p)) { _tab = i; _page = 0; return; }
        var items = Items();
        for (int k = 0; k < PerPage; k++)
        {
            int idx = _page * PerPage + k;
            if (idx >= items.Count || !Cell(k).HasPoint(p)) continue;
            if (items[idx] == UploadSlot) { _upload.PopupCentered(new Vector2I(800, 500)); return; }
            _dragId = items[idx];             // start dragging a new sticker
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
                _moving = st;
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
        var st = new CoverSticker
        {
            Side = Hub.Side, Id = id, U = uv.X, V = uv.Y,
            SizeCm = id == Stickers.TagId ? 6f : 3.5f,
            Rotation = id == Stickers.TagId ? -0.08f : (float)GD.RandRange(-0.15, 0.15),
        };
        Look.Stickers.Add(st);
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
        Input.MouseMode = Input.MouseModeEnum.Visible;      // a normal pointer while typing
    }

    /// <summary>Puts the typed text on the tag (also used by the demo).</summary>
    public void FinishTag()
    {
        if (_editingTag == null) return;
        _editingTag.Text = _tagEdit.Text.Trim();
        _editingTag = null;
        _tagEdit.Visible = false;
        if (IsVisibleInTree()) Input.MouseMode = Input.MouseModeEnum.Hidden;
        Hub.RefreshBook();
    }

    public void DemoType(string text) => _tagEdit.Text = text;
    public void DemoTab(int tab) { _tab = tab; _page = 0; }

    // ------------------------------------------------------------------ drawing
    public override void _Draw()
    {
        if (Size.Y < 10 || Look == null) return;
        float s = S;
        CustomizeUi.DrawSteps(this, 1, s);
        DrawPack(s);
        DrawSidePills(s);
        Vector2 m = GetLocalMousePosition();
        if (_dragId != null && Stickers.Texture(_dragId) is { } tex)
        {
            // Sticker under the glove, at about the size it will have on the cover.
            float cm = _dragId == Stickers.TagId ? 6f : 3.5f;
            float px = Hub.CoverToScreen(new Vector2(cm / Look.WidthCm, 0)).X - Hub.CoverToScreen(Vector2.Zero).X;
            DrawTextureRect(tex, new Rect2(m - new Vector2(px, px) / 2, new Vector2(px, px)), false);
        }
        if (_editingTag == null) Glove(m + new Vector2(-6, -4) * s, s, _dragId != null || _moving != null);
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
            DrawString(PaperStyle.Jost, new Vector2(-40 * s, 5 * s), Stickers.Tabs[i], HorizontalAlignment.Center, 80 * s, (int)(13 * s), CustomizeUi.Chalk);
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
        DrawString(PaperStyle.Abril, pk.Position + new Vector2(22, 66) * s, "STICKERS", HorizontalAlignment.Left, -1, (int)(34 * s), CustomizeUi.Chalk);
        DrawString(PaperStyle.Jost, new Vector2(pk.End.X - 120 * s, pk.Position.Y + 62 * s), Stickers.Tabs[_tab], HorizontalAlignment.Right, 100 * s, (int)(14 * s), CustomizeUi.Chalk);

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
                DrawString(PaperStyle.Jost, pic.GetCenter() + new Vector2(-pic.Size.X / 2, -2 * s), "+", HorizontalAlignment.Center, pic.Size.X, (int)(30 * s), dash);
                DrawString(PaperStyle.Jost, new Vector2(pic.Position.X, pic.End.Y - 6 * s), "UPLOAD", HorizontalAlignment.Center, pic.Size.X, (int)(11 * s), dash);
                continue;
            }
            if (Stickers.Texture(items[idx]) is { } tex) DrawTextureRect(tex, pic, false);
            if (items[idx] == Stickers.TagId)
                DrawString(GD.Load<FontFile>("res://assets/fonts/Pacifico-Regular.ttf"), pic.Position + new Vector2(pic.Size.X * 0.3f, pic.Size.Y * 0.56f), "Write...", HorizontalAlignment.Left, -1, (int)(12 * s), new Color(0.4f, 0.3f, 0.25f));
        }
        if (items.Count == 1 && _tab == 0)
            DrawString(PaperStyle.Jost, PageArea.Position + new Vector2(0, PageArea.Size.Y * 0.62f), "Your uploaded stickers live here", HorizontalAlignment.Center, PageArea.Size.X, (int)(13 * s), new Color(0.45f, 0.4f, 0.35f));
        var serif = new FontVariation { BaseFont = GD.Load<FontFile>("res://assets/fonts/Fraunces-Variable.ttf"), VariationTransform = new Transform2D(1, 0, 0.22f, 1, 0, 0) };
        DrawString(serif, new Vector2(pk.Position.X, pk.End.Y - 36 * s), $"Page {_page + 1} / {Pages}", HorizontalAlignment.Center, pk.Size.X, (int)(22 * s), CustomizeUi.Chalk);
    }

    /// <summary>The playful glove pointer (index finger points at the mouse).</summary>
    private void Glove(Vector2 m, float s, bool grabbing)
    {
        Color glove = new("FFFDF8"), line = PaperStyle.Ink;
        Vector2 o = m + new Vector2(6, 4) * s;
        var palm = new Rect2(o + new Vector2(-4, 26) * s, new Vector2(40, 34) * s);
        void Finger(Vector2 a, float len)
        {
            var r = new Rect2(a, new Vector2(11 * s, len * s));
            var sb = new StyleBoxFlat { BgColor = glove, BorderColor = line };
            sb.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
            sb.SetCornerRadiusAll((int)(6 * s));
            DrawStyleBox(sb, r);
        }
        if (!grabbing) Finger(o + new Vector2(-6, 0), 36);                 // pointing finger
        Finger(o + new Vector2(5, grabbing ? 18 : 14), 26);
        Finger(o + new Vector2(16, grabbing ? 20 : 16), 24);
        Finger(o + new Vector2(27, grabbing ? 22 : 19), 20);
        var pb = new StyleBoxFlat { BgColor = glove, BorderColor = line };
        pb.SetBorderWidthAll((int)Mathf.Max(1, 2 * s));
        pb.SetCornerRadiusAll((int)(12 * s));
        DrawStyleBox(pb, palm);
        DrawSetTransform(o + new Vector2(-8, 44) * s, -0.6f, Vector2.One);   // thumb
        DrawStyleBox(pb, new Rect2(new Vector2(-8, -6) * s, new Vector2(22, 12) * s));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        var cuff = new Rect2(o + new Vector2(-2, 58) * s, new Vector2(36, 12) * s);
        DrawRect(cuff, PaperStyle.Coral);
        DrawRect(cuff, line, false, 2 * s);
        DrawArc(o + new Vector2(18, 44) * s, 6 * s, 0.4f, 2.7f, 8, line, 1.5f * s);   // smile crease
    }
}
