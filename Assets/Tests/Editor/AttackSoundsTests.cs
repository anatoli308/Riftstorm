using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Sound lists of melee auto-attacks: lookup rules and the shipped file.</summary>
    public sealed class AttackSoundsTests
    {
        private static string ShippedText()
        {
            return File.ReadAllText(Path.Combine(
                Application.streamingAssetsPath, CombatTuningLoader.SubFolder, AttackSoundsLoader.FileName));
        }

        [Test]
        public void WeaponTypeWithoutAList_UsesTheDefaultSwing()
        {
            AttackSounds sounds = AttackSounds.FromJson(
                "{ \"swing\": { \"default\": [\"a.ogg\"], \"Sword\": [\"s1.ogg\", \"s2.ogg\"] }, \"impact\": [\"hit.wav\"] }", null);

            Assert.That(sounds.Swing(WeaponType.Sword, 0), Is.EqualTo("s1.ogg"));
            Assert.That(sounds.Swing(WeaponType.Sword, 3), Is.EqualTo("s2.ogg"));
            Assert.That(sounds.Swing(WeaponType.Fist, 7), Is.EqualTo("a.ogg"));
            Assert.That(sounds.Impact(12), Is.EqualTo("hit.wav"));
        }

        [Test]
        public void MissingLists_GiveNoSoundInsteadOfAnError()
        {
            AttackSounds sounds = AttackSounds.FromJson("{ }", null);

            Assert.That(sounds.Swing(WeaponType.Sword, 5), Is.Null);
            Assert.That(sounds.Impact(5), Is.Null);
        }

        [Test]
        public void BrokenOrUnknownInput_WarnsAndKeepsWhatIsValid()
        {
            List<string> warnings = new();

            AttackSounds broken = AttackSounds.FromJson("{ not json", warnings.Add);
            AttackSounds partial = AttackSounds.FromJson(
                "{ \"swing\": { \"Lightsaber\": [\"x.ogg\"], \"Axe\": \"y.ogg\", \"Mace\": [\"m.ogg\"] } }", warnings.Add);

            Assert.That(broken, Is.SameAs(AttackSounds.Default));
            Assert.That(partial.Swing(WeaponType.Mace, 0), Is.EqualTo("m.ogg"));
            Assert.That(partial.Swing(WeaponType.Axe, 0), Is.Null);
            Assert.That(warnings, Has.Count.EqualTo(3));
        }

        [Test]
        public void ShippedFile_EqualsTheCodeDefaultsAndNamesExistingSoundFiles()
        {
            List<string> warnings = new();
            AttackSounds shipped = AttackSounds.FromJson(ShippedText(), warnings.Add);
            AttackSounds defaults = AttackSounds.Default;

            Assert.That(warnings, Is.Empty);
            foreach (WeaponType type in System.Enum.GetValues(typeof(WeaponType)))
            {
                Assert.That(shipped.SwingsOf(type), Is.EqualTo(defaults.SwingsOf(type)), type.ToString());
                Assert.That(shipped.SwingsOf(type), Is.Not.Empty, type.ToString());
            }
            Assert.That(shipped.Impacts, Is.EqualTo(defaults.Impacts));
            Assert.That(shipped.Impacts, Is.Not.Empty);

            HashSet<string> present = new(System.StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(
                Path.Combine(Application.dataPath, "Art", "sounds"), "*", SearchOption.AllDirectories))
            {
                present.Add(Path.GetFileName(file));
            }
            foreach (string file in shipped.AllFiles)
            {
                Assert.That(present.Contains(file), Is.True, file);
            }
        }
    }
}
