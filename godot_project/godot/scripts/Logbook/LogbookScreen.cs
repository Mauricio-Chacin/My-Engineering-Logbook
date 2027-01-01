using System;
using System.IO;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Logbook.Text;
using MyEngineeringLogbook.Logbook.Book;
using MyEngineeringLogbook.Logbook.Export;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;
using MyEngineeringLogbook.Logbook.Tools;
using MyEngineeringLogbook.Logbook.UI;

namespace MyEngineeringLogbook.Logbook;

/// <summary>
/// The Log screen. Opens the 3D logbook (camera glides over it while the cover
/// opens), shows the toolbar, routes mouse and keyboard to the editor, turns
/// pages, autosaves, and runs Done (seal, PDF, GitHub).
///
/// Main.cs creates it and calls Open(); it raises Closed when the user presses Esc.
/// </summary>
public partial class LogbookScreen : Node, IWritingDesk
{
    public event Action Closed;

    private enum State { Closed, Moving, Editing }
    private State _state = State.Closed;

    private Camera3D _camera;
    private BookRig _rig;
    private Transform3D _bookClosedPose, _bookOpenPose, _cameraBackPose;
    private float _cameraBackFov;
    private Transform3D _cameraReadPose;           // camera above the open book

    private LogbookSession _session;
    private AppSettings _settings;
    private Toolbar _toolbar;
    private CanvasLayer _ui;
    private CaretOverlay _caret;
    private TypoStrip _typo;
    private ConfirmCard _ask;
    private PictureView _picture;
    private Label _status, _hint;
    private Timer _blink, _autosave, _statusTimer, _edge;
    private int _edgeSide;             // selecting past the edge of the book: -1 back, +1 on
    private int _left;                 // page number shown on the left
    private bool _flipping, _selectingText, _pointerDown;
    private string _panWith;           // the button or key held down to move the page
    private int _pointerPage;

    public LogbookSession Session => _session;

    /// <summary>The logbook on the desk is finished (locked): it opens for
    /// reading only. No toolbar, no typing, nothing is saved.</summary>
    public bool ReadOnly
    {
        get => _readOnly;
        set { _readOnly = value; if (_session != null) _session.ReadOnly = value; }
    }
    private bool _readOnly;

    public void Setup(Camera3D camera, BookRig rig)
    {
        _camera = camera;
        _rig = rig;
        _settings = AppSettings.Load();
        _openId = Shelf.Library.Instance.CurrentId;
        _session = new LogbookSession(NotebookStore.Load());
        _session.Changed += OnSessionChanged;
        _rig.LeftCanvas.Session = _rig.RightCanvas.Session = _session;

        _ui = new CanvasLayer { Layer = 2, Visible = false };
        AddChild(_ui);
        // The caret is drawn on screen over the page (cheap blinking), under the toolbar.
        _caret = new CaretOverlay { Where = CaretOnScreen };
        _ui.AddChild(_caret);
        // Icons are drawn smaller than their 96 px pictures (and the toolbar is
        // scaled with the page): mipmaps keep them smooth instead of pixelated.
        _toolbar = new Toolbar { TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        _ui.AddChild(_toolbar);
        _toolbar.Setup(_session, _settings);
        _toolbar.PictureRequested += AskForPicture;
        _toolbar.StickerImportRequested += AskForSticker;
        _toolbar.DoneRequested += AskToSeal;
        _toolbar.ZoomRequested += ToggleLens;
        _toolbar.MenuOpened += i => { if (i == 1) Happened?.Invoke("font"); else if (i == 8) Happened?.Invoke("git"); };
        _toolbar.ReadRequested += ReadOutLoud;
        _toolbar.UploadRequested += () => { _toolbar.CloseMenus(); _ = UploadWaiting(); };
        _toolbar.SaveFilesRequested += AskForFolder;
        _toolbar.Resized += PlaceOverlay;              // wrapped onto more rows: re-place it

        _status = PaperLabel(24);
        _status.Visible = false;
        _hint = PaperLabel(18);
        _hint.Modulate = new Color(1, 1, 1, 0.8f);
        _readButton = Customize.CustomizeUi.Chip("Read out loud", ReadOutLoud);
        _readButton.FocusMode = Control.FocusModeEnum.None;
        _ui.AddChild(_readButton);
        _pdfButton = Customize.CustomizeUi.Chip("Save the PDFs in a folder...", AskForFolder);
        _pdfButton.FocusMode = Control.FocusModeEnum.None;
        _ui.AddChild(_pdfButton);
        _ui.AddChild(_typo = new TypoStrip());
        _ui.AddChild(_ask = new ConfirmCard());
        _ui.AddChild(_picture = new PictureView());
        Typos.Found += _rig.InvalidatePages;

        _blink = AddTimer(0.53, false, () =>
        {
            _caret.BlinkOn = !_caret.BlinkOn;          // only the caret line redraws, not the pages
        });
        _autosave = AddTimer(1.0, true, () =>
        {
            _session.Checkpoint();                     // a pause = one undo step
            NotebookStore.Save(_session.Notebook);
        });
        _statusTimer = AddTimer(6.0, true, () => _status.Visible = false);
        _edge = AddTimer(0.7, false, SelectOverEdge);

        GetViewport().SizeChanged += OnViewportResized;
        ShowSpread(SpreadFor(_session.Text.CaretRect().page));
    }

    /// <summary>Another logbook was taken from the shelf: load its pages
    /// (Shelf.Library.Folder now points at its folder).</summary>
    public void Reload()
    {
        _session.Changed -= OnSessionChanged;
        _openId = Shelf.Library.Instance.CurrentId;
        _session = new LogbookSession(NotebookStore.Load()) { ReadOnly = _readOnly };
        _session.Changed += OnSessionChanged;
        _rig.LeftCanvas.Session = _rig.RightCanvas.Session = _session;
        _toolbar.SetSession(_session);
        ShowSpread(_readOnly ? Notebook.FirstEntryPage : SpreadFor(_session.Text.CaretRect().page));
    }

    // ---- Opening and closing ----------------------------------------------------

    public void Open()
    {
        if (_state != State.Closed) return;
        _state = State.Moving;
        _bookClosedPose = _rig.GlobalTransform;
        _cameraBackPose = _camera.GlobalTransform;
        _cameraBackFov = _camera.Fov;

        // Reading pose: the book is pulled square in front of the chair, still on the desk.
        Vector3 c = _bookClosedPose.Origin;
        _bookOpenPose = new Transform3D(Basis.Identity, new Vector3(0, c.Y, c.Z + 0.03f));

        // One page (narrow window) or both, decided before the camera moves.
        int caretPage = _readOnly ? Notebook.FirstEntryPage : _session.Text.CaretRect().page;   // a finished logbook opens on its first page
        ShowSpread(SpreadFor(caretPage));
        ChooseLayout(force: true);     // one / two pages, wide-page panning, toolbar width
        Vector3 surfaceOpen = _bookOpenPose.Origin + (_rig.SurfaceOrigin - _rig.GlobalPosition);
        _cameraReadPose = _view.CameraTransform(surfaceOpen, Aspect);

        Tween t = CreateTween();
        t.TweenMethod(Callable.From<float>(MoveToBook), 0f, 1f, 1.2f)
         .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        t.TweenCallback(Callable.From(() => _rig.AnimateOpen(true, 0.9f)));   // then the cover swings open
        t.TweenInterval(0.9f);
        t.TweenCallback(Callable.From(() =>
        {
            _state = State.Editing;
            _ui.Visible = true;
            _toolbar.Visible = !_readOnly;
            _hint.Text = HintText();
            PlaceOverlay();
            _toolbar.Modulate = Colors.Transparent;
            CreateTween().TweenProperty(_toolbar, "modulate", Colors.White, 0.35f);
            _blink.Start();
        }));
    }

    /// <summary>The line at the bottom, with the keys as they are now (actions without a key are left out).</summary>
    private string HintText()
    {
        string pages = Shortcuts.KeysOf("page.prev").Count > 0 && Shortcuts.KeysOf("page.next").Count > 0
            ? $"{Shortcuts.Label("page.prev")} / {Shortcuts.Label("page.next")} or the folded corners: turn pages" : "the folded corners: turn pages";
        string[] parts = _readOnly
            ? new[] { "Finished logbook: read only", pages, Shortcuts.Hint("back", "back to the desk") }
            : new[] { Shortcuts.Hint("bold", "bold"), Shortcuts.Hint("italic", "italic"), Shortcuts.Hint("underline", "underline"),
                      Shortcuts.Hint("undo", "undo"), Shortcuts.Hint("zoom.in", "zoom"), Shortcuts.Hint("back", "back to the desk") };
        return string.Join("   ·   ", parts.Where(p => p != ""));
    }

    public void Close()
    {
        if (_state != State.Editing) return;
        _state = State.Moving;
        _toolbar.CloseMenus();
        _typo.Visible = false;
        _panWith = null;
        ResetZoom();
        _cameraReadPose = _camera.GlobalTransform;     // the move back starts from here
        _ui.Visible = false;
        _rig.SetCrisp(false);
        _blink.Stop();
        if (!_readOnly) NotebookStore.Save(_session.Notebook);

        Tween t = CreateTween();
        _rig.AnimateOpen(false, 0.7f);   // cover closes first...
        t.TweenInterval(0.7f);           // ...then the book slides back
        t.TweenMethod(Callable.From<float>(MoveToBook), 1f, 0f, 1.0f)
         .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        t.TweenCallback(Callable.From(() => { _state = State.Closed; Closed?.Invoke(); }));
    }

    /// <summary>
    /// k = 0: book where it was, camera at the desk view. k = 1: book in front of
    /// the chair, camera straight above it. In between the camera keeps looking
    /// at the book, so we never see the desk edge or the floor on the way.
    /// </summary>
    private void MoveToBook(float k)
    {
        _rig.GlobalTransform = _bookClosedPose.InterpolateWith(_bookOpenPose, Mathf.Min(1, k * 1.4f));
        Vector3 book = _rig.GlobalPosition;
        Vector3 pos = _cameraBackPose.Origin.Lerp(_cameraReadPose.Origin, k);
        // "up" turns from the sky (+Y) to the top of the page (-Z) as we look down.
        Vector3 up = new Vector3(0, 1 - k, -k).Normalized();
        Quaternion look = Basis.LookingAt(book - pos, up).GetRotationQuaternion();
        Quaternion start = _cameraBackPose.Basis.GetRotationQuaternion();
        Quaternion end = _cameraReadPose.Basis.GetRotationQuaternion();
        Quaternion q = start.Slerp(look, Mathf.SmoothStep(0f, 0.35f, k));   // turn toward the book early...
        q = q.Slerp(end, Mathf.SmoothStep(0.6f, 1f, k));                     // ...and end exactly on the reading pose
        _camera.GlobalTransform = new Transform3D(new Basis(q), pos);
        _camera.Fov = Mathf.Lerp(_cameraBackFov, _view.CameraFov, k);
    }

    // ---- Spreads and page turns ---------------------------------------------------

    private static int SpreadFor(int page) => Math.Max(Notebook.FirstEntryPage, page - (page % 2));

    private void ShowSpread(int left)
    {
        _left = left;
        _rig.LeftCanvas.PageNumber = left;
        _rig.RightCanvas.PageNumber = left + 1;
        UpdateCorners();
    }

    private void TurnTo(int left)
    {
        if (_flipping || left == _left || left < Notebook.FirstEntryPage) return;
        _flipping = true;
        ResetZoom();
        if (_session.Notebook.Entries.Find(x => x.OwnsPage(left)) is { } seen && (DateTime.Now - seen.Created).TotalDays >= 14) Happened?.Invoke("old page");
        bool forward = left > _left;
        _rig.Flip(forward, () => ShowSpread(left), () =>
        {
            _flipping = false;
            if (_view.Single) ShowSide(forward ? -1 : 1);   // one page: look at the page that came next
        });
    }

    private int LastReachablePage() => Math.Max(_session.Current.LastPage, _session.Current.FirstPage);

    // ---- Input ----------------------------------------------------------------

    public override void _UnhandledInput(InputEvent e)
    {
        if (_state != State.Editing) return;
        Curtain popup = _ask.Visible ? _ask : _picture.Visible ? _picture : null;
        if (popup != null)
        {
            if (Shortcuts.Hit(e, "back")) popup.Close();
            GetViewport().SetInputAsHandled();
            return;
        }

        // Zoom lens: the wheel zooms at the mouse; hold the right button to move the
        // view. Wide pages also slide with Shift + wheel (or a sideways wheel).
        bool left = Shortcuts.Hit(e, "slide.left", true), right = Shortcuts.Hit(e, "slide.right", true);
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelLeft }) left = true;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelRight }) right = true;
        if (_view.Wide && (left || right))
        {
            Pan(new Vector2(left ? 60 : -60, 0));
            GetViewport().SetInputAsHandled();
            return;
        }
        bool zoomIn = Shortcuts.Hit(e, "zoom.in", true) || left, zoomOut = Shortcuts.Hit(e, "zoom.out", true) || right;
        if (zoomIn || zoomOut)
        {
            ZoomAt(e is InputEventMouse at ? at.Position : GetViewport().GetMousePosition(), _view.Zoom * (zoomIn ? 1.2f : 1 / 1.2f));
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Shortcuts.Hit(e, "pan")) { _panWith = Shortcuts.Bare(Shortcuts.NameOf(e)); GetViewport().SetInputAsHandled(); return; }
        if (_panWith != null && !e.IsPressed() && Shortcuts.NameOf(e) is { } let && Shortcuts.Bare(let) == _panWith) { _panWith = null; return; }
        if (e is InputEventMouseMotion pan && _panWith != null) { Pan(pan.Relative); return; }

        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            if (mb.Pressed) PointerPressed(mb.Position, mb.ShiftPressed, mb.DoubleClick);
            else PointerReleased();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseMotion mm && _pointerDown)
        {
            if (_selectingText) { SelectTo(mm.Position); return; }
            if (!PageAt(mm.Position, out int page, out Vector2 p)) return;
            if (page == _pointerPage) _session.Items.PointerMove(page, p);
            else if (_session.CanEdit(page))
            {
                _session.Items.CarryTo(page, p);           // dragged across the spine
                _pointerPage = page;
            }
        }
        else if (e.IsPressed())
        {
            HandleKey(e);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Screen point to (page number, page units). Used by input and the demo.</summary>
    public bool PageAt(Vector2 screen, out int page, out Vector2 p)
    {
        page = 0;
        bool hit = _rig.RayToPage(_camera.ProjectRayOrigin(screen), _camera.ProjectRayNormal(screen), out int side, out p);
        if (hit) page = side < 0 ? _left : _left + 1;
        return hit;
    }

    public void PointerPressed(Vector2 screen, bool shift, bool twice = false)
    {
        _toolbar.CloseMenus();
        if (!PageAt(screen, out int page, out Vector2 p) || _flipping) return;

        var canvas = page == _left ? _rig.LeftCanvas : _rig.RightCanvas;
        if (canvas.ShowBack && PageGeometry.HitsCorner(p, bottomLeft: true)) { StepPage(false); return; }
        if (canvas.ShowForward && PageGeometry.HitsCorner(p, bottomLeft: false)) { StepPage(true); return; }
        if (twice && _session.ItemsOn(page).LastOrDefault(i => i is ImageItem img && img.Rect.HasPoint(p)) is ImageItem big)
        {
            _picture.Open(PageCanvas.Load(NotebookStore.ImagesDir + "/" + big.File));       // also in a sealed entry
            return;
        }
        if (!_session.CanEdit(page)) return;

        // Writing, and clicked a picture / shape / sticker: pick it up (select tool).
        if (_session.Items.Current == Tool.Text && _session.Items.HitsMovable(page, p))
        {
            _session.Items.Current = Tool.Select;
            _toolbar.Refresh();
        }
        // In select mode, a click on empty paper means "back to writing".
        if (_session.Items.Current == Tool.Select && !_session.Items.HitsItem(page, p))
        {
            _session.Items.Current = Tool.Text;
            _session.Items.Select(null);
            _toolbar.Refresh();
        }

        _pointerDown = true;
        _pointerPage = page;
        if (_session.Items.Current == Tool.Text)
        {
            _session.Text.PlaceAt(page, p, shift);
            _selectingText = true;
        }
        else
            _session.Items.PointerDown(page, p);
    }

    /// <summary>Dragging over text: the selection follows over both pages. Held past the
    /// edge of the book (or on a folded corner) the page turns and it goes on there.</summary>
    private void SelectTo(Vector2 screen)
    {
        bool onPage = PageAt(screen, out int page, out Vector2 p);
        bool back = onPage && PageGeometry.HitsCorner(p, bottomLeft: true), next = onPage && PageGeometry.HitsCorner(p, bottomLeft: false);
        if (onPage && !_flipping && _session.CanEdit(page)) _session.Text.PlaceAt(page, p, true);
        int turn = next || (!onPage && screen.X > Viewport.X / 2) ? 1 : back || !onPage ? -1 : 0;
        if (turn == _edgeSide) return;
        _edgeSide = turn;
        if (turn == 0) _edge.Stop(); else _edge.Start();
    }

    /// <summary>The mouse waited at the edge while selecting: show the next (or last) page.</summary>
    private void SelectOverEdge()
    {
        int seen = _view.Single && _view.Side > 0 ? _left + 1 : _left;
        int first = _edgeSide < 0 ? seen - 1 : _view.Single ? seen + 1 : _left + 2;
        if (_flipping || first > LastReachablePage() || !_session.CanEdit(first)) return;
        StepPage(_edgeSide > 0);
        _session.Text.PlaceAt(first, _edgeSide > 0 ? new Vector2(PageGeometry.TextLeft, PageGeometry.TextTop(first)) : PageGeometry.Size, true);
    }

    public void PointerReleased()
    {
        _edge.Stop();
        _edgeSide = 0;
        if (_pointerDown && !_selectingText)
        {
            _session.Items.PointerUp();
            if (_session.ItemsOn(_pointerPage).Count(i => i is StrokeItem) >= 15) Happened?.Invoke("drawing");
            _session.Checkpoint();                     // each stroke/shape = one undo step
            _toolbar.Refresh();                        // a new shape switches to Select
        }
        else if (_selectingText && _session.Text.CaretRect().page is var page && (page == _left || page == _left + 1))
            _typo.ShowAtCaret(_session, p => _camera.UnprojectPosition(_rig.PageToWorld(page == _left, p)));
        _pointerDown = _selectingText = false;
    }

    private void HandleKey(InputEvent e)
    {
        if (Shortcuts.Hit(e, "back"))
        {
            if (_toolbar.AnyMenuOpen()) _toolbar.CloseMenus();
            else Close();
            return;
        }
        if (Shortcuts.Hit(e, "page.prev", true)) { StepPage(false); return; }
        if (Shortcuts.Hit(e, "page.next", true)) { StepPage(true); return; }
        if (Prefs.Now.Access.Speaker && Shortcuts.Hit(e, "read")) { ReadOutLoud(); return; }
        if (_session.Current.Sealed || _readOnly) return;
        if (WritingKeys.Use(_session, _toolbar, e, this) != WritingKeys.Did.Nothing && _session.Items.Current == Tool.Text) FollowCaret();
        Listen(e);
    }

    /// <summary>Something that Loria may have words for (LoriaScript.Moments).</summary>
    public event Action<string> Happened;
    private string _word = "";

    /// <summary>Follows the word that is being typed; when it ends, Loria may know it.</summary>
    private void Listen(InputEvent e)
    {
        if (e is not InputEventKey { Unicode: > 0 } and not InputEventKey { Keycode: Key.Enter or Key.Backspace }) return;
        var key = (InputEventKey)e;
        if (key.Unicode > 0 && key.Unicode < char.MaxValue && char.IsLetter((char)key.Unicode)) { if (_word.Length < 20) _word += char.ToLowerInvariant((char)key.Unicode); return; }
        if (key.Keycode != Key.Backspace && Loria.LoriaScript.MomentOf(_word) is { } moment) Happened?.Invoke(moment);
        _word = "";
    }

    /// <summary>Where the caret is on screen (for <see cref="CaretOverlay"/>): hidden while
    /// moving or flipping, when another tool is picked, or when its page is not open.</summary>
    private (bool, Vector2, Vector2) CaretOnScreen()
    {
        if (_state != State.Editing || _flipping || _session.Items.Current != Tool.Text) return (false, default, default);
        var (page, top, height) = _session.Text.CaretRect();
        if (!_session.CanEdit(page) || (page != _left && page != _left + 1)) return (false, default, default);
        bool left = page == _left;
        Vector2 a = _camera.UnprojectPosition(_rig.PageToWorld(left, top));
        Vector2 b = _camera.UnprojectPosition(_rig.PageToWorld(left, top + new Vector2(0, height)));
        return (true, a, b);
    }

    /// <summary>Typing past the end of the right page turns the page by itself.</summary>
    public void FollowCaret()
    {
        int page = _session.Text.CaretRect().page;
        if (page < _left || page > _left + 1) TurnTo(SpreadFor(page));
        else if (_view.Single) ShowSide(page == _left ? -1 : 1);   // one page: sweep to the caret's page
    }

    private void OnSessionChanged()
    {
        _caret.BlinkOn = true;                     // caret visible right after typing
        _blink.Start();
        _typo.Visible = false;
        _rig.InvalidatePages();
        _toolbar.Refresh();
        _autosave.Start();
    }

    // ---- Pictures ------------------------------------------------------------------

    private void AskForPicture() => OpenPictureDialog("Insert a picture", InsertPicture);

    private void AskForSticker() => OpenPictureDialog("Add a sticker (saved for later)", AddSticker);

    /// <summary>Saves a picture as a sticker in the library, and picks it.</summary>
    public void AddSticker(string path)
    {
        if (Image.LoadFromFile(path) == null) { ShowStatus("Could not open that picture."); return; }
        string id = StickerLibrary.Import(path);
        _toolbar.FillStickerMenu();
        _toolbar.UseSticker(id);
        ShowStatus("Sticker saved. Click on the page to place it.");
    }

    private void OpenPictureDialog(string title, Action<string> onPicked) => FilePicker.Open(this, title, FileDialog.FileModeEnum.OpenFile, onPicked, "*.png, *.jpg, *.jpeg, *.webp ; Pictures");

    /// <summary>The open page where new things go: the caret's, or the first one you can write on.</summary>
    public int InsertPage
    {
        get
        {
            int page = _session.Text.CaretRect().page;
            if (_view.Single) return _view.Side > 0 || !_session.CanEdit(_left) ? _left + 1 : _left;
            return page >= _left && page <= _left + 1 && _session.CanEdit(page) ? page : _session.CanEdit(_left) ? _left : _left + 1;
        }
    }

    public void InsertPicture(string path)
    {
        Image img = Image.LoadFromFile(path);
        if (img == null) { ShowStatus("Could not open that picture."); return; }
        string file = NotebookStore.ImportImage(path);
        // On the caret's page (left or right), at the caret's height.
        var (caretPage, caretTop, _) = _session.Text.CaretRect();
        int page = InsertPage;
        float y = page == caretPage ? caretTop.Y : PageGeometry.TextTop(page);
        _session.Items.AddImage(page, file, new Vector2(img.GetWidth(), img.GetHeight()), y);
        _toolbar.Refresh();
    }

    // ---- Done: seal, PDF, GitHub -----------------------------------------------

    private void AskToSeal()
    {
        _toolbar.CloseMenus();
        Entry e = _session.Current;
        var lines = new System.Collections.Generic.List<string> { "You can still read it, but not change it.", "It is saved as a PDF on this computer" + (_settings.GitHubReady ? " and in" : ".") };
        if (_settings.GitHubReady) lines.Add($"{_settings.Repo} ({_settings.Branch}).");
        _ask.Ask("Seal this entry?", $"Entry {e.Id}, {e.Created:MMMM d, yyyy}", lines.ToArray(), "not yet", "SEAL IT",
            (c, at, scale) => StampArt.Draw(c, at, 54 * scale, PageCanvas.StampRotation, e.Id, e.Created), () => _ = SealAndExport());
    }

    /// <summary>The stamp animation, landing where the stamp sits on the entry's last page.</summary>
    private void PlayStamp(Entry entry)
    {
        int page = entry.LastPage;
        ResetZoom();
        if (page != _left && page != _left + 1) ShowSpread(SpreadFor(page));   // the user was on another page
        if (_view.Single) ShowSide(page == _left ? -1 : 1, animate: false);     // one page: the one with the stamp
        Vector2 center = Viewport / 2;
        Vector3 w = _rig.PageToWorld(page == _left, PageCanvas.StampCenter);
        Vector3 w2 = _rig.PageToWorld(page == _left, PageCanvas.StampCenter + new Vector2(PageCanvas.StampRadius, 0));
        Vector2 target = _camera.UnprojectPosition(w);
        float endRadius = target.DistanceTo(_camera.UnprojectPosition(w2));
        PageCanvas.HideStampOf = entry.Id;
        _rig.InvalidatePages();
        DoneStampFx.Play(_ui, _camera, center, target, endRadius, entry.Id, entry.Created, () =>
        {
            PageCanvas.HideStampOf = -1;            // the page draws the stamp from now on
            _rig.InvalidatePages();
        });
    }

    // ---- Small UI helpers ---------------------------------------------------------

    public void ShowStatus(string text, bool stay = false)
    {
        GD.Print("[Logbook] " + text);
        _status.Text = text;
        _status.Visible = true;
        _hint.Visible = false;
        PlaceNotes();
        if (stay) _statusTimer.Stop(); else _statusTimer.Start();
    }

    private Label PaperLabel(int size)
    {
        var l = new Label { AutowrapMode = TextServer.AutowrapMode.Off };
        l.AddThemeStyleboxOverride("normal", PaperStyle.Box(PaperStyle.Paper));
        l.AddThemeFontOverride("font", PaperStyle.Jost);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", PaperStyle.Ink);
        _ui.AddChild(l);
        return l;
    }

    private Timer AddTimer(double seconds, bool oneShot, Action onTimeout)
    {
        var t = new Timer { WaitTime = seconds, OneShot = oneShot };
        t.Timeout += onTimeout;
        AddChild(t);
        return t;
    }
}
