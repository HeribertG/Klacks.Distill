// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;
using System.Text;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Sends one HTTP/1.0 request over a plain socket with the request path exactly as given, so that no client library can collapse dot
/// segments, unescape characters or merge slashes before the server sees the path. The server closes the connection after the answer.
/// </summary>
internal static class RawHttpClient
{
    private const string LineEnd = "\r\n";
    private const string HeaderSeparator = "\r\n\r\n";
    private const string HostHeader = "Host";
    private const char HeaderNameEnd = ':';
    private const int StatusCodePart = 1;
    private const int MaxStatusLineParts = 3;
    private const string Loopback = "127.0.0.1";
    private const string EmptyBodyLength = "Content-Length: 0";

    internal static async Task<RawHttpResponse> SendAsync(
        int port, string method, string rawPath, IReadOnlyDictionary<string, string>? headers = null)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(Loopback, port);
        var sent = headers ?? new Dictionary<string, string>();
        var request = new StringBuilder($"{method} {rawPath} HTTP/1.0{LineEnd}");
        if (!sent.Keys.Contains(HostHeader, StringComparer.OrdinalIgnoreCase))
        {
            request.Append($"{HostHeader}: {Loopback}:{port}{LineEnd}");
        }

        foreach (var header in sent)
        {
            request.Append($"{header.Key}: {header.Value}{LineEnd}");
        }

        request.Append($"{EmptyBodyLength}{LineEnd}{LineEnd}");
        var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request.ToString()));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(await reader.ReadToEndAsync());
    }

    private static RawHttpResponse Parse(string text)
    {
        var split = text.IndexOf(HeaderSeparator, StringComparison.Ordinal);
        var head = split < 0 ? text : text[..split];
        var body = split < 0 ? string.Empty : text[(split + HeaderSeparator.Length)..];
        var lines = head.Split(LineEnd);
        var status = int.Parse(lines[0].Split(' ', MaxStatusLineParts)[StatusCodePart]);
        var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(HeaderNameEnd);
            var name = line[..colon];
            var value = line[(colon + 1)..].Trim();
            parsed[name] = parsed.TryGetValue(name, out var existing) ? $"{existing},{value}" : value;
        }

        return new RawHttpResponse(status, parsed, body);
    }
}
