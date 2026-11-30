using System.Text;
using NUnit.Framework;
using Riftstorm.Core.Web;
using Riftstorm.Game.UI;
using Tolik.Riftstorm.Runtime.ConnectionManagement;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers what a hosted client and the server exchange before a connection is
    /// approved, and the HUD scale derived from the window size.
    /// </summary>
    public sealed class ConnectionHandshakeTests
    {
        [Test]
        public void Payload_RoundTripsVersionAndName()
        {
            byte[] payload = ConnectionPayload.Encode("0.1.0", "Älva");

            Assert.IsTrue(ConnectionPayload.TryDecode(payload, out string version, out string playerName));
            Assert.AreEqual("0.1.0", version);
            Assert.AreEqual("Älva", playerName);
        }

        [Test]
        public void Payload_WithoutVersionIsRejected()
        {
            // Clients built before the handshake sent only the name.
            Assert.IsFalse(ConnectionPayload.TryDecode(Encoding.UTF8.GetBytes("Player"), out _, out _));
            Assert.IsFalse(ConnectionPayload.TryDecode(null, out _, out _));
            Assert.IsFalse(ConnectionPayload.TryDecode(new byte[0], out _, out _));
        }

        [Test]
        public void Payload_OversizedOrInvalidBytesAreRejected()
        {
            byte[] oversized = ConnectionPayload.Encode("0.1.0", new string('x', ConnectionPayload.MaxBytes));
            byte[] invalidUtf8 = { 0x30, 0x0A, 0xFF, 0xFE };

            Assert.IsFalse(ConnectionPayload.TryDecode(oversized, out _, out _));
            Assert.IsFalse(ConnectionPayload.TryDecode(invalidUtf8, out _, out _));
        }

        [Test]
        public void Rejection_VersionMismatchCarriesTheServerVersion()
        {
            ConnectStatus status = ConnectionRejection.ToStatus(ConnectionRejection.VersionMismatch("0.2.0"), out string detail);

            Assert.AreEqual(ConnectStatus.VersionMismatch, status);
            Assert.AreEqual("0.2.0", detail);
        }

        [Test]
        public void Rejection_MapsTheOtherReasons()
        {
            Assert.AreEqual(ConnectStatus.ServerFull, ConnectionRejection.ToStatus(ConnectionRejection.ServerFull, out _));
            Assert.AreEqual(ConnectStatus.VersionMismatch, ConnectionRejection.ToStatus(ConnectionRejection.InvalidRequest, out string detail));
            Assert.IsNull(detail);
            Assert.AreEqual(ConnectStatus.StartClientFailed, ConnectionRejection.ToStatus(string.Empty, out _));
            Assert.AreEqual(ConnectStatus.StartClientFailed, ConnectionRejection.ToStatus("SomethingElse", out _));
        }

        [Test]
        public void HostedPage_UsesHostAndPortOfAnHttpsPage()
        {
            Assert.IsTrue(HostedPage.TryParseSecurePage("https://riftstorm.example.org/index.html?x=1", out string host, out ushort port));
            Assert.AreEqual("riftstorm.example.org", host);
            Assert.AreEqual(443, port);

            Assert.IsTrue(HostedPage.TryParseSecurePage("https://riftstorm.example.org:8443/", out _, out port));
            Assert.AreEqual(8443, port);
        }

        [Test]
        public void HostedPage_IgnoresPlainHttpAndGarbage()
        {
            Assert.IsFalse(HostedPage.TryParseSecurePage("http://127.0.0.1:8090/", out _, out _));
            Assert.IsFalse(HostedPage.TryParseSecurePage(string.Empty, out _, out _));
            Assert.IsFalse(HostedPage.TryParseSecurePage("not a url", out _, out _));
        }

        [Test]
        public void HudScale_FitsTheReferenceAreaIntoAnyWindow()
        {
            Assert.AreEqual(1f, HudScale.Compute(1920f, 1080f), 0.0001f);
            Assert.AreEqual(2f, HudScale.Compute(3840f, 2160f), 0.0001f);
            Assert.AreEqual(0.5f, HudScale.Compute(960f, 600f), 0.0001f, "Die schmalere Achse bestimmt.");
            Assert.AreEqual(0.5f, HudScale.Compute(2560f, 540f), 0.0001f);
            Assert.AreEqual(1f, HudScale.Compute(0f, 0f), 0.0001f);
        }
    }
}
