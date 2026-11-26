// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public partial class RequestGuardTests
{
    private const string NotesPath = "/api/notes";
    private const string RunPath = "/api/pipeline/run";
    private const string PathPlaceholderValue = "x";
    private const string SameOrigin = "same-origin";
    private const string None = "none";
    private const string SameSite = "same-site";
    private const string WrongHeaderValue = "0";
    private const int FetchedCount = 5;

    private static readonly string[] ReadOnlyMethods = ["GET", "HEAD", "OPTIONS"];

    private StubDistillPipeline _pipeline = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _pipeline = new StubDistillPipeline { Result = new PipelineRunResult(FetchedCount, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0) };
        _factory = new DistillApiFactory(services => services.AddScoped<IDistillPipeline>(_ => _pipeline));
        _client = await _factory.CreateSignedInClientAsync(guarded: false);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task A_write_without_the_header_is_forbidden_with_an_empty_body_and_no_pipeline_pass_runs()
    {
        var before = _pipeline.RunCount;

        var response = await _client.PostAsync(RunPath, content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        _pipeline.RunCount.ShouldBe(before);
    }

    [Test]
    public async Task A_write_with_a_wrong_header_value_is_forbidden()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, RunPath);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, WrongHeaderValue);
        var before = _pipeline.RunCount;

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _pipeline.RunCount.ShouldBe(before);
    }

    [Test]
    public async Task A_write_with_the_header_runs_the_pipeline_as_before()
    {
        var before = _pipeline.RunCount;
        var request = new HttpRequestMessage(HttpMethod.Post, RunPath);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _pipeline.RunCount.ShouldBe(before + 1);
    }

    [Test]
    public async Task A_read_marked_cross_site_is_forbidden_with_an_empty_body()
    {
        var response = await GetAsync(RequestGuardHeaders.CrossSiteValue);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase(SameOrigin)]
    [TestCase(None)]
    [TestCase(SameSite)]
    public async Task A_read_without_the_fetch_site_header_or_from_the_same_origin_or_directly_works(string? fetchSite)
    {
        var response = await GetAsync(fetchSite);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Every_non_read_endpoint_of_the_application_is_forbidden_without_the_header()
    {
        var writeEndpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Where(method => !ReadOnlyMethods.Contains(method, StringComparer.OrdinalIgnoreCase))
                .Select(method => (Method: new HttpMethod(method), Path: ToRequestPath(endpoint.RoutePattern.RawText!))))
            .ToList();

        writeEndpoints.ShouldNotBeEmpty();
        foreach (var (method, path) in writeEndpoints)
        {
            var response = await _client.SendAsync(new HttpRequestMessage(method, path));

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
        }
    }

    private Task<HttpResponseMessage> GetAsync(string? fetchSite)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, NotesPath);
        if (fetchSite is not null)
        {
            request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, fetchSite);
        }

        return _client.SendAsync(request);
    }

    private static string ToRequestPath(string routeText) =>
        "/" + RouteParameter().Replace(routeText.TrimStart('/'), PathPlaceholderValue);

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
