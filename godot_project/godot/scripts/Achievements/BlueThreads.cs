using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Logbook.UI;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook.Achievements;

/// <summary>
/// The logbooks that are still open: each one is a blue thread that leaves the red
/// one, with a short note per small achievement. This class only finds the places:
/// every note goes to the free spot nearest to the one before it, so it never covers
/// a finished project or another note. With many notes they all get smaller, and
/// then only the newest ones of each logbook are shown.
/// Board coordinates, like <see cref="SineThread"/>.
/// </summary>
public class BlueThreads
{
    public record Note(SmallWin Win, ShelfBook Book, Rect2 Rect, float Turn, int Letters, bool Blue)
    {
        public Vector2 Pin => new(Rect.GetCenter().X, Rect.Position.Y + 2);
    }
    public record Thread(Vector2[] Line, string Label, Rect2 LabelRect, int Letters);

    public readonly List<Note> Notes = new();
    public readonly List<Thread> Threads = new();
    public float Scale { get; private set; } = 1;
    /// <summary>The last point of the red thread where a blue one starts.</summary>
    public float LastX { get; private set; }

    private const float Margin = 30, Gap = 16, Step = 38;
    private static readonly Vector2 NoteSize = new(196, 122);

    public BlueThreads(SineThread red, IReadOnlyList<Rect2> pairs)
    {
        var books = SmallWins.OpenBooks.Select(b => (Book: b, Wins: SmallWins.Of(b.Id))).Where(x => x.Wins.Count > 0).ToList();
        if (books.Count == 0) return;
        foreach (var (scale, most) in new[] { (1f, 99), (0.85f, 99), (0.72f, 99), (0.62f, 99), (0.62f, 8), (0.62f, 5), (0.62f, 3), (0.62f, 2), (0.62f, 1) })
        {
            Scale = scale;
            Notes.Clear();
            Threads.Clear();
            var taken = new List<Rect2>(pairs);
            bool all = true;
            for (int i = 0; i < books.Count; i++) all &= Lay(books[i].Book, books[i].Wins, most, Start(red, pairs.Count > 0, i, books.Count), red, taken);
            if (all) return;
        }
    }

    /// <summary>Where a blue thread leaves the red one.</summary>
    private Vector2 Start(SineThread red, bool pins, int i, int count)
    {
        float from = red.Points[0].X, x = pins ? Mathf.Lerp(from + 40, red.LastPinX, (i + 0.5f) / count) : Mathf.Min(from + 120 + i * 200, 1600);
        LastX = Mathf.Max(LastX, x);
        return red.Points.MinBy(p => Mathf.Abs(p.X - x));
    }

    private bool Lay(ShelfBook book, List<SmallWin> wins, int most, Vector2 start, SineThread red, List<Rect2> taken)
    {
        Vector2 size = NoteSize * Scale;
        int letters = (int)(25 * Mathf.Lerp(Scale, 1, 0.3f));
        string label = (book.Name.Length > 24 ? book.Name[..23].TrimEnd() + "…" : book.Name) + (wins.Count > most ? $": {most} of {wins.Count}" : book.Locked ? ", almost there" : ", still open");
        var labelSize = new Vector2(AchArt.JostBold.GetStringSize(label, HorizontalAlignment.Left, -1, letters).X + 26, letters * 1.55f);
        var line = new List<Vector2> { start };
        int side = start.X < 1250 ? 1 : -1;
        Vector2 from = start;
        Rect2 tag = default;
        bool first = true;
        foreach (SmallWin win in wins.Skip(Math.Max(0, wins.Count - most)))
        {
            // the first note carries the name of its logbook
            Vector2 block = first ? new Vector2(Mathf.Max(size.X, labelSize.X), size.Y + labelSize.Y + 12) : size;
            Vector2[] wishes = first ? new[] { from + new Vector2(side * 130, -230), from + new Vector2(side * 130, 230) }
                                     : new[] { from + new Vector2(side * (size.X + 42), Notes.Count % 2 == 0 ? 22 : -22) };
            if (Free(block, wishes, red, taken) is not { } at) return false;
            taken.Add(new Rect2(at, block).Grow(Gap / 2));
            var rect = new Rect2(at.X + (block.X - size.X) / 2, at.Y + block.Y - size.Y, size);
            if (first) tag = new Rect2(at.X + (block.X - labelSize.X) / 2, at.Y, labelSize);
            var note = new Note(win, book, rect, Mathf.DegToRad((Notes.Count * 37 % 9) - 4), FitLetters(win.Text, size, letters), Notes.Count % 2 == 0);
            Notes.Add(note);
            line.Add(note.Pin);
            side = rect.GetCenter().X + side * (size.X * 1.5f) is > Margin and var next && next < BoardCanvas.Px.X - Margin ? side : -side;
            from = rect.GetCenter();
            first = false;
        }
        Threads.Add(new Thread(Smooth(line), label, tag, letters));
        return true;
    }

    /// <summary>The free spot (its corner) whose middle is nearest to one of the wishes.</summary>
    private static Vector2? Free(Vector2 block, Vector2[] wishes, SineThread red, List<Rect2> taken)
    {
        Vector2? best = null;
        float cost = float.MaxValue;
        for (float y = Margin + 14; y + block.Y < BoardCanvas.Px.Y - Margin; y += Step)
            for (float x = Margin; x + block.X < BoardCanvas.Px.X - Margin; x += Step)
            {
                var r = new Rect2(x, y, block);
                float c = wishes.Min(w => w.DistanceTo(r.GetCenter()));
                if (c >= cost || taken.Exists(t => t.Intersects(r))) continue;
                if (red.Points.Exists(p => r.Grow(8).HasPoint(p))) c += 260;          // better not on the red thread
                if (c < cost) (cost, best) = (c, r.Position);
            }
        return best;
    }

    private static int FitLetters(string text, Vector2 size, int most)
    {
        for (int n = most; n > 13; n--)
        {
            Vector2 s = AchArt.JostBold.GetMultilineStringSize(text, HorizontalAlignment.Center, size.X - 18, n);
            if (s.Y < size.Y - 34 * size.Y / NoteSize.Y && text.Split(' ').All(w => AchArt.JostBold.GetStringSize(w, HorizontalAlignment.Left, -1, n).X < size.X - 20)) return n;
        }
        return 13;
    }

    private static Vector2[] Smooth(List<Vector2> points)
    {
        using var curve = new Curve2D { BakeInterval = 12 };
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 bend = (points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)]) / 6;
            if (i > 0) bend.Y = Mathf.Min(bend.Y, 0) * 0.5f;                // it hangs a little between two pins
            curve.AddPoint(points[i], -bend + new Vector2(0, i > 0 ? 18 : 0), bend + new Vector2(0, i > 0 ? 18 : 0));
        }
        return curve.GetBakedPoints();
    }
}
