// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Threading.RateLimiting;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Registers the flood brake <see cref="SessionRateLimit.PolicyName"/> for the routes that check a password or a code. In the internet
/// mode it is a fixed window per client address (the address after the trusted proxy, IPv6 by its /64 network, an unknown address shares
/// one window); the local mode gets no limiter. A refused request is 429 with <c>Retry-After</c> in whole seconds, like the persistent brake.
/// </summary>
public static class SessionRateLimitSetup
{
    /// <param name="services">The service collection that receives the rate limiter</param>
    public static IServiceCollection AddDistillSessionRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };
            options.AddPolicy(SessionRateLimit.PolicyName, Partition);
        });
        return services;
    }

    private static RateLimitPartition<string> Partition(HttpContext context)
    {
        if (!context.RequestServices.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet)
        {
            return RateLimitPartition.GetNoLimiter(SessionRateLimit.NoLimitPartition);
        }

        var key = AuthThrottleCounters.AddressKey(context.Connection.RemoteIpAddress?.ToString(), SessionRateLimit.PartitionPrefix);
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = SessionRateLimit.PermitsPerWindow,
            Window = TimeSpan.FromSeconds(SessionRateLimit.WindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }
}
