using Riftstorm.Core.Characters;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>
    /// Remembers the last character choice and server in the local PlayerPrefs, so the creation
    /// screen opens the way the player left it. Nothing here is a saved character.
    /// </summary>
    public static class LastChoiceStore
    {
        /// <summary>PlayerPrefs key of the last character name.</summary>
        public const string NameKey = "Riftstorm.Character.Name";

        /// <summary>PlayerPrefs key of the last gender.</summary>
        public const string GenderKey = "Riftstorm.Character.Gender";

        /// <summary>PlayerPrefs key of the last class id.</summary>
        public const string ClassKey = "Riftstorm.Character.Class";

        /// <summary>PlayerPrefs key of the last head.</summary>
        public const string HeadKey = "Riftstorm.Character.Head";

        /// <summary>PlayerPrefs key of the last server address.</summary>
        public const string AddressKey = "Riftstorm.Server.Address";

        /// <summary>PlayerPrefs key of the last server port.</summary>
        public const string PortKey = "Riftstorm.Server.Port";

        /// <summary>Overwrites the fields of <paramref name="model"/> that have a stored value.</summary>
        public static void Load(MetagameModel model)
        {
            CharacterChoice character = model.Character;
            character.Name = PlayerPrefs.GetString(NameKey, character.Name);
            character.Gender = PlayerPrefs.GetInt(GenderKey, character.Gender);
            character.ClassId = PlayerPrefs.GetInt(ClassKey, character.ClassId);
            character.Head = PlayerPrefs.GetInt(HeadKey, character.Head);
            model.Character = character;

            model.ServerAddress = PlayerPrefs.GetString(AddressKey, model.ServerAddress);
            int port = PlayerPrefs.GetInt(PortKey, model.ServerPort);
            if (port >= ushort.MinValue && port <= ushort.MaxValue)
            {
                model.ServerPort = (ushort)port;
            }
        }

        /// <summary>Stores the choice and server of <paramref name="model"/>.</summary>
        public static void Save(MetagameModel model)
        {
            PlayerPrefs.SetString(NameKey, model.Character.Name ?? string.Empty);
            PlayerPrefs.SetInt(GenderKey, model.Character.Gender);
            PlayerPrefs.SetInt(ClassKey, model.Character.ClassId);
            PlayerPrefs.SetInt(HeadKey, model.Character.Head);
            PlayerPrefs.SetString(AddressKey, model.ServerAddress ?? string.Empty);
            PlayerPrefs.SetInt(PortKey, model.ServerPort);
            PlayerPrefs.Save();
        }
    }
}
