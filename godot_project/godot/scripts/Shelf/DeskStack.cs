using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MyEngineeringLogbook.Customize;

namespace MyEngineeringLogbook.Shelf;

/// <summary>
/// The small stack on the desk: up to 3 logbooks with the "frequent" tag (given on
/// the bookshelf), the biggest at the bottom and the smallest on top. A click takes one
/// and leaves the logbook of the desk in the stack.
/// </summary>
public partial class DeskStack : Node3D
{
    public const int Most = 3;
    private const float Thick = 0.032f;

    /// <summary>A logbook of the stack was clicked.</summary>
    public event Action<string> Chosen;

    /// <summary>The logbook of the stack under the mouse, for the speaker.</summary>
    public ShelfBook Hovered { get; private set; }

    /// <summary>The books, from the bottom to the top.</summary>
    public Node3D Pile { get; } = new();

    private readonly NameTag _name = new() { Visible = false };
    private string _shown;
    private bool _live;

    /// <summary>The frequent logbooks that are not on the desk now, from the biggest to the smallest
    /// (the same size: as on the shelf).</summary>
    public static IEnumerable<(ShelfBook Book, LogbookLook Look)> Books => Library.Instance.Books
        .Where(b => b.Frequent && b.Id != Library.Instance.CurrentId).Take(Most)
        .Select(b => (Book: b, Look: LogbookLook.LoadFrom(Library.FolderOf(b.Id))))
        .OrderByDescending(x => x.Look.WidthCm * x.Look.HeightCm);

    public override void _Ready()
    {
        AddChild(Pile);
        AddChild(_name);
    }

    /// <summary>Only while the chair is at the desk.</summary>
    public void Listen(bool on)
    {
        _live = on;
        if (!on) Point(null, default);
        foreach (Area3D a in FindChildren("*", "Area3D", true, false).Cast<Area3D>()) a.InputRayPickable = on;
    }

    /// <summary>Builds the stack again if other logbooks are in it.</summary>
    public void Refresh()
    {
        var books = Books.ToArray();
        string now = string.Join("|", books.Select(x => $"{x.Book.Id} {x.Book.Name} {x.Book.Locked} {x.Look.FrontColor} {x.Look.WidthCm} {x.Look.HeightCm}"));
        if (now == _shown) return;
        _shown = now;
        Point(null, default);
        foreach (Node c in Pile.GetChildren()) { Pile.RemoveChild(c); c.QueueFree(); }
        for (int i = 0; i < books.Length; i++) Pile.AddChild(Lying(books[i].Book, books[i].Look, i));
        Listen(_live);
    }

    /// <summary>The logbook under the mouse (null = none): its whole name is on a tag under the stack.</summary>
    private void Point(ShelfBook b, Color color)
    {
        Hovered = b;
        _name.Show(b?.Name, color, 0.5f);
        _name.Position = new Vector3(_name.Wide / 2 - 0.09f, -0.03f, 0.1f);          // it grows to the right: the window ends at the left
    }

    /// <summary>A book of the shelf on its back cover: spine to the chair, title from left to right.</summary>
    private Node3D Lying(ShelfBook b, LogbookLook look, int level)
    {
        var size = new Vector3(look.WidthCm / 100f, look.HeightCm / 100f, Thick);
        Node3D book = BookshelfScreen.BookNode(b, look, size, lying: true);
        var turned = new Basis(new Vector3(0, 0, -1), new Vector3(1, 0, 0), new Vector3(0, -1, 0)).Rotated(Vector3.Up, new[] { 0.015f, -0.035f, 0.03f }[level]);
        // the spines are in one line: a small book is not hidden behind a big one
        var rest = new Vector3(0.006f * (level % 2), Thick * (level + 0.5f), -size.X / 2);
        book.Transform = new Transform3D(turned, rest);

        var touch = new Area3D { InputRayPickable = false };
        touch.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        book.AddChild(touch);
        void Lift(bool up)
        {
            if (up) Point(b, new Color(look.FrontColor)); else if (Hovered == b) Point(null, default);
            CreateTween().TweenProperty(book, "position", rest + (up ? new Vector3(0, 0, 0.022f) : Vector3.Zero), 0.12f);
        }
        touch.MouseEntered += () => Lift(true);
        touch.MouseExited += () => Lift(false);
        touch.InputEvent += (_, ev, _, _, _) =>
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Chosen?.Invoke(b.Id);
        };
        return book;
    }
}
