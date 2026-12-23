using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Loria;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook;

/// <summary>
/// Main, part 2: what Loria needs to know about the room. Which menu is open,
/// where the things of the room are on screen, and how to turn the chair during
/// the tour. (Main is a "partial class": one class written in two files.)
/// </summary>
public partial class Main : IHelp
{
    private LoriaGuide _loria;
    private bool _touring;             // the tour shows a notebook on the desk even before you own one

    public LoriaGuide Loria => _loria;

    /// <summary>Called at the end of _Ready.</summary>
    private void AddLoria()
    {
        string[] args = OS.GetCmdlineUserArgs();
        _loria = new LoriaGuide(this) { Name = "Loria", SpeaksFirst = args.Contains("--loria") || !(args.Contains("--bench") || args.Contains("--demo")) };
        AddChild(_loria);
        _buttons[0].Pressed += _ =>                 // Settings is not built yet: Loria says so
        {
            if (_state != State.Facing || _spot != Spot.Desk) return;
            ShowHints();                            // OnMenuPressed hid them, but we stay at the desk
            _loria.SettingsSoon();
        };
    }

    private void ShowHints() => _hints.Show(SpotNames[((int)_spot + 3) % 4], SpotNames[((int)_spot + 1) % 4], _spot == Spot.Desk);

    /// <summary>The menu that is open now ("" while something moves, or a window is open on top).</summary>
    public string LoriaPlace => _state switch
    {
        State.Facing => "room",
        State.InLog => !_logbook.HelpReady ? "" : _logbook.ReadOnly ? "logbookfinished" : "logbook",
        State.InCustom => _custom.HelpPlace,
        State.InShelf => _shelf.IsOpen && _shelf.Overlay.IsVisibleInTree() && !_shelf.Overlay.PopupOpen ? "bookshelf" : "",
        State.InBoard => _board.IsOpen && _board.Overlay.IsVisibleInTree() ? "achievements" : "",
        State.InPinFlow => _pin.IsOpen ? "finish" : "",
        _ => "",
    };

    /// <summary>The open menu, for its tutorial.</summary>
    public IHelp LoriaHelp => _state switch
    {
        State.InLog => _logbook,
        State.InCustom => _custom.HelpMenu,
        State.InShelf => _shelf.Overlay,
        State.InBoard => _board,
        State.InPinFlow => _pin,
        _ => this,
    };

    /// <summary>Everything written in the open logbook.</summary>
    public IEnumerable<string> LoriaTexts() => _logbook.Session.Notebook.Entries.SelectMany(e => e.Paragraphs).Select(p => p.PlainText);

    // ------------------------------------------------------------ the tour of the room

    public bool HelpHas(string key) => key is "pins" or "empty" ? _board.HelpHas(key) : true;

    /// <summary>"facing.Shelf": turns the chair there; true once it has arrived.</summary>
    public bool HelpPrepare(string key)
    {
        if (!key.StartsWith("facing.")) return true;
        if (_state != State.Facing) return false;
        Spot to = Enum.Parse<Spot>(key[7..]);
        if (_spot != to)
        {
            // from the bookshelf to the board: past the desk, like the chair really turns
            if (Math.Abs((int)to - (int)_spot) == 2 && to != Spot.Desk) TurnTo(Spot.Desk, () => TurnTo(to));
            else TurnTo(to);
            return false;
        }
        if (_spot == Spot.Desk && !_touring && Library.Instance.IsEmpty)
        {
            _touring = true;
            _hints.FirstLaunch = false;
            ShowHints();
        }
        if (_touring && _spot == Spot.Desk)
        {
            // a new user has no logbook yet: show the desk as it will be
            GetNode<Node3D>("Room/Logbook").Visible = true;
            foreach (PaperButton b in _buttons) if (!b.Enabled) b.SetEnabled(true);
            _hints.FirstLaunch = false;
        }
        return true;
    }

    public void HelpEnd()
    {
        if (!_touring) return;
        _touring = false;
        RefreshDesk();
        _hints.QueueRedraw();
    }

    public void HelpLights(string key, List<Rect2> lights)
    {
        void Things(float grow, params Node3D[] things)
        {
            Rect2? r = null;
            foreach (Node3D n in things)
                if (n.Visible && ScreenRect(n) is { } s) r = r?.Merge(s) ?? s;
            if (r is { } all) lights.Add(all.Grow(grow).Intersection(GetViewport().GetVisibleRect().Grow(-6)));
        }
        Node3D laptop = GetNode<Node3D>("Room/Laptop"), book = GetNode<Node3D>("Room/Logbook"), mat = GetNode<Node3D>("Room/CuttingBoard");
        float g = 10 * Mathf.Min(GetViewport().GetVisibleRect().Size.X / 1920f, GetViewport().GetVisibleRect().Size.Y / 1080f);
        switch (key)
        {
            case "desk": Things(g, laptop, book, mat, _buttons[0], _buttons[1], _buttons[2]); break;
            case "laptop": Things(g, laptop, _buttons[0]); break;
            case "log": Things(g, book, _buttons[1]); break;
            case "custom": Things(g, mat, _buttons[2]); break;
            case "settings.button": Things(g, _buttons[0]); break;
            case "shelf": Things(g, GetNode<Node3D>("Room/Bookshelf")); break;
            case "shelf.button": Things(g, _shelfButton); break;
            case "board": Things(g, GetNode<Node3D>("Room/Corkboard")); break;
            case "door": Things(g, GetNode<Node3D>("Room/DoorSlab")); break;
            case "door.button": Things(g, _exitButton); break;
            case "turn.right": lights.Add(_hints.HelpRight.Grow(g)); break;
        }
    }

    /// <summary>The rectangle around a 3D thing on screen (from the boxes around its meshes and pictures).</summary>
    private Rect2? ScreenRect(Node3D root)
    {
        var points = new List<Vector3>();
        void Collect(Node n)
        {
            if (n is Node3D { Visible: false }) return;
            if (n is MeshInstance3D or Sprite3D)
            {
                var v = (VisualInstance3D)n;
                Aabb box = v.GetAabb();
                for (int i = 0; i < 8; i++) points.Add(v.GlobalTransform * box.GetEndpoint(i));
            }
            foreach (Node child in n.GetChildren()) Collect(child);
        }
        Collect(root);
        if (points.Count == 0) return null;
        return Help.Around(_camera, points);
    }
}
