// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The speech settings routes on the real server (which enforces the body limit): with nothing stored the local engine and spoken
/// replies are on; the answer never carries an address or a key, and a body that still sends them stores neither; every refusal
/// names the field that broke a rule and repeats nothing of the body; the routes need the session and a write the guard header.
/// </summary>
[TestFixture]
public class SpeechSettingsApiTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string ErrorsProperty = "errors";
    private const string JsonMediaType = "application/json";
    private const string TextMediaType = "text/plain";
    private const string Marker = "old-field-marker";
    private const int TooLongVoiceLength = 40;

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
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
    }

    [Test]
    public async Task Nothing_stored_answers_the_local_engine_with_spoken_replies_on_and_without_an_address_or_a_key()
    {
        var response = await _client.GetAsync(SettingsPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var settings = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        settings.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["engine", "spokenReplies", "replyVoice", "aiCorrection", "cleanup", "cleanupService", "cleanupOftenSlow"], ignoreOrder: true);
        settings.GetProperty("engine").GetString().ShouldBe("LocalStt");
        settings.GetProperty("spokenReplies").GetBoolean().ShouldBeTrue();
        settings.GetProperty("replyVoice").GetString().ShouldBe("supertonic:F1");
        settings.GetProperty("aiCorrection").GetBoolean().ShouldBeTrue();
        settings.GetProperty("cleanup").GetBoolean().ShouldBeFalse();
        settings.GetProperty("cleanupService").GetString().ShouldBe("NotConfigured");
        settings.GetProperty("cleanupOftenSlow").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_cleanup_switch_is_stored_and_a_request_without_it_keeps_it()
    {
        (await PutAsync(new { engine = "LocalStt", cleanup = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutAsync(new { engine = "LocalStt", aiCorrection = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;
        settings.GetProperty("cleanup").GetBoolean().ShouldBeTrue();
        settings.GetProperty("aiCorrection").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_ai_correction_switch_is_stored_and_a_request_without_it_keeps_it()
    {
        (await PutAsync(new { engine = "LocalStt", aiCorrection = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutAsync(new { engine = "LocalStt", spokenReplies = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;
        settings.GetProperty("aiCorrection").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task Switching_speech_off_and_on_again_is_stored_without_any_address()
    {
        (await PutAsync(new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var off = await EngineAsync();
        (await PutAsync(new { engine = "LocalStt" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        off.ShouldBe("None");
        (await EngineAsync()).ShouldBe("LocalStt");
    }

    [Test]
    public async Task An_old_body_with_address_and_key_is_accepted_and_stores_neither()
    {
        var response = await PutAsync(new { engine = "LocalStt", localSttUrl = $"https://{Marker}.example.org/", apiKey = Marker });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetStringAsync(SettingsPath)).ShouldNotContain(Marker);
        await using var context = TestDatabase.CreateContext();
        var row = await context.SpeechSettings.AsNoTracking().SingleAsync();
        row.Engine.ShouldBe(SpeechEngine.LocalStt);
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(Marker);
    }

    [Test]
    public async Task An_engine_only_put_stores_neither_the_switch_nor_the_voice_and_a_later_choice_survives_the_next_engine_only_put()
    {
        (await PutAsync(new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using (var context = TestDatabase.CreateContext())
        {
            var row = await context.SpeechSettings.AsNoTracking().SingleAsync();
            row.SpokenReplies.ShouldBeNull();
            row.ReplyVoice.ShouldBeNull();
        }

        (await PutAsync(new { engine = "LocalStt", spokenReplies = false, replyVoice = "supertonic:M3" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutAsync(new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;
        settings.GetProperty("engine").GetString().ShouldBe("None");
        settings.GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
        settings.GetProperty("replyVoice").GetString().ShouldBe("supertonic:M3");
    }

    [TestCase("{}")]
    [TestCase("{\"engine\":null}")]
    [TestCase("{\"engine\":5}")]
    [TestCase("{\"engine\":-1}")]
    public async Task An_engine_that_is_missing_or_undefined_is_refused_with_the_engine_key(string body)
    {
        var response = await _client.PutAsync(SettingsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        await ShouldBeRefusedWithAsync(response, "Engine");
    }

    [TestCase("{\"engine\":\"Cloud\"}")]
    [TestCase("{\"engine\":}")]
    [TestCase("[]")]
    public async Task An_engine_name_that_does_not_exist_or_a_broken_body_is_refused_with_400_and_stores_nothing(string body)
    {
        var response = await _client.PutAsync(SettingsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task An_unknown_engine_name_is_refused_with_the_json_path_key_and_a_fixed_text()
    {
        var response = await _client.PutAsync(SettingsPath, new StringContent("{\"engine\":\"Cloud\"}", Encoding.UTF8, JsonMediaType));

        await ShouldBeRefusedWithAsync(response, "$.engine");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("Cloud");
    }

    [Test]
    public async Task The_engine_may_be_sent_as_the_number_of_a_defined_value()
    {
        var response = await _client.PutAsync(SettingsPath, new StringContent("{\"engine\":0}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await EngineAsync()).ShouldBe("None");
    }

    [Test]
    public async Task A_body_without_a_json_content_type_is_415()
    {
        var response = await _client.PutAsync(SettingsPath, new StringContent("{\"engine\":\"None\"}", Encoding.UTF8, TextMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Test]
    public async Task A_body_over_the_limit_by_its_content_length_is_413_and_stores_nothing()
    {
        var body = $"{{\"engine\":\"None\",\"replyVoice\":\"{Marker}{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PutAsync(SettingsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        await ShouldBeNothingStoredAsync();
        _factory.Logs.ErrorCount.ShouldBe(0);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.GetAsync(SettingsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutAsJsonAsync(SettingsPath, new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_without_the_guard_header_is_403_and_changes_nothing()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PutAsJsonAsync(SettingsPath, new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task The_engine_is_stored_as_the_defined_value_and_the_settings_row_is_single()
    {
        await PutAsync(new { engine = "LocalStt" });
        await PutAsync(new { engine = "None" });

        await using var context = TestDatabase.CreateContext();
        var rows = await context.SpeechSettings.AsNoTracking().ToListAsync();
        rows.Count.ShouldBe(1);
        rows[0].Engine.ShouldBe(SpeechEngine.None);
    }

    [Test]
    public async Task The_switch_and_the_voice_are_stored_and_a_later_change_without_them_keeps_them()
    {
        (await PutAsync(new { engine = "None", spokenReplies = false, replyVoice = "supertonic:M3" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutAsync(new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;
        settings.GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
        settings.GetProperty("replyVoice").GetString().ShouldBe("supertonic:M3");
    }

    [Test]
    public async Task An_unknown_voice_is_refused_with_the_field_key_and_never_echoed()
    {
        var response = await PutAsync(new { engine = "None", replyVoice = "marker-voice" });

        await ShouldBeRefusedWithAsync(response, "ReplyVoice");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("marker-voice");
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task A_voice_over_the_length_limit_is_refused_with_the_field_key()
    {
        var response = await PutAsync(new { engine = "None", replyVoice = new string('v', TooLongVoiceLength) });

        await ShouldBeRefusedWithAsync(response, "ReplyVoice");
    }

    private Task<HttpResponseMessage> PutAsync(object body) => _client.PutAsJsonAsync(SettingsPath, body);

    private async Task<string?> EngineAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement.GetProperty("engine").GetString();

    private static async Task ShouldBeNothingStoredAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.SpeechSettings.AsNoTracking().AnyAsync()).ShouldBeFalse();
    }

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
