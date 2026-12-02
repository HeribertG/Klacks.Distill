// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The code-level allow-list of a read-only HTTP client. It is built from routes (method and path template, such as
/// <c>api/v1/notifications/{id}</c> or <c>v0/item/{item}.json</c>). A template segment may start with a named placeholder, optionally
/// followed by a literal suffix: the request segment must end with that suffix and the part before it must pass the placeholder's own
/// predicate. A request passes only when its method is GET (every route must be GET, a route with another method is refused at
/// construction) and its path equals a template segment by segment; a query, a fragment, an empty or extra segment and any other
/// method are refused before anything is sent. Whatever the placeholder predicates say, a segment holding <c>%</c> or <c>\</c> and the
/// segments <c>.</c> and <c>..</c> are refused. A template that names a placeholder without a predicate is refused at construction.
/// The host predicate (required) says which hosts a request may go to; it is applied by <see cref="ReadOnlyRequestGuardHandler"/>.
/// A route may carry its own <see cref="QueryRule"/> (<see cref="RouteOf"/> returns it to the guard); a rule whose required keys are
/// not all among its allowed keys is refused at construction.
/// </summary>
public sealed class ReadOnlyHttpAllowList
{
    private const char SegmentSeparator = '/';
    private const char EscapeMark = '%';
    private const char Backslash = '\\';
    private const string CurrentSegment = ".";
    private const string ParentSegment = "..";
    private const char QueryMark = '?';
    private const char FragmentMark = '#';
    private const char PlaceholderStart = '{';
    private const string OnlyGetMessage = "A read-only allow-list accepts only GET routes.";
    private const string UnknownPlaceholderMessage = "A path template names a placeholder without a predicate.";
    private const string UnknownRequiredKeyMessage = "A query rule requires a key it does not allow.";

    private readonly AllowedRoute[] _routes;
    private readonly string[][] _templates;
    private readonly IReadOnlyDictionary<string, Func<string, bool>> _placeholders;
    private readonly Func<string, bool> _isAllowedHost;

    /// <summary>
    /// Creates the list.
    /// </summary>
    /// <param name="routes">The allowed routes; only GET is accepted in this stage</param>
    /// <param name="placeholders">Each placeholder (such as <c>{item}</c>) with the predicate its segment part must pass</param>
    /// <param name="isAllowedHost">The hosts a request may go to</param>
    public ReadOnlyHttpAllowList(
        IEnumerable<AllowedRoute> routes, IReadOnlyDictionary<string, Func<string, bool>> placeholders, Func<string, bool> isAllowedHost)
    {
        _routes = routes.ToArray();
        if (_routes.Any(route => route.Method != HttpMethod.Get))
        {
            throw new ArgumentException(OnlyGetMessage, nameof(routes));
        }

        _placeholders = placeholders;
        _templates = _routes.Select(route => Segments(route.Template)).ToArray();
        if (_templates.SelectMany(segments => segments).Any(segment => segment.Contains(PlaceholderStart) && PlaceholderOf(segment) is null))
        {
            throw new ArgumentException(UnknownPlaceholderMessage, nameof(placeholders));
        }

        if (_routes.Any(route => route.Query is { } rule && !rule.Required.All(rule.Values.ContainsKey)))
        {
            throw new ArgumentException(UnknownRequiredKeyMessage, nameof(routes));
        }

        _isAllowedHost = isAllowedHost;
    }

    /// <summary>
    /// True when the request is a GET on an allowed path.
    /// </summary>
    /// <param name="method">The HTTP method</param>
    /// <param name="path">The path without query and fragment, with or without one leading slash</param>
    public bool IsAllowed(HttpMethod method, string path) => RouteOf(method, path) is not null;

    /// <summary>
    /// The first route a GET on the path matches, with its query rule, or null when <see cref="IsAllowed"/> would be false. Routes are
    /// tried in the order they were given, so when two templates match the same path the first one wins and only its query rule applies.
    /// </summary>
    /// <param name="method">The HTTP method</param>
    /// <param name="path">The path without query and fragment, with or without one leading slash</param>
    public AllowedRoute? RouteOf(HttpMethod method, string path)
    {
        if (method != HttpMethod.Get || path.Contains(QueryMark) || path.Contains(FragmentMark))
        {
            return null;
        }

        var segments = Segments(path);
        if (!segments.All(segment => segment.Length > 0))
        {
            return null;
        }

        return _routes.Where((route, index) => route.Method == method && Matches(_templates[index], segments)).FirstOrDefault();
    }

    /// <summary>
    /// True when a request may go to the host.
    /// </summary>
    /// <param name="host">The host of the request address</param>
    public bool IsAllowedHost(string host) => _isAllowedHost(host);

    /// <summary>
    /// Throws <see cref="ReadOnlyRequestRefusedException"/> unless <see cref="IsAllowed"/>.
    /// </summary>
    /// <param name="method">The HTTP method</param>
    /// <param name="path">The path without query and fragment</param>
    public void EnsureAllowed(HttpMethod method, string path)
    {
        if (!IsAllowed(method, path))
        {
            throw new ReadOnlyRequestRefusedException();
        }
    }

    private static string[] Segments(string path) =>
        (path.StartsWith(SegmentSeparator) ? path[1..] : path).Split(SegmentSeparator);

    private bool Matches(string[] template, string[] segments) =>
        template.Length == segments.Length && template.Zip(segments).All(pair => SegmentMatches(pair.First, pair.Second));

    private bool SegmentMatches(string template, string segment)
    {
        if (segment.Contains(EscapeMark) || segment.Contains(Backslash) || segment is CurrentSegment or ParentSegment)
        {
            return false;
        }

        if (PlaceholderOf(template) is not { } placeholder)
        {
            return string.Equals(template, segment, StringComparison.Ordinal);
        }

        var suffix = template[placeholder.Length..];
        return segment.Length > suffix.Length
            && segment.EndsWith(suffix, StringComparison.Ordinal)
            && _placeholders[placeholder](segment[..^suffix.Length]);
    }

    private string? PlaceholderOf(string templateSegment) =>
        _placeholders.Keys.FirstOrDefault(key => templateSegment.StartsWith(key, StringComparison.Ordinal)
            && templateSegment.IndexOf(PlaceholderStart, key.Length) < 0);
}
