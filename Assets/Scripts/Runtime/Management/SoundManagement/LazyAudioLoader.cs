using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Riftstorm.Management.SoundManagement
{
    /// <summary>
    /// Default-Loader: greift auf bereits gescannte Registry-Eintraege zu und
    /// laedt die zugehoerige Audio-Datei on demand per
    /// <c>UnityWebRequestMultimedia.GetAudioClip</c>. Asynchron, weil der Browser
    /// Audio weder synchron laden noch dekodieren kann.
    /// </summary>
    public sealed class LazyAudioLoader : ISoundLoader
    {
        private readonly SoundRegistry m_Registry;

        /// <summary>Konstruktor.</summary>
        public LazyAudioLoader(SoundRegistry registry)
        {
            m_Registry = registry;
        }

        /// <inheritdoc/>
        public bool CanLoad(string key) => m_Registry.SoundCache.ContainsKey(key);

        /// <inheritdoc/>
        public async Task<SoundData> LoadAsync(string key)
        {
            if (!m_Registry.SoundCache.TryGetValue(key, out SoundData data))
            {
                return null;
            }
            if (data.HasClip())
            {
                return data;
            }

            AudioClip clip = await LoadClipFromFileAsync(data.FilePath);
            if (clip == null)
            {
                return null;
            }
            clip.name = key;
            m_Registry.UpdateClip(key, clip);
            return data;
        }

        private static async Task<AudioClip> LoadClipFromFileAsync(string filePath)
        {
            try
            {
                AudioType type = ResolveAudioType(filePath);
                string uri = new Uri(filePath).AbsoluteUri;
                using UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, type);
                UnityWebRequestAsyncOperation op = req.SendWebRequest();
                while (!op.isDone)
                {
                    await Task.Yield();
                }

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[LazyAudioLoader] GetAudioClip failed ({req.result}): {filePath} — {req.error}");
                    return null;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null)
                {
                    Debug.LogError($"[LazyAudioLoader] DownloadHandlerAudioClip returned null: {filePath}");
                }
                return clip;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LazyAudioLoader] Error loading {filePath}: {ex.Message}");
                return null;
            }
        }

        private static AudioType ResolveAudioType(string filePath)
        {
            string ext = Path.GetExtension(filePath);
            if (string.IsNullOrEmpty(ext)) { return AudioType.UNKNOWN; }
            ext = ext.ToLowerInvariant();
            return ext switch
            {
                ".ogg" => AudioType.OGGVORBIS,
                ".wav" => AudioType.WAV,
                ".mp3" => AudioType.MPEG,
                ".aif" or ".aiff" => AudioType.AIFF,
                _ => AudioType.UNKNOWN,
            };
        }
    }
}
