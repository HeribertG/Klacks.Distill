// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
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
    private const string ForeignHost = "evil.example";
    private const string HostHeader = "Host";
    private const string HtmlMediaType = "text/html";
    private const string ProblemMediaType = "application/problem+json";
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
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain("aaaa");
        using var problem = JsonDocument.Parse(text);
        problem.RootElement.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.RequestEntityTooLarge);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(ProblemMediaType);
    }

    [Test]
    public async Task A_foreign_host_name_is_refused_by_the_server_with_an_html_page_and_none_of_the_application_headers()
    {
        var port = new Uri(_factory.KestrelAddresses.Single()).Port;
        var headers = new Dictionary<string, string> { [HostHeader] = ForeignHost };

        var response = await RawHttpClient.SendAsync(port, "GET", "/api/session", headers);

        response.Status.ShouldBe((int)HttpStatusCode.BadRequest);
        response.Headers["Content-Type"].ShouldStartWith(HtmlMediaType);
        response.Body.ShouldNotBeEmpty();
        response.Headers.ContainsKey(HeaderNames.ContentSecurityPolicy).ShouldBeFalse();
        response.Headers.ContainsKey(HeaderNames.XContentTypeOptions).ShouldBeFalse();
        response.Headers.ContainsKey(HeaderNames.CacheControl).ShouldBeFalse();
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
