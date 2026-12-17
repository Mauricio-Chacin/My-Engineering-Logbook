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

## Credits

- Idea, design and sketches: **Mauricio**
- Color inspiration: the vintage *Château Tongariro, National Park, New Zealand* travel poster
- Fonts in the mockup: Abril Fatface, Josefin Sans, Pacifico (SIL Open Font License)
- Built with help from Claude


