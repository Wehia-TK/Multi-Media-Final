# SceneSpeak

Build a 3D scene by describing it. Type or say "build a city at night" or "surround the table with chairs" and SceneSpeak interprets the sentence, finds a physically valid arrangement, and builds it. If it can't, it says why and leaves the scene unchanged.

![A city at night, built with "build a city" and "make it night"](docs/images/city_night.png)

- [Report: problem, architecture, algorithms, results, limitations](docs/REPORT.md)
- [Guide: every keyword and object](docs/GUIDE.md)
- [Design notes](docs/design.md)

## Paper, slides and demo

The hand-in files are in [Submission](Submission): the [paper](Submission/Paper.pdf), the [slides](Submission/Presentation.pptx), the [demo video](Submission/Demo.mp4) and the [team contributions](Submission/README.md#team). The `Unity_Project` folder that its README mentions is this repository. A [ready-to-run Windows app](https://github.com/Wehia-TK/Multi-Media-Final/releases/tag/v1.0) needs no Unity.

## Run it

**Windows app.** Open `Builds/SceneSpeak/SceneSpeak.exe`. Nothing to install. (The `Builds` folder isn't in Git; build it as below or share it as a zip.)

**From Unity**
1. Install Unity **6000.7.1f1** with Windows Build Support, through Unity Hub.
2. Clone this repository and add the folder in Unity Hub. The first import takes several minutes.
3. Open `Assets/SceneSpeak/SceneSpeak.unity` and press Play.

**Build the app.** In Unity choose *SceneSpeak > 3. Build Windows app*.

## Commands

The full list is in the app (F2 or **Guide**) and in [docs/GUIDE.md](docs/GUIDE.md): all keywords and all 216 objects. The most useful ones:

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

## Voice

Press **Speak** or F1 and say one command. The button shows the microphone level, and recording stops by itself when you pause. [Whisper](https://github.com/ggml-org/whisper.cpp) turns the recording into text on this computer, in about a second; nothing is sent anywhere. If Whisper can't start, the recogniser built into Windows takes over, with poorer results.

The Whisper model (190 MB) is too large for GitHub. After cloning the repository, download it once:

```powershell
powershell -ExecutionPolicy Bypass -File Tools\SpeechHelper\get-whisper.ps1
```

If it doesn't hear you:
- Watch the level on the button while you talk. If it doesn't move, check that Windows uses the right microphone under *Settings > System > Sound > Input*, and that desktop apps may use it under *Privacy & security > Microphone*.
- Speak close to the microphone. A headset works better than a laptop's built-in one.

If a command is misunderstood, look it up in `history.tsv` in `%USERPROFILE%\AppData\LocalLow\Multimedia Final Project\SceneSpeak`. It lists every command, how the AI reworded it and the result. The file stays on this computer and can be deleted at any time.

## AI assist (optional)

For wording the parser doesn't know, a language model can reword the sentence into a known command. The **AI** button chooses which one.

**On your own computer.** If it is installed, the app switches it on at launch. Nothing leaves the computer.

1. Install [Ollama](https://ollama.com).
2. Run `ollama pull qwen3.5:4b` (about 3.3 GB).

**Claude.** Press **AI** and enter your own API key from the [Claude Console](https://platform.claude.com); the account needs credit. Only sentences the app can't read completely or refuses are sent to Anthropic, with a short description of the scene and the object list. Anthropic keeps them for 30 days, which this model requires. If Claude Opus 5.6 declines a request, another Claude model answers it. The key is encrypted for your Windows account and stored outside this folder, so it isn't shared with the project.

## Reproduce the evaluation

Press **Benchmark** in the app, or run:

```powershell
.\Builds\SceneSpeak\SceneSpeak.exe -benchmark
```

Add `-model` to include the local model, which takes a few minutes more. The benchmark and the tour below never use a Claude key; to measure Claude, press **AI**, **Claude** and then the *Measure* button (under $1). Results are written as CSV files plus `summary.txt` to `%USERPROFILE%\AppData\LocalLow\Multimedia Final Project\SceneSpeak\Benchmark`. The measured results used in the report are in [docs/results](docs/results).

The new phrasings and the door sentences (report, section 5.2) are measured by two small separate programs, which need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Without the model (leave out `model` in the first, write `plain` instead in the second) they take a few seconds; with it, Ollama must be running.

```powershell
dotnet run --project Tools\NewPhrasings -- Tools\NewPhrasings\set_c.json new_results.csv model
```

```powershell
dotnet run --project Tools\DoorPhrasings -- Tools\DoorPhrasings\set_e.json model door_results.csv
```

To retake the screenshots and frame rates:

```powershell
.\Builds\SceneSpeak\SceneSpeak.exe -demo docs\demo.txt
```

Automated tests: *Window > General > Test Runner > EditMode > Run All*.

## Project layout

| Path | Contents |
|---|---|
| `Assets/SceneSpeak/Core` | Parser, scene engine, spatial solver, benchmark. Plain C#, no Unity dependency |
| `Assets/SceneSpeak/App` | Rendering, camera, interface, voice, saving |
| `Assets/SceneSpeak/Editor` | Scene builder, model check, Windows build |
| `Assets/SceneSpeak/Tests` | Automated tests |
| `Assets/SceneSpeak/App/Resources/Shaders` | Materials, ground, water, sky, particles and screen effects |
| `Tools/build_models.py` | Blender script that generates the 3D models |
| `Tools/NewPhrasings` | Writes and measures new phrasings of 18 goals |
| `Tools/SpeechHelper` | Offline speech recogniser (source and build script) |

To regenerate the models: `blender -b --factory-startup -P Tools/build_models.py -- Assets/SceneSpeak/App/Resources/Models`

## Credits

- [Unity](https://unity.com) 6 with the Universal Render Pipeline, Input System and UI Toolkit.
- [Blender](https://www.blender.org) 4.3, used to generate the models. They are original; no third-party models or textures are used. Trees, bushes and grass are generated by the app.
- [Inter](https://github.com/rsms/inter) typeface, SIL Open Font License 1.1.
- [whisper.cpp](https://github.com/ggml-org/whisper.cpp) 1.9.2 and OpenAI's Whisper `small.en` speech model, both MIT License. Windows speech recognition (`System.Speech`) is the fallback.
- [Ollama](https://ollama.com) and the Qwen 3.5 4B model (optional, not included).
- The source code was generated by Claude (Anthropic), an AI assistant, under the team's direction. Claude also ran the automated tests and benchmarks and drafted the documentation.
