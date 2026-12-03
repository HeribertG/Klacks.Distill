// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The path rules of the MCP endpoint. <see cref="IsExactPath"/> is the ordinal <c>/mcp</c> the request guard exempts from its header
/// rule; <see cref="IsMcpPath"/> is every path routing could still send to the endpoint or to the UI fallback in its place (the segment
/// <c>mcp</c> in any letter case, with nothing around it but slashes, so <c>/MCP</c>, <c>/mcp/</c> and <c>//mcp</c> count), which the
/// gate answers itself.
/// </summary>
public static class McpRoutes
{
    public const string Pattern = "/mcp";
    public const string NoStore = "no-store";
    public const string BearerChallenge = "Bearer";

    private const string Segment = "mcp";
    private const char Separator = '/';

    public static bool IsExactPath(PathString path) => string.Equals(path.Value, Pattern, StringComparison.Ordinal);

    public static bool IsMcpPath(PathString path) =>
        path.HasValue && path.Value.AsSpan().Trim(Separator).Equals(Segment, StringComparison.OrdinalIgnoreCase);
}
