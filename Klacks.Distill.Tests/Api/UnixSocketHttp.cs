// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The way a reverse proxy on the same server reaches the API in the internet mode: the binding URL of a unix domain socket and an
/// HTTP client whose every connection goes to that socket file (the request URL only names the host the server sees).
/// </summary>
internal static class UnixSocketHttp
{
    private const string UrlPrefix = "http://unix:/";
    private const string SocketFileName = "api.sock";

    /// <summary>
    /// A socket path in the given folder (a unix socket path is limited to about 100 characters). On Windows the drive is left out (the
    /// path stays rooted on the current drive, written with forward slashes): the test host reads every listening address as a URI, and
    /// <c>unix:C:/...</c> or <c>unix:\...</c> is none.
    /// </summary>
    /// <param name="folder">The test folder; it is created</param>
    internal static string SocketPathIn(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.GetFullPath(Path.Combine(folder, SocketFileName));
        var volume = Path.GetPathRoot(path)!.TrimEnd(Path.DirectorySeparatorChar);
        return OperatingSystem.IsWindows() ? path[volume.Length..].Replace(Path.DirectorySeparatorChar, '/') : path;
    }

    /// <summary>The binding URL Kestrel reads for the socket file.</summary>
    /// <param name="socketPath">The socket file</param>
    internal static string UrlOf(string socketPath) => UrlPrefix + socketPath.TrimStart('/');

    /// <summary>An HTTP client that connects to the socket file for every request; no cookies, no redirects.</summary>
    /// <param name="socketPath">The socket file</param>
    /// <param name="host">The host the requests name; the hop itself is plain HTTP, as from the proxy</param>
    internal static HttpClient Client(string socketPath, string host) =>
        new(new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        })
        {
            BaseAddress = new Uri(Uri.UriSchemeHttp + Uri.SchemeDelimiter + host),
        };
}
