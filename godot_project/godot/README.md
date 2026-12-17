# My Engineering Logbook (Godot project)

Phase 2.3/2.4: first Godot build, with the 2.4 corrections. The intro (top-down room, title, date, *press any
key to start*), the camera move to the desk, and the three floating paper
buttons. Built with **Godot 4.8 (.NET / C#)** and the **Compatibility**
renderer, which is the lightest renderer and runs on older laptops.

![Intro](docs/shot_1_intro.png)
![Desk view](docs/shot_3_desk.png)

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
  models/*.glb             Low-poly models: desk, logbook (closed + open), cork board,
                           plant, and placeholders (laptop, cutting board, chair, shelf)
  models/*_0.png           Each model's color texture (UV atlas). Edit it to recolor the model
  textures/*.png           Flat 2D cards: floor, rug, window landscape, postcard paper,
                           postage stamp and date stamp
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
