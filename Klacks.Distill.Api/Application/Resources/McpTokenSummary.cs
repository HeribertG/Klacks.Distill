// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One MCP token as the settings list shows it. It never carries the token or its hash.
/// </summary>
/// <param name="Id">The token id</param>
/// <param name="Label">The owner's name for the token</param>
/// <param name="DisplaySuffix">The last four characters of the token string</param>
/// <param name="Masking">Whether results for this token are pseudonymised</param>
/// <param name="AccessMode">What the token may do</param>
/// <param name="State">Active, expired or revoked</param>
/// <param name="CreatedUtc">When the token was created</param>
/// <param name="LastUsedUtc">When it was last used, null when never</param>
/// <param name="ExpiresUtc">When it stops working</param>
/// <param name="RevokedUtc">When the owner revoked it, null when not</param>
/// <param name="CallsLast30Days">How many calls the call log holds for it in the last <see cref="Domain.Constants.McpDefaults.CallCountWindowDays"/> days (the name keeps the wire field of the UI)</param>
public sealed record McpTokenSummary(
    Guid Id,
    string Label,
    string DisplaySuffix,
    McpMasking Masking,
    McpAccessMode AccessMode,
    McpTokenState State,
    DateTime CreatedUtc,
    DateTime? LastUsedUtc,
    DateTime ExpiresUtc,
    DateTime? RevokedUtc,
    int CallsLast30Days);
