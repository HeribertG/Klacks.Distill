// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One MCP access token, in <c>mcp_access_token</c>. Only the lower-case hex SHA-256 of the token string is stored (<see cref="TokenHash"/>),
/// never the token; <see cref="DisplaySuffix"/> is its last four characters, shown in the settings list. A token is refused once it is
/// revoked or expired: <see cref="StateAt"/> and <see cref="ActiveAt"/> are the one rule for that (a revocation wins, a token whose expiry
/// equals the moment is expired), for one token and for a query. The string form names the type and the kind only, so a log line or an exception that prints it never shows the
/// hash, the suffix or the label.
/// </summary>
public class McpAccessToken
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(FieldLimits.McpLabelLength)]
    public string Label { get; set; } = string.Empty;

    [MaxLength(FieldLimits.McpTokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(FieldLimits.McpDisplaySuffixLength)]
    public string DisplaySuffix { get; set; } = string.Empty;

    public McpTokenKind Kind { get; set; }

    public McpAccessMode AccessMode { get; set; }

    public McpMasking Masking { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime ExpiresUtc { get; set; }

    public DateTime? RevokedUtc { get; set; }

    public Guid? OauthGrantId { get; set; }

    /// <param name="nowUtc">The moment the state is taken at</param>
    public McpTokenState StateAt(DateTime nowUtc) =>
        RevokedUtc is not null ? McpTokenState.Revoked : ExpiresUtc <= nowUtc ? McpTokenState.Expired : McpTokenState.Active;

    /// <summary>The query form of <see cref="StateAt"/> equal to <see cref="McpTokenState.Active"/>.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public static Expression<Func<McpAccessToken, bool>> ActiveAt(DateTime nowUtc) =>
        token => token.RevokedUtc == null && token.ExpiresUtc > nowUtc;

    public override string ToString() => $"{nameof(McpAccessToken)} {Kind}";
}
