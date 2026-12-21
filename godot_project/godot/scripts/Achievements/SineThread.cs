using System;
using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// The red thread across the board is a sine wave, and its three properties
/// mean something (approved in the mockups):
///   PERIOD    one pin on every crest and trough, so more achievements in a
///             year = more cycles in the same width;
///   AMPLITUDE each crest / trough is as tall as that logbook has pages
///             (capped, so a huge logbook still fits on the board);
///   PHASE     the wave starts at the point of the cycle that matches the month
///             of the year's first pin (January starts on the middle line going up).
/// Board coordinates: pixels of the board canvas (x right, y down).
/// </summary>
public class SineThread
{
    public readonly List<Vector2> Points = new();     // the whole thread, left to right
    public readonly List<Vector2> Pins = new();       // one per achievement
    public float LastPinX, NextX;                     // where the solid thread ends / the next pin would land
    public float Spacing;                             // distance between two pins

    private readonly float _x0, _x1, _cy, _phi, _th1;
    private readonly float[] _ext, _amp;

    /// <param name="pages">page count of each logbook (oldest pin first)</param>
    /// <param name="firstMonth">month (1..12) of the year's first pin</param>
    public SineThread(IReadOnlyList<int> pages, int firstMonth, float x0, float x1, float cy,
                      float ampMin = 90, float ampMax = 260, float pagesMax = 170)
    {
        _x0 = x0; _x1 = x1; _cy = cy;
        int n = pages.Count;
        _phi = n > 0 ? (firstMonth - 1) / 12f * Mathf.Tau : 0;
        // the first crest or trough at or after the phase
        float e0 = Mathf.Pi / 2 + Mathf.Ceil((_phi - Mathf.Pi / 2) / Mathf.Pi - 1e-6f) * Mathf.Pi;
        _ext = new float[n];
        _amp = new float[n];
        for (int i = 0; i < n; i++)
        {
            _ext[i] = e0 + i * Mathf.Pi;
            _amp[i] = ampMin + (ampMax - ampMin) * Mathf.Min(1f, pages[i] / pagesMax);
        }
        // a quarter wave past the last pin, plus a little tail toward the next one
        _th1 = (n > 0 ? _ext[n - 1] : _phi + Mathf.Tau) + Mathf.Pi / 2 + Mathf.Pi * 0.55f;

        const int steps = 260;
        for (int i = 0; i <= steps; i++)
        {
            float th = _phi + (_th1 - _phi) * i / steps;
            Points.Add(new Vector2(X(th), Y(th)));
        }
        foreach (float th in _ext) Pins.Add(new Vector2(X(th), Y(th)));
        float last = n > 0 ? _ext[n - 1] : _phi;
        LastPinX = X(last + Mathf.Pi / 2);
        NextX = X(last + Mathf.Pi);
        Spacing = n > 1 ? Pins[1].X - Pins[0].X : 400;
    }

    private float X(float th) => _x0 + (th - _phi) / (_th1 - _phi) * (_x1 - _x0);

    /// <summary>Amplitude at angle th: each crest has its logbook's height, with a
    /// smooth (cosine) change from one crest to the next.</summary>
    private float A(float th)
    {
        int n = _ext.Length;
        if (n == 0) return 60;
        if (th <= _ext[0]) return _amp[0];
        if (th >= _ext[n - 1]) return _amp[n - 1];
        int i = Math.Min(n - 2, (int)Mathf.Floor((th - _ext[0]) / Mathf.Pi));
        float t = (th - _ext[i]) / Mathf.Pi, k = (1 - Mathf.Cos(t * Mathf.Pi)) / 2;
        return _amp[i] * (1 - k) + _amp[i + 1] * k;
    }

    private float Y(float th) => _cy - A(th) * Mathf.Sin(th);
}
