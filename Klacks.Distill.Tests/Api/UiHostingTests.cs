// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class UiHostingTests
{
    private const string IndexMarker = "<!-- distill-ui-index-4b1e -->";
    private const string ScriptName = "main.js";
    private const string ScriptBody = "console.log('distill');";
    private const string DotFileName = ".env";
    private const string DotFileBody = "secret-dotfile-9c2a";
    private const string OutsideFileName = "outside.txt";
    private const string OutsideFileBody = "secret-outside-5d7f";
    private const string ApiFolderFileName = "leak.js";
    private const string ApiFolderFileBody = "secret-api-folder-1b8e";
    private const string DeepLink = "/notizen";
    private const string UnknownApiPath = "/api/does-not-exist";
    private const string NotesPath = "/api/notes";
    private const string RunPath = "/api/pipeline/run";
    private const string LoginPath = "/api/session/login";
    private const string JsonMediaType = "application/json";

    private string _tempRoot = null!;
    private string _uiRoot = null!;
    private DistillApiFactory _factory = null!;
    private string _sessionCookie = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _tempRoot = Path.Combine(Path.GetTempPath(), $"distill-ui-{Guid.NewGuid():N}");
        _uiRoot = Path.Combine(_tempRoot, "ui");
        Directory.CreateDirectory(Path.Combine(_uiRoot, "api"));
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, UiHosting.IndexFile), $"<html>{IndexMarker}</html>");
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, ScriptName), ScriptBody);
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, DotFileName), DotFileBody);
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, "api", ApiFolderFileName), ApiFolderFileBody);
        await File.WriteAllTextAsync(Path.Combine(_tempRoot, OutsideFileName), OutsideFileBody);
        _factory = new DistillApiFactory(uiRootPath: _uiRoot);
        using var client = await _factory.CreateSignedInClientAsync();
        _sessionCookie = await SignInRawAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
        Directory.Delete(_tempRoot, recursive: true);
    }

    [TestCase("/")]
    [TestCase(DeepLink)]
    [TestCase("/notizen/123")]
    public async Task The_index_page_is_served_without_a_session_for_the_root_and_deep_links(string path)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain(IndexMarker);
    }

    [Test]
    public async Task An_asset_is_served_without_a_session()
    {
        using var client = _factory.CreateClient();

        (await client.GetStringAsync("/" + ScriptName)).ShouldBe(ScriptBody);
    }

    [Test]
    public async Task The_index_page_must_be_revalidated_but_assets_carry_no_cache_rule()
    {
        using var client = _factory.CreateClient();

        var deepLink = await client.GetAsync(DeepLink);
        var direct = await client.GetAsync("/" + UiHosting.IndexFile);
        var asset = await client.GetAsync("/" + ScriptName);

        deepLink.Headers.CacheControl!.NoCache.ShouldBeTrue();
        direct.Headers.CacheControl!.NoCache.ShouldBeTrue();
        asset.Headers.CacheControl.ShouldBeNull();
    }

    [Test]
    public async Task A_page_opened_from_another_site_is_served_but_an_api_call_from_there_is_refused()
    {
        using var client = await _factory.CreateSignedInClientAsync();
        using var page = new HttpRequestMessage(HttpMethod.Get, DeepLink);
        page.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);
        using var api = new HttpRequestMessage(HttpMethod.Get, NotesPath);
        api.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        (await client.SendAsync(page)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.SendAsync(api)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task An_unknown_api_route_is_404_with_a_session_and_401_without_never_the_index_page()
    {
        using var signedIn = await _factory.CreateSignedInClientAsync();
        using var anonymous = _factory.CreateClient();

        var known = await signedIn.GetAsync(UnknownApiPath);
        var unknown = await anonymous.GetAsync(UnknownApiPath);

        known.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await known.Content.ReadAsStringAsync()).ShouldNotContain(IndexMarker);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await unknown.Content.ReadAsStringAsync()).ShouldNotContain(IndexMarker);
    }

    [Test]
    public async Task Pages_carry_the_security_headers_and_api_answers_are_never_cached()
    {
        using var client = await _factory.CreateSignedInClientAsync();

        var page = await client.GetAsync("/");
        var api = await client.GetAsync("/api/session");

        ShouldCarrySecurityHeaders(page);
        ShouldCarrySecurityHeaders(api);
        api.Headers.CacheControl!.NoStore.ShouldBeTrue();
        api.Headers.GetValues(HeaderNames.CacheControl).Single().ShouldBe(SecurityHeaderValues.ApiCacheControl);
    }

    [Test]
    public async Task Refusals_and_assets_carry_the_security_headers_too()
    {
        using var anonymous = _factory.CreateClient();
        using var crossSite = new HttpRequestMessage(HttpMethod.Get, NotesPath);
        crossSite.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var refused = await anonymous.SendAsync(crossSite);
        var unauthorized = await anonymous.GetAsync(NotesPath);
        var asset = await anonymous.GetAsync("/" + ScriptName);

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        unauthorized.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var response in new[] { refused, unauthorized, asset })
        {
            ShouldCarrySecurityHeaders(response);
        }

        refused.Headers.CacheControl!.NoStore.ShouldBeTrue();
        unauthorized.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task A_server_error_carries_the_security_headers()
    {
        var pipeline = new StubDistillPipeline { Failure = new InvalidOperationException("boom") };
        using var factory = new DistillApiFactory(services => services.AddScoped<IDistillPipeline>(_ => pipeline), uiRootPath: _uiRoot);
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsync(RunPath, content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        ShouldCarrySecurityHeaders(response);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task Without_a_ui_build_the_root_is_not_served()
    {
        using var factory = new DistillApiFactory();
        using var client = factory.CreateClient();

        (await client.GetAsync("/")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync(DeepLink)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("/" + DotFileName, DotFileBody)]
    [TestCase("/" + ScriptName + "::$DATA", ScriptBody)]
    [TestCase("/../" + OutsideFileName, OutsideFileBody)]
    [TestCase("/%2e%2e/" + OutsideFileName, OutsideFileBody)]
    [TestCase("/..%2f" + OutsideFileName, OutsideFileBody)]
    [TestCase("/..%5c" + OutsideFileName, OutsideFileBody)]
    [TestCase("/api/" + ApiFolderFileName, ApiFolderFileBody)]
    [TestCase("/API/" + ApiFolderFileName, ApiFolderFileBody)]
    [TestCase("//api/" + ApiFolderFileName, ApiFolderFileBody)]
    [TestCase("///api/" + ApiFolderFileName, ApiFolderFileBody)]
    [TestCase("//API/" + ApiFolderFileName, ApiFolderFileBody)]
    public async Task On_the_in_memory_server_files_outside_the_ui_folder_dotfiles_streams_and_files_below_api_are_never_served(string rawPath, string secret)
    {
        var (status, body) = await SendRawAsync(HttpMethods.Get, rawPath, cookie: null, crossSite: false);

        status.ShouldNotBe(StatusCodes.Status200OK, rawPath);
        body.ShouldNotContain(secret);
    }

    [TestCase("/api/notes", StatusCodes.Status403Forbidden)]
    [TestCase("/API/notes", StatusCodes.Status403Forbidden)]
    [TestCase("/Api/Notes", StatusCodes.Status403Forbidden)]
    [TestCase("/api", StatusCodes.Status403Forbidden)]
    [TestCase("/api/", StatusCodes.Status403Forbidden)]
    [TestCase("/api/notes/", StatusCodes.Status403Forbidden)]
    [TestCase("//api/notes", StatusCodes.Status403Forbidden)]
    [TestCase("///api/notes", StatusCodes.Status403Forbidden)]
    [TestCase("//API/notes", StatusCodes.Status403Forbidden)]
    [TestCase("//api", StatusCodes.Status403Forbidden)]
    [TestCase("/api//notes", StatusCodes.Status403Forbidden)]
    [TestCase("/./api/notes", StatusCodes.Status200OK)]
    [TestCase("/api./notes", StatusCodes.Status200OK)]
    [TestCase("/api /notes", StatusCodes.Status200OK)]
    [TestCase("/api%2Fnotes", StatusCodes.Status200OK)]
    [TestCase("/apix", StatusCodes.Status200OK)]
    public async Task On_the_in_memory_server_a_cross_site_read_never_reaches_an_api_controller_through_a_path_trick(string path, int expectedStatus)
    {
        var (status, body) = await SendRawAsync(HttpMethods.Get, path, _sessionCookie, crossSite: true);

        status.ShouldBe(expectedStatus, path);
        if (status == StatusCodes.Status200OK)
        {
            body.ShouldContain(IndexMarker, customMessage: path);
        }
    }

    [TestCase("//api/notes")]
    [TestCase("///api/notes")]
    [TestCase("//api/" + ApiFolderFileName)]
    [TestCase("//api/does-not-exist")]
    public async Task A_path_with_leading_slashes_before_api_is_404_with_and_without_a_session_and_is_never_cached(string path)
    {
        var anonymous = await SendRawWithHeadersAsync(HttpMethods.Get, path, cookie: null);
        var signedIn = await SendRawWithHeadersAsync(HttpMethods.Get, path, _sessionCookie);

        foreach (var answer in new[] { anonymous, signedIn })
        {
            answer.Status.ShouldBe(StatusCodes.Status404NotFound, path);
            answer.Body.ShouldNotContain(IndexMarker, customMessage: path);
            answer.Body.ShouldNotContain(ApiFolderFileBody, customMessage: path);
            answer.CacheControl.ShouldBe(SecurityHeaderValues.ApiCacheControl, path);
        }
    }

    [Test]
    public async Task The_raw_session_cookie_of_the_path_tests_reaches_the_controllers()
    {
        var (status, body) = await SendRawAsync(HttpMethods.Get, NotesPath, _sessionCookie, crossSite: false);

        status.ShouldBe(StatusCodes.Status200OK);
        body.ShouldNotContain(IndexMarker);
    }

    [TestCase(DeepLink)]
    [TestCase("/")]
    [TestCase("/" + ScriptName)]
    [TestCase(NotesPath)]
    public async Task A_cross_site_options_request_is_refused_on_every_path_though_a_cross_site_read_of_a_page_is_not(string path)
    {
        var (status, _) = await SendRawAsync(HttpMethods.Options, path, cookie: null, crossSite: true);

        status.ShouldBe(StatusCodes.Status403Forbidden, path);
    }

    [TestCase("/api/pipeline/run")]
    [TestCase("/API/pipeline/run")]
    [TestCase("//api/pipeline/run")]
    [TestCase("///api/pipeline/run")]
    [TestCase("/api//pipeline/run")]
    [TestCase("/./api/pipeline/run")]
    [TestCase("/api%2Fpipeline/run")]
    [TestCase(DeepLink)]
    public async Task On_the_in_memory_server_a_write_without_the_guard_header_is_refused_on_every_path(string path)
    {
        var (status, _) = await SendRawAsync(HttpMethods.Post, path, _sessionCookie, crossSite: false);

        status.ShouldBe(StatusCodes.Status403Forbidden, path);
    }

    private static void ShouldCarrySecurityHeaders(HttpResponseMessage response)
    {
        response.Headers.GetValues(HeaderNames.ContentSecurityPolicy).Single().ShouldBe(SecurityHeaderValues.ContentSecurityPolicy);
        response.Headers.GetValues(HeaderNames.XContentTypeOptions).Single().ShouldBe(SecurityHeaderValues.ContentTypeOptions);
        response.Headers.GetValues(HeaderNames.XFrameOptions).Single().ShouldBe(SecurityHeaderValues.FrameOptions);
        response.Headers.GetValues(SecurityHeaderValues.ReferrerPolicyHeaderName).Single().ShouldBe(SecurityHeaderValues.ReferrerPolicy);
    }

    private async Task<string> SignInRawAsync()
    {
        using var client = _factory.Server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath)
        {
            Content = JsonContent.Create(new { password = DistillApiFactory.TestOwnerPassword }),
        };
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0];
    }

    private async Task<(int Status, string Body, string? CacheControl)> SendRawWithHeadersAsync(string method, string rawPath, string? cookie)
    {
        var context = await _factory.Server.SendAsync(request =>
        {
            request.Request.Method = method;
            request.Request.Path = new PathString(rawPath);
            request.Request.Headers.Accept = JsonMediaType;
            if (cookie is not null)
            {
                request.Request.Headers.Cookie = cookie;
            }
        });

        using var reader = new StreamReader(context.Response.Body);
        return (context.Response.StatusCode, await reader.ReadToEndAsync(), context.Response.Headers.CacheControl.ToString());
    }

    private async Task<(int Status, string Body)> SendRawAsync(string method, string rawPath, string? cookie, bool crossSite)
    {
        var context = await _factory.Server.SendAsync(request =>
        {
            request.Request.Method = method;
            request.Request.Path = new PathString(rawPath);
            request.Request.Headers.Accept = JsonMediaType;
            if (cookie is not null)
            {
                request.Request.Headers.Cookie = cookie;
            }

            if (crossSite)
            {
                request.Request.Headers[RequestGuardHeaders.FetchSiteHeaderName] = RequestGuardHeaders.CrossSiteValue;
            }
        });

        using var reader = new StreamReader(context.Response.Body);
        return (context.Response.StatusCode, await reader.ReadToEndAsync());
    }
}
