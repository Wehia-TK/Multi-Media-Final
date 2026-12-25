using System.IO;
using System.Linq;
using SceneSpeak.Core;
using UnityEngine;

namespace SceneSpeak.App
{
    /// <summary>Saves scenes as JSON in the user's data folder.</summary>
    public sealed class FileStore : ISceneStore
    {
        static string PathFor(string name) => Path.Combine(Application.persistentDataPath, "Scenes", string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".json");

        public void Save(string name, SceneState state)
        {
            var p = PathFor(name); Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, JsonUtility.ToJson(state, true));
        }

        public SceneState Load(string name)
        {
            var p = PathFor(name);
            if (!File.Exists(p)) return null;
            try
            {
                var s = JsonUtility.FromJson<SceneState>(File.ReadAllText(p));
                return s != null && s.Objects.All(o => Catalog.Types.ContainsKey(o.Type) && Catalog.Colors.ContainsKey(o.Color)) ? s : null;
            }
            catch (System.ArgumentException) { return null; } // damaged file
        }
    }
}
