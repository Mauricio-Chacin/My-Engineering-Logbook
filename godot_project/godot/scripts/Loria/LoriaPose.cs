using System;

namespace MyEngineeringLogbook.Loria;

/// <summary>The 18 faces of Loria (one per sprite Mauricio drew).</summary>
public enum Mood
{
    Normal, Sad, Triggered, Confused, Dizzy, HalfAwake, Sleep, Wink, SuperHappy,
    Erm, Mad, TiredCoffee, Surprised, Silly, HappyCoffee, Bye, Rockstar, Cinema,
}

/// <summary>
/// How far each part of Loria is moved at one moment. Units are the units of
/// the original drawing (146 wide, 237 tall), angles are degrees.
/// <see cref="At"/> is the whole animation: a mood and a time in, small offsets
/// out. To change a movement, change the numbers of its "case" below.
/// </summary>
public struct LoriaPose
{
    public float HeadX, HeadY, HeadTurn;       // the whole head
    public float Breath;                       // stretch of the body (0.01 = 1 % taller)
    public float EyeX, EyeY, EyeSize, Lid;     // pupils: offset, size, how open (1 = open)
    public float Blink, Twitch, WinkShut;      // 0..1
    public float BrowLY, BrowLTurn, BrowRY, BrowRTurn;
    public float MouthX, MouthY, MouthW, MouthH, MouthTurn;
    public float Leaf, Flower;                 // the plant on the head (degrees)
    public float ArmR, ArmL, ArmY, Hand;       // arms, and the hands at the wrist
    public float Spin, Tongue;                 // dizzy spirals, silly tongue

    /// <summary>Nothing moved: exactly the original drawing.</summary>
    public static LoriaPose Still => new() { EyeSize = 1, Lid = 1, MouthW = 1, MouthH = 1, WinkShut = 1 };

    private static float Sin(float x) => MathF.Sin(x);
    private static float Abs(float x) => MathF.Abs(x);
    private static float Ease(float x) { x = Math.Clamp(x, 0f, 1f); return x * x * (3 - 2 * x); }
    /// <summary>0 → 1 → 0, starting at "at" and lasting "len" seconds.</summary>
    private static float Pulse(float t, float at, float len) => t < at || t > at + len ? 0 : Sin((t - at) / len * MathF.PI);
    /// <summary>Goes up at a, stays, goes down at b (e = seconds of each ramp).</summary>
    private static float Hold(float t, float a, float b, float e = 0.18f) => Ease((t - a) / e) * (1 - Ease((t - b) / e));

    public static LoriaPose At(Mood mood, float t)
    {
        // What every mood does: breathe, blink, look around, leaf and flower sway.
        LoriaPose p = Still;
        p.WinkShut = 0;
        p.HeadY = Sin(t * 1.9f) * 0.9f;
        p.HeadTurn = Sin(t * 0.9f) * 1.1f;
        p.Breath = Sin(t * 1.9f - 0.5f) * 0.011f;
        p.Leaf = Sin(t * 1.4f) * 4;
        p.Flower = Sin(t * 1.7f + 1) * 4;
        float c = t % 4.3f;
        p.Blink = MathF.Max(Pulse(c, 3.1f, 0.2f), Pulse(c, 3.42f, 0.16f) * ((int)(t / 4.3f) % 2));   // every other blink is double
        float look = t % 7;
        p.EyeX = 2.1f * Hold(look, 1.2f, 2.6f) - 2.1f * Hold(look, 3.4f, 4.8f);

        float s, q, d, b;
        switch (mood)
        {
            case Mood.Sad:                       // the head sinks, a slow sigh, the leaf droops
                s = t % 5; q = Hold(s, 2, 3.4f, 0.7f);
                p.HeadY = 2.5f + Sin(t * 1.1f) * 1.1f + q * 2; p.HeadTurn = 2 + Sin(t * 0.6f) * 0.8f;
                p.EyeX = 0; p.EyeY = 1.6f;
                p.Leaf = -10 + Sin(t) * 1.5f; p.Flower = 9 + Sin(t) * 1.5f;
                p.MouthX = Sin(t * 9) * 0.25f * Hold(s, 2, 3.4f);
                p.Breath = Sin(t * 1.1f) * 0.014f + q * 0.012f;
                break;
            case Mood.Triggered:                 // pupils tremble, one eye twitches
                int k = (int)(t * 22);
                p.EyeX = ((long)k * 7919 % 5 - 2) * 0.28f; p.EyeY = ((long)k * 104729 % 5 - 2) * 0.24f;
                p.EyeSize = 1 - 0.05f * Abs(Sin(t * 13));
                p.HeadX = ((long)k * 31 % 3 - 1) * 0.22f; p.HeadY = Sin(t * 1.4f) * 0.5f; p.HeadTurn = 0; p.Blink = 0;
                p.Twitch = Hold(t % 2.4f, 1.5f, 1.62f, 0.04f) + Hold(t % 2.4f, 1.8f, 1.9f, 0.04f);
                p.Leaf = Sin(t * 24) * 1.5f; p.Flower = Sin(t * 22) * 1.5f;
                break;
            case Mood.Confused:                  // tilts, one brow goes up, eyes side to side
                q = Hold(t % 4.6f, 0.8f, 2.6f);
                p.HeadTurn = 5 * Ease((Sin(t * 1.1f) + 1) / 2) - 1; p.EyeX = Sin(t * 1.5f) * 2.4f;
                p.BrowRY = -4.5f * q; p.BrowRTurn = -3 * q; p.BrowLY = 1.2f * q; p.MouthX = Sin(t * 1.5f);
                break;
            case Mood.Dizzy:                     // the spirals spin, the head goes in circles
                p.HeadX = Sin(t * 2.6f) * 3; p.HeadY = MathF.Cos(t * 2.6f) * 1.8f; p.HeadTurn = Sin(t * 2.6f + 0.6f) * 4;
                p.Spin = t * 210; p.Leaf = Sin(t * 2.6f) * 9; p.Flower = Sin(t * 2.6f + 1) * 9; p.Blink = 0;
                p.MouthX = Sin(t * 3) * 1.5f; p.MouthW = 1 + Sin(t * 4) * 0.12f; p.MouthH = 1 + Sin(t * 5) * 0.35f; p.MouthTurn = Sin(t * 3) * 4;
                break;
            case Mood.HalfAwake:                 // nods off, then jerks awake
                s = t % 4.8f; d = s < 3.6f ? Ease(s / 3.6f) : 1 - Ease((s - 3.6f) / 0.18f);
                p.HeadY = d * 5; p.HeadTurn = d * 5; p.Lid = 1 - d * 0.62f; p.EyeX = 0; p.Blink = 0; p.Leaf = -d * 6; p.Flower = d * 6;
                break;
            case Mood.Sleep:                     // slow, deep breathing
                s = Sin(t * 1.25f);
                p.HeadY = 2.5f + s * 1.7f; p.HeadTurn = 3.5f + s * 0.9f; p.Breath = -s * 0.018f;
                p.Leaf = -5 + s * 3; p.Flower = 5 + s * 3; p.Blink = 0; p.EyeX = 0; p.MouthW = 1 - s * 0.08f;
                break;
            case Mood.Wink:                      // opens the eye, then winks with a tilt of the head
                s = t % 3; q = 1 - Hold(s, 0.25f, 1.05f, 0.09f);
                p.WinkShut = q; p.HeadTurn = 1 + q * 3.5f + Sin(t * 1.3f) * 0.5f; p.HeadY = Pulse(s, 1.05f, 0.35f) * -2.5f;
                p.Blink = 0; p.EyeX = 0; p.MouthX = q * 1.2f; p.MouthW = 1 + q * 0.14f; p.MouthH = 1 + q * 0.25f;
                p.Leaf = Sin(t * 1.4f) * 4 + Pulse(s, 1.05f, 0.5f) * 8;
                break;
            case Mood.SuperHappy:                // bounces, big laugh
                b = Abs(Sin(t * 4.4f));
                p.HeadY = -b * 5; p.HeadTurn = Sin(t * 2.2f) * 2.5f; p.Breath = b * 0.02f; p.MouthH = 0.86f + b * 0.2f;
                p.Leaf = Sin(t * 8.8f) * 9; p.Flower = Sin(t * 8.8f + 1) * 9; p.ArmY = -b * 2;
                break;
            case Mood.Erm:                       // the finger wags while they explain
                p.HeadTurn = -2 + Sin(t * 1.8f) * 1.8f; p.ArmR = Sin(t * 5.2f) * 5 * Hold(t % 3.4f, 0.2f, 2.2f, 0.3f);
                p.HeadY = Sin(t * 3.6f) * 1.1f; p.MouthH = 0.8f + 0.2f * Abs(Sin(t * 5)); p.ArmY = Pulse(t % 3.4f, 0.1f, 0.5f) * -3;
                break;
            case Mood.Mad:                       // brows push down, the head shakes
                q = Hold(t % 3.6f, 1.2f, 2.2f);
                p.BrowLY = p.BrowRY = 1.8f + q * 2; p.BrowLTurn = 2 + q * 4; p.BrowRTurn = -2 - q * 4;
                p.HeadX = Sin(t * 26) * 0.75f * q; p.HeadY = 1 + q * 1.2f; p.HeadTurn = 0; p.EyeX = 0;
                p.MouthW = 1 + q * 0.08f; p.MouthTurn = Sin(t * 1.6f) * 1.5f;
                p.Leaf = Sin(t * 28) * 3 * q; p.Flower = -Sin(t * 28) * 3 * q; p.Breath = Sin(t * 3.2f) * 0.014f;
                break;
            case Mood.TiredCoffee:               // lifts the mug, looks in it. Still empty.
                s = t % 6; q = Hold(s, 1.4f, 4, 0.6f);
                p.HeadY = 2 + Sin(t * 0.95f) * 1.2f; p.HeadTurn = q * 5 + 1; p.ArmR = -7 * q + Sin(t * 0.95f) * 0.8f; p.ArmY = -q * 5;
                p.EyeX = q * 3; p.EyeY = q; p.Blink = 0;
                p.Lid = 1 - 0.45f * MathF.Max(Pulse(s, 0.3f, 0.7f), Pulse(s, 4.6f, 0.9f));
                p.Leaf = -5; p.Flower = 4 + Sin(t) * 2;
                break;
            case Mood.Surprised:                 // jumps, brows fly up, pupils shrink
                s = t % 3.4f; d = Pulse(s, 0.2f, 0.4f); q = Hold(s, 0.25f, 2.6f, 0.12f);
                p.HeadY = -d * 7 - q * 1.2f; p.HeadTurn = Sin(t * 0.9f) * 0.6f; p.BrowLY = p.BrowRY = -3.5f * q - d * 3;
                p.EyeSize = 1 - 0.16f * q + Sin(t * 17) * 0.015f * q; p.EyeX = 0; p.Blink = 0; p.ArmY = -d * 3;
                p.Leaf = d * 16 + Sin(t * 3) * 2; p.Flower = -d * 16 + Sin(t * 3) * 2;
                break;
            case Mood.Silly:                     // rocks side to side, the tongue wiggles
                s = Sin(t * 3.1f);
                p.HeadTurn = s * 6; p.HeadX = s * 2; p.HeadY = -Abs(s) * 1.8f; p.Tongue = Sin(t * 9) * 13;
                p.EyeX = Sin(t * 3.1f + 1) * 1.8f; p.Leaf = p.Flower = -s * 9;
                break;
            case Mood.HappyCoffee:               // raises the mug to you
                q = Hold(t % 3.8f, 0.6f, 2, 0.3f);
                p.ArmR = -4 * q; p.ArmY = -7 * q; p.HeadTurn = -2.5f * q + 1 + Sin(t * 1.2f); p.HeadY = -q * 1.8f + Sin(t * 1.9f) * 0.8f;
                p.MouthW = 1 + q * 0.3f; p.MouthH = 1 + q * 0.35f; p.Leaf = Sin(t * 2.4f) * 5;
                break;
            case Mood.Bye:                       // waves
                q = Hold(t % 3.2f, 0.1f, 2.5f, 0.25f);
                p.Hand = Sin(t * 7) * 17 * q; p.ArmR = Sin(t * 7 - 0.5f) * 3.2f * q; p.HeadTurn = -2 + Sin(t * 2.2f) * 2.2f;
                p.MouthW = 1.12f; p.MouthH = 1.2f;
                break;
            case Mood.Rockstar:                  // nods to the beat
                b = Sin(t * 3.4f); b *= b;
                p.HeadY = b * 5; p.HeadTurn = -3 + b * 4; p.Breath = -b * 0.014f; p.MouthW = 1 + b * 0.1f; p.Blink = 0;
                p.Leaf = -b * 13 + 5; p.Flower = b * 13 - 5;
                break;
            case Mood.Cinema:                    // both hands rise slowly, chin up
                q = Hold(t % 6.5f, 0.4f, 5.2f, 1);
                p.ArmY = 14 - 14 * q; p.ArmR = 4 * (1 - q) + Sin(t * 1.3f) * 0.8f * q; p.ArmL = -p.ArmR; p.Hand = -4 * (1 - q);
                p.HeadY = -q * 2.2f + Sin(t * 1.2f) * 0.5f; p.HeadTurn = Sin(t * 0.7f) * 0.8f; p.EyeX = 0; p.EyeY = -q * 1.8f; p.Breath = q * 0.012f;
                break;
        }
        return p;
    }
}
