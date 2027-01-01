using Godot;
using MyEngineeringLogbook.Customize;
using MyEngineeringLogbook.Room;
using MyEngineeringLogbook.Shelf;

namespace MyEngineeringLogbook;

/// <summary>Main, the small things on the desk: the plant of the window, the stack of
/// frequent logbooks and the name of the logbook in use over the Log button.</summary>
public partial class Main
{
    private DeskStack _stack;
    private WindowPlant _plant;

    private void AddDeskThings()
    {
        _plant = new WindowPlant { Name = "WindowPlant" };
        GetNode("Room").AddChild(_plant);
        _plant.Grow(PlantDays.Today().Size);
        _stack = new DeskStack { Name = "Stack", Position = new Vector3(-0.5f, 0.74f, -0.84f) };
        GetNode("Room").AddChild(_stack);
        _stack.Chosen += OnStackChosen;
    }

    /// <summary>A logbook of the stack changes places with the one on the desk.</summary>
    private void OnStackChosen(string id)
    {
        if (_state != State.Facing || _spot != Spot.Desk) return;
        Library.Instance.CurrentId = id;
        Library.Instance.Save();
        LoadCurrentLogbook();
    }

    /// <summary>Called when the logbooks or the one in use changed.</summary>
    private void RefreshDeskThings()
    {
        _stack.Refresh();
        ShelfBook now = Library.Instance.Current;
        _buttons[1].SetTag(now?.Name, now == null ? default : new Color(LogbookLook.Load().FrontColor));
    }
}
