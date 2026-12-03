using System.Collections.Generic;
using Riftstorm.Gameplay.Progression;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>The labels of the bodies a character can have, for the option buttons of the creation forms.</summary>
    public static class AppearanceLabels
    {
        /// <summary>One label per gender.</summary>
        /// <param name="appearance">Appearance data.</param>
        public static List<string> Genders(CharacterAppearance appearance)
        {
            List<string> labels = new(appearance.Genders.Count);
            for (int index = 0; index < appearance.Genders.Count; index++)
            {
                labels.Add(appearance.Genders[index].Name);
            }
            return labels;
        }

        /// <summary>One label per head of <paramref name="gender"/>; of the first gender when it does not exist.</summary>
        /// <param name="appearance">Appearance data.</param>
        /// <param name="gender">Index of the gender.</param>
        public static List<string> Heads(CharacterAppearance appearance, int gender)
        {
            IReadOnlyList<HeadOption> heads = appearance.GenderOrFirst(gender).Heads;
            List<string> labels = new(heads.Count);
            for (int index = 0; index < heads.Count; index++)
            {
                labels.Add(heads[index].Name);
            }
            return labels;
        }
    }
}
