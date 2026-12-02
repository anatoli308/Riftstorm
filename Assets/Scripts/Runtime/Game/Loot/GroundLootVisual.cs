using Riftstorm.Game.Sprites;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// One loot entry that currently has a renderer: its sprite state and the cached data of its
    /// name label. Instances are pooled by <see cref="GroundLootView"/>.
    /// </summary>
    public sealed class GroundLootVisual
    {
        /// <summary>Creates the visual around its pooled renderer.</summary>
        /// <param name="renderer">Sprite renderer on a child object of the view.</param>
        internal GroundLootVisual(SpriteRenderer renderer)
        {
            Renderer = renderer;
            Transform = renderer.transform;
        }

        /// <summary>Renderer of the loot sprite.</summary>
        public SpriteRenderer Renderer { get; }

        /// <summary>Transform at the item's ground position.</summary>
        public Transform Transform { get; }

        /// <summary>Id of the entry in <see cref="GroundLoot"/>.</summary>
        public uint Id => Entry.Id;

        /// <summary>The entry as last received.</summary>
        public GroundLootEntry Entry { get; internal set; }

        /// <summary>Loot sheet of the entry.</summary>
        public string Sheet { get; internal set; }

        /// <summary>Drop animation of the sheet; <c>null</c> until it is loaded.</summary>
        public FlareAnimation Animation { get; internal set; }

        /// <summary>Seconds since the drop animation started.</summary>
        public float Elapsed { get; internal set; }

        /// <summary>True when the drop animation has to play once the sheet is loaded.</summary>
        public bool PlaysDrop { get; internal set; }

        /// <summary>True once the item lies on the ground (last frame); only then it has a label and can be clicked.</summary>
        public bool IsResting { get; internal set; }

        /// <summary>Label text.</summary>
        public GUIContent Label { get; } = new();

        /// <summary>Label colour by item quality.</summary>
        public Color LabelColor { get; internal set; }

        /// <summary>Size of the label text, measured for <see cref="LabelSizeScale"/>.</summary>
        public Vector2 LabelTextSize { get; internal set; }

        /// <summary>HUD scale <see cref="LabelTextSize"/> was measured at; 0 = not measured.</summary>
        public float LabelSizeScale { get; internal set; }

        /// <summary>Label rectangle of the last drawn frame in GUI coordinates.</summary>
        public Rect LabelRect { get; internal set; }

        /// <summary>True when the label was drawn in the last frame.</summary>
        public bool LabelShown { get; internal set; }
    }
}
