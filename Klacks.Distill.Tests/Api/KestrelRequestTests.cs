// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class KestrelRequestTests
{
    private const string SetupPath = "/api/session/setup";
    private const string JsonMediaType = "application/json";
    private const string ListeningPort = "5080";
    private const int OversizedBodyBytes = 64 * 1024;
    private const int TooLongPasswordBytes = 12 * 1024;

    private DistillApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = DistillApiFactory.StartOnKestrel();
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public void The_test_server_listens_on_a_loopback_port_of_its_own_and_never_on_the_owners_port()
    {
        var addresses = _factory.KestrelAddresses;

        addresses.ShouldNotBeEmpty();
        foreach (var address in addresses)
        {
            var uri = new Uri(address);
            IPAddress.IsLoopback(IPAddress.Parse(uri.Host)).ShouldBeTrue(address);
            uri.Port.ShouldNotBe(int.Parse(ListeningPort), address);
        }
    }

    [Test]
    public async Task A_session_body_over_the_limit_is_413_with_the_security_headers_and_no_error_in_the_log()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        var body = $"{{\"password\":\"{new string('a', OversizedBodyBytes)}\"}}";
        using var content = new StringContent(body, Encoding.UTF8, JsonMediaType);

        var response = await client.PostAsync(SetupPath, content);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        response.Headers.GetValues(HeaderNames.ContentSecurityPolicy).Single().ShouldBe(SecurityHeaderValues.ContentSecurityPolicy);
        response.Headers.GetValues(HeaderNames.XContentTypeOptions).Single().ShouldBe(SecurityHeaderValues.ContentTypeOptions);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        _factory.Logs.ErrorCount.ShouldBe(0);
        _factory.Logs.Exceptions.ShouldBeEmpty();
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("aaaa");
    }

    [Test]
    public async Task A_session_body_below_the_limit_is_read_and_judged_on_its_content_not_refused_for_its_size()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        var body = $"{{\"password\":\"{new string('a', TooLongPasswordBytes)}\"}}";
        using var content = new StringContent(body, Encoding.UTF8, JsonMediaType);

        var response = await client.PostAsync(SetupPath, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
