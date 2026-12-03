// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Mcp;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins the endpoints the application maps for MCP: exactly one POST endpoint on <c>/mcp</c> and nothing else under that segment, so
/// the SDK's GET, DELETE and legacy SSE routes stay off; that endpoint and no other carries <see cref="DistillMcpEndpointMetadata"/>.
/// </summary>
[TestFixture]
public class McpEndpointShapeTests
{
    private const string McpSegment = "mcp";
    private const string ExpectedPattern = "/mcp/";

    [Test]
    public void The_application_maps_exactly_one_post_endpoint_for_mcp()
    {
        using var factory = new DistillApiFactory();

        var mcpEndpoints = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.TrimStart('/').StartsWith(McpSegment, StringComparison.OrdinalIgnoreCase) == true)
            .Select(endpoint => (
                Pattern: endpoint.RoutePattern.RawText,
                Methods: endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.ToArray() ?? []))
            .ToList();

        var only = mcpEndpoints.ShouldHaveSingleItem();
        only.Pattern.ShouldBe(ExpectedPattern);
        only.Methods.ShouldBe([HttpMethods.Post]);
        factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .Count(endpoint => endpoint.Metadata.GetMetadata<DistillMcpEndpointMetadata>() is not null)
            .ShouldBe(1);
    }
}
