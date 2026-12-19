using Godot;
using System;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Book;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook;

/// <summary>
/// Runs the start-up sequence of the app:
///   1. Blank postcard paper for <see cref="BlankSeconds"/>.
///   2. Room, title, date and stamp fade in TOGETHER (done at about 2 s),
///      then "Press any key to start" appears.
///   3. On any key / click: camera glides from top-down to the chair (front view).
///   4. The three paper buttons pop in over the laptop, logbook and cutting board.
///   5. D turns the chair 90 degrees to the bookshelf (A turns back); there the
///      "The Bookshelf" paper button opens the shelf of logbooks (Shelf/).
///
/// This is a small "state machine": <see cref="_state"/> says which step we are
/// in, and input is only accepted in the step that expects it.
/// </summary>
public partial class Main : Node3D
{
	private enum State { RoomOnly, WaitingForStart, MovingToDesk, AtDesk, Turning, FacingShelf, InShelf, InLog, InCustom }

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
	private BookshelfScreen _shelf;
	private PaperButton _shelfButton;
	private DeskHints _hints;
	private bool _newBookFlow;        // a new logbook: Customize, then back to the shelf

	public override void _Ready()
	{
		// Developer runs (demo / benchmark) need a logbook to work with.
		bool dev = Array.IndexOf(OS.GetCmdlineUserArgs(), "--demo") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--bench") >= 0;
		if (dev && Library.Instance.IsEmpty && Array.IndexOf(OS.GetCmdlineUserArgs(), "--empty") < 0)
		{
			Library.Instance.CurrentId = Library.Instance.NewBook("Demo logbook", "").Id;
			Library.Instance.Save();
		}

		SetBookTag();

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
		_shelfButton = GetNode<PaperButton>("Menu/Bookshelf");
		_shelfButton.Visible = false;
		_shelfButton.Pressed += OnMenuPressed;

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
		ApplyPageSize(look);
		_custom.Saved += () => ApplyPageSize(_custom.Look);
		_custom.Closed += OnCustomClosed;
		_custom.ToolChosen += OnCustomToolChosen;
		// The bookshelf (turn the chair with D) and the hints for turning.
		_shelf = new BookshelfScreen { Name = "Bookshelf" };
		AddChild(_shelf);
		_shelf.Setup(_camera, GetNode<Node3D>("Room/Bookshelf"));
		_shelf.Closed += () => TurnToDesk();
		_shelf.Chosen += OnBookChosen;
		_shelf.Created += OnBookCreated;
		var hintLayer = new CanvasLayer { Layer = 1 };
		AddChild(hintLayer);
		_hints = new DeskHints();
		hintLayer.AddChild(_hints);
		_hints.TurnRight += () => { if (_state == State.AtDesk) TurnToShelf(); };
		_hints.TurnLeft += () => { if (_state == State.FacingShelf) TurnToDesk(); };
		RefreshDesk();

		if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--bench") >= 0)
			AddChild(new Dev.Bench());        // developer frame-time benchmark (see scripts/Dev)
		else if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--demo") >= 0)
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
		if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--autostart") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--demo") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--bench") >= 0)
			GetTree().CreateTimer(1.0).Timeout += StartMoveToDesk;
	}

	// _UnhandledInput gets every key / mouse event the UI did not use.
	public override void _UnhandledInput(InputEvent ev)
	{
		bool pressed = (ev is InputEventKey k && k.Pressed && !k.Echo)
					|| (ev is InputEventMouseButton m && m.Pressed)
					|| (ev is InputEventScreenTouch t && t.Pressed);

		if (pressed && _state == State.WaitingForStart)
		{
			StartMoveToDesk();
			return;
		}
		// Turn the chair: D at the desk looks at the bookshelf, A (or Esc) turns back.
		if (ev is InputEventKey { Pressed: true, Echo: false } key)
		{
			if (_state == State.AtDesk && key.Keycode == Key.D) TurnToShelf();
			else if (_state == State.FacingShelf && key.Keycode is Key.A or Key.Escape) TurnToDesk();
		}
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
		RefreshDesk();
		for (int i = 0; i < _buttons.Length; i++)
			_buttons[i].Appear(i * 0.12f);   // pop in one after another
		_hints.Show(DeskHints.Mode.Desk);
	}

	// ---------------------------------------------------------------- the chair turns

	/// <summary>Camera at the chair, turned to face the bookshelf.</summary>
	private Transform3D ShelfView()
	{
		Vector3 eye = _deskView.GlobalPosition;
		Vector3 shelf = GetNode<Node3D>("Room/Bookshelf").GlobalTransform * new Vector3(-0.175f, 0.98f, 0);
		return new Transform3D(Basis.Identity, eye).LookingAt(shelf, Vector3.Up);
	}

	/// <summary>Smooth turn of the camera (the office chair swivels), then done().</summary>
	private void Swivel(Transform3D to, float fovTo, float seconds, Action done)
	{
		_state = State.Turning;
		Transform3D from = _camera.GlobalTransform;
		float fovFrom = _camera.Fov;
		Tween t = CreateTween();
		t.TweenMethod(Callable.From<float>(k =>
		{
			_camera.GlobalTransform = from.InterpolateWith(to, k);
			_camera.Fov = Mathf.Lerp(fovFrom, fovTo, k);
		}), 0f, 1f, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		t.TweenCallback(Callable.From(done));
	}

	/// <summary>D at the desk: turn right to the bookshelf.</summary>
	private void TurnToShelf(Action then = null)
	{
		foreach (PaperButton b in _buttons) if (b.Visible) b.Disappear();
		_hints.Show(DeskHints.Mode.None);
		Swivel(ShelfView(), 60f, 0.6f, then ?? (() =>
		{
			_state = State.FacingShelf;
			_shelfButton.Appear(0f);
			_hints.Show(DeskHints.Mode.Shelf);
		}));
	}

	/// <summary>A at the shelf (or leaving the shelf menu): turn back to the desk.</summary>
	private void TurnToDesk(Action then = null)
	{
		if (_shelfButton.Visible) _shelfButton.Disappear();
		_hints.Show(DeskHints.Mode.None);
		Swivel(_deskView.GlobalTransform, 50f, _state == State.FacingShelf ? 0.6f : 0.9f, then ?? OnArrivedAtDesk);
	}

	// ---------------------------------------------------------------- logbooks

	/// <summary>Greys out Log and Custom (and hides the desk book) until there
	/// is a logbook on the shelf.</summary>
	private void RefreshDesk()
	{
		bool any = !Library.Instance.IsEmpty && Library.Instance.Current != null;
		_buttons[1].SetEnabled(any);
		_buttons[2].SetEnabled(any);
		GetNode<Node3D>("Room/Logbook").Visible = any;
		_hints.FirstLaunch = Library.Instance.IsEmpty;
	}

	/// <summary>Loads the logbook in use (Library.CurrentId) onto the desk:
	/// its shape, cover, paper and pages.</summary>
	private void LoadCurrentLogbook()
	{
		var look = LogbookLook.Load();
		var paint = CoverPaint.Load();
		var book = GetNode<BookRig>("Room/Logbook");
		book.SetShape(look.WidthCm / 100f, look.HeightCm / 100f, look.CornerMm / 1000f);
		_custom.SetLogbook(look, paint);
		CoverLook.Apply(book, look, paint);
		Logbook.Pages.PaperPattern.Kind = look.Paper;
		SetBookTag();
		_logbook.Reload();
		ApplyPageSize(look);
		book.InvalidatePages();
		RefreshDesk();
	}

	/// <summary>Page 1 of the logbook shows its shelf tag (name + Tag No.).</summary>
	private static void SetBookTag()
	{
		ShelfBook b = Library.Instance.Current;
		Logbook.Pages.PageCanvas.BookTag = b == null ? ("", 0) : (b.Name, b.Tag);
	}

	/// <summary>Double-click on a spine: that logbook goes to the desk.</summary>
	private void OnBookChosen(string id)
	{
		Library.Instance.CurrentId = id;
		Library.Instance.Save();
		LoadCurrentLogbook();
		TurnToDesk();
	}

	/// <summary>A new tag was confirmed: design the new logbook in Customize,
	/// then it goes onto the shelf (OnCustomClosed).</summary>
	private void OnBookCreated(string id)
	{
		LoadCurrentLogbook();
		_newBookFlow = true;
		TurnToDesk(() =>
		{
			_state = State.InCustom;
			RefreshDesk();
			_custom.Open();
		});
	}

	private void OnCustomClosed()
	{
		if (!_newBookFlow) { OnArrivedAtDesk(); return; }
		_newBookFlow = false;
		// the new logbook leaves the desk and stands on the shelf, right of the last one
		TurnToShelf(() =>
		{
			_state = State.InShelf;
			_shelf.OpenAt(Library.Instance.CurrentId);
		});
	}

	private void OnMenuPressed(string id)
	{
		if (id == "bookshelf")
		{
			if (_state != State.FacingShelf) return;
			_state = State.InShelf;
			_shelfButton.Disappear();
			_hints.Show(DeskHints.Mode.None);
			_shelf.Open();
			return;
		}
		if (_state != State.AtDesk) return;
		_hints.Show(DeskHints.Mode.None);
		if (id == "log")
		{
			_state = State.InLog;
			foreach (PaperButton b in _buttons) b.Disappear();
			ShowDeskProps(false);   // the open book needs the whole desk: no mat / laptop under it
			_logbook.Open();
			Cursors.Triangle();     // the Log uses a triangular pointer (not the hand)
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

	/// <summary>The log pages follow the logbook size: same line spacing and
	/// margins, so a smaller book has fewer and shorter lines (PageGeometry).</summary>
	private void ApplyPageSize(LogbookLook look)
	{
		Logbook.Pages.PageGeometry.SetFromCover(look.WidthCm, look.HeightCm);
		GetNode<BookRig>("Room/Logbook").SetPageSize(Logbook.Pages.PageGeometry.WidthCm / 100f, Logbook.Pages.PageGeometry.HeightCm / 100f);
		_logbook.Session?.Reflow();   // keep the content: re-flow it onto the new pages
	}

	/// <summary>Hides (or shows again) the cutting mat with its tools and the laptop.
	/// The open logbook is pulled to the middle of the desk and is much wider than
	/// when closed, so in Log mode these props would poke through its pages.</summary>
	private void ShowDeskProps(bool show)
	{
		GetNode<Node3D>("Room/CuttingBoard").Visible = show;
		GetNode<Node3D>("Room/Laptop").Visible = show;
	}

	private void OnLogClosed()
	{
		Cursors.Reset();     // normal pointer again at the desk
		ShowDeskProps(true);
		OnArrivedAtDesk();   // back at the desk: buttons pop in again
	}
}
