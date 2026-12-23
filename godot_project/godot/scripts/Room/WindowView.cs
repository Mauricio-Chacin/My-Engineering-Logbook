using System;
using Godot;

namespace MyEngineeringLogbook.Room;

/// <summary>The four landscapes of the window, in the order of the day.</summary>
public enum DayPart { Morning, Noon, Afternoon, Night }

/// <summary>
/// The landscape behind the window follows the computer's clock: morning,
/// noon, afternoon or night. The hour is checked twice a minute and, when the
/// part of the day changes while the app is open, the new picture fades in.
/// Pictures: assets/textures/window_*.png (tools/gen_textures.py draws them).
/// </summary>
public partial class WindowView : Node
{
    private const float FadeSeconds = 4f;
    private const double CheckEverySeconds = 30;

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/window_view.gdshader") };
    private Tween _fade;

    public DayPart Part { get; private set; }

    /// <summary>Which picture goes with an hour (0 to 23).</summary>
    public static DayPart PartOf(int hour) => hour switch
    {
        >= 6 and < 11 => DayPart.Morning,
        >= 11 and < 15 => DayPart.Noon,
        >= 15 and < 19 => DayPart.Afternoon,
        _ => DayPart.Night,
    };

    /// <summary>"view" is the flat card behind the window frame (Room/Window/View).</summary>
    public WindowView(MeshInstance3D view)
    {
        Name = "WindowView";
        view.MaterialOverride = _material;
        Part = PartOf(DateTime.Now.Hour);
        _material.SetShaderParameter("view_now", TextureOf(Part));
    }

    public override void _Ready()
    {
        var clock = new Timer { WaitTime = CheckEverySeconds, Autostart = true };
        clock.Timeout += () => Show(PartOf(DateTime.Now.Hour));
        AddChild(clock);
    }

    /// <summary>Fades to another part of the day (does nothing if it is already shown).</summary>
    public void Show(DayPart part, float seconds = FadeSeconds)
    {
        if (part == Part) return;
        _fade?.Kill();
        _material.SetShaderParameter("view_now", TextureOf(Part));
        _material.SetShaderParameter("view_next", TextureOf(part));
        Part = part;
        _fade = CreateTween();
        _fade.TweenMethod(Callable.From<float>(k => _material.SetShaderParameter("fade", k)), 0f, 1f, seconds);
    }

    private static Texture2D TextureOf(DayPart part)
        => GD.Load<Texture2D>($"res://assets/textures/window_{part.ToString().ToLowerInvariant()}.png");
}
