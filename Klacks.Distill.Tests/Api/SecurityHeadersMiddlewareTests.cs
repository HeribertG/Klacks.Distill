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
/// <c>no-store</c> is kept as the endpoint wrote it; any other value, and no value, becomes <c>no-store</c>.
/// </summary>
[TestFixture]
public class SecurityHeadersMiddlewareTests
{
    private const string ApiPath = "/api/anything";
    private const string StrictValue = "private, no-store";
    private const string PublicValue = "public, max-age=3600";
    private const string NoCacheValue = "no-cache";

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

    private static async Task<string> CacheControlAsync(string? endpointValue)
    {
        using var host = await new HostBuilder()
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
        using var client = host.GetTestClient();

        var response = await client.GetAsync(ApiPath);

        return response.Headers.NonValidated[HeaderNames.CacheControl].ToString();
    }
}
