using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Logbook.UI;

/// <summary>
/// The "entry complete" moment: the screen dims, a big rubber stamp slams
/// down onto the page, the camera shakes, ink splashes and paper confetti
/// fly, a banner says "Entry #N complete!", then the stamp shrinks onto its
/// spot on the page (where the page draws it from then on).
/// Plays once and frees itself. Light: about 60 small shapes for 2.5 seconds.
/// </summary>
public partial class DoneStampFx : Control
{
    private struct Bit { public Vector2 P, V; public float Rot, Spin, Size, Life; public Color Col; public bool Ink; }

    private readonly List<Bit> _bits = new();
    private Vector2 _center, _target;
    private float _radius, _scale = 3f, _alpha, _rot = -0.7f, _dim, _banner;
    private int _entryId;
    private DateTime _date;
    private Camera3D _camera;
    private static readonly string[] Confetti = { "#CE6B59", "#F3D46B", "#3C89A4", "#9CA372", "#D97688", "#F5EAD4" };

    /// <summary>center/target = screen points (stamp lands at center, then moves to target with "endRadius").</summary>
    public static DoneStampFx Play(Node parent, Camera3D camera, Vector2 center, Vector2 target, float endRadius, int entryId, DateTime date, Action done)
    {
        var fx = new DoneStampFx
        {
            _camera = camera, _center = center, _target = target, _entryId = entryId, _date = date,
            MouseFilter = MouseFilterEnum.Stop,           // no clicks on the page while it plays
        };
        parent.AddChild(fx);
        fx.SetAnchorsPreset(LayoutPreset.FullRect);
        fx._radius = Mathf.Min(fx.GetViewportRect().Size.Y * 0.22f, 220);
        fx.Run(endRadius, done);
        return fx;
    }

    private void Run(float endRadius, Action done)
    {
        Tween t = CreateTween();
        t.TweenMethod(Callable.From<float>(v => { _dim = v; QueueRedraw(); }), 0f, 0.35f, 0.25f);
        // The slam: big and see-through -> full size and solid, accelerating.
        t.TweenMethod(Callable.From<float>(k =>
        {
            _scale = Mathf.Lerp(3f, 1f, k);
            _alpha = Mathf.Min(1, k * 1.6f);
            _rot = Mathf.Lerp(-0.7f, -0.18f, k);
            QueueRedraw();
        }), 0f, 1f, 0.32f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(Impact));
        // Small bounce, the banner, then the stamp settles onto the page.
        t.TweenMethod(Callable.From<float>(k => { _scale = 1f + 0.06f * Mathf.Sin(k * Mathf.Pi); QueueRedraw(); }), 0f, 1f, 0.18f);
        t.TweenMethod(Callable.From<float>(k => { _banner = k; QueueRedraw(); }), 0f, 1f, 0.35f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(1.3f);
        t.TweenMethod(Callable.From<float>(k =>
        {
            _center = _center.Lerp(_target, k);
            _scale = Mathf.Lerp(1f, endRadius / _radius, k);
            _banner = 1 - k;
            _dim = 0.35f * (1 - k);
            _alpha = k > 0.9f ? (1 - k) * 10 : 1;
            QueueRedraw();
        }), 0f, 1f, 0.45f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        t.TweenCallback(Callable.From(() => { done?.Invoke(); QueueFree(); }));
    }

    private void Impact()
    {
        var rng = new RandomNumberGenerator();
        // Ink splashes around the rim.
        for (int i = 0; i < 18; i++)
        {
            float a = rng.Randf() * Mathf.Tau;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            _bits.Add(new Bit { Ink = true, P = _center + dir * _radius * 0.95f, V = dir * rng.RandfRange(60, 220),
                                Size = rng.RandfRange(2, 7), Life = rng.RandfRange(0.4f, 0.9f), Col = StampArt.Ink });
        }
        // Paper confetti bursting up and falling.
        for (int i = 0; i < 44; i++)
        {
            float a = rng.RandfRange(-Mathf.Pi * 0.95f, -Mathf.Pi * 0.05f);
            _bits.Add(new Bit { P = _center, V = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rng.RandfRange(250, 620),
                                Rot = rng.Randf() * Mathf.Tau, Spin = rng.RandfRange(-9, 9), Size = rng.RandfRange(6, 12),
                                Life = rng.RandfRange(1.3f, 2.2f), Col = new Color(Confetti[rng.RandiRange(0, Confetti.Length - 1)]) });
        }
        // Camera shake: a few quick offsets that die out.
        if (_camera != null)
        {
            Tween s = CreateTween();
            for (int i = 0; i < 6; i++)
            {
                float k = 0.006f * (1 - i / 6f);
                s.TweenProperty(_camera, "h_offset", rng.RandfRange(-k, k), 0.035f);
                s.Parallel().TweenProperty(_camera, "v_offset", rng.RandfRange(-k, k), 0.035f);
            }
            s.TweenProperty(_camera, "h_offset", 0f, 0.05f);
            s.Parallel().TweenProperty(_camera, "v_offset", 0f, 0.05f);
        }
    }

    public override void _Process(double delta)
    {
        if (_bits.Count == 0) return;
        float dt = (float)delta;
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            Bit b = _bits[i];
            b.Life -= dt;
            if (b.Life <= 0) { _bits.RemoveAt(i); continue; }
            b.V = b.Ink ? b.V * 0.9f : b.V + new Vector2(0, 900) * dt;   // ink slows, paper falls
            b.V.X *= b.Ink ? 1 : 0.99f;
            b.P += b.V * dt;
            b.Rot += b.Spin * dt;
            _bits[i] = b;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = GetViewportRect().Size;
        if (_dim > 0) DrawRect(new Rect2(Vector2.Zero, size), new Color(0.1f, 0.07f, 0.05f, _dim));

        foreach (Bit b in _bits)
        {
            float a = Mathf.Min(1, b.Life * 2);
            if (b.Ink) DrawCircle(b.P, b.Size, b.Col with { A = a * 0.9f });
            else
            {
                DrawSetTransformMatrix(new Transform2D(b.Rot, b.P));
                DrawRect(new Rect2(-b.Size / 2, -b.Size * 0.3f, b.Size, b.Size * 0.6f), b.Col with { A = a });
                DrawSetTransform(Vector2.Zero, 0);
            }
        }

        if (_alpha > 0)
            StampArt.Draw(this, _center, _radius * _scale, _rot, _entryId, _date, _alpha);

        if (_banner > 0.01f)
        {
            string line1 = $"Entry #{_entryId} complete!", line2 = "Sealed, nice work.";
            Font f = PaperStyle.Abril;
            Vector2 s1 = f.GetStringSize(line1, HorizontalAlignment.Left, -1, 46);
            Vector2 s2 = PaperStyle.Jost.GetStringSize(line2, HorizontalAlignment.Left, -1, 24);
            float y = _center.Y + _radius * 1.15f + (1 - _banner) * 40;
            var box = new Rect2(_center.X - s1.X / 2 - 26, y - 46, s1.X + 52, 98);
            DrawRect(box, new Color("F5EAD4") with { A = _banner });
            DrawRect(box, new Color("29282A") with { A = 0.8f * _banner }, false, 2f);
            DrawString(f, new Vector2(_center.X - s1.X / 2, y), line1, HorizontalAlignment.Left, -1, 46, StampArt.Ink with { A = _banner });
            DrawString(PaperStyle.Jost, new Vector2(_center.X - s2.X / 2, y + 36), line2, HorizontalAlignment.Left, -1, 24, PaperStyle.Ink with { A = _banner });
        }
    }
}
