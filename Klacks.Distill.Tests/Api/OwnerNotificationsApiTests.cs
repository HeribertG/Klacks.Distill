// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The owner notification routes on the real server with a recording stand-in for the bot service (the real one is never called):
/// the token is stored encrypted and never returned, a token of the wrong shape is refused without asking the bot service, a
/// rejected token is 400 and an unreachable bot service 424 (nothing stored in both), the pairing code lives only in the start
/// answer, one look reads once and only inside an open pairing, parallel looks are refused, the confirmation takes no chat from the
/// client, the test message is 429 within a minute, and the routes need the session and the guard header.
/// </summary>
[TestFixture]
public partial class OwnerNotificationsApiTests
{
    private const string Base = "/api/owner-notifications";
    private const string SettingsPath = Base + "/settings";
    private const string LanguagePath = Base + "/language";
    private const string PairingPath = Base + "/pairing";
    private const string CheckPath = Base + "/pairing/check";
    private const string ConfirmPath = Base + "/pairing/confirm";
    private const string RecipientPath = Base + "/recipient";
    private const string TestPath = Base + "/test";
    private const string OpenPath = Base + "/open";
    private const string Token = "123456789:AAEhBP0av28H-apimarker0123456789abc";
    private const string BotName = "distill_owner_bot";
    private const long ChatId = 4711004711;
    private const string GetMe = "getMe";
    private const string GetUpdates = "getUpdates";
    private const string SendMessage = "sendMessage";
    private const string Evil = "evil.test";
    private const int ExpiredAfterMinutes = 11;
    private const int NightHour = 23;
    private const int TooManyBytes = 20_000;
    private const int GateAdvanceMinutes = 5;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private MovableClock _clock = null!;
    private readonly ManualTimeProvider _gateTime = new(DateTimeOffset.UtcNow);
    private FuncHttpMessageHandler _bot = null!;
    private string _lastCode = string.Empty;
    private Func<string, Task<HttpResponseMessage>> _answer = null!;
    private readonly List<string> _bodies = [];

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new MovableClock(DateTime.UtcNow);
        _bot = new FuncHttpMessageHandler((request, _) => _answer(request.RequestUri!.AbsolutePath.Split('/')[^1]));
        _factory = DistillApiFactory.StartOnKestrel(services =>
        {
            services.AddHttpClient(TelegramBotApiContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _bot);
            services.RemoveAll<IDistillClock>();
            services.AddSingleton<IDistillClock>(_clock);
            services.RemoveAll<OwnerNotificationTestGate>();
            services.AddSingleton(new OwnerNotificationTestGate(_gateTime));
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        _bot.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
        _clock.UtcNow = DateTime.UtcNow;
        _gateTime.Advance(TimeSpan.FromMinutes(GateAdvanceMinutes));
        _bot.Requests.Clear();
        _bodies.Clear();
        _lastCode = string.Empty;
        _answer = DefaultAnswer;
    }

    [Test]
    public async Task The_token_is_stored_encrypted_and_never_returned()
    {
        var put = await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });

        put.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerNotificationSettings.AsNoTracking().SingleAsync();
        row.ProtectedBotToken.ShouldNotBeNull().ShouldNotContain(Token);
        row.BotUserName.ShouldBe(BotName);
        var summary = await GetJsonAsync(SettingsPath);
        summary.GetProperty("hasBotToken").GetBoolean().ShouldBeTrue();
        summary.GetProperty("botUserName").GetString().ShouldBe(BotName);
        summary.GetProperty("paired").GetBoolean().ShouldBeFalse();
        summary.GetProperty("quietHours").GetString().ShouldBe("22:00-07:00");
        summary.ToString().ShouldNotContain(Token);
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(Token, StringComparison.Ordinal));
    }

    [TestCase("12345:short")]
    [TestCase("not a token at all")]
    public async Task A_token_of_the_wrong_shape_is_400_and_telegram_is_not_asked(string token)
    {
        var put = await PutAsync(new { telegramEnabled = true, language = "de", botToken = token });

        await ShouldBeRefusedWithAsync(put, "BotToken");
        _bot.Requests.ShouldBeEmpty();
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task A_token_telegram_rejects_is_400_and_not_stored()
    {
        _answer = _ => Task.FromResult(Json(HttpStatusCode.Unauthorized, """{"ok":false,"error_code":401,"description":"Unauthorized"}"""));

        var put = await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });

        await ShouldBeRefusedWithAsync(put, "BotToken");
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task Telegram_unreachable_is_424_and_nothing_is_stored()
    {
        _answer = _ => throw new HttpRequestException("unreachable");

        var put = await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });

        put.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        JsonDocument.Parse(await put.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString().ShouldBe("BotUnreachable");
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task A_new_token_clears_the_pairing()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        (await _client.PostAsync(PairingPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });

        (await CheckStateAsync()).ShouldBe("None");
    }

    [Test]
    public async Task An_empty_token_removes_the_bot_and_the_paired_chat()
    {
        await PairAsync();

        (await PutAsync(new { telegramEnabled = true, language = "de", botToken = string.Empty })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerNotificationSettings.AsNoTracking().SingleAsync();
        row.ProtectedBotToken.ShouldBeNull();
        row.ChatId.ShouldBeNull();
        (await CheckStateAsync()).ShouldBe("None");
    }

    [Test]
    public async Task A_token_left_out_keeps_the_bot()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        _bot.Requests.Clear();

        (await PutAsync(new { telegramEnabled = false, language = "en" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        _bot.Requests.ShouldBeEmpty();
        var summary = await GetJsonAsync(SettingsPath);
        summary.GetProperty("hasBotToken").GetBoolean().ShouldBeTrue();
        summary.GetProperty("telegramEnabled").GetBoolean().ShouldBeFalse();
        summary.GetProperty("language").GetString().ShouldBe("en");
    }

    [Test]
    public async Task A_link_base_from_the_host_header_is_never_used()
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, SettingsPath)
        {
            Content = JsonContent.Create(new { telegramEnabled = true, language = "de" }),
        };
        request.Headers.Host = Evil;

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.NoContent, HttpStatusCode.BadRequest);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerNotificationSettings.AsNoTracking().SingleOrDefaultAsync())?.LinkBaseUrl.ShouldBeNull();
        (await _client.GetStringAsync(SettingsPath)).ShouldNotContain(Evil);
    }

    [Test]
    public async Task A_language_that_breaks_the_rule_is_400_with_the_field_key_and_nothing_stored()
    {
        await ShouldBeRefusedWithAsync(await PutAsync(new { telegramEnabled = true, language = "xx" }), "Language");
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task A_link_address_in_the_body_of_an_old_client_is_ignored_and_never_stored_or_returned()
    {
        (await PutAsync(new { telegramEnabled = true, language = "de", linkBaseUrl = "https://user@evil.test" })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        (await context.OwnerNotificationSettings.AsNoTracking().SingleAsync()).LinkBaseUrl.ShouldBeNull();
        var summary = await GetJsonAsync(SettingsPath);
        summary.TryGetProperty("linkBaseUrl", out _).ShouldBeFalse();
        summary.TryGetProperty("linkBaseUrlFixed", out _).ShouldBeFalse();
    }

    [Test]
    public async Task A_settings_body_over_the_limit_is_413()
    {
        var body = $$"""{"telegramEnabled":true,"language":"de","botToken":"{{new string('a', TooManyBytes)}}"}""";

        var response = await _client.PutAsync(SettingsPath, new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        _bot.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_pairing_code_is_22_url_safe_characters_and_only_in_the_deep_link()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });

        var start = await _client.PostAsync(PairingPath, null);

        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        var answer = JsonDocument.Parse(await start.Content.ReadAsStringAsync()).RootElement;
        answer.EnumerateObject().Select(property => property.Name).ShouldBe(["deepLink", "expiresUtc"], ignoreOrder: true);
        var match = DeepLink().Match(answer.GetProperty("deepLink").GetString()!);
        match.Success.ShouldBeTrue();
        match.Groups["bot"].Value.ShouldBe(BotName);
        match.Groups["code"].Value.Length.ShouldBe(22);
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(match.Groups["code"].Value, StringComparison.Ordinal));
    }

    [Test]
    public async Task Starting_a_pairing_without_a_bot_is_409()
    {
        var start = await _client.PostAsync(PairingPath, null);

        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await start.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString().ShouldBe("NoBot");
    }

    [Test]
    public async Task Check_calls_get_updates_once_per_request_and_never_outside_a_pairing()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        _bot.Requests.Clear();

        (await CheckStateAsync()).ShouldBe("None");
        CountCalls(GetUpdates).ShouldBe(0);
        await _client.PostAsync(PairingPath, null);

        (await CheckStateAsync()).ShouldBe("Waiting");
        CountCalls(GetUpdates).ShouldBe(1);
        (await CheckStateAsync()).ShouldBe("Waiting");
        CountCalls(GetUpdates).ShouldBe(2);
    }

    [Test]
    public async Task Parallel_checks_are_refused()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await _client.PostAsync(PairingPath, null);
        var release = new TaskCompletionSource();
        var entered = new TaskCompletionSource();
        _answer = async method =>
        {
            entered.TrySetResult();
            await release.Task;
            return DefaultAnswer(method).Result;
        };

        var first = _client.PostAsync(CheckPath, null);
        await entered.Task;
        var second = await _client.PostAsync(CheckPath, null);
        release.SetResult();
        var firstResponse = await first;

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await second.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString().ShouldBe("PairingBusy");
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        CountCalls(GetUpdates).ShouldBe(1);
    }

    [Test]
    public async Task A_received_message_shows_the_chat_ending_only_and_ends_all_reads()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await StartPairingAsync();
        _answer = ReceivedAnswer;

        var check = await _client.PostAsync(CheckPath, null);
        var body = await check.Content.ReadAsStringAsync();
        var again = await CheckStateAsync();

        var status = JsonDocument.Parse(body).RootElement;
        status.GetProperty("state").GetString().ShouldBe("Received");
        status.GetProperty("chatIdEnding").GetString().ShouldBe(ChatId.ToString()[^4..]);
        body.ShouldNotContain(ChatId.ToString());
        again.ShouldBe("Received");
        CountCalls(GetUpdates).ShouldBe(1);
    }

    [Test]
    public async Task Confirm_takes_no_chat_id_from_the_client()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await StartPairingAsync();
        var early = await _client.PostAsJsonAsync(ConfirmPath, new { chatId = 999 });
        _answer = ReceivedAnswer;
        await _client.PostAsync(CheckPath, null);

        var confirm = await _client.PostAsJsonAsync(ConfirmPath, new { chatId = 999 });

        early.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        confirm.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerNotificationSettings.AsNoTracking().SingleAsync();
        row.ChatId.ShouldBe(ChatId);
        row.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
        (await CheckStateAsync()).ShouldBe("None");
    }

    [Test]
    public async Task Confirm_after_expiry_is_409()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await StartPairingAsync();
        _answer = ReceivedAnswer;
        await _client.PostAsync(CheckPath, null);
        _clock.UtcNow = _clock.UtcNow.AddMinutes(ExpiredAfterMinutes);

        var confirm = await _client.PostAsync(ConfirmPath, null);

        confirm.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerNotificationSettings.AsNoTracking().SingleAsync()).ChatId.ShouldBeNull();
    }

    [Test]
    public async Task An_expired_pairing_reads_no_more_updates()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await StartPairingAsync();
        _clock.UtcNow = _clock.UtcNow.AddMinutes(ExpiredAfterMinutes);
        _bot.Requests.Clear();

        (await CheckStateAsync()).ShouldBe("Expired");

        CountCalls(GetUpdates).ShouldBe(0);
    }

    [Test]
    public async Task A_cancelled_pairing_and_a_removed_recipient_are_204_and_the_token_stays()
    {
        await PairAsync();

        (await _client.DeleteAsync(RecipientPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await _client.PostAsync(PairingPath, null);
        (await _client.DeleteAsync(PairingPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await CheckStateAsync()).ShouldBe("None");
        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerNotificationSettings.AsNoTracking().SingleAsync();
        row.ChatId.ShouldBeNull();
        row.ProtectedBotToken.ShouldNotBeNull();
    }

    [Test]
    public async Task A_test_without_a_ready_channel_is_409()
    {
        var response = await _client.PostAsync(TestPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString().ShouldBe("NotReady");
    }

    [Test]
    public async Task Test_is_429_within_a_minute()
    {
        await PairAsync();

        var first = await _client.PostAsync(TestPath, null);
        var second = await _client.PostAsync(TestPath, null);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await first.Content.ReadAsStringAsync()).RootElement.GetProperty("outcome").GetString().ShouldBe("Delivered");
        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        int.Parse(second.Headers.GetValues("Retry-After").Single()).ShouldBeInRange(1, 60);
        CountCalls(SendMessage).ShouldBe(1);
    }

    [Test]
    public async Task The_language_route_changes_the_language_alone()
    {
        await PairAsync();
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = (string?)null });

        var put = await _client.PutAsJsonAsync(LanguagePath, new { language = "it" });

        put.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var summary = await GetJsonAsync(SettingsPath);
        summary.GetProperty("language").GetString().ShouldBe("it");
        summary.GetProperty("telegramEnabled").GetBoolean().ShouldBeTrue();
        summary.GetProperty("hasBotToken").GetBoolean().ShouldBeTrue();
        summary.GetProperty("paired").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_language_route_creates_the_row_with_the_defaults_when_there_is_none()
    {
        var put = await _client.PutAsJsonAsync(LanguagePath, new { language = "fr" });

        put.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerNotificationSettings.AsNoTracking().SingleAsync();
        row.Language.ShouldBe("fr");
        row.TelegramEnabled.ShouldBeFalse();
        row.ProtectedBotToken.ShouldBeNull();
    }

    [TestCase("xx")]
    [TestCase("DE")]
    public async Task A_language_outside_the_four_is_400_and_not_stored(string language)
    {
        var put = await _client.PutAsJsonAsync(LanguagePath, new { language });

        await ShouldBeRefusedWithAsync(put, "Language");
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerNotificationSettings.AsNoTracking().SingleOrDefaultAsync()).ShouldBeNull();
    }

    [Test]
    public async Task The_language_route_without_a_language_is_400()
    {
        var put = await _client.PutAsJsonAsync(LanguagePath, new { });

        await ShouldBeRefusedWithAsync(put, "Language");
    }

    [Test]
    public async Task Every_write_route_needs_the_request_header_and_a_session()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        using var anonymous = _factory.CreateGuardedClient();
        var writes = new (HttpMethod Method, string Path)[]
        {
            (HttpMethod.Put, SettingsPath), (HttpMethod.Post, PairingPath), (HttpMethod.Post, CheckPath), (HttpMethod.Post, ConfirmPath),
            (HttpMethod.Delete, PairingPath), (HttpMethod.Delete, RecipientPath), (HttpMethod.Post, TestPath), (HttpMethod.Put, LanguagePath),
        };

        foreach (var (method, path) in writes)
        {
            (await unguarded.SendAsync(Write(method, path))).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
            (await anonymous.SendAsync(Write(method, path))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
        }

        (await anonymous.GetAsync(SettingsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(OpenPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _bot.Requests.ShouldBeEmpty();
        await ShouldBeNothingStoredAsync();
    }

    [Test]
    public async Task A_cross_site_request_is_refused()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, SettingsPath);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task No_answer_body_contains_the_token_or_the_full_chat_id()
    {
        await PairAsync();
        await _client.PostAsync(TestPath, null);
        await _client.GetAsync(SettingsPath);
        await _client.GetAsync(OpenPath);
        await PutAsync(new { telegramEnabled = true, language = "xx", botToken = Token });

        _bodies.ShouldNotBeEmpty();
        foreach (var body in _bodies)
        {
            body.ShouldNotContain(Token);
            body.ShouldNotContain(ChatId.ToString());
        }
    }

    [Test]
    public async Task Only_the_pairing_start_answer_carries_the_code()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await StartPairingAsync();
        _answer = ReceivedAnswer;
        await _client.PostAsync(CheckPath, null);
        await _client.PostAsync(ConfirmPath, null);
        await _client.GetAsync(SettingsPath);
        await _client.GetAsync(OpenPath);

        _bodies.Count(body => body.Contains(_lastCode, StringComparison.Ordinal)).ShouldBe(1);
        _bodies.Single(body => body.Contains(_lastCode, StringComparison.Ordinal)).ShouldContain("deepLink");
    }

    [Test]
    public async Task The_open_list_has_kinds_and_counts_only()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var due = _clock.UtcNow.AddHours(-1);
            context.OwnerNotificationEvents.AddRange(
                Event(OwnerNotificationKind.SignInLost, "marker-key-a", due),
                Event(OwnerNotificationKind.SignInLost, "marker-key-b", due.AddMinutes(10)),
                Event(OwnerNotificationKind.DeadlineSoon, "marker-key-c", _clock.UtcNow.AddHours(5)));
            await context.SaveChangesAsync();
        }

        var response = await _client.GetAsync(OpenPath);
        var body = await response.Content.ReadAsStringAsync();

        var overview = JsonDocument.Parse(body).RootElement;
        overview.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["groups", "channelState", "telegramConfigured", "securityAlertsReady", "quietNow", "nextAllowedUtc"], ignoreOrder: true);
        var groups = overview.GetProperty("groups").EnumerateArray().ToList();
        groups.Count.ShouldBe(1);
        groups[0].EnumerateObject().Select(property => property.Name).ShouldBe(["kind", "count", "firstDueUtc", "reported"], ignoreOrder: true);
        groups[0].GetProperty("kind").GetString().ShouldBe("SignInLost");
        groups[0].GetProperty("count").GetInt32().ShouldBe(2);
        body.ShouldNotContain("marker-key");
    }

    [Test]
    public async Task The_open_list_says_quiet_now_and_the_next_allowed_time()
    {
        var night = _clock.UtcNow.Date.AddHours(NightHour);
        _clock.UtcNow = night;

        var overview = await GetJsonAsync(OpenPath);

        overview.GetProperty("quietNow").GetBoolean().ShouldBeTrue();
        overview.GetProperty("nextAllowedUtc").GetDateTime().ToUniversalTime().ShouldBe(night.Date.AddDays(1).AddHours(7));
        _clock.UtcNow = night.Date.AddHours(12);
        var day = await GetJsonAsync(OpenPath);
        day.GetProperty("quietNow").GetBoolean().ShouldBeFalse();
        day.GetProperty("nextAllowedUtc").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public void No_route_clears_or_dismisses_a_notification()
    {
        var paths = _factory.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText!)
            .Where(path => path.StartsWith("api/owner-notifications", StringComparison.OrdinalIgnoreCase))
            .ToList();

        paths.ShouldNotBeEmpty();
        paths.ShouldNotContain(path => path.Contains("clear", StringComparison.OrdinalIgnoreCase) || path.Contains("dismiss", StringComparison.OrdinalIgnoreCase));
    }

    private static OwnerNotificationEvent Event(OwnerNotificationKind kind, string key, DateTime due) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, SubjectKey = key, ConditionSinceUtc = due, DueUtc = due,
    };

    private static HttpRequestMessage Write(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        if (method != HttpMethod.Delete)
        {
            request.Content = JsonContent.Create(new { telegramEnabled = true, language = "de" });
        }

        return request;
    }

    private int CountCalls(string method)
    {
        lock (_bot.Requests)
        {
            return _bot.Requests.Count(request => request.RequestUri!.AbsolutePath.EndsWith("/" + method, StringComparison.Ordinal));
        }
    }

    private async Task<HttpResponseMessage> PutAsync(object body)
    {
        var response = await _client.PutAsJsonAsync(SettingsPath, body);
        _bodies.Add(await response.Content.ReadAsStringAsync());
        return response;
    }

    private async Task<JsonElement> GetJsonAsync(string path)
    {
        var text = await _client.GetStringAsync(path);
        _bodies.Add(text);
        return JsonDocument.Parse(text).RootElement;
    }

    private async Task<string?> CheckStateAsync()
    {
        var response = await _client.PostAsync(CheckPath, null);
        var text = await response.Content.ReadAsStringAsync();
        _bodies.Add(text);
        return JsonDocument.Parse(text).RootElement.GetProperty("state").GetString();
    }

    private async Task StartPairingAsync()
    {
        var start = await _client.PostAsync(PairingPath, null);
        var text = await start.Content.ReadAsStringAsync();
        _bodies.Add(text);
        _lastCode = DeepLink().Match(JsonDocument.Parse(text).RootElement.GetProperty("deepLink").GetString()!).Groups["code"].Value;
    }

    private async Task PairAsync()
    {
        await PutAsync(new { telegramEnabled = true, language = "de", botToken = Token });
        await StartPairingAsync();
        _answer = ReceivedAnswer;
        await _client.PostAsync(CheckPath, null);
        (await _client.PostAsync(ConfirmPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _answer = DefaultAnswer;
    }

    private static async Task ShouldBeNothingStoredAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var row = await context.OwnerNotificationSettings.AsNoTracking().SingleOrDefaultAsync();
        (row?.ProtectedBotToken).ShouldBeNull();
    }

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors");
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }

    private Task<HttpResponseMessage> DefaultAnswer(string method) => Task.FromResult(method switch
    {
        GetMe => Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":{"id":1,"is_bot":true,"username":"{{{BotName}}}"}}"""),
        GetUpdates => Json(HttpStatusCode.OK, """{"ok":true,"result":[]}"""),
        _ => Json(HttpStatusCode.OK, """{"ok":true,"result":{"message_id":7}}"""),
    });

    private Task<HttpResponseMessage> ReceivedAnswer(string method)
    {
        if (method != GetUpdates)
        {
            return DefaultAnswer(method);
        }

        var date = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var update = $$$"""{"update_id":10,"message":{"message_id":1,"date":{{{date}}},"chat":{"id":{{{ChatId}}},"type":"private"},"from":{"id":{{{ChatId}}},"is_bot":false},"text":"/start {{{_lastCode}}}"}}""";
        return Task.FromResult(Json(HttpStatusCode.OK, $$"""{"ok":true,"result":[{{update}}]}"""));
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    [GeneratedRegex(@"\Ahttps://t\.me/(?<bot>[A-Za-z0-9_]+)\?start=(?<code>[A-Za-z0-9_-]{22})\z")]
    private static partial Regex DeepLink();
}
