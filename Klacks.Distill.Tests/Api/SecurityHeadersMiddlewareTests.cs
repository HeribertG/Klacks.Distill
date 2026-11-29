// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Shouldly;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The cache header of an API answer: an endpoint may only make it as strict as <c>no-store</c> or stricter. A value that holds
/// <c>no-store</c> is kept as the endpoint wrote it; any other value, and no value, becomes <c>no-store</c>. Every answer, API or page,
/// also carries the permissions policy that allows the microphone for the own origin only.
/// </summary>
[TestFixture]
public class SecurityHeadersMiddlewareTests
{
    private const string ApiPath = "/api/anything";
    private const string StrictValue = "private, no-store";
    private const string PublicValue = "public, max-age=3600";
    private const string NoCacheValue = "no-cache";
    private const string PagePath = "/index.html";
    private const string PermissionsPolicyHeader = "Permissions-Policy";
    private const string ExpectedPermissionsPolicy = "microphone=(self), camera=(), geolocation=()";

    [Test]
    public async Task A_value_that_holds_no_store_is_kept() =>
        (await CacheControlAsync(StrictValue)).ShouldBe(StrictValue);

    [TestCase(PublicValue)]
    [TestCase(NoCacheValue)]
    public async Task A_value_without_no_store_is_replaced(string endpointValue) =>
        (await CacheControlAsync(endpointValue)).ShouldBe(SecurityHeaderValues.ApiCacheControl);

    [Test]
    public async Task No_value_becomes_no_store() =>
        (await CacheControlAsync(null)).ShouldBe(SecurityHeaderValues.ApiCacheControl);

    [TestCase(ApiPath)]
    [TestCase(PagePath)]
    public async Task Every_answer_allows_the_microphone_for_the_own_origin_only_and_switches_camera_and_location_off(string path)
    {
        using var host = await StartHostAsync(endpointValue: null);
        using var client = host.GetTestClient();

        var response = await client.GetAsync(path);

        response.Headers.GetValues(PermissionsPolicyHeader).Single().ShouldBe(ExpectedPermissionsPolicy);
    }

    [Test]
    public async Task A_refusal_the_pipeline_writes_itself_carries_the_permissions_policy_too()
    {
        using var host = await new HostBuilder()
            .ConfigureWebHost(web => web.UseTestServer().Configure(app =>
            {
                app.UseMiddleware<SecurityHeadersMiddleware>();
                app.Run(context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                });
            }))
            .StartAsync();
        using var client = host.GetTestClient();

        var response = await client.GetAsync(ApiPath);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Forbidden);
        response.Headers.GetValues(PermissionsPolicyHeader).Single().ShouldBe(ExpectedPermissionsPolicy);
    }

    private static async Task<string> CacheControlAsync(string? endpointValue)
    {
        using var host = await StartHostAsync(endpointValue);
        using var client = host.GetTestClient();

        var response = await client.GetAsync(ApiPath);

        return response.Headers.NonValidated[HeaderNames.CacheControl].ToString();
    }

    private static async Task<IHost> StartHostAsync(string? endpointValue)
    {
        return await new HostBuilder()
            .ConfigureWebHost(web => web.UseTestServer().Configure(app =>
            {
                app.UseMiddleware<SecurityHeadersMiddleware>();
                app.Run(context =>
                {
                    if (endpointValue is not null)
                    {
                        context.Response.Headers.CacheControl = endpointValue;
                    }

                    return context.Response.WriteAsync(string.Empty);
                });
            }))
            .StartAsync();
    }
}
