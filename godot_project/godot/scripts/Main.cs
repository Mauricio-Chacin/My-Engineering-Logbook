using Godot;
using System;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Logbook;
using MyEngineeringLogbook.Logbook.Book;
using MyEngineeringLogbook.Room;
using MyEngineeringLogbook.Shelf;
using MyEngineeringLogbook.Achievements;
using MyEngineeringLogbook.Logbook.Model;

namespace MyEngineeringLogbook;

/// <summary>
/// Runs the start-up sequence of the app:
///   1. Blank postcard paper for <see cref="BlankSeconds"/>.
///   2. Room, title, date and stamp fade in TOGETHER (done at about 2 s),
///      then "Press any key to start" appears.
///   3. On any key / click: camera glides from top-down to the chair (front view).
///   4. The three paper buttons pop in over the laptop, logbook and cutting board.
///   5. A / D turn the chair around the whole room, 90 degrees at a time:
///      desk → (D) bookshelf → (D) back door → (D) cork board → (D) desk.
///      Each spot has its paper button: The Bookshelf (Shelf/), Exit on the
///      back door, Achievements on the cork board (Achievements/).
///
/// This is a small "state machine": <see cref="_state"/> says which step we are
/// in, and input is only accepted in the step that expects it.
/// </summary>
public partial class Main : Node3D
{
	private enum State { RoomOnly, WaitingForStart, MovingToDesk, Facing, Turning, InShelf, InLog, InCustom, InBoard, InPinFlow, InSettings, Exiting }
	/// <summary>Where the chair faces, in the order D turns it (A goes back).</summary>
	public enum Spot { Desk, Shelf, Door, Board }
	private static readonly string[] SpotNames = { "desk", "bookshelf", "back door", "cork board" };

	[Export] public float BlankSeconds = 1.0f;
	[Export] public float FadeInSeconds = 1.0f;
	[Export] public float CameraMoveSeconds = 2.6f;

	private State _state = State.RoomOnly;
	private Spot _spot = Spot.Desk;
	private Camera3D _camera;
	private Marker3D _topDown, _aboveChair, _deskView;   // empty nodes that only hold a camera pose
	private Control _titleCard, _dateTag, _stamp, _roomCover, _pressToStart;
	private PaperButton[] _buttons;
	private Tween _pulse;
	private LogbookScreen _logbook;
	private CustomizeHub _custom;
	private BookshelfScreen _shelf;
	private BoardScreen _board;
	private PinFlow _pin;
	private PaperButton _shelfButton, _boardButton, _exitButton;
	private DeskHints _hints;
	private bool _newBookFlow;        // a new logbook: Customize, then back to the shelf

	public Spot Facing => _spot;
	public bool Idle => _state == State.Facing;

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
		_boardButton = GetNode<PaperButton>("Menu/Achievements");
		_exitButton = GetNode<PaperButton>("Menu/Exit");
		foreach (PaperButton b in new[] { _shelfButton, _boardButton, _exitButton })
		{
			b.Visible = false;
			b.Pressed += OnMenuPressed;
		}

		// The Log screen drives the 3D logbook on the desk (Room/Logbook).
		_logbook = new LogbookScreen { Name = "LogbookScreen" };
		AddChild(_logbook);
		_logbook.Setup(_camera, GetNode<BookRig>("Room/Logbook"));
		_logbook.Closed += OnLogClosed;
		_logbook.ReadOnly = Library.Instance.Current?.Locked == true;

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
		_shelf.Closed += () => TurnTo(Spot.Desk);
		_shelf.Chosen += OnBookChosen;
		_shelf.Created += OnBookCreated;
		_shelf.FinishRequested += OnFinishRequested;
		_shelf.Deleted += OnBookDeleted;
		// The achievements board (cork board, left wall) and the finish-a-logbook flow.
		_board = new BoardScreen { Name = "Board" };
		AddChild(_board);
		_board.Setup(_camera, GetNode<Node3D>("Room/Corkboard"));
		_board.Closed += () => TurnTo(Spot.Desk);
		_board.ReadRequested += OnReadFromBoard;
		_pin = new PinFlow { Name = "PinFlow" };
		AddChild(_pin);
		_pin.Setup(_camera, GetNode<Node3D>("Room/Desk"), DeskPose);
		_pin.Closed += () => { ShowDeskProps(true); RefreshDesk(); ArriveAt(Spot.Desk); };
		_pin.Pinned += OnPinned;
		AddDaylight();
		AddChild(new WindowView(GetNode<MeshInstance3D>("Room/Window/View")));   // morning, noon, afternoon, night
		GetViewport().SizeChanged += OnWindowResized;

		var hintLayer = new CanvasLayer { Layer = 1 };
		AddChild(hintLayer);
		_hints = new DeskHints();
		hintLayer.AddChild(_hints);
		_hints.TurnRight += () => { if (_state == State.Facing) Turn(1); };
		_hints.TurnLeft += () => { if (_state == State.Facing) Turn(-1); };
		AddDeskThings();
		RefreshDesk();
		AddLoria();      // the guide: phone, tutorials, first visit (scripts/Loria)
		AddSettings();   // the laptop, and the settings at work (scripts/Settings)
		AddSync();       // the same logbooks on all your computers (scripts/Sync)
		AddDiscord();    // what your friends see on Discord (scripts/Discord)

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
		// Turn the chair around the room: D = next spot (to the right), A = back.
		// Esc away from the desk turns straight back to it.
		// (These keys can be changed in the Settings menu: see scripts/Settings/Shortcuts.cs.)
		if (_state == State.Facing)
		{
			if (Shortcuts.Hit(ev, "right")) Turn(1);
			else if (Shortcuts.Hit(ev, "left")) Turn(-1);
			else if (Shortcuts.Hit(ev, "back") && _spot != Spot.Desk) TurnTo(Spot.Desk);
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
		move.TweenMethod(Callable.From<float>(t => MoveCamera(_topDown.GlobalTransform, _aboveChair.GlobalTransform, t, 35f, DeskFov)), 0f, 1f, half)
			.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
		move.TweenMethod(Callable.From<float>(t => MoveCamera(_aboveChair.GlobalTransform, DeskPose(), t, DeskFov, DeskFov)), 0f, 1f, half)
			.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
		move.TweenCallback(Callable.From(OnArrivedAtDesk));
	}

	/// <summary>Puts the camera at fraction t (0..1) of the way between two poses.</summary>
	private void MoveCamera(Transform3D from, Transform3D to, float t, float fovFrom, float fovTo)
	{
		// InterpolateWith blends position AND rotation smoothly.
		_camera.GlobalTransform = from.InterpolateWith(to, t);
		_camera.Fov = Mathf.Lerp(fovFrom, fovTo, t);
	}

	private void OnArrivedAtDesk() => ArriveAt(Spot.Desk);

	// ---------------------------------------------------------------- the chair turns

	/// <summary>The camera pose (and field of view) when the chair faces a spot.</summary>
	private (Transform3D pose, float fov) PoseOf(Spot spot)
	{
		Vector3 eye = _deskView.GlobalPosition;
		switch (spot)
		{
			case Spot.Shelf:
				Vector3 shelf = GetNode<Node3D>("Room/Bookshelf").GlobalTransform * new Vector3(-0.175f, 0.98f, 0);
				return (new Transform3D(Basis.Identity, eye).LookingAt(shelf, Vector3.Up), 60f);
			case Spot.Door:
				// roll the chair back a little so the whole door fits
				Vector3 back = new(0, 1.25f, -0.45f);
				return (new Transform3D(Basis.Identity, back).LookingAt(new Vector3(0, 1.08f, 1.6f), Vector3.Up), 60f);
			case Spot.Board:
				Vector3 side = new(-0.45f, 1.3f, 0.15f);
				Vector3 board = GetNode<Node3D>("Room/Corkboard").GlobalPosition + new Vector3(0, -0.04f, 0);
				return (new Transform3D(Basis.Identity, side).LookingAt(board, Vector3.Up), 50f);
			default:
				return (DeskPose(), DeskFov);
		}
	}

	private const float DeskFov = 50f;

	/// <summary>The seat at the desk. In a narrow window (split screen) the chair
	/// rolls back just enough for all three paper buttons to be on screen.</summary>
	private Transform3D DeskPose()
	{
		const float halfButton = 0.13f, margin = 0.93f;	   // half a button in meters; part of the window to use
		Transform3D seat = _deskView.GlobalTransform, toSeat = seat.AffineInverse();
		Vector2 view = GetViewport().GetVisibleRect().Size;
		float tan = Mathf.Tan(Mathf.DegToRad(DeskFov / 2)) * view.X / Mathf.Max(1f, view.Y) * margin;
		float back = 0;
		foreach (PaperButton b in _buttons)
		{
			Vector3 p = toSeat * b.GlobalPosition;			// seen from the seat: x to the right, -z forward
			back = Mathf.Max(back, (Mathf.Abs(p.X) + halfButton) / tan + p.Z);
		}
		return seat.TranslatedLocal(new Vector3(0, 0, back));
	}

	/// <summary>The window changed size: re-frame what the chair is facing.</summary>
	private void OnWindowResized()
	{
		if (_state != State.Facing) return;
		var (pose, fov) = PoseOf(_spot);
		_camera.GlobalTransform = pose;
		_camera.Fov = fov;
	}

	/// <summary>The paper button(s) of a spot.</summary>
	private PaperButton[] ButtonsOf(Spot spot) => spot switch
	{
		Spot.Desk => _buttons,
		Spot.Shelf => new[] { _shelfButton },
		Spot.Door => new[] { _exitButton },
		_ => new[] { _boardButton },
	};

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

	/// <summary>D (+1) or A (-1): turn to the next spot around the room.</summary>
	private void Turn(int dir) => TurnTo((Spot)(((int)_spot + dir + 4) % 4));

	/// <summary>Turns the chair to a spot (then: what to do on arrival; default:
	/// show that spot's paper button and the A / D hints).</summary>
	public void TurnTo(Spot to, Action then = null)
	{
		foreach (Spot sp in Enum.GetValues<Spot>())
			foreach (PaperButton b in ButtonsOf(sp))
				if (b.Visible) b.Disappear();
		_hints.HideAll();
		_stack.Listen(false);
		var (pose, fov) = PoseOf(to);
		// we sit on the chair: it would stand between the camera and the back door
		var chair = GetNode<Node3D>("Room/Chair");
		if (to == Spot.Door) chair.Visible = false;
		else if (!chair.Visible) then = (then ?? (() => ArriveAt(to))) + (() => chair.Visible = true);
		int steps = Math.Abs((int)to - (int)_spot);
		float seconds = _state == State.Facing && steps % 2 == 1 ? 0.6f : 0.9f;
		_spot = to;
		Swivel(pose, fov, seconds, then ?? (() => ArriveAt(to)));
	}

	/// <summary>Arrived at a spot: its button(s) pop in and the hints say where A / D go.</summary>
	private void ArriveAt(Spot spot)
	{
		_state = State.Facing;
		_spot = spot;
		OnWindowResized();	  // the window may have changed size while a menu was open
		if (spot == Spot.Desk) RefreshDesk();
		PaperButton[] bs = ButtonsOf(spot);
		for (int i = 0; i < bs.Length; i++)
			bs[i].Appear(i * 0.12f);   // pop in one after another
		_stack.Listen(spot == Spot.Desk);
		SyncNow(false);
		_hints.Show(SpotNames[((int)spot + 3) % 4], SpotNames[((int)spot + 1) % 4], spot == Spot.Desk);
	}

	/// <summary>The back door: a light-colored "outside" behind the door leaf,
	/// seen when it swings open on Exit.</summary>
	private void AddDaylight()
	{
		var light = new MeshInstance3D
		{
			Name = "Daylight",
			Mesh = new QuadMesh { Size = new Vector2(0.9f, 2.02f) },
			Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi), new Vector3(0, 1.01f, 1.588f)),
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("F4E27A"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
		};
		GetNode("Room").AddChild(light);
	}

	// ---------------------------------------------------------------- logbooks

	/// <summary>Greys out Log and Custom (and hides the desk book) until there
	/// is a logbook on the shelf.</summary>
	private void RefreshDesk()
	{
		bool any = !Library.Instance.IsEmpty && Library.Instance.Current != null;
		bool locked = Library.Instance.Current?.Locked == true;
		_buttons[1].SetEnabled(any);
		_buttons[2].SetEnabled(any && !locked, locked ? "finished logbook" : "needs a logbook");
		GetNode<Node3D>("Room/Logbook").Visible = any;
		_hints.FirstLaunch = Library.Instance.IsEmpty;
		RefreshDeskThings();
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
		_logbook.ReadOnly = Library.Instance.Current?.Locked == true;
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
		TurnTo(Spot.Desk);
	}

	/// <summary>A logbook was deleted on the shelf: its pin leaves the board and,
	/// if it was the one on the desk, the desk takes the newest logbook left.</summary>
	private void OnBookDeleted(bool wasOnDesk)
	{
		_board.Refresh();
		if (wasOnDesk) LoadCurrentLogbook();
	}

	/// <summary>A new tag was confirmed: design the new logbook in Customize,
	/// then it goes onto the shelf (OnCustomClosed).</summary>
	private void OnBookCreated(string id)
	{
		LoadCurrentLogbook();
		_newBookFlow = true;
		TurnTo(Spot.Desk, () =>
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
		_spot = Spot.Desk;
		TurnTo(Spot.Shelf, () =>
		{
			_state = State.InShelf;
			_shelf.OpenAt(Library.Instance.CurrentId);
		});
	}

	private void OnMenuPressed(string id)
	{
		if (_state != State.Facing) return;
		_stack.Listen(false);
		if (id == "bookshelf" && _spot == Spot.Shelf)
		{
			_state = State.InShelf;
			_shelfButton.Disappear();
			_hints.HideAll();
			_shelf.Open();
			return;
		}
		if (id == "achievements" && _spot == Spot.Board)
		{
			_state = State.InBoard;
			_boardButton.Disappear();
			_hints.HideAll();
			_board.Open();
			return;
		}
		if (id == "exit" && _spot == Spot.Door)
		{
			Exit();
			return;
		}
		if (_spot != Spot.Desk) return;
		_hints.HideAll();
		if (id == "log") OpenLog();
		else if (id == "custom")
		{
			_state = State.InCustom;
			foreach (PaperButton b in _buttons) b.Disappear();
			_custom.Open();
		}
		else
			OpenSettings();   // the laptop (scripts/Settings)
	}

	private void OpenLog()
	{
		_state = State.InLog;
		_hints.HideAll();
		foreach (PaperButton b in _buttons) if (b.Visible) b.Disappear();
		ShowDeskProps(false);   // the open book needs the whole desk: no mat / laptop under it
		_logbook.Open();
		Cursors.Triangle();     // the Log uses a triangular pointer (not the hand)
	}

	// ---------------------------------------------------------------- achievements

	/// <summary>A logbook was locked on the shelf: back to the desk, which is
	/// cleared for the paper (its story) and the polaroid (its photo).</summary>
	private void OnFinishRequested(ShelfBook b)
	{
		if (b.Id == Library.Instance.CurrentId) _logbook.ReadOnly = true;
		_state = State.InPinFlow;
		TurnTo(Spot.Desk, () =>
		{
			_state = State.InPinFlow;
			RefreshDesk();
			ShowDeskProps(false);
			GetNode<Node3D>("Room/Logbook").Visible = false;
			_pin.Start(b);
		});
	}

	/// <summary>Pin It!: the chair turns left to the board and the new pin lands.</summary>
	private void OnPinned(string id)
	{
		ShowDeskProps(true);
		RefreshDesk();
		_state = State.Turning;
		TurnTo(Spot.Board, () =>
		{
			_state = State.InBoard;
			_board.Open(id);
		});
	}

	/// <summary>"Read the logbook" on a stats card: that logbook goes to the
	/// desk and opens (read only).</summary>
	private void OnReadFromBoard(string id)
	{
		Library.Instance.CurrentId = id;
		Library.Instance.Save();
		LoadCurrentLogbook();
		TurnTo(Spot.Desk, () => { _state = State.Facing; _spot = Spot.Desk; RefreshDesk(); OpenLog(); });
	}

	// ---------------------------------------------------------------- exit

	/// <summary>Exit on the back door: everything is saved, the door swings
	/// open onto the daylight, "Saved", and the app closes (about 1.5 s).</summary>
	public void Exit()
	{
		if (_state == State.Exiting) return;
		_state = State.Exiting;
		_exitButton.Disappear();
		_hints.HideAll();
		SaveAll();
		var slab = GetNode<Node3D>("Room/DoorSlab");
		float y0 = slab.Rotation.Y;
		Tween t = CreateTween();
		t.TweenProperty(slab, "rotation:y", y0 - Mathf.DegToRad(100), 0.8f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		t.Parallel().TweenProperty(_camera, "position", _camera.Position + _camera.GlobalBasis.Z * -0.35f, 1.0f).SetTrans(Tween.TransitionType.Sine);

		var layer = new CanvasLayer { Layer = 10 };
		AddChild(layer);
		var tag = new Label { Text = "Saved", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		tag.AddThemeFontOverride("font", Achievements.AchArt.Hand);
		tag.AddThemeFontSizeOverride("font_size", 54);
		tag.AddThemeColorOverride("font_color", Logbook.UI.PaperStyle.Ink);
		var box = Logbook.UI.PaperStyle.Box(new Color("F5EAD4"), 3, 6);
		box.SetCornerRadiusAll(14);
		box.ContentMarginLeft = box.ContentMarginRight = 40;
		tag.AddThemeStyleboxOverride("normal", box);
		tag.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
		tag.Modulate = Colors.Transparent;
		layer.AddChild(tag);
		var fade = new ColorRect { Color = new Color("F4E27A", 0) };
		fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(fade);
		var bye = new Label { Text = "See you next session!", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Modulate = Colors.Transparent };
		bye.AddThemeFontOverride("font", Achievements.AchArt.Hand);
		bye.AddThemeFontSizeOverride("font_size", 44);
		bye.AddThemeColorOverride("font_color", Logbook.UI.PaperStyle.Ink);
		bye.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(bye);
		t.Parallel().TweenProperty(tag, "modulate", Colors.White, 0.25f).SetDelay(0.35f);
		t.TweenProperty(fade, "color:a", 1f, 0.45f);
		t.Parallel().TweenProperty(tag, "modulate:a", 0f, 0.2f);
		t.Parallel().TweenProperty(bye, "modulate", Colors.White, 0.3f);
		t.TweenInterval(0.35f);
		t.TweenCallback(Callable.From(() => { Sync.SyncFolder.SendBeforeClosing(); GetTree().Quit(); }));
	}

	/// <summary>Last flush before closing. Everything already autosaves; this
	/// writes whatever changed in the last second.</summary>
	private void SaveAll()
	{
		Library.Instance.Save();
		if (!_logbook.ReadOnly && Library.Instance.Current != null) NotebookStore.Save(_logbook.Session.Notebook);
	}

	public override void _Notification(int what)
	{
		if (what != NotificationWMCloseRequest || _state == State.Exiting) return;
		SaveAll();   // closing the window saves the same way
		Sync.SyncFolder.SendBeforeClosing();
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
		_stack.Visible = show;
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
