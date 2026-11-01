using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Riftstorm.Game.Sprites;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Renders the authored tilemap and real FLARE player layers for visual verification.</summary>
    public static class IsometricMapPreview
    {
        private const string PreviewPath = "Logs/isometric-map-preview.png";


        /// <summary>Re-renders a local preview using the same atlas loader as the player bootstrap.</summary>
        [MenuItem("Riftstorm/2D/Capture Map Preview")]
        public static void Capture() => _ = CaptureAsync();

        /// <summary>Renders into a PNG and releases all temporary preview objects and atlas assets.</summary>
        private static async Task CaptureAsync()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Stop Play Mode before capturing the map preview.");
                return;
            }
            Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/Game.unity");
            bool opened = !scene.isLoaded;
            if (opened) { scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity", OpenSceneMode.Additive); }
            GameObject player = new("Preview Player") { hideFlags = HideFlags.HideAndDontSave };
            GameObject cameraObject = new("Preview Camera") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(player, scene);
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            List<FlareAtlas> atlases = new();
            RenderTexture target = new(1280, 720, 24);
            Texture2D image = new(1280, 720, TextureFormat.RGBA32, false);
            RenderTexture previousTarget = RenderTexture.active;
            try
            {
                IsometricMapSpawn map = Object.FindFirstObjectByType<IsometricMapSpawn>();
                player.transform.position = map.GetPosition(0);
                player.AddComponent<SortingGroup>();
                FlareAtlasLoader loader = new(Application.streamingAssetsPath + "/player_male", Application.dataPath + "/Art/player_male");
                string[] names = { "default_legs", "default_feet", "default_chest", "default_hands", "head_short", "longsword", "buckler" };
                Material material = AssetDatabase.LoadAssetAtPath<Material>(IsometricTileImporter.Folder + "/Tile Unlit.mat");
                for (int index = 0; index < names.Length; index++)
                {
                    FlareAtlas atlas = await loader.LoadAsync(names[index]);
                    if (atlas == null || !atlas.Animations.TryGetValue("stance", out FlareAnimation animation))
                    {
                        throw new InvalidOperationException("Preview player atlas missing: " + names[index]);
                    }
                    atlases.Add(atlas);
                    GameObject layer = new(names[index]);
                    layer.transform.SetParent(player.transform, false);
                    SpriteRenderer renderer = layer.AddComponent<SpriteRenderer>();
                    renderer.sprite = animation.Sprites[0][2];
                    renderer.sharedMaterial = material;
                    renderer.sortingOrder = index;
                }
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                UnityEngine.Tilemaps.Tilemap world = map.transform.parent.Find("World").GetComponent<UnityEngine.Tilemaps.Tilemap>();
                world.RefreshAllTiles();
                camera.orthographicSize = world.cellBounds.size.x > 40 ? 11f : 6.5f;
                camera.transform.SetPositionAndRotation(new Vector3(0f, 0.5f, -12f), Quaternion.identity);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.12f, 0.12f);
                camera.transparencySortMode = TransparencySortMode.CustomAxis;
                camera.transparencySortAxis = new Vector3(0f, 1f, -0.26f);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs");
                File.WriteAllBytes(PreviewPath, image.EncodeToPNG());
                if (world.cellBounds.size.x > 40)
                {
                    Bounds bounds = world.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>().bounds;
                    camera.orthographicSize = Mathf.Max(bounds.size.y * 0.5f, bounds.size.x / (2f * camera.aspect)) + 3f;
                    camera.transform.position = new Vector3(bounds.center.x, bounds.center.y, -12f);
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    image.Apply();
                    File.WriteAllBytes("Logs/starter-world-overview.png", image.EncodeToPNG());
                }
                Debug.Log("[IsometricMapPreview] Rendered tilemap and real player sprites to " + PreviewPath);
            }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                RenderTexture.active = previousTarget;
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
                HashSet<Object> assets = new();
                foreach (FlareAtlas atlas in atlases)
                {
                    foreach (FlareAnimation animation in atlas.Animations.Values)
                    {
                        foreach (Sprite[] frame in animation.Sprites)
                        {
                            foreach (Sprite sprite in frame) { if (sprite != null) { assets.Add(sprite); } }
                        }
                    }
                    foreach (Texture2D texture in atlas.Textures) { if (texture != null) { assets.Add(texture); } }
                }
                foreach (Object asset in assets) { Object.DestroyImmediate(asset); }
                if (opened) { EditorSceneManager.CloseScene(scene, true); }
            }
        }
    }
}