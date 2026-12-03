// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The browser-origin rule of the MCP endpoint: a request without an <c>Origin</c> header passes (MCP clients send none); one with
/// more than one value, or with a value that is not in the allowed list, is refused. The list compares without regard to case.
/// </summary>
public static class McpOriginRule
{
    /// <param name="request">The incoming request</param>
    /// <param name="allowedOrigins">The origins of <c>Distill:Mcp:AllowedOrigins</c>; empty means none</param>
    public static bool IsRefused(HttpRequest request, IReadOnlyCollection<string> allowedOrigins)
    {
        if (!request.Headers.TryGetValue(HeaderNames.Origin, out var values) || values.Count == 0)
        {
            return false;
        }

        return values.Count != 1
            || !allowedOrigins.Any(allowed => string.Equals(allowed, values[0], StringComparison.OrdinalIgnoreCase));
    }
}
