// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The speech settings routes on the real server (which enforces the body limit): the default is the engine <c>None</c>; a stored
/// change comes back as it was normalised; the key is stored encrypted and never returned or logged; every refusal names the field
/// that broke a rule and repeats nothing of the body; the routes need the session and a write the guard header.
/// </summary>
[TestFixture]
public class SpeechSettingsApiTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string Address = "https://stt.example.org/";
    private const string ApiKey = "stt-api-test-key-7c41-marker";
    private const string ErrorsProperty = "errors";
    private const string JsonMediaType = "application/json";
    private const string TextMediaType = "text/plain";
    private const int FragmentOfKey = 10;
    private const int TooLongKeyLength = 801;
    private const int TooLongAddressLength = 501;

    private static readonly string[] TraceCategories = ["Microsoft", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Klacks"];

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel(services => services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Trace);
            foreach (var category in TraceCategories)
            {
                logging.AddFilter(category, LogLevel.Trace);
            }
        }));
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
    public async Task Nothing_stored_answers_the_engine_none_without_an_address_and_without_a_key()
    {
        var response = await _client.GetAsync(SettingsPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var settings = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        settings.EnumerateObject().Select(property => property.Name).ShouldBe(["engine", "localSttUrl", "hasApiKey", "spokenReplies", "replyVoice"], ignoreOrder: true);
        settings.GetProperty("engine").GetString().ShouldBe("None");
        settings.GetProperty("localSttUrl").ValueKind.ShouldBe(JsonValueKind.Null);
        settings.GetProperty("hasApiKey").GetBoolean().ShouldBeFalse();
        settings.GetProperty("spokenReplies").GetBoolean().ShouldBeTrue();
        settings.GetProperty("replyVoice").GetString().ShouldBe("supertonic:F1");
    }

    [Test]
    public async Task A_stored_change_comes_back_with_the_normalised_address_and_the_presence_of_the_key_never_the_key()
    {
        var response = await PutAsync(new { engine = "LocalStt", localSttUrl = "  https://stt.example.org:8443/base  ", apiKey = ApiKey });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var body = await _client.GetStringAsync(SettingsPath);
        body.ShouldNotContain(ApiKey);
        var settings = JsonDocument.Parse(body).RootElement;
        settings.GetProperty("engine").GetString().ShouldBe("LocalStt");
        settings.GetProperty("localSttUrl").GetString().ShouldBe("https://stt.example.org:8443/base/");
        settings.GetProperty("hasApiKey").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_key_is_stored_only_encrypted_and_never_reaches_a_log_or_an_answer()
    {
        var put = await PutAsync(new { engine = "LocalStt", localSttUrl = Address, apiKey = ApiKey });
        var get = await _client.GetAsync(SettingsPath);

        await using var context = TestDatabase.CreateContext();
        var row = await context.SpeechSettings.AsNoTracking().SingleAsync();
        row.ProtectedApiKey.ShouldNotBeNullOrEmpty();
        row.ProtectedApiKey.ShouldNotContain(ApiKey);
        _factory.Services.GetRequiredService<ISecretProtector>().Unprotect(row.ProtectedApiKey).ShouldBe(ApiKey);
        var responses = new[] { await put.Content.ReadAsStringAsync(), await get.Content.ReadAsStringAsync() };
        SecretLeakScan.FindLeak([("speech key", ApiKey)], [], responses, _factory.Logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task Switching_the_engine_off_keeps_the_address_and_the_key_and_switching_it_on_again_needs_no_retyping()
    {
        await PutAsync(new { engine = "LocalStt", localSttUrl = Address, apiKey = ApiKey });

        (await PutAsync(new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var off = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;
        (await PutAsync(new { engine = "LocalStt" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var on = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;

        off.GetProperty("engine").GetString().ShouldBe("None");
        off.GetProperty("localSttUrl").GetString().ShouldBe(Address);
        off.GetProperty("hasApiKey").GetBoolean().ShouldBeTrue();
        on.GetProperty("engine").GetString().ShouldBe("LocalStt");
        on.GetProperty("hasApiKey").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Clearing_removes_the_key_only()
    {
        await PutAsync(new { engine = "LocalStt", localSttUrl = Address, apiKey = ApiKey });

        (await PutAsync(new { engine = "LocalStt", clearApiKey = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;
        settings.GetProperty("hasApiKey").GetBoolean().ShouldBeFalse();
        settings.GetProperty("localSttUrl").GetString().ShouldBe(Address);
    }

    [Test]
    public async Task A_new_address_on_another_host_drops_the_stored_key()
    {
        await PutAsync(new { engine = "LocalStt", localSttUrl = Address, apiKey = ApiKey });

        await PutAsync(new { engine = "LocalStt", localSttUrl = "https://elsewhere.example.org/" });

        JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement.GetProperty("hasApiKey").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_local_engine_without_an_address_is_refused_with_the_address_key()
    {
        var response = await PutAsync(new { engine = "LocalStt" });

        await ShouldBeRefusedWithAsync(response, "LocalSttUrl");
        (await _client.GetStringAsync(SettingsPath)).ShouldContain("\"None\"");
    }

    [TestCase("http://stt.example.org/")]
    [TestCase("http://192.168.1.20:5200/")]
    [TestCase("https://user:pass@stt.example.org/")]
    [TestCase("https://stt.example.org/?token=abc-marker")]
    [TestCase("https://stt.example.org/#frag-marker")]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("not a url marker")]
    public async Task An_address_that_is_not_allowed_is_refused_with_the_address_key_and_never_echoed(string address)
    {
        var response = await PutAsync(new { engine = "LocalStt", localSttUrl = address, apiKey = ApiKey });

        await ShouldBeRefusedWithAsync(response, "LocalSttUrl");
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain("marker");
        text.ShouldNotContain(ApiKey);
        (await _client.GetStringAsync(SettingsPath)).ShouldContain("\"hasApiKey\":false");
    }

    [TestCase("http://localhost:5200/")]
    [TestCase("http://127.0.0.1:5200/")]
    [TestCase("http://[::1]:5200/")]
    public async Task Plain_http_to_this_machine_is_accepted_also_with_a_key(string address)
    {
        var response = await PutAsync(new { engine = "LocalStt", localSttUrl = address, apiKey = ApiKey });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_address_over_the_limit_is_refused_with_the_address_key()
    {
        var response = await PutAsync(new { engine = "LocalStt", localSttUrl = "https://a.example.org/" + new string('p', TooLongAddressLength) });

        await ShouldBeRefusedWithAsync(response, "LocalSttUrl");
    }

    [Test]
    public async Task A_key_over_the_limit_is_refused_with_the_key_key_and_never_echoed()
    {
        var tooLong = new string('k', TooLongKeyLength);

        var response = await PutAsync(new { engine = "LocalStt", localSttUrl = Address, apiKey = tooLong });

        await ShouldBeRefusedWithAsync(response, "ApiKey");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(tooLong[..FragmentOfKey]);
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
    public async Task An_engine_name_that_does_not_exist_or_a_broken_body_is_refused_with_400(string body)
    {
        var response = await _client.PutAsync(SettingsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.GetStringAsync(SettingsPath)).ShouldContain("\"None\"");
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
        var body = $"{{\"engine\":\"LocalStt\",\"localSttUrl\":\"{Address}\",\"apiKey\":\"{ApiKey}{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PutAsync(SettingsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(ApiKey);
        (await _client.GetStringAsync(SettingsPath)).ShouldContain("\"None\"");
        _factory.Logs.ErrorCount.ShouldBe(0);
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(ApiKey);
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

        (await unguarded.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", localSttUrl = Address })).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);

        (await unguarded.GetStringAsync(SettingsPath)).ShouldContain("\"None\"");
    }

    [Test]
    public async Task The_engine_is_stored_as_the_defined_value_and_the_settings_row_is_single()
    {
        await PutAsync(new { engine = "LocalStt", localSttUrl = Address });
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
        (await _client.GetStringAsync(SettingsPath)).ShouldContain("supertonic:F1");
    }

    [Test]
    public async Task A_voice_over_the_length_limit_is_refused_with_the_field_key()
    {
        var response = await PutAsync(new { engine = "None", replyVoice = new string('v', 40) });

        await ShouldBeRefusedWithAsync(response, "ReplyVoice");
    }

    private Task<HttpResponseMessage> PutAsync(object body) => _client.PutAsJsonAsync(SettingsPath, body);

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
