using System.Collections.Generic;
using Godot;

namespace MyEngineeringLogbook.Loria;

public enum Side { Left, Right }

/// <summary>One text box: who says what, and what to show meanwhile.</summary>
public class Step
{
    public readonly Side Side;                       // where Loria stands (they move if they would cover the light)
    public readonly string Light;                    // what to light up: a key of the menu's HelpRects ("" = nothing)
    public readonly (Mood Mood, string Text)[] Says; // a new pair = Loria changes face in the middle of the text
    public bool High;                                // the box a bit higher, when the bottom of the window matters
    public bool NameField, YesNo;                    // a field to write your name / two buttons
    public Main.Spot? Facing;                        // tour: turn the chair here first
    public string Prepare = "";                      // what the menu must show first (open a drawer, zoom a pin...)
    public string Only = "";                         // show this step only if the menu says so (see HelpHas)

    public Step(Side side, string light, params (Mood, string)[] says) { Side = side; Light = light; Says = says; }
}

/// <summary>
/// Everything Loria says. The first visit and the random lines are Mauricio's
/// script; the menu tutorials follow the same tone. "#name" becomes your name.
/// To change a line, just edit the text here.
/// </summary>
public static class LoriaScript
{
    /// <summary>First visit, by the time of the day.</summary>
    public static Step[] Hello(int hour)
    {
        var (mood, hello) = hour is >= 6 and < 12 ? (Mood.TiredCoffee, "Good morning") : hour is >= 12 and < 19 ? (Mood.Normal, "Good afternoon") : (Mood.TiredCoffee, "Good night");
        return new Step[]
        {
            new(Side.Right, "", (mood, hello + ", Compai! Is the current still flowing through your circuits?…"), (Mood.Triggered, " Ugh. My contract requires me to say this, Compai.")),
            new(Side.Right, "",
            (Mood.Confused, "Even though I’ve put in at least 555 underpaid hours, this is the first time I’ve seen you in this room…"),
            (Mood.Dizzy, " Or maybe I should turn up my exhaust fans more while I work,"),
            (Mood.Normal, " but whatever. Have you ever been here before?")) { YesNo = true },
        };
    }

    /// <summary>"No, never been here": the name first.</summary>
    public static readonly Step[] AskName =
    {
        new(Side.Right, "",
            (Mood.Erm, "I see, I see… Let’s start simple: what is your name?")) { NameField = true },
    };

    /// <summary>Before the tour.</summary>
    public static readonly Step[] Welcome =
    {
        new(Side.Right, "",
            (Mood.SuperHappy, "Well, #name, welcome to your very own personal paradise…"),
            (Mood.Triggered, " or hell…"),
            (Mood.Cinema, " “The Enlightenment Room!!!”")),
        new(Side.Right, "",
            (Mood.HalfAwake, "Or simply “the studio,” as those of us who can see through the marketing team’s desperate attempts like to call it.")),
        new(Side.Left, "",
            (Mood.Erm, "Although I don’t entirely agree with the decisions made to make this place more attractive and “cool,”"),
            (Mood.Wink, " I can’t deny that it’s very useful if you have work to document, complete, or save.")),
        new(Side.Left, "",
            (Mood.Normal, "Well, enough “chip-chat.” Let’s start the tour."),
            (Mood.Rockstar, " “¡Síganme los buenos!”")),
    };

    /// <summary>The tour of the room (also what the phone gives you in the room).</summary>
    public static readonly Step[] Tour =
    {
        new(Side.Right, "desk",
            (Mood.SuperHappy, "Welcome to the desktop!! Here you can access lots of other interesting things.")) { Facing = Main.Spot.Desk },
        new(Side.Right, "laptop",
            (Mood.Normal, "On your left is your personal laptop, which you can use to access the options menu, though you probably won’t, because I’m offering you an incredible service…"),
            (Mood.Mad, " Right?"),
            (Mood.Silly, " Hahaha, don’t worry, take a look if you want."),
            (Mood.Erm, " (The marketing team said “soon” for months. I moved in first.)")) { Facing = Main.Spot.Desk },
        new(Side.Right, "log",
            (Mood.Cinema, "Right in the middle of it all is the main character of this game,"),
            (Mood.Erm, " or at least that’s what I’d say if we were inside some kind of game. Since we’re not, it’s simply your notebook: Gerber Notison 1st.")) { Facing = Main.Spot.Desk },
        new(Side.Right, "log",
            (Mood.TiredCoffee, "This notebook was offered as a tribute so you’d have a place to write down all your thoughts and not forget them."),
            (Mood.Wink, " You’ll spend most of your time here, so you should learn to get along with it.")) { Facing = Main.Spot.Desk },
        new(Side.Left, "custom",
            (Mood.HappyCoffee, "Finally, Notison’s favorite place: the customization menu. Here you can customize Notison until it looks like the little notebook of your dreams"),
            (Mood.Mad, " (NO ONE DREAMS ABOUT NOTEBOOKS).")) { Facing = Main.Spot.Desk },
        new(Side.Left, "custom",
            (Mood.Normal, "The time you spend here may vary depending on whether you value Notison looking stylish more,"),
            (Mood.Confused, " or if you prefer its pages to actually say something.")) { Facing = Main.Spot.Desk },
        new(Side.Left, "shelf",
            (Mood.Rockstar, "On your right is “el papá de los helados”: the bookshelf!!"),
            (Mood.Normal, " This friendly fellow will always be here with all your logbooks."),
            (Mood.Erm, " Ahem, the contract allows you a maximum of 60.")) { Facing = Main.Spot.Shelf },
        new(Side.Left, "shelf.button",
            (Mood.Wink, "You can access this menu whenever you want to switch logbooks or add new ones.")) { Facing = Main.Spot.Shelf },
        new(Side.Right, "board",
            (Mood.SuperHappy, "To the left of your desk, you’ll find the second most important thing in this entire room, aside from your Python graphing calculator: the achievements board!!!")) { Facing = Main.Spot.Board },
        new(Side.Right, "board",
            (Mood.Normal, "This section of the room is dedicated solely to you and your accomplishments."),
            (Mood.Sad, " Although it’s empty right now, I hope that won’t last long…"),
            (Mood.SuperHappy, " Someday it will be filled with your memories and the achievements from your projects and milestones.")) { Facing = Main.Spot.Board, Only = "empty" },
        new(Side.Right, "board",
            (Mood.Normal, "This section of the room is dedicated solely to you and your accomplishments."),
            (Mood.SuperHappy, " And look at that, it’s already filling up with your memories and the achievements from your projects and milestones.")) { Facing = Main.Spot.Board, Only = "pins" },
        new(Side.Right, "door",
            (Mood.HalfAwake, "When you’ve gotten tired of writing your “testaments,” which you call prompts, ideas, or notes,"),
            (Mood.Sad, " or if you think I’m a total pain in the neck who’ll never manage to escape this place…")) { Facing = Main.Spot.Door },
        new(Side.Right, "door.button",
            (Mood.Surprised, "Forget that last part!"),
            (Mood.Bye, " You can just walk out the door and come back whenever you feel like it!")) { Facing = Main.Spot.Door },
    };

    /// <summary>Last line of the tour.</summary>
    public static readonly Step[] TourEnd =
    {
        new(Side.Left, "phone",
            (Mood.HappyCoffee, "That’s the whole room, #name! If you need help, just tap the icon to call me.")) { Facing = Main.Spot.Desk },
    };

    /// <summary>Only while there is no logbook yet.</summary>
    public static readonly Step[] FirstMission =
    {
        new(Side.Left, "turn.right",
            (Mood.Wink, "First mission: turn your chair to the bookshelf and add your first logbook.")) { Facing = Main.Spot.Desk },
    };

    /// <summary>"Yes, been here": Loria forgot the name.</summary>
    public static readonly Step[] KnowsYou =
    {
        new(Side.Right, "",
            (Mood.Surprised, "Oh damn, oops! Then I just forgot your name."),
            (Mood.Sad, " Please, Compai, what is your name?")) { NameField = true },
        new(Side.Right, "",
            (Mood.HappyCoffee, "Welcome back, #name.")),
    };

    /// <summary>The phone was pressed.</summary>
    public static readonly Step[] Offer =
    {
        new(Side.Right, "",
            (Mood.Normal, "What’s up, Compai? Do you need help figuring out how this works?")) { YesNo = true },
    };

    /// <summary>"No" to the offer.</summary>
    public static readonly Step[] NoThanks =
    {
        new(Side.Right, "",
            (Mood.Wink, "That’s fine. If you change your mind, just tap the icon to call me.")),
    };

    // ------------------------------------------------------------ at the computer (Settings menu)

    /// <summary>What Loria says beside the Settings window: about each page and what you change.</summary>
    public static readonly Dictionary<string, (Mood Mood, string Text)> Computer = new()
    {
        ["Graphics"] = (Mood.Rockstar, "Graphics! Make me look good. I mean, the room. Make the room look good."),
        ["Controls"] = (Mood.Erm, "Actually, the best key is the one you remember. Click any key to change it."),
        ["Sync"] = (Mood.HappyCoffee, "Same logbooks, all your computers. I carry nothing, the cloud does the lifting."),
        ["Discord"] = (Mood.Wink, "Your friends can see that you are working. Or that the app is open. Same thing."),
        ["friends"] = (Mood.SuperHappy, "You are famous now! Well, in your friends list."),
        ["synced"] = (Mood.SuperHappy, "Now pick the same folder on your other computer. Then act surprised."),
        ["Access"] = (Mood.Normal, "Anyone can be an engineer, so anyone should be able to use this place."),
        ["fps30"] = (Mood.Silly, "30 pictures a second. Very cinematic. Like a movie, but with homework."),
        ["fps60"] = (Mood.SuperHappy, "60! Look at me, I’m made of butter."),
        ["mode"] = (Mood.Surprised, "Whoa, everything moved. Is it still me?"),
        ["res"] = (Mood.Confused, "Counting the pixels… I lost count. Looks fine!"),
        ["view"] = (Mood.Wink, "I moved the sun for you. Don’t tell the astronomers."),
        ["key"] = (Mood.Wink, "New key saved. Your fingers will need a day or two."),
        ["clash"] = (Mood.Confused, "Two actions, one key. Somebody has to move."),
        ["off"] = (Mood.Bye, "Understood. I’ll be quiet. The switch stays here if you miss me."),
        ["on"] = (Mood.SuperHappy, "I’m back! Did you miss me? Don’t answer that."),
        ["voice"] = (Mood.HappyCoffee, "Now the computer reads things out loud. It has a nicer voice than me."),
        ["colors"] = (Mood.Normal, "I moved the colors apart. My hair is still green. Trust me."),
        ["text"] = (Mood.Normal, "Bigger letters. My jokes are now easier to see. Sorry."),
        ["still"] = (Mood.HalfAwake, "No more moving. Finally, a break."),
        ["calm"] = (Mood.Normal, "Good choice."),
        ["reset"] = (Mood.HappyCoffee, "Everything here is like the first day."),
        ["away"] = (Mood.Sleep, "Loria is off. It is still their computer, so they nap here. Turn them on again in Accessibility."),
    };

    /// <summary>"Show me around" in the Settings menu. Spot = what is lit up: a tab ("Graphics"...), all the tabs, or the reset button.</summary>
    public static readonly (string Spot, Mood Mood, string Text)[] ComputerTour =
    {
        ("tabs", Mood.SuperHappy, "Welcome to my computer! The marketing team said “soon”, and here it is. Five tabs, that’s all."),
        ("Graphics", Mood.Rockstar, "Graphics is how things look: the window, the size and how smooth it moves."),
        ("Controls", Mood.Erm, "Actually, here you change every key of the app. If two actions want the same key, I’ll tell you."),
        ("Sync", Mood.HappyCoffee, "Two computers? Pick a folder of your cloud here, and your logbooks are on both. No server, no bill."),
        ("Discord", Mood.Wink, "Discord tells your friends what you are doing here. It says “wasting time” a lot. Just so you know."),
        ("Access", Mood.Normal, "Accessibility has a voice that reads the menus, color modes, bigger letters and, well… a switch to turn me off."),
        ("reset", Mood.Wink, "And if you break something, this button puts the page back. Nobody saw anything."),
    };

    /// <summary>Writing in the logbook.</summary>
    public static readonly Step[] Logbook =
    {
        new(Side.Left, "page",
            (Mood.SuperHappy, "Welcome inside Notison! Click a page and type."),
            (Mood.Normal, " The text sits on the lines by itself, and when you run out of page it turns to the next one.")),
        new(Side.Left, "make",
            (Mood.Erm, "MAKE says what you are writing: title, subtitle, regular text or list. Pick it first, then type."),
            (Mood.Normal, " After it come the font, the size, and bold, italic and underline.")),
        new(Side.Left, "colors",
            (Mood.Normal, "Text color, highlighter and alignment. The color stays until you change it,"),
            (Mood.Silly, " so if everything turns red, that was you, not me.")),
        new(Side.Left, "insert",
            (Mood.Normal, "Insert a picture, draw by hand, erase, or select."),
            (Mood.Erm, " With select you drag things around, pull the blue square to resize them, and press Delete to remove them.")),
        new(Side.Left, "stickers",
            (Mood.HappyCoffee, "Stickers, lines and arrows, and shapes. Great for block diagrams."),
            (Mood.Wink, " Less great for Picassos.")),
        new(Side.Left, "lens",
            (Mood.Confused, "Can’t read your own schematic? This lens zooms 2x where your cursor is."),
            (Mood.Normal, " The mouse wheel zooms too, and dragging with the right button moves you around.")),
        new(Side.Left, "github",
            (Mood.Rockstar, "Sign in to GitHub here and pick a repository. Every entry you seal goes there as a PDF."),
            (Mood.Confused, " Why is it called GitHub instead of Cathub???")),
        new(Side.Left, "corner",
            (Mood.Normal, "The folded corner turns the page. #key.undo undoes, #key.back takes you back to the desk,"),
            (Mood.HappyCoffee, " and everything saves by itself.")),
        new(Side.Left, "seal",
            (Mood.Cinema, "And this is the DONE seal."),
            (Mood.Erm, " It stamps the entry, makes the PDF and locks it: you can read it, but not change it. Always double-check four times.")),
    };

    /// <summary>The cutting mat with the four tools.</summary>
    public static readonly Step[] Customize =
    {
        new(Side.Right, "book",
            (Mood.SuperHappy, "Notison’s dressing room!"),
            (Mood.Normal, " There are four tools on the mat and each one opens a menu. Follow the numbers, or don’t, I’m not your boss.")),
        new(Side.Right, "tool.0",
            (Mood.Normal, "1. The ruler: how big Notison is and how round the corners are.")),
        new(Side.Left, "tool.1",
            (Mood.HappyCoffee, "2. The sticker pack: stickers, and name tags you can write on.")),
        new(Side.Right, "tool.2",
            (Mood.Silly, "3. The paint palette: brush, paint bucket and eraser for the cover.")),
        new(Side.Left, "tool.3",
            (Mood.Erm, "4. The paper organizer: the paper inside and the material of the cover.")),
        new(Side.Left, "esc",
            (Mood.Bye, "Happy with the look? Press #key.back and back to the desk."),
            (Mood.TiredCoffee, " We still have work to write down, you know.")),
    };

    /// <summary>Customize 1: the ruler.</summary>
    public static readonly Step[] Measurements =
    {
        new(Side.Right, "rulers",
            (Mood.Normal, "Drag the red handles. The top ruler is the width, from 9 to 21 cm."),
            (Mood.Erm, " The side one is the height, from 12 to 29.7 cm.")) { Prepare = "close" },
        new(Side.Left, "dial",
            (Mood.HappyCoffee, "Move the needle to round the front corners, up to 20 mm."),
            (Mood.Wink, " The spine corners stay square. They have principles.")) { Prepare = "drawer.0" },
        new(Side.Left, "presets",
            (Mood.Rockstar, "In a hurry? A6, A5, B5 or Pocket. One click and it’s done.")) { Prepare = "drawer.0" },
        new(Side.Left, "card",
            (Mood.Confused, "This card tells you what you get: how many lines per page and how long each line is."),
            (Mood.Silly, " Small book, small problems.")) { Prepare = "drawer.0" },
        new(Side.Left, "done",
            (Mood.Normal, "Down here: undo, redo, and “Discard changes” if it got out of hand."),
            (Mood.Bye, " DONE saves it and takes you back to the mat.")) { Prepare = "close" },
    };

    /// <summary>Customize 2: the stickers.</summary>
    public static readonly Step[] Stickers =
    {
        new(Side.Right, "pack",
            (Mood.SuperHappy, "Stickers!!! Grab one and drop it on the cover."),
            (Mood.Normal, " Drag it again to move it, or throw it off the book to remove it.")) { Prepare = "drawer.0" },
        new(Side.Right, "tabs",
            (Mood.Normal, "The tabs: MINE for the pictures you upload, BASICS, TAGS, and EE for the electrical people."),
            (Mood.Wink, " With a TAG you can write a name on it.")) { Prepare = "drawer.0" },
        new(Side.Left, "size",
            (Mood.Erm, "Too small? Change the size here, or use the mouse wheel on the sticker.")) { Prepare = "drawer.1" },
        new(Side.Left, "side",
            (Mood.Confused, "Front or back? This flips Notison over."),
            (Mood.Normal, " Each side keeps its own stickers.")) { Prepare = "drawer.1" },
        new(Side.Left, "done",
            (Mood.Normal, "Down here: undo, redo, and “Discard changes” if it got out of hand."),
            (Mood.Bye, " DONE saves it and takes you back to the mat.")) { Prepare = "close" },
    };

    /// <summary>Customize 3: the paint.</summary>
    public static readonly Step[] Paint =
    {
        new(Side.Right, "palette",
            (Mood.HappyCoffee, "Pick a color from the palette."),
            (Mood.Silly, " None of them is edible. I checked.")) { Prepare = "drawer.0" },
        new(Side.Right, "wheel",
            (Mood.Normal, "Not there? The color wheel has all the others.")) { Prepare = "drawer.0" },
        new(Side.Left, "brush",
            (Mood.Normal, "The brush has three sizes. Then paint right on the cover.")) { Prepare = "drawer.1" },
        new(Side.Left, "bucket",
            (Mood.Erm, "The bucket fills one area, or the whole cover. Click its button to switch.")) { Prepare = "drawer.1" },
        new(Side.Left, "eraser",
            (Mood.Wink, "And the eraser takes off your paint, not the color of the cover.")) { Prepare = "drawer.1" },
        new(Side.Left, "side",
            (Mood.Normal, "This flips Notison, so you can paint the back too.")) { Prepare = "drawer.1" },
        new(Side.Left, "done",
            (Mood.Normal, "Down here: undo, redo, and “Discard changes” if it got out of hand."),
            (Mood.Bye, " DONE saves it and takes you back to the mat.")) { Prepare = "close" },
    };

    /// <summary>Customize 4: paper and cover.</summary>
    public static readonly Step[] Materials =
    {
        new(Side.Right, "tabs",
            (Mood.Normal, "Two tabs here: PAPER is what goes inside, COVER is what goes outside."),
            (Mood.Silly, " Please don’t mix them up.")) { Prepare = "drawer.0" },
        new(Side.Right, "options",
            (Mood.HappyCoffee, "For the cover: leather, faux leather, vinyl or fabric."),
            (Mood.Erm, " It only changes the texture. The color comes from Paint.")) { Prepare = "cover" },
        new(Side.Right, "options",
            (Mood.Normal, "For the paper: graph, lined, dotted or blank."),
            (Mood.Wink, " Your PDFs come out on the same paper.")) { Prepare = "paper" },
        new(Side.Left, "done",
            (Mood.Normal, "Down here: undo, redo, and “Discard changes” if it got out of hand."),
            (Mood.Bye, " DONE saves it and takes you back to the mat.")) { Prepare = "close" },
    };

    /// <summary>The bookshelf.</summary>
    public static readonly Step[] Bookshelf =
    {
        new(Side.Right, "row",
            (Mood.SuperHappy, "All your logbooks, from the oldest to the newest."),
            (Mood.Normal, " Double-click one and it goes to your desk.")),
        new(Side.Left, "plus",
            (Mood.HappyCoffee, "The + adds a new logbook. Give it a name, and a collection if you like,"),
            (Mood.Wink, " and then you go straight to dress it up.")) { Prepare = "plus" },
        new(Side.Left, "tag",
            (Mood.Normal, "Leave the mouse on a book to see its tag. The star makes it a favorite."),
            (Mood.Silly, " They say they don’t get jealous."),
            (Mood.Wink, " Tag the ones you use the most as frequent, and they wait for you on the desk.")) { Prepare = "hover" },
        new(Side.Left, "lock",
            (Mood.Erm, "The padlock is for finished projects. It closes the logbook forever: you can read it, but no new pages."),
            (Mood.Cinema, " And then it goes to your achievements board.")) { Prepare = "hover" },
        new(Side.Left, "trash",
            (Mood.Sad, "And the trash can."),
            (Mood.Normal, " It throws the whole logbook away, pages and all, and its pin leaves your board."),
            (Mood.Mad, " It asks you once. I don’t do dumpster diving, so read the question.")) { Prepare = "hover" },
        new(Side.Left, "rows",
            (Mood.Normal, "Twelve logbooks per row, five rows. Move with the arrows or the mouse wheel.")),
        new(Side.Right, "card",
            (Mood.Wink, "And the library card. Nice picture, right?"),
            (Mood.Normal, " Search by name, sort, or show one collection. The MENU tab hides it."),
            (Mood.Erm, " Remember to renew your library membership.")) { Prepare = "card", High = true },
    };

    /// <summary>The achievements board.</summary>
    public static readonly Step[] Achievements =
    {
        new(Side.Left, "pins",
            (Mood.Cinema, "Every project you finish hangs here, with its story and its photo."),
            (Mood.Normal, " The red thread joins them in order.")) { Prepare = "whole" },
        new(Side.Left, "years",
            (Mood.Normal, "Each year gets a clean board. The arrows take you to the other years.")) { Prepare = "whole" },
        new(Side.Left, "board",
            (Mood.Sad, "It looks a bit empty, doesn’t it?"),
            (Mood.Wink, " Finish a logbook with the padlock on the bookshelf and it gets its place here.")) { Prepare = "whole", Only = "empty" },
        new(Side.Right, "small",
            (Mood.SuperHappy, "Did something work today? Take a blue note and pin it on the logbook you are still writing."),
            (Mood.Normal, " It hangs on a blue thread, and when you finish that logbook, the thread joins the red one.")) { Prepare = "whole", Only = "small" },
        new(Side.Right, "paper",
            (Mood.HappyCoffee, "Click a project to see it up close: the story you wrote and the photo.")) { Prepare = "zoom" },
        new(Side.Left, "stats",
            (Mood.SuperHappy, "And your stats: entries, pages, your longest streak,"),
            (Mood.Silly, " and how many times you wrote “problem.”")) { Prepare = "zoom" },
        new(Side.Left, "read",
            (Mood.Wink, "Want to remember how you did it? Read the whole logbook again from here.")) { Prepare = "zoom" },
    };

    /// <summary>Pin a finished project to the board.</summary>
    public static readonly Step[] Finish =
    {
        new(Side.Right, "sheet",
            (Mood.Cinema, "You finished a project!!!"),
            (Mood.HappyCoffee, " Four questions so you never forget it. Write under each one.")) { Prepare = "step.1" },
        new(Side.Right, "continue",
            (Mood.Normal, "Everything has to fit on this one sheet. When it’s ready, CONTINUE.")) { Prepare = "step.1", High = true },
        new(Side.Left, "photo",
            (Mood.Normal, "Drop a photo of the project, or click to choose one."),
            (Mood.Erm, " Then zoom, rotate and drag it until it looks good.")) { Prepare = "step.2" },
        new(Side.Left, "title",
            (Mood.Wink, "Write the title on the white part of the photo.")) { Prepare = "step.2", High = true },
        new(Side.Left, "pin",
            (Mood.Rockstar, "Pin It! And up it goes to your board."),
            (Mood.Normal, " No time now? Press #key.back and finish it later from the padlock on the shelf.")) { Prepare = "step.2" },
    };

    /// <summary>A finished logbook: read only, no toolbar.</summary>
    public static readonly Step[] LogbookFinished =
    {
        new(Side.Left, "page",
            (Mood.Cinema, "This one is finished. A masterpiece."),
            (Mood.Normal, " You can read every page, but the pen stays outside.")),
        new(Side.Left, "corner",
            (Mood.Normal, "The folded corners turn the pages, the mouse wheel zooms,"),
            (Mood.Bye, " and #key.back takes you back to the desk.")),
    };

    /// <summary>One of these when you enter the room.</summary>
    public static readonly (Mood, string)[][] Greetings =
    {
        new[] { (Mood.HalfAwake, "Are you finishing up the project, or is the project finishing you off... Hang in there, compai!") },
        new[] { (Mood.Confused, "I hope you’re not going crazy yet.") },
        new[] { (Mood.Wink, "If you don’t believe in yourself, don’t worry—I believe in you.") },
        new[] { (Mood.SuperHappy, "Welcome back, compai.") },
        new[] { (Mood.HappyCoffee, "Don’t worry—this time I’ve got a cup of coffee for you.") },
        new[] { (Mood.Rockstar, "The hardest part was deciding to do your work—don’t give up!") },
        new[] { (Mood.HalfAwake, "One of these days I’ll be asleep when you walk in.") },
        new[] { (Mood.Sleep, "ZZZ"), (Mood.Surprised, " AAAAAAAAH—when did you get here?") },
        new[] { (Mood.HappyCoffee, "The day this becomes a breeze for you, everything will be easier.") },
        new[] { (Mood.Silly, "Glad to see you! Can you lend me 5 bucks for the metro?") },
        new[] { (Mood.Erm, "Always double-check four times—you don’t want to waste 20 hours like I did.") },
        new[] { (Mood.Wink, "You’re worth more than you think.") },
        new[] { (Mood.Normal, "Remember, there’s nothing wrong with asking for help.") },
        new[] { (Mood.SuperHappy, "You can achieve anything you set your mind to.") },
        new[] { (Mood.Wink, "You’re one of a kind.") },
        new[] { (Mood.HappyCoffee, "I’ve always believed in you.") },
        new[] { (Mood.Sleep, "Sleeping is more important than working yourself to death.") },
        new[] { (Mood.TiredCoffee, "Remember to take a break every once in a while.") },
        new[] { (Mood.Confused, "Has your limit reset yet? Or are you going to work on your own?") },
        new[] { (Mood.Mad, "I hope you’re not just coming here to leave the app open and scroll through it.") },
        new[] { (Mood.HappyCoffee, "Remember to enjoy the little things.") },
        new[] { (Mood.Confused, "Do you have an extra capacitor??? No??"), (Mood.Sad, " Okay, don’t talk to me :(.") },
        new[] { (Mood.Wink, "The only beauty that matters is your inner beauty and the one in your logbook.") },
        new[] { (Mood.Erm, "Remember to renew your library membership.") },
    };

    /// <summary>After 15 minutes without touching anything.</summary>
    public static readonly (Mood, string)[][] Idle =
    {
        new[] { (Mood.Mad, "PONTE LAS PILAS!!!!! It is time to keep working.") },
    };

    /// <summary>Now and then while you write (the first one only if it is true).</summary>
    public static readonly (Mood, string)[][] Writing =
    {
        new[] { (Mood.Triggered, "You’ve written “problem” more times than “solution”...") },
        new[] { (Mood.Dizzy, "After looking at your logbook, I stopped thinking that the Picassos didn’t make sense.") },
        new[] { (Mood.Mad, "There are unlimited pages in the logbooks, but you still only write one.") },
        new[] { (Mood.Erm, "This seems like a waste of time until you have to remember what you did two weeks ago...") },
        new[] { (Mood.Normal, "Hmm, I see, I see—good point, well said.") },
        new[] { (Mood.Surprised, "I can’t believe you came up with this solution in two hours... it took me ten.") },
        new[] { (Mood.HappyCoffee, "Sometimes it’s better to clear your mind than to try to solve a problem for hours on end.") },
        new[] { (Mood.Rockstar, "Thanks for working—while you keep working hard, I’m going to play a game :D") },
        new[] { (Mood.Confused, "Food for thought: I don’t know how to help you.") },
        new[] { (Mood.Erm, "You should debug that.") },
        new[] { (Mood.Wink, "If you have any problems, just look for C-L-A...") },
        new[] { (Mood.Sad, "Sometimes I feel like nobody understands me when I talk.") },
        new[] { (Mood.Silly, "You should write this post in Comic Sans.") },
        new[] { (Mood.Confused, "Why is it called GitHub instead of Cathub???") },
        new[] { (Mood.TiredCoffee, "You’ll learn this in the future—or maybe not; things change.") },
    };

    /// <summary>What happens in the logbook -> the line of Writing that goes with it. Those lines are
    /// only said at their moment; the others come now and then.</summary>
    public static readonly Dictionary<string, int> Moments = new()
    {
        ["problem"] = 0,         // written more times than "solution"
        ["drawing"] = 1,         // a page full of pen strokes
        ["one page"] = 2,        // sealed an entry of only one page
        ["old page"] = 3,        // looking at an entry of two weeks ago
        ["sealed"] = 4,          // sealed a longer one
        ["solution"] = 5,        // wrote "solution" or "solved"
        ["long"] = 6,            // wrote for 45 minutes
        ["bug"] = 9,             // wrote "bug" or "error"
        ["help"] = 10,           // wrote "help" or "stuck"
        ["font"] = 12,           // opened the menu of the letters
        ["git"] = 13,            // opened the GitHub menu
    };

    /// <summary>The words that are one of those moments.</summary>
    public static string MomentOf(string word) => word switch
    {
        "problem" or "problems" => "problem",
        "solution" or "solutions" or "solved" => "solution",
        "bug" or "bugs" or "error" or "errors" => "bug",
        "help" or "stuck" => "help",
        _ => null,
    };

    /// <summary>The tutorial of a menu (the names come from Main.LoriaPlace).</summary>
    public static Step[] TutorialOf(string place) => place switch
    {
        "logbook" => Logbook,
        "logbookfinished" => LogbookFinished,
        "customize" => Customize,
        "measurements" => Measurements,
        "stickers" => Stickers,
        "paint" => Paint,
        "materials" => Materials,
        "bookshelf" => Bookshelf,
        "achievements" => Achievements,
        "finish" => Finish,
        _ => null,
    };
}
