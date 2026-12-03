using NUnit.Framework;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the checks the login screens make before they ask the account service: account
    /// name, password, repeated password, character name, body, delete confirmation and the
    /// game-server fields, each with its message.
    /// </summary>
    public sealed class AccountInputRulesTests
    {
        [TestCase("abc")]
        [TestCase("Alva_Acc_01")]
        [TestCase("ABCDEFGHIJKLMNOP")]
        [TestCase("___")]
        public void Username_ThatFollowsTheServiceRule_IsAccepted(string username)
        {
            Assert.IsNull(AccountInputRules.UsernameProblem(username));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ab")]
        [TestCase("ABCDEFGHIJKLMNOPQ")]
        [TestCase("with space")]
        [TestCase("dash-name")]
        [TestCase("uml\u00e4ut")]
        [TestCase("dot.name")]
        public void Username_ThatBreaksTheServiceRule_GetsTheRuleAsMessage(string username)
        {
            Assert.AreEqual(AccountInputRules.UsernameMessage, AccountInputRules.UsernameProblem(username));
        }

        [Test]
        public void Username_IsTrimmedBeforeItIsChecked()
        {
            Assert.AreEqual("alva", AccountInputRules.NormalizeUsername("  alva \t"));
            Assert.AreEqual(string.Empty, AccountInputRules.NormalizeUsername(null));
        }

        [Test]
        public void Password_NeedsEightToHundredTwentyEightCharacters()
        {
            Assert.AreEqual(AccountInputRules.PasswordMessage, AccountInputRules.PasswordProblem(null));
            Assert.AreEqual(AccountInputRules.PasswordMessage, AccountInputRules.PasswordProblem("1234567"));
            Assert.IsNull(AccountInputRules.PasswordProblem("12345678"));
            Assert.IsNull(AccountInputRules.PasswordProblem(new string('x', 128)));
            Assert.AreEqual(AccountInputRules.PasswordMessage, AccountInputRules.PasswordProblem(new string('x', 129)));
        }

        [Test]
        public void Password_KeepsSpacesAndCountsASurrogatePairOnce()
        {
            Assert.IsNull(AccountInputRules.PasswordProblem("  pass  "));
            // Seven letters and one emoji are eight characters for the service, nine UTF-16 units here.
            Assert.IsNull(AccountInputRules.PasswordProblem("abcdefg\U0001F600"));
            Assert.AreEqual(AccountInputRules.PasswordMessage, AccountInputRules.PasswordProblem("abcdef\U0001F600"));
        }

        [Test]
        public void Repeat_MustEqualThePasswordExactly()
        {
            Assert.IsNull(AccountInputRules.RepeatProblem("secret-123", "secret-123"));
            Assert.AreEqual(AccountInputRules.RepeatMessage, AccountInputRules.RepeatProblem("secret-123", "Secret-123"));
            Assert.AreEqual(AccountInputRules.RepeatMessage, AccountInputRules.RepeatProblem("secret-123", "secret-123 "));
            Assert.AreEqual(AccountInputRules.RepeatMessage, AccountInputRules.RepeatProblem("secret-123", null));
        }

        [Test]
        public void LoginForm_OnlyRefusesEmptyFields()
        {
            Assert.AreEqual(AccountInputRules.UsernameMissingMessage, AccountInputRules.LoginUsernameProblem(string.Empty));
            Assert.AreEqual(AccountInputRules.PasswordMissingMessage, AccountInputRules.LoginPasswordProblem(null));
            Assert.IsNull(AccountInputRules.LoginUsernameProblem("x"));
            Assert.IsNull(AccountInputRules.LoginPasswordProblem("x"));
        }

        [TestCase("alva", "Alva")]
        [TestCase("  aLVA ", "Alva")]
        [TestCase("ALVA", "Alva")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void CharacterName_IsStoredCapitalised(string raw, string expected)
        {
            Assert.AreEqual(expected, AccountInputRules.NormalizeCharacterName(raw));
        }

        [TestCase("Abc")]
        [TestCase("Abcdefghijklmnop")]
        public void CharacterName_OfThreeToSixteenLetters_IsAccepted(string name)
        {
            Assert.IsNull(AccountInputRules.CharacterNameProblem(name));
        }

        [TestCase(null)]
        [TestCase("Ab")]
        [TestCase("Abcdefghijklmnopq")]
        [TestCase("Al va")]
        [TestCase("Alva1")]
        [TestCase("Al-va")]
        [TestCase("\u00c4lva")]
        public void CharacterName_ThatBreaksTheServiceRule_GetsTheRuleAsMessage(string name)
        {
            Assert.AreEqual(AccountInputRules.CharacterNameMessage, AccountInputRules.CharacterNameProblem(name));
        }

        [Test]
        public void Appearance_MustExistInTheOptions()
        {
            CharacterOptions options = new(new[] { 2, 1 });

            Assert.IsNull(AccountInputRules.AppearanceProblem(0, 1, options));
            Assert.IsNull(AccountInputRules.AppearanceProblem(1, 0, options));
            Assert.AreEqual(CharacterChoiceRules.Message(CharacterChoiceError.UnknownGender), AccountInputRules.AppearanceProblem(2, 0, options));
            Assert.AreEqual(CharacterChoiceRules.Message(CharacterChoiceError.UnknownGender), AccountInputRules.AppearanceProblem(0, 0, null));
            Assert.AreEqual(CharacterChoiceRules.Message(CharacterChoiceError.UnknownHead), AccountInputRules.AppearanceProblem(1, 1, options));
            Assert.AreEqual(CharacterChoiceRules.Message(CharacterChoiceError.UnknownHead), AccountInputRules.AppearanceProblem(0, -1, options));
        }

        [Test]
        public void DeleteConfirmation_NeedsTheNameOfTheCharacter()
        {
            Assert.IsNull(AccountInputRules.DeleteConfirmationProblem("Alva", "Alva"));
            Assert.IsNull(AccountInputRules.DeleteConfirmationProblem(" alva ", "Alva"));
            Assert.AreEqual(AccountInputRules.DeleteMismatchMessage, AccountInputRules.DeleteConfirmationProblem("Alv", "Alva"));
            Assert.AreEqual(AccountInputRules.DeleteMismatchMessage, AccountInputRules.DeleteConfirmationProblem(string.Empty, "Alva"));
            Assert.AreEqual(AccountInputRules.DeleteMismatchMessage, AccountInputRules.DeleteConfirmationProblem(null, "Alva"));
            Assert.AreEqual(AccountInputRules.DeleteMismatchMessage, AccountInputRules.DeleteConfirmationProblem(string.Empty, string.Empty));
        }

        [Test]
        public void Server_ReadsAddressAndPort()
        {
            Assert.IsNull(AccountInputRules.ServerProblem(" play.example.org ", " 7777 ", out string address, out ushort port));
            Assert.AreEqual("play.example.org", address);
            Assert.AreEqual(7777, port);
        }

        [Test]
        public void Server_RefusesAnEmptyAddressAndABadPort()
        {
            Assert.AreEqual(AccountInputRules.AddressMissingMessage, AccountInputRules.ServerProblem("   ", "7777", out _, out _));
            Assert.AreEqual(AccountInputRules.AddressMissingMessage, AccountInputRules.ServerProblem(null, "7777", out _, out _));
            Assert.AreEqual(AccountInputRules.PortMessage, AccountInputRules.ServerProblem("127.0.0.1", "70000", out _, out _));
            Assert.AreEqual(AccountInputRules.PortMessage, AccountInputRules.ServerProblem("127.0.0.1", "port", out _, out _));
            Assert.AreEqual(AccountInputRules.PortMessage, AccountInputRules.ServerProblem("127.0.0.1", null, out _, out _));
        }

        [Test]
        public void Messages_MatchTheSentencesOfTheService()
        {
            Assert.AreEqual("The account name must have 3 to 16 characters: letters, digits or underscore.", AccountInputRules.UsernameMessage);
            Assert.AreEqual("The password must have 8 to 128 characters.", AccountInputRules.PasswordMessage);
            Assert.AreEqual("The character name must have 3 to 16 letters (A-Z).", AccountInputRules.CharacterNameMessage);
        }
    }
}
