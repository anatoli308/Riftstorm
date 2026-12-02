using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Riftstorm.Game.Sprites
{
    /// <summary>
    /// Shares FLARE atlases between the units below this object. Each atlas is decoded once, also
    /// when many units request it in the same frame, and is destroyed together with this object.
    /// </summary>
    public sealed class FlareAtlasCache : MonoBehaviour
    {
        private readonly Dictionary<string, FlareAtlasLoader> m_Loaders = new();
        private readonly Dictionary<string, Task<FlareAtlas>> m_Requests = new();

        /// <summary>Loads an atlas, or returns the running or finished request for it.</summary>
        public Task<FlareAtlas> LoadAsync(string jsonFolder, string textureFolder, string atlasName)
        {
            string folders = jsonFolder + "|" + textureFolder;
            string request = folders + "|" + atlasName;
            if (m_Requests.TryGetValue(request, out Task<FlareAtlas> running))
            {
                return running;
            }
            if (!m_Loaders.TryGetValue(folders, out FlareAtlasLoader loader))
            {
                loader = new FlareAtlasLoader(jsonFolder, textureFolder);
                m_Loaders.Add(folders, loader);
            }
            Task<FlareAtlas> started = loader.LoadAsync(atlasName);
            m_Requests.Add(request, started);
            return started;
        }

        private void OnDestroy()
        {
            foreach (FlareAtlasLoader loader in m_Loaders.Values)
            {
                loader.ClearCache();
            }
            m_Loaders.Clear();
            m_Requests.Clear();
        }
    }
}
