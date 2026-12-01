// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The rule on the OAuth scopes of the Mastodon application a pasted token belongs to. Distill is read-only: only <c>read</c>,
/// <c>read:*</c> and <c>profile</c> are accepted. A scope that is not read-only is reported to the owner only from the fixed
/// vocabulary of Mastodon's documented scopes; any other string (text a server made up) is collapsed to <see cref="OtherScope"/>,
/// so a hostile server can never put text into an answer of Distill.
/// </summary>
public static class MastodonScopeRule
{
    public const string OtherScope = "other";
    public const int MaxReportedScopes = 10;
    public const string NotificationsScope = "read:notifications";
    public const string IdentityScope = "profile";
    public const string LegacyIdentityScope = "read:accounts";

    private const string ReadScope = "read";
    private const string ReadPrefix = "read:";
    private const char ScopeSeparator = ' ';
    private const char Underscore = '_';

    private static readonly HashSet<string> KnownWritableScopes = new(StringComparer.Ordinal)
    {
        "write", "write:accounts", "write:blocks", "write:bookmarks", "write:conversations", "write:favourites", "write:filters",
        "write:follows", "write:lists", "write:media", "write:mutes", "write:notifications", "write:reports", "write:statuses",
        "follow", "push",
        "admin:read", "admin:read:accounts", "admin:read:reports", "admin:read:domain_allows", "admin:read:domain_blocks",
        "admin:read:ip_blocks", "admin:read:email_domain_blocks", "admin:read:canonical_email_blocks",
        "admin:write", "admin:write:accounts", "admin:write:reports", "admin:write:domain_allows", "admin:write:domain_blocks",
        "admin:write:ip_blocks", "admin:write:email_domain_blocks", "admin:write:canonical_email_blocks",
    };

    /// <summary>
    /// True for <c>read</c>, <c>profile</c> and <c>read:</c> followed by lower-case letters and underscores.
    /// </summary>
    public static bool IsReadOnly(string scope) =>
        scope == ReadScope
        || scope == IdentityScope
        || (scope.StartsWith(ReadPrefix, StringComparison.Ordinal)
            && scope.Length > ReadPrefix.Length
            && scope[ReadPrefix.Length..].All(character => char.IsAsciiLetterLower(character) || character == Underscore));

    /// <summary>
    /// Every registered scope that is not read-only, reported from the fixed vocabulary only (anything else becomes
    /// <see cref="OtherScope"/>), distinct, in ordinal order, at most <see cref="MaxReportedScopes"/>.
    /// </summary>
    /// <param name="registered">The scopes the application registered</param>
    public static IReadOnlyList<string> WritableScopes(IEnumerable<string> registered) =>
        registered
            .Where(scope => !IsReadOnly(scope))
            .Select(scope => KnownWritableScopes.Contains(scope) ? scope : OtherScope)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Take(MaxReportedScopes)
            .ToList();

    /// <summary>
    /// Splits a space-separated scope string into distinct, trimmed, non-empty scopes.
    /// </summary>
    /// <param name="spaceSeparated">The scope string of an answer, or null</param>
    public static IReadOnlyList<string> Split(string? spaceSeparated) =>
        (spaceSeparated ?? string.Empty)
            .Split(ScopeSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToList();
}
