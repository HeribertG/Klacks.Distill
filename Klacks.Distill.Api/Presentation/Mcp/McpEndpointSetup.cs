// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// Wires the MCP server: the SDK in stateless mode with the server name, its version and the fixed instructions, the four handlers of
/// <see cref="McpEndpointHandlers"/> (tools and resources; no prompts), the message filter that logs discover and initialize, the call
/// gate, the pseudonym maps, the call limits and the call limit per token; the token scheme <see cref="McpClaimTypes.Scheme"/> (added
/// without changing the default scheme, so the owner's cookie stays the fallback for every other route) and the policy
/// <see cref="McpPolicies.Token"/>, which accepts only that scheme. <see cref="MapDistillMcp"/> maps the SDK endpoint on
/// <see cref="McpRoutes.Pattern"/>, marks it with <see cref="DistillMcpEndpointMetadata"/> and requires that policy and the rate limit.
/// The request guard, <see cref="McpGateMiddleware"/> and the rate limiter sit around the endpoint in <c>Program</c>.
/// </summary>
public static class McpEndpointSetup
{
    private const string UnknownVersion = "0.0.0";

    public static IServiceCollection AddDistillMcpServer(this IServiceCollection services)
    {
        services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = McpDefaults.ServerName, Version = ServerVersion() };
                options.ServerInstructions = McpServerTexts.Instructions;
            })
            .WithHttpTransport(transport => transport.SessionMode = HttpServerSessionMode.Stateless)
            .WithMessageFilters(filters => filters.AddIncomingFilter(McpMessageAudit.Wrap))
            .WithListToolsHandler((request, cancellationToken) =>
                Handlers(request.Services).ListToolsAsync(request, cancellationToken))
            .WithCallToolHandler((request, cancellationToken) =>
                Handlers(request.Services).CallToolAsync(request, cancellationToken))
            .WithListResourcesHandler((request, cancellationToken) =>
                Handlers(request.Services).ListResourcesAsync(request, cancellationToken))
            .WithReadResourceHandler((request, cancellationToken) =>
                Handlers(request.Services).ReadResourceAsync(request, cancellationToken));
        services.AddLogging(logging => logging.AddFilter(McpDefaults.SdkLogCategory, LogLevel.None));
        services.TryAddSingleton(McpCallLimits.Default);
        services.AddSingleton<McpTokenCallGate>();
        services.AddSingleton<McpPseudonymMapStore>();
        services.AddScoped<McpSessionFactory>();
        services.AddScoped<McpToolCatalog>();
        services.AddScoped<McpKnowledgeResources>();
        services.AddScoped<McpSkillCallHandler>();
        services.AddScoped<McpCallRecorder>();
        services.AddScoped<McpEndpointHandlers>();
        services.AddDistillMcpRateLimit();
        services.AddAuthentication()
            .AddScheme<DistillMcpTokenSchemeOptions, DistillMcpTokenAuthenticationHandler>(McpClaimTypes.Scheme, configureOptions: null);
        services.AddAuthorization(options => options.AddPolicy(
            McpPolicies.Token,
            new AuthorizationPolicyBuilder(McpClaimTypes.Scheme).RequireAuthenticatedUser().RequireClaim(McpClaimTypes.AccessMode).Build()));
        return services;
    }

    public static IEndpointConventionBuilder MapDistillMcp(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapMcp(McpRoutes.Pattern)
            .WithMetadata(new DistillMcpEndpointMetadata())
            .RequireAuthorization(McpPolicies.Token)
            .RequireRateLimiting(McpDefaults.RateLimitPolicy);

    private static McpEndpointHandlers Handlers(IServiceProvider? services) =>
        (services ?? throw new InvalidOperationException(McpServerTexts.InternalError)).GetRequiredService<McpEndpointHandlers>();

    private static string ServerVersion() => typeof(McpEndpointSetup).Assembly.GetName().Version?.ToString() ?? UnknownVersion;
}
