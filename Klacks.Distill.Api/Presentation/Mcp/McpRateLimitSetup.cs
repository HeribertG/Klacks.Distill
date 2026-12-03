// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The call limit of the MCP endpoint: <see cref="McpDefaults.CallsPerMinute"/> calls per fixed window of
/// <see cref="McpDefaults.RateLimitWindowSeconds"/> seconds for each token, counted by the token id of the signed-in principal (a window
/// per token; a principal without one shares one window), no queue, answer 429. The limiter must run after the authorization step: before
/// it the principal is not yet known.
/// </summary>
public static class McpRateLimitSetup
{
    public static IServiceCollection AddDistillMcpRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(
                McpDefaults.RateLimitPolicy,
                context => RateLimitPartition.GetFixedWindowLimiter(
                    PartitionKey(context.User),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = McpDefaults.CallsPerMinute,
                        Window = TimeSpan.FromSeconds(McpDefaults.RateLimitWindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }));
        });

    private static string PartitionKey(ClaimsPrincipal user) =>
        McpPrincipalReader.Read(user)?.TokenId.ToString(McpDefaults.TokenIdGuidFormat, CultureInfo.InvariantCulture) ?? McpDefaults.UnidentifiedRateLimitKey;
}
