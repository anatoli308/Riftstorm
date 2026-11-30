using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Content;

namespace Riftstorm.Tests
{
    /// <summary>Checks the file listing that replaces directory scans in the browser.</summary>
    public sealed class ContentIndexTests
    {
        private const string IndexText =
            "Art/interface/unit_frame.png\r\n" +
            "Art/interface/icons/gameicon40_idle.png\n" +
            "Art\\sounds\\skill_heal.wav\n" +
            "\n" +
            "spells/animations/fire_001.json\n" +
            "spells/_templates.json\n";

        [Test]
        public void ParseSkipsEmptyLinesAndNormalizesSeparators()
        {
            ContentIndex index = ContentIndex.Parse(IndexText);

            Assert.That(index.Count, Is.EqualTo(5));
            Assert.That(index.Contains("Art/sounds/skill_heal.wav"), Is.True);
        }

        [Test]
        public void ContainsIgnoresCaseAndSeparatorStyle()
        {
            ContentIndex index = ContentIndex.Parse(IndexText);

            Assert.That(index.Contains("art\\INTERFACE\\Unit_Frame.png"), Is.True);
            Assert.That(index.Contains("Art/interface/missing.png"), Is.False);
        }

        [Test]
        public void GetFilesRecursiveIncludesSubfolders()
        {
            ContentIndex index = ContentIndex.Parse(IndexText);

            List<string> files = index.GetFiles("Art/interface", ".png", recursive: true);

            Assert.That(files, Is.EquivalentTo(new[]
            {
                "Art/interface/unit_frame.png",
                "Art/interface/icons/gameicon40_idle.png",
            }));
        }

        [Test]
        public void GetFilesTopLevelExcludesSubfoldersAndOtherExtensions()
        {
            ContentIndex index = ContentIndex.Parse(IndexText);

            Assert.That(index.GetFiles("Art/interface", ".png", recursive: false),
                Is.EqualTo(new[] { "Art/interface/unit_frame.png" }));
            Assert.That(index.GetFiles("spells", ".json", recursive: false),
                Is.EqualTo(new[] { "spells/_templates.json" }));
        }

        [Test]
        public void GetFilesDoesNotMatchFolderNamePrefixes()
        {
            ContentIndex index = ContentIndex.Parse("spells2/a.png\nspells/b.png\n");

            Assert.That(index.GetFiles("spells", ".png", recursive: true),
                Is.EqualTo(new[] { "spells/b.png" }));
        }
    }
}
