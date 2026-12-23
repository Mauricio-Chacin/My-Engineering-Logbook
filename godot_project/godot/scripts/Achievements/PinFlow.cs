using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Export;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;
using MyEngineeringLogbook.Logbook.Text;
using MyEngineeringLogbook.Logbook.Tools;
using MyEngineeringLogbook.Logbook.UI;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// After a logbook is locked: the clear desk, seen from above, with a piece of
/// paper on the left and a polaroid on the right.
///   1. WRITE: the paper works like a logbook page (same toolbar, minus DONE),
///      with grey prompts (What is it? What did you learn? ...). CONTINUE.
///   2. PHOTO: the paper slides away; drop or choose a photo, fit it (drag,
///      zoom, turn), write the project's title on the polaroid's base.
///   3. PIN IT!: the story page and the fitted photo are saved as pictures,
///      the stats are counted, and Main turns the chair to the board.
/// Esc leaves at any time: the story is kept (story.json), and the padlock on
/// the shelf picks it up again.
///
/// Everything 2D is laid out on a 1920 x 1080 stage scaled to the window.
/// The story sheet always uses the standard page size and lined paper.
/// </summary>
public partial class PinFlow : Node
{
    public event Action Closed;                  // Esc: finish later
    public event Action<string> Pinned;          // Pin It!: the logbook's id

    private const int Page = 3;                  // the sheet is a lone right page: no shelf tag on it
    private static readonly Rect2 PaperRect = new(320, 150, 640, 640 * 980f / 700f);
    private static readonly string[] Headings = { "What is it?", "What did you learn?", "Problems you overcame", "Anything else?" };
    private static readonly string[] Hints = { "Describe the project in a few lines.", "New skills, tools, ideas…", "What broke, and how you fixed it.", "Anything you think is interesting." };

    private Camera3D _camera;
    private Node3D _desk;
    private Func<Transform3D> _deskPose;
    private CanvasLayer _layer;
    private Stage _stage;
    private Control _paperGroup;
    private Control _sheetView;
    private PageCanvas _canvas;
    private GhostHints _ghost;
    private FlowButton _continue, _back, _replace, _turnL, _turnR, _later;
    private Toolbar _toolbar;
    private Control _polaroid;
    private PhotoView _photo;
    private LineEdit _title;
    private Control _fitPanel;
    private HSlider _zoom;
    private PinItButton _pinIt;
    private Timer _blink, _save;
    private Label _note;

    private ShelfBook _book;
    private LogbookSession _session;
    private (float, float, float) _savedGeometry;
    private string _savedPaper;
    private bool _pointerDown, _selecting, _busy;
    public int Step { get; private set; }
    public bool IsOpen { get; private set; }
    public LogbookSession Session => _session;
    public PhotoView Photo => _photo;
    public LineEdit TitleField => _title;
    public FlowButton ContinueButton => _continue;
    public PinItButton PinButton => _pinIt;

    private static string Folder(ShelfBook b) => Library.FolderOf(b.Id);

    public void Setup(Camera3D camera, Node3D desk, Func<Transform3D> deskPose)
    {
        _camera = camera;
        _desk = desk;
        _deskPose = deskPose;
        _layer = new CanvasLayer { Layer = 3, Visible = false };
        AddChild(_layer);
        _stage = new Stage(this);
        _layer.AddChild(_stage);
        _blink = new Timer { WaitTime = 0.53 };
        _blink.Timeout += () => { if (_canvas != null) { _canvas.ShowCaret = !_canvas.ShowCaret && Step == 1; _canvas.QueueRedraw(); } };
        AddChild(_blink);
        _save = new Timer { WaitTime = 1.0, OneShot = true };
        _save.Timeout += SaveStory;
        AddChild(_save);
        GetWindow().FilesDropped += files => { if (IsOpen && Step == 2 && files.Length > 0) LoadPhoto(files[0]); };
    }

    // ------------------------------------------------------------ open / close

    /// <summary>Camera above the clear desk, looking straight down (top of the
    /// window = the far edge of the desk).</summary>
    private Transform3D TopPose()
    {
        Vector2 view = _camera.GetViewport().GetVisibleRect().Size;
        float aspect = view.X / Mathf.Max(1f, view.Y), tanV = Mathf.Tan(Mathf.DegToRad(25f));
        float d = Mathf.Min(0.70f / (2 * tanV), 1.45f / (2 * tanV * aspect));   // the desk top fills the window
        Vector3 c = _desk.GlobalPosition + new Vector3(0, 0.74f + d, 0);
        return new Transform3D(Basis.LookingAt(Vector3.Down, Vector3.Forward), c);
    }

    public void Start(ShelfBook b)
    {
        if (IsOpen) return;
        IsOpen = true;
        _book = b;
        _busy = false;
        // the story sheet: always the standard page, lined, pictures in this logbook's folder
        _savedGeometry = PageGeometry.Save();
        _savedPaper = PaperPattern.Kind;
        PageGeometry.UseStandard();
        PaperPattern.Kind = "lined";
        NotebookStore.RootOverride = Folder(b);

        Notebook nb = NotebookStore.LoadFrom(Achievement.StoryJson(b.Id)) ?? NewStory();
        _session = new LogbookSession(nb);
        _session.Changed += OnSessionChanged;
        BuildStage();
        CaretToFirstEmpty();

        Transform3D from = _camera.GlobalTransform, to = TopPose();
        float fov0 = _camera.Fov;
        Tween t = CreateTween();
        t.TweenMethod(Callable.From<float>(k =>
        {
            _camera.GlobalTransform = from.InterpolateWith(to, k);
            _camera.Fov = Mathf.Lerp(fov0, 50f, k);
        }), 0f, 1f, 1.1f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        t.TweenCallback(Callable.From(() =>
        {
            _layer.Visible = true;
            _stage.Modulate = new Color(1, 1, 1, 0);
            CreateTween().TweenProperty(_stage, "modulate:a", 1f, 0.3f);
            GoToStep(1, animate: false);
            _blink.Start();
        }));
    }

    /// <summary>A fresh story sheet: the four headings, each followed by an empty
    /// line where its grey hint shows until the user writes there.</summary>
    private static Notebook NewStory()
    {
        var e = new Entry { Id = 1, FirstPage = Page, Paragraphs = new List<Paragraph>() };
        foreach (string h in Headings)
        {
            e.Paragraphs.Add(new Paragraph { Kind = BlockKind.Subtitle, Runs = new List<Run> { new() { Text = h, Style = Fonts.Preset(BlockKind.Subtitle) } } });
            e.Paragraphs.Add(new Paragraph { Kind = BlockKind.Body, Runs = new List<Run> { new() { Style = Fonts.Preset(BlockKind.Body) } } });
        }
        return new Notebook { Entries = new List<Entry> { e } };
    }

    /// <summary>Caret on the first empty line under a heading.</summary>
    private void CaretToFirstEmpty()
    {
        var ps = _session.Current.Paragraphs;
        for (int i = 0; i < ps.Count; i++)
            if (ps[i].Kind == BlockKind.Body && ps[i].Length == 0)
                foreach (LaidLine l in _session.Text.Lines)
                    if (l.Para == i) { _session.Text.PlaceAt(Page, new Vector2(l.Left + 1, l.Top + l.Height / 2), false); return; }
    }

    private void SaveStory()
    {
        if (_session != null && _book != null) NotebookStore.SaveTo(_session.Notebook, Achievement.StoryJson(_book.Id));
    }

    /// <summary>Esc: leave, keep the draft (the padlock on the shelf resumes it).</summary>
    public void FinishLater()
    {
        if (!IsOpen || _busy) return;
        SaveStory();
        Leave(() => Closed?.Invoke(), toDesk: true);
    }

    private void Leave(Action then, bool toDesk)
    {
        IsOpen = false;
        _blink.Stop();
        _toolbar?.CloseMenus();
        _title?.ReleaseFocus();
        Tween fade = CreateTween();
        fade.TweenProperty(_stage, "modulate:a", 0f, 0.25f);
        fade.TweenCallback(Callable.From(() =>
        {
            _layer.Visible = false;
            _stage.Clear();
            PageGeometry.Restore(_savedGeometry);
            PaperPattern.Kind = _savedPaper;
            NotebookStore.RootOverride = null;
            _session = null;
        }));
        if (!toDesk) { fade.TweenCallback(Callable.From(then)); return; }
        Transform3D from = _camera.GlobalTransform, to = _deskPose();
        fade.TweenMethod(Callable.From<float>(k => _camera.GlobalTransform = from.InterpolateWith(to, k)), 0f, 1f, 0.9f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        fade.TweenCallback(Callable.From(then));
    }

    // ------------------------------------------------------------ the stage

    /// <summary>Builds the paper (with the toolbar), the polaroid and the buttons.</summary>
    private void BuildStage()
    {
        _stage.Clear();
        Control root = _stage.Root;

        // --- the polaroid (built first: the paper and toolbar draw over it in step 1)
        float pw = 680;
        var (m, side, ph) = AchArt.PolaroidSize(pw);
        _polaroid = new PolaroidFrame { Size = new Vector2(pw, ph), PivotOffset = new Vector2(pw, ph) / 2 };
        root.AddChild(_polaroid);
        _photo = new PhotoView { Position = new Vector2(m, m), Size = new Vector2(side, side) };
        _photo.ChooseRequested += ChoosePhoto;
        _photo.Changed += () => _zoom?.SetValueNoSignal(_photo.Zoom);
        _polaroid.AddChild(_photo);
        _title = new LineEdit
        {
            PlaceholderText = "Write the project's title…", MaxLength = 32, Alignment = HorizontalAlignment.Center,
            Position = new Vector2(m, m + side + 18), Size = new Vector2(side, 110), Flat = true,
            CaretBlink = true, ContextMenuEnabled = false,
        };
        foreach (string st in new[] { "normal", "focus", "read_only" }) _title.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
        _title.AddThemeFontOverride("font", AchArt.Hand);
        _title.AddThemeFontSizeOverride("font_size", 56);
        _title.AddThemeColorOverride("font_color", AchArt.Ink);
        _title.AddThemeColorOverride("font_placeholder_color", new Color("B5A58E"));
        _title.AddThemeColorOverride("caret_color", AchArt.Red);
        _title.AddThemeConstantOverride("caret_width", 3);
        _title.TextChanged += _ => UpdatePinIt();
        _title.TextSubmitted += _ => _title.ReleaseFocus();
        _polaroid.AddChild(_title);

        // --- the paper: a logbook page in page units, scaled to the sheet
        _paperGroup = new Control { Position = PaperRect.Position, Size = PaperRect.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(_paperGroup);
        float k = PaperRect.Size.X / PageGeometry.Width;
        _paperGroup.AddChild(new SheetShadow { Size = PaperRect.Size });
        _sheetView = new SheetInput(this) { Size = PageGeometry.Size, Scale = Vector2.One * k };
        _paperGroup.AddChild(_sheetView);
        _canvas = new PageCanvas { Session = _session, PageNumber = Page, Sheet = true, ShowCaret = true, ImagesDir = Path.Combine(Folder(_book), "images") };
        _sheetView.AddChild(_canvas);
        _ghost = new GhostHints(this) { Size = PageGeometry.Size };
        _sheetView.AddChild(_ghost);
        _continue = new FlowButton
        {
            Text = "CONTINUE", Icon = FlowButton.Glyph.ArrowRight, Bg = AchArt.Teal, Fg = AchArt.Snow, FontSize = 22, Stripes = true,
            Position = new Vector2(PaperRect.Size.X - 300, PaperRect.Size.Y - 86), Size = new Vector2(270, 62),
        };
        _continue.Pressed += () => GoToStep(2);
        _paperGroup.AddChild(_continue);

        // --- the toolbar on top of the paper (no DONE seal here)
        _toolbar = new Toolbar { TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        root.AddChild(_toolbar);
        _toolbar.Setup(_session, AppSettings.Load());
        _toolbar.StoryMode();
        _toolbar.PictureRequested += () => OpenPictureDialog("Insert a picture", InsertPicture);
        _toolbar.StickerImportRequested += () => OpenPictureDialog("Add a sticker (saved for later)", path =>
        {
            if (Image.LoadFromFile(path) == null) return;
            string id = StickerLibrary.Import(path);
            _toolbar.FillStickerMenu();
            _toolbar.UseSticker(id);
        });
        float ts = (PaperRect.Size.X + 220) / 1400f;
        _toolbar.Scale = Vector2.One * ts;

        // --- step 2: the fit panel, Pin It!, back to paper
        _fitPanel = new FitPanelBg { Position = new Vector2(1390, 150), Size = new Vector2(420, 420) };
        root.AddChild(_fitPanel);
        _zoom = new HSlider { MinValue = 1, MaxValue = 4, Step = 0.01, Value = 1, Position = new Vector2(40, 128), Size = new Vector2(340, 32) };
        StyleSlider(_zoom);
        _zoom.ValueChanged += v => { _photo.Zoom = (float)v; _photo.Clamp(); _photo.QueueRedraw(); };
        _fitPanel.AddChild(_zoom);
        _turnL = new FlowButton { Icon = FlowButton.Glyph.TurnLeft, Bg = AchArt.Paper, Position = new Vector2(40, 250), Size = new Vector2(74, 60), ShadowOffset = new Vector2(3, 4) };
        _turnL.Pressed += () => Turn(-1);
        _fitPanel.AddChild(_turnL);
        _turnR = new FlowButton { Icon = FlowButton.Glyph.TurnRight, Bg = AchArt.Paper, Position = new Vector2(130, 250), Size = new Vector2(74, 60), ShadowOffset = new Vector2(3, 4) };
        _turnR.Pressed += () => Turn(1);
        _fitPanel.AddChild(_turnR);
        _replace = new FlowButton { Text = "Replace photo…", Font = AchArt.JostBold, Bg = AchArt.White, Position = new Vector2(40, 336), Size = new Vector2(340, 56), ShadowOffset = new Vector2(3, 4) };
        _replace.Pressed += ChoosePhoto;
        _fitPanel.AddChild(_replace);

        _pinIt = new PinItButton { Position = new Vector2(1440, 820) };
        _pinIt.Pressed += () => _ = PinIt();
        root.AddChild(_pinIt);
        _back = new FlowButton { Text = "back to paper", Icon = FlowButton.Glyph.ArrowLeft, Font = AchArt.JostBold, FontSize = 20, Position = new Vector2(40, 975), Size = new Vector2(250, 60) };
        _back.Pressed += () => GoToStep(1);
        root.AddChild(_back);
        _later = new FlowButton
        {
            Text = "Esc   finish later (the padlock on the shelf picks it up again)", Font = PaperStyle.Jost, FontSize = 17,
            Bg = new Color(0, 0, 0, 0), BgHover = new Color(1, 1, 1, 0.25f), Border = 0, ShadowOffset = Vector2.Zero,
            Position = new Vector2(1240, 1030), Size = new Vector2(640, 36),
        };
        _later.Pressed += FinishLater;
        root.AddChild(_later);
        _note = new Label { Position = new Vector2(1250, 970), Size = new Vector2(620, 40), HorizontalAlignment = HorizontalAlignment.Right };
        _note.AddThemeFontOverride("font", AchArt.Hand);
        _note.AddThemeFontSizeOverride("font_size", 24);
        _note.AddThemeColorOverride("font_color", PaperStyle.Red);
        root.AddChild(_note);
        UpdatePinIt();
    }

    private static void StyleSlider(HSlider s)
    {
        var line = new StyleBoxFlat { BgColor = AchArt.Ink, ContentMarginTop = 3, ContentMarginBottom = 3 };
        line.SetCornerRadiusAll(3);
        var fill = new StyleBoxFlat { BgColor = AchArt.Coral, ContentMarginTop = 4, ContentMarginBottom = 4 };
        fill.SetCornerRadiusAll(4);
        s.AddThemeStyleboxOverride("slider", line);
        s.AddThemeStyleboxOverride("grabber_area", fill);
        s.AddThemeStyleboxOverride("grabber_area_highlight", fill);
        var knob = Image.CreateEmpty(34, 34, false, Image.Format.Rgba8);
        for (int y = 0; y < 34; y++)
            for (int x = 0; x < 34; x++)
            {
                float d = new Vector2(x - 16.5f, y - 16.5f).Length();
                if (d <= 16) knob.SetPixel(x, y, d > 13 ? AchArt.Ink : AchArt.Snow);
            }
        var tex = ImageTexture.CreateFromImage(knob);
        s.AddThemeIconOverride("grabber", tex);
        s.AddThemeIconOverride("grabber_highlight", tex);
        s.FocusMode = Control.FocusModeEnum.None;
        s.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    }

    /// <summary>Moves between WRITE (1) and PHOTO (2): the paper slides off to the
    /// left and the polaroid comes to the middle (and back).</summary>
    public void GoToStep(int step, bool animate = true)
    {
        Step = step;
        _toolbar.CloseMenus();
        bool write = step == 1;
        if (write) _title.ReleaseFocus();
        _sheetView.MouseFilter = write ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        _photo.Editable = !write;
        _photo.MouseFilter = write ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        _title.Editable = !write;
        _title.MouseFilter = write ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        _continue.Visible = write;
        _canvas.ShowCaret = write;
        _canvas.QueueRedraw();
        _note.Text = "";

        Vector2 paperPos = write ? PaperRect.Position : new Vector2(-420, 120);
        float paperA = write ? 1f : 0.7f;
        Vector2 polPos = write ? new Vector2(1290, 250) : new Vector2(620, 110);
        float polScale = write ? 520f / 680f : 1f, polRot = write ? 4f : 1f, polA = write ? 0.55f : 1f;
        // in step 1 the polaroid sits under the paper; in step 2 on top
        _stage.Root.MoveChild(_polaroid, write ? 0 : _stage.Root.GetChildCount() - 1);
        _stage.Root.MoveChild(_fitPanel, _stage.Root.GetChildCount() - 1);
        _stage.Root.MoveChild(_pinIt, _stage.Root.GetChildCount() - 1);
        _stage.Root.MoveChild(_back, _stage.Root.GetChildCount() - 1);

        Tween t = animate ? CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut) : null;
        void To(GodotObject o, string prop, Variant v) { if (t != null) t.TweenProperty(o, prop, v, 0.55f); else o.Set(prop, v); }
        To(_paperGroup, "position", paperPos);
        To(_paperGroup, "modulate:a", paperA);
        To(_polaroid, "position", polPos - _polaroid.Size * (1 - polScale) / 2);
        To(_polaroid, "scale", Vector2.One * polScale);
        To(_polaroid, "rotation", Mathf.DegToRad(polRot));
        To(_polaroid, "modulate:a", polA);
        To(_toolbar, "modulate:a", write ? 1f : 0f);
        _toolbar.Visible = write || t != null;
        if (!write && t != null) t.Chain().TweenCallback(Callable.From(() => _toolbar.Visible = Step == 1));
        PlaceToolbar(paperPos);
        _fitPanel.Visible = !write && _photo.Photo != null;
        _pinIt.Visible = !write;
        _back.Visible = !write;
        ((PolaroidFrame)_polaroid).ShowDropHint = _photo.Photo == null;
        _polaroid.QueueRedraw();
        _stage.Root.QueueRedraw();
        if (!write && _photo.Photo != null && _title.Text.Trim() == "") _title.CallDeferred(Control.MethodName.GrabFocus);
        SaveStory();
    }

    private void PlaceToolbar(Vector2 paperPos)
    {
        float ts = _toolbar.Scale.X, k = PaperRect.Size.X / PageGeometry.Width;
        _toolbar.Position = new Vector2(paperPos.X - 110, paperPos.Y + 100 * k - (_toolbar.Size.Y - 14) * ts);
    }

    private void UpdatePinIt()
    {
        bool ready = _photo?.Photo != null && _title != null && _title.Text.Trim() != "";
        _pinIt?.SetEnabled(ready);
        _stage?.Root.QueueRedraw();
    }

    // ------------------------------------------------------------ writing on the sheet

    private void OnSessionChanged()
    {
        _canvas?.QueueRedraw();
        _ghost?.QueueRedraw();
        _toolbar?.Refresh();
        _save.Start();
    }

    public void PointerPressed(Vector2 p, bool shift)
    {
        _toolbar.CloseMenus();
        if (!_session.CanEdit(Page)) return;
        var items = _session.Items;
        if (items.Current == Tool.Text && items.HitsMovable(Page, p)) { items.Current = Tool.Select; _toolbar.Refresh(); }
        if (items.Current == Tool.Select && !items.HitsItem(Page, p)) { items.Current = Tool.Text; items.Select(null); _toolbar.Refresh(); }
        _pointerDown = true;
        if (items.Current == Tool.Text)
        {
            _session.Text.PlaceAt(Page, p, shift);
            _selecting = true;
        }
        else items.PointerDown(Page, p);
    }

    public void PointerMoved(Vector2 p)
    {
        if (!_pointerDown) return;
        if (_selecting) _session.Text.PlaceAt(Page, p, true);
        else _session.Items.PointerMove(Page, p);
    }

    public void PointerReleased()
    {
        if (_pointerDown && !_selecting)
        {
            _session.Items.PointerUp();
            _session.Checkpoint();
            _toolbar.Refresh();
            CheckFits();
        }
        _pointerDown = _selecting = false;
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (!IsOpen || ev is not InputEventKey { Pressed: true } k) return;
        if (k.Keycode == Key.Escape)
        {
            if (_toolbar.AnyMenuOpen()) _toolbar.CloseMenus();
            else FinishLater();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Step != 1 || _busy) return;
        HandleKey(k);
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Typing on the sheet (the same keys as the logbook).</summary>
    public void HandleKey(InputEventKey k)
    {
        bool shift = k.ShiftPressed, ctrl = k.CtrlPressed || k.MetaPressed;
        var ed = _session.Text;
        if (ctrl && (k.Keycode == Key.Y || (k.Keycode == Key.Z && shift))) { _session.Redo(); return; }
        if (ctrl && k.Keycode == Key.Z) { _session.Undo(); return; }
        if (_session.Items.Current == Tool.Select && k.Keycode is Key.Delete or Key.Backspace) { _session.Items.DeleteSelected(); return; }
        if (ctrl && k.Keycode is Key.B or Key.I or Key.U)
        {
            _session.Items.Current = Tool.Text;
            if (k.Keycode == Key.B) ed.ApplyStyle(s => s with { Bold = !s.Bold });
            if (k.Keycode == Key.I) ed.ApplyStyle(s => s with { Italic = !s.Italic });
            if (k.Keycode == Key.U) ed.ApplyStyle(s => s with { Underline = !s.Underline });
            _toolbar.Refresh();
            return;
        }
        if (_session.Items.Current != Tool.Text) return;
        bool added = false;
        switch (k.Keycode)
        {
            case Key.Left: ed.MoveLeft(shift); break;
            case Key.Right: ed.MoveRight(shift); break;
            case Key.Up: ed.MoveVertical(-1, shift); break;
            case Key.Down: ed.MoveVertical(1, shift); break;
            case Key.Home: ed.MoveLineEdge(false, shift); break;
            case Key.End: ed.MoveLineEdge(true, shift); break;
            case Key.Backspace: ed.Backspace(); break;
            case Key.Delete: ed.DeleteForward(); break;
            case Key.Enter or Key.KpEnter: ed.NewParagraph(); added = true; break;
            case Key.A when ctrl: ed.SelectAll(); break;
            default:
                if (!ctrl && k.Unicode >= 32) { ed.Insert(char.ConvertFromUtf32((int)k.Unicode)); added = true; }
                break;
        }
        if (added && !CheckFits()) ed.Backspace();          // the story fits on one sheet
    }

    /// <summary>Types text (used by the demo / tests).</summary>
    public void Type(string text)
    {
        foreach (char ch in text)
        {
            if (ch == '\n') _session.Text.NewParagraph();
            else _session.Text.Insert(ch.ToString());
            if (!CheckFits()) { _session.Text.Backspace(); break; }
        }
    }

    /// <summary>Writes under heading number h (0..3), at the end of its line (demo / tests).</summary>
    public void WriteUnder(int h, string text)
    {
        int para = 2 * h + 1;
        LaidLine last = null;
        foreach (LaidLine l in _session.Text.Lines) if (l.Para == para) last = l;
        if (last == null) return;
        _session.Text.PlaceAt(Page, new Vector2(PageGeometry.Width, last.Top + last.Height / 2), false);
        Type(text);
    }

    /// <summary>False (and a note) when the story ran past the one sheet.</summary>
    private bool CheckFits()
    {
        bool fits = _session.Current.LastPage <= Page;
        _note.Text = fits ? "" : "The story fits on one sheet: make it shorter";
        return fits;
    }

    private void OpenPictureDialog(string title, Action<string> onPicked)
    {
        var dlg = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = title,
            Filters = new[] { "*.png, *.jpg, *.jpeg, *.webp ; Pictures" },
        };
        dlg.FileSelected += path => { onPicked(path); dlg.QueueFree(); };
        dlg.Canceled += dlg.QueueFree;
        AddChild(dlg);
        dlg.PopupCentered(new Vector2I(900, 600));
    }

    private void InsertPicture(string path)
    {
        Image img = Image.LoadFromFile(path);
        if (img == null) return;
        string file = NotebookStore.ImportImage(path);
        var (page, top, _) = _session.Text.CaretRect();
        _session.Items.AddImage(Page, file, new Vector2(img.GetWidth(), img.GetHeight()), page == Page ? top.Y : PageGeometry.FirstRuleY);
        _toolbar.Refresh();
        CheckFits();
    }

    // ------------------------------------------------------------ the photo

    private void ChoosePhoto() => OpenPictureDialog("Choose a photo of the project", LoadPhoto);

    /// <summary>Puts a photo in the polaroid (file dialog, drag and drop, demo).</summary>
    public void LoadPhoto(string path)
    {
        Image img = Image.LoadFromFile(path);
        if (img == null) { _note.Text = "Could not open that picture"; return; }
        // big photos are scaled down: the polaroid is baked at 800 px
        float k = 1600f / Mathf.Max(img.GetWidth(), img.GetHeight());
        if (k < 1) img.Resize((int)(img.GetWidth() * k), (int)(img.GetHeight() * k), Image.Interpolation.Lanczos);
        img.GenerateMipmaps();
        _photo.Photo = ImageTexture.CreateFromImage(img);
        _photo.Zoom = 1;
        _photo.Turns = 0;
        _photo.Offset = Vector2.Zero;
        _zoom.SetValueNoSignal(1);
        _photo.QueueRedraw();
        _note.Text = "";
        _fitPanel.Visible = Step == 2;
        ((PolaroidFrame)_polaroid).ShowDropHint = false;
        _polaroid.QueueRedraw();
        UpdatePinIt();
        if (_title.Text.Trim() == "") _title.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void Turn(int dir)
    {
        _photo.Turns = ((_photo.Turns + dir) % 4 + 4) % 4;
        _photo.Clamp();
        _photo.QueueRedraw();
    }

    // ------------------------------------------------------------ Pin It!

    public async Task PinIt()
    {
        if (_busy || _photo.Photo == null || _title.Text.Trim() == "") return;
        _busy = true;
        _blink.Stop();
        _title.ReleaseFocus();
        SaveStory();
        string id = _book.Id;

        // the story page, drawn once at 2x (it never changes again)
        var holder = new Control { Scale = Vector2.One * 2 };
        holder.AddChild(new PageCanvas { Session = _session, PageNumber = Page, Sheet = true, ShowCaret = false, ImagesDir = Path.Combine(Folder(_book), "images") });
        _session.Items.Select(null);
        Image story = await Snapshot.Render(this, holder, new Vector2I((int)PageGeometry.Width * 2, (int)PageGeometry.Height * 2), AchArt.White);
        story.SavePng(Achievement.StoryPng(id));

        // the photo as it was fitted in the window
        var view = new PhotoView { Photo = _photo.Photo, Zoom = _photo.Zoom, Turns = _photo.Turns, Offset = _photo.Offset, Editable = false, Size = new Vector2(800, 800) };
        Image photo = await Snapshot.Render(this, view, new Vector2I(800, 800), new Color("DCCFB7"));
        photo.SavePng(Achievement.PolaroidPng(id));

        Achievement a = Achievement.FromLogbook(_book, _title.Text);
        a.Save(id);
        _book.PinnedOn = a.PinnedOn;
        Library.Instance.Save();
        GD.Print($"[PinFlow] pinned {_book.Name}: \"{a.Title}\", {a.Entries} entries, {a.Pages} pages, streak {a.Streak}, problem x{a.Problems}");

        // the pin goes in: paper and polaroid come together, then everything leaves
        Tween t = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        t.TweenProperty(_paperGroup, "position", new Vector2(560, 160), 0.5f);
        t.TweenProperty(_paperGroup, "modulate:a", 1f, 0.5f);
        t.TweenProperty(_polaroid, "position", new Vector2(760, 420), 0.5f);
        t.TweenProperty(_polaroid, "scale", Vector2.One * 0.62f, 0.5f);
        t.TweenProperty(_fitPanel, "modulate:a", 0f, 0.3f);
        t.TweenProperty(_pinIt, "modulate:a", 0f, 0.3f);
        t.TweenProperty(_back, "modulate:a", 0f, 0.3f);
        t.Chain().TweenCallback(Callable.From(() => { _stage.PinDrop = true; _stage.Root.QueueRedraw(); }));
        t.Chain().TweenInterval(0.6f);
        await ToSignal(t, Tween.SignalName.Finished);
        _stage.PinDrop = false;
        Leave(() => Pinned?.Invoke(id), toDesk: true);
    }

    // ============================================================ small controls

    /// <summary>The 1920 x 1080 design stage, scaled and centered in the window.</summary>
    private partial class Stage : Control
    {
        private readonly PinFlow _flow;
        public Control Root;
        public bool PinDrop;
        public Stage(PinFlow flow) => _flow = flow;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            Root = new StageRoot(_flow, this) { Size = new Vector2(1920, 1080), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(Root);
        }

        public void Clear()
        {
            foreach (Node n in Root.GetChildren()) n.QueueFree();
        }

        public override void _Process(double delta)
        {
            float s = Mathf.Min(Size.X / 1920f, Size.Y / 1080f);
            Root.Scale = Vector2.One * s;
            Root.Position = (Size - new Vector2(1920, 1080) * s) / 2;
        }
    }

    /// <summary>Draws the step tag (Write · Photo · Pin It!) and the hand-written notes.</summary>
    private partial class StageRoot : Control
    {
        private readonly PinFlow _f;
        private readonly Stage _stage;
        public StageRoot(PinFlow f, Stage stage) { _f = f; _stage = stage; }

        public override void _Draw()
        {
            if (!_f.IsOpen && !_stage.PinDrop) return;
            DrawStepTag(_f.Step);
            if (_f.Step == 1)
                Note(new Vector2(1440, 220), "the polaroid waits for step 2", -0.05f);
            else if (_f._pinIt != null && !_f._pinIt.Enabled)
            {
                Note(new Vector2(1500, 780), "lights up once it has", -0.05f);
                Note(new Vector2(1500, 808), "a photo and a title", -0.05f);
            }
            else Note(new Vector2(1000, 1000), "type the title on the bottom of the polaroid", -0.03f);
            if (_stage.PinDrop) AchArt.Pushpin(this, new Vector2(820, 440), 2f);
        }

        private void Note(Vector2 p, string text, float rot)
        {
            DrawSetTransformMatrix(new Transform2D(rot, p));
            DrawString(AchArt.Hand, Vector2.Zero, text, HorizontalAlignment.Left, -1, 24, AchArt.Ink);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        private void DrawStepTag(int n)
        {
            float x = 1316, y = 40;               // left of Loria's phone
            DrawSetTransformMatrix(new Transform2D(Mathf.DegToRad(1.5f), new Vector2(x + 210, y + 37)) * new Transform2D(0, new Vector2(-x - 210, -y - 37)));
            AchArt.Card(this, new Rect2(x, y, 420, 74), AchArt.Snow, 10, 3, new Vector2(6, 8), 0.3f);
            string[] names = { "Write", "Photo", "Pin It!" };
            for (int i = 0; i < 3; i++)
            {
                float cx = x + 44 + i * 140;
                Vector2 c = new(cx, y + 37);
                bool on = i + 1 == n, done = i + 1 < n;
                if (i < 2)
                {
                    DrawCircle(c, 17, on ? AchArt.Red : done ? AchArt.Fern : AchArt.Paper);
                    DrawArc(c, 17, 0, Mathf.Tau, 24, AchArt.Ink, 2, true);
                    if (done) DrawPolyline(new[] { c + new Vector2(-7, 0), c + new Vector2(-2, 6), c + new Vector2(8, -6) }, AchArt.Snow, 3, true);
                    else DrawString(AchArt.JostBold, c + new Vector2(-17, 7), (i + 1).ToString(), HorizontalAlignment.Center, 34, 18, on ? AchArt.Snow : AchArt.Ink);
                }
                else AchArt.Pushpin(this, c, 0.6f, n == 3 ? AchArt.Gold : AchArt.Red);
                DrawString(on ? AchArt.JostBold : PaperStyle.Jost, c + new Vector2(26, 8), names[i], HorizontalAlignment.Left, -1, 20, AchArt.Ink);
                if (i < 2)
                    for (float dx = 100; dx < 118; dx += 7) DrawLine(c + new Vector2(dx, 0), c + new Vector2(dx + 3, 0), AchArt.Ink, 2);
            }
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }

    /// <summary>The paper's shadow and outline, under the page.</summary>
    private partial class SheetShadow : Control
    {
        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
        public override void _Draw()
        {
            DrawRect(new Rect2(new Vector2(16, 20), Size), new Color(AchArt.Ink, 0.3f));
            DrawRect(new Rect2(new Vector2(-2, -2), Size + new Vector2(4, 4)), AchArt.Ink);
        }
    }

    /// <summary>Takes the mouse on the sheet (in page units) for the flow.</summary>
    private partial class SheetInput : Control
    {
        private readonly PinFlow _f;
        public SheetInput(PinFlow f) => _f = f;
        public override void _Ready() { MouseFilter = MouseFilterEnum.Stop; MouseDefaultCursorShape = CursorShape.Ibeam; }
        public override void _GuiInput(InputEvent ev)
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                if (mb.Pressed) _f.PointerPressed(mb.Position, mb.ShiftPressed);
                else _f.PointerReleased();
                AcceptEvent();
            }
            else if (ev is InputEventMouseMotion mm)
                _f.PointerMoved(mm.Position);
        }
    }

    /// <summary>Grey prompts on the empty lines under the headings. They vanish
    /// as soon as something is written on that line.</summary>
    private partial class GhostHints : Control
    {
        private readonly PinFlow _f;
        public GhostHints(PinFlow f) => _f = f;
        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
        public override void _Draw()
        {
            if (_f._session == null) return;
            var ps = _f._session.Current.Paragraphs;
            int heading = -1;
            for (int i = 0; i < ps.Count; i++)
            {
                if (ps[i].Kind == BlockKind.Subtitle) heading = Array.IndexOf(Headings, ps[i].PlainText.Trim());
                if (ps[i].Kind != BlockKind.Body || ps[i].Length > 0 || heading < 0) continue;
                foreach (LaidLine l in _f._session.Text.Lines)
                    if (l.Para == i && l.Page == Page)
                    {
                        DrawString(AchArt.JostItalic, new Vector2(l.Left + 4, l.Baseline), Hints[heading], HorizontalAlignment.Left, -1, 22, new Color("B5A58E"));
                        break;
                    }
                heading = -1;
            }
        }
    }

    /// <summary>The polaroid card (the photo and title are its children).</summary>
    private partial class PolaroidFrame : Control
    {
        public bool ShowDropHint = true;
        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
        public override void _Draw()
        {
            AchArt.Polaroid(this, Vector2.Zero, Size.X, null, null);
            var (m, side, _) = AchArt.PolaroidSize(Size.X);
            if (!ShowDropHint) return;
            var win = new Rect2(m + 16, m + 16, side - 32, side - 32);
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = i switch { 0 => win.Position, 1 => new(win.End.X, win.Position.Y), 2 => win.End, _ => new(win.Position.X, win.End.Y) };
                Vector2 b = i switch { 0 => new(win.End.X, win.Position.Y), 1 => win.End, 2 => new(win.Position.X, win.End.Y), _ => win.Position };
                float len = a.DistanceTo(b);
                for (float t = 0; t < len; t += 28) DrawLine(a.Lerp(b, t / len), a.Lerp(b, Mathf.Min(t + 16, len) / len), AchArt.Taupe, 4);
            }
            // camera icon + "Drop a photo here"
            Vector2 c = new(Size.X / 2, m + side / 2 - 50);
            var body = new StyleBoxFlat { BgColor = AchArt.Snow, BorderColor = AchArt.Ink };
            body.SetBorderWidthAll(4);
            body.SetCornerRadiusAll(14);
            DrawStyleBox(body, new Rect2(c + new Vector2(-28, -56), new Vector2(56, 22)));
            DrawStyleBox(body, new Rect2(c + new Vector2(-64, -40), new Vector2(128, 88)));
            DrawCircle(c + new Vector2(0, 4), 26, AchArt.Pale);
            DrawArc(c + new Vector2(0, 4), 26, 0, Mathf.Tau, 32, AchArt.Ink, 4, true);
            DrawCircle(c + new Vector2(0, 4), 12, AchArt.Ink);
            DrawString(AchArt.JostBold, new Vector2(0, c.Y + 110), "Drop a photo here", HorizontalAlignment.Center, Size.X, 34, AchArt.Ink);
            DrawString(PaperStyle.Jost, new Vector2(0, c.Y + 150), "or click to choose one (PNG, JPG)", HorizontalAlignment.Center, Size.X, 22, AchArt.Brown);
        }
    }

    /// <summary>The "Fit the photo" card (zoom, rotate, replace).</summary>
    private partial class FitPanelBg : Control
    {
        public override void _Ready() => MouseFilter = MouseFilterEnum.Stop;
        public override void _Draw()
        {
            AchArt.Card(this, new Rect2(Vector2.Zero, Size), AchArt.Snow, 18, 3, new Vector2(8, 10), 0.3f);
            DrawString(PaperStyle.Abril, new Vector2(30, 52), "Fit the photo", HorizontalAlignment.Left, -1, 30, AchArt.Red);
            DrawString(AchArt.JostSpaced, new Vector2(30, 110), "ZOOM", HorizontalAlignment.Left, -1, 16, AchArt.Brown);
            DrawString(AchArt.JostBold, new Vector2(40, 184), "−", HorizontalAlignment.Left, -1, 24, AchArt.Ink);
            DrawString(AchArt.JostBold, new Vector2(360, 184), "+", HorizontalAlignment.Left, -1, 24, AchArt.Ink);
            DrawString(AchArt.JostSpaced, new Vector2(30, 232), "ROTATE", HorizontalAlignment.Left, -1, 16, AchArt.Brown);
        }
    }
}
