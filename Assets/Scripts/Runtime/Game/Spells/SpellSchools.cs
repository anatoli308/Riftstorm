using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Regeln rund um <see cref="SpellSchool"/>: Normalisierung, Schul-Masken der Auren
    /// (<c>1 &lt;&lt; (Schule - 1)</c>) und die Resistenz, die eine Schule mindert.
    /// </summary>
    public static class SpellSchools
    {
        /// <summary>Maske aller fuenf Schulen der Daten.</summary>
        public const long AllMask = 31L;

        /// <summary>Schule eines Schul-Index, wie ihn <see cref="DamageInfo.School"/> traegt; 0 und unbekannte Werte sind physisch.</summary>
        public static SpellSchool FromIndex(int index)
        {
            return index >= (int)SpellSchool.Frost && index <= (int)SpellSchool.Holy
                ? (SpellSchool)index
                : SpellSchool.Physical;
        }

        /// <summary>Ersetzt <see cref="SpellSchool.None"/> und unbekannte Werte durch <see cref="SpellSchool.Physical"/>.</summary>
        public static SpellSchool Normalize(SpellSchool school) => FromIndex((int)school);

        /// <summary>True fuer jede Schule ausser der physischen: Resistenz statt Ruestung.</summary>
        public static bool IsMagical(SpellSchool school) => Normalize(school) != SpellSchool.Physical;

        /// <summary>Bit der Schule in einer Schul-Maske (Physical 1, Frost 2, Fire 4, Shadow 8, Holy 16).</summary>
        public static long MaskOf(SpellSchool school) => 1L << ((int)Normalize(school) - 1);

        /// <summary>
        /// True, wenn eine Aura mit Schul-Maske <paramref name="auraMask"/> fuer
        /// <paramref name="school"/> gilt. Maske 0 gilt fuer jede Schule.
        /// </summary>
        public static bool MaskCovers(long auraMask, SpellSchool school)
        {
            return auraMask == 0L || (auraMask & MaskOf(school)) != 0L;
        }

        /// <summary>
        /// Schule eines Schadens-Effekts: <c>data1</c> von SchoolDamage und WeaponDamage, sonst
        /// (und bei leerem Feld) <see cref="SpellTemplate.MagicRollSchool"/>.
        /// </summary>
        public static SpellSchool OfDamageEffect(SpellTemplate spell, SpellTemplateEffect effect)
        {
            bool carriesSchool = effect.Effect == SpellEffect.SchoolDamage || effect.Effect == SpellEffect.WeaponDamage;
            if (carriesSchool && effect.Data1 > 0)
            {
                return FromIndex((int)effect.Data1);
            }
            return Normalize(spell.MagicRollSchool);
        }

        /// <summary>
        /// Resistenz von <paramref name="victim"/> gegen <paramref name="school"/>: die der Schule plus
        /// <see cref="IUnitStats.ResistAll"/>; 0 fuer physischen Schaden (Ruestung).
        /// </summary>
        public static int ResistOf(IUnitStats victim, SpellSchool school)
        {
            if (victim == null) { return 0; }
            return Normalize(school) switch
            {
                SpellSchool.Frost => victim.ResistFrost + victim.ResistAll,
                SpellSchool.Fire => victim.ResistFire + victim.ResistAll,
                SpellSchool.Shadow => victim.ResistShadow + victim.ResistAll,
                SpellSchool.Holy => victim.ResistHoly + victim.ResistAll,
                _ => 0,
            };
        }
    }
}
