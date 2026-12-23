using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Loria;

/// <summary>
/// Draws Loria, alive. Mauricio's sprites were cut into their own parts (head,
/// pupils, glasses, bangs, leaf, arms...), all packed in one picture
/// (assets/loria/loria_parts.png); loria_rig.json says which parts each mood
/// uses, in drawing order. Every frame the parts are drawn at their original
/// place, moved a little by <see cref="LoriaPose"/>. Nothing is redrawn.
///
/// Set <see cref="Mood"/> and <see cref="Talking"/>; <see cref="View"/> is the
/// part of the drawing that fills this control's width.
/// </summary>
public partial class LoriaSprite : Control
{
    /// <summary>Views used in the app: the whole figure with room for the arms, and a portrait.</summary>
    public static readonly Rect2 Full = new(-34, -14, 300, 251), Portrait = new(-28, -8, 203, 199), Face = new(-6, 2, 158, 203);

    public Rect2 View = Full;
    public bool Talking;
    public Mood Mood
    {
        get => _mood;
        set { if (_mood == value) return; _mood = value; Restart(); }
    }
    private Mood _mood = Mood.Normal;
    private float _time;

    private enum Part
    {
        HairBack, Head, PupilL, PupilR, LidL, LidR, ClosedL, ClosedR, Glasses, Bangs, Nose, Mouth, Tongue, Talk,
        BrowL, BrowR, Bags, Neck, Body, Flower, Leaf, Stem, ArmL, ArmR, HandL, HandR,
    }
    private record struct Piece(Part Part, Rect2 Source, Rect2 Place);

    // Shared by every Loria on screen: loaded once.
    private static Texture2D _sheet;
    private static readonly Dictionary<Mood, Piece[]> Moods = new();

    /// <summary>Middle of the mouth of each mood (where it opens to talk).</summary>
    private static Vector2 MouthOf(Mood m) => m switch
    {
        Mood.Sad or Mood.Confused => new(91, 154),
        Mood.Triggered => new(73, 153),
        Mood.Mad => new(80, 149),
        Mood.TiredCoffee or Mood.Surprised => new(74, 153.5f),
        Mood.Silly => new(74, 150),
        Mood.HappyCoffee or Mood.Bye or Mood.Cinema => new(74, 155),
        Mood.Rockstar => new(61, 155),
        _ => new(73.8f, 150),
    };

    private static void Load()
    {
        if (_sheet != null) return;
        _sheet = GD.Load<Texture2D>("res://assets/loria/loria_parts.png");
        var data = GD.Load<Json>("res://assets/loria/loria_rig.json").Data.AsGodotDictionary();
        float scale = data["scale"].AsSingle();
        var pictures = data["pictures"].AsGodotArray();
        foreach (var (name, list) in data["emotions"].AsGodotDictionary())
        {
            var pieces = new List<Piece>();
            foreach (Variant v in list.AsGodotArray())
            {
                var pair = v.AsGodotArray();
                float[] r = pictures[pair[1].AsInt32()].AsFloat32Array();     // x, y, w, h in the sheet; x, y in the drawing
                var size = new Vector2(r[2], r[3]);
                pieces.Add(new Piece(Enum.Parse<Part>(pair[0].AsString(), true), new Rect2(new Vector2(r[0], r[1]), size), new Rect2(new Vector2(r[4], r[5]), size / scale)));
            }
            Moods[Enum.Parse<Mood>(name.AsString(), true)] = pieces.ToArray();
        }
    }

    public override void _Ready()
    {
        Load();
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>Starts the movement of the mood from its beginning.</summary>
    public void Restart() => _time = 0;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (Prefs.Now.Access.Still && !Talking) _time = 0.5f;          // less movement: Loria keeps the pose
        else _time += (float)delta;
        QueueRedraw();
    }

    private static Transform2D Move(float x, float y) => new(0, new Vector2(x, y));
    private static Transform2D Turn(float degrees, float cx, float cy) => Move(cx, cy) * new Transform2D(Mathf.DegToRad(degrees), Vector2.Zero) * Move(-cx, -cy);
    private static Transform2D Stretch(Vector2 c, float sx, float sy, float degrees = 0)
        => Move(c.X, c.Y) * new Transform2D(Mathf.DegToRad(degrees), Vector2.Zero) * new Transform2D(new Vector2(sx, 0), new Vector2(0, sy), Vector2.Zero) * Move(-c.X, -c.Y);

    public override void _Draw()
    {
        if (!Moods.TryGetValue(_mood, out Piece[] pieces)) return;
        LoriaPose p = LoriaPose.At(_mood, _time);
        float open = 0;                                      // how open the mouth is while talking
        if (Talking)
        {
            float q = Mathf.Floor(_time * 13) / 13;
            open = 0.12f + 0.88f * Mathf.Abs(Mathf.Sin(q * 9.1f) * Mathf.Sin(q * 5.3f + 1));
        }
        bool wide = Talking && open > 0.24f;                 // the talking mouth replaces the drawn one
        bool shut = p.Blink > 0.75f;
        float k = Size.X / View.Size.X;
        Transform2D view = new(new Vector2(k, 0), new Vector2(0, k), -View.Position * k);
        Transform2D head = Move(p.HeadX, p.HeadY) * Turn(p.HeadTurn, 72, 178);
        Transform2D hair = Move(p.HeadX * 0.9f, p.HeadY * 0.95f) * Turn(p.HeadTurn * 0.86f, 72, 178);
        Transform2D body = Move(0, -237 * p.Breath) * new Transform2D(new Vector2(1, 0), new Vector2(0, 1 + p.Breath), Vector2.Zero);
        Transform2D armR = Move(0, p.ArmY) * Turn(p.ArmR, 135, 237), armL = Move(0, p.ArmY) * Turn(p.ArmL, 18, 236);
        Vector2 m = MouthOf(_mood), jaw = new(74, 145);
        float laugh = Talking ? 0.35f + 0.75f * open : p.MouthH;

        foreach (Piece piece in pieces)
        {
            Transform2D tr = head;
            bool show = true;
            switch (piece.Part)
            {
                case Part.HairBack: tr = hair; break;
                case Part.Neck: case Part.Body: tr = body; break;
                case Part.ArmR: tr = armR; break;
                case Part.ArmL: tr = armL; break;
                case Part.HandR: tr = armR * Turn(p.Hand, 141, 186); break;
                case Part.HandL: tr = armL * Turn(-p.Hand, 14, 186); break;
                case Part.PupilL:
                case Part.PupilR:
                    bool right = piece.Part == Part.PupilR;
                    if (_mood == Mood.Dizzy) { tr = head * (right ? Turn(-p.Spin, 105.3f, 121) : Turn(p.Spin, 42.3f, 120)); break; }
                    float tall = p.EyeSize * p.Lid * (1 - 0.9f * p.Blink);
                    if (right) tall *= 1 - 0.45f * p.Twitch;
                    if (right && _mood == Mood.Wink) { show = p.WinkShut <= 0.6f; tall *= 1 - 0.8f * p.WinkShut; }
                    if (shut) show = false;
                    float cy = _mood is Mood.HalfAwake or Mood.TiredCoffee ? 122.5f : _mood == Mood.Surprised ? 125.5f : 118.3f;
                    tr = head * Move(p.EyeX, p.EyeY) * Stretch(new Vector2(right ? 104.5f : 41.4f, cy), p.EyeSize, Mathf.Max(0.06f, tall));
                    break;
                case Part.ClosedL: show = _mood == Mood.Sleep || shut; break;
                case Part.ClosedR: show = _mood == Mood.Sleep || (_mood == Mood.Wink ? p.WinkShut > 0.6f : shut); break;
                case Part.BrowL: tr = head * Move(0, p.BrowLY) * Turn(p.BrowLTurn, 43, 96); break;
                case Part.BrowR: tr = head * Move(0, p.BrowRY) * Turn(p.BrowRTurn, 105, 94); break;
                case Part.Mouth:
                    if (_mood is Mood.SuperHappy or Mood.Erm) tr = head * Stretch(jaw, p.MouthW, laugh);
                    else if (_mood == Mood.Dizzy) tr = head * Move(p.MouthX, 0) * Stretch(new Vector2(82, 151.5f), p.MouthW, Talking ? 0.4f + 1.5f * open : p.MouthH, p.MouthTurn);
                    else { show = !wide; tr = head * Move(p.MouthX, p.MouthY) * Stretch(m, p.MouthW, p.MouthH, p.MouthTurn); }
                    break;
                case Part.Tongue:
                    if (_mood == Mood.Silly) { show = !Talking; tr = head * Turn(p.Tongue, 78.5f, 150.5f); }
                    else tr = head * Stretch(jaw, p.MouthW, laugh);
                    break;
                case Part.Talk: show = wide; tr = head * Stretch(m, 0.8f + 0.35f * (1 - open), 0.25f + open * 1.05f); break;
                case Part.Leaf: tr = head * Turn(p.Leaf, 66, 42); break;
                case Part.Flower: tr = head * Turn(p.Flower, 70, 43); break;
                case Part.Stem: tr = head * Turn((p.Leaf + p.Flower) / 2, 69.4f, 43.2f); break;
            }
            if (!show) continue;
            DrawSetTransformMatrix(view * tr);
            DrawTextureRectRegion(_sheet, piece.Place, piece.Source);
        }
        DrawSetTransformMatrix(Transform2D.Identity);
    }
}
