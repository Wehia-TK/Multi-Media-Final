# SceneSpeak: building structured 3D scenes from language

Multimedia final project, December 2026. Team: Yehia Tarek (221001797), Ibrahim Mohamed (221004567), Martin Medhat (221006481) and Kareem Islam Yakout (221005088).

## 1. Problem

Arranging a 3D scene normally means learning an editor: finding assets, dragging handles, typing coordinates. People describe scenes differently: "a table with a lamp on it and four chairs around it". Turning that sentence into a scene raises two problems:

1. **Interpretation.** Which objects, how many, and which existing object is "it" or "the chair"?
2. **Placement.** Language gives relationships, not coordinates. "Left of the table" allows countless positions, and most are bad: overlapping, floating, or outside the room.

**Objectives**
- Interpret typed and spoken commands for creating and editing scenes.
- Convert relationships into positions that satisfy them and are physically valid.
- Keep relationships true when the scene is edited.
- Build whole scenes, from a living room to a city street, with time of day and weather.
- Show them with real-time lighting and materials that suit the scene.
- Refuse invalid commands with a useful reason and no side effects.
- Measure success rate, spatial consistency and latency.

**Expected output.** A Windows application in Unity that turns commands into an editable 3D scene, and an evaluation anyone can rerun.

![A city built with "build a city" and "make it night"](screenshots/city_night.png)

## 2. Architecture

```
 text ----\                                             /--> SceneView (models, animation)
           >-> CommandParser -> SceneEngine -> SceneState
 voice ---/         ^            |      ^               \--> interface (messages, names, timing)
                    |            v      |
          LlmRewriter (optional) SpatialSolver <-> RelationChecker
```

| Part | Responsibility |
|---|---|
| `Lexicon`, `CommandParser` | Text to typed tokens to structured commands |
| `SceneEngine` | Finds the objects a phrase refers to, applies commands as transactions, undo and redo |
| `SpatialSolver` | Finds the best valid position for a relationship |
| `RelationChecker` | Decides from geometry alone whether a relationship holds |
| `Everyday`, `Kin` | Everyday phrasing to plain commands; what to offer instead of an unknown object |
| `Recipes`, `Ambience` | Ready-made scenes; time, weather and ground |
| `LlmRewriter`, `ClaudeRewriter` | Optional: reword a rejected sentence into the command language |
| `Guide`, `GuidePanel` | The list of keywords and objects, in the app and as [GUIDE.md](../Unity_Project/docs/GUIDE.md) |
| `Walker`, `Footing` | Walking through the finished scene |
| `EngineHands` | Moving, turning, raising and lowering objects with the mouse |
| `SpeechFix` | Repairs words that were misheard, using what is in the scene |
| `Builder3D` | Meshes made at run time: roads with any number of lanes, buildings with any number of floors |
| `SceneView`, `Nature`, `Atmosphere`, `Fx` | Models, generated plants, sky and weather, particles |
| `ScreenEffects`, `PlanarMirror`, `Shaders/` | Lighting, shadows, reflections and post-processing |
| `VoiceInput`, `SpeechGate`, `SpeechHelper.exe` | Recording, speech detection, offline recognition |
| `AppController` | Interface, demo runner, benchmark runner |

There are 216 object types and 47 ready-made scenes. The core (`Assets/SceneSpeak/Core`) is plain C# without Unity references, so it can be tested without opening a scene.

## 3. Algorithms

### 3.1 Interpreting commands

**Tokenising.** The longest known phrase wins, so "to the left of" is one relationship and "left" alone is a direction. Unknown words of four letters or more are corrected if exactly one vocabulary word is within one edit (two for long words). If two are equally close, as with "char" (chair or car), the word is rejected and both are suggested.

**Parsing.** A recursive-descent parser reads clauses joined by conjunctions. A clause without a verb repeats the previous one, so "add a table and two chairs" works. Leftover words are never dropped silently: they are an error or, when the rest of the sentence is clear, they are reported. "Add a house with a red roof" adds the house and says that single parts of a building can't be changed.

**References.** "The chair" is resolved by type, colour, number, order, size and location ("the chair to the left of the table"). If several match, the object being discussed is used; otherwise the app lists the options. "It" is the last object mentioned or clicked. In "put a lamp on it and a book on it", the second "it" can't be the lamp, since nothing rests on a lamp, so the search moves back to the table.

**Everyday phrasing.** Before parsing, rewriting rules turn common phrasing into plain commands: "the table is too small, make it bigger" becomes "make the table bigger", and "in the backyard" becomes "behind the house".

**Doors and facing.** Every model has a front, and for a building that is its door. "Make the doors face the street", "turn the houses so their entrances point at the road" and "the houses are facing the wrong way" all turn the buildings, and each faces the nearest stretch of road squarely, not its centre point. The door is also a place: things can stand at it or on either side of it, a walkway ends there, and "which way is the house facing" is answered in words. Seats look at a television or a fireplace, and desks at a whiteboard. "Organize the city" lines the buildings up on both sides of the main road.

**Combined sentences.** One sentence can hold several operations and a description of the result. The sentence below moves a building, turns it, copies it to the other side of the road, adds a walkway from each door to the road and lines the walkways with streetlights:

> move and rotate that building and duplicate it on both sides of the main road having a walkway up to each building with streetlights on each side of the walkway

![The result of the sentence above](screenshots/combined.png)

Each clause becomes an ordinary command. The difficult part is what "it", "each" and "the walkway" refer to. "Each building" means the ones made in this sentence, and a "that" at the start is carried through the clauses that follow.

**Actions and scenes.** Verbs such as "surround", "stack", "line up", "scatter", "fill", "flip", "knock over" and "swap" map to a small set of operations: a layout, a pose or an exchange of positions. A ready-made scene is a list of ordinary commands, solved in an empty scratch scene and then placed as one block, so it obeys the same rules as anything typed by hand.

| `surround the table with chairs` | `flip the table` |
|---|---|
| ![Chairs around a table](screenshots/surround.png) | ![The table upside down](screenshots/flip.png) |

What stood on the table falls to the floor when it is flipped.

### 3.2 Spatial solver

This is the main technical contribution. Placement is a constrained optimisation solved by generate-and-test:

1. **Generate** candidates for the relationship. "On" samples a 21 x 21 grid over the surface, "left of" samples distances and sideways offsets, "between" samples along the connecting line, and "around" tries equal angles and equal spacing along the perimeter. A group too large for one ring gets several.
2. **Score** each one: distance from the ideal gap, misalignment and crowding.
3. **Test** in order of cost against four hard constraints: the relationship holds, the object is supported, it is inside the room, and it overlaps nothing.

Because candidates are tried cheapest first, the first valid one is the best of those sampled. If none is valid, the command is refused with the reason.

Several objects beside a road are spaced evenly along it, so "add three street lights behind the street" gives a lit street and not a cluster. Roads can be made longer without getting wider; they slide along when one end has no room left. Two roads that cross form a junction, and objects can be placed on its corners.

**Lanes.** A road has 1 to 24 lanes of 3.4 m each, pavements and, if wanted, cycle lanes. Every road vehicle is narrower than a lane, and the solver only accepts positions in the middle of one, facing the way that lane goes. When a road gets wider, everything beside it moves back by the same amount and the walkways are laid again. When a road is full or too short, it gets longer.

![A road with four lanes and cycle lanes](screenshots/lanes.png)

**Large scenes.** The build area is 500 x 500 m and holds up to 4,000 objects. "Build a city with 100 buildings" lays out blocks, streets, junctions, walkways and traffic with the same placement checks as a single command. Distances are checked in expanding rings around the wanted place, so a free position nearby is found without testing the whole area.

"In front of" follows the object's own front when it has one, such as a house or a sofa, and the viewer's direction otherwise. If the spot right beside something large is taken, the next free place in the same direction is used and the app says so.

**Collision** uses oriented boxes and the separating-axis test. An object can have several boxes: a table is a top and four legs, so things fit underneath it, and a tree is a trunk and a crown. The Blender models are generated to the same dimensions, so what is drawn matches what is tested. Flat things such as rugs and roads may have objects on them, but buildings, trees and tents may not overlap a road or a pond unless the user puts them there. An earlier version left that rule out, and buildings could be moved into the street.

### 3.3 Keeping relationships during edits

Each object remembers what it rests on and which relationship placed it. When something moves, turns or changes size, its dependants are visited, supports first. Each tries to keep its offset, turning with its support. If that breaks a constraint, it is solved again. If no solution exists, the whole command is refused.

### 3.4 Invalid commands

Each utterance runs on a copy of the scene that replaces the original only if every part succeeds, so a failure can never leave a half-applied change.

| Failure | Example | Response |
|---|---|---|
| Not understood | "what is the weather like" | Asks for a command verb |
| Unknown object | "add a unicorn" | Says so, offers similar objects it does have |
| Partly possible | "add a chair, a unicorn and a lamp" | Adds the chair and the lamp, reports the rest |
| Missing reference | "delete the sofa" with no sofa | Says it can't be found |
| Ambiguous reference | "delete the chair" with two | Lists them by name and colour |
| Impossible placement | "put a car on the table" | Explains that it is too big |
| No space | "put 30 cubes on the table" | Says there isn't room |
| Invalid value | "add 5000 chairs" | States the limit |

![Error messages](screenshots/errors.png)

### 3.5 Optional language models

**On this computer.** A rejected sentence is sent to a model running on the same computer (Qwen 3.5 4B in Ollama). It may only reply with text in the app's own command language, which goes through the same parser and solver. It can therefore misread a request, but it can't produce an invalid scene. Its answer is checked before use: a step that builds a whole new scene or deletes everything is dropped unless the sentence asks for it, and object numbers it left out are put back. The model gets fewer than half of the processor's threads; with all of them, the app fell to about 3 frames per second while it was thinking.

**Claude.** Users who enter their own Anthropic API key can use Claude Opus 5.6 instead. The request contains the sentence, a short description of the scene and the object list, and the reply must follow a JSON schema that only allows commands. The same parser and solver then check it. Unlike the local model, Claude is also asked when the app ignored part of a sentence, and when it refused one because something is missing, doesn't fit or isn't possible. It then gets the reason and is told to answer nothing if the reason is right. The key is encrypted for the Windows account (DPAPI), stored outside the project, and refused if someone types it into the command box. The connection uses plain HTTPS, because the official C# SDK is a NuGet package, which Unity doesn't install by itself. Its accuracy with a real key is in section 5.2. The benchmark and the scripted tour never use the paid service.

### 3.6 Voice

1. **Detection.** Each 20 ms block is compared with the quietest recent level, not with a fixed loudness, so quiet microphones work. Recording stops after a 1.1 s pause.
2. **Cleaning.** Spectral subtraction removes steady background noise, and the silence around the sentence is cut.
3. **Recognition.** Whisper (`small.en`, compressed to 190 MB) transcribes the recording on the processor. It is given a short text with the words that are likely right now: common commands and the objects in the scene. It normally examines a 30 second window; commands are short, so the app uses about 10 seconds, which took 1.3 s instead of 4.1 s per sentence with no loss of accuracy in our test.
4. **Repair.** Whisper writes down real words, but not always the right ones: "road" came back as "load", "ropes", "boat" and "roots". If a spoken sentence doesn't work as it stands, words are swapped for similar-sounding ones that fit the command and the scene, and the first version that works is run. Sentences that delete something are never repaired, and neither are ordinary words the app has no object for, such as "army" or "square"; section 5.4 explains why.
5. **Fallback.** If Whisper can't start, the recogniser built into Windows is used. It returns several candidates, and the first that works as a command is run.

The Windows recogniser was our first choice, guided by a grammar of command shapes. In our own use it failed badly: one of us said "extend the road so it's a very long road" and it returned "draw the gold stool with some low emerald oaks". The grammar had no rule for extending a road, so it forced the sound into a sentence it did know, and that sentence was a valid command. Whisper has no such grammar and writes down what it hears.

### 3.7 Walking inside

"Walk inside" puts the user at eye level in the finished scene (W A S D and the mouse). The walker uses the same collision boxes as the solver: it goes around furniture and walls, steps onto pavements and bridges, and climbs stairs. Buildings are closed. Commands still work while walking, and "in front of me" then means where the user is looking.

| Walking through a town at sunset | The guide |
|---|---|
| ![Walking](screenshots/walking.png) | ![Guide](screenshots/guide.png) |

### 3.8 Editing by hand

Objects can also be dragged with the mouse, turned with the wheel, and raised or lowered with Shift. These gestures use the same rules as commands: what stands on an object comes along, walkways follow their building, and an object dropped on an occupied place goes to the nearest free one. A frame on the ground turns red while the object can't stand there. A building that is pulled down is not squashed: it slides into the ground and its lower floors continue below the surface. "Sink the building 3 meters" does the same in words. Each gesture is one step for Undo.

![A building lowered into the ground with the mouse](screenshots/by_hand.png)

## 4. Graphics

Everything below is computed in real time by the project's own shaders and scripts, on top of Unity's Universal Render Pipeline. The renderer supplies the shadow maps, bloom and tone mapping.

| Technique | How it is done | Where to see it |
|---|---|---|
| Soft shadows (PCSS) | A blocker search in the shadow map estimates how far the caster is; the filter widens with that distance | Any object in daylight |
| Ambient occlusion (GTAO) | Horizon search in 2 directions per pixel at reduced resolution, then an edge-aware blur | Corners, under furniture |
| Displacement mapping | The ground is tessellated near the camera and raised by a height function | Paving, grass, sand, snow |
| Procedural textures | Wood, brick, concrete, asphalt, roof tiles, bark, cloth and others computed from noise and patterns; no image files | Every surface |
| Window interiors | Interior mapping: a ray into a virtual room behind each pane | Buildings, best at night |
| Fractal trees | Recursive branching with random angles, six variants | `add a tree` |
| Alpha masking | Leaf and grass cards cut out by a generated mask | Trees, grass |
| Planar reflection | A second camera mirrored in the ground plane | Water, puddles, polished wood |
| Flow map | Water ripples move along a direction texture | `add a pond` |
| Particle systems | Fire, sparks, smoke, fountain spray, rain, snow | `make a campsite`, `let it rain` |
| Volumetric lighting | Rays marched through the shadow map for sunlight; an analytic glow around lamps | `foggy weather`, street lights at night |
| Emission and bloom | Bright lamps, windows and signals bleed light | Any night scene |

Time of day and weather drive the sun, sky, haze, wet surfaces, snow cover and lamps together.

| City at night in the rain | Campsite |
|---|---|
| ![Wet street](screenshots/city_rain.png) | ![Campfire at sunset](screenshots/campsite.png) |
| **Park with a pond** | **Snow** |
| ![Park](screenshots/park.png) | ![Snow](screenshots/winter.png) |
| **Junction built with four sentences** | **Farm** |
| ![Junction at night](screenshots/junction.png) | ![Farm](screenshots/farm.png) |

### Effect comparisons

| | On | Off |
|---|---|---|
| Soft shadows | ![On](screenshots/effects_on.png) | ![Off](screenshots/shadows_off.png) |
| Ambient occlusion | ![On](screenshots/effects_on.png) | ![Off](screenshots/ao_off.png) |
| Volumetric light | ![On](screenshots/volumetric_on.png) | ![Off](screenshots/volumetric_off.png) |

### Simplifications

- Only the sun and moon cast shadows. Lamps and campfires light their surroundings but cast none.
- Reflections work for one plane, the ground. The standing mirror reflects only the sky.
- Reflected objects are drawn without shadows, at reduced resolution.

### Drawing large scenes

A city of 100 buildings has too many triangles for integrated graphics if every window frame is drawn. A building further away than about 50 m is therefore replaced by a box whose windows are drawn by the shader, and that box also casts the building's shadow at any distance. Small objects are left out when they would cover only a few pixels, equal buildings share one mesh, and only the nearest 32 lamps (at medium quality) light their surroundings. The hills and trees around the scene move outwards as it grows.

!["Build a city with 100 buildings with cars and stuff"](screenshots/big_city.png)

| `build a kingdom` | A lake, a waterfall, a pirate ship and a castle on a hill |
|---|---|
| ![Kingdom](screenshots/kingdom.png) | ![Lake](screenshots/lake.png) |

## 5. Evaluation

### 5.1 Method

- **Labelled commands (122).** Each starts from a fixed scene and has a machine-checked outcome: the right objects, relationships and poses, or the right kind of refusal with the scene unchanged. These were used during development. Three of the invalid commands had to be replaced on 24 December because the app can do them now: "add a dragon" became "add a mermaid", "delete the volcano" became "delete the violin", and moving a table 35 metres became 400 metres.
- **Held-out phrasings (70).** A language model was told what 18 commands should achieve and asked how different people would say them. Half of its phrasings were used to extend the parser. The other half were set aside unread, then copied into the benchmark by a script and measured. The outcome checks were validated with separate sentences. No rule was written for these sentences, but we did read earlier results while tuning the language model's prompt and correcting four labels, so they are no longer strictly unseen.
- **New phrasings (three sets of 72).** On 23 December the same local model wrote three more sets for the same 18 goals, each in the voice of four other imagined speakers. Set A was measured, then read, and its failures were fixed (version 2). Set B was written after that, measured unread, then read and fixed (final version). Set C was written after the rules were final and read only after it had been measured.
- **Door and road sentences (two sets of 48).** A user's session on 23 December showed that the app didn't know which way buildings faced (section 5.4). After fixing that, the local model wrote sentences for 12 goals about doors, facing and roads, each in the voice of four imagined speakers. Set D was measured, then read, and its failures were fixed. Set E was measured before anyone read it. The version from before the fix was run on the same sentences.
- **Random scenes (50).** Each has 4 anchor objects and 12 requested placements, followed by 3 random edits. The solver is compared with a baseline that puts objects at a fixed 1.5 m offset without checks. Both get the same requests from the same starting scenes.
- **Voice (64 sentences).** Read by synthetic Windows voices, scaled to five loudness levels, mixed with noise, and passed through the app's detection, cleaning, recognition and repair code. Twenty of them are about lanes, lakes, castles and the other additions of 24 December.
- **Latency and frame rate.** Measured in the built Windows app in a 1920 x 991 window on an Intel Core i7-11800H with 16 GB RAM and Windows 11. The app rendered on the integrated Intel UHD Graphics, and the language model ran on the processor.

An object is *consistent* if its relationship holds, it is supported, it is inside the build area and it overlaps nothing. The relationship is judged by the same `RelationChecker` the solver uses, so the figures show that the solver always finds a valid position by its own definition, not that people would agree with every relationship.

### 5.2 Command success

| Labelled commands | Correct |
|---|---|
| Creating objects | 14 / 14 |
| Spatial relationships | 18 / 18 |
| Editing | 24 / 24 |
| Actions (surround, flip, stack, swap...) | 15 / 15 |
| Streets and buildings | 9 / 9 |
| Ready-made scenes | 10 / 10 |
| Invalid commands | 32 / 32 |
| **Total** | **122 / 122 (100%)** |

The app was developed against these commands, so 100% shows that the supported language works, not that every sentence will.

| Held-out phrasings | Correct |
|---|---|
| Parser only | 21 / 70 (30.0%) |
| Parser with the local language model | **51 / 70 (72.9%)** |
| Parser with Claude Opus 5.6, asked as often as the local model | 51 / 70 (72.9%) |
| Parser with Claude Opus 5.6, also asked about other refusals (final version) | **54 / 70 (77.1%)** |

| When a model helps | Asked | Mean time per question | Failures: refused | Failures: wrong edit |
|---|---|---|---|---|
| Local model | 39 of 70 | 3.0 s | 9 | 10 |
| Claude, first run | 39 of 70 | 1.6 s | 11 | 8 |
| Claude, final version | 54 of 70 | 1.5 s | 6 | 10 |

Without a model, 46 of 49 failures were refusals. Claude was measured twice on 24 December. In the first run it was asked under the same conditions as the local model, only when the rules don't know a word or a wording. It answered twice as fast but solved no more sentences. Ten of its 19 failures had never reached it: the rules had refused seven for another reason ("There is no armchair", although there was a chair) and carried out three wrongly.

We then let Claude also see such refusals, together with the reason. It isn't asked when only the user can decide (which of two chairs?) or when a number is over a limit. The second run also includes sentences of which the rules ignored a part, which the app already sent to Claude but the first run did not. Claude was asked 15 more times. Four of the seven refused sentences now work, the eight sentences among the 15 that were already right stayed right, and one sentence that had worked failed this time, because Claude worded its answer differently. The gain of three sentences is therefore small, and wrong edits rose from 8 to 10. We chose this change after reading the failures of the first run, so 54 is not a first-contact result. The second run cost $0.16. Both runs are in `measurements` (`heldout_with_claude_before.csv` and `heldout_with_claude.csv`).

Some of the remaining failures are hardly answerable: "scrape the floor of anything except naming tags" was meant to empty the scene.

The version just before the door fixes scored 22 with the rules alone and 53 with the local model, so the final one is slightly worse here. For example, "greenery" now means a bush instead of a plant. We did not adjust the rules to these sentences.

The version of 22 December scored 20 and 47. After it, we added rules and rewrote the model's instructions: they described commands with the placeholder word OBJECT, which the model sometimes copied into its answer, and now consist of example commands. How much the new instructions help is uncertain. In a direct comparison on set A below, with the same rules, the old and the new instructions both scored 58 of 72.

| New phrasings, rules alone | Set A | Set B | Set C |
|---|---|---|---|
| Version 1 | **39 / 72 (54%)** | 29 / 72 (40%) | 43 / 72 (60%) |
| Version 2, after fixing the failures in A | 66 / 72 (92%), already read | **34 / 72 (47%)** | 46 / 72 (64%) |
| Final version, after fixing the failures in B | 66 / 72 (92%), already read | 47 / 72 (65%), already read | **45 / 72 (63%)** |

| New phrasings, with the local language model | Correct | Wrong edit | Refused |
|---|---|---|---|
| Set A, version 1 | 58 / 72 (81%) | 9 | 5 |
| Set B, version 2 | 57 / 72 (79%) | 9 | 6 |
| **Set C, final version** | **63 / 72 (88%)** | 7 | 2 |

Set C is the fairest estimate of how the final app copes with a new user, but it does not show that the final version is better than the earlier ones: even version 1 did better on set C than on A and B, so its sentences are easier. The first table also shows how little such fixes carry over. Two rounds gained 27 and 13 sentences in the sets we had read, but only 2 in set C, where one sentence even got worse: "Toss the lamp onto its side" was read as throwing the lamp out, and refused. That has since been fixed. With the door fixes described below, the rules score 66, 47 and 46 on the three sets, and set C with the model still scores 63. The language model helps far more than additional rules do.

One check was corrected after set A's first run, because it did not accept a stack of cubes that stands on a table; with the original check, that run scores 37. Some sentences are odd: three in set B are a whole dialogue, and several ask for something other than their goal. They were counted as they are. Every sentence and result is in [new_phrasings.csv](measurements/new_phrasings.csv).

| Door and road sentences | Rules alone | With the local language model |
|---|---|---|
| Set D, before the fix | 6 / 48 | 8 / 48 |
| Set D, after the fix | 11 / 48 | 17 / 48 |
| Set E, before the fix | 1 / 48 | 1 / 48 |
| **Set E, after also fixing the failures in D** | **13 / 48 (27%)** | **36 / 48 (75%)** |

Of the 12 failures left in set E, 10 were wrong edits and 2 were refused. Set D showed why the first fix was not enough. People say "houses 1 to 4" or "house one's door", which the rules didn't know, and the model left the numbers out of its answers. It also uncovered a serious error: "make house 1 face out" deleted the house, because "out" was read as "out of the scene". The failures in E have been fixed since, so the final rules reach 36 (D) and 30 (E) of 48, and set E with the model reaches 44, but on sentences already read. The 36 of 48 in the table remains the fair estimate. The check for one goal expected walkways to all four houses, although three of its sentences in set D asked for one house. Counting those three as correct adds 3 to every figure for set D. All sentences and results are in [door_phrasings.csv](measurements/door_phrasings.csv).

### 5.3 Spatial consistency

| 600 requested placements | Fixed offset | Solver |
|---|---|---|
| Relationship holds | 530 (88.3%) | 600 (100%) |
| Supported | 532 (88.7%) | 600 (100%) |
| Overlapping something | 370 (61.7%) | 0 |
| **Consistent** | **204 (34.0%)** | **600 (100%)** |
| Consistent after edits | 188 (31.3%) | 600 (100%) |

| Fixed offset | Solver |
|---|---|
| ![Baseline](screenshots/baseline.png) | ![Solver](screenshots/solver.png) |

Both images come from the same seven commands.

### 5.4 Voice

| Speech level | Noise level | Speech detected | Right result, Whisper | Right result, Windows recogniser |
|---|---|---|---|---|
| -22 dB (normal) | -79 dB | 64 / 64 | 64 / 64 | 21 / 24 |
| -35 dB (normal) | -79 dB | 64 / 64 | 64 / 64 | 22 / 24 |
| -50 dB (quiet) | -79 dB | 64 / 64 | 64 / 64 | 17 / 24 |
| -60 dB (very quiet) | -79 dB | 64 / 64 | 63 / 64 | 16 / 24 |
| -28 dB (normal) | -50 dB (noisy) | 64 / 64 | 63 / 64 | 16 / 24 |

"Right result" means the recognised sentence produced the intended scene. The Windows recogniser, our first version, was measured on 24 of the 64 sentences. Whisper took 1.2 s per sentence on average, against 0.1 s for the Windows recogniser. The results for Whisper were measured again after the repair step was made stricter (section below); the times are from before. Without the hint text, two of the new sentences failed in noise and one at -50 dB; with it, one failed in noise. The longest sentence, the 30-word example in section 3.1, was transcribed word for word.

Synthetic voices pronounce every word clearly, so these figures are an upper limit. They show that detection, cleaning and recognition work at low volume and with steady noise, not how well the app copes with accents, hesitation or background speech.

**One real speaker.** On 23 December a user spoke three commands into the app: a city, "organize the city more and make the buildings walkways and make the building doors face the street", and a 36-word sentence about a longer road with buildings on both sides facing it. Whisper wrote down all three correctly. The app then failed on the last two: it built a park into the city, moved some buildings and turned none. Three sentences from one person say little about recognition in general, but they showed that understanding, not hearing, was the problem. All three now give the intended scene and are part of the automated tests.

![The city after the user's three sentences](screenshots/user_city.png)

**The same user, a second session.** Shortly after midnight on 24 December the user spoke for about four minutes, this time in short commands. Whisper misheard single words: road became load, ropes, boat or roots; smaller became motors; make became take; have became half; and kiosks became Kursk or gills. Without a sentence around it, a short word gives the recogniser little to go on. This led to the hint text and the repair step above. Seven sentences of that session contained misheard words. Fed back in exactly as Whisper wrote them, six now do what was meant. The seventh, where kiosks had become "gills", is refused, because the word is too far from anything in the scene; guessing had turned it into cars. That shows the known mistakes are mostly fixed, not how many new ones another speaker will cause.

**The same user, a third session.** On the evening of 24 December the user built a medieval village by voice and reported that "army" was heard as "horse" and "city square" as "watchtower". The recogniser was probably not to blame. It transcribed 12 synthetic sentences with these words correctly, and of 24 noisy versions none contained either mistake. The repair step made it: neither word is an object in the app, so each was replaced by the most similar-sounding object in the scene. Given "Make the army face the volcano and position them behind the castle", the old code produced exactly the wrong sentence in the user's history. We then scanned the repair step with 117 common nouns, most of which the app has no object for. It swapped 51 of them, for example "shield" for "church". It now needs a much closer match and leaves a list of ordinary words alone, and in a larger scan of 161 nouns it swaps none. Some of them were added to that list because of the scan, so other words may still be swapped. The cost is that a few real mistakes are no longer repaired, such as "melton" for "mountain", which is the one failure at -60 dB. An army now means rows of knights, and a city square is a ready-made scene.

Neither recogniser was ever started by silence: the gate opened in none of the noise-only recordings (0 of 20 in each of five runs).

### 5.5 Latency and frame rate

| Step | Mean | 95th percentile |
|---|---|---|
| Interpret the command | 1.79 ms | 3.44 ms |
| Solve positions | 2.06 ms | 9.22 ms |
| Create the objects | 2.26 ms | 11.06 ms |
| Local language model, when it is asked | 3.0 s | |
| Claude, when it is asked | 1.5 s | |

These are the labelled commands, in small scenes. Building the city of 100 buildings (519 objects) with one sentence took 227 ms: 3 ms to interpret, 49 ms to solve and 176 ms to create the objects.

| Scene | Frames per second | Resolution scale |
|---|---|---|
| City, day | 36.6 | 0.67 |
| City, night | 37.8 | 0.63 |
| City, night, rain | 37.0 | 0.63 |
| Junction, night | 38.0 | 0.75 |
| Living room | 37.4 | 0.91 |
| Campsite | 37.8 | 0.75 |
| Park | 37.3 | 0.79 |
| Kingdom | 38.1 | 0.83 |
| Walking through the town | 36.4 | 0.71 |
| 100 buildings, 519 objects | 32.8 | 0.55 |
| Walking among the 100 buildings | 38.7 | 0.59 |
| City at low / medium / high quality | 31.3 / 30.4 / 33.1 | 0.79 / 0.79 / 0.63 |

The rows can't be compared directly, because the resolution differs between them. 0.55 is the lowest scale the app uses, so the city of 100 buildings is close to the limit of this graphics chip. The figures were taken with the laptop in its normal power mode. In the manufacturer's silent mode the processor ran at about a third of its speed, and even an empty scene fell to about 2 frames per second.

The app lowers the resolution of the 3D view when the frame rate falls below 28 and raises it when there is time to spare. The interface stays sharp. Screenshots are taken at full resolution.

Raw data is in [results](measurements). To rerun it, see the [README](../README.md#reproduce-the-results).

### 5.6 Reading the results

- **Placement is the strongest part.** The solver satisfied every request it was given, while a fixed offset left most objects overlapping something.
- **Free wording is the weakest part.** On first contact, the rules alone understand 23 to 63% of new sentences, depending on the set. With a language model it is 73 to 88%, except for the first set of door sentences (35%). Each question takes about three seconds with the local model and half that with Claude.
- **The model trades refusals for mistakes.** It turns some refusals into plausible but wrong edits. For "turn the furniture up to scale", the local model made the table huge and the lamp small. Undo reverses such edits.
- **Topics matter more than wording.** A real user's second sentence was about something the app had no concept of: where a building's door is. Of 12 plainly worded commands about doors and roads, the version from before the fix failed 7; the final one carries out all 12.
- **Some failures are strict checks.** "Position a small shrub next to the sofa" added a bush where the check expected a plant. These still count as failures.
- **Whisper made voice usable.** It reproduced the intended scene for all but two of 320 synthetic recordings, including quiet and noisy ones that the Windows recogniser often misheard. A real speaker is harder: in the second session, seven sentences contained misheard words, which is why the repair step exists. In the third, that step did harm of its own by replacing correct words. One speaker is too few to generalise.

### 5.7 Conversations

Single sentences hide mistakes that appear in a conversation, so whole sessions were written the way different people talk (a child, a teacher, a designer, someone testing limits) and run through the rules alone, without a language model. The first run of each new set is the honest figure; the later one was reached after fixing what the set revealed.

| Set | Sentences | First run | After fixes |
|---|---|---|---|
| Second set | 68 | 39 | 60 |
| Third set | 67 | 34 | 54 |
| Fourth set | 52 | 34 | 42 |
| Fifth set | 45 | 17 | 34 |
| Sixth set | 44 | 21 | 41 |

"Understood" here means that the command was accepted. Some refusals are correct (a unicorn, "move the", a house inside a cup), and one misunderstood sentence often makes the following ones fail too: in the sixth set, "add a castle on a hill" was refused, so six later sentences about the castle and its walls failed with it. New phrasing is therefore understood roughly 40 to 65% of the time by the rules alone. An accepted sentence can still be misread: reading the resulting positions of all 119 guide examples uncovered three such cases, now fixed and covered by tests. All sentences were written by the developers and their tools, not by outside users.

## 6. Limitations

- English only, with 216 object types and no generated models.
- Left and right are fixed to the scene, not to the current camera angle.
- The solver places one object or group at a time and doesn't rearrange others to make room. Free positions are sampled every 0.5 m.
- Scenes have no walls or ceilings, so rooms are furniture on a floor. Buildings can't be entered.
- Single parts of an object, such as a roof or a window, can't be added or changed.
- Vehicles and people don't move. Traffic lights change but control nothing.
- Typo correction can change the meaning of a word: "love" is read as "move".
- Voice was tested with synthetic voices and three short sessions of one real speaker. Other speakers, accents and rooms will differ. A misheard sentence can still be a valid command; Undo reverses it.
- The local model is asked only when the rules don't know a word or a wording. Claude also sees most other refusals, but no model sees a sentence that the rules misread and carried out completely. That caused 3 of Claude's 16 remaining failures.
- With the local language model, unfamiliar wording takes about three seconds, and 10 to 27% of new sentences, depending on the set, are carried out wrongly instead of being refused.
- Claude was measured on the held-out sentences only, once per version, and its answers vary between runs. Its instructions were extended slightly after the last measurement (keep to the style of the scene, treat "make the army 100" as a total), and that version has not been measured. The 32 invalid commands were tested without a model. Whether Claude always leaves a justified refusal alone has not been measured. It needs the internet and an account with credit.
- The held-out and new phrasings came from a language model, not from people. The same model later served as the fallback, which may favour it.

## 7. Conclusion

A small, explicit command language with a geometric solver is enough to build and edit scenes interactively: every tested placement was valid, and commands ran in a few milliseconds. Understanding free wording remains the main weakness. On everyday sentences nobody had read before, the rules alone reached 63% and the rules with a local language model 88%. On a harder set about doors and roads they reached 27% and 75%. The price is a pause of up to three seconds and some wrong edits. The model therefore works best as a translator in front of the solver, not as a replacement for it.
