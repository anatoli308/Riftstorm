using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Sprites;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Puts the map prefabs into the Game scene, side by side below one "Maps" object. Only maps
    /// with a start position in the map list are placed; nothing leads to the others yet.
    /// </summary>
    public static class GameSceneMaps
    {
        /// <summary>Scene that holds the maps.</summary>
        internal const string ScenePath = "Assets/Scenes/Game.unity";

        /// <summary>Scene object that owns all placed maps.</summary>
        internal const string RootName = "Maps";

        private const string ReportPath = "Logs/map-placement.txt";

        /// <summary>Gap between two maps in world units; far beyond any ability or visibility range.</summary>
        private const float Gap = 100f;

        /// <summary>Replaces the scene's "Maps" object with fresh instances of the map prefabs.</summary>
        [MenuItem("Riftstorm/Maps/Place Maps In Game Scene")]
        public static void Place()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Stop Play Mode before placing the maps.");
            }
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            try
            {
                if (scene.isDirty)
                {
                    throw new InvalidOperationException("Save Game before placing the maps; unsaved edits were preserved.");
                }
                foreach (GameObject existing in scene.GetRootGameObjects())
                {
                    if (existing.name == RootName) { UnityEngine.Object.DestroyImmediate(existing); }
                }
                GameObject root = new(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                List<string> report = PlaceMaps(root);
                root.AddComponent<MapTransitions>();
                root.AddComponent<FlareAtlasCache>();
                root.AddComponent<NpcVisibility>();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.Add($"{AssignNetworkIds(root)} in-scene network ids assigned.");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
                File.WriteAllLines(ReportPath, report);
                Debug.Log("[GameSceneMaps] " + string.Join(" | ", report));
            }
            finally
            {
                if (opened) { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        private static List<string> PlaceMaps(GameObject root)
        {
            List<string> report = new();
            WorldMap startMap = null;
            float right = 0f;
            foreach (MapSources.MapEntry entry in MapSources.LoadMaps())
            {
                if (entry.Start == null) { continue; }
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MapPrefabBuilder.PrefabFolder}/{entry.Name}.prefab");
                if (prefab == null)
                {
                    report.Add($"{entry.Name}: no prefab, not placed.");
                    continue;
                }
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                WorldMap map = instance.GetComponent<WorldMap>();
                // A map is a diamond as wide as its size, centred on its grid origin.
                float halfWidth = map.Size * 0.5f;
                float x = startMap == null ? 0f : right + Gap + halfWidth;
                instance.transform.position = new Vector3(x, 0f, 0f);
                right = x + halfWidth;
                startMap ??= map;
                report.Add($"{entry.Name} (id {entry.Id}) at x={x:F0}.");
            }
            SerializedObject maps = new(root.AddComponent<WorldMaps>());
            maps.FindProperty("m_StartMap").objectReferenceValue = startMap;
            maps.ApplyModifiedPropertiesWithoutUndo();
            return report;
        }

        /// <summary>
        /// Netcode derives the id of an in-scene object from its saved scene identity, during
        /// validation. Objects created in this run had no saved identity when they were validated.
        /// </summary>
        private static int AssignNetworkIds(GameObject root)
        {
            MethodInfo validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingMethodException(nameof(NetworkObject), "OnValidate");
            NetworkObject[] networkObjects = root.GetComponentsInChildren<NetworkObject>(true);
            foreach (NetworkObject networkObject in networkObjects)
            {
                validate.Invoke(networkObject, null);
                PrefabUtility.RecordPrefabInstancePropertyModifications(networkObject);
            }
            return networkObjects.Length;
        }
    }
}
