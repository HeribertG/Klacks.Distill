// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// "Mark all shown done": 200 with the number when the count still matches, 409 when it does not, 400 for every malformed body or
/// another tab, 401 without a session, 403 without the request header, and nothing marked in every refused case.
/// </summary>
[TestFixture]
public class NoteBulkDoneApiTests
{
    private const string BulkPath = "/api/notes/done";
    private const string JsonMediaType = "application/json";
    private const int Notes = 3;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Marking_all_shown_answers_200_with_the_number_and_empties_the_open_tab()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, $"{{\"filter\":{{\"state\":\"Open\"}},\"count\":{Notes}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("marked").GetInt32().ShouldBe(Notes);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task A_count_that_differs_from_the_tab_is_409_without_detail_and_marks_nothing()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, $"{{\"filter\":{{\"state\":\"Open\"}},\"count\":{Notes - 1}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        root.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.Conflict);
        root.TryGetProperty("detail", out _).ShouldBeFalse();
        (await DoneAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_filters_of_the_body_narrow_what_is_marked()
    {
        var shown = await NoteStateSeed.AccountAsync();
        await SeedAsync(shown);
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, $"{{\"filter\":{{\"state\":\"Open\",\"accountId\":\"{shown}\"}},\"count\":{Notes}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DoneAsync()).ShouldBe(Notes);
    }

    [Test]
    public async Task The_largest_allowed_count_is_a_number_the_route_accepts()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, $"{{\"filter\":{{\"state\":\"Open\"}},\"count\":{NoteStateLimits.MaxBulkDoneCount}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [TestCase("{\"filter\":{\"state\":\"Done\"},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{\"state\":\"All\"},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{\"state\":7},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{},\"count\":1}", "Filter.State")]
    [TestCase("{\"filter\":{\"state\":\"Open\"}}", "Count")]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":0}", "Count")]
    [TestCase("{\"filter\":{\"state\":\"Open\"},\"count\":100001}", "Count")]
    [TestCase("{\"count\":1}", "Filter")]
    [TestCase("{\"filter\":{\"state\":\"Open\",\"minImportance\":9},\"count\":1}", "Filter.MinImportance")]
    [TestCase("{\"filter\":{\"state\":\"Open\",\"search\":\"a b c d e f\"},\"count\":1}", "Filter.Search")]
    public async Task A_malformed_body_or_another_tab_is_400_and_marks_nothing(string body, string key)
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());

        var response = await PostAsync(_client, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldContain(key);
        (await DoneAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Without_a_session_401_without_the_header_403_and_nothing_marked()
    {
        await SeedAsync(await NoteStateSeed.AccountAsync());
        using var anonymous = _factory.CreateGuardedClient();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        var body = $"{{\"filter\":{{\"state\":\"Open\"}},\"count\":{Notes}}}";

        (await PostAsync(anonymous, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(unguarded, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DoneAsync()).ShouldBe(0);
    }

    private static async Task SeedAsync(Guid accountId)
    {
        for (var index = 0; index < Notes; index++)
        {
            await NoteStateSeed.NoteAsync(accountId, $"Note {index}");
        }
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string body) =>
        client.PostAsync(BulkPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

    private static async Task<int> DoneAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.CountAsync(note => note.DoneUtc != null);
    }
}
