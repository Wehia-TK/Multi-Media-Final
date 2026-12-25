# SceneSpeak: design

**Intent.** Let someone without editor skills build and edit a 3D scene by typing or speaking, with placements that are physically sensible and failures that are explained. Course final project, Unity + C#, due 25 December 2026.

**Goals.** Command interpretation, object spawning, spatial relationships, editing, invalid-command handling; measured success rate, spatial consistency and latency.
**Non-goals.** VR/AR, generated 3D models, languages other than English.

## Approaches considered
| | For | Against |
|---|---|---|
| A. Own parser | fast, offline, repeatable | limited phrasing |
| B. Language model only | flexible phrasing | slow, unpredictable |
| **C. Parser, then optional local model (chosen)** | A's reliability, B's reach | slightly more work |

## Architecture
`text / voice -> CommandParser -> SceneEngine (validate, resolve references) -> SpatialSolver -> SceneState -> SceneView`

- `Core/` is engine-free C#: it can be unit-tested and benchmarked without a scene.
- `App/` is Unity: models, shaders, effects, camera, interface, speech, files.
- The model never edits the scene. It may only rewrite a sentence the parser rejected into our own command language, which is then parsed and validated as usual.

## Rules
- Time, weather and ground are part of the scene state, so they undo like everything else.
- A ready-made scene is a list of ordinary commands, solved in an empty scratch scene and placed as one block.
- Voice only produces text. Of several candidate transcripts, the first that works as a command in the current scene is used.
- World frame: +X right, +Y up, -Z towards the viewer. "In front of" means nearer the viewer. Objects' fronts face -Z at yaw 0.
- Limits: 500 x 500 m, 4,000 objects, 500 per sentence, 150 floors, 24 lanes. They keep a slip such as "add 50000 trees" from freezing the app; nothing else depends on them.
- A drag, a turn or a lift with the mouse follows the same rules as a command and is one undo step.
- Each utterance is one transaction and one undo step: if any part fails, nothing changes.
- An object stores its relationship; moving, turning or resizing its reference re-solves it.
- Failures: Empty, NotUnderstood, UnknownObject, MissingReference, AmbiguousReference, ImpossiblePlacement, NoSpace, InvalidValue.
