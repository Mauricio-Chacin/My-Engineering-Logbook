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
    private const float CameraHeight = 0.335f;   // above the open book, meters

    private LogbookSession _session;
    private AppSettings _settings;
    private Toolbar _toolbar;
    private CanvasLayer _ui;
    private Label _status, _hint;
    private Timer _blink, _autosave, _statusTimer;
    private int _left;                 // page number shown on the left
    private bool _flipping, _selectingText, _pointerDown;
    private int _pointerPage;

    public LogbookSession Session => _session;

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
        _toolbar = new Toolbar();
        _ui.AddChild(_toolbar);
        _toolbar.Setup(_session, _settings);
        _toolbar.PictureRequested += AskForPicture;
        _toolbar.DoneRequested += AskToSeal;

        _status = PaperLabel(24);
        _status.Visible = false;
        _hint = PaperLabel(18);
        _hint.Text = "Esc: back to the desk   ·   folded corners turn the page";
        _hint.Modulate = new Color(1, 1, 1, 0.8f);

        _blink = AddTimer(0.53, false, () =>
        {
            _rig.LeftCanvas.ShowCaret = _rig.RightCanvas.ShowCaret = !_rig.LeftCanvas.ShowCaret;
            if (_session.Items.Current == Tool.Text) _rig.InvalidatePages();
        });
        _autosave = AddTimer(1.0, true, () =>
        {
            _session.Checkpoint();                     // a pause = one undo step
            NotebookStore.Save(_session.Notebook);
        });
        _statusTimer = AddTimer(6.0, true, () => _status.Visible = false);

        GetViewport().SizeChanged += PlaceOverlay;
        ShowSpread(SpreadFor(_session.Text.CaretRect().page));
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

        ShowSpread(SpreadFor(_session.Text.CaretRect().page));
        Tween t = CreateTween();
        t.TweenMethod(Callable.From<float>(MoveToBook), 0f, 1f, 1.2f)
         .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        t.TweenCallback(Callable.From(() => _rig.AnimateOpen(true, 0.9f)));   // then the cover swings open
        t.TweenInterval(0.9f);
        t.TweenCallback(Callable.From(() =>
        {
            _state = State.Editing;
            _ui.Visible = true;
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
        _ui.Visible = false;
        _rig.SetCrisp(false);
        _blink.Stop();
        NotebookStore.Save(_session.Notebook);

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
        Vector3 pos = _cameraBackPose.Origin.Lerp(_bookOpenPose.Origin + new Vector3(0, CameraHeight, 0), k);
        // "up" turns from the sky (+Y) to the top of the page (-Z) as we look down.
        Vector3 up = new Vector3(0, 1 - k, -k).Normalized();
        Quaternion look = Basis.LookingAt(book - pos, up).GetRotationQuaternion();
        Quaternion start = _cameraBackPose.Basis.GetRotationQuaternion();
        float w = Mathf.SmoothStep(0f, 0.35f, k);            // turn toward the book early in the move
        _camera.GlobalTransform = new Transform3D(new Basis(start.Slerp(look, w)), pos);
        _camera.Fov = Mathf.Lerp(_cameraBackFov, 40f, k);
    }

    /// <summary>Scales the toolbar onto the pages and sizes the page textures.</summary>
    private void PlaceOverlay()
    {
        if (_state != State.Editing) return;
        Vector2 a = _camera.UnprojectPosition(_rig.SpreadCorner(left: true, top: true));
        Vector2 b = _camera.UnprojectPosition(_rig.SpreadCorner(left: false, top: true));
        Vector2 c = _camera.UnprojectPosition(_rig.SpreadCorner(left: true, top: false));
        float scale = (b.X - a.X) / (2 * PageGeometry.Width);
        _toolbar.Scale = Vector2.One * scale;
        _toolbar.Position = a + new Vector2(-14, 4) * scale;

        // Page size in real window pixels (the window can be bigger or smaller
        // than the 1920x1080 design size; Godot scales the 2D UI for us).
        float windowScale = GetWindow().Size.Y / GetViewport().GetVisibleRect().Size.Y;
        float pageFraction = BookRig.PageWidth / BookRig.SpreadWidth;
        _rig.SetPagePixelSize(new Vector2((b.X - a.X) * pageFraction, c.Y - a.Y) * windowScale);
        _rig.SetCrisp(true);
        _status.Position = new Vector2(a.X, c.Y + 8);
        _hint.Position = new Vector2(a.X, c.Y + 8);
    }

    // ---- Spreads and page turns ---------------------------------------------------

    private static int SpreadFor(int page) => Math.Max(Notebook.FirstEntryPage, page - (page % 2));

    private void ShowSpread(int left)
    {
        _left = left;
        _rig.LeftCanvas.PageNumber = left;
        _rig.RightCanvas.PageNumber = left + 1;
        _rig.LeftCanvas.CanTurnBack = left > Notebook.FirstEntryPage;
        _rig.InvalidatePages();
    }

    private void TurnTo(int left)
    {
        if (_flipping || left == _left || left < Notebook.FirstEntryPage) return;
        _flipping = true;
        _rig.Flip(left > _left, () => ShowSpread(left), () => _flipping = false);
    }

    private int LastReachablePage() => Math.Max(_session.Current.LastPage, _session.Current.FirstPage);

    // ---- Input ----------------------------------------------------------------

    public override void _UnhandledInput(InputEvent e)
    {
        if (_state != State.Editing) return;

        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            if (mb.Pressed) PointerPressed(mb.Position, mb.ShiftPressed);
            else PointerReleased();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseMotion mm && _pointerDown)
        {
            if (PageAt(mm.Position, out int page, out Vector2 p) && page == _pointerPage)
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

        if (PageGeometry.HitsTurnCorner(page, p))
        {
            bool forward = !PageGeometry.IsLeftPage(page);
            if (!forward || _left + 2 <= LastReachablePage()) TurnTo(_left + (forward ? 2 : -2));
            return;
        }
        if (!_session.CanEdit(page)) return;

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
        if (k.Keycode == Key.Pageup) { TurnTo(_left - 2); return; }
        if (k.Keycode == Key.Pagedown) { if (_left + 2 <= LastReachablePage()) TurnTo(_left + 2); return; }
        if (_session.Current.Sealed) return;

        // Undo: Ctrl+Z. Redo: Ctrl+Y or Ctrl+Shift+Z. Works with every tool.
        if (ctrl && (k.Keycode == Key.Y || (k.Keycode == Key.Z && shift))) { _session.Redo(); FollowCaret(); return; }
        if (ctrl && k.Keycode == Key.Z) { _session.Undo(); FollowCaret(); return; }

        if (_session.Items.Current == Tool.Select && k.Keycode is Key.Delete or Key.Backspace)
        {
            _session.Items.DeleteSelected();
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
            case Key.B when ctrl: ed.ApplyStyle(s => s with { Bold = !s.Bold }); break;
            case Key.I when ctrl: ed.ApplyStyle(s => s with { Italic = !s.Italic }); break;
            case Key.U when ctrl: ed.ApplyStyle(s => s with { Underline = !s.Underline }); break;
            default:
                if (!ctrl && k.Unicode >= 32)
                    ed.Insert(char.ConvertFromUtf32((int)k.Unicode));
                break;
        }
        FollowCaret();
    }

    /// <summary>Typing past the end of the right page turns the page by itself.</summary>
    public void FollowCaret()
    {
        int page = _session.Text.CaretRect().page;
        if (page < _left || page > _left + 1) TurnTo(SpreadFor(page));
    }

    private void OnSessionChanged()
    {
        _rig.LeftCanvas.ShowCaret = _rig.RightCanvas.ShowCaret = true;   // caret visible right after typing
        _blink.Start();
        _rig.InvalidatePages();
        _toolbar.Refresh();
        _autosave.Start();
    }

    // ---- Pictures ------------------------------------------------------------------

    private void AskForPicture()
    {
        var dlg = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = "Insert a picture",
            Filters = new[] { "*.png, *.jpg, *.jpeg ; Pictures" },
        };
        dlg.FileSelected += path => { InsertPicture(path); dlg.QueueFree(); };
        dlg.Canceled += dlg.QueueFree;
        AddChild(dlg);
        dlg.PopupCentered(new Vector2I(900, 600));
    }

    public void InsertPicture(string path)
    {
        Image img = Image.LoadFromFile(path);
        if (img == null) { ShowStatus("Could not open that picture."); return; }
        string file = NotebookStore.ImportImage(path);
        int page = _session.CanEdit(_left + 1) ? _left + 1 : _left;
        _session.Items.AddImage(page, file, new Vector2(img.GetWidth(), img.GetHeight()));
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
        ShowStatus("Sealed. Making the PDF...", stay: true);
        try
        {
            string dir = Path.Combine(NotebookStore.Root, "export", $"entry-{entry.Id:000}");
            string tex = LatexExporter.Export(entry, dir);
            string pdf = await PdfCompiler.CompileAsync(tex, msg => ShowStatus(msg, stay: true));
            if (!_settings.GitHubReady)
            {
                ShowStatus($"PDF saved: {pdf}\n(Sign in to GitHub in the toolbar to commit entries.)");
                return;
            }
            ShowStatus("PDF ready. Committing to GitHub...", stay: true);
            string name = $"{entry.Created:yyyy-MM-dd}_entry-{entry.Id:000}.pdf";
            string repoPath = string.IsNullOrEmpty(_settings.Folder) ? name : $"{_settings.Folder}/{name}";
            string url = await GitHubClient.CommitFileAsync(_settings, repoPath, File.ReadAllBytes(pdf),
                $"Logbook entry {entry.Id} ({entry.Created:yyyy-MM-dd})");
            ShowStatus($"Committed: {url}");
        }
        catch (Exception ex)
        {
            ShowStatus("Entry sealed, but export failed: " + ex.Message);
            GD.PushError(ex.ToString());
        }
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
