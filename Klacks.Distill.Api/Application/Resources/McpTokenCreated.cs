// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a created MCP token. <see cref="PlainKey"/> is the only time the token string leaves the server; the string form of
/// this record leaves it out.
/// </summary>
/// <param name="Id">The token id</param>
/// <param name="Label">The trimmed label</param>
/// <param name="DisplaySuffix">The last four characters of the token string</param>
/// <param name="Masking">Whether results for this token are pseudonymised</param>
/// <param name="AccessMode">What the token may do</param>
/// <param name="CreatedUtc">When the token was created</param>
/// <param name="ExpiresUtc">When it stops working</param>
/// <param name="PlainKey">The token string, shown once</param>
public sealed record McpTokenCreated(
    Guid Id,
    string Label,
    string DisplaySuffix,
    McpMasking Masking,
    McpAccessMode AccessMode,
    DateTime CreatedUtc,
    DateTime ExpiresUtc,
    string PlainKey)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
