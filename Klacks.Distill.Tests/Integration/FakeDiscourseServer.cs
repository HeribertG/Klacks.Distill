// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.RegularExpressions;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The Discourse side of an integration test, in memory: one handler that answers the four authorisation routes (the scripted
/// <see cref="FakeDiscourseAuthorisationHandler"/>, on <see cref="DefaultHost"/> only) and the three read templates (one
/// <see cref="FakeDiscourseForum"/> per host, the own user answered by default). It is strict: every request that is not exactly one of
/// the seven allowed (method, host, path, query and header combination) is recorded in <see cref="Violations"/> and then throws, so
/// neither a stray request nor a request that leaves the shape the tests pin can pass unnoticed. Authorisation requests must carry
/// no key, client id, authorisation or cookie header and no query; read requests must carry the one key of their host and, for the
/// notification list, exactly the allowed query. Nothing leaves the process.
/// </summary>
internal sealed class FakeDiscourseServer : HttpMessageHandler
{
    internal const string DefaultHost = FakeDiscourseAuthorisationHandler.Host;
    internal const string KeyHeader = "User-Api-Key";
    internal const string ClientIdHeader = "User-Api-Client-Id";
    internal const string MePath = "session/current.json";
    internal const string OwnerId = "7";
    internal const string OwnerName = "owner";
    internal const string ListPath = FakeDiscourseForum.ListPath;

    private const string UserAgent = "Klacks.Distill";
    private const string AuthorizationHeader = "Authorization";
    private const string CookieHeader = "Cookie";
    private const string ContentTypeHeader = "Content-Type";
    private const string ContentLengthHeader = "Content-Length";
    private const string FilterByTypes = "filter_by_types";
    private const string FilterValue = "mentioned,replied,quoted,private_message";
    private const string LimitKey = "limit";
    private const string OffsetKey = "offset";
    private const string SilentKey = "silent";
    private const string SilentValue = "true";
    private const string PostPattern = "^posts/[0-9]+\\.json$";

    private static readonly string[] AllowedHeaders = ["User-Agent", "Accept"];
    private static readonly string[] AllowedQueryKeys = [FilterByTypes, LimitKey, OffsetKey, SilentKey];
    private static readonly Regex PostPath = new(PostPattern, RegexOptions.CultureInvariant);

    private static readonly (HttpMethod Method, string Path)[] AuthRoutes =
    [
        (HttpMethod.Head, FakeDiscourseAuthorisationHandler.ProbePath),
        (HttpMethod.Get, FakeDiscourseAuthorisationHandler.InfoPath),
        (HttpMethod.Post, FakeDiscourseAuthorisationHandler.DevicePath),
        (HttpMethod.Post, FakeDiscourseAuthorisationHandler.PollPath),
    ];

    private readonly Lock _gate = new();
    private readonly Dictionary<string, FakeDiscourseForum> _forums = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _keys = new(StringComparer.Ordinal);
    private readonly List<string> _violations = [];
    private readonly HttpMessageInvoker _authorisation;

    internal FakeDiscourseServer()
    {
        Authorisation = new FakeDiscourseAuthorisationHandler();
        _authorisation = new HttpMessageInvoker(Authorisation.Http, disposeHandler: false);
        Forum(DefaultHost);
    }

    internal FakeDiscourseAuthorisationHandler Authorisation { get; }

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
                return [.. Authorisation.Http.Requests, .. _forums.Values.SelectMany(forum => forum.Handler.Requests)];
            }
        }
    }

    internal FakeDiscourseForum Forum(string host = DefaultHost)
    {
        lock (_gate)
        {
            if (!_forums.TryGetValue(host, out var forum))
            {
                forum = new FakeDiscourseForum();
                forum.Handler.OnJson(MePath, DiscourseTestJson.Me(long.Parse(OwnerId, System.Globalization.CultureInfo.InvariantCulture), OwnerName));
                _forums[host] = forum;
            }

            return forum;
        }
    }

    internal void SetKey(string host, string key)
    {
        lock (_gate)
        {
            _keys[host] = key;
        }
    }

    internal string KeyOf(string host)
    {
        lock (_gate)
        {
            return _keys.GetValueOrDefault(host, FakeDiscourseAuthorisationHandler.Key);
        }
    }

    internal void Close()
    {
        Authorisation.Dispose();
        lock (_gate)
        {
            foreach (var forum in _forums.Values)
            {
                forum.Dispose();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var refusal = Refusal(request);
        if (refusal is not null)
        {
            lock (_gate)
            {
                _violations.Add(refusal);
            }

            throw new InvalidOperationException("The fake Discourse server refused a request: " + refusal);
        }

        var uri = request.RequestUri!;
        var path = uri.AbsolutePath.TrimStart('/');
        if (IsAuthRoute(request.Method, path))
        {
            return await _authorisation.SendAsync(request, cancellationToken);
        }

        using var invoker = new HttpMessageInvoker(Forum(uri.IdnHost).Handler, disposeHandler: false);
        return await invoker.SendAsync(request, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
    }

    private static bool IsAuthRoute(HttpMethod method, string path) => AuthRoutes.Any(route => route.Method == method && route.Path == path);

    private string? Refusal(HttpRequestMessage request)
    {
        var uri = request.RequestUri;
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0
            || uri.Fragment.Length > 0)
        {
            return "address shape";
        }

        bool known;
        lock (_gate)
        {
            known = _forums.ContainsKey(uri.IdnHost);
        }

        if (!known)
        {
            return "host";
        }

        var path = uri.AbsolutePath.TrimStart('/');
        if (IsAuthRoute(request.Method, path))
        {
            return AuthorisationRefusal(request, uri);
        }

        if (request.Method != HttpMethod.Get)
        {
            return "method " + request.Method.Method;
        }

        return ReadRefusal(request, uri, path);
    }

    private static string? AuthorisationRefusal(HttpRequestMessage request, Uri uri)
    {
        if (uri.IdnHost != DefaultHost)
        {
            return "authorisation host";
        }

        if (uri.Query.Length > 0)
        {
            return "authorisation query";
        }

        if (request.Headers.Contains(KeyHeader) || request.Headers.Contains(ClientIdHeader) || request.Headers.Contains(AuthorizationHeader)
            || request.Headers.Contains(CookieHeader))
        {
            return "authorisation credential header";
        }

        return HeaderRefusal(request, withKey: false, withBody: request.Method == HttpMethod.Post);
    }

    private string? ReadRefusal(HttpRequestMessage request, Uri uri, string path)
    {
        if (path == MePath || PostPath.IsMatch(path))
        {
            if (uri.Query.Length > 0)
            {
                return "read query";
            }
        }
        else if (path == ListPath)
        {
            if (QueryRefusal(uri) is { } query)
            {
                return query;
            }
        }
        else
        {
            return "read path";
        }

        if (request.Headers.Contains(ClientIdHeader) || request.Headers.Contains(AuthorizationHeader) || request.Headers.Contains(CookieHeader))
        {
            return "read foreign header";
        }

        if (!request.Headers.TryGetValues(KeyHeader, out var keys) || keys.Count() != 1 || keys.Single() != KeyOf(uri.IdnHost))
        {
            return "read key";
        }

        return HeaderRefusal(request, withKey: true, withBody: false);
    }

    private static string? QueryRefusal(Uri uri)
    {
        var query = QueryHelpers.ParseQuery(uri.Query);
        if (query.Keys.Any(key => !AllowedQueryKeys.Contains(key)) || query.Values.Any(value => value.Count != 1))
        {
            return "list query key";
        }

        if (query.GetValueOrDefault(FilterByTypes).ToString() != FilterValue || !query.ContainsKey(LimitKey)
            || query.GetValueOrDefault(SilentKey).ToString() != SilentValue)
        {
            return "list query value";
        }

        return null;
    }

    private static string? HeaderRefusal(HttpRequestMessage request, bool withKey, bool withBody)
    {
        var allowed = withKey ? [.. AllowedHeaders, KeyHeader] : AllowedHeaders;
        if (request.Headers.Select(header => header.Key).Any(name => !allowed.Contains(name, StringComparer.OrdinalIgnoreCase)))
        {
            return "header name";
        }

        if (request.Headers.UserAgent.ToString() != UserAgent)
        {
            return "user agent";
        }

        if (!request.Headers.Accept.Contains(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json)))
        {
            return "accept";
        }

        if (!withBody)
        {
            return request.Content is null ? null : "unexpected body";
        }

        if (request.Content is null
            || request.Content.Headers.Select(header => header.Key)
                .Any(name => !string.Equals(name, ContentTypeHeader, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(name, ContentLengthHeader, StringComparison.OrdinalIgnoreCase))
            || request.Content.Headers.ContentType?.MediaType != MediaTypeNames.Application.Json)
        {
            return "body shape";
        }

        return null;
    }
}
