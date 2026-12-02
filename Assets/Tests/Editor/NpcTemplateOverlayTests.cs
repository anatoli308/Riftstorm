using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Npc;

namespace Riftstorm.Tests
{
    /// <summary>Checks how partial overlay rows are merged into the exported NPC template table.</summary>
    public sealed class NpcTemplateOverlayTests
    {
        private const string Table =
            "{\"7\":{\"entry\":7,\"name\":\"Wolf\",\"faction\":3,\"weapon_value\":20,\"spell_1_id\":228,\"spell_1_chance\":30},"
            + "\"8\":{\"entry\":8,\"name\":\"Boar\",\"faction\":3,\"weapon_value\":12}}";

        [Test]
        public void TableWithoutOverlayIsUnchanged()
        {
            Dictionary<int, NpcTemplate> templates = NpcTemplateOverlay.ParseMerged(Table, null);

            Assert.That(templates.Count, Is.EqualTo(2));
            Assert.That(templates[7].Name, Is.EqualTo("Wolf"));
            Assert.That(templates[7].SpellSlots.Count, Is.EqualTo(1));
            Assert.That(templates[8].HasCombatSpells, Is.False);
        }

        [Test]
        public void OverlayRowAddsFieldsAndKeepsTheRestOfTheRow()
        {
            const string Overlay = "{\"8\":{\"ai_type\":2,\"spell_primary\":276,\"ranged_speed\":2500,"
                + "\"spell_1_id\":1010,\"spell_1_chance\":25,\"spell_1_interval\":1500,\"spell_1_cooldown\":12000}}";

            NpcTemplate boar = NpcTemplateOverlay.ParseMerged(Table, Overlay)[8];

            Assert.That(boar.Name, Is.EqualTo("Boar"));
            Assert.That(boar.WeaponValue, Is.EqualTo(12));
            Assert.That(boar.AiType, Is.EqualTo(NpcAiType.Ranged));
            Assert.That(boar.SpellPrimary, Is.EqualTo(276));
            Assert.That(boar.RangedSpeed, Is.EqualTo(2500f));
            Assert.That(boar.SpellSlots.Count, Is.EqualTo(1));
            Assert.That(boar.SpellSlots[0].Id, Is.EqualTo(1010));
        }

        [Test]
        public void OverlayRowReplacesSingleFields()
        {
            NpcTemplate wolf = NpcTemplateOverlay.ParseMerged(Table, "{\"7\":{\"weapon_value\":25,\"spell_1_id\":229}}")[7];

            Assert.That(wolf.WeaponValue, Is.EqualTo(25));
            Assert.That(wolf.SpellSlots[0].Id, Is.EqualTo(229));
            Assert.That(wolf.Faction, Is.EqualTo(3));
        }

        [Test]
        public void NullRemovesAFieldSoTheTemplateDefaultApplies()
        {
            NpcTemplate wolf = NpcTemplateOverlay.ParseMerged(Table, "{\"7\":{\"spell_1_id\":null,\"weapon_value\":null}}")[7];

            Assert.That(wolf.HasCombatSpells, Is.False);
            Assert.That(wolf.WeaponValue, Is.EqualTo(0));
        }

        [Test]
        public void UnknownEntryBecomesANewTemplate()
        {
            Dictionary<int, NpcTemplate> templates =
                NpcTemplateOverlay.ParseMerged(Table, "{\"1000\":{\"entry\":1000,\"name\":\"Rift Imp\",\"faction\":3}}");

            Assert.That(templates.Count, Is.EqualTo(3));
            Assert.That(templates[1000].Name, Is.EqualTo("Rift Imp"));
        }

        [Test]
        public void BrokenOverlayThrowsSoTheLoaderCanFallBackToTheExport()
        {
            Assert.That(() => NpcTemplateOverlay.ParseMerged(Table, "{\"7\":{"), Throws.Exception);
        }
    }
}
