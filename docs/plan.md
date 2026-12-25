# SceneSpeak: build plan

1. **Core/Lexicon, Command, CommandParser**: `ParseResult Parse(string)`. Tests: every operation, chaining, ellipsis, typos, each parse failure.
2. **Core/Geometry, Catalog, SceneState, RelationChecker, SpatialSolver**: `bool Place(...)`, plus a fixed-offset baseline. Tests: every relation, no overlaps, support, no room.
3. **Core/SceneEngine**: `CommandResult Execute(string)`, undo/redo, dependants follow, save/load through `ISceneStore`. Tests: atomic failure, table carries lamp, delete drops lamp.
4. **App**: ObjectFactory, SceneView, OrbitCamera, AppUI, VoiceInput, LlmRewriter, AppController.
5. **Core/Benchmark + App runner**: labelled commands, unseen phrasings, random-scene stress; CSV output.
6. **Editor/ProjectBuilder**: creates the scene and Windows build. **docs/REPORT.md, README.md**.

Inputs most likely to break it: several objects matching "the chair"; "it" after a group; crowded surfaces; moving a table next to something that depends on it; misheard speech ("to chairs").
