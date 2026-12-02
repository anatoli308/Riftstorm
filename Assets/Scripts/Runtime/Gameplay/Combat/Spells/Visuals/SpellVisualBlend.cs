namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Blend-Modus eines Sprite-Layers eines Spell-Visuals. Mirror der
    /// FLARE-Source-Konstanten aus <c>spell_visual.spranim_blend</c> /
    /// <c>spranim2_blend</c>.
    /// </summary>
    /// <remarks>
    /// Die Quelle zaehlt Alpha = 0, Multiply = 1, Add = 2, Screen = 3, None = 4;
    /// <c>-1</c> heisst "nicht gesetzt". Die Zuordnung steht in
    /// <see cref="SpellVisualResolver.DecodeBlend"/>. Multiply und None kommen in
    /// den Daten nicht vor und werden wie Alpha gezeichnet.
    /// </remarks>
    public enum SpellVisualBlend
    {
        /// <summary>Standard-Alpha-Blending (Default-Sprite-Material).</summary>
        Default = 0,
        /// <summary>Additives Blending (SrcAlpha/One).</summary>
        Additive = 1,
        /// <summary>Screen-Blending (OneMinusDstColor/One): hellt auf, ohne auszubrennen.</summary>
        Screen = 2,
    }
}
