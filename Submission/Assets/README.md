# Assets

Everything the project needs is already in `Unity_Project/Assets`. Nothing has to be bought or downloaded to open it.

| Asset | Where it is | Source and licence |
|---|---|---|
| 3D models | `Unity_Project/Assets/SceneSpeak/App/Resources/Models` | Made for this project with Blender 4.3 by `Unity_Project/Tools/build_models.py` |
| Textures, trees, grass, buildings, roads | Generated while the app runs | Made for this project |
| Shaders | `Unity_Project/Assets/SceneSpeak/App/Resources/Shaders` | Made for this project |
| Inter typeface | `Unity_Project/Assets/SceneSpeak/App/Fonts` | https://github.com/rsms/inter, SIL Open Font License 1.1 |
| Speech recognition | `Unity_Project/Assets/StreamingAssets/Whisper` | whisper.cpp 1.9.2 and OpenAI Whisper `small.en`, MIT License |
| Local language model (optional) | Not included | Install Ollama from https://ollama.com and run `ollama pull qwen3.5:4b` (about 3.3 GB) |

**Regenerate the models** (from `Unity_Project`):

```powershell
blender -b --factory-startup -P Tools/build_models.py -- Assets/SceneSpeak/App/Resources/Models
```

**Whisper model.** The file `ggml-small.en-q5_1.bin` (190 MB) is in this package but not in the Git repository. If it is missing, run this from `Unity_Project`:

```powershell
powershell -ExecutionPolicy Bypass -File Tools\SpeechHelper\get-whisper.ps1
```
