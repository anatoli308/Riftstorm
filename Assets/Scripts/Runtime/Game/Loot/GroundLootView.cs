using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Riftstorm.Core.Content;
using Riftstorm.Game.Items;
using Riftstorm.Game.Sprites;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Client-side picture of <see cref="GroundLoot"/>: one pooled sprite per entry near the camera.
    /// Loot that appears while the client watches plays the six-frame FLARE drop animation once;
    /// loot that already lay there shows its last frame. Created by the registry on clients, so a
    /// dedicated server never loads loot art.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundLootView : MonoBehaviour
    {
        private const string ObjectName = "GroundLootView";
        private const string SheetSubFolder = "loot";
        private const string DropAnimationName = "power";
        private const int SheetDirection = 0;

        /// <summary>World units beyond the view distance before a renderer is given back, against flicker at the edge.</summary>
        private const float ReleaseHysteresis = 2f;

        private const float MinSpriteScale = 0.01f;

        private readonly Dictionary<uint, GroundLootVisual> m_ById = new();
        private readonly List<GroundLootVisual> m_Visible = new();
        private readonly List<GroundLootVisual> m_Flying = new();
        private readonly Stack<GroundLootVisual> m_Pool = new();
        private readonly Dictionary<string, FlareAnimation> m_Animations = new();
        private readonly HashSet<string> m_LoadingSheets = new();

        private GroundLoot m_Loot;
        private LootConfig m_Config;
        private FlareAtlasCache m_Atlases;
        private Camera m_Camera;
        private string m_JsonFolder;
        private string m_TextureFolder;
        private float m_NextCheckTime;

        /// <summary>The registry this view draws.</summary>
        public GroundLoot Loot => m_Loot;

        /// <summary>Look of the loot and its labels.</summary>
        public LootConfig Config => m_Config;

        /// <summary>Entries that currently have a renderer.</summary>
        public IReadOnlyList<GroundLootVisual> Visible => m_Visible;

        /// <summary>
        /// Creates the view with its labels, pickup input and the interact input as a child of <paramref name="loot"/>.
        /// </summary>
        /// <param name="loot">The spawned registry.</param>
        public static GroundLootView Create(GroundLoot loot)
        {
            GameObject host = new(ObjectName);
            // Inaktiv aufbauen: OnEnable der Komponenten braucht die Registry.
            host.SetActive(false);
            host.transform.SetParent(loot.transform, false);
            GroundLootView view = host.AddComponent<GroundLootView>();
            view.m_Loot = loot;
            view.m_Config = LootConfigLoader.Load();
            view.m_Atlases = host.AddComponent<FlareAtlasCache>();
            view.m_JsonFolder = Path.Combine(Application.streamingAssetsPath, SheetSubFolder);
            view.m_TextureFolder = Path.Combine(RuntimeContent.ArtParentPath, RuntimeContent.ArtFolderName, SheetSubFolder);
            GroundLootPickupInput input = host.AddComponent<GroundLootPickupInput>();
            input.Bind(view);
            host.AddComponent<GroundLootLabels>().Bind(view, input);
            host.AddComponent<Riftstorm.Game.Input.WorldInteractInput>().Bind(input);
            host.SetActive(true);
            return view;
        }

        private void OnEnable()
        {
            if (m_Loot == null)
            {
                return;
            }
            m_Loot.Added += OnAdded;
            m_Loot.Removed += OnRemoved;
            m_Loot.Changed += OnChanged;
            m_Loot.Reset += OnReset;
            ShowEntriesInView();
        }

        private void OnDisable()
        {
            if (m_Loot != null)
            {
                m_Loot.Added -= OnAdded;
                m_Loot.Removed -= OnRemoved;
                m_Loot.Changed -= OnChanged;
                m_Loot.Reset -= OnReset;
            }
            ReleaseAll();
        }

        private void Update()
        {
            AdvanceDropAnimations(Time.deltaTime);
            if (Time.unscaledTime < m_NextCheckTime)
            {
                return;
            }
            m_NextCheckTime = Time.unscaledTime + Mathf.Max(0.05f, m_Config.viewCheckInterval);
            ReleaseEntriesOutOfView();
            ShowEntriesInView();
        }

        private void OnAdded(GroundLootEntry entry)
        {
            if (TryGetViewCentre(out Vector2 centre) && IsWithin(entry.Position, centre, m_Config.viewDistance))
            {
                Show(entry, true);
            }
        }

        private void OnRemoved(GroundLootEntry entry)
        {
            if (m_ById.TryGetValue(entry.Id, out GroundLootVisual visual))
            {
                Release(visual);
            }
        }

        private void OnChanged(GroundLootEntry entry)
        {
            if (m_ById.TryGetValue(entry.Id, out GroundLootVisual visual))
            {
                visual.Entry = entry;
                visual.Transform.position = entry.Position;
                ApplyLabel(visual);
            }
        }

        private void OnReset()
        {
            ReleaseAll();
            ShowEntriesInView();
        }

        private void ShowEntriesInView()
        {
            if (!TryGetViewCentre(out Vector2 centre))
            {
                return;
            }
            int count = m_Loot.Count;
            for (int index = 0; index < count; index++)
            {
                GroundLootEntry entry = m_Loot.GetAt(index);
                if (!m_ById.ContainsKey(entry.Id) && IsWithin(entry.Position, centre, m_Config.viewDistance))
                {
                    Show(entry, false);
                }
            }
        }

        private void ReleaseEntriesOutOfView()
        {
            if (!TryGetViewCentre(out Vector2 centre))
            {
                return;
            }
            float distance = m_Config.viewDistance + ReleaseHysteresis;
            for (int index = m_Visible.Count - 1; index >= 0; index--)
            {
                if (!IsWithin(m_Visible[index].Entry.Position, centre, distance))
                {
                    Release(m_Visible[index]);
                }
            }
        }

        private bool TryGetViewCentre(out Vector2 centre)
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }
            centre = m_Camera != null ? (Vector2)m_Camera.transform.position : default;
            return m_Camera != null;
        }

        private static bool IsWithin(Vector2 position, Vector2 centre, float distance)
        {
            return (position - centre).sqrMagnitude <= distance * distance;
        }

        private void Show(GroundLootEntry entry, bool playDrop)
        {
            if (entry.Id == 0 || m_ById.ContainsKey(entry.Id))
            {
                return;
            }
            GroundLootVisual visual = m_Pool.Count > 0 ? m_Pool.Pop() : CreateVisual();
            visual.Entry = entry;
            visual.Sheet = SheetOf(entry);
            visual.Animation = null;
            visual.PlaysDrop = playDrop;
            visual.IsResting = false;
            visual.LabelShown = false;
            visual.Renderer.sprite = null;
            visual.Transform.position = entry.Position;
            ApplyLabel(visual);
            m_ById.Add(entry.Id, visual);
            m_Visible.Add(visual);
            visual.Renderer.gameObject.SetActive(true);
            if (m_Animations.TryGetValue(visual.Sheet, out FlareAnimation animation))
            {
                StartAnimation(visual, animation);
            }
            else if (m_LoadingSheets.Add(visual.Sheet))
            {
                _ = LoadSheetAsync(visual.Sheet);
            }
        }

        private GroundLootVisual CreateVisual()
        {
            GameObject child = new("Loot");
            child.transform.SetParent(transform, false);
            float scale = Mathf.Max(MinSpriteScale, m_Config.spriteScale);
            child.transform.localScale = new Vector3(scale, scale, 1f);
            SpriteRenderer spriteRenderer = child.AddComponent<SpriteRenderer>();
            // Der Pivot ist der Bodenpunkt des Items; nur er taugt zum Sortieren gegen Einheiten.
            spriteRenderer.spriteSortPoint = SpriteSortPoint.Pivot;
            return new GroundLootVisual(spriteRenderer);
        }

        private void Release(GroundLootVisual visual)
        {
            m_ById.Remove(visual.Id);
            m_Visible.Remove(visual);
            m_Flying.Remove(visual);
            visual.LabelShown = false;
            visual.Renderer.sprite = null;
            visual.Renderer.gameObject.SetActive(false);
            m_Pool.Push(visual);
        }

        private void ReleaseAll()
        {
            for (int index = m_Visible.Count - 1; index >= 0; index--)
            {
                Release(m_Visible[index]);
            }
        }

        private static string SheetOf(in GroundLootEntry entry)
        {
            LootVisuals visuals = LootVisualsLoader.Current;
            return entry.IsGold
                ? visuals.SheetForGold(entry.Gold)
                : visuals.SheetFor(ItemCatalogLoader.GetTemplateOrNull(entry.Item.TemplateId));
        }

        private void ApplyLabel(GroundLootVisual visual)
        {
            GroundLootEntry entry = visual.Entry;
            ItemTemplate template = entry.IsGold ? null : ItemCatalogLoader.GetTemplateOrNull(entry.Item.TemplateId);
            visual.Label.text = GroundLootLabelRules.Text(template?.Name, entry.Count, entry.Gold);
            visual.LabelColor = m_Config.QualityColor(template != null ? template.Quality : 0);
            visual.LabelSizeScale = 0f;
        }

        private async Task LoadSheetAsync(string sheet)
        {
            FlareAnimation animation = null;
            try
            {
                FlareAtlas atlas = await m_Atlases.LoadAsync(m_JsonFolder, m_TextureFolder, sheet);
                if (atlas != null)
                {
                    atlas.TryGet(DropAnimationName, out animation);
                    SmoothWhenScaled(atlas);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            if (this == null)
            {
                return;
            }
            if (animation == null)
            {
                Debug.LogWarning($"[{nameof(GroundLootView)}] Loot sheet '{sheet}' has no '{DropAnimationName}' animation; its items stay invisible.", this);
            }
            m_LoadingSheets.Remove(sheet);
            m_Animations[sheet] = animation;
            for (int index = 0; index < m_Visible.Count; index++)
            {
                GroundLootVisual visual = m_Visible[index];
                if (visual.Animation == null && visual.Sheet == sheet)
                {
                    StartAnimation(visual, animation);
                }
            }
        }

        /// <summary>Point sampling drops whole pixel rows of art that is drawn smaller than its pixels.</summary>
        private void SmoothWhenScaled(FlareAtlas atlas)
        {
            if (Mathf.Approximately(m_Config.spriteScale, 1f) || atlas.Textures == null)
            {
                return;
            }
            foreach (Texture2D texture in atlas.Textures)
            {
                if (texture != null)
                {
                    texture.filterMode = FilterMode.Bilinear;
                }
            }
        }

        private void StartAnimation(GroundLootVisual visual, FlareAnimation animation)
        {
            visual.Animation = animation;
            if (animation == null || !visual.PlaysDrop || animation.FramesCount <= 1)
            {
                Rest(visual);
                return;
            }
            visual.Elapsed = 0f;
            visual.Renderer.sortingOrder = m_Config.flyingSortingOrder;
            visual.Renderer.sprite = SpriteOf(animation, 0);
            m_Flying.Add(visual);
        }

        private void AdvanceDropAnimations(float deltaTime)
        {
            for (int index = m_Flying.Count - 1; index >= 0; index--)
            {
                GroundLootVisual visual = m_Flying[index];
                FlareAnimation animation = visual.Animation;
                visual.Elapsed += deltaTime;
                if (visual.Elapsed >= animation.DurationSeconds)
                {
                    m_Flying.RemoveAt(index);
                    Rest(visual);
                    continue;
                }
                int frame = (int)(visual.Elapsed / animation.DurationSeconds * animation.FramesCount);
                visual.Renderer.sprite = SpriteOf(animation, Mathf.Min(frame, animation.FramesCount - 1));
            }
        }

        /// <summary>Shows the last frame on the ground layer; from now on the item has a label.</summary>
        private void Rest(GroundLootVisual visual)
        {
            FlareAnimation animation = visual.Animation;
            visual.PlaysDrop = false;
            visual.IsResting = true;
            visual.Renderer.sortingOrder = m_Config.restingSortingOrder;
            visual.Renderer.sprite = animation != null ? SpriteOf(animation, animation.FramesCount - 1) : null;
        }

        private static Sprite SpriteOf(FlareAnimation animation, int frame)
        {
            Sprite[] directions = animation.Sprites[frame];
            return directions != null && directions.Length > SheetDirection ? directions[SheetDirection] : null;
        }
    }
}
