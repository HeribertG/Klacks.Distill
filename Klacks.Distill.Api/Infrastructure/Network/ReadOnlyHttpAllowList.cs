// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The code-level allow-list of a read-only HTTP client. It is built from path templates such as <c>api/v1/notifications/{id}</c>,
/// where <c>{id}</c> stands for one segment that the caller-supplied predicate accepts. A request passes only when its method is GET
/// (a fixed rule of this class, not a parameter) and its path equals a template segment by segment; a query, a fragment, an empty or
/// extra segment and any other method are refused before anything is sent.
/// </summary>
public sealed class ReadOnlyHttpAllowList
{
    /// <summary>
    /// The path-template segment that stands for one id.
    /// </summary>
    public const string IdPlaceholder = "{id}";

    private const char SegmentSeparator = '/';
    private const char QueryMark = '?';
    private const char FragmentMark = '#';

    private readonly string[][] _templates;
    private readonly Func<string, bool> _isIdSegment;

    /// <summary>
    /// Creates the list.
    /// </summary>
    /// <param name="templates">The allowed paths; <c>{id}</c> marks one id segment</param>
    /// <param name="isIdSegment">Says whether a path segment is an acceptable id</param>
    public ReadOnlyHttpAllowList(IEnumerable<string> templates, Func<string, bool> isIdSegment)
    {
        _templates = templates.Select(template => Segments(template)).ToArray();
        _isIdSegment = isIdSegment;
    }

    /// <summary>
    /// True when the request is a GET on an allowed path.
    /// </summary>
    /// <param name="method">The HTTP method</param>
    /// <param name="path">The path without query and fragment, with or without one leading slash</param>
    public bool IsAllowed(HttpMethod method, string path)
    {
        if (method != HttpMethod.Get || path.Contains(QueryMark) || path.Contains(FragmentMark))
        {
            return false;
        }

        var segments = Segments(path);
        return segments.All(segment => segment.Length > 0) && _templates.Any(template => Matches(template, segments));
    }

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
        template.Length == segments.Length
        && template.Zip(segments).All(pair =>
            pair.First == IdPlaceholder ? _isIdSegment(pair.Second) : string.Equals(pair.First, pair.Second, StringComparison.Ordinal));
}
