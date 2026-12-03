// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The lock a token creation takes on <c>mcp_access_token</c> for the rest of its transaction. The mode conflicts with itself, so two
/// creations count and insert one after the other, while reads of the table (the sign-in lookup, the list) go on.
/// </summary>
public static class McpTokenTableLock
{
    public const string Sql = $"LOCK TABLE {McpCheckConstraints.TableToken} IN SHARE ROW EXCLUSIVE MODE";
}
