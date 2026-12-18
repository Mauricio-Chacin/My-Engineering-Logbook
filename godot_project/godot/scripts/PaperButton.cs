using Godot;

namespace MyEngineeringLogbook;

/// <summary>
/// A floating paper menu button (Settings / Log / Custom).
/// It bobs gently, grows a little when the mouse is over it and emits
/// <see cref="Pressed"/> when clicked.
///
/// Scene layout (scenes/paper_button.tscn):
///   PaperButton (Node3D, this script)
///   └─ Body (Node3D)          ← we animate this, not the root
///      ├─ Paper (Sprite3D)    ← the SVG paper + sketch
///      ├─ Title (Label3D)     ← the word, in Abril Fatface
///      └─ Hitbox (Area3D)     ← receives the mouse
/// </summary>
public partial class PaperButton : Node3D
{
    // [Signal] declares an event other nodes can connect to. Godot generates
    // "EmitSignal(SignalName.Pressed, ...)" for us. Think of it as a callback list.
    [Signal] public delegate void PressedEventHandler(string id);

    // [Export] makes a field editable in the Godot inspector.
    [Export] public string Id = "log";
    [Export] public string Title = "Log";
    [Export] public Texture2D PaperTexture;
    [Export] public float BobHeight = 0.012f;   // meters
    [Export] public float BobSpeed = 1.6f;      // radians per second

    private Node3D _body;
    private float _time;
    private Tween _hoverTween;

    public override void _Ready()
    {
        _body = GetNode<Node3D>("Body");
        GetNode<Label3D>("Body/Title").Text = Title;
        if (PaperTexture != null)
            GetNode<Sprite3D>("Body/Paper").Texture = PaperTexture;

        // Each button starts at a different point of the bob, so they don't
        // move in lockstep. GD.Randf() returns 0..1.
        _time = GD.Randf() * Mathf.Tau;

        var hitbox = GetNode<Area3D>("Body/Hitbox");
        hitbox.MouseEntered += () => SetHover(true);
        hitbox.MouseExited += () => SetHover(false);
        hitbox.InputEvent += OnHitboxInput;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta * BobSpeed;
        // Float up and down and sway a tiny bit, like paper on a breeze.
        _body.Position = new Vector3(0, Mathf.Sin(_time) * BobHeight, 0);
        _body.Rotation = new Vector3(0, 0, Mathf.Sin(_time * 0.7f) * 0.03f);
    }

    /// <summary>Pop the button in (used when the desk view is reached).</summary>
    public void Appear(float delay)
    {
        Scale = Vector3.One * 0.01f;
        Visible = true;
        GetNode<Area3D>("Body/Hitbox").InputRayPickable = true;
        Tween t = CreateTween();
        t.TweenProperty(this, "scale", Vector3.One, 0.45f)
         .SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    /// <summary>Shrink the button away and stop it from catching clicks.</summary>
    public void Disappear()
    {
        GetNode<Area3D>("Body/Hitbox").InputRayPickable = false;
        Tween t = CreateTween();
        t.TweenProperty(this, "scale", Vector3.One * 0.01f, 0.2f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(Hide));
    }

    private void SetHover(bool on)
    {
        _hoverTween?.Kill();                    // stop a running hover animation
        _hoverTween = CreateTween();
        _hoverTween.TweenProperty(this, "scale", Vector3.One * (on ? 1.12f : 1f), 0.15f);
    }

    private void OnHitboxInput(Node camera, InputEvent ev, Vector3 pos, Vector3 normal, long shapeIdx)
    {
        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            GD.Print($"Paper button pressed: {Id}");
            EmitSignal(SignalName.Pressed, Id);
        }
    }
}
