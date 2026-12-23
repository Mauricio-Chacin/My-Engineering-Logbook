using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MyEngineeringLogbook.Settings;

/// <summary>
/// Puts the Graphics settings to work: the window, the resolution, the frame
/// rate... Main adds one of these at the start; it listens to Prefs.Changed.
/// </summary>
public partial class Picture : Node
{
    private const int RestingFps = 10;               // while another app is in front

    private static readonly Vector2I[] Sizes = { new(3840, 2160), new(2560, 1440), new(1920, 1080), new(1600, 900), new(1280, 720) };

    private Label _badge;
    private Vector2 _badgeWindow;
    private bool _away;
    private (ScreenMode, string) _applied = (ScreenMode.Window, "auto");       // how the app starts (project.godot)

    private static GraphicsPrefs G => Prefs.Now.Graphics;
    public static Vector2I Screen => DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen());

    /// <summary>"auto" and the sizes that fit this screen.</summary>
    public static IEnumerable<string> Resolutions()
    {
        yield return "auto";
        foreach (Vector2I s in Sizes)
            if ((s.X <= Screen.X && s.Y <= Screen.Y) || G.Resolution == Text(s)) yield return Text(s);
    }

    private static string Text(Vector2I s) => $"{s.X}x{s.Y}";

    /// <summary>The number of pixels of a resolution ("auto" = the screen).</summary>
    public static Vector2I SizeOf(string resolution)
    {
        string[] wh = resolution.Split('x');
        return wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h) && w > 0 && h > 0 ? new Vector2I(w, h) : Screen;
    }

    public override void _Ready()
    {
        var layer = new CanvasLayer { Layer = 95 };
        AddChild(layer);
        _badge = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        var box = new StyleBoxFlat { BgColor = new Color("3A5849"), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 2, ContentMarginBottom = 4 };
        box.SetCornerRadiusAll(6);
        _badge.AddThemeStyleboxOverride("normal", box);
        _badge.AddThemeFontOverride("font", Achievements.AchArt.JostBold);
        layer.AddChild(_badge);
        Apply();
        Prefs.Changed += Apply;
    }

    public override void _ExitTree() => Prefs.Changed -= Apply;

    public void Apply()
    {
        SetSpeed();
        DisplayServer.WindowSetVsyncMode(G.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        GetViewport().Msaa3D = Smooth(G.SmoothEdges);
        _badge.Visible = G.ShowFps;
        _badgeWindow = Vector2.Zero;                 // the letters may have another size
        if (_applied == (G.Mode, G.Resolution)) return;      // only move the window when its settings changed
        _applied = (G.Mode, G.Resolution);
        SetWindow();
    }

    public static Viewport.Msaa Smooth(int samples) => samples switch { 4 => Viewport.Msaa.Msaa4X, 2 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Disabled };

    /// <summary>How much smaller the room is drawn than the screen (full screen only).
    /// Letters and menus are always drawn with all the pixels.</summary>
    public static float RoomScale => G.Mode == ScreenMode.Window ? 1 : Mathf.Clamp((float)SizeOf(G.Resolution).Y / Screen.Y, 0.25f, 1);

    private void SetWindow()
    {
        GetViewport().Scaling3DScale = RoomScale;
        if (G.Mode != ScreenMode.Window)
        {
            DisplayServer.WindowSetMode(G.Mode == ScreenMode.Full ? DisplayServer.WindowMode.ExclusiveFullscreen : DisplayServer.WindowMode.Fullscreen);
            return;
        }
        if (G.Resolution == "auto") { DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized); return; }
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        Rect2I free = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        Vector2I frame = DisplayServer.WindowGetSizeWithDecorations() - DisplayServer.WindowGetSize();       // title bar and borders
        Vector2I size = SizeOf(G.Resolution).Min(free.Size - frame);
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(free.Position + (free.Size - size - frame) / 2 + new Vector2I(frame.X / 2, frame.Y));
    }

    /// <summary>
    /// The frame rate. With V-Sync the screen sets the rhythm, so a limit of 60 on a 60 Hz
    /// screen would be a second clock: the two never agree exactly, frames miss their turn and
    /// 60 becomes 45. So the limit is only used when it is really slower than the screen.
    /// </summary>
    private void SetSpeed()
    {
        float screen = DisplayServer.ScreenGetRefreshRate(DisplayServer.WindowGetCurrentScreen());      // -1 = unknown
        bool screenSetsIt = G.VSync && !_ignoresVSync && screen > 0 && screen < G.Fps * 1.8f;
        Engine.MaxFps = _away && G.Rest ? RestingFps : screenSetsIt ? 0 : G.Fps;
    }
    private bool _ignoresVSync;                      // some graphics drivers have V-Sync forced off
    private double _sinceCheck;

    /// <summary>Once a second: the window may be on another screen now, and a driver
    /// that ignores V-Sync must not run at hundreds of frames.</summary>
    private void CheckSpeed(double delta)
    {
        if ((_sinceCheck += delta) < 1) return;
        _sinceCheck = 0;
        float screen = DisplayServer.ScreenGetRefreshRate(DisplayServer.WindowGetCurrentScreen());
        if (Engine.MaxFps == 0 && screen > 0 && Engine.GetFramesPerSecond() > screen * 1.3f) _ignoresVSync = true;
        SetSpeed();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationApplicationFocusOut && what != NotificationApplicationFocusIn) return;
        _away = what == NotificationApplicationFocusOut;
        SetSpeed();
    }

    public override void _Process(double delta)
    {
        CheckSpeed(delta);
        if (!_badge.Visible) return;
        Vector2 window = _badge.GetViewportRect().Size;
        float u = Letters.Unit(window);
        string text = $"{Engine.GetFramesPerSecond():0} FPS";
        if (_badge.Text == text && _badgeWindow == window) return;
        _badge.Text = text;
        _badgeWindow = window;
        _badge.AddThemeFontSizeOverride("font_size", (int)(Prefs.Now.Access.TextSize * u));
        _badge.Size = Vector2.Zero;
        _badge.Position = new Vector2(12 * u, 10 * u);
    }
}
