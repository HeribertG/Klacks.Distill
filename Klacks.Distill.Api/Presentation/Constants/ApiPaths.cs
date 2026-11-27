// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Path rules of the API: everything below <see cref="Prefix"/> is API (request guard, session, no UI files, no UI fallback). A path
/// counts as an API path when its first non-empty segment is <c>api</c> in any letter case, so <c>//api/x</c> is one too; only the
/// canonical form <c>/api/...</c> is routed to a controller.
/// </summary>
public static class ApiPaths
{
    public const string Prefix = "/api";
    public const string FallbackPattern = "api/{**path}";

    private const string Segment = "api";
    private const char SegmentSeparator = '/';

    public static bool IsApiPath(PathString path)
    {
        if (!path.HasValue)
        {
            return false;
        }

        var remaining = path.Value.AsSpan().TrimStart(SegmentSeparator);
        var end = remaining.IndexOf(SegmentSeparator);
        var first = end < 0 ? remaining : remaining[..end];
        return first.Equals(Segment, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCanonicalApiPath(PathString path) => path.StartsWithSegments(Prefix);
}
