// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins the behaviour of the MCP SDK that the Distill MCP code relies on (docs/mcp-sdk-facts.md): what a handler sees of the request,
/// how the protocol era is told apart, and that one stateless endpoint serves a 2026-07-28 client and an initialize client.
/// </summary>
[TestFixture]
public class McpSdkFactsTests
{
    private const string ModernVersion = "2026-07-28";
    private const string LegacyVersion = "2025-06-18";
    private const string ToolName = "sdk_fact_tool";
    private const string EmptyObjectSchema = "{\"type\":\"object\"}";
    private const string ExpectedPattern = "/mcp/";

    private sealed record ObservedRequest(string? UserName, bool UserAuthenticated, string? ContextVersion, bool MetaHasProtocolVersion);

    private sealed class ScopeProbe
    {
        internal Guid Id { get; } = Guid.NewGuid();
    }

    [TestCase(null, ModernVersion)]
    [TestCase(ModernVersion, ModernVersion)]
    [TestCase(LegacyVersion, LegacyVersion)]
    public async Task A_handler_sees_the_authenticated_principal_and_the_era_of_the_request(string? requested, string expectedEra)
    {
        var observed = new List<ObservedRequest>();
        await using var host = await McpSdkTestHost.StartAsync(builder => builder.WithListToolsHandler((request, _) =>
        {
            observed.Add(new ObservedRequest(
                request.User?.FindFirst(ClaimTypes.Name)?.Value,
                request.User?.Identity?.IsAuthenticated == true,
                request.JsonRpcRequest.Context?.ProtocolVersion,
                request.Params?.Meta?.ContainsKey(MetaKeys.ProtocolVersion) == true));
            return ValueTask.FromResult(OneTool());
        }));

        await using var client = await host.ConnectAsync(requested);
        var tools = await client.ListToolsAsync();

        tools.Select(tool => tool.Name).ShouldBe([ToolName]);
        client.ServerInstructions.ShouldBe(McpSdkTestHost.Instructions);
        var seen = observed.ShouldHaveSingleItem();
        seen.UserName.ShouldBe(McpSdkTestHost.PrincipalName);
        seen.UserAuthenticated.ShouldBeTrue();
        seen.ContextVersion.ShouldBe(expectedEra);
        seen.MetaHasProtocolVersion.ShouldBe(expectedEra == ModernVersion);
    }

    [Test]
    public async Task Every_request_gets_its_own_service_scope()
    {
        var scopes = new List<Guid>();
        await using var host = await McpSdkTestHost.StartAsync(builder =>
        {
            builder.Services.AddScoped<ScopeProbe>();
            builder.WithListToolsHandler((request, _) =>
            {
                scopes.Add(request.Services!.GetRequiredService<ScopeProbe>().Id);
                return ValueTask.FromResult(OneTool());
            });
        });

        await using var client = await host.ConnectAsync(ModernVersion);
        await client.ListToolsAsync();
        await client.ListToolsAsync();

        scopes.Count.ShouldBe(2);
        scopes[0].ShouldNotBe(scopes[1]);
    }

    [Test]
    public async Task In_stateless_mode_the_sdk_maps_one_post_endpoint_and_no_get_delete_or_legacy_sse_endpoint()
    {
        await using var host = await McpSdkTestHost.StartAsync(_ => { });

        var endpoints = ((IEndpointRouteBuilder)host.App).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => (
                Pattern: endpoint.RoutePattern.RawText,
                Methods: endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.ToArray() ?? []))
            .ToList();

        var only = endpoints.ShouldHaveSingleItem();
        only.Pattern.ShouldBe(ExpectedPattern);
        only.Methods.ShouldBe([HttpMethods.Post]);
    }

    [Test]
    public async Task The_sdk_advertises_only_the_capabilities_that_have_a_handler_and_answers_get_and_delete_with_405()
    {
        await using var host = await McpSdkTestHost.StartAsync(builder => builder.WithListToolsHandler((_, _) => ValueTask.FromResult(OneTool())));

        await using var client = await host.ConnectAsync(ModernVersion);

        client.ServerCapabilities.Tools.ShouldNotBeNull();
        client.ServerCapabilities.Prompts.ShouldBeNull();
        client.ServerCapabilities.Resources.ShouldBeNull();
        (await host.Client.GetAsync(McpSdkTestHost.Route)).StatusCode.ShouldBe(System.Net.HttpStatusCode.MethodNotAllowed);
        (await host.Client.DeleteAsync(McpSdkTestHost.Route)).StatusCode.ShouldBe(System.Net.HttpStatusCode.MethodNotAllowed);
    }

    private static ListToolsResult OneTool() => new()
    {
        Tools = [new Tool { Name = ToolName, InputSchema = JsonDocument.Parse(EmptyObjectSchema).RootElement.Clone() }],
    };
}
