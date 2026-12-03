// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// A freshly generated MCP token: the plain string (shown once, never stored), the lower-case hex SHA-256 of it that is stored, and the
/// last four characters shown in the list. The string form leaves the plain key out.
/// </summary>
/// <param name="PlainKey">The token string, handed to the owner once</param>
/// <param name="Hash">Lower-case hex SHA-256 of the whole token string</param>
/// <param name="DisplaySuffix">The last four characters of the token string</param>
public sealed record McpGeneratedToken(string PlainKey, string Hash, string DisplaySuffix)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(DisplaySuffix)).Append(" = ").Append(DisplaySuffix);
        return true;
    }
}
