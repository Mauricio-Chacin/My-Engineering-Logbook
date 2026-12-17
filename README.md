# My Engineering Logbook

> A stylized, semi-game desktop app for keeping an engineering logbook, built with Godot and C#.

**Status: early design phase.** No code yet. Right now this repo holds the design: the color palette and a mockup of the intro screen. Everything below describes what the app is *meant* to become, not what it already does.

<img width="1920" height="1080" alt="image" src="https://github.com/user-attachments/assets/3e116ad7-1796-4bc4-9e36-a0e044c6b34f" />

---

## Why this exists

I keep my engineering work in paper logbooks, and paper keeps letting me down in small, annoying ways:

- **I forget it at home.** The day I need to log something is always the day the logbook stays on my desk.
- **It takes space in my backpack.** One more heavy thing next to the laptop.
- **It is append-only.** Good logbook practice says you never erase or tear out a page; you cross out and keep writing. That's the right rule, but on paper it makes mistakes messy and pages hard to keep organized.
- **It costs money.** Proper bound logbooks aren't cheap, and you go through a lot of them.
- **Sketches and measurements are part of the job.** I still want to draw diagrams and record numbers, not just type text.

So the goal is a digital logbook that keeps the good parts of paper (append-only honesty, sketches, measurements, the feeling of a personal notebook) and removes the bad ones.

## What it will be

It is not a plain notes app. It is a **semi-game**: you open it and you are standing over your own engineering room, seen from above.

| Where | Opens |
|---|---|
| **The desk** (front, under the big window) | Your workstation: write today's entry, with laptop, cutting board and the open logbook |
| **The cork board** (left) | Achievement roadmap: photos of milestones connected by string |
| **The bookshelf** (right) | Your past logbooks, one book per logbook |

Every logbook session is treated like a **trip toward a new achievement**, which is why the look is based on vintage travel posters and postcards.

### Intro screen

1. The app opens on the top-down room for about 2 seconds, with nothing on top of it.
2. The title **"My Engineering Logbook"** appears beside the room, never covering it.
3. A date stamp in the top-left corner shows today's day and month (for example *Dec 16*). It updates automatically.

## Art direction

- **Inspiration:** public-domain vintage travel posters (1920s to 1950s style), especially the Château Tongariro / New Zealand National Park poster for its color contrast. The art is original; it does not copy any artist or poster.
- **3D style:** cel shading, simple shapes, bold flat colors, dark outlines.
- **Palette:** 15 colors sampled from the poster. See [`design/palette.png`](design/palette.png).

<img width="1600" height="1040" alt="image" src="https://github.com/user-attachments/assets/b6d54e61-1e07-4982-927c-48412f8562d8" />

## Tech stack, and why

- **[Godot 4](https://godotengine.org/)**: free and open source (MIT), lightweight, and well optimized. I also like the idea of showing that good-looking, polished apps can be made with free tools.
- **C#**: Godot supports it as a first-class language. My background is **C**, so C# is new to me. The syntax will feel familiar (braces, types, `if`/`for`/`while`), and the new parts to learn are classes, garbage collection, and how Godot's nodes and scenes work.

## Goals for the code

1. **Clean and maintainable.** Small scripts, clear names, one job per class. Someone (including future me) should be able to read it.
2. **Fast and reliable.** Quick start-up, low memory, no stutter. It should never lose an entry.
3. **Good UI/UX.** Pretty, but also obvious to use. The room is the menu.
4. **Built in only a few prompts.** I want to see how far careful planning plus a small number of well-written prompts can go.

## How I'm using Claude

I'm being open about this: this project is built together with **Claude** (Anthropic's AI assistant).

- **I decide** the idea, the design, the sketches, the mood board and what the app should feel like.
- **Claude helps** turn that into code and art: extracting the palette, making mockups, writing Godot/C# code, and explaining the C# and Godot concepts I don't know yet, coming from C.
- **I review** each step before moving on. The mockup in this repo exists to check that Claude and I have the same picture in mind *before* any Godot files are created.

The work goes in phases, and each phase starts from a written prompt describing what I want:

- [x] **Phase 1:** Overall design and mood board
- [x] **Phase 2:** Choose engine and palette, design the intro screen (mockup)
- [ ] **Phase 3:** Godot project setup and the 3D room
- [ ] **Phase 4:** Desk / logbook entry screen
- [ ] **Phase 5:** Bookshelf and achievement board

(Later phases are a rough plan and will probably change.)

## Repository layout (so far)

```
design/
  palette.png         Color palette reference
  palette.html        Source for the palette image
  intro_mockup.png             Intro screen mockup, final state (room + title)
  intro_frame1_room_only.png   The first 2 seconds: room only
  intro_hotspots.png           The three clickable areas highlighted
  intro_mockup.html            Open in a browser to see the 2-second reveal and hover hotspots
  fonts/                       Fonts used by the mockup (SIL Open Font License)
  src/                         Small script that generates the mockup HTML
README.md
```
# My Engineering Logbook (Godot project)

Phase 2.3: first Godot build. The intro (top-down room, title, date, *press any
key to start*), the camera move to the desk, and the three floating paper
buttons. Built with **Godot 4.8 (.NET / C#)** and the **Compatibility**
renderer, which is the lightest renderer and runs on older laptops.

<img width="1280" height="720" alt="image" src="https://github.com/user-attachments/assets/de64bbcd-630c-45d9-b9f4-cf115ea52d37" />

<img width="1280" height="720" alt="image" src="https://github.com/user-attachments/assets/62cf0db3-162d-4b6b-a94a-3de046610c72" />


## Run it

1. Install the **.NET SDK 10** (Godot 4.8 needs it) and **Godot 4.8 .NET**.
2. Open Godot, *Import*, and pick `project.godot`.
3. Press **F5**. Any key, click or tap starts the move to the desk.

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
shaders/toon.gdshader      Two-tone cel shader with palette-tinted shadows
assets/
  models/*.glb             Low-poly models (desk, logbook, cork board + placeholders)
  textures/*.png           Flat 2D cards: floor, rug, window landscape
  ui/buttons/*.svg         The approved paper buttons (title text is a Label3D on top)
  fonts/                   Abril Fatface, Fraunces, Jost (all SIL Open Font License)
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
- **Toon look.** Models are authored with plain palette colors. At start-up
  `ToonMaterials.Apply()` swaps them for `toon.gdshader`: one hard light/shadow
  step, with a purple-grey tint in the shadows instead of grey.

## Performance budget

| Model | Triangles | Draw calls (one per color) |
|---|---|---|
| Desk | 340 | 6 |
| Logbook | 252 | 4 |
| Cork board | 492 | 10 |
| Whole room, all placeholders | about 3,400 | about 60 |

Only one light (the sun) casts shadows.

## Regenerating assets

```
pip install trimesh numpy scipy pillow
python3 tools/gen_models.py   assets/models
python3 tools/gen_textures.py assets/textures
```

Recording a video of the intro: `sh tools/record_intro.sh` (writes PNG frames
to `recordings/`).


## Credits

- Idea, design and sketches: **Mauricio**
- Color inspiration: the vintage *Château Tongariro, National Park, New Zealand* travel poster
- Fonts in the mockup: Abril Fatface, Josefin Sans, Pacifico (SIL Open Font License)
- Built with help from Claude


