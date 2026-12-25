# SceneSpeak

A Unity application that builds and edits a 3D scene from typed or spoken English. Type or say "build a city at night" or "surround the table with chairs": the app interprets the sentence, finds a physically valid arrangement and builds it. If it can't, it says why and leaves the scene unchanged.

![A city at night](Results/screenshots/city_night.png)

## Team

| Name | ID | Contribution |
|---|---|---|
| Yehia Tarek | 221001797 | Responsible for voice input, the AI fallback and evaluation. Directed the development, tested the application, and ran the live voice sessions that exposed the door-facing and word-repair errors. |
| Ibrahim Mohamed | 221004567 | Responsible for 3D graphics: models, procedural geometry, shaders, lighting, weather and rendering performance. |
| Martin Medhat | 221006481 | Responsible for language interpretation: the command parser, vocabulary, typo correction, ready-made scenes and the built-in guide. Recorded the demonstration video. |
| Kareem Islam Yakout | 221005088 | Responsible for the scene engine and spatial solver: object placement, relationships, roads, junctions, doors and city layout. |

## Package

| Path | Contents |
|---|---|
| `Paper.pdf` | Scientific report, IEEE two-column layout |
| `Presentation.pptx` | Slides, with speaker notes |
| `Demo.mp4` | Demonstration of the working app |
| `Unity_Project/` | Complete Unity project, with `Tools` and `docs` |
| `Assets/` | List of assets, their licences, and how to get or regenerate them |
| `Results/` | Measurements, screenshots and the detailed report |

**On GitHub** there is no separate `Unity_Project` folder: the repository itself is the Unity project, so read `Unity_Project` as the top folder. The Whisper model has to be fetched once there (see `Assets/README.md`).

## Requirements

- Unity **6000.7.1f1** with Windows Build Support
- Windows 10 or 11, 64-bit. Voice input works on Windows only
- A microphone, for voice. Everything can also be typed
- Optional: Ollama with `qwen3.5:4b`, for wording the rules don't know

## Install and run

1. In Unity Hub choose *Add > Add project from disk* and select `Unity_Project`. The first import takes several minutes.
2. Open `Assets/SceneSpeak/SceneSpeak.unity` and press Play.
3. Type a command and press Enter, or press **Speak** (F1) and say one.

To make a Windows app, choose *SceneSpeak > 3. Build Windows app*. It is written to `Unity_Project/Builds/SceneSpeak`.

**Optional language model.** Install [Ollama](https://ollama.com) and run `ollama pull qwen3.5:4b`. The app switches it on at launch if it finds it. The **AI** button turns it off, or switches to Claude, which needs your own API key and an account with credit. No key is included.

## Commands

The full list is in the app (F2 or **Guide**) and in [Unity_Project/docs/GUIDE.md](Unity_Project/docs/GUIDE.md): all keywords and all 216 objects. The most useful ones:

| Task | Examples |
|---|---|
| Whole scenes | `build a city`, `make a park`, `set up a living room`, `build an intersection` |
| Add | `add a table`, `three small red cubes`, `add six trees in a circle` |
| Place | `put a lamp on the table`, `add a plant between the sofa and the table`, `add a chair 2 meters to the left of the table` |
| Arrange | `surround the table with chairs`, `stack four cubes`, `line up five cones`, `scatter some rocks`, `fill the room with trees` |
| Act | `flip the table`, `knock over the lamp`, `swap the table and the sofa`, `replace the car with a truck` |
| Streets | `add a ten floor building behind the street`, `add three buildings with different floor levels`, `line the street with trees`, `put a bus on the street`, `add three street lights behind the street`, `extend the road so it's a very long road`, `make the road 30 meters long`, `put the buildings on both sides of the road`, `move the house across the street` |
| Move, turn | `move the table 2 meters left`, `rotate the chair 45 degrees`, `make the chair face the tv` |
| Doors | `make the building doors face the street`, `put a bush on each side of the door`, `add a walkway to every house`, `which way is the house facing`, `rotate houses 1 to 3 so their doors face the road` |
| Big cities | `build a city with 100 buildings with cars and stuff`, `add 40 trees around the lake` |
| Lanes, surface | `make the road 4 lanes wide`, `make the road a dirt road`, `add bike lanes to the road`, `make the road 200 meters long` |
| Landscape, history | `add a lake`, `add a waterfall behind the lake`, `add a castle on a hill`, `build a medieval village`, `build a pirate cove` |
| Into the ground | `sink the building 3 meters`, `raise the building back up` |
| Tidy up | `organize the city`, `line the houses up along the road` |
| Change | `make the table bigger`, `paint the lamp blue`, `make the building 12 floors` |
| Combine | `move and rotate that building and duplicate it on both sides of the main road having a walkway up to each building with streetlights on each side of the walkway` |
| Crossings | `add another road crossing it`, `add 4 tall buildings, one on each corner`, `put traffic lights at the intersection` |
| Camera | `zoom in`, `show me the city from above`, `focus on the red car` |
| Time, weather, ground | `make it night`, `make it sunset`, `let it rain`, `make it snow`, `foggy weather`, `clear sky`, `make the ground sand` |
| Remove, copy | `delete all the chairs`, `delete everything except the table`, `duplicate the sofa` |
| Session | `undo`, `redo`, `clear the scene`, `save as demo`, `load demo`, `help` |
| Chain | `build a city at night`, `add a table with a lamp on it, then add two chairs and make the lamp red` |

"It" and "them" mean the last thing you mentioned or clicked. With several chairs, use a number ("chair 2"), a colour or a position; **Names** shows each object's name.

**Edit by hand:** left-drag moves an object with everything that stands on it. While holding it, the wheel turns it. Shift and dragging up or down changes its height: down slides it into the ground, up brings it out again, and a building that is already all the way up gets more floors. If you let go where there is no room, it goes to the nearest free place. Clicking an object also shows buttons for turning, height, size, copying and deleting. Esc cancels a drag, and **Undo** takes back the whole movement.

**Mouse:** right-drag orbits, middle-drag pans, the wheel zooms, left-click selects "it". **Keys:** Enter runs, Up and Down recall commands, F1 starts or stops listening.

**Walk inside** (or `let me walk around`) puts you in the scene at eye level. W A S D moves, the mouse looks around, Esc returns. The command box ignores the keyboard while you walk; press Enter to type a command. Buildings are closed.

**Quality** switches between low, medium and high. The app starts on medium with Intel graphics and on high otherwise.

## Architecture

```
 typed text --\                                          /--> SceneView (models, shaders, animation)
               >-> CommandParser -> SceneEngine -> SceneState
 voice -------/        ^   |          |     ^             \--> interface (messages, names, timing)
                       |   v          v     |
                 LlmRewriter      SpatialSolver <-> RelationChecker
                 (optional)
```

| Folder in `Unity_Project/Assets/SceneSpeak` | Contents |
|---|---|
| `Core` | Parser, scene engine, spatial solver, benchmark. Plain C#, no Unity dependency |
| `App` | Rendering, camera, interface, voice, saving |
| `App/Resources/Shaders` | Materials, ground, water, sky, particles and screen effects |
| `Editor` | Scene builder, model check, Windows build |
| `Tests` | 336 automated tests |

- **Parser:** turns a sentence into structured commands. Words it can't use are reported, never dropped silently.
- **Scene engine:** finds the objects a phrase refers to and runs each sentence on a copy of the scene, so a failure changes nothing.
- **Spatial solver:** generates candidate positions, sorts them by cost and takes the first that satisfies the relationship, is supported, is inside the area and overlaps nothing.
- **Language model:** may only reword a sentence. Its answer goes through the same parser and solver.

## Reproduce the results

Build the Windows app first, then open PowerShell in `Unity_Project`.

**Benchmark** (command success, spatial consistency, latency). Add `-model` to include the local language model:

```powershell
.\Builds\SceneSpeak\SceneSpeak.exe -benchmark
```

The results are written to `%USERPROFILE%\AppData\LocalLow\Multimedia Final Project\SceneSpeak\Benchmark`. Compare them with `Results/measurements`. Success and consistency should match exactly; times depend on the computer.

**Screenshots and frame rates.** The script writes to `docs\images`, so create that folder first:

```powershell
mkdir docs\images
```

```powershell
.\Builds\SceneSpeak\SceneSpeak.exe -demo docs\demo.txt
```

**New phrasings and door sentences** (need the .NET 10 SDK; leave out `model`, or write `plain` in the second, to run without Ollama):

```powershell
dotnet run --project Tools\NewPhrasings -- Tools\NewPhrasings\set_c.json new_results.csv model
```

```powershell
dotnet run --project Tools\DoorPhrasings -- Tools\DoorPhrasings\set_e.json model door_results.csv
```

The paper gives the first result on each set, before anyone had read its sentences: 45 of 72 for set C and 13 of 48 for set E by the rules alone. The rules were improved afterwards, so the final code gives 46 of 72 and 30 of 48.

**Automated tests:** *Window > General > Test Runner > EditMode > Run All*.

The voice measurements used synthetic Windows voices at five levels; the scripts that mixed the recordings are not part of the package. `Results/measurements/voice.csv` has the figures.

## Known limitations

English only, a fixed catalogue of 216 object types, no walls or enterable buildings, and unfamiliar wording is sometimes carried out wrongly (Undo reverses it). Voice was tested with synthetic voices and one real speaker. See `Paper.pdf` and `Results/Detailed_Report.md`.

## Credits

- [Unity](https://unity.com) 6 with the Universal Render Pipeline, Input System and UI Toolkit
- [Blender](https://www.blender.org) 4.3, used to generate the models. No third-party models or textures
- [Inter](https://github.com/rsms/inter) typeface, SIL Open Font License 1.1
- [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and OpenAI's Whisper `small.en` model, MIT License
- [Ollama](https://ollama.com) and Qwen 3.5 4B, optional and not included
- The source code was generated by Claude (Anthropic), an AI assistant, under the team's direction. Claude also ran the automated tests and benchmarks, drafted the paper and helped with the slides. Slide 18 has the full breakdown
