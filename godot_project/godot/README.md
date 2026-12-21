# My Engineering Logbook (Godot project)

Phase 2.5: the **Log** button now opens the logbook (see *The logbook* below).
Earlier phases: the intro (top-down room, title, date, *press any
key to start*), the camera move to the desk, and the three floating paper
buttons. Built with **Godot 4.8 (.NET / C#)** and the **Compatibility**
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
**Use this repository**. The token is stored encrypted (Windows: DPAPI, tied to
your Windows account; Linux/macOS: encrypted with a key tied to this machine),
never in settings.json. *Sign out* deletes it. Only the PDFs are committed.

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
shaders/toon.gdshader      Two-tone cel shader with palette-tinted shadows
assets/
  models/*.glb             Low-poly models: desk, logbook (closed + open), cork board,
                           plant, and placeholders (laptop, cutting board, chair, shelf)
  models/*_0.png           Each model's color texture (UV atlas). Edit it to recolor the model
  textures/*.png           Flat 2D cards: floor, rug, window landscape, postcard paper,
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
- **Done a logbook:** hover a spine on the shelf; the brass padlock ("DONE" ribbon) sits right of the star. Click it → "Finish this logbook?" → LOCK & CONTINUE. The book gets a brass clasp on its spine, opens read-only forever (no toolbar, no saving, opens on its first page), Custom is greyed out ("finished logbook"). Nothing is ever deleted.
- **Story + polaroid (PinFlow):** the camera turns to a clear desk. Step 1: one logbook sheet with the 4 prompts (What is it? / What did you learn? / Problems you overcame / Anything else?) and the normal toolbar minus DONE, zoom and git; CONTINUE. Step 2: drop or choose a photo (PNG/JPG), fit it (zoom, rotate, drag), type the title on the polaroid base. **Pin It!** lights up once it has a photo and a title: paper and polaroid fly off, the chair turns to the board and the pin drops on. Esc during the flow = finish later (click the padlock again to resume).
- **The board:** click the Achievements paper on the cork board. "My Achievements" plaque with the year and ‹ › arrows (each year is a fresh board; years with pins only). Each achievement = story paper + polaroid held by a red pin; the pins are joined by a red thread drawn as a sine wave: more pins = more cycles, amplitude = logbook page count, phase = month of the first pin (`SineThread.cs`). Hover = lift + title tag; click = zoom on paper, stapled polaroid and the Logbook Stats card (entries, pages, longest logging streak, times "problem" was written, pinned-on date) with **Read the logbook**. Esc goes back; D / Esc leaves the board.
- **Exit:** the Exit paper on the back door saves everything, opens the door onto daylight and closes the app. Closing the window saves too.
- Saved in `user://logbooks/NNN/achievement.json`, `story.json`, `story.png`, `polaroid.png`; `library.json` gains `Locked` and `PinnedOn`.
- Code: `scripts/Achievements/` (BoardScreen = 3D board and camera, BoardCanvas = the board drawn in a SubViewport, BoardOverlay = plaque / zoom / stats, PinFlow, FinishPopup, AchArt, SineThread, Achievement).
- Test run: `godot -- --bench --achievements --empty` seeds 10 logbooks, walks the whole flow and saves screenshots to /tmp/ach_*.png.
