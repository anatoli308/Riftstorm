using System;
using UnityEngine;

namespace Riftstorm.Core.Web
{
    /// <summary>
    /// Describes the web page a browser client was loaded from. A client served over
    /// HTTPS reaches the game server through the same host: the reverse proxy
    /// terminates TLS and forwards <see cref="WebSocketPath"/> to the game server.
    /// </summary>
    public static class HostedPage
    {
        /// <summary>URL path the reverse proxy forwards to the game server.</summary>
        public const string WebSocketPath = "/ws";

        /// <summary>
        /// Game server endpoint of the hosting page. Returns <c>false</c> outside the
        /// browser and for pages served over plain HTTP, e.g. a local test server.
        /// </summary>
        public static bool TryGetGameEndpoint(out string host, out ushort port)
        {
            host = null;
            port = 0;
            return Application.platform == RuntimePlatform.WebGLPlayer
                && TryParseSecurePage(Application.absoluteURL, out host, out port);
        }

        /// <summary>Extracts host and port from an HTTPS page URL.</summary>
        public static bool TryParseSecurePage(string pageUrl, out string host, out ushort port)
        {
            host = null;
            port = 0;
            if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }
            host = uri.Host;
            port = (ushort)uri.Port;
            return true;
        }
    }
}
