using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;

namespace Riftstorm.Tests
{
    /// <summary>The stat catalog describes every stat id, and the ids fit the data and the aura masks.</summary>
    public sealed class StatCatalogTests
    {
        [Test]
        public void StatCatalog_DescribesEveryStatIdOnce()
        {
            HashSet<int> ids = new();
            foreach (StatId stat in Enum.GetValues(typeof(StatId)))
            {
                if (stat == StatId.None || stat == StatId.NumStats || !ids.Add((int)stat))
                {
                    continue;
                }
                Assert.That(StatCatalog.TryGet(stat, out StatInfo info), Is.True, stat.ToString());
                Assert.That(info.Id, Is.EqualTo(stat));
                Assert.That(info.Name, Is.Not.Empty, stat.ToString());
                Assert.That(info.Description, Is.Not.Empty, stat.ToString());
            }

            Assert.That(StatCatalog.All.Count, Is.EqualTo(ids.Count));
            Assert.That(ids, Has.All.LessThan((int)StatId.NumStats));
        }

        [Test]
        public void StatIds_LeaveTheBitsOfTheEyeGougeMaskUnused()
        {
            // Eye Gouge (Spell 59) senkt "alle Kampf-Skills" ueber eine Maske, die auch die Bits der Ids 48 und 49 traegt.
            Assert.That(Enum.IsDefined(typeof(StatId), 48), Is.False);
            Assert.That(Enum.IsDefined(typeof(StatId), 49), Is.False);
        }

        [Test]
        public void StatIds_FitTheSixtyFourBitAuraMask()
        {
            const int highestMaskableId = 63;
            HashSet<StatId> seen = new();
            foreach (StatInfo info in StatCatalog.All)
            {
                Assert.That((int)info.Id, Is.InRange(1, highestMaskableId), info.Name);
                Assert.That(seen.Add(info.Id), Is.True, info.Name);
            }
            Assert.That((int)StatId.NumStats, Is.LessThanOrEqualTo(highestMaskableId + 1));
        }

        [Test]
        public void StatCatalog_KeepsTheDataIdsOfTheOriginalStats()
        {
            Assert.That((int)StatId.Mana, Is.EqualTo(1));
            Assert.That((int)StatId.Fortitude, Is.EqualTo(41));
            Assert.That((int)StatId.AttackPower, Is.EqualTo(42));
            Assert.That(StatCatalog.Name(4), Is.EqualTo("Strength"));
            Assert.That(StatCatalog.Name(999), Is.EqualTo("Stat #999"));
            Assert.That(StatCatalog.IsPercent((int)StatId.MagicFind), Is.True);
            Assert.That(StatCatalog.IsPercent((int)StatId.AttackPower), Is.False);
        }
    }
}
