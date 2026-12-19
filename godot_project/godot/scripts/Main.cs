using Godot;
using System;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Book;

namespace MyEngineeringLogbook;

/// <summary>
/// Runs the start-up sequence of the app:
///   1. Blank postcard paper for <see cref="BlankSeconds"/>.
///   2. Room, title, date and stamp fade in TOGETHER (done at about 2 s),
///      then "Press any key to start" appears.
///   3. On any key / click: camera glides from top-down to the chair (front view).
///   4. The three paper buttons pop in over the laptop, logbook and cutting board.
///
/// This is a small "state machine": <see cref="_state"/> says which step we are
/// in, and input is only accepted in the step that expects it.
/// </summary>
public partial class Main : Node3D
{
    private enum State { RoomOnly, WaitingForStart, MovingToDesk, AtDesk, InLog, InCustom }

    [Export] public float BlankSeconds = 1.0f;
    [Export] public float FadeInSeconds = 1.0f;
    [Export] public float CameraMoveSeconds = 2.6f;

    private State _state = State.RoomOnly;
    private Camera3D _camera;
    private Marker3D _topDown, _aboveChair, _deskView;   // empty nodes that only hold a camera pose
    private Control _titleCard, _dateTag, _stamp, _roomCover, _pressToStart;
    private PaperButton[] _buttons;
    private Tween _pulse;
    private LogbookScreen _logbook;
    private CustomizeHub _custom;

    public override void _Ready()
    {
        // Turn the authored plain colors of the whole room into toon materials.
        ToonMaterials.Apply(GetNode("Room"));

        // Needed so Area3D nodes (the paper buttons) receive mouse events.
        GetViewport().PhysicsObjectPicking = true;

        _camera = GetNode<Camera3D>("Camera");
        _topDown = GetNode<Marker3D>("CameraPoses/TopDown");
        _aboveChair = GetNode<Marker3D>("CameraPoses/AboveChair");
        _deskView = GetNode<Marker3D>("CameraPoses/DeskView");
        _titleCard = GetNode<Control>("UI/TitleCard");
        _dateTag = GetNode<Control>("UI/DateTag");
        _stamp = GetNode<Control>("UI/Stamp");
        _roomCover = GetNode<Control>("UI/RoomCover");
        _pressToStart = GetNode<Control>("UI/PressToStart");
        _buttons = new[]
        {
            GetNode<PaperButton>("Menu/Settings"),
            GetNode<PaperButton>("Menu/Log"),
            GetNode<PaperButton>("Menu/Custom"),
        };
        foreach (PaperButton b in _buttons)
        {
            b.Visible = false;
            b.Pressed += OnMenuPressed;
        }

        // The Log screen drives the 3D logbook on the desk (Room/Logbook).
        _logbook = new LogbookScreen { Name = "LogbookScreen" };
        AddChild(_logbook);
        _logbook.Setup(_camera, GetNode<BookRig>("Room/Logbook"));
        _logbook.Closed += OnLogClosed;

        // The Custom screen: top-down view of the cutting mat and its 4 tools.
        _custom = new CustomizeHub { Name = "CustomizeHub" };
        AddChild(_custom);
        var look = LogbookLook.Load();
        var book = GetNode<BookRig>("Room/Logbook");
        book.SetShape(look.WidthCm / 100f, look.HeightCm / 100f, look.CornerMm / 1000f);   // the saved shape
        var paint = CoverPaint.Load();
        _custom.Setup(_camera, GetNode<Node3D>("Room/CuttingBoard"), book, look, paint);
        CoverLook.Apply(book, look, paint);                     // colors, paint, material, stickers
        Logbook.Pages.PaperPattern.Kind = look.Paper;           // the log pages use the chosen paper
        _custom.Closed += OnArrivedAtDesk;
        _custom.ToolChosen += OnCustomToolChosen;
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--demo") >= 0)
            AddChild(new Dev.DemoScript());   // developer test drive (see scripts/Dev)

        // Today's date, e.g. "DEC 17". Uses the computer's clock and language.
        GetNode<Label>("UI/DateTag/VBox/Date").Text = DateTime.Now.ToString("MMM d").ToUpper();

        // Start: camera on top. The paper "RoomCover" hides the 3D room and all
        // the text is invisible (alpha 0 through Modulate).
        _camera.GlobalTransform = _topDown.GlobalTransform;
        _camera.Fov = 35f;
        foreach (Control c in new[] { _titleCard, _dateTag, _stamp, _pressToStart })
            c.Modulate = Colors.Transparent;

        // The sequence below is a Tween: a timeline of property changes.
        // Steps run one after another, except inside the Parallel() block.
        Tween intro = CreateTween();
        intro.TweenInterval(BlankSeconds);
        intro.TweenProperty(_roomCover, "modulate:a", 0f, FadeInSeconds);       // room appears...
        intro.Parallel().TweenProperty(_titleCard, "modulate", Colors.White, FadeInSeconds); // ...with the title
        intro.Parallel().TweenProperty(_dateTag, "modulate", Colors.White, FadeInSeconds);
        intro.Parallel().TweenProperty(_stamp, "modulate", Colors.White, FadeInSeconds);
        intro.TweenProperty(_pressToStart, "modulate", Colors.White, 0.5f);
        intro.TweenCallback(Callable.From(OnReadyToStart));
    }

    private void OnReadyToStart()
    {
        _state = State.WaitingForStart;

        // Gentle blink on "Press to start", repeated forever (SetLoops()).
        _pulse = CreateTween().SetLoops();
        _pulse.TweenProperty(_pressToStart, "modulate:a", 0.35f, 0.8f);
        _pulse.TweenProperty(_pressToStart, "modulate:a", 1.0f, 0.8f);

        // Optional: "godot -- --autostart" skips the wait (used to record videos).
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--autostart") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--demo") >= 0)
            GetTree().CreateTimer(1.0).Timeout += StartMoveToDesk;
    }

    // _UnhandledInput gets every key / mouse event the UI did not use.
    public override void _UnhandledInput(InputEvent ev)
    {
        bool pressed = (ev is InputEventKey k && k.Pressed && !k.Echo)
                    || (ev is InputEventMouseButton m && m.Pressed)
                    || (ev is InputEventScreenTouch t && t.Pressed);

        if (pressed && _state == State.WaitingForStart)
            StartMoveToDesk();
    }

    private void StartMoveToDesk()
    {
        if (_state != State.WaitingForStart)
            return;
        _state = State.MovingToDesk;
        _pulse?.Kill();

        // Fade all the intro text out at the same time (SetParallel).
        Tween fade = CreateTween().SetParallel();
        fade.TweenProperty(_titleCard, "modulate:a", 0f, 0.4f);
        fade.TweenProperty(_pressToStart, "modulate:a", 0f, 0.3f);
        fade.TweenProperty(_dateTag, "modulate:a", 0f, 0.4f);
        fade.TweenProperty(_stamp, "modulate:a", 0f, 0.4f);

        // Glide the camera in two moves, like someone walking in and sitting down:
        //   A) drop straight down from the sky to just above the chair, still
        //      looking at the floor (so we never see over the walls);
        //   B) "sit down": lower to eye height while tilting up to face the desk.
        // TweenMethod calls the method every frame with t going from 0 to 1.
        float half = CameraMoveSeconds * 0.5f;
        Tween move = CreateTween();
        move.TweenMethod(Callable.From<float>(t => MoveCamera(_topDown, _aboveChair, t, 35f, 50f)), 0f, 1f, half)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        move.TweenMethod(Callable.From<float>(t => MoveCamera(_aboveChair, _deskView, t, 50f, 50f)), 0f, 1f, half)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        move.TweenCallback(Callable.From(OnArrivedAtDesk));
    }

    /// <summary>Puts the camera at fraction t (0..1) of the way between two poses.</summary>
    private void MoveCamera(Marker3D from, Marker3D to, float t, float fovFrom, float fovTo)
    {
        // InterpolateWith blends position AND rotation smoothly.
        _camera.GlobalTransform = from.GlobalTransform.InterpolateWith(to.GlobalTransform, t);
        _camera.Fov = Mathf.Lerp(fovFrom, fovTo, t);
    }

    private void OnArrivedAtDesk()
    {
        _state = State.AtDesk;
        for (int i = 0; i < _buttons.Length; i++)
            _buttons[i].Appear(i * 0.12f);   // pop in one after another
    }

    private void OnMenuPressed(string id)
    {
        if (_state != State.AtDesk) return;
        if (id == "log")
        {
            _state = State.InLog;
            foreach (PaperButton b in _buttons) b.Disappear();
            // The log pages keep the standard size for now, so the book morphs
            // back to 15 x 21 cm while it is open (and to the saved shape after).
            GetNode<BookRig>("Room/Logbook").MorphShape(BookShape.W0, BookShape.D0, BookShape.R0, 0.5f);
            _logbook.Open();
        }
        else if (id == "custom")
        {
            _state = State.InCustom;
            foreach (PaperButton b in _buttons) b.Disappear();
            _custom.Open();
        }
        else
            GD.Print($"Menu not built yet: {id}");   // Settings comes later
    }

    /// <summary>A tool on the mat was clicked (0 ruler, 1 stickers, 2 paint, 3 paper).</summary>
    private void OnCustomToolChosen(int index) => GD.Print($"Customize menu {index + 1}");

    private void OnLogClosed()
    {
        LogbookLook look = _custom.Look;
        GetNode<BookRig>("Room/Logbook").MorphShape(look.WidthCm / 100f, look.HeightCm / 100f, look.CornerMm / 1000f, 0.5f);
        OnArrivedAtDesk();   // back at the desk: buttons pop in again
    }
}
