// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Presentation.Middleware;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Shouldly;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The forwarding answer itself: it is never stored by the browser (<c>no-store</c>, so a later change of the listening address or
/// another program on the old port is not shadowed by a remembered redirect), and a query or path with characters outside printable
/// ASCII is escaped, so the <c>Location</c> header can always be written. Other hosts reach the next step untouched.
/// </summary>
[TestFixture]
public class CanonicalLocalHostMiddlewareTests
{
    private const string Canonical = "http://127.0.0.1:5080";
    private const string NoStore = "no-store";

    [Test]
    public async Task The_redirect_is_never_stored_by_the_browser()
    {
        var context = await InvokeAsync("localhost:5080", "/notes", QueryString.Empty);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status308PermanentRedirect);
        context.Response.Headers.CacheControl.ToString().ShouldBe(NoStore);
    }

    [Test]
    public async Task A_query_outside_printable_ascii_is_escaped()
    {
        var context = await InvokeAsync("localhost", "/notes", new QueryString("?q=ä€😀&x=a b\t"));

        context.Response.Headers.Location.ToString().ShouldBe(Canonical + "/notes?q=%C3%A4%E2%82%AC%F0%9F%98%80&x=a%20b%09");
    }

    [TestCase("?a=1#frag", "?a=1%23frag")]
    [TestCase("?a=\r\nSet-Cookie:x=1", "?a=%0D%0ASet-Cookie:x=1")]
    [TestCase("?a=\0b", "?a=%00b")]
    [TestCase("?a=%zz&b=%41", "?a=%zz&b=%41")]
    public async Task A_query_can_neither_start_a_fragment_nor_break_the_header(string raw, string expected)
    {
        var context = await InvokeAsync("localhost", "/notes", new QueryString(raw));

        context.Response.Headers.Location.ToString().ShouldBe(Canonical + "/notes" + expected);
    }

    [Test]
    public async Task A_path_outside_ascii_is_escaped()
    {
        var context = await InvokeAsync("localhost", "/notizen/ä", QueryString.Empty);

        context.Response.Headers.Location.ToString().ShouldBe(Canonical + "/notizen/%C3%A4");
    }

    [Test]
    public async Task Another_host_reaches_the_next_step()
    {
        var context = await InvokeAsync("127.0.0.1:5080", "/notes", QueryString.Empty);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status418ImATeapot);
        context.Response.Headers.ContainsKey(HeaderNames.Location).ShouldBeFalse();
    }

    private static async Task<HttpContext> InvokeAsync(string host, string path, QueryString query)
    {
        var middleware = new CanonicalLocalHostMiddleware(
            passed =>
            {
                passed.Response.StatusCode = StatusCodes.Status418ImATeapot;
                return Task.CompletedTask;
            },
            Options.Create(new DeploymentOptions { ListeningUrls = Canonical }),
            Options.Create(new HostFilteringOptions { AllowedHosts = ["localhost", "127.0.0.1"] }));
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString(host);
        context.Request.Path = path;
        context.Request.QueryString = query;
        await middleware.InvokeAsync(context);
        return context;
    }
}
