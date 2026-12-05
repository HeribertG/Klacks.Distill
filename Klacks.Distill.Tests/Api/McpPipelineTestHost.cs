// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Presentation.Mcp;
using Klacks.Distill.Api.Presentation.Middleware;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using NSubstitute;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// An in-memory host without database that runs the application's own MCP pieces in the order of <c>Program</c>: the request guard,
/// <see cref="McpGateMiddleware"/>, the owner session with its cookie fallback policy, <see cref="McpEndpointSetup"/> (scheme, policy,
/// SDK endpoint) and the real failure throttle; the owner store behind the cookie events is a stand-in that no request reaches, and the key ring is ephemeral. A request body must be
/// sent as JSON (<see cref="JsonBody"/>): the SDK endpoint accepts only JSON, and routing gives any other type its 415 endpoint, which is
/// behind the cookie fallback. The switch and the token store are in-memory stand-ins the test sets; a protected
/// <c>GET /api/notes</c> and an anonymous GET/HEAD catch-all stand in for a controller and the UI fallback (<see cref="UiFallbackBody"/>).
/// The assistant's skills are test doubles the caller passes in (the real ones need the database), behind the real catalogue, tool
/// catalogue, call handler, masking, output net, call gate, rate limiter and call recorder; the call log is in memory
/// (<see cref="CallLog"/>) and the masking dictionary is a fixed one. <see cref="McpPipelineOrderGuardTests"/> keeps <c>Program</c> in
/// this order.
/// </summary>
internal sealed class McpPipelineTestHost : IAsyncDisposable
{
    internal const string UiFallbackBody = "<html>ui fallback</html>";
    internal const string NotesPath = "/api/notes";
    internal const string JsonMediaType = "application/json";

    private const string LoopbackAnyPortUrl = "http://127.0.0.1:0";
    private const string EndpointUrl = "http://localhost/mcp";
    private const string UiFallbackPattern = "{*path:nonfile}";
    internal const string ModernProtocolVersion = "2026-07-28";
    internal const string LegacyProtocolVersion = "2025-06-18";

    private static readonly DateTimeOffset Start = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private readonly WebApplication _app;

    private McpPipelineTestHost(WebApplication app, SwitchableMcpSettingsReader settings, InMemoryMcpTokenRepository tokens,
        AdjustableTimeProvider clock, LogCapture logs, InMemoryMcpCallLog callLog, FixedPseudonymDictionarySource dictionarySource)
    {
        _app = app;
        Settings = settings;
        Tokens = tokens;
        Clock = clock;
        Logs = logs;
        CallLog = callLog;
        DictionarySource = dictionarySource;
        Client = app.GetTestClient();
    }

    internal SwitchableMcpSettingsReader Settings { get; }

    internal InMemoryMcpTokenRepository Tokens { get; }

    internal AdjustableTimeProvider Clock { get; }

    internal LogCapture Logs { get; }

    internal InMemoryMcpCallLog CallLog { get; }

    internal FixedPseudonymDictionarySource DictionarySource { get; }

    internal HttpClient Client { get; }

    internal IServiceProvider Services => _app.Services;

    internal DateTime NowUtc => Clock.GetUtcNow().UtcDateTime;

    internal static async Task<McpPipelineTestHost> StartAsync(
        bool allowedByConfiguration = true,
        string[]? allowedOrigins = null,
        IEnumerable<IAssistantSkill>? skills = null,
        McpCallLimits? limits = null,
        PseudonymDictionary? dictionary = null)
    {
        var settings = new SwitchableMcpSettingsReader();
        var tokens = new InMemoryMcpTokenRepository();
        var clock = new AdjustableTimeProvider(Start);
        var logs = new LogCapture();
        var callLog = new InMemoryMcpCallLog();
        var dictionarySource = new FixedPseudonymDictionarySource(dictionary ?? PseudonymDictionary.Empty);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseSetting(WebHostDefaults.ServerUrlsKey, LoopbackAnyPortUrl);
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.Configure<McpOptions>(options =>
        {
            options.Allowed = allowedByConfiguration;
            options.AllowedOrigins = allowedOrigins ?? [];
        });
        builder.Services.AddSingleton<IMcpSettingsReader>(settings);
        builder.Services.AddSingleton<IMcpTokenRepository>(tokens);
        builder.Services.AddSingleton<IMcpUnauthorizedThrottle, McpUnauthorizedThrottle>();
        builder.Services.AddSingleton<IMcpCallLogRepository>(callLog);
        builder.Services.AddSingleton<IPseudonymDictionarySource>(dictionarySource);
        builder.Services.AddSingleton<DistillKnowledgeCatalogue>();
        foreach (var skill in skills ?? [])
        {
            builder.Services.AddSingleton(skill);
        }

        builder.Services.AddScoped(provider => new AssistantSkillCatalogue(provider.GetServices<IAssistantSkill>()));
        if (limits is not null)
        {
            builder.Services.AddSingleton(limits);
        }

        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddSingleton(Substitute.For<IOwnerAccountRepository>());
        builder.Services.AddSingleton(Substitute.For<IOwnerSessionRepository>());
        builder.Services.AddDistillSession();
        builder.Services.AddDistillMcpServer();

        var app = builder.Build();
        app.UseMiddleware<RequestGuardMiddleware>();
        app.UseMiddleware<McpGateMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapDistillMcp();
        app.MapGet(NotesPath, () => "notes");
        app.MapFallback(UiFallbackPattern, () => Results.Content(UiFallbackBody, "text/html"))
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
            .AllowAnonymous();
        await app.StartAsync();
        return new McpPipelineTestHost(app, settings, tokens, clock, logs, callLog, dictionarySource);
    }

    internal static StringContent JsonBody(string json = "{}") => new(json, System.Text.Encoding.UTF8, JsonMediaType);

    internal async Task<McpClient> ConnectAsync(string plainKey, string? protocolVersion = ModernProtocolVersion)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(EndpointUrl),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {plainKey}" },
            },
            Client,
            ownsHttpClient: false);
        return await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = protocolVersion });
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
