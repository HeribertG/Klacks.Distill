// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of "mark all shown done": at least one note, at most <see cref="MaxBulkDoneCount"/> in one request (a larger backlog is
/// cleared in steps with a narrower filter). The list time the UI sends back may lie at most <see cref="MaxListedAtAheadSeconds"/>
/// after the server's clock (room for a small clock correction between the counts and the request, never more).
/// <see cref="ListedAtFormat"/> is the one text form of that list time: ISO 8601 with up to seven fraction digits and <c>Z</c> or an
/// offset (a form without one is refused). <see cref="DigestPattern"/> is the one form of the digest of a tab the counts answer with:
/// an MD5 in 32 lowercase hex digits.
/// </summary>
public static class NoteStateLimits
{
    public const int MinBulkDoneCount = 1;

    public const int MaxBulkDoneCount = 100_000;

    public const int MaxListedAtAheadSeconds = 5;

    public const string ListedAtFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK";

    public const string DigestPattern = "^[0-9a-f]{32}$";
}
