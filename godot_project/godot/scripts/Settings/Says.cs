using Godot;

// ============================================================================
// The words of the speaker, for the menus that draw themselves.
//
// Buttons say their tooltip or text by themselves (see Speaker). The other
// menus get a second part here ("partial class": the same class, written in
// two files), like the ones of Loria in Loria/HelpRects.cs. SayAt gets the
// place of the mouse and answers what is there; null = nothing to say.
// ============================================================================

namespace MyEngineeringLogbook.Shelf
{
    public partial class DeskHints : ISays
    {
        public string SayAt(Vector2 m) => Right != null && RightChip.HasPoint(m) ? $"Turn right: {Right}" : Left != null && LeftChip.HasPoint(m) ? $"Turn left: {Left}" : null;
    }

    public partial class ShelfOverlay : ISays
    {
        public string SayAt(Vector2 m)
        {
            if (UpButton.HasPoint(m)) return "Shelf row up";
            if (DownButton.HasPoint(m)) return "Shelf row down";
            if (RowCard.HasPoint(m)) return $"Row {_shelf.Row + 1} of {_shelf.RowCount}";
            if (_plusHover) return "New logbook";
            if (_hover == null) return null;
            ShelfBook b = _hover.Book;
            Rect2 tag = TagRect(_shelf.SpineRect(_hover));
            if (StarRect(tag).HasPoint(m)) return b.Favorite ? "Remove from your favorites" : "Add to your favorites";
            if (FrequentRect(tag).HasPoint(m)) return b.Frequent ? "Frequent: it can be in the stack on your desk. Click to take the tag off" : "Tag it as frequent, to have it in the stack on your desk";
            if (TrashRect(tag).HasPoint(m)) return $"Delete {b.Name}";
            if (LockRect(tag).HasPoint(m)) return b.Pinned ? "Finished, and on your board" : b.Locked ? "Pin it to your board" : $"Finish {b.Name}";
            return $"{b.Name}. {(b.Collection != "" ? $"Collection {b.Collection}. " : "")}Double click to use it";
        }
    }

    public partial class LibraryCard : ISays
    {
        public string SayAt(Vector2 m) => MenuTab.HasPoint(m) ? (_hide ? "Show the library card" : "Hide the library card") : $"Library card. {_shelf.Lib.Books.Count} logbooks";
    }

    public partial class CollectionDropdown : ISays
    {
        public string SayAt(Vector2 m) => $"Collection: {(Value != "" ? Value : PickMode ? "none" : "all logbooks")}";
    }
}

namespace MyEngineeringLogbook.Logbook.UI
{
    public partial class ConfirmCard : ISays
    {
        public string SayAt(Vector2 m)
        {
            Vector2 d = Design(m);
            return YesButton.HasPoint(d) ? $"{_yes}: {_name}" : KeepButton.HasPoint(d) ? _keep : $"{_title} {_name}. {string.Join(" ", _lines)}";
        }
    }

    public partial class PictureView : ISays
    {
        public string SayAt(Vector2 m) => m.DistanceTo(X) < Radius ? "Close the picture" : "A picture of your logbook";
    }
}

namespace MyEngineeringLogbook.Achievements
{
    public partial class BoardOverlay : ISays
    {
        public string SayAt(Vector2 m)
        {
            Vector2 d = Design(m);
            if (_zoom != null) return _hoverRead ? "Read the logbook" : _hoverAloud ? AloudText : Layout().Paper.HasPoint(d) ? $"The story of {_zoom.Title}" : null;
            if (PrevArrow.HasPoint(d) && _board.HasPrev) return $"Year {_board.Year - 1}";
            if (NextArrow.HasPoint(d) && _board.HasNext) return $"Year {_board.Year + 1}";
            if (Plaque.HasPoint(d)) return $"My achievements of {_board.Year}";
            if (_board.Canvas.HoverNote is { } note) return $"{note.Win.Text}. Small achievement of {note.Book.Name}. Click to change it";
            int i = _board.Canvas.Hover;
            return i >= 0 && i < _board.Canvas.Items.Count ? _board.Canvas.Items[i].Title : null;
        }
    }

    public partial class FinishPopup : ISays
    {
        public string SayAt(Vector2 m)
        {
            Vector2 d = Design(m);
            return LockButton.HasPoint(d) ? "Lock and continue" : CancelButton.HasPoint(d) ? "Keep logging" : $"Finish {_book.Name}? You can still read it, never write in it";
        }
    }

    public partial class FlowButton : ISays
    {
        public string SayAt(Vector2 m) => Text != "" ? Text : Icon == Glyph.TurnLeft ? "Turn the photo left" : Icon == Glyph.TurnRight ? "Turn the photo right" : null;
    }

    public partial class PinItButton : ISays
    {
        public string SayAt(Vector2 m) => "Pin it to your board";
    }

    public partial class PhotoView : ISays
    {
        public string SayAt(Vector2 m) => "The photo of your project. Drop or choose a picture";
    }
}

namespace MyEngineeringLogbook.Logbook.UI
{
    public partial class DoneSeal : ISays
    {
        public string SayAt(Vector2 m) => "Done";
    }
}

namespace MyEngineeringLogbook.Customize
{
    public partial class HubOverlay : ISays
    {
        public string SayAt(Vector2 m) => _hover >= 0 ? _hub.Tools[_hover].Label : null;
    }

    public abstract partial class CustomMenu : ISays
    {
        public string SayAt(Vector2 m)
        {
            if (HasSideSwitch)
                for (int i = 0; i < 2; i++)
                    if (SideRect(i, S).HasPoint(m)) return i == 0 ? "Front cover" : "Back cover";
            return SayThing(m);
        }

        /// <summary>What this menu has under the mouse.</summary>
        protected virtual string SayThing(Vector2 m) => null;

        private partial class DrawerTabs : ISays
        {
            public string SayAt(Vector2 m)
            {
                foreach (Drawer d in Menu.Drawers)
                    if (d.Shown() && Menu.TabRect(d).HasPoint(m)) return $"{(d.Target > 0.5f ? "Close" : "Open")} {d.Label.ToLowerInvariant()}";
                return null;
            }
        }
    }

    public partial class MeasureMenu
    {
        protected override string SayThing(Vector2 m) => WidthHandle().Grow(6).HasPoint(m) ? "Drag to change the width" : HeightHandle().Grow(6).HasPoint(m) ? "Drag to change the height" : null;
    }

    public partial class StickerMenu
    {
        private static readonly string[] TabWords = { "My stickers", "Basic stickers", "Tags", "Electronics stickers" };

        protected override string SayThing(Vector2 m)
        {
            for (int i = 0; i < TabWords.Length; i++) if (TabRect(i).HasPoint(m)) return TabWords[i];
            var items = Items();
            for (int k = 0; k < PerPage && _page * PerPage + k < items.Count; k++)
            {
                if (!Cell(k).HasPoint(m)) continue;
                string id = items[_page * PerPage + k];
                return id == UploadSlot ? "Add your own sticker" : Logbook.Model.StickerLibrary.IsMine(id) ? "One of my stickers" : $"Sticker: {id.Replace('_', ' ')}";
            }
            return null;
        }
    }

    public partial class PaintMenu
    {
        private static readonly string[] PaintWords = { "Dark green", "Red", "Coral", "Gold", "Light blue", "Olive", "Pink", "Black", "Cream", "Blue", "Violet" };

        protected override string SayThing(Vector2 m)
        {
            for (int i = 0; i < PaintWords.Length; i++) if (m.DistanceTo(BlobPos(i)) < 22 * S) return PaintWords[i];
            if (m.DistanceTo(WheelPos) < 28 * S) return "Color wheel: any other color";
            for (int i = 0; i < 3; i++) if (m.DistanceTo(SizeDot(i)) < 18 * S) return new[] { "Thin brush", "Medium brush", "Thick brush" }[i];
            for (int i = 0; i < 3; i++) if (TrayCard(i).HasPoint(m)) return new[] { "Brush", "Paint bucket", "Eraser" }[i];
            return null;
        }
    }
}

namespace MyEngineeringLogbook.Loria
{
    public partial class LoriaPhone : ISays
    {
        public string SayAt(Vector2 m) => "Call Loria for help";
    }

    public partial class LoriaBubble : ISays
    {
        public string SayAt(Vector2 m) => _text;
    }

    public partial class LoriaBox : ISays
    {
        /// <summary>The speaker reads what Loria says, wherever the mouse is.</summary>
        public string SayAt(Vector2 m) => _text;
    }
}
