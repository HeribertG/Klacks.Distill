// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Tests.Infrastructure;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The Misskey side of an integration test, in memory: one handler that answers the six routes of the allow-list for every
/// <see cref="FakeMisskeyHost"/> it knows. It is strict and independent of the application's own guard: every request that is not
/// exactly one of the six allowed shapes (method, host, path without query, headers, body keys and values) is recorded in
/// <see cref="Violations"/> and then throws, so neither a stray request nor a request that leaves the shape the tests pin can pass
/// unnoticed. A body holding the key <c>i</c>, <c>markAsRead: true</c> or the host's token is refused whatever the route; the meta and
/// the check route must carry no <c>Authorization</c> header and the check no body; a read route must carry the bearer token of its
/// host and nothing else. Nothing leaves the process.
/// </summary>
internal sealed class StrictMisskeyServer : HttpMessageHandler
{
    internal const string DefaultHost = "misskey.example";
    internal const string CheckSuffix = "/check";
    internal const string UserAgent = "Klacks.Distill";
    internal const string BearerScheme = "Bearer";

    private const string AuthorizationHeader = "Authorization";
    private const string ContentTypeHeader = "Content-Type";
    private const string ContentLengthHeader = "Content-Length";
    private const string CheckPattern = "^api/miauth/[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}/check$";
    private const string ForbiddenKey = "i";
    private const string MarkAsRead = "markAsRead";
    private const int ProbeLimit = 1;
    private const int PageSize = 50;
    private const int ChatPartnerLimit = 20;

    private static readonly Regex CheckPath = new(CheckPattern, RegexOptions.CultureInvariant);
    private static readonly string[] AddressedTypes = ["mention", "reply", "quote"];
    private static readonly string[] AllowedHeaders = ["User-Agent", "Accept"];
    private static readonly string[] BoundKeys = ["sinceId", "untilId"];

    private static readonly string[] ReadPaths =
        [FakeMisskeyServer.ListPath, FakeMisskeyServer.ChatPath, FakeMisskeyServer.NotePath, FakeMisskeyServer.MessagePath];

    private readonly Lock _gate = new();
    private readonly Dictionary<string, FakeMisskeyHost> _hosts = new(StringComparer.Ordinal);
    private readonly List<string> _violations = [];

    internal StrictMisskeyServer()
    {
        Host(DefaultHost);
    }

    internal IReadOnlyList<string> Violations
    {
        get
        {
            lock (_gate)
            {
                return [.. _violations];
            }
        }
    }

    internal IReadOnlyList<FakeHttpRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _hosts.Values.SelectMany(host => host.Handler.Requests)];
            }
        }
    }

    internal FakeMisskeyHost Host(string host = DefaultHost)
    {
        lock (_gate)
        {
            if (!_hosts.TryGetValue(host, out var known))
            {
                known = new FakeMisskeyHost(host);
                _hosts[host] = known;
            }

            return known;
        }
    }

    internal void Close()
    {
        lock (_gate)
        {
            foreach (var host in _hosts.Values)
            {
                host.Dispose();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var refusal = Refusal(request, body);
        if (refusal is not null)
        {
            lock (_gate)
            {
                _violations.Add(refusal);
            }

            throw new InvalidOperationException("The fake Misskey server refused a request: " + refusal);
        }

        var uri = request.RequestUri!;
        var path = uri.AbsolutePath.TrimStart('/');
        var host = Host(uri.IdnHost);
        if (CheckPath.IsMatch(path))
        {
            host.Handler.On(path, host.Check);
        }

        using var invoker = new HttpMessageInvoker(host.Handler, disposeHandler: false);
        return await invoker.SendAsync(request, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
    }

    private static string? HeaderRefusal(HttpRequestMessage request, bool withToken)
    {
        var allowed = withToken ? [.. AllowedHeaders, AuthorizationHeader] : AllowedHeaders;
        if (request.Headers.Select(header => header.Key).Any(name => !allowed.Contains(name, StringComparer.OrdinalIgnoreCase)))
        {
            return "header name";
        }

        if (request.Headers.UserAgent.ToString() != UserAgent)
        {
            return "user agent";
        }

        return request.Headers.Accept.Contains(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json)) ? null : "accept";
    }

    private static string? ContentRefusal(HttpRequestMessage request)
    {
        if (request.Content is null)
        {
            return "body shape";
        }

        var foreign = request.Content.Headers.Select(header => header.Key).Any(name =>
            !string.Equals(name, ContentTypeHeader, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(name, ContentLengthHeader, StringComparison.OrdinalIgnoreCase));
        return foreign || request.Content.Headers.ContentType?.MediaType != MediaTypeNames.Application.Json ? "body shape" : null;
    }

    private static string? BodyRefusal(string path, string body)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(body);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return "body not json";
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return "body not an object";
        }

        var keys = root.EnumerateObject().Select(property => property.Name).ToList();
        if (keys.Contains(ForbiddenKey, StringComparer.Ordinal))
        {
            return "body holds i";
        }

        if (keys.Count != keys.Distinct(StringComparer.Ordinal).Count())
        {
            return "body repeats a key";
        }

        if (root.TryGetProperty(MarkAsRead, out var mark) && mark.ValueKind != JsonValueKind.False)
        {
            return "markAsRead is not false";
        }

        return path switch
        {
            FakeMisskeyHost.MetaPath => ShapeRefusal(keys, root, ["detail"], ["detail"], property => property.ValueKind == JsonValueKind.False),
            FakeMisskeyServer.ListPath => ListRefusal(keys, root),
            FakeMisskeyServer.ChatPath => ChatRefusal(keys, root),
            FakeMisskeyServer.NotePath => ShapeRefusal(keys, root, ["noteId"], ["noteId"], property => property.ValueKind == JsonValueKind.String),
            _ => ShapeRefusal(keys, root, ["messageId"], ["messageId"], property => property.ValueKind == JsonValueKind.String),
        };
    }

    private static string? ChatRefusal(List<string> keys, JsonElement root)
    {
        if (ShapeRefusal(keys, root, ["limit", "room"], ["limit", "room"], _ => true) is { } shape)
        {
            return shape;
        }

        var limit = root.GetProperty("limit");
        var limitOk = limit.ValueKind == JsonValueKind.Number && limit.TryGetInt32(out var count) && (count == ProbeLimit || count == ChatPartnerLimit);
        return limitOk && root.GetProperty("room").ValueKind == JsonValueKind.False ? null : "chat body value";
    }

    private static string? ListRefusal(List<string> keys, JsonElement root)
    {
        if (!root.TryGetProperty(MarkAsRead, out _))
        {
            return "markAsRead missing";
        }

        if (!root.TryGetProperty("includeTypes", out var types) || types.ValueKind != JsonValueKind.Array
            || !types.EnumerateArray().Select(type => type.GetString()).SequenceEqual(AddressedTypes))
        {
            return "includeTypes";
        }

        if (!root.TryGetProperty("limit", out var limit) || limit.ValueKind != JsonValueKind.Number || !limit.TryGetInt32(out var count)
            || (count != ProbeLimit && count != PageSize))
        {
            return "limit";
        }

        return keys.Any(key => key is not ("limit" or MarkAsRead or "includeTypes" or "sinceId" or "untilId"))
            || BoundKeys.Any(key => root.TryGetProperty(key, out var id) && id.ValueKind != JsonValueKind.String)
            ? "list key"
            : null;
    }

    private static string? ShapeRefusal(
        List<string> keys, JsonElement root, string[] allowed, string[] required, Func<JsonElement, bool> valueOk)
    {
        if (keys.Any(key => !allowed.Contains(key, StringComparer.Ordinal)) || required.Any(key => !keys.Contains(key, StringComparer.Ordinal)))
        {
            return "body keys";
        }

        return keys.All(key => valueOk(root.GetProperty(key))) ? null : "body value";
    }

    private string? Refusal(HttpRequestMessage request, string? body)
    {
        var uri = request.RequestUri;
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0
            || uri.Fragment.Length > 0 || uri.Query.Length > 0)
        {
            return "address shape";
        }

        FakeMisskeyHost? known;
        lock (_gate)
        {
            _hosts.TryGetValue(uri.IdnHost, out known);
        }

        if (known is null)
        {
            return "host";
        }

        if (request.Method != HttpMethod.Post)
        {
            return "method " + request.Method.Method;
        }

        var path = uri.AbsolutePath.TrimStart('/');
        if (CheckPath.IsMatch(path))
        {
            return TokenlessRefusal(request, body, withBody: false);
        }

        if (path == FakeMisskeyHost.MetaPath)
        {
            return TokenlessRefusal(request, body, withBody: true) ?? BodyRefusal(path, body!);
        }

        return ReadPaths.Contains(path) ? ReadRefusal(request, known, path, body) : "path";
    }

    private static string? TokenlessRefusal(HttpRequestMessage request, string? body, bool withBody)
    {
        if (request.Headers.Contains(AuthorizationHeader))
        {
            return "authorization on a tokenless route";
        }

        if (HeaderRefusal(request, withToken: false) is { } header)
        {
            return header;
        }

        if (!withBody)
        {
            return request.Content is null && body is null ? null : "unexpected body";
        }

        return ContentRefusal(request);
    }

    private static string? ReadRefusal(HttpRequestMessage request, FakeMisskeyHost host, string path, string? body)
    {
        var authorization = request.Headers.Authorization;
        if (authorization is null || authorization.Scheme != BearerScheme || authorization.Parameter != host.Token)
        {
            return "read token";
        }

        if (HeaderRefusal(request, withToken: true) is { } header)
        {
            return header;
        }

        if (ContentRefusal(request) is { } content)
        {
            return content;
        }

        return body!.Contains(host.Token, StringComparison.Ordinal) ? "token in body" : BodyRefusal(path, body);
    }
}
