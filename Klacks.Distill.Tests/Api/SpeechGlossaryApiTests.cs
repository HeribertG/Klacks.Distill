// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The name list routes on the real server: the built-in names are listed read only, the owner adds, changes and removes entries
/// (cleaned, mishearings without repeats), a refused entry names the field and repeats nothing of the body, a full list is a 409, an
/// unknown id a 404, a body over the limit a 413, and the routes need the session and a write the guard header.
/// </summary>
[TestFixture]
public class SpeechGlossaryApiTests
{
    private const string GlossaryPath = "/api/speech/glossary";
    private const string ErrorsProperty = "errors";
    private const string Marker = "glossary-marker-7d1c";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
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
    public async Task An_empty_list_shows_the_built_in_names_with_their_mishearings_merged_per_term()
    {
        var list = await GetAsync();

        list.GetProperty("own").GetArrayLength().ShouldBe(0);
        var distill = list.GetProperty("builtIn").EnumerateArray().Single(entry => entry.GetProperty("term").GetString() == "Distill");
        distill.GetProperty("mishearings").EnumerateArray().Select(value => value.GetString()).ShouldContain("die Style");
        list.GetProperty("builtIn").EnumerateArray().Count(entry => entry.GetProperty("term").GetString() == "Distill").ShouldBe(1);
    }

    [Test]
    public async Task An_added_entry_is_cleaned_listed_changed_and_removed()
    {
        var response = await _client.PostAsJsonAsync(
            GlossaryPath, new { term = "  Rösti\u202E Bar ", mishearings = new[] { "Rösti Baar", "rösti baar", "Rösti Bar", " Rosti Bar " } });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        created.GetProperty("term").GetString().ShouldBe("Rösti Bar");
        created.GetProperty("mishearings").EnumerateArray().Select(value => value.GetString()).ShouldBe(["Rösti Baar", "Rosti Bar"]);
        var id = created.GetProperty("id").GetGuid();
        (await GetAsync()).GetProperty("own").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(id);

        (await _client.PutAsJsonAsync($"{GlossaryPath}/{id}", new { term = "Rösti-Bar", mishearings = Array.Empty<string>() }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var changed = (await GetAsync()).GetProperty("own").EnumerateArray().Single();
        changed.GetProperty("term").GetString().ShouldBe("Rösti-Bar");
        changed.GetProperty("mishearings").GetArrayLength().ShouldBe(0);

        (await _client.DeleteAsync($"{GlossaryPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_term_already_in_the_list_is_refused_without_regard_to_letter_case_and_another_entry_may_not_take_it()
    {
        (await _client.PostAsJsonAsync(GlossaryPath, new { term = "Rösti Bar" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var second = await _client.PostAsJsonAsync(GlossaryPath, new { term = "Café Olten" });
        var secondId = JsonDocument.Parse(await second.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(GlossaryPath, new { term = "rösti bar" }), "Term");
        await ShouldBeRefusedWithAsync(await _client.PutAsJsonAsync($"{GlossaryPath}/{secondId}", new { term = "RÖSTI BAR" }), "Term");
        (await _client.PutAsJsonAsync($"{GlossaryPath}/{secondId}", new { term = "café olten" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase("{}", "Term")]
    [TestCase("{\"term\":\"   \"}", "Term")]
    [TestCase("{\"term\":\"\\u202E\"}", "Term")]
    [TestCase("{\"term\":\"Name\",\"mishearings\":[\"  \"]}", "Mishearings")]
    public async Task An_empty_term_or_mishearing_is_refused_with_the_field_key(string body, string key)
    {
        var response = await _client.PostAsync(GlossaryPath, new StringContent(body, Encoding.UTF8, "application/json"));

        await ShouldBeRefusedWithAsync(response, key);
    }

    [Test]
    public async Task Too_long_values_and_too_many_mishearings_are_refused_and_nothing_of_the_body_is_repeated()
    {
        var longValue = Marker + new string('x', SpeechGlossaryLimits.MaxTermLength);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(GlossaryPath, new { term = longValue }), "Term");
        await ShouldBeRefusedWithAsync(
            await _client.PostAsJsonAsync(GlossaryPath, new { term = "Name", mishearings = new[] { longValue } }), "Mishearings");
        await ShouldBeRefusedWithAsync(
            await _client.PostAsJsonAsync(
                GlossaryPath,
                new { term = "Name", mishearings = Enumerable.Range(0, SpeechGlossaryLimits.MaxMishearings + 1).Select(index => $"m{index}") }),
            "Mishearings");
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_full_list_refuses_one_more_entry_with_409()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            for (var index = 0; index < SpeechGlossaryLimits.MaxOwnEntries; index++)
            {
                context.SpeechGlossaryEntries.Add(new Klacks.Distill.Api.Domain.Models.SpeechGlossaryEntry
                {
                    Id = Guid.NewGuid(), Term = $"Name {index}", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow,
                });
            }

            await context.SaveChangesAsync();
        }

        (await _client.PostAsJsonAsync(GlossaryPath, new { term = "One more" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task An_unknown_id_is_404_for_a_change_and_a_removal()
    {
        var id = Guid.NewGuid();

        (await _client.PutAsJsonAsync($"{GlossaryPath}/{id}", new { term = "Name" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"{GlossaryPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        var body = $"{{\"term\":\"{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PostAsync(GlossaryPath, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task Without_a_session_the_list_is_401_and_without_the_guard_header_a_write_is_403()
    {
        using var anonymous = _factory.CreateGuardedClient();
        (await anonymous.GetAsync(GlossaryPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        (await unguarded.PostAsJsonAsync(GlossaryPath, new { term = "Name" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    private async Task<JsonElement> GetAsync() => JsonDocument.Parse(await _client.GetStringAsync(GlossaryPath)).RootElement;

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(Marker);
        JsonDocument.Parse(text).RootElement.GetProperty(ErrorsProperty).EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
