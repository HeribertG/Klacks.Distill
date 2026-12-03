// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Claims;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// Builds the principal of a signed-in MCP token and reads it back. The principal holds the token id, the access mode and the masking
/// as claims of the scheme <see cref="McpClaimTypes.Scheme"/>, and no name. Reading accepts only the exact enum names, so a missing or
/// unknown value gives null and the caller refuses the call.
/// </summary>
public static class McpPrincipalReader
{
    /// <param name="token">The active token the request signed in with</param>
    public static ClaimsPrincipal Create(McpAccessToken token) =>
        new(new ClaimsIdentity(
            [
                new Claim(McpClaimTypes.TokenId, token.Id.ToString(McpDefaults.TokenIdGuidFormat, CultureInfo.InvariantCulture)),
                new Claim(McpClaimTypes.AccessMode, token.AccessMode.ToString()),
                new Claim(McpClaimTypes.Masking, token.Masking.ToString()),
            ],
            McpClaimTypes.Scheme));

    /// <param name="user">The principal of the request</param>
    public static McpTokenClaims? Read(ClaimsPrincipal user)
    {
        if (user.Identity is not { IsAuthenticated: true, AuthenticationType: McpClaimTypes.Scheme }
            || !Guid.TryParseExact(user.FindFirstValue(McpClaimTypes.TokenId), McpDefaults.TokenIdGuidFormat, out var tokenId)
            || !TryExactName(user.FindFirstValue(McpClaimTypes.AccessMode), out McpAccessMode accessMode)
            || !TryExactName(user.FindFirstValue(McpClaimTypes.Masking), out McpMasking masking))
        {
            return null;
        }

        return new McpTokenClaims(tokenId, accessMode, masking);
    }

    private static bool TryExactName<TEnum>(string? value, out TEnum result) where TEnum : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(candidate.ToString(), value, StringComparison.Ordinal))
            {
                result = candidate;
                return true;
            }
        }

        result = default;
        return false;
    }
}
