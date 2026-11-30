using System;
using System.Collections.Generic;
using System.IO;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Management.TextureManagement
{
    /// <summary>
    /// Pure Service: indexiert System-Texturen unter <c>Art</c> (Editor:
    /// <c>Assets/Art</c>, Build: <c>StreamingAssets/Art</c>, siehe
    /// <see cref="RuntimeContent.ArtParentPath"/>) und Custom-Texturen unter
    /// <c>Application.persistentDataPath/CustomTextures</c>.
    /// Keys sind relative Pfade ohne Extension (z. B. <c>"interface/unit_frame"</c>).
    /// </summary>
    /// <remarks>
    /// Aufbau: TextureManager + TextureRegistry + LazyTextureLoader, aber ohne
    /// Material-Pipeline — Riftstorm-Code baut noch keine Materialien aus
    /// Skin-Definitionen.
    /// </remarks>
    public sealed class TextureManager
    {
        private const string CustomDirectoryName = "CustomTextures";
        private static readonly string[] s_SupportedExtensions = { ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff" };

        private readonly TextureRegistry m_Registry = new();

        public TextureRegistry Registry => m_Registry;

        /// <summary>
        /// Indexiert alle Textur-Dateien neu. Der Composition Root ruft das auf,
        /// sobald der Content erreichbar ist (im Browser erst nach dem Content-Index).
        /// </summary>
        public void Scan()
        {
            ScanAllTextureDirectories();
            Debug.Log($"[TextureManager] Indexed {m_Registry.TextureCache.Count} textures.");
        }

        /// <summary>Bequemer Accessor: laedt (lazy) und gibt die Texture2D zurueck oder null.</summary>
        public Texture2D GetTexture(string key)
        {
            TextureData data = m_Registry.GetTextureData(key);
            return data != null && data.HasTexture() ? data.Texture : null;
        }

        public TextureData GetTextureData(string key) => m_Registry.GetTextureData(key);

        /// <summary>Wird vom <c>ServiceLocator.ClearAll()</c> per Reflection aufgerufen.</summary>
        public void ClearCache() => m_Registry.ClearCache();

        private static string GetSystemTexturesFullPath()
            => Path.Combine(RuntimeContent.ArtParentPath, RuntimeContent.ArtFolderName);

        private static string GetCustomTexturesFullPath()
            => Path.Combine(Application.persistentDataPath, CustomDirectoryName);

        private void ScanAllTextureDirectories()
        {
            m_Registry.ClearCache();

            string systemPath = GetSystemTexturesFullPath();
            if (RuntimeContent.DirectoryExists(systemPath))
            {
                ScanDirectory(systemPath, TextureSource.System);
            }
            else
            {
                Debug.LogWarning($"[TextureManager] System texture directory missing: {systemPath}");
            }

            // Custom-Overrides sind lokale Dateien des Spielers; im Browser gibt es sie nicht.
            if (!RuntimeContent.HasFileSystem)
            {
                return;
            }

            string customPath = GetCustomTexturesFullPath();
            if (!Directory.Exists(customPath))
            {
                Debug.Log($"[TextureManager] Creating custom dir: {customPath}");
                Directory.CreateDirectory(customPath);
            }
            ScanDirectory(customPath, TextureSource.Custom);
        }

        private void ScanDirectory(string root, TextureSource source)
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
                    Debug.LogError($"[TextureManager] Scan error ({ext}) in {root}: {ex.Message}");
                }
            }

            string normalizedRoot = ContentIndex.Normalize(root);
            foreach (string filePath in all)
            {
                string relative = ContentIndex.Normalize(filePath).Substring(normalizedRoot.Length + 1);
                string key = relative.Substring(0, relative.Length - Path.GetExtension(relative).Length);

                TextureData data = TextureDataFactory.Create(key, filePath, null, source);
                m_Registry.RegisterTextureData(data);
            }
            Debug.Log($"[TextureManager] Scanned {root}: {all.Count} files ({source})");
        }
    }
}
