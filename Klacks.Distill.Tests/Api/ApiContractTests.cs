// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Pins the statements of docs/api.md that a web UI relies on and that no feature test covers: the shape of validation errors, the
/// status of a body without a JSON content type, of a wrong method and of a refused second start.
/// </summary>
[TestFixture]
public class ApiContractTests
{
    private const string JsonMediaType = "application/json";
    private const string TextMediaType = "text/plain";
    private const string NotesPath = "/api/notes";
    private const string LoginPath = "/api/session/login";
    private const string StartPath = "/api/pipeline/start";
    private const string RunPath = "/api/pipeline/run";
    private const string ErrorsProperty = "errors";
    private const string JsonErrorKey = "$.password";
    private const string JsonErrorText = "The input was not valid.";
    private const string QueryErrorKey = "PageSize";
    private const string SubmittedValue = "x";
    private const int TooLongPasswordLength = 129;

    private StubDistillPipeline _stub = null!;
    private TaskCompletionSource _release = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private HttpClient _anonymous = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _stub = new StubDistillPipeline { Release = _release };
        _factory = new DistillApiFactory(services => services.AddScoped<IDistillPipeline>(_ => _stub));
        _client = await _factory.CreateSignedInClientAsync();
        _anonymous = _factory.CreateGuardedClient();
    }

    [TearDown]
    public void TearDown()
    {
        _release.TrySetResult();
        _anonymous.Dispose();
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task A_query_value_of_the_wrong_type_is_refused_with_a_pascal_case_key_and_a_text_that_repeats_the_value()
    {
        var response = await _client.GetAsync($"{NotesPath}?pageSize={SubmittedValue}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadAsync(response)).GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldBe([QueryErrorKey]);
        errors.GetProperty(QueryErrorKey)[0].GetString().ShouldBe($"The value '{SubmittedValue}' is not valid for {QueryErrorKey}.");
    }

    [Test]
    public async Task A_query_value_out_of_range_is_refused_with_a_text_that_does_not_repeat_the_value()
    {
        var response = await _client.GetAsync($"{NotesPath}?pageSize=0");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = (await ReadAsync(response)).GetProperty(ErrorsProperty).GetProperty(QueryErrorKey)[0].GetString();
        text.ShouldBe($"The field {QueryErrorKey} must be between 1 and 100.");
    }

    [Test]
    public async Task A_body_that_is_not_valid_json_is_refused_with_a_dollar_path_key_and_a_fixed_text()
    {
        using var content = new StringContent("{\"password\":}", Encoding.UTF8, JsonMediaType);

        var response = await _anonymous.PostAsync(LoginPath, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadAsync(response)).GetProperty(ErrorsProperty);
        errors.GetProperty(JsonErrorKey)[0].GetString().ShouldBe(JsonErrorText);
    }

    [Test]
    public async Task A_body_property_that_breaks_a_rule_is_refused_with_a_pascal_case_key()
    {
        using var content = new StringContent($"{{\"password\":\"{new string('p', TooLongPasswordLength)}\"}}", Encoding.UTF8, JsonMediaType);

        var response = await _anonymous.PostAsync(LoginPath, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty(ErrorsProperty).EnumerateObject().Select(property => property.Name).ShouldBe(["Password"]);
    }

    [TestCase(TextMediaType)]
    [TestCase(null)]
    public async Task A_body_route_without_a_json_content_type_is_415_signed_in_or_not(string? mediaType)
    {
        foreach (var client in new[] { _client, _anonymous })
        {
            using var content = mediaType is null ? null : new StringContent("{\"password\":\"x\"}", Encoding.UTF8, mediaType);

            var response = await client.PostAsync(LoginPath, content);

            response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        }
    }

    [Test]
    public async Task A_body_route_that_needs_the_session_answers_401_before_it_looks_at_the_content_type()
    {
        using var content = new StringContent("{}", Encoding.UTF8, TextMediaType);

        var response = await _anonymous.PostAsync("/api/source-accounts", content);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("DELETE", NotesPath)]
    [TestCase("POST", NotesPath)]
    [TestCase("PUT", "/api/session")]
    [TestCase("PATCH", "/api/settings")]
    [TestCase("GET", "/api/notes/11111111-1111-1111-1111-111111111111/done")]
    [TestCase("POST", "/api/notes/11111111-1111-1111-1111-111111111111/kept-open")]
    [TestCase("POST", "/api/notes/counts")]
    [TestCase("GET", "/api/notes/done")]
    [TestCase("PUT", "/api/notes/done")]
    public async Task A_wrong_method_on_a_known_route_is_404_when_signed_in_and_401_otherwise_never_405(string method, string path)
    {
        var signedIn = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
        var anonymous = await _anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        signedIn.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await signedIn.Content.ReadAsStringAsync()).ShouldBeEmpty();
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_refused_background_start_has_a_problem_details_body_and_the_refused_run_has_none()
    {
        (await _client.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _stub.Entered.Task;

        var start = await _client.PostAsync(StartPath, null);
        var run = await _client.PostAsync(RunPath, null);

        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await ReadAsync(start);
        problem.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.Conflict);
        problem.GetProperty("title").GetString().ShouldBe("Conflict");
        run.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await run.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
