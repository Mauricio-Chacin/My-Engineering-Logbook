using Godot;
using MyEngineeringLogbook.Customize;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// Puts the Accessibility settings to work in the whole app: the color modes
/// and the high contrast (<see cref="ComfortLayer"/>), less movement, the letters and the big mouse pointer.
/// The voice is in <see cref="Speaker"/>. Main adds one of these at the start.
/// </summary>
public partial class Comfort : Node
{
    private static AccessPrefs A => Prefs.Now.Access;

    private double _sinceRefit = 1;
    private bool _refit;

    public override void _Ready()
    {
        ProcessPriority = 100;                       // after the menus have started their movements
        AddChild(new ComfortLayer());
        Apply();
        Prefs.Changed += Apply;
    }

    public override void _ExitTree() => Prefs.Changed -= Apply;

    private void Apply()
    {
        Cursors.SetBig(A.BigPointer);
        _refit = true;                               // once more even when switched off: puts the letters back
        _sinceRefit = 1;
    }

    public override void _Process(double delta)
    {
        if (A.Still) JumpToTheEnd();
        _sinceRefit += delta;
        if (_sinceRefit < 0.2 || !(_refit || Letters.Changed)) return;
        _sinceRefit = 0;
        _refit = false;
        Letters.Refit(GetParent());
    }

    /// <summary>Less movement: every animation of the app is a Tween, so all of
    /// them can be made very short here. The ones that repeat forever stand still.</summary>
    private void JumpToTheEnd()
    {
        foreach (Tween t in GetTree().GetProcessedTweens())
            if (t.GetLoopsLeft() < 0) t.Pause(); else t.SetSpeedScale(60);
    }
}

/// <summary>
/// The color modes and the high contrast: one small shader over a whole window,
/// only drawn when they are on. The main window has one, and so does every
/// popup with a color wheel (<see cref="ColorWords"/>).
/// </summary>
public partial class ComfortLayer : CanvasLayer
{
    private static AccessPrefs A => Prefs.Now.Access;
    private readonly ShaderMaterial _colors = new() { Shader = GD.Load<Shader>("res://shaders/comfort.gdshader") };

    public override void _Ready()
    {
        Layer = 100;
        var rect = new ColorRect { Material = _colors, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(rect);
        Apply();
        Prefs.Changed += Apply;
    }

    public override void _ExitTree() => Prefs.Changed -= Apply;

    private void Apply()
    {
        Visible = A.Colors != ColorHelp.Off || A.Contrast;
        _colors.SetShaderParameter("shift", Matrix(A.Colors));
        _colors.SetShaderParameter("contrast", A.Contrast ? 1f : 0f);
    }

    // ------------------------------------------------------------ colors

    // How a color looks to somebody with each kind of color blindness (Machado
    // and others, 2009), and where to move what they can't see. All of it
    // becomes one 3 x 3 matrix for the shader.
    private static readonly float[,] SeesRed = { { .152286f, 1.052583f, -.204868f }, { .114503f, .786281f, .099216f }, { -.003882f, -.048116f, 1.051998f } };
    private static readonly float[,] SeesGreen = { { .367322f, .860646f, -.227968f }, { .280085f, .672501f, .047413f }, { -.011820f, .042940f, .968881f } };
    private static readonly float[,] SeesBlue = { { 1.255528f, -.076749f, -.178779f }, { -.078411f, .930809f, .147602f }, { .004733f, .691367f, .303900f } };
    private static readonly float[,] FixRed = { { 0, 0, 0 }, { .7f, 1, 0 }, { .7f, 0, 1 } };
    private static readonly float[,] FixGreen = { { 1, .7f, 0 }, { 0, 0, 0 }, { 0, .7f, 1 } };
    private static readonly float[,] FixBlue = { { 1, 0, .7f }, { 0, 1, .7f }, { 0, 0, 0 } };

    /// <summary>color + fix * (color - what they see), as one matrix.</summary>
    private static Basis Matrix(ColorHelp mode)
    {
        if (mode == ColorHelp.Off) return Basis.Identity;
        var (sees, fix) = mode switch { ColorHelp.Red => (SeesRed, FixRed), ColorHelp.Green => (SeesGreen, FixGreen), _ => (SeesBlue, FixBlue) };
        var m = Basis.Identity;
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                float sum = row == col ? 1 : 0;
                for (int k = 0; k < 3; k++) sum += fix[row, k] * ((k == col ? 1 : 0) - sees[k, col]);
                m[col, row] = sum;
            }
        return m;
    }
}
