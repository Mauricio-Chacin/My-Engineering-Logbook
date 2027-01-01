# My Engineering Logbook (Godot project)

A logbook app that feels like a small room: a desk with your logbook, a
bookshelf, a cork board, a mat to customize the cover, and a laptop with the
settings. Built with **Godot 4.8 (.NET / C#)** and the **Compatibility**
renderer, which is the lightest renderer and runs on older laptops.

![Intro](docs/shot_1_intro.png)
![Desk view](docs/shot_3_desk.png)

## Run it

1. Install the **.NET SDK 10** (Godot 4.8 needs it) and **Godot 4.8 .NET**.
2. Open Godot, *Import*, and pick `project.godot`.
3. Press **F5**. Any key, click or tap starts the move to the desk.

## The logbook (Phase 2.5)

![Editing](docs/shot_5_log_editing.png)

Click **Log** on the desk: the book slides in front of you, the camera rises
above it and the cover swings open. Video: `docs/log_preview.mp4`. Sample PDF:
`docs/sample_entry.pdf`.

- **Type** anywhere on your entry's pages. Text snaps to the ruled lines, moves
  from the left page to the right page, and turns the page by itself at the end.
  Ctrl+B / Ctrl+I / Ctrl+U, Ctrl+A, arrows, Home/End, PageUp/PageDown work.
- **Toolbar** (washi tape): MAKE (title, subtitle, list, text), font (Jost or
  handwriting), size, B/I/U, text color and highlight (color wheels), align,
  picture, draw, eraser, select (drag to move, blue square to resize, Delete
  to remove), stickers, line/arrow, shapes, GitHub settings, and the **DONE** seal.
- **Folded corners** with the red arrows turn the page. **Esc** goes back to the desk.
- **DONE** seals the entry (read-only), writes `entry.tex`, builds the PDF and,
  if GitHub is set up, commits it to `<repo>/<branch>/<folder>/<date>_entry-NNN.pdf`.
- Everything autosaves to the user folder (`user://logbook/notebook.json`;
  on Windows `%APPDATA%/Godot/app_userdata/My Engineering Logbook`).
- **Page numbers:** page 1 is the lone right page inside the cover, so entries
  start on page 2 and the toolbar always spans a full two-page spread.

- **Narrow window / split screen:** one page at a time, with a sideways sweep
  between the left and right page; the toolbar wraps onto more rows above it.
- **Zoom lens:** the lens button (2x on the cursor) or the mouse wheel (up to
  4x at the mouse). Right-drag moves around while zoomed.
- **Stickers:** "Add sticker from a file" saves a picture in
  `logbook/stickers` so it shows up in the sticker menu from then on.
- **DONE** plays a stamp animation; the stamp stays on the entry's last page
  and is drawn in the PDF too.
- **GitHub sign-in** lasts 14 days, then the app asks you to sign in again.
- **Undo / redo:** Ctrl+Z, and Ctrl+Y (or Ctrl+Shift+Z). A burst of typing
  undoes as one step; every stroke, shape or move is its own step.

**PDF engine: Tectonic.** Nothing to install: the first time you press DONE the
app downloads the official Tectonic release (about 20 MB) into its user folder,
and Tectonic downloads the LaTeX packages it needs on its first run. So the
first PDF takes a minute and needs internet; later ones are quick. If Tectonic
is already on your PATH, that one is used.

**GitHub sign-in (one-time setup, about 2 minutes):**
1. On GitHub: *Settings > Developer settings > OAuth Apps > New OAuth App*.
   Name: `My Engineering Logbook`. Homepage URL and callback URL: any valid URL,
   for example `https://github.com` (the device flow doesn't use them).
2. Tick **Enable Device Flow**, save, and copy the **Client ID**.
   (You don't need a client secret.)
3. Paste it in `scripts/Logbook/Export/GitHubAuth.cs` (`ClientId`), or set the
   environment variable `LOGBOOK_GITHUB_CLIENT_ID`.

Then in the app, open the git menu and press **Sign in with GitHub**. The app
copies a short code and opens github.com/login/device. Paste the code there and
approve. Back in the app, pick the repository, branch and folder, and press
**Use this repository**. The token is stored encrypted with a key tied to this
computer (`Export/TokenStore.cs`), never in settings.json. *Sign out* deletes it. Only the PDFs are committed.

**Developer test drive:** `godot --path . -- --demo` plays the whole flow by
itself (scripts/Dev/DemoScript.cs), including an undo/redo check. To test the
sign-in and commit offline, run `python3 tools/fake_github.py` and start the app
with `LOGBOOK_GITHUB_API=http://127.0.0.1:8765 LOGBOOK_GITHUB_WEB=http://127.0.0.1:8765 LOGBOOK_GITHUB_CLIENT_ID=test`.

## Folder layout

```
project.godot              Project settings (renderer, window size, main scene)
MyEngineeringLogbook.csproj  C# project (Godot builds it for you)
scenes/
  main.tscn                The room, cameras, UI and menu buttons
  paper_button.tscn        One floating paper button (reused 3 times)
  dev/model_preview.tscn   Test scene showing the three new models
scripts/                   C# code (one class per file)
  Main.cs                  Intro sequence and camera move (a small state machine)
  PaperButton.cs           Bobbing, hover and click of one paper button
  ToonMaterials.cs         Turns every plain-colored mesh into the toon shader
  ApplyToon.cs             Same, as a node you can drop into test scenes
  Dev/DemoScript.cs        Plays the app by itself (godot -- --demo), for testing
  Logbook/                 The logbook, split by job:
    LogbookScreen.cs       Opening animation, input, page turns, Done
    LogbookSession.cs      The open notebook: current entry, text editor, item tools
    Model/                 Data (entries, paragraphs, items) and saving to JSON
    Text/                  Fonts, line layout on the ruled grid, text editing
    Tools/ItemTools.cs     Draw, eraser, select, line, shape, sticker, picture
    Pages/                 Page size constants and the 2D page drawing
    Book/BookRig.cs        The 3D book: hinge, page quads, page-turn sheet
    UI/                    Washi-tape toolbar, accordion menus, DONE seal
    Export/                LaTeX writer, PDF compiler, GitHub commit, settings
  Settings/                The Settings menu, shortcuts, speaker, letters (see *Settings* below)
  Loria/                   Loria: animation, text box, phone, tutorials (see *Loria* below)
shaders/toon.gdshader      Two-tone cel shader with palette-tinted shadows
assets/
  models/*.glb             Low-poly models: desk, logbook (closed + open), cork board,
                           plant, and placeholders (laptop, cutting board, chair, shelf)
  models/*_0.png           Each model's color texture (UV atlas). Edit it to recolor the model
  textures/*.png           Flat 2D cards: floor, rug, window view (4 times of day), postcard paper,
                           postage stamp and date stamp
  ui/icons/*.png           Toolbar icons
  textures/logbook/        Electronic-symbols strip for the page margin
  textures/stickers/       Prototype stickers ("It works!", "Tested")
  ui/buttons/*.svg         The approved paper buttons (title text is a Label3D on top)
  fonts/                   Abril Fatface, Fraunces, Jost, Pacifico (handwriting) (all SIL Open Font License)
tools/                     Python generators for the models and textures
docs/                      Screenshots and the intro video
```

## How it works, for a C programmer

- **Scenes and nodes.** A scene (`.tscn`) is a tree of nodes. A C# script is
  attached to one node and controls it. `GetNode<T>("Path/To/Child")` is how
  a script reaches another node, like a pointer lookup by name.
- **Callbacks.** Godot calls `_Ready()` once at start, `_Process(delta)` every
  frame, and `_UnhandledInput(ev)` for key and mouse events. You never write
  the main loop yourself.
- **Tweens** animate a property over time (`CreateTween().TweenProperty(...)`).
  `Main.cs` chains them to build the intro timeline.
- **Signals** are callback lists. `PaperButton` emits `Pressed("log")`; `Main`
  subscribes with `b.Pressed += OnMenuPressed;`.
- **2.5D.** The room is a simple 3D box. Floor, rug and window view are flat
  2D textures on quads, and the paper buttons are SVG sprites. The camera
  angle makes it all read as a 3D poster.
- **Toon look.** At start-up `ToonMaterials.Apply()` swaps every material for
  `toon.gdshader`: one hard light/shadow step, with a purple-grey tint in the
  shadows instead of grey.
- **Monochromatic shading.** Nodes in the group `mono_shading` (desk, chair,
  bookshelf, plants) use a darker shade of the *same* color for shadows, plus a
  middle tone. Add or remove a node from the group in the editor (Node tab >
  Groups).
- **Outlines.** Each model carries an "inverted hull": a slightly bigger copy
  of its main parts, turned inside out and drawn in flat ink. Only its rim shows,
  which reads as an outline. Small details (strings, grid lines) have none on purpose.
- **UV textures.** Every model uses one small texture (`models/<name>_0.png`)
  with a square of color per part, and the UVs point at those squares. One
  texture = one material = one draw call, and recoloring a model later (for the
  Custom menu) is just a texture swap.

## Performance budget

| Model | Triangles (incl. outline) | Draw calls |
|---|---|---|
| Desk | 480 | 2 |
| Logbook (closed / open) | 444 / 576 | 2 |
| Cork board | 576 | 2 |
| Plant | 252 | 2 |
| Whole room | about 4,800 | about 45 |

Only one light (the sun) casts shadows.

## Regenerating assets

```
pip install trimesh numpy scipy pillow
python3 tools/gen_models.py   assets/models
python3 tools/gen_textures.py assets/textures
```

Recording a video of the intro: `sh tools/record_intro.sh` (writes PNG frames
to `recordings/`).

## Customize (Phase 2.6)
- Press **Custom** on the desk: the camera glides straight down over the cutting mat and the logbook hops into the middle.
- The 4 tools on the mat corners are the menu: ruler (1, measurements), sticker pack (2, stickers), paint palette (3, colors), paper organizer (4, materials). Hover one to see its sketchy loop and label; arrows show the suggested order.
- **Esc** (or the [Esc] back to desk key on the mat) returns the camera and the book. Everything in every menu sits on the cutting mat (0.72 x 0.42 m).
- Code: `scripts/Customize/CustomizeHub.cs` (camera + book moves) and `HubOverlay.cs` (all 2D drawing). Models: `tools/gen_models.py` (`make_ruler`, `make_sticker_pack`, `make_palette`, `make_paper_organizer`).
- **1 Measurements** (click the ruler): drag the red ruler handles for width (9 to 21 cm) and height (12 to 29.7 cm), drag the protractor needle for the corners (0 sharp to 20 mm round), or pick A6 / A5 / B5 / Pocket. DONE saves to `user://logbook/look.json`. The book is the same model reshaped (`scripts/Logbook/Book/BookShape.cs`). Only the two front corners are rounded; the spine corners stay square. The pages follow the size: lines per page = (height - 3.8 cm) / 0.7 cm, line length = width - 2.2 cm (`PageGeometry.SetFromCover`). Small books show the same Log view zoomed in; very wide books show one page at a time (pan with right drag or Shift + wheel when it is wider than the window).
- **2 Stickers** (sticker pack): tabs MINE / BASICS / TAGS / EE, pages with < >, Upload in MINE. Drag a sticker (hand pointer, `Cursors.Hand`) onto the cover; drag a placed one to move it, or off the book to remove it. Drop (or click) the string tag to type on it; the text shrinks to fit the tag.
- **3 Paint** (palette): pick a paint blob or the color wheel; brush (3 sizes), bucket (one area / whole cover), eraser. The pointer is the paintbrush (`Cursors.Brush`) whose tip shows the color.
- **4 Materials** (paper organizer): PAPER = Graph / Lined / Dotted / Blank (the log pages and the PDF use it); COVER = Leather / Faux leather / Vinyl / Fabric (a grain over the paint color, never a color itself). Leather has a soft grain and a stitched edge, vinyl a glossy sheen (`shaders/cover.gdshader`).
- Stickers, Paint and Materials (cover) have the **COVER SIDE  FRONT | BACK** switch: clicking it flips the book.
- Every menu has **Undo (Ctrl+Z)**, **Redo (Ctrl+Y)**, **Discard changes** (back to how it was when the menu opened) and **DONE** (or Esc), which saves.
- Pointers are built from SVG in `scripts/Customize/Cursors.cs` (hand, paintbrush, and the triangle used by the Log).
- Saved in `user://logbook/look.json` plus `cover_front.png` / `cover_back.png` (the paint). Built-in stickers are drawn by `tools/gen_stickers.py`.
- Test drive: `godot -- --demo --custom`.

## The bookshelf (Phase 3.1)

- **Turning the chair:** at the desk press **D** to swivel 90° to the bookshelf, **A** (or Esc) turns back. Clickable hints show the keys too.
- **The Bookshelf** paper button (on the shelf) opens the shelf: the camera backs up, drops to the bottom board and rises to your row.
- **Many logbooks:** each logbook has its own folder `user://logbooks/001`, `002`, ... (look, cover paint, pages). The list, collections and favourites live in `user://library.json` (`scripts/Shelf/Library.cs`). An old single logbook (`user://logbook`) is moved onto the shelf as "My first logbook" the first time.
- **First launch:** the shelf is empty, Log and Custom are greyed out ("needs a logbook") and a sticky note says to press D.
- **New logbook:** click the **+** slot, fill the tag (name required, max 40 characters; collection optional, can create a new one with a colour dot), CONFIRM TAG. Customize opens for the new book; when you are done it stands on the shelf to the right of the last one. Its tag hangs at the top of its first page.
- **Shelf:** 12 books per row, up to 5 rows (60 logbooks); up/down buttons or the mouse wheel change rows. Hover a spine: gold glow, tag with name, collection and Tag No., and a star to favourite it. Double-click: that logbook goes to the desk.
- **Library card** (bottom, MENU tab hides it): search as you type, sort NEW TO OLD / OLD TO NEW / FAVORITES, filter by collection.
- Code: `scripts/Shelf/` (BookshelfScreen = 3D books and camera, ShelfOverlay = 2D parts, TagPopup, LibraryCard, CollectionDropdown, DeskHints).
- Test run: `godot -- --bench --shelf --empty` walks through it all and saves screenshots to /tmp/cs_sh*.png.

## Achievements (Phase 3.2)

- **The room loop:** A / D now go all the way around: desk → (D) bookshelf → back door → cork board → desk. Facing the door hides the chair. Models: `make_corkboard`, `make_door_frame`, `make_door_slab` in `tools/gen_models.py`.
- **Done a logbook:** hover a spine on the shelf; the brass padlock ("DONE" ribbon) sits right of the star. Click it → "Finish this logbook?" → LOCK & CONTINUE. The book gets a brass clasp on its spine, opens read-only forever (no toolbar, no saving, opens on its first page), Custom is greyed out ("finished logbook"). Finishing never deletes anything; the trash can does (see Phase 4).
- **Story + polaroid (PinFlow):** the camera turns to a clear desk. Step 1: one logbook sheet with the 4 prompts (What is it? / What did you learn? / Problems you overcame / Anything else?) and the normal toolbar minus DONE, zoom and git; CONTINUE. Step 2: drop or choose a photo (PNG/JPG), fit it (zoom, rotate, drag), type the title on the polaroid base. **Pin It!** lights up once it has a photo and a title: paper and polaroid fly off, the chair turns to the board and the pin drops on. Esc during the flow = finish later (click the padlock again to resume).
- **The board:** click the Achievements paper on the cork board. "My Achievements" plaque with the year and ‹ › arrows (each year is a fresh board; years with pins only). Each achievement = story paper + polaroid held by a red pin; the pins are joined by a red thread drawn as a sine wave: more pins = more cycles, amplitude = logbook page count, phase = month of the first pin (`SineThread.cs`). Hover = lift + title tag; click = zoom on paper, stapled polaroid and the Logbook Stats card (entries, pages, longest logging streak, times "problem" was written, pinned-on date) with **Read the logbook**. Esc goes back; D / Esc leaves the board.
- **Exit:** the Exit paper on the back door saves everything, opens the door onto daylight and closes the app. Closing the window saves too.
- Saved in `user://logbooks/NNN/achievement.json`, `story.json`, `story.png`, `polaroid.png`; `library.json` gains `Locked` and `PinnedOn`.
- Code: `scripts/Achievements/` (BoardScreen = 3D board and camera, BoardCanvas = the board drawn in a SubViewport, BoardOverlay = plaque / zoom / stats, PinFlow, FinishPopup, AchArt, SineThread, Achievement).
- Test run: `godot -- --bench --achievements --empty` seeds 10 logbooks, walks the whole flow and saves screenshots to /tmp/ach_*.png.

## Polish (Phase 4)

![Shelf](docs/phase4/shelf_trash.png)

- **DONE stamp on small logbooks:** the stamp shrinks with the page and stays above the symbols strip (`PageGeometry` sizes, `StampRadius` / `StampCenter` in `Pages/PageCanvas.cs`; the PDF uses the same numbers). Pressing DONE also turns to the side the stamp is on.
- **Sharp toolbar text:** `Logbook/UI/SharpText.cs` draws the letters of MAKE, Aa, B, I, U at twice the screen size, so they stay crisp when the toolbar is scaled.
- **Split screen at the desk:** `Main.DeskPose()` rolls the camera back just enough for Settings, Log and Custom to fit, whatever the window shape. A wide window looks the same as before.
- **Delete a logbook:** hover a spine on the shelf and click the trash can (right of the padlock), then DELETE. Esc keeps it. Its pin leaves the board too, and if it was the one on the desk, the newest logbook left takes its place. The folder goes to the system's recycle bin; if there is no recycle bin it is deleted for good. Code: `Shelf/DeletePopup.cs`, `Library.Delete`.
- **Bigger story paper:** clicking an achievement opens the paper almost as tall as the window. In split screen the stats card and polaroid sit beside it (`BoardOverlay.Layout()`).
- **The window follows the clock:** morning 6:00 to 11:00, noon 11:00 to 15:00, afternoon 15:00 to 19:00, night the rest. It fades to the next view by itself while the app is open. Hours: `Room/WindowView.cs`. Pictures: `assets/textures/window_*.png`, drawn by `tools/gen_textures.py`.
- Test run: `godot -- --bench --polish=desk` (or `log`, `shelf`, `board`), with `--win=960x1000` for split screen. Set `SHOTS` to an existing folder for the screenshots. `log`, `shelf` and `board` change the logbooks (`shelf` ends by deleting all of them), so they refuse to run without `--spare-folder`. Only add it with a spare user folder (on Linux: set `XDG_DATA_HOME`).

## Loria (Phase 4)

![The first visit](docs/loria/first_visit.jpg)

- **First visit:** the first time you sit down at the desk, Loria asks for your name and shows you the room. Click (or Enter / Space) = next, *Skip* or Esc = end. Later starts get one short greeting. To see the first visit again, close the app and delete `user://loria.json` (in Godot: *Project > Open User Data Folder*).
- **The phone (top right):** click it in any menu and Loria offers the tutorial of that menu. It rings the first time you open a menu and falls asleep after 3 minutes without you.
- **Tutorials:** the logbook, a finished logbook, Custom and its 4 tools, the bookshelf, the achievements board, and finishing a project. The rest of the screen gets dark and a yellow line goes around what Loria talks about. The box places itself where it covers that the least, also in split screen.
- **Small talk:** a line after 15 minutes without touching anything, and a message under the phone after 3 minutes of writing, then every 6 to 10 minutes. You can keep typing under it.
- **Settings:** a tour of the three tabs (see *Settings* below). Loria can be switched off there.
- **Library card:** the picture is Loria.

Change things here:

| What | Where |
|---|---|
| Everything Loria says, and the mood of each line | `Loria/LoriaScript.cs` |
| How each of the 18 moods moves | `Loria/LoriaPose.cs` (one short block per mood, plain sine waves) |
| When Loria talks (minutes) | the constants at the top of `Loria/LoriaGuide.cs` |
| What gets lit up in each menu | `Loria/HelpRects.cs` and `Loria/Main.Loria.cs` |
| The text box and the light | `Loria/LoriaBox.cs`, `shaders/loria_spotlight.gdshader` |

The drawings are the original sprites cut into parts (`assets/loria/loria_parts.png`, positions in `loria_rig.json`). Nothing is redrawn: the parts only move.

Test run: `godot -- --bench --loria=visit --spare-folder` (or `log`, `custom`, `shelf`, `board`, `finish`, `extras`, `timers`...; the list is in `Dev/LoriaShots.cs`), with `--win=960x1000` for split screen and `SHOTS` set to an existing folder. It changes the logbooks, so use a spare user folder (on Linux: set `XDG_DATA_HOME`).

## Settings (Phase 4.1)

![Graphics](docs/settings/graphics.jpg)

Click the Settings paper: the camera goes into the laptop, which is Loria's computer. Everything is saved right away in `user://preferences.json`, and each tab has a button that puts its page back to normal.

- **Graphics:** window mode, resolution, 30 or 60 frames per second, smooth edges, V-Sync, rest in the background (10 frames per second while you use another app), the view outside the window, and a frame counter. After a change of window mode or resolution you have 10 seconds to keep it, or it goes back by itself. In full screen the resolution changes how sharp the 3D room is drawn; the text stays sharp.
- **Shortcuts and Controls:** click a key and press the new one (keys, mouse buttons and the wheel). Up to 3 keys for each action. If a key is taken it asks whether to swap. A plain letter is refused in the logbook, because there it types. *Go back* always keeps at least one key.
- **Accessibility:** Loria on or off, a speaker that says what is under the mouse, 3 color blind modes, smallest text, less movement, simple letters, high contrast and a big mouse pointer.

![Reading a page out loud](docs/settings/read_out_loud.jpg)

**Reading out loud** (with the speaker on): the logbook toolbar gets a speaker button that reads the open pages, a finished logbook gets a *Read out loud* button, and a zoomed achievement gets *Read it out loud* for its story. **Ctrl+R** does the same. It reads sentence by sentence, and stops when you press it again or leave the page.

Good to know:

- The speaker uses the voice of your computer, so it is free and works offline. Windows and macOS have one. On Linux install `speech-dispatcher` and `espeak-ng`. Without a voice the words are still written at the bottom of the window.
- Smallest text and simple letters change the menus, never the pages of a logbook. A label with no space to grow stays smaller than the size you picked.
- The color modes also work in the color wheels, so the color you pick is the one you see on the page, and the name of the color is written under the wheel. They don't reach the operating system's file windows.
- With V-Sync on, a screen between 60 and 107 Hz sets the frame rate by itself. A second limit of 60 on top of it makes frames miss their turn (`Picture.SetSpeed`).

Change things here (`scripts/Settings/`):

| What | Where |
|---|---|
| Add or rename a shortcut, or its normal key | one line in `Groups` of `Shortcuts.cs`; it shows up in the menu by itself |
| Use a shortcut in the code | `if (Shortcuts.Hit(ev, "undo")) ...` and `Shortcuts.Label("undo")` to show its key |
| What is saved, and the normal values | `Prefs.cs` |
| The rows of the Graphics and Accessibility tabs | `SettingsScreen.Pages.cs` |
| The shortcuts tab and the keyboard picture | `SettingsScreen.Keys.cs`, `KeyboardPicture.cs` |
| Window, resolution, frame rate | `Picture.cs` |
| Colors for color blindness, high contrast | `shaders/comfort.gdshader` (one full-window pass, only there when it is on) and `Comfort.cs` |
| Reading a page or a story | `Speaker.Read`, `LogbookSession.WordsOn`, `Achievement.Words` |
| The color wheels: names and color mode | `ColorWords.cs` |
| What the speaker says in the drawn menus | `Says.cs` (buttons are read from their text or tooltip) |
| What Loria says on the computer | `Computer` and `ComputerTour` in `Loria/LoriaScript.cs` |

A new menu that draws its own text should use `this.Write(...)` instead of `DrawString(...)`: same arguments, and the letters follow the settings.

Test run: `godot -- --bench --settings=menu --spare-folder` (or `keys`, `access`, `use`, `write`, `looks`, `read`), with `--win` and `SHOTS` as above. It clicks through the real menu and prints *all good* or the problems. `--settings=speed` measures how much work each menu gives the processor. Use a spare user folder (on Linux: set `XDG_DATA_HOME`).

## Version 1.1

- **Writing:** numbered lists, selection over several pages, copy and paste of text and pictures, Tab columns, dashed lines, filled shapes, pen sizes, a small typo helper (English, Windows only), and a double click opens a picture.
- **The desk:** a 3D plant that grows with the days you open the app (`Room/PlantDays.cs`, `Room/WindowPlant.cs`), a stack of up to 3 logbooks tagged "frequent", the biggest at the bottom (`Shelf/DeskStack.cs`), and the name of the logbook over the Log button.
- **The board:** small achievements of the logbooks that are still open, on blue threads (`Achievements/BlueThreads.cs` finds free places for the notes). They are written on a note of the blue pad next to the board (`Achievements/NotePad.cs`). When the logbook is finished they become blue beads on the red thread.
- **GitHub and PDFs:** an entry that could not be uploaded waits, and the git menu sends it later. The same menu saves the PDFs in any folder (`Logbook/Export/EntryFiles.cs`).
- **Sync:** a tab of the Settings menu. All your computers share one folder of OneDrive, Google Drive or Dropbox; if two change the same logbook, both versions are kept. The rules are at the top of `Sync/SyncFolder.cs`.
- **Discord:** a tab of the Settings menu, off at first. Friends see what you are doing in the app, and the name of the logbook only if you allow it (`Discord/DiscordStatus.cs`).
- **Loria** has words for some moments of the logging menu (`LoriaScript.Moments`).

Tests: `-- --bench --spare-folder --v11=NAME`, where NAME is write, help, grid, github, desk, board, loria, sync or discord (add `--win=960x1000` for split screen). They change logbooks, so only run them with a spare user folder (another `APPDATA`).
