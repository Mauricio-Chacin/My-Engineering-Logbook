using System;
using System.IO;
using Godot;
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
public partial class LogbookScreen : Node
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
    private Label _status, _hint;
    private Timer _blink, _autosave, _statusTimer;
    private int _left;                 // page number shown on the left
    private bool _flipping, _selectingText, _pointerDown, _panning;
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
        _toolbar.Resized += PlaceOverlay;              // wrapped onto more rows: re-place it

        _status = PaperLabel(24);
        _status.Visible = false;
        _hint = PaperLabel(18);
        _hint.Text = "Ctrl+B / I / U: bold, italic, underline   ·   Ctrl+Z: undo   ·   wheel: zoom   ·   Esc: back to the desk";
        _hint.Modulate = new Color(1, 1, 1, 0.8f);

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

        GetViewport().SizeChanged += OnViewportResized;
        ShowSpread(SpreadFor(_session.Text.CaretRect().page));
    }

    /// <summary>Another logbook was taken from the shelf: load its pages
    /// (Shelf.Library.Folder now points at its folder).</summary>
    public void Reload()
    {
        _session.Changed -= OnSessionChanged;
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
            _hint.Text = _readOnly
                ? "Finished logbook: read only   ·   PageUp / PageDown or the folded corners: turn pages   ·   Esc: back to the desk"
                : "Ctrl+B / I / U: bold, italic, underline   ·   Ctrl+Z: undo   ·   wheel: zoom   ·   Esc: back to the desk";
            PlaceOverlay();
            _toolbar.Modulate = Colors.Transparent;
            CreateTween().TweenProperty(_toolbar, "modulate", Colors.White, 0.35f);
            _blink.Start();
        }));
    }

    public void Close()
    {
        if (_state != State.Editing) return;
        _state = State.Moving;
        _toolbar.CloseMenus();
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

        // Zoom lens: mouse wheel zooms at the mouse; right-drag moves the view.
        if (e is InputEventMouseButton { Pressed: true, ShiftPressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } sw && _view.Wide)
        {
            Pan(new Vector2(sw.ButtonIndex == MouseButton.WheelUp ? 60 : -60, 0));
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            ZoomAt(wheel.Position, _view.Zoom * (wheel.ButtonIndex == MouseButton.WheelUp ? 1.2f : 1 / 1.2f));
            GetViewport().SetInputAsHandled();
            return;
        }
        // Wide pages: Shift + wheel (or a sideways wheel) also pans left / right.
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelLeft or MouseButton.WheelRight } side)
        {
            Pan(new Vector2(side.ButtonIndex == MouseButton.WheelLeft ? 60 : -60, 0));
            return;
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle } rb) { _panning = rb.Pressed; return; }
        if (e is InputEventMouseMotion pan && _panning) { Pan(pan.Relative); return; }

        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            if (mb.Pressed) PointerPressed(mb.Position, mb.ShiftPressed);
            else PointerReleased();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseMotion mm && _pointerDown)
        {
            if (PageAt(mm.Position, out int page, out Vector2 p) && page != _pointerPage && !_selectingText && _session.CanEdit(page))
            {
                _session.Items.CarryTo(page, p);           // dragged across the spine
                _pointerPage = page;
            }
            else if (PageAt(mm.Position, out page, out p) && page == _pointerPage)
            {
                if (_selectingText) _session.Text.PlaceAt(page, p, true);
                else _session.Items.PointerMove(page, p);
            }
        }
        else if (e is InputEventKey { Pressed: true } k)
        {
            HandleKey(k);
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

    public void PointerPressed(Vector2 screen, bool shift)
    {
        _toolbar.CloseMenus();
        if (!PageAt(screen, out int page, out Vector2 p) || _flipping) return;

        var canvas = page == _left ? _rig.LeftCanvas : _rig.RightCanvas;
        if (canvas.ShowBack && PageGeometry.HitsCorner(p, bottomLeft: true)) { StepPage(false); return; }
        if (canvas.ShowForward && PageGeometry.HitsCorner(p, bottomLeft: false)) { StepPage(true); return; }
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

    public void PointerReleased()
    {
        if (_pointerDown && !_selectingText)
        {
            _session.Items.PointerUp();
            _session.Checkpoint();                     // each stroke/shape = one undo step
            _toolbar.Refresh();                        // a new shape switches to Select
        }
        _pointerDown = _selectingText = false;
    }

    private void HandleKey(InputEventKey k)
    {
        bool shift = k.ShiftPressed, ctrl = k.CtrlPressed || k.MetaPressed;
        var ed = _session.Text;

        if (k.Keycode == Key.Escape)
        {
            if (_toolbar.AnyMenuOpen()) _toolbar.CloseMenus();
            else Close();
            return;
        }
        if (k.Keycode == Key.Pageup) { StepPage(false); return; }
        if (k.Keycode == Key.Pagedown) { StepPage(true); return; }
        if (_session.Current.Sealed || _readOnly) return;

        // Undo: Ctrl+Z. Redo: Ctrl+Y or Ctrl+Shift+Z. Works with every tool.
        if (ctrl && (k.Keycode == Key.Y || (k.Keycode == Key.Z && shift))) { _session.Redo(); FollowCaret(); return; }
        if (ctrl && k.Keycode == Key.Z) { _session.Undo(); FollowCaret(); return; }

        if (_session.Items.Current == Tool.Select && k.Keycode is Key.Delete or Key.Backspace)
        {
            _session.Items.DeleteSelected();
            return;
        }
        // Bold / italic / underline shortcuts work from any tool (they switch to writing).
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
            case Key.Enter or Key.KpEnter: ed.NewParagraph(); break;
            case Key.A when ctrl: ed.SelectAll(); break;
            default:
                if (!ctrl && k.Unicode >= 32)
                    ed.Insert(char.ConvertFromUtf32((int)k.Unicode));
                break;
        }
        FollowCaret();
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

    public void InsertPicture(string path)
    {
        Image img = Image.LoadFromFile(path);
        if (img == null) { ShowStatus("Could not open that picture."); return; }
        string file = NotebookStore.ImportImage(path);
        // On the caret's page (left or right), at the caret's height.
        var (caretPage, caretTop, _) = _session.Text.CaretRect();
        int page = caretPage >= _left && caretPage <= _left + 1 && _session.CanEdit(caretPage) ? caretPage
                 : _session.CanEdit(_left) ? _left : _left + 1;
        float y = page == caretPage ? caretTop.Y : PageGeometry.TextTop(page);
        _session.Items.AddImage(page, file, new Vector2(img.GetWidth(), img.GetHeight()), y);
        _toolbar.Refresh();
    }

    // ---- Done: seal, PDF, GitHub -----------------------------------------------

    private void AskToSeal()
    {
        _toolbar.CloseMenus();
        string git = _settings.GitHubReady ? $" and committed to {_settings.Repo} ({_settings.Branch})" : "";
        var dlg = new ConfirmationDialog
        {
            Title = "Seal this entry?",
            DialogText = $"After sealing you can still read this entry, but you can't change it.\nIt will be saved as a PDF{git}.",
            OkButtonText = "Seal it",
        };
        dlg.Confirmed += () => { _ = SealAndExport(); dlg.QueueFree(); };
        dlg.Canceled += dlg.QueueFree;
        AddChild(dlg);
        dlg.PopupCentered();
    }

    public async System.Threading.Tasks.Task SealAndExport()
    {
        Entry entry = _session.Seal();
        NotebookStore.Save(_session.Notebook);
        PlayStamp(entry);
        ShowStatus("Sealed. Making the PDF...", stay: true);
        try
        {
            string dir = Path.Combine(NotebookStore.Root, "export", $"entry-{entry.Id:000}");
            string tex = LatexExporter.Export(entry, dir);
            string pdf = await PdfCompiler.CompileAsync(tex, msg => ShowStatus(msg, stay: true));
            if (!_settings.GitHubReady)
            {
                string why = _settings.GitHubToken.Length == 0 ? "Sign in to GitHub (git menu) to commit entries." : "Pick a repository in the git menu to commit entries.";
                ShowStatus($"PDF saved: {pdf}\n{why}");
                return;
            }
            ShowStatus("PDF ready. Committing to GitHub...", stay: true);
            string name = $"{entry.Created:yyyy-MM-dd}_entry-{entry.Id:000}.pdf";
            string repoPath = string.IsNullOrEmpty(_settings.Folder) ? name : $"{_settings.Folder}/{name}";
            string url = await GitHubClient.CommitFileAsync(_settings, repoPath, File.ReadAllBytes(pdf),
                $"Logbook entry {entry.Id} ({entry.Created:yyyy-MM-dd})");
            ShowStatus($"Committed: {url}");
        }
        catch (Exception ex) when (ex.Message.Contains(" 401"))
        {
            _settings.SignOut();
            ShowStatus("Entry sealed and PDF saved, but GitHub ended the sign-in. Sign in again (git menu).");
        }
        catch (Exception ex)
        {
            ShowStatus("Entry sealed, but export failed: " + ex.Message);
            GD.PushError(ex.ToString());
        }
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
