using System.Text;
using NUnit.Framework;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.ConnectionManagement;

namespace Riftstorm.Tests
{
    /// <summary>Covers the connection payload of an account login next to the one of a guest.</summary>
    public sealed class AccountPayloadTests
    {
        private const string Token = AccountSamples.Token;

        private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

        [Test]
        public void Account_RoundTripsVersionTokenAndCharacterId()
        {
            byte[] payload = ConnectionPayload.EncodeAccount("0.1.0", Token, 7);

            Assert.IsTrue(ConnectionPayload.TryDecodeLogin(payload, out string version, out ConnectionLogin login));
            Assert.AreEqual("0.1.0", version);
            Assert.IsTrue(login.IsAccount);
            Assert.AreEqual(Token, login.Token);
            Assert.AreEqual(7, login.CharacterId);
            Assert.AreEqual(default(CharacterChoice), login.Character);
        }

        [Test]
        public void Account_HasFourFields()
        {
            byte[] payload = ConnectionPayload.EncodeAccount("0.1.0", Token, 7);

            Assert.AreEqual("0.1.0\nacct1\n" + Token + "\n7", Encoding.UTF8.GetString(payload));
        }

        [Test]
        public void Account_LongestRealPayloadFitsTheLimit()
        {
            Assert.AreEqual(43, Token.Length, "length of the tokens the account service issues");

            byte[] payload = ConnectionPayload.EncodeAccount("2026.12.31-release-candidate-12", Token, long.MaxValue);

            Assert.LessOrEqual(payload.Length, ConnectionPayload.MaxBytes / 2);
            Assert.IsTrue(ConnectionPayload.TryDecodeLogin(payload, out _, out ConnectionLogin login));
            Assert.AreEqual(long.MaxValue, login.CharacterId);
        }

        [Test]
        public void Account_EncodeOfALoginChoosesTheLayout()
        {
            ConnectionLogin account = ConnectionLogin.Account(Token, 7);
            ConnectionLogin guest = ConnectionLogin.Guest(new CharacterChoice("Alva", 1, 0));

            Assert.AreEqual("0.1.0\nacct1\n" + Token + "\n7", Encoding.UTF8.GetString(ConnectionPayload.Encode("0.1.0", account)));
            Assert.AreEqual("0.1.0\nchar2\nAlva\n1\n0", Encoding.UTF8.GetString(ConnectionPayload.Encode("0.1.0", guest)));
        }

        [TestCase("0.1.0\nacct1\ntoken", Description = "character id missing")]
        [TestCase("0.1.0\nacct1\ntoken\n7\n0", Description = "one field too many")]
        [TestCase("0.1.0\nacct1", Description = "only the tag")]
        [TestCase("0.1.0\nacct1\n\n7", Description = "empty token")]
        [TestCase("0.1.0\nacct1\nto ken\n7", Description = "space in the token")]
        [TestCase("0.1.0\nacct1\ntok\ten\n7", Description = "control character in the token")]
        [TestCase("0.1.0\nacct1\ntök\n7", Description = "token outside ASCII")]
        [TestCase("0.1.0\nacct1\ntoken\n", Description = "empty character id")]
        [TestCase("0.1.0\nacct1\ntoken\nseven", Description = "character id is no number")]
        [TestCase("0.1.0\nacct1\ntoken\n7.5")]
        [TestCase("0.1.0\nacct1\ntoken\n-7")]
        [TestCase("0.1.0\nacct1\ntoken\n+7")]
        [TestCase("0.1.0\nacct1\ntoken\n 7")]
        [TestCase("0.1.0\nacct1\ntoken\n0", Description = "ids start at 1")]
        [TestCase("0.1.0\nacct1\ntoken\n9223372036854775808", Description = "beyond the largest id")]
        [TestCase("0.1.0\nacct2\ntoken\n7", Description = "unknown layout")]
        [TestCase("0.1.0\nACCT1\ntoken\n7")]
        public void Account_MalformedPayloadIsRejectedButTellsItsVersion(string text)
        {
            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(Bytes(text), out string version, out ConnectionLogin login));
            Assert.AreEqual("0.1.0", version);
            Assert.IsFalse(login.IsAccount);
            Assert.IsNull(login.Token);
        }

        [Test]
        public void Account_TokenLongerThanTheLimitIsRejected()
        {
            string longest = new('t', ConnectionPayload.MaxTokenLength);

            Assert.IsTrue(ConnectionPayload.TryDecodeLogin(Bytes("0.1.0\nacct1\n" + longest + "\n7"), out _, out _));
            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(Bytes("0.1.0\nacct1\n" + longest + "t\n7"), out _, out _));
        }

        [Test]
        public void Account_MissingOversizedOrInvalidBytesAreRejected()
        {
            byte[] oversized = ConnectionPayload.EncodeAccount("0.1.0", new string('t', ConnectionPayload.MaxBytes), 7);
            byte[] invalidUtf8 = { 0x30, 0x0A, 0xFF, 0xFE };

            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(null, out string version, out _));
            Assert.IsNull(version);
            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(new byte[0], out _, out _));
            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(oversized, out _, out _));
            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(invalidUtf8, out _, out _));
        }

        [Test]
        public void Account_PayloadIsNoGuestPayload()
        {
            byte[] payload = ConnectionPayload.EncodeAccount("0.1.0", Token, 7);

            Assert.IsFalse(ConnectionPayload.TryDecode(payload, out string version, out CharacterChoice character));
            Assert.AreEqual("0.1.0", version);
            Assert.AreEqual(default(CharacterChoice), character);
        }

        [Test]
        public void Guest_PayloadIsUnchangedAndDecodesAsAGuestLogin()
        {
            CharacterChoice sent = new("Älva O'Neil", 1, 0);
            byte[] payload = ConnectionPayload.Encode("0.1.0", sent);

            Assert.AreEqual("0.1.0\nchar2\nÄlva O'Neil\n1\n0", Encoding.UTF8.GetString(payload));
            Assert.IsTrue(ConnectionPayload.TryDecodeLogin(payload, out string version, out ConnectionLogin login));
            Assert.AreEqual("0.1.0", version);
            Assert.IsFalse(login.IsAccount);
            Assert.AreEqual(sent, login.Character);
            Assert.IsNull(login.Token);
            Assert.AreEqual(0, login.CharacterId);
            Assert.IsTrue(ConnectionPayload.TryDecode(payload, out _, out CharacterChoice character));
            Assert.AreEqual(sent, character);
        }

        [TestCase("0.1.0\nchar2\nAlva\n0")]
        [TestCase("0.1.0\nchar2\nAlva\nx\n0")]
        [TestCase("0.1.0\nchar1\nAlva\n0\n0")]
        public void Guest_GarbledPayloadIsRejectedByTheLoginDecoderToo(string text)
        {
            Assert.IsFalse(ConnectionPayload.TryDecodeLogin(Bytes(text), out string version, out _));
            Assert.AreEqual("0.1.0", version);
        }

        [Test]
        public void Guest_ANameThatLooksLikeAnAccountTagStaysAName()
        {
            byte[] payload = ConnectionPayload.Encode("0.1.0", new CharacterChoice("acct1", 0, 0));

            Assert.IsTrue(ConnectionPayload.TryDecodeLogin(payload, out _, out ConnectionLogin login));
            Assert.IsFalse(login.IsAccount);
            Assert.AreEqual("acct1", login.Character.Name);
        }
    }
}
