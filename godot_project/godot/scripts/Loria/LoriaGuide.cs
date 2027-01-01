using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace MyEngineeringLogbook.Loria;

/// <summary>
/// Decides when Loria talks, and about what:
///   - the first time ever: the first visit (your name, the tour of the room);
///   - every other start: one random greeting when you sit down at the desk;
///   - the phone: "do you need help?" and the tutorial of the menu you are in;
///   - 15 minutes without touching anything: a wake-up call;
///   - while you write in the logbook: a short message now and then.
/// The texts are in LoriaScript, the drawing in LoriaBox / LoriaPhone / LoriaSprite.
/// What it needs from the room is in Main.Loria.cs.
/// </summary>
public partial class LoriaGuide : CanvasLayer
{
    private const float IdleMinutes = 15, SleepMinutes = 3, RingSeconds = 14;

    public LoriaBox Box { get; private set; }
    public LoriaPhone Phone { get; private set; }
    public LoriaBubble Bubble { get; private set; }
    public LoriaMemory Memory { get; } = LoriaMemory.Load();
    /// <summary>False in developer runs (--bench, --demo): Loria only answers the phone.</summary>
    public bool SpeaksFirst = true;

    private readonly Main _main;
    private readonly Random _random = new();
    private bool _arrived;                       // sat down at the desk (once per start)
    private IHelp _helping;                      // the menu a tutorial is about
    private string _place = "", _ringingFor = "";
    private float _placeTime, _still, _writing, _nextMessage = 180, _sinceKey = 99;
    private List<int> _messages = new();

    public LoriaGuide() { }                      // Godot needs an empty constructor; not used
    public LoriaGuide(Main main) { _main = main; Layer = 12; }

    /// <summary>What Loria calls you.</summary>
    public string PlayerName => Memory.Name == "" ? "Compai" : Memory.Name;

    public override void _Ready()
    {
        Phone = new LoriaPhone();
        AddChild(Phone);
        Phone.Pressed += Call;
        Bubble = new LoriaBubble();
        AddChild(Bubble);
        Box = new LoriaBox { PlayerName = () => PlayerName, CanShow = CanShow, Lights = LightsFor };
        AddChild(Box);
        Phone.Visible = false;
    }

    // ------------------------------------------------------------ every frame

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        string place = _main.LoriaPlace;
        _placeTime = place == _place ? _placeTime + dt : 0;
        if (place != _place && Bubble.Open) Bubble.Close();
        _place = place;

        Vector2 window = Box.GetViewportRect().Size;
        bool narrow = window.X / Mathf.Max(1, window.Y) < 1.3f;
        Phone.Place(window, Box.U, narrow);
        Bubble.Place(window, Box.U, narrow);
        bool onTour = Box.Active && Box.Current.Facing != null;          // the chair turns: keep the phone
        // switched off in the Settings menu: no phone and not a word
        if (!Prefs.Now.Access.Loria)
        {
            Phone.Visible = false;
            _ringingFor = "";
            if (Box.Active) Box.Cancel();
            if (Bubble.Open) Bubble.Close();
            _arrived |= place == "room";
            return;
        }
        Phone.Visible = place != "" || (onTour && Phone.Visible);

        _still += dt;
        Phone.Asleep = _still > SleepMinutes * 60;
        if (Box.Active) { _ringingFor = ""; Phone.Ringing = false; return; }

        // sat down at the desk for the first time since the app started
        if (!_arrived && place == "room")
        {
            _arrived = true;
            if (SpeaksFirst)
            {
                if (Memory.Visited) Greet(); else FirstVisit();
                return;
            }
        }
        Ring(place);
        if (!SpeaksFirst) return;
        if (_still > IdleMinutes * 60 && place != "")
        {
            _still = 0;
            Bubble.Close();
            Say(LoriaScript.Idle[0]);
        }
        Write(place, dt);
    }

    /// <summary>Any key or mouse movement: you are here.</summary>
    public override void _Input(InputEvent ev)
    {
        _still = 0;
        if (ev is InputEventKey { Pressed: true }) _sinceKey = 0;
    }

    /// <summary>The "Call Loria" key (it has none until you pick one).</summary>
    public override void _UnhandledInput(InputEvent ev)
    {
        if (!Shortcuts.Hit(ev, "loria.call")) return;
        GetViewport().SetInputAsHandled();
        Call();
    }

    /// <summary>The phone rings the first time a menu is open (not in the room: the tour did that).</summary>
    private void Ring(string place)
    {
        if (SpeaksFirst && _placeTime > 0.8f && place is not ("" or "room" or "logbookfinished") && !Memory.Seen.Contains(place))
        {
            Memory.Seen.Add(place);
            Memory.Save();
            _ringingFor = place;
        }
        if (_ringingFor != "" && (_ringingFor != place || _placeTime > RingSeconds)) _ringingFor = "";
        Phone.Ringing = _ringingFor != "";
    }

    // ------------------------------------------------------------ the first visit

    public void FirstVisit()
    {
        void Finish() { Memory.Visited = true; Memory.Save(); }
        void Skip() { Finish(); EndTour(); }
        void Named(string name) { Memory.Name = name; Memory.Save(); }
        Box.Play(LoriaScript.Hello(DateTime.Now.Hour), null, Skip, beenHere =>
        {
            if (beenHere) Box.Play(LoriaScript.KnowsYou, Finish, null, null, Named);
            else Box.Play(LoriaScript.AskName, () => Tour(LoriaScript.Welcome, Finish), null, null, Named);
        });
    }

    /// <summary>The tour of the room, after some first words (or none).</summary>
    private void Tour(Step[] before, Action then = null)
    {
        var steps = before.Concat(LoriaScript.Tour).Concat(LoriaScript.TourEnd);
        if (Shelf.Library.Instance.IsEmpty) steps = steps.Concat(LoriaScript.FirstMission);
        Teach(_main, steps.ToArray(), () => { then?.Invoke(); EndTour(); });
    }

    private void EndTour()
    {
        if (_main.Facing != Main.Spot.Desk && _main.Idle) _main.TurnTo(Main.Spot.Desk);
    }

    // ------------------------------------------------------------ the phone

    /// <summary>The phone was clicked: offer the tutorial of this menu.</summary>
    public void Call()
    {
        string place = _place;
        if (place == "" || Box.Active || !Prefs.Now.Access.Loria) return;
        Bubble.Close();
        Box.Play(LoriaScript.Offer, null, null, yes =>
        {
            if (yes) Explain(place);
            else Box.Play(LoriaScript.NoThanks, null);
        });
    }

    /// <summary>Plays the tutorial of a menu.</summary>
    public void Explain(string place)
    {
        if (place == "room") { Tour(Array.Empty<Step>()); return; }
        Step[] steps = LoriaScript.TutorialOf(place);
        if (steps != null && _main.LoriaHelp is { } menu) Teach(menu, steps);
    }

    /// <summary>Plays steps that point at things in a menu. Steps the menu cannot show
    /// now (no logbook to hover, no pin to zoom) are left out.</summary>
    private void Teach(IHelp menu, Step[] steps, Action then = null)
    {
        steps = steps.Where(s => (s.Only == "" || menu.HelpHas(s.Only)) && (s.Prepare == "" || menu.HelpHas(s.Prepare))).ToArray();
        void Over() { _helping = null; menu.HelpEnd(); then?.Invoke(); }
        _helping = menu;
        Box.Play(steps, Over, steps.Length > 1 ? Over : null);
    }

    private bool CanShow(Step s) => _helping == null || _helping.HelpPrepare(s.Facing is { } spot ? $"facing.{spot}" : s.Prepare);

    private void LightsFor(string key, List<Rect2> lights)
    {
        if (key == "phone") lights.Add(new Rect2(Phone.Position, Phone.Size).Grow(3 * Box.U));
        else if (key != "") _helping?.HelpLights(key, lights);
    }

    // ------------------------------------------------------------ random lines

    private void Say((Mood, string)[] line) => Box.Play(new[] { new Step(Side.Right, "", line) }, null);

    public void Greet()
    {
        int i;
        do i = _random.Next(LoriaScript.Greetings.Length); while (i == Memory.LastGreeting);
        Memory.LastGreeting = i;
        Memory.Save();
        Say(LoriaScript.Greetings[i]);
    }

    /// <summary>Counts the time spent really writing: a message after 3 minutes of it, then every 6 to 10.</summary>
    private void Write(string place, float dt)
    {
        _sinceKey += dt;
        _quiet += dt;
        if (place != "logbook" || _sinceKey > 5) return;
        _writing += dt;
        if ((_wrote += dt) > LongMinutes * 60) Moment("long");
        if (_writing < _nextMessage || Bubble.Open) return;
        _writing = 0;
        _nextMessage = _random.Next(360, 600);
        Message();
    }

    private const float LongMinutes = 45, QuietSeconds = 40;
    private readonly HashSet<string> _told = new();      // every moment is said once per start
    private float _quiet = QuietSeconds, _wrote;

    /// <summary>She may speak again right away (for the developer drives).</summary>
    public void Calm() => _quiet = QuietSeconds;

    /// <summary>Something happened in the logbook (LoriaScript.Moments): she says the line that goes with it.</summary>
    public void Moment(string what)
    {
        if (!SpeaksFirst || _main.LoriaPlace != "logbook" || Box.Active || Bubble.Open || _quiet < QuietSeconds || !Prefs.Now.Access.Loria) return;
        if (!LoriaScript.Moments.TryGetValue(what, out int line) || _told.Contains(what) || (what == "problem" && !MoreProblems())) return;
        _told.Add(what);
        _quiet = 0;
        Bubble.Say(LoriaScript.Writing[line]);
    }

    /// <summary>One of the writing lines that fit any time, in the small bubble; all of them pass before one repeats.</summary>
    public void Message(int index = -1)
    {
        if (_messages.Count == 0) _messages = Enumerable.Range(0, LoriaScript.Writing.Length).Except(LoriaScript.Moments.Values).OrderBy(_ => _random.Next()).ToList();
        int i = index >= 0 ? index : _messages[0];
        _messages.Remove(i);

        Bubble.Say(LoriaScript.Writing[i]);
    }

    /// <summary>Is "problem" really written more times than "solution" in this logbook?</summary>
    private bool MoreProblems()
    {
        int n = 0;
        foreach (string text in _main.LoriaTexts())
            n += Regex.Matches(text, @"\bproblem", RegexOptions.IgnoreCase).Count - Regex.Matches(text, @"\bsolution", RegexOptions.IgnoreCase).Count;
        return n > 0;
    }
}
