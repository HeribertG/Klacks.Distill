// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// A minimal in-memory web host that serves the MCP SDK on <c>/mcp</c> without touching the Distill application or its database, so a
/// test can pin how the SDK behaves. The handlers are registered by the caller; every request is authenticated as a fixed principal.
/// </summary>
/// <param name="app">The started web application</param>
/// <param name="client">An in-memory client for the application</param>
internal sealed class McpSdkTestHost(WebApplication app, HttpClient client) : IAsyncDisposable
{
    internal const string Route = "/mcp";
    internal const string PrincipalAuthenticationType = "test";
    internal const string PrincipalName = "sdk-fact-principal";
    internal const string Instructions = "sdk-fact-instructions";

    private const string LoopbackAnyPortUrl = "http://127.0.0.1:0";
    private const string EndpointUrl = "http://localhost/mcp";

    internal WebApplication App { get; } = app;

    internal HttpClient Client { get; } = client;

    internal static async Task<McpSdkTestHost> StartAsync(Action<IMcpServerBuilder> configure)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseSetting(WebHostDefaults.ServerUrlsKey, LoopbackAnyPortUrl);
        builder.WebHost.UseTestServer();
        configure(builder.Services.AddMcpServer(options => options.ServerInstructions = Instructions).WithHttpTransport());
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, PrincipalName)], PrincipalAuthenticationType));
            await next();
        });
        app.MapMcp(Route);
        await app.StartAsync();
        return new McpSdkTestHost(app, app.GetTestClient());
    }

    internal async Task<McpClient> ConnectAsync(string? protocolVersion)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(EndpointUrl), TransportMode = HttpTransportMode.StreamableHttp },
            client,
            ownsHttpClient: false);
        return await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = protocolVersion });
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await App.DisposeAsync();
    }
}
