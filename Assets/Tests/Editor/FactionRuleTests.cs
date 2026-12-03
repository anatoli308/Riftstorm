using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;

namespace Riftstorm.Tests
{
    /// <summary>
    /// The one rule between players and NPCs (<see cref="CombatRelations.IsHostileToPlayers"/>):
    /// townsfolk and vendors are no enemies, neutral creatures and monsters are, and two NPCs
    /// still follow their factions.
    /// </summary>
    public sealed class FactionRuleTests
    {
        private const int PlayerFaction = (int)UnitFaction.PlayerDefault;
        private const int Friendly = (int)UnitFaction.Friendly;
        private const int Neutral = (int)UnitFaction.Neutral;
        private const int Hostile = (int)UnitFaction.Hostile;

        private static TalentTestUnit Player(bool flagged = false)
        {
            return new TalentTestUnit(PlayerFaction, isPlayer: true) { IsPvpFlagged = flagged };
        }

        private static TalentTestUnit Npc(int faction) => new(faction, isPlayer: false);

        [TestCase(PlayerFaction, false)]
        [TestCase(Friendly, false)]
        [TestCase(Neutral, true)]
        [TestCase(Hostile, true)]
        [TestCase((int)UnitFaction.PvP, true)]
        [TestCase(17, true)]
        public void OnlyThePlayerAndTheFriendlyFactionAreNoEnemiesOfPlayers(int npcFaction, bool expected)
        {
            Assert.AreEqual(expected, CombatRelations.IsHostileToPlayers(npcFaction));
        }

        [Test]
        public void APlayerCannotHarmAFriendlyNpc_NeitherAimedNorByArea()
        {
            foreach (bool flagged in new[] { false, true })
            {
                TalentTestUnit player = Player(flagged);
                TalentTestUnit vendor = Npc(Friendly);

                Assert.IsFalse(CombatRelations.MayHarm(player, vendor));
                Assert.IsFalse(CombatRelations.MayHarmByArea(player, vendor));
                Assert.IsFalse(CombatRelations.IsTabTarget(player, vendor));
            }
        }

        [Test]
        public void AFriendlyNpcCannotHarmAPlayer()
        {
            TalentTestUnit vendor = Npc(Friendly);

            Assert.IsFalse(CombatRelations.MayHarm(vendor, Player()));
            Assert.IsFalse(CombatRelations.MayHarmByArea(vendor, Player(flagged: true)));
        }

        [TestCase(Neutral)]
        [TestCase(Hostile)]
        public void PlayersAndMonstersHarmEachOtherAsBefore(int monsterFaction)
        {
            TalentTestUnit player = Player();
            TalentTestUnit monster = Npc(monsterFaction);

            Assert.IsTrue(CombatRelations.MayHarm(player, monster));
            Assert.IsTrue(CombatRelations.MayHarmByArea(player, monster));
            Assert.IsTrue(CombatRelations.MayHarm(monster, player));
            Assert.IsTrue(CombatRelations.MayHarmByArea(monster, player));
            Assert.IsFalse(CombatRelations.IsFriendlyTarget(player, monster));
        }

        [Test]
        public void AFriendlyNpcIsNoFriendlyTargetOfAPlayerEither()
        {
            TalentTestUnit player = Player();

            Assert.IsFalse(CombatRelations.IsFriendlyTarget(player, Npc(Friendly)), "a heal falls back to the caster");
            Assert.IsFalse(CombatRelations.MayHelpByArea(player, Npc(Friendly)), "group effects do not spread over a town");
            Assert.IsTrue(CombatRelations.IsFriendlyTarget(player, Npc(PlayerFaction)));
        }

        [Test]
        public void TwoNpcsStillFollowTheirFactions()
        {
            Assert.IsTrue(CombatRelations.MayHarm(Npc(Hostile), Npc(Friendly)));
            Assert.IsTrue(CombatRelations.MayHarm(Npc(Friendly), Npc(Hostile)));
            Assert.IsTrue(CombatRelations.MayHarm(Npc(Neutral), Npc(Hostile)));
            Assert.IsFalse(CombatRelations.MayHarm(Npc(Hostile), Npc(Hostile)));
            Assert.IsFalse(CombatRelations.MayHarm(Npc(Friendly), Npc(Friendly)));
            Assert.IsTrue(CombatRelations.IsFriendlyTarget(Npc(Friendly), Npc(Friendly)));
            Assert.IsFalse(CombatRelations.IsFriendlyTarget(Npc(Friendly), Npc(Hostile)));
        }

        [Test]
        public void TheFactionOfATestPlayerDoesNotMatter_OnlyTheNpcSide()
        {
            TalentTestUnit oddPlayer = new(Hostile, isPlayer: true);

            Assert.IsFalse(CombatRelations.MayHarm(oddPlayer, Npc(Friendly)));
            Assert.IsTrue(CombatRelations.MayHarm(oddPlayer, Npc(Hostile)), "a player is never of a monster's faction");
        }

        [TestCase(PlayerFaction, true)]
        [TestCase(Friendly, true)]
        [TestCase(Neutral, false)]
        [TestCase(Hostile, false)]
        public void OnlyNpcsThatAreNoEnemiesOfPlayersTrade(int npcFaction, bool expected)
        {
            Assert.AreEqual(expected, NpcInteractions.IsFriendlyNpc(Npc(npcFaction)));
            Assert.IsFalse(NpcInteractions.IsFriendlyNpc(new TalentTestUnit(npcFaction, isPlayer: true)), "a player is no NPC");
            Assert.IsFalse(NpcInteractions.IsFriendlyNpc(null));
        }
    }
}
