using Godot;
using MyEngineeringLogbook.Logbook.Book;
using MyEngineeringLogbook.Logbook.Model;
using MyEngineeringLogbook.Logbook.Pages;

namespace MyEngineeringLogbook.Logbook;

/// <summary>
/// LogbookScreen, part 2: what the camera shows while writing.
///   - Wide window: both pages. Narrow window (split screen): one page, with
///     a sideways sweep between the left and right page.
///   - Zoom lens: mouse wheel or the lens button; right-drag moves around.
/// </summary>
public partial class LogbookScreen
{
    private readonly BookView _view = new();
    private Tween _viewTween;
    private const float NarrowAspect = 1.25f;    // narrower than this: one page at a time

    private Vector2 Viewport => GetViewport().GetVisibleRect().Size;
    private float Aspect => Viewport.X / Viewport.Y;

    /// <summary>Window resized: pick one or two pages, then re-place everything.</summary>
    private void OnViewportResized()
    {
        ChooseLayout(force: false);
        ApplyView(animate: false);
    }

    /// <summary>One page at a time when the window is narrow, or when two pages of
    /// this logbook would be too small to read (very wide logbooks: then the one
    /// page is shown at a readable size and the user pans along it).
    /// Used when the log opens (the logbook size may have changed) and on resize.</summary>
    private void ChooseLayout(bool force)
    {
        float spreadAspect = BookRig.SpreadWidth / (BookRig.PageDepth + 0.02f);
        bool single = Aspect < NarrowAspect || spreadAspect > Aspect * 1.25f;
        if (force || single != _view.Single)
        {
            _view.Single = single;
            _view.Side = PageGeometry.IsLeftPage(_session.Text.CaretRect().page) ? -1 : 1;
            UpdateCorners();
        }
        _view.Wide = single && BookView.PageTooWide(Aspect);
        _view.Center = _view.BaseRect().Position;      // wide pages start at their left edge
        _toolbar.SetCompact(single, ToolbarUnits());
        _view.Zoom = 1;
    }

    /// <summary>Toolbar width in page units: the page / spread, or the window when the page is wider.</summary>
    private float ToolbarUnits()
    {
        float units = _view.Single ? PageGeometry.Width : 2 * PageGeometry.Width;
        if (!_view.Wide) return units;
        Rect2 shown = _view.BaseRect();
        float scale = _view.BasePixelsPerMeter(Aspect, Viewport.Y) * shown.Size.X / PageGeometry.Width;   // pixels per unit
        return Mathf.Min(units, (Viewport.X - 40) / scale);
    }

    /// <summary>Moves the camera to the current view (a short sweep when animated).</summary>
    private void ApplyView(bool animate, float seconds = 0.35f)
    {
        if (_state != State.Editing) return;
        Transform3D target = _view.CameraTransform(_rig.SurfaceOrigin, Aspect);
        _viewTween?.Kill();
        if (animate)
        {
            _viewTween = CreateTween();
            _viewTween.TweenProperty(_camera, "global_transform", target, seconds)
                      .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        }
        else _camera.GlobalTransform = target;
        _camera.Fov = _view.CameraFov;
        PlaceOverlay();
    }

    /// <summary>Puts the toolbar on the page top (always as at zoom 1) and sizes the page textures.</summary>
    private void PlaceOverlay()
    {
        if (_state != State.Editing) return;
        _typo.Visible = false;
        Vector2 vp = Viewport;
        Rect2 shown = _view.BaseRect();
        Vector2 a = _view.BaseToScreen(shown.Position, vp);
        Vector2 b = _view.BaseToScreen(shown.End, vp);
        float units = _view.Single ? PageGeometry.Width : 2 * PageGeometry.Width;
        float scale = (b.X - a.X) / units;
        _toolbar.Scale = Vector2.One * scale;
        if (_view.Wide)
        {
            // Wide page: the toolbar stays put at the window's left while the page pans.
            Vector2 pageTop = _view.BaseToScreen(new Vector2(shown.Position.X, -BookRig.PageDepth / 2), vp);
            _toolbar.Position = new Vector2(20, pageTop.Y + (100 - _toolbar.Size.Y) * scale);
        }
        else if (_view.Single)
        {
            // Make the framing leave exactly enough room above the page for the
            // (wrapped) toolbar, so it never goes out of the window.
            float metersPerUnit = BookRig.PageWidth / PageGeometry.Width;
            float room = Mathf.Max(0.012f, (_toolbar.Size.Y - 100f) * metersPerUnit + 0.006f);
            if (Mathf.Abs(room - BookView.ToolbarRoom) > 0.001f)
            {
                BookView.ToolbarRoom = room;
                ApplyView(animate: false);           // re-frames, then calls PlaceOverlay again
                return;
            }
            // Toolbar above the page: its bottom edge just overlaps the page top.
            Vector2 pageTop = _view.BaseToScreen(new Vector2(shown.Position.X, -BookRig.PageDepth / 2), vp);
            _toolbar.Position = pageTop + new Vector2(-14, 100 - _toolbar.Size.Y) * scale;
        }
        else
            _toolbar.Position = a + new Vector2(-14, 100 - (_toolbar.Size.Y - 14)) * scale;   // tape bottom stays at the same line; a bigger tape grows upward

        // Sharp text: page textures as big as the page is on screen, in real window pixels.
        float ppm = _view.BasePixelsPerMeter(Aspect, vp.Y) * _view.Zoom;
        float windowScale = GetWindow().Size.Y / vp.Y;
        _rig.SetPagePixelSize(new Vector2(BookRig.PageWidth, BookRig.PageDepth) * ppm * windowScale);
        _rig.SetCrisp(_view.Zoom <= 2.4f);          // bigger zoom hits the texture size limit
        _notesAt = new Vector2(Mathf.Max(8, a.X), b.Y + 8);
        PlaceNotes();
        _hint.Visible = !_status.Visible && !_view.Single;
        _readButton.Visible = _readOnly && Prefs.Now.Access.Speaker;       // a finished logbook has no toolbar
        _pdfButton.Visible = _readOnly;
        float wide = _pdfButton.Size.X + (_readButton.Visible ? _readButton.Size.X + 12 : 0), up = Mathf.Max(8, a.Y - _pdfButton.Size.Y - 8);
        _pdfButton.Position = new Vector2((vp.X - wide) / 2, up);
        _readButton.Position = new Vector2((vp.X + wide) / 2 - _readButton.Size.X, up);
    }

    private Vector2 _notesAt;

    /// <summary>The messages under the book: readable letters also in split screen, and long ones on more lines.</summary>
    private void PlaceNotes()
    {
        Vector2 vp = Viewport;
        foreach (var (note, size) in new[] { (_status, 24), (_hint, 18) })
        {
            int letters = Mathf.RoundToInt(size * Letters.Unit(vp));
            note.AddThemeFontSizeOverride("font_size", letters);
            Font font = note.GetThemeFont("font");
            float room = vp.X - _notesAt.X - 12, border = 20;
            Vector2 whole = font.GetMultilineStringSize(note.Text, HorizontalAlignment.Left, -1, letters);
            bool wrap = whole.X + border > room;
            note.ClipText = true;                    // or its old text keeps it from getting smaller
            note.AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            if (wrap) whole = new Vector2(room - border, font.GetMultilineStringSize(note.Text, HorizontalAlignment.Left, room - border, letters, -1, TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive).Y);
            note.Size = whole + new Vector2(border, 10 + (wrap ? letters * 0.5f : 0));      // a line that does not fit whole is not drawn at all
            note.Position = new Vector2(_notesAt.X, Mathf.Min(_notesAt.Y, vp.Y - note.Size.Y - 8));
        }
    }

    // ---- Reading out loud (Speaker, in the Accessibility settings) --------------------

    private Button _readButton, _pdfButton;            // only for a finished logbook

    /// <summary>Reads the open page (or both pages) out loud; again = stop.</summary>
    private void ReadOutLoud()
    {
        if (Speaker.Now.Reading) { Speaker.Now.StopReading(); return; }
        int left = _left;
        int side = _view.Single ? _view.Side : 0;
        var words = new System.Collections.Generic.List<string>();
        for (int page = left; page <= left + 1; page++)
        {
            if ((side < 0 && page != left) || (side > 0 && page == left)) continue;
            int before = words.Count;
            words.AddRange(_session.WordsOn(page));
            if (words.Count > before) words.Insert(before, $"Page {page}.");
        }
        if (words.Count == 0) words.Add("Nothing is written here yet.");
        Speaker.Now.Read(words, () => _state == State.Editing && _left == left && (_view.Single ? _view.Side : 0) == side);
    }

    // ---- One page at a time (narrow window) ----------------------------------------

    /// <summary>Which folded corners each page shows (one page: both directions).</summary>
    private void UpdateCorners()
    {
        var l = _rig.LeftCanvas;
        var r = _rig.RightCanvas;
        Pages.PageCanvas.FlatArrows = _view.Single;
        if (_view.Single)
        {
            l.ShowBack = _left > Notebook.FirstEntryPage;
            l.ShowForward = true;                      // sweep to the right page
            r.ShowBack = true;                         // sweep to the left page
            r.ShowForward = true;
        }
        else
        {
            l.ShowBack = _left > Notebook.FirstEntryPage;
            l.ShowForward = r.ShowBack = false;
            r.ShowForward = true;
        }
        _rig.InvalidatePages();
    }

    /// <summary>Show the left (-1) or right (+1) page with a sideways sweep.</summary>
    private void ShowSide(int side, bool animate = true)
    {
        if (!_view.Single || _view.Side == side) return;
        _view.Side = side;
        _view.Zoom = 1;
        _view.Center = _view.BaseRect().Position;
        ApplyView(animate);
    }

    /// <summary>One page forward or back: sweep inside the spread, or turn the sheet.</summary>
    public void StepPage(bool forward)
    {
        if (!_view.Single)
        {
            if (!forward) TurnTo(_left - 2);
            else if (_left + 2 <= LastReachablePage()) TurnTo(_left + 2);
            return;
        }
        if (forward && _view.Side < 0) ShowSide(1);
        else if (!forward && _view.Side > 0) ShowSide(-1);
        else if (forward && _left + 2 <= LastReachablePage()) TurnTo(_left + 2);
        else if (!forward) TurnTo(_left - 2);
    }

    // ---- Zoom lens -----------------------------------------------------------------

    /// <summary>Zoom so the book point under "screen" stays under the mouse.</summary>
    private void ZoomAt(Vector2 screen, float zoom)
    {
        zoom = Mathf.Clamp(zoom, 1f, BookView.MaxZoom);
        Vector2 vp = Viewport;
        Vector2 point = _view.ScreenToBook(screen, vp);
        float ppm = _view.BasePixelsPerMeter(Aspect, vp.Y) * zoom;
        _view.Center = point - (screen - vp / 2) / ppm;
        _view.Zoom = zoom;
        ApplyView(animate: true, 0.12f);
        _toolbar.SetZoomed(zoom > 1.01f);
    }

    /// <summary>Lens button: zoom 2x on the caret, or back to the whole view.</summary>
    public void ToggleLens()
    {
        if (_view.Zoom > 1.01f) { ZoomAt(Viewport / 2, 1f); return; }
        var (page, top, _) = _session.Text.CaretRect();
        Vector2 screen = _camera.UnprojectPosition(_rig.PageToWorld(page == _left, top));
        ZoomAt(screen, 2f);
    }

    /// <summary>Right mouse drag while zoomed: move around the page.</summary>
    private void Pan(Vector2 screenDelta)
    {
        if (_view.Zoom <= 1.01f && !_view.Wide) return;
        float ppm = _view.BasePixelsPerMeter(Aspect, Viewport.Y) * _view.Zoom;
        _view.Center = _view.ViewCenter(Aspect) - screenDelta / ppm;
        ApplyView(animate: false);
    }

    /// <summary>Back to zoom 1 without animation (before page turns, closing).</summary>
    private void ResetZoom()
    {
        if (_view.Zoom <= 1.01f) return;
        _view.Zoom = 1;
        _toolbar.SetZoomed(false);
        ApplyView(animate: false);
    }
}
