using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================
// What Loria can point at in each menu.
//
// Each menu gets a second part here ("partial class": the same class, written
// in two files) with the three things a tutorial needs:
//   HelpLights(key)  - where a part of the menu is on screen right now;
//   HelpPrepare(key) - show that part first (open a drawer, zoom a pin...).
//                      Called every frame; true = ready to be shown;
//   HelpHas(key)     - can it be shown at all (a pin to zoom, a book to hover)?
//   HelpEnd()        - the tutorial is over: put the menu back as it was.
// They read the menu's own layout, so the lights are right in every window size.
// ============================================================================

namespace MyEngineeringLogbook.Loria
{
    public interface IHelp
    {
        void HelpLights(string key, List<Rect2> lights);
        bool HelpPrepare(string key) => true;
        bool HelpHas(string key) => true;
        void HelpEnd() { }
    }

    public static class Help
    {
        /// <summary>A control's rectangle on screen (also when it or its parents are scaled).</summary>
        public static Rect2 Of(Control c) => c.GetGlobalTransform() * new Rect2(Vector2.Zero, c.Size);

        /// <summary>One rectangle around several controls, or one per row when they wrap onto more rows.</summary>
        public static void Rows(List<Rect2> lights, float grow, params Control[] controls)
        {
            int first = lights.Count;
            foreach (Control c in controls)
            {
                if (!c.IsVisibleInTree()) continue;
                Rect2 r = Of(c);
                if (lights.Count > first && Mathf.Abs(lights[^1].GetCenter().Y - r.GetCenter().Y) < r.Size.Y * 0.5f) lights[^1] = lights[^1].Merge(r);
                else lights.Add(r);
            }
            for (int i = first; i < lights.Count; i++) lights[i] = lights[i].Grow(grow);
        }

        /// <summary>The smallest screen rectangle around some world points.</summary>
        public static Rect2 Around(Camera3D camera, IEnumerable<Vector3> points)
        {
            Rect2? r = null;
            foreach (Vector3 p in points)
            {
                if (camera.IsPositionBehind(p)) continue;
                Vector2 s = camera.UnprojectPosition(p);
                r = r?.Expand(s) ?? new Rect2(s, Vector2.Zero);
            }
            return r ?? default;
        }
    }
}

// ---------------------------------------------------------------- the logbook

namespace MyEngineeringLogbook.Logbook
{
    public partial class LogbookScreen : Loria.IHelp
    {
        /// <summary>The book is open and still (not flying to or from the desk).</summary>
        public bool HelpReady => _state == State.Editing;

        public void HelpLights(string key, List<Rect2> lights)
        {
            if (key is not ("page" or "corner")) { _toolbar.HelpLights(key, lights); return; }
            bool left = _view.Single && _view.Side < 0;
            var size = Pages.PageGeometry.Size;
            if (key == "corner")
            {
                float c = Pages.PageGeometry.CornerSize * 1.1f;
                lights.Add(Help(left, size - new Vector2(c, c), size));
                return;
            }
            Rect2 page = Help(left, Vector2.Zero, size);
            if (!_view.Single) page = page.Merge(Help(true, Vector2.Zero, size));
            // below the toolbar, inside the window
            float top = _toolbar.Visible && !_readOnly ? Loria.Help.Of(_toolbar).End.Y : page.Position.Y;
            lights.Add(new Rect2(page.Position.X, top, page.Size.X, page.End.Y - top).Intersection(new Rect2(Vector2.Zero, Viewport)));
        }

        private Rect2 Help(bool left, Vector2 a, Vector2 b)
            => Loria.Help.Around(_camera, new[] { _rig.PageToWorld(left, a), _rig.PageToWorld(left, b), _rig.PageToWorld(left, new(a.X, b.Y)), _rig.PageToWorld(left, new(b.X, a.Y)) });

        public bool HelpPrepare(string key)
        {
            _toolbar.CloseMenus();
            ResetZoom();
            return true;
        }
    }
}

namespace MyEngineeringLogbook.Logbook.UI
{
    public partial class Toolbar
    {
        public void HelpLights(string key, List<Rect2> lights)
        {
            Control After(Control c) => (Control)_row.GetChild(c.GetIndex() + 1);
            Control Before(Control c) => (Control)_row.GetChild(c.GetIndex() - 1);
            Control color = _colorSwatch.GetParent<Control>(), highlight = _highlightSwatch.GetParent<Control>();
            Control draw = _toolButtons[Tools.Tool.Draw];
            float g = 6 * GetGlobalTransform().Scale.X;
            switch (key)
            {
                case "make": Loria.Help.Rows(lights, g, (Control)_row.GetChild(0), _font, Before(_size), _size, After(_size), _bold, _italic, _underline); break;
                case "colors": Loria.Help.Rows(lights, g, color, highlight, After(highlight)); break;
                case "insert": Loria.Help.Rows(lights, g, Before(draw), draw, _toolButtons[Tools.Tool.Eraser], _toolButtons[Tools.Tool.Select]); break;
                case "stickers": Loria.Help.Rows(lights, g, _toolButtons[Tools.Tool.Sticker], _toolButtons[Tools.Tool.Line], _toolButtons[Tools.Tool.Shape]); break;
                case "lens": Loria.Help.Rows(lights, g, _zoom); break;
                case "github": Loria.Help.Rows(lights, g, _git); break;
                case "seal": Loria.Help.Rows(lights, 0, _done); break;
            }
        }
    }
}

// ---------------------------------------------------------------- customize

namespace MyEngineeringLogbook.Customize
{
    public partial class CustomizeHub : Loria.IHelp
    {
        /// <summary>The menu Loria can explain now: "customize" (the mat), one of
        /// the four menus, or "" while the camera moves.</summary>
        public string HelpPlace => !IsOpen || (_camMove != null && _camMove.IsRunning()) ? ""
            : _menu != null ? new[] { "measurements", "stickers", "paint", "materials" }[System.Array.IndexOf(_menus, _menu)]
            : _layer.Visible ? "customize" : "";

        public Loria.IHelp HelpMenu => _menu != null ? _menu : this;

        public void HelpLights(string key, List<Rect2> lights)
        {
            if (key == "book") lights.Add(BookScreenRect().Grow(8));
            else if (key == "esc") lights.Add(_overlay.HelpEsc);
            else if (key.StartsWith("tool.")) lights.Add(ScreenRect(Tools[key[5] - '0']));
        }
    }

    public partial class HubOverlay
    {
        public Rect2 HelpEsc => Loria.Help.Of(_esc).Grow(6 * S);
    }

    public abstract partial class CustomMenu : Loria.IHelp
    {
        public virtual void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            if (key == "done") lights.Add(Loria.Help.Of(_undo).Merge(Loria.Help.Of(_seal)).Grow(8 * s));
            else if (key == "side") lights.Add(new Rect2(SideCenter + new Vector2(-104, -48) * s, new Vector2(208, 106) * s));
        }

        public virtual bool HelpPrepare(string key)
        {
            if (key.StartsWith("drawer."))
            {
                int i = key[7] - '0';
                SetDrawer(i, true);
                return DrawerOut(i);
            }
            SetDrawer(-1, false);
            return Drawers.TrueForAll(d => d.Open < 0.02f);
        }

        public virtual bool HelpHas(string key) => true;
        public virtual void HelpEnd() => SetDrawer(-1, false);
    }

    public partial class MeasureMenu
    {
        public override void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            Vector2 tl = Hub.MenuBookTopLeft;
            const float near = RulerGap, far = RulerGap + RulerThick;
            switch (key)
            {
                case "rulers":
                    lights.Add(new Rect2(MP(tl.X, tl.Y - far), Vector2.Zero).Expand(MP(tl.X + 0.22f, tl.Y - near)).Merge(WidthHandle()).Grow(6 * s));
                    lights.Add(new Rect2(MP(tl.X - far, tl.Y), Vector2.Zero).Expand(MP(tl.X - near, tl.Y + 0.30f)).Merge(HeightHandle()).Grow(6 * s));
                    break;
                case "dial":
                    float r = DialRadius + 26 * s;
                    lights.Add(new Rect2(DialCenter - new Vector2(r, r), new Vector2(2 * r, r + 40 * s)));
                    break;
                case "presets":
                    Rect2 all = Loria.Help.Of(_presets[0]);
                    foreach (Button b in _presets) all = all.Merge(Loria.Help.Of(b));
                    lights.Add(all.Grow(10 * s));
                    break;
                case "card": lights.Add(new Rect2(CardAt + Shift(_drawer), new Vector2(205, 250) * s).Grow(8 * s)); break;
                default: base.HelpLights(key, lights); break;
            }
        }
    }

    public partial class StickerMenu
    {
        public override void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            switch (key)
            {
                case "pack": lights.Add(Pack.Merge(TabRect(0)).Grow(8 * s)); break;
                case "tabs": lights.Add(TabRect(0).Merge(TabRect(3)).Grow(8 * s)); break;
                case "size": lights.Add(Loria.Help.Of(_smaller).Merge(Loria.Help.Of(_bigger)).GrowIndividual(14 * s, 34 * s, 14 * s, 26 * s)); break;
                default: base.HelpLights(key, lights); break;
            }
        }
    }

    public partial class PaintMenu
    {
        public override void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            switch (key)
            {
                case "palette": lights.Add(new Rect2(PaletteCenter - new Vector2(142, 212) * s, new Vector2(284, 424) * s)); break;
                case "wheel": lights.Add(new Rect2(WheelPos - new Vector2(60, 58) * s, new Vector2(120, 124) * s)); break;
                case "brush": lights.Add(TrayCard(0).Grow(5 * s)); break;
                case "bucket": lights.Add(TrayCard(1).Grow(5 * s)); break;
                case "eraser": lights.Add(TrayCard(2).Grow(5 * s)); break;
                default: base.HelpLights(key, lights); break;
            }
        }
    }

    public partial class MaterialsMenu
    {
        private bool? _coverBefore;         // the tab that was open before the tutorial

        public override void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            switch (key)
            {
                case "tabs": lights.Add(Loria.Help.Of(_paperBtn).Merge(Loria.Help.Of(_coverBtn)).Grow(8 * s)); break;
                case "options": lights.Add(Loria.Help.Of(_options[0]).Merge(Loria.Help.Of(_options[3])).Grow(8 * s)); break;
                default: base.HelpLights(key, lights); break;
            }
        }

        public override bool HelpPrepare(string key)
        {
            if (key is not ("cover" or "paper")) return base.HelpPrepare(key);
            _coverBefore ??= _cover;
            if (_cover != (key == "cover")) SetMode(key == "cover");
            return base.HelpPrepare("drawer.0");
        }

        public override void HelpEnd()
        {
            base.HelpEnd();
            if (_coverBefore is bool before && before != _cover) SetMode(before);
            _coverBefore = null;
        }
    }
}

// ---------------------------------------------------------------- the bookshelf

namespace MyEngineeringLogbook.Shelf
{
    public partial class ShelfOverlay : Loria.IHelp
    {
        private BookshelfScreen.Spine _helpHover;      // the logbook Loria "holds the mouse on"

        public void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            Rect2 tag = _hover != null ? TagRect(_shelf.SpineRect(_hover)) : default;
            switch (key)
            {
                case "row":
                    Rect2 row = default;
                    foreach (var sp in _shelf.Spines)
                        if (sp.Row == _shelf.Row) row = row.Size == Vector2.Zero ? _shelf.SpineRect(sp) : row.Merge(_shelf.SpineRect(sp));
                    if (row.Size != Vector2.Zero) lights.Add(row.Grow(14 * s));
                    else HelpLights("plus", lights);
                    break;
                case "plus": if (HelpHas("plus")) lights.Add(_shelf.PlusRect().GrowIndividual(12 * s, 14 * s, 12 * s, 14 * s)); break;
                case "tag": if (_hover != null) lights.Add(tag.Merge(FrequentRect(tag)).Merge(StarRect(tag)).Grow(8 * s)); break;
                case "lock": if (_hover != null) lights.Add(LockRect(tag).Grow(4 * s)); break;
                case "trash": if (_hover != null) lights.Add(TrashRect(tag).Grow(10 * s)); break;
                case "rows": lights.Add(UpButton.Merge(DownButton).Merge(RowCard).Grow(8 * s)); break;
                case "card": lights.Add(_card.HelpRect.Intersection(new Rect2(Vector2.Zero, Size))); break;
            }
        }

        public bool HelpHas(string key) => key switch
        {
            "plus" => _shelf.HasPlusSlot,
            "hover" => _shelf.Spines.Count > 0,
            _ => true,
        };

        public bool HelpPrepare(string key)
        {
            if (key != "hover") _helpHover = null;
            if (key == "card") _card.HelpShow();
            if (key == "plus" && _shelf.PlusRow != _shelf.Row) _shelf.GoToRow(_shelf.PlusRow);
            if (key == "hover")
            {
                // an unfinished logbook if there is one, in this row, near the middle
                if (_helpHover == null || !_shelf.Spines.Contains(_helpHover))
                    _helpHover = _shelf.Spines.MinBy(x => (x.Book.Pinned ? 1000 : 0) + (x.Row == _shelf.Row ? 0 : 100) + Mathf.Abs(x.Col - 5));
                if (_helpHover.Row != _shelf.Row) _shelf.GoToRow(_helpHover.Row);
                // _Process follows the real mouse: hold this logbook out instead
                _hover = _helpHover;
                _lockHover = _trashHover = _plusHover = false;
                _shelf.SetHover(_hover, 2 * (float)GetProcessDeltaTime());
                QueueRedraw();
            }
            return !_shelf.Moving;
        }

        public void HelpEnd() => _hover = _helpHover = null;
    }

    public partial class LibraryCard
    {
        public Rect2 HelpRect => (GetGlobalTransform() * new Rect2(0, 0, W, H).Merge(MenuTab)).Grow(4);
        /// <summary>Slides the card up if the MENU tab had hidden it.</summary>
        public void HelpShow() => _hide = false;
    }
}

// ---------------------------------------------------------------- achievements

namespace MyEngineeringLogbook.Achievements
{
    public partial class BoardScreen : Loria.IHelp
    {
        private bool? _zoomedBefore;

        public bool HelpHas(string key) => key switch
        {
            "zoom" or "pins" => _canvas.Items.Count > 0,
            "empty" => _canvas.Items.Count == 0,
            "small" => _overlay.CanAdd && Year == System.DateTime.Now.Year,
            _ => true,
        };

        public bool HelpPrepare(string key)
        {
            _zoomedBefore ??= Zoomed;
            if (Moving) return false;
            if (key == "zoom" && !Zoomed) ZoomTo(0);
            else if (key != "zoom" && Zoomed) Unzoom();
            return !Moving && Zoomed == (key == "zoom");
        }

        public void HelpEnd()
        {
            if (_zoomedBefore == false && Zoomed) Unzoom();
            _zoomedBefore = null;
        }

        public void HelpLights(string key, List<Rect2> lights)
        {
            if (key is "pins" or "board")
            {
                Vector2 a = Vector2.Zero, b = BoardCanvas.Px;
                if (key == "pins" && _canvas.Items.Count > 0)
                {
                    a = b = _canvas.PinOf(0);
                    for (int i = 1; i < _canvas.Items.Count; i++) { a = a.Min(_canvas.PinOf(i)); b = b.Max(_canvas.PinOf(i)); }
                    a = (a - new Vector2(190, 90)).Max(Vector2.Zero);
                    b = (b + new Vector2(200, 270)).Min(BoardCanvas.Px);
                }
                lights.Add(Loria.Help.Around(_camera, new[] { BoardToWorld(a), BoardToWorld(b), BoardToWorld(new(a.X, b.Y)), BoardToWorld(new(b.X, a.Y)) })
                    .Intersection(_overlay.GetViewportRect()));
            }
            else _overlay.HelpLights(key, lights);
        }
    }

    public partial class BoardOverlay
    {
        public void HelpLights(string key, List<Rect2> lights)
        {
            float s = S;
            if (key == "small") { lights.Add(Loria.Help.Of(_pad).Grow(10 * s)); return; }
            ZoomLayout l = Layout();
            Rect2 r = key switch { "years" => PrevArrow.Merge(NextArrow).Grow(10), "paper" => l.Paper.Grow(8), "stats" => l.Card.Grow(6), "read" => l.Read.Grow(10), _ => default };
            if (r.Size != Vector2.Zero) lights.Add(new Rect2(Off + r.Position * s, r.Size * s).Intersection(new Rect2(Vector2.Zero, Size)));
        }
    }

    public partial class PinFlow : Loria.IHelp
    {
        private int _stepBefore;            // 0 = no tutorial running

        public bool HelpPrepare(string key)
        {
            if (_stepBefore == 0) _stepBefore = Step;
            int step = key == "step.2" ? 2 : 1;
            if (Step != step) { GoToStep(step); _helpWait = 0.6f; }
            _helpWait -= (float)GetProcessDeltaTime();      // the paper and the polaroid slide into place
            return _helpWait <= 0;
        }
        private float _helpWait;

        public void HelpEnd()
        {
            if (_stepBefore != 0 && _stepBefore != Step) GoToStep(_stepBefore);
            _stepBefore = 0;
        }

        public void HelpLights(string key, List<Rect2> lights)
        {
            float g = 10 * _stage.Root.Scale.X;
            switch (key)
            {
                case "sheet": lights.Add(Loria.Help.Of(_paperGroup).Grow(g)); break;
                case "continue": lights.Add(Loria.Help.Of(_continue).Grow(g)); break;
                case "photo": lights.Add(Loria.Help.Of(_fitPanel.Visible ? _fitPanel : _photo).Grow(g)); break;
                case "title": lights.Add(Loria.Help.Of(_title).Grow(g * 0.5f)); break;
                case "pin": lights.Add(Loria.Help.Of(_pinIt).Grow(g)); break;
            }
        }
    }
}

// ---------------------------------------------------------------- the desk hints

namespace MyEngineeringLogbook.Shelf
{
    public partial class DeskHints
    {
        /// <summary>The "bookshelf [D]" chip at the right edge.</summary>
        public Rect2 HelpRight => RightChip;
    }
}
