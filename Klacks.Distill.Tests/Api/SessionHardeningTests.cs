// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Controllers;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SessionHardeningTests
{
    private const string StatePath = "/api/session";
    private const string SetupPath = "/api/session/setup";
    private const string Password = "hardening-password-6a2f";
    private const string ForeignHost = "evil.example";
    private const string LoopbackName = "localhost";
    private const string LoopbackAddress = "127.0.0.1";
    private const string ListeningPort = "5080";
    private const int MaxExpectedBodyBytes = 16 * 1024;

    private DistillApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new DistillApiFactory();
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public void The_session_routes_apply_the_body_limit_through_the_framework_filter_because_the_test_server_does_not_enforce_it()
    {
        var attribute = typeof(SessionController).GetCustomAttributes(typeof(RequestSizeLimitAttribute), inherit: false)
            .Cast<RequestSizeLimitAttribute>().SingleOrDefault();
        attribute.ShouldNotBeNull();
        var feature = Substitute.For<IHttpMaxRequestBodySizeFeature>();
        feature.IsReadOnly.Returns(false);
        var http = new DefaultHttpContext();
        http.Features.Set(feature);
        var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), []);
        var filter = (IAuthorizationFilter)attribute.CreateInstance(new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider());

        filter.OnAuthorization(context);

        feature.MaxRequestBodySize.ShouldBe(SessionRequestLimits.MaxBodyBytes);
        SessionRequestLimits.MaxBodyBytes.ShouldBe(MaxExpectedBodyBytes);
    }

    [TestCase(StatePath, false)]
    [TestCase(SetupPath, true)]
    public async Task A_request_for_a_foreign_host_name_is_refused_and_the_loopback_names_work(string path, bool post)
    {
        using var client = _factory.CreateGuardedClient();

        var foreign = await SendAsync(client, path, post, ForeignHost);
        var foreignWithPort = await SendAsync(client, path, post, $"{ForeignHost}:{ListeningPort}");
        var localhost = await SendAsync(client, path, post, LoopbackName);
        var loopback = await SendAsync(client, StatePath, post: false, $"{LoopbackAddress}:{ListeningPort}");

        foreign.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        foreignWithPort.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        localhost.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        loopback.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_refused_foreign_host_setup_creates_no_owner()
    {
        using var client = _factory.CreateGuardedClient();

        (await SendAsync(client, SetupPath, post: true, ForeignHost)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, bool post, string host)
    {
        var request = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, path);
        if (post)
        {
            request.Content = JsonContent.Create(new { password = Password });
        }

        request.Headers.Host = host;
        return client.SendAsync(request);
    }
}
