// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that judges a Hacker News user name: 1 to <see cref="MaxLength"/> ASCII letters, digits, dashes or underscores. The
/// rule is deliberately wider than the sign-up rule reported by third parties (2 to 15 characters, unverified); whether a name exists
/// is decided by the API. Names are case-sensitive, so nothing here ever changes the case. The shape also keeps the name safe as one
/// path segment of a request.
/// </summary>
public static partial class HackerNewsUserName
{
    public const int MaxLength = 32;

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    public static bool IsUserName([NotNullWhen(true)] string? value) => value is not null && Shape().IsMatch(value);

    public static string? Normalize(string? input) => input?.Trim() is { } trimmed && IsUserName(trimmed) ? trimmed : null;
}
