using System;
using Godot;

namespace MyEngineeringLogbook.Customize;

/// <summary>
/// Mouse pointers, drawn from Mauricio's SVG icons (design/customize/icons):
///   - Brush: the paintbrush, made a bit skinnier, its tip in the chosen color;
///   - Hand: the crafts glove for the Sticker menu;
///   - Triangle: a simple triangular pointer (Log screen and Sticker menu);
///   - Eraser: shown while the Paint menu's eraser is picked.
/// They are real (hardware) cursors, so they also work over popups and buttons.
/// The SVG text is kept inside this file so it is always part of the build.
/// </summary>
public static class Cursors
{
    // The brush lies diagonally; it is squeezed across its length (0.55) so it
    // looks skinny. Axis angle: atan2(53, 71) = 36.7 degrees.
    private const float Skinny = 0.55f, AxisDeg = 36.7f;
    private static readonly Vector2 BrushCenter = new(37f, 27.5f);
    private static readonly Vector2 BrushTip = new(3.0f, 53.4f);      // the hotspot, before squeezing

    private const string BrushSvg = @"<svg width=""74"" height=""55"" viewBox=""0 0 74 55"" fill=""none"" xmlns=""http://www.w3.org/2000/svg"">
<g transform=""translate(37 27.5) rotate(-36.7) scale(1 0.55) rotate(36.7) translate(-37 -27.5)"">
<path id=""handle"" d=""M20.6093 27.4083C39.2193 11.2801 49.8527 5.7834 69.1093 0.908284C73.3971 -0.178588 73.9895 0.768013 71.6093 5.40828C61.9113 18.9776 55.9902 26.4885 30.6093 36.9083C30.0275 31.6474 27.9193 29.5294 20.6093 27.4083Z"" fill=""#C9943E""/>
<path id=""ferrule"" d=""M20.6093 27.4083C16.5015 28.9411 15.1396 30.0493 14.1093 32.4082C22.2117 35.6892 24.2966 37.6595 23.6093 41.4082C28.9302 40.6623 29.9952 39.496 30.6093 36.9083C30.0275 31.6474 27.9193 29.5294 20.6093 27.4083Z"" fill=""#716D6D""/>
<path id=""bristles"" d=""M14.1093 32.4082C5.59775 34.589 3.41038 36.8146 1.10928 41.4082C3.78108 40.7647 4.81587 41.0694 6.10913 42.4082L8.10913 44.9082C9.20171 43.9919 9.91979 43.5961 12.1091 43.9082C14.2654 45.9547 14.7248 47.1463 13.1093 49.4082C20.4517 48.9949 22.2746 46.8442 23.6093 41.4082C24.2966 37.6595 22.2117 35.6892 14.1093 32.4082Z"" fill=""#3B290D""/>
<path id=""tip"" d=""M1.10928 41.4082C-1.19197 46.0018 3.7813 50.5846 3.60928 53.9082C7.60928 53.9082 10.5501 48.4614 13.1093 49.4082C14.7248 47.1463 14.2654 45.9547 12.1091 43.9082C9.91979 43.5961 9.20171 43.9919 8.10913 44.9082L6.10913 42.4082C4.81587 41.0694 3.78108 40.7647 1.10928 41.4082Z"" fill=""{TIP}""/>
<path id=""ink"" d=""M20.6093 27.4083C39.2193 11.2801 49.8527 5.7834 69.1093 0.908284C73.3971 -0.178588 73.9895 0.768013 71.6093 5.40828C61.9113 18.9776 55.9902 26.4885 30.6093 36.9083M20.6093 27.4083C27.9193 29.5294 30.0275 31.6474 30.6093 36.9083M20.6093 27.4083C16.5015 28.9411 15.1396 30.0493 14.1093 32.4082M30.6093 36.9083C29.9952 39.496 28.9302 40.6623 23.6093 41.4082M23.6093 41.4082C24.2966 37.6595 22.2117 35.6892 14.1093 32.4082M1.10928 41.4082C-1.19197 46.0018 3.7813 50.5846 3.60928 53.9082C7.60928 53.9082 10.5501 48.4614 13.1093 49.4082C20.4517 48.9949 22.2746 46.8442 23.6093 41.4082M14.1093 32.4082C5.59775 34.589 3.41038 36.8146 1.10928 41.4082M13.1093 49.4082C14.7248 47.1463 14.2654 45.9547 12.1091 43.9082C9.91979 43.5961 9.20171 43.9919 8.10913 44.9082L6.10913 42.4082C4.81587 41.0694 3.78108 40.7647 1.10928 41.4082M46.1091 11.9082C47.3091 11.5082 58.2758 6.4082 63.6091 3.9082M39.1091 32.4082L54.6091 21.4082M57.1091 8.9082L63.6091 5.40828M60.6091 8.9082L64.1091 6.9082"" stroke=""#29282A"" stroke-width=""1.4"" stroke-linecap=""round"" stroke-linejoin=""round""/>
</g></svg>";

    private const string HandSvg = @"<svg width=""39"" height=""59"" viewBox=""0 0 39 59"" fill=""none"" xmlns=""http://www.w3.org/2000/svg"">
<path d=""M38.3994 55.6958C22.3994 48.6957 10.8491 50.9234 2.89945 58.1958C3.74555 57.1772 8.82758 44.306 10.3995 39.1957L9.39945 35.1957C6.23279 30.6957 0.924414 22.9958 0.524414 22.1958C1.13508 19.1913 1.98204 18.3342 4.02441 17.6958L10.3995 26.1957L11.3995 10.6957C12.7115 7.24788 13.8023 6.50322 15.8995 5.69572L16.8995 22.1957L18.8995 2.19572C21.4593 0.00214851 22.7585 0.0475343 24.8995 1.69572V21.6957L28.3995 5.69572C30.8055 4.85926 31.688 5.50017 32.3995 8.69572L31.3995 22.1957L34.8994 16.1957C37.5595 14.1931 38.1464 14.6942 36.8994 19.6957L31.3995 37.6957C29.8995 48.6957 38.3994 54.0957 38.3994 55.6958Z"" fill=""#D8F3F2"" stroke=""#29282A"" stroke-width=""1.2"" stroke-linecap=""round"" stroke-linejoin=""round""/>
</svg>";

    private const string TriangleSvg = @"<svg width=""26"" height=""30"" viewBox=""0 0 26 30"" xmlns=""http://www.w3.org/2000/svg"">
<path d=""M2.5 2.5 L23 15 L13.5 17 L8.5 27 Z"" fill=""#F5EAD4"" stroke=""#29282A"" stroke-width=""2.2"" stroke-linejoin=""round""/>
</svg>";

    // Eraser: a rubber block with a blue paper sleeve, tilted; it rubs with its left end.
    private const string EraserSvg = @"<svg width=""40"" height=""40"" viewBox=""0 0 40 40"" xmlns=""http://www.w3.org/2000/svg"">
<g transform=""rotate(-40 20 20)"">
<rect x=""6"" y=""14"" width=""12"" height=""12"" rx=""2"" fill=""#F2B8B0"" stroke=""#29282A"" stroke-width=""1.6""/>
<rect x=""16"" y=""13"" width=""20"" height=""14"" rx=""1.5"" fill=""#3C89A4"" stroke=""#29282A"" stroke-width=""1.6""/>
<path d=""M21 17 L31 17 M21 20 L29 20"" stroke=""#F5EAD4"" stroke-width=""1.4"" stroke-linecap=""round""/>
</g></svg>";

    private static Color _brushColor = new(-1, 0, 0);
    private static ImageTexture _brush, _hand, _triangle, _eraser;

    /// <summary>Eraser pointer (its rubbing end is the hotspot).</summary>
    public static void Eraser()
    {
        _now = Eraser;
        _eraser ??= Make(EraserSvg, 1.1f * Grow);
        SetAll(_eraser, new Vector2(9.3f, 29f) * 1.1f * Grow);
    }

    private static ImageTexture Make(string svg, float scale)
    {
        var img = new Image();
        img.LoadSvgFromString(svg, scale);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Paintbrush pointer with its tip in a color.</summary>
    public static void Brush(Color tip, float scale = 1f)
    {
        float asked = scale;
        _now = () => Brush(tip, asked);
        scale *= Grow;
        if (_brush == null || tip != _brushColor)
        {
            _brushColor = tip;
            _brush = Make(BrushSvg.Replace("{TIP}", "#" + tip.ToHtml(false)), scale);
        }
        // Where the tip ends up after the squeeze (same maths as the SVG transform).
        Vector2 p = (BrushTip - BrushCenter).Rotated(Mathf.DegToRad(AxisDeg));
        p = new Vector2(p.X, p.Y * Skinny).Rotated(-Mathf.DegToRad(AxisDeg)) + BrushCenter;
        SetAll(_brush, p * scale);
    }

    /// <summary>Glove pointer (index finger tip is the hotspot).</summary>
    public static void Hand(float scale = 0.9f)
    {
        float asked = scale;
        _now = () => Hand(asked);
        scale *= Grow;
        _hand ??= Make(HandSvg, scale);
        SetAll(_hand, new Vector2(21.5f, 1f) * scale);
    }

    /// <summary>Triangular pointer (used by the Log screen).</summary>
    public static void Triangle()
    {
        _now = Triangle;
        if (_big) { _bigPointer ??= Make(BigSvg, 1f); SetAll(_bigPointer, new Vector2(6, 4)); return; }
        _triangle ??= Make(TriangleSvg, 1f);
        SetAll(_triangle, new Vector2(2.5f, 2.5f));
    }

    // The big yellow pointer of the Accessibility settings.
    private const string BigSvg = @"<svg width=""64"" height=""72"" viewBox=""0 0 32 36"" xmlns=""http://www.w3.org/2000/svg"">
<path d=""M3 2v26l7-6 5 11 6-3-5-10h9z"" fill=""#F4E27A"" stroke=""#29282A"" stroke-width=""3"" stroke-linejoin=""round""/>
</svg>";
    private static ImageTexture _bigPointer;
    private static bool _big;
    private static float Grow => _big ? 1.8f : 1f;
    private static Action _now = Reset;                       // the pointer in use, to show it again when the size changes

    /// <summary>Big mouse pointer on or off (Accessibility settings).</summary>
    public static void SetBig(bool big)
    {
        if (_big == big) return;
        _big = big;
        _brush = _hand = _triangle = _eraser = null;          // drawn again at the new size
        _now();
    }

    /// <summary>Back to the normal pointers: the ones of the system, or the big one.</summary>
    public static void Reset()
    {
        _now = Reset;
        if (_big) { _bigPointer ??= Make(BigSvg, 1f); SetAll(_bigPointer, new Vector2(6, 4)); return; }
        foreach (Input.CursorShape shape in Shapes) Input.SetCustomMouseCursor(null, shape);
    }

    private static readonly Input.CursorShape[] Shapes = { Input.CursorShape.Arrow, Input.CursorShape.PointingHand, Input.CursorShape.Drag, Input.CursorShape.Move };

    private static void SetAll(Texture2D tex, Vector2 hotspot)
    {
        foreach (Input.CursorShape shape in Shapes) Input.SetCustomMouseCursor(tex, shape, hotspot);
    }
}
