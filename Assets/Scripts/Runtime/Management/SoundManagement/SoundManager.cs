using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Management.SoundManagement
{
    /// <summary>
    /// Pure Service: indexiert System-Sounds unter <c>Art/sounds</c> (Editor:
    /// <c>Assets/Art</c>, Build: <c>StreamingAssets/Art</c>, siehe
    /// <see cref="RuntimeContent.ArtParentPath"/>) und Custom-Sounds unter
    /// <c>Application.persistentDataPath/CustomSounds</c>.
    /// Keys sind Dateinamen inklusive Extension (z. B. <c>"e3_stereoskill_spell1.ogg"</c>) —
    /// genau das Format, das <c>spell_visual.sound</c> in <c>_visual_kits.json</c> liefert.
    /// </summary>
    /// <remarks>
    /// Architektur-Spiegel des <see cref="Riftstorm.Management.TextureManagement.TextureManager"/>:
    /// SoundManager + SoundRegistry + LazyAudioLoader, ohne weitere
    /// Audio-Pipeline-Stufen. Lookup per Dateiname (inkl. Extension), weil das
    /// Source-Schema genau so referenziert. Clips werden asynchron geladen.
    /// </remarks>
    public sealed class SoundManager
    {
        private const string SystemSubFolder = "sounds";
        private const string CustomDirectoryName = "CustomSounds";

        /// <summary>Ein One-Shot, dessen Clip spaeter als nach dieser Zeit fertig laedt, wird verworfen.</summary>
        private const float MaxPlayDelaySeconds = 0.75f;

        /// <summary>Abstand zur Bildmitte in Welt-Einheiten, bis zu dem ein One-Shot volle Lautstaerke hat.</summary>
        private const float FullVolumeDistance = 6f;

        /// <summary>Abstand zur Bildmitte in Welt-Einheiten, ab dem ein One-Shot nicht mehr zu hoeren ist.</summary>
        private const float SilentDistance = 30f;

        private const float OneShotCleanupMarginSeconds = 0.1f;

        private AudioListener m_Listener;

        private static readonly string[] s_SupportedExtensions = { ".ogg", ".wav", ".mp3", ".aif", ".aiff" };

        private readonly SoundRegistry m_Registry = new();

        /// <summary>Direkter Zugriff auf die Registry (fuer Loader-Erweiterungen).</summary>
        public SoundRegistry Registry => m_Registry;

        /// <summary>
        /// Indexiert alle Sound-Dateien neu. Der Composition Root ruft das auf,
        /// sobald der Content erreichbar ist (im Browser erst nach dem Content-Index).
        /// </summary>
        public void Scan()
        {
            ScanAllSoundDirectories();
            Debug.Log($"[SoundManager] Indexed {m_Registry.SoundCache.Count} sounds.");
        }

        /// <summary>
        /// Liefert den AudioClip, wenn er bereits geladen ist. Sonst <c>null</c>;
        /// der Clip wird dann im Hintergrund fuer den naechsten Aufruf geladen.
        /// </summary>
        public AudioClip GetClip(string fileName)
        {
            SoundData data = m_Registry.GetSoundData(fileName);
            if (data != null)
            {
                return data.Clip;
            }
            _ = LoadClipAsync(fileName);
            return null;
        }

        /// <summary>Laedt (falls noetig) den AudioClip und liefert ihn oder <c>null</c>.</summary>
        public async Task<AudioClip> LoadClipAsync(string fileName)
        {
            SoundData data = await m_Registry.LoadSoundDataAsync(fileName);
            return data?.Clip;
        }

        /// <summary>
        /// Spielt einen 3D-One-Shot an <paramref name="position"/>, sobald der Clip
        /// geladen ist. Die Lautstaerke folgt dem Abstand zur Bildmitte in der Spielebene
        /// (voll bis <see cref="FullVolumeDistance"/>, still ab <see cref="SilentDistance"/>).
        /// Stilles No-Op, wenn der Sound unbekannt ist, zu spaet fertig wird oder kein
        /// AudioListener existiert (Dedicated Server).
        /// </summary>
        public async void PlayAtPoint(string fileName, Vector3 position)
        {
            float requestedAt = Time.realtimeSinceStartup;
            AudioClip clip = await LoadClipAsync(fileName);
            if (clip != null && Time.realtimeSinceStartup - requestedAt <= MaxPlayDelaySeconds)
            {
                PlayOneShot(clip, position);
            }
        }

        private void PlayOneShot(AudioClip clip, Vector3 position)
        {
            if (m_Listener == null)
            {
                m_Listener = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
                if (m_Listener == null)
                {
                    return;
                }
            }
            // Der Listener sitzt an der Kamera weit vor der Spielebene; ohne diese Zeile waere jeder Ton fern und leise.
            position.z = m_Listener.transform.position.z;

            GameObject host = new("OneShotAudio");
            host.transform.position = position;
            AudioSource source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = FullVolumeDistance;
            source.maxDistance = SilentDistance;
            source.Play();
            UnityEngine.Object.Destroy(host, clip.length + OneShotCleanupMarginSeconds);
        }

        /// <summary>Liefert das Daten-Objekt (inkl. Pfad/Source), wenn der Clip geladen ist.</summary>
        public SoundData GetSoundData(string fileName) => m_Registry.GetSoundData(fileName);

        /// <summary>Wird vom <c>ServiceLocator.ClearAll()</c> per Reflection aufgerufen.</summary>
        public void ClearCache() => m_Registry.ClearCache();

        private static string GetSystemSoundsFullPath()
            => Path.Combine(RuntimeContent.ArtParentPath, RuntimeContent.ArtFolderName, SystemSubFolder);

        private static string GetCustomSoundsFullPath()
            => Path.Combine(Application.persistentDataPath, CustomDirectoryName);

        private void ScanAllSoundDirectories()
        {
            m_Registry.ClearCache();

            string systemPath = GetSystemSoundsFullPath();
            if (RuntimeContent.DirectoryExists(systemPath))
            {
                ScanDirectory(systemPath, SoundSource.System);
            }
            else
            {
                Debug.LogWarning($"[SoundManager] System sound directory missing: {systemPath}");
            }

            // Custom-Overrides sind lokale Dateien des Spielers; im Browser gibt es sie nicht.
            if (!RuntimeContent.HasFileSystem)
            {
                return;
            }

            string customPath = GetCustomSoundsFullPath();
            if (!Directory.Exists(customPath))
            {
                Debug.Log($"[SoundManager] Creating custom dir: {customPath}");
                Directory.CreateDirectory(customPath);
            }
            ScanDirectory(customPath, SoundSource.Custom);
        }

        private void ScanDirectory(string root, SoundSource source)
        {
            List<string> all = new();
            foreach (string ext in s_SupportedExtensions)
            {
                try
                {
                    all.AddRange(RuntimeContent.GetFiles(root, ext, SearchOption.AllDirectories));
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[SoundManager] Scan error ({ext}) in {root}: {ex.Message}");
                }
            }

            foreach (string filePath in all)
            {
                // Key = Dateiname INKL. Extension (matched _visual_kits.json -> "sound").
                string key = Path.GetFileName(filePath);
                SoundData data = SoundDataFactory.Create(key, filePath, null, source);
                m_Registry.RegisterSoundData(data);
            }
            Debug.Log($"[SoundManager] Scanned {root}: {all.Count} files ({source})");
        }
    }
}
