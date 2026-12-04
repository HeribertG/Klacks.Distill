// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Path variants on real Kestrel with the request line written by hand: the in-memory test server keeps <c>/./</c> and <c>%61</c> in the
/// path, Kestrel removes dot segments and decodes the path before the application sees it, and neither merges slashes.
/// </summary>
[TestFixture]
public class KestrelPathTests
{
    private const string IndexMarker = "<!-- kestrel-index-3e7a -->";
    private const string LeakBody = "secret-api-folder-4d2c";
    private const string DataMarker = "\"totalCount\"";
    private const string NotesPath = "/api/notes";
    private const string Get = "GET";
    private const string Post = "POST";
    private const string LoginPath = "/api/session/login";
    private const string CookieHeader = "Cookie";
    private const string CacheControlHeader = "Cache-Control";
    private const string LanguageFileBody = "{\"common.yes\":\"Ja\"}";
    private const string BundleBody = "console.log(1);";
    private const string CrossSiteHeader = "Sec-Fetch-Site";

    private string _tempRoot = null!;
    private DistillApiFactory _factory = null!;
    private int _port;
    private string _cookie = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _tempRoot = Path.Combine(Path.GetTempPath(), $"distill-kestrel-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_tempRoot, "api"));
        await File.WriteAllTextAsync(Path.Combine(_tempRoot, UiHosting.IndexFile), $"<html>{IndexMarker}</html>");
        await File.WriteAllTextAsync(Path.Combine(_tempRoot, "api", "leak.js"), LeakBody);
        Directory.CreateDirectory(Path.Combine(_tempRoot, "assets", "i18n"));
        await File.WriteAllTextAsync(Path.Combine(_tempRoot, "assets", "i18n", "de.json"), LanguageFileBody);
        await File.WriteAllTextAsync(Path.Combine(_tempRoot, "main-ABC123.js"), BundleBody);
        _factory = DistillApiFactory.StartOnKestrel(uiRootPath: _tempRoot);
        _port = new Uri(_factory.KestrelAddresses.Single()).Port;
        using var client = await _factory.CreateSignedInClientAsync();
        _cookie = await LoginCookieAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
        Directory.Delete(_tempRoot, recursive: true);
    }

    [Test]
    public async Task The_signed_in_cookie_reads_the_notes_on_the_canonical_path()
    {
        var response = await RawHttpClient.SendAsync(_port, Get, NotesPath, SignedIn());

        response.Status.ShouldBe((int)HttpStatusCode.OK);
        response.Body.ShouldContain(DataMarker);
    }

    [TestCase("/api/notes", (int)HttpStatusCode.Unauthorized)]
    [TestCase("/./api/notes", (int)HttpStatusCode.Unauthorized)]
    [TestCase("/%61pi/notes", (int)HttpStatusCode.Unauthorized)]
    [TestCase("/api/leak.js", (int)HttpStatusCode.Unauthorized)]
    [TestCase("//api/notes", (int)HttpStatusCode.NotFound)]
    [TestCase("///api/notes", (int)HttpStatusCode.NotFound)]
    [TestCase("//api/leak.js", (int)HttpStatusCode.NotFound)]
    public async Task Without_a_session_an_api_path_variant_never_answers_data_the_index_page_or_a_file_below_api(string rawPath, int expectedStatus)
    {
        var response = await RawHttpClient.SendAsync(_port, Get, rawPath);

        response.Status.ShouldBe(expectedStatus, rawPath);
        AssertNoDataNoIndexNoFile(response, rawPath);
        response.Headers[CacheControlHeader].ShouldBe(SecurityHeaderValues.ApiCacheControl, rawPath);
    }

    [TestCase("//api/notes")]
    [TestCase("///api/notes")]
    [TestCase("//api/leak.js")]
    [TestCase("/api//notes")]
    public async Task With_a_session_a_path_that_is_not_the_canonical_api_path_answers_nothing(string rawPath)
    {
        var response = await RawHttpClient.SendAsync(_port, Get, rawPath, SignedIn());

        response.Status.ShouldNotBe((int)HttpStatusCode.OK, rawPath);
        AssertNoDataNoIndexNoFile(response, rawPath);
    }

    [TestCase("/api/notes")]
    [TestCase("//api/notes")]
    [TestCase("///api/leak.js")]
    public async Task A_cross_site_read_of_every_api_path_variant_is_refused_before_anything_else(string rawPath)
    {
        var headers = new Dictionary<string, string> { [CrossSiteHeader] = RequestGuardHeaders.CrossSiteValue };

        var response = await RawHttpClient.SendAsync(_port, Get, rawPath, headers);

        response.Status.ShouldBe((int)HttpStatusCode.Forbidden, rawPath);
        response.Headers[CacheControlHeader].ShouldBe(SecurityHeaderValues.ApiCacheControl, rawPath);
    }

    [TestCase("/api/pipeline/run")]
    [TestCase("/./api/pipeline/run")]
    [TestCase("/%61pi/pipeline/run")]
    [TestCase("//api/pipeline/run")]
    [TestCase("///api/pipeline/run")]
    [TestCase("/notizen")]
    public async Task A_write_without_the_guard_header_is_refused_on_every_path_variant_even_with_a_session(string rawPath)
    {
        var response = await RawHttpClient.SendAsync(_port, Post, rawPath, SignedIn());

        response.Status.ShouldBe((int)HttpStatusCode.Forbidden, rawPath);
        response.Body.ShouldBeEmpty(rawPath);
    }

    [Test]
    public async Task A_page_path_still_gets_the_index_page_with_revalidation()
    {
        var response = await RawHttpClient.SendAsync(_port, Get, "/notizen");

        response.Status.ShouldBe((int)HttpStatusCode.OK);
        response.Body.ShouldContain(IndexMarker);
        response.Headers[CacheControlHeader].ShouldBe(UiHosting.IndexCacheControl);
    }

    [Test]
    public async Task A_language_file_is_sent_with_revalidation_so_a_browser_never_keeps_old_texts()
    {
        var response = await RawHttpClient.SendAsync(_port, Get, "/assets/i18n/de.json?v=dev");

        response.Status.ShouldBe((int)HttpStatusCode.OK);
        response.Body.ShouldContain(LanguageFileBody);
        response.Headers[CacheControlHeader].ShouldBe(UiHosting.IndexCacheControl);
    }

    [Test]
    public async Task A_hashed_bundle_is_sent_without_revalidation()
    {
        var response = await RawHttpClient.SendAsync(_port, Get, "/main-ABC123.js");

        response.Status.ShouldBe((int)HttpStatusCode.OK);
        response.Headers.ContainsKey(CacheControlHeader).ShouldBeFalse();
    }

    private static void AssertNoDataNoIndexNoFile(RawHttpResponse response, string rawPath)
    {
        response.Body.ShouldNotContain(DataMarker, customMessage: rawPath);
        response.Body.ShouldNotContain(IndexMarker, customMessage: rawPath);
        response.Body.ShouldNotContain(LeakBody, customMessage: rawPath);
    }

    private Dictionary<string, string> SignedIn() => new() { [CookieHeader] = _cookie };

    private async Task<string> LoginCookieAsync()
    {
        using var client = _factory.CreateGuardedClient();
        var response = await client.PostAsJsonAsync(LoginPath, new { password = DistillApiFactory.TestOwnerPassword });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0];
    }
}
