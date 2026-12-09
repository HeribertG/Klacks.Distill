// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The local mode answers the host name <c>localhost</c> with a permanent redirect (308, the method is kept) to the same path and query
/// on Distill's own listening address, so the browser keeps one origin (its storage, the session cookie). The target is built from the
/// listening address only, never from the request; a foreign host stays 400 (host filtering runs first), <c>127.0.0.1</c> is answered,
/// and a forwarded write reaches no handler.
/// </summary>
[TestFixture]
public class CanonicalLocalHostApiTests
{
    private const string Canonical = "http://127.0.0.1:5080";
    private const string UrlsKey = "urls";
    private const string StatePath = "/api/session";
    private const string SetupPath = "/api/session/setup";
    private const string Password = "canonical-host-password-3b9e";
    private const string TestServerAddress = "http://localhost";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new DistillApiFactory(settings: new Dictionary<string, string?> { [UrlsKey] = Canonical });
        _client = _factory.CreateGuardedClient(allowAutoRedirect: false);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TestCase("localhost", "/", Canonical + "/")]
    [TestCase("localhost:5080", "/notes?filter=open&page=2", Canonical + "/notes?filter=open&page=2")]
    [TestCase("LOCALHOST:5080", "/settings", Canonical + "/settings")]
    [TestCase("LocalHost", StatePath, Canonical + StatePath)]
    [TestCase("localhost:5080", "//evil.example/x", Canonical + "//evil.example/x")]
    [TestCase("localhost:5080", "/%5Cevil.example", Canonical + "/%5Cevil.example")]
    [TestCase("localhost:5080", "/a%0D%0Ab", Canonical + "/a%0D%0Ab")]
    public async Task Localhost_is_forwarded_permanently_to_the_same_path_on_the_listening_address(string host, string path, string expected)
    {
        var response = await SendAsync(HttpMethod.Get, path, host);

        response.StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);
        response.Headers.Location!.OriginalString.ShouldBe(expected);
    }

    [Test]
    public async Task A_forwarded_write_keeps_its_method_and_reaches_no_handler()
    {
        var response = await SendAsync(HttpMethod.Post, SetupPath, "localhost:5080", JsonContent.Create(new { password = Password }));

        response.StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);
        response.Headers.Location!.OriginalString.ShouldBe(Canonical + SetupPath);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_listening_address_itself_is_answered()
    {
        var response = await SendAsync(HttpMethod.Get, StatePath, "127.0.0.1:5080");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains(HeaderNames.Location).ShouldBeFalse();
    }

    [TestCase("evil.example")]
    [TestCase("evil.example:5080")]
    [TestCase("localhost.evil.example")]
    public async Task A_foreign_host_stays_refused_and_is_never_forwarded(string host)
    {
        var response = await SendAsync(HttpMethod.Get, StatePath, host);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.Contains(HeaderNames.Location).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_fixed_listening_port_localhost_is_answered_as_before()
    {
        using var factory = new DistillApiFactory();
        using var client = factory.CreateGuardedClient(allowAutoRedirect: false);

        var response = await client.GetAsync(StatePath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string host, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, new Uri(TestServerAddress + path)) { Content = content };
        request.Headers.Host = host;
        return _client.SendAsync(request);
    }
}
