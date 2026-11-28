// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The Telegram sign-in routes end to end over the fake Telegram: status codes and bodies of design 7.4, validation before any call,
/// the session and request-guard requirement, the capped Retry-After, expiry, renewal, and that no connection outlives the application.
/// </summary>
[TestFixture]
public class TelegramSignInApiTests
{
    private const string Path = "/api/telegram-sign-ins";
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string JsonMediaType = "application/json";
    private const string ProblemMediaType = "application/problem+json";
    private const string SignInHeader = "X-Distill-Sign-In";
    private const string Waiting = "waiting";
    private const string Ended = "ended";
    private static readonly DateTimeOffset Start = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    private FakeTelegram _world = null!;
    private AdjustableTimeProvider _time = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _world = new FakeTelegram { SessionAfterConnect = [1, 2, 3] };
        _time = new AdjustableTimeProvider(Start);
    }

    [TearDown]
    public async Task TearDown() => await TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task A_new_account_is_created_in_two_steps()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var started = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41 79 000 00 42" });
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("codeDelivery").GetString().ShouldBe("App");
        body.GetProperty("expiresUtc").GetDateTime().ShouldBe(Start.UtcDateTime.AddSeconds(TelegramDefaults.SignInLifetimeSeconds));
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["signInId", "codeDelivery", "expiresUtc", "resendAfterSeconds"], ignoreOrder: true);
        body.GetProperty("resendAfterSeconds").GetInt32().ShouldBe(TelegramDefaults.CodeResendAfterSeconds);
        var signInId = body.GetProperty("signInId").GetGuid();

        var completed = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        completed.StatusCode.ShouldBe(HttpStatusCode.Created);
        var account = JsonDocument.Parse(await completed.Content.ReadAsStringAsync()).RootElement;
        account.GetProperty("renewed").GetBoolean().ShouldBeFalse();
        account.GetProperty("displayName").GetString().ShouldBe(TelegramDefaults.DefaultDisplayName);
        var list = await client.GetStringAsync("/api/source-accounts");
        list.ShouldContain("\"kind\":\"Telegram\"");
        list.ShouldContain("\"processingMode\":\"NotifyOnly\"");
        list.ShouldContain("\"aiAllowed\":false");
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task The_icon_and_the_name_of_the_start_reach_the_account_and_an_unknown_icon_starts_nothing()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var unknown = await client.PostAsJsonAsync(
            Path, new { displayName = "Chats", iconKey = "no-such-icon", apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });
        var emptyName = await client.PostAsJsonAsync(
            Path, new { displayName = "‮", apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        emptyName.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _world.Requests.ShouldBeEmpty();

        var started = await client.PostAsJsonAsync(
            Path, new { displayName = " Chats ", iconKey = "chat-dots", apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });
        var signInId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        await using var context = TestDatabase.CreateContext();
        var stored = await context.SourceAccounts.AsNoTracking().SingleAsync();
        stored.DisplayName.ShouldBe("Chats");
        stored.IconKey.ShouldBe("chat-dots");
    }

    [TestCase("{\"apiId\":\"12345\",\"apiHash\":\"0123\",\"phoneNumber\":\"+41790000042\"}")]
    [TestCase("{\"apiId\":\"12a45\",\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"+41790000042\"}")]
    [TestCase("{\"apiId\":\"12345\",\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"41790000042\"}")]
    [TestCase("{\"apiId\":\"12345\",\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"+4179\"}")]
    [TestCase("{\"apiId\":\"12345\",\"apiHash\":\"0123456789ABCDEF0123456789ABCDEF\",\"phoneNumber\":\"+41790000042\"}")]
    [TestCase("{\"apiId\":\"12345678901\",\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"+41790000042\"}")]
    [TestCase("{\"apiId\":\"9999999999\",\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"+41790000042\"}")]
    [TestCase("{\"apiId\":\"12345\",\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"+41  790000042\"}")]
    [TestCase("{\"apiHash\":\"0123456789abcdef0123456789abcdef\",\"phoneNumber\":\"+41790000042\"}")]
    [TestCase("")]
    public async Task A_malformed_start_is_refused_before_telegram_is_asked(string json)
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsync(Path, new StringContent(json, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity);
        _world.Calls.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
    }

    [TestCase("")]
    [TestCase("12 34")]
    [TestCase("abcde")]
    [TestCase("12345678901")]
    public async Task An_empty_or_malformed_code_is_refused_without_a_call(string code)
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _world.Calls.Clear();

        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _world.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_wrong_code_is_a_422_with_the_kind_only_and_the_third_ends_the_sign_in()
    {
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.CodeInvalid);
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);

        for (var attempt = 0; attempt < TelegramDefaults.MaxCodeTries; attempt++)
        {
            var response = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "11111" });
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"CodeInvalid\"}");
        }

        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "11111" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(TelegramDefaults.MaxCodeTries);
    }

    [Test]
    public async Task The_password_step_is_a_202_and_the_password_completes()
    {
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);

        (await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "pw" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var next = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });
        next.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await next.Content.ReadAsStringAsync()).ShouldBe("{\"next\":\"Password\"}");
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = new string('p', TelegramSignInRules.PasswordMaxLength + 1) }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _world.CallCount(FakeTelegramConnection.Password).ShouldBe(0);

        (await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "pw" })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_wrong_password_is_a_422_with_the_kind_only()
    {
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        _world.CheckPassword = _ => throw new TelegramCallException(TelegramErrorKind.PasswordInvalid);
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        var response = await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "wrong" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"PasswordInvalid\"}");
    }

    [Test]
    public async Task A_refused_start_is_a_422_with_the_kind_only()
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.ApiIdPublished));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"ApiIdPublished\"}");
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_payment_demand_or_an_outage_is_a_502()
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.SignInFailed));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("SignInFailed");
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_whose_session_may_remain_is_a_502_with_that_kind()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.SignInFailed);
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var response = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"SessionMayRemain\"}");
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_502_before_telegram_accepted_anything_has_an_empty_body()
    {
        _world.FailNext(FakeTelegramConnection.Connect, new TelegramCallException(TelegramErrorKind.Unreachable));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
    }

    [Test]
    public async Task A_long_flood_wait_is_a_429_with_a_capped_retry_after()
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.FloodWait, 86400));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.GetValues("Retry-After").Single().ShouldBe("3600");
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"TryMuchLater\"}");
    }

    [Test]
    public async Task After_a_flood_wait_on_a_code_both_start_routes_answer_429_without_asking_telegram_until_it_passed()
    {
        const int longWaitSeconds = 7200;
        const int elapsedSeconds = 60;
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var flooded = await StartAsync(client);
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.FloodWait, longWaitSeconds);
        (await client.PostAsJsonAsync($"{Path}/{flooded}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        _time.Advance(TimeSpan.FromSeconds(elapsedSeconds));
        var callsBefore = _world.Calls.Count;

        var start = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });
        var renewal = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });

        foreach (var response in new[] { start, renewal })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            response.Headers.GetValues("Retry-After").Single().ShouldBe(
                SecretRequestLimits.MaxRetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"TryMuchLater\"}");
            response.Headers.Contains(SignInHeader).ShouldBeFalse();
        }

        _world.Calls.Count.ShouldBe(callsBefore);
        _time.Advance(TimeSpan.FromSeconds(longWaitSeconds - elapsedSeconds));
        (await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(120)]
    [TestCase(3600)]
    public async Task A_flood_wait_up_to_the_cap_is_a_429_with_its_retry_after_and_no_body(int seconds)
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.FloodWait, seconds));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.GetValues("Retry-After").Single().ShouldBe(seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_third_waiting_sign_in_is_a_429_without_retry_after()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        await StartAsync(client);
        await StartAsync(client);

        var third = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        third.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        third.Headers.Contains("Retry-After").ShouldBeFalse();
        (await third.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"TooManyWaiting\"}");
        _world.Requests.Count.ShouldBe(TelegramDefaults.MaxPendingSignIns);
    }

    [Test]
    public async Task A_renewal_while_two_sign_ins_wait_is_a_429_with_its_kind_and_without_retry_after()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        await StartAsync(client);
        await StartAsync(client);
        _world.Requests.Clear();

        var renewal = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });

        renewal.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        renewal.Headers.Contains("Retry-After").ShouldBeFalse();
        (await renewal.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"TooManyWaiting\"}");
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_resend_is_a_429_with_the_seconds_left_and_a_200_with_the_next_wait_after_the_wait()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _time.Advance(TimeSpan.FromSeconds(10));

        var early = await client.PostAsync($"{Path}/{signInId}/code/resend", null);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        var later = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        early.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        early.Headers.GetValues("Retry-After").Single().ShouldBe("50");
        later.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await later.Content.ReadAsStringAsync()).ShouldBe($"{{\"resendAfterSeconds\":{TelegramDefaults.CodeResendAfterSeconds}}}");
        (await client.PostAsync($"{Path}/{Guid.NewGuid()}/code/resend", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _world.CallCount(FakeTelegramConnection.ResendCode).ShouldBe(1);
    }

    [Test]
    public async Task A_sign_in_past_its_lifetime_is_a_410_and_then_unknown()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.SignInLifetimeSeconds));

        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.Gone);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(0);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Renewal_of_an_existing_account_answers_200_and_keeps_the_account()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        _world.SessionAfterConnect = [7, 7, 7];

        var started = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        var startedBody = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement;
        startedBody.TryGetProperty("resendAfterSeconds", out var resendAfter).ShouldBeTrue();
        resendAfter.GetInt32().ShouldBe(TelegramDefaults.CodeResendAfterSeconds);
        var signInId = startedBody.GetProperty("signInId").GetGuid();
        var renewed = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        renewed.Headers.GetValues("X-Distill-Remote-Logout").Single().ShouldBe("done");
        var body = JsonDocument.Parse(await renewed.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("renewed").GetBoolean().ShouldBeTrue();
        body.GetProperty("accountId").GetGuid().ShouldBe(accountId);
        _world.LoggedOutPacingKeys.ShouldBe([accountId]);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_whose_old_session_cannot_be_ended_is_still_a_200_with_the_failed_header()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        created.Headers.Contains("X-Distill-Remote-Logout").ShouldBeFalse();
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var started = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });
        var signInId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var renewed = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        renewed.Headers.GetValues("X-Distill-Remote-Logout").Single().ShouldBe("failed");
        JsonDocument.Parse(await renewed.Content.ReadAsStringAsync()).RootElement.GetProperty("renewed").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_second_renewal_while_one_waits_is_a_409_with_an_empty_body_and_nothing_is_sent()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        (await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" })).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        _world.Requests.Clear();

        var second = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync()).ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Renewal_of_an_unknown_or_a_non_telegram_account_starts_nothing()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var mail = await client.PostAsync(
            "/api/source-accounts",
            new StringContent(
                "{\"displayName\":\"A\",\"host\":\"imap.telegram-test.example\",\"port\":993,\"useSsl\":true,\"userName\":\"u\",\"password\":\"p\"}",
                Encoding.UTF8,
                JsonMediaType));
        var mailId = Guid.Parse((await mail.Content.ReadAsStringAsync()).Trim('"'));

        (await client.PostAsJsonAsync($"{Path}/accounts/{Guid.NewGuid()}", new { phoneNumber = "+41790000042" })).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync($"{Path}/accounts/{mailId}", new { phoneNumber = "+41790000042" })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync($"{Path}/accounts/{mailId}", new { phoneNumber = "0790000042" })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_account_for_the_same_telegram_user_is_a_422_and_the_new_session_is_logged_out()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        var secondId = await StartAsync(client);

        var second = await client.PostAsJsonAsync($"{Path}/{secondId}/code", new { code = "12345" });

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await second.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"AccountAlreadyExists\"}");
        _world.LoggedOutPacingKeys.ShouldBe([secondId]);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_code_request_that_signs_the_session_in_by_itself_is_a_201_with_the_account()
    {
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("renewed").GetBoolean().ShouldBeFalse();
        body.TryGetProperty("signInId", out _).ShouldBeFalse();
        body.TryGetProperty("resendAfterSeconds", out _).ShouldBeFalse();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Cancel_and_unknown_sign_ins()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);

        (await client.PostAsync($"{Path}/{signInId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _world.OpenConnections.ShouldBe(0);
        (await client.PostAsync($"{Path}/{signInId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "pw" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsync($"{Path}/not-a-guid/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401_and_nothing_is_sent()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateGuardedClient();
        var id = Guid.NewGuid();

        (await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync($"{Path}/accounts/{id}", new { phoneNumber = "+41790000042" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync($"{Path}/{id}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync($"{Path}/{id}/code/resend", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync($"{Path}/{id}/password", new { password = "pw" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync($"{Path}/{id}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _world.Calls.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_the_request_guard_header_every_route_is_403_with_an_empty_body_and_nothing_is_sent()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync(guarded: false);
        var id = Guid.NewGuid();

        var responses = new[]
        {
            await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" }),
            await client.PostAsJsonAsync($"{Path}/accounts/{id}", new { phoneNumber = "+41790000042" }),
            await client.PostAsJsonAsync($"{Path}/{id}/code", new { code = "12345" }),
            await client.PostAsync($"{Path}/{id}/code/resend", null),
            await client.PostAsJsonAsync($"{Path}/{id}/password", new { password = "pw" }),
            await client.PostAsync($"{Path}/{id}/cancel", null),
        };

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        }

        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task No_waiting_sign_in_keeps_its_connection_open_after_the_application_stops()
    {
        var factory = CreateFactory();
        using (var client = await factory.CreateSignedInClientAsync())
        {
            await StartAsync(client);
            await StartAsync(client);
        }

        _world.OpenConnections.ShouldBe(2);
        factory.Dispose();

        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_wrong_code_says_waiting_twice_and_the_third_says_ended()
    {
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.CodeInvalid);
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        var states = new List<string?>();

        for (var attempt = 0; attempt < TelegramDefaults.MaxCodeTries; attempt++)
        {
            states.Add(SignInState(await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "11111" })));
        }

        states.ShouldBe([Waiting, Waiting, Ended]);
    }

    [Test]
    public async Task A_wrong_password_says_waiting_twice_and_the_third_says_ended()
    {
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        _world.CheckPassword = _ => throw new TelegramCallException(TelegramErrorKind.PasswordInvalid);
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });
        var states = new List<string?>();

        for (var attempt = 0; attempt < TelegramDefaults.MaxPasswordTries; attempt++)
        {
            states.Add(SignInState(await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "wrong" })));
        }

        states.ShouldBe([Waiting, Waiting, Ended]);
    }

    [Test]
    public async Task A_resend_in_the_password_phase_is_the_wrong_phase_and_says_waiting()
    {
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));

        var response = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        SignInState(response).ShouldBe(Waiting);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(ProblemMediaType);
        _world.CallCount(FakeTelegramConnection.ResendCode).ShouldBe(0);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "pw" })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_password_step_and_a_wrong_phase_say_waiting_and_the_completion_says_ended()
    {
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);

        var wrongPhase = await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "pw" });
        var next = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });
        var codeAgain = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });
        var completed = await client.PostAsJsonAsync($"{Path}/{signInId}/password", new { password = "pw" });

        wrongPhase.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        SignInState(wrongPhase).ShouldBe(Waiting);
        next.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        SignInState(next).ShouldBe(Waiting);
        codeAgain.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        SignInState(codeAgain).ShouldBe(Waiting);
        completed.StatusCode.ShouldBe(HttpStatusCode.Created);
        SignInState(completed).ShouldBe(Ended);
    }

    [Test]
    public async Task A_renewal_completed_by_the_code_says_ended()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync($"{Path}/{await StartAsync(client)}/code", new { code = "12345" });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var started = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });
        var signInId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();

        var renewed = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        SignInState(renewed).ShouldBe(Ended);
        SignInState(created).ShouldBe(Ended);
    }

    [Test]
    public async Task A_502_on_resend_after_a_telegram_failure_ends_the_sign_in_after_a_log_out_and_says_ended()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.Unreachable));

        var response = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        SignInState(response).ShouldBe(Ended);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_502_on_resend_whose_log_out_is_not_confirmed_says_that_a_session_may_remain_and_ended()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.Other));
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var response = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        SignInState(response).ShouldBe(Ended);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"SessionMayRemain\"}");
    }

    [Test]
    public async Task A_resend_without_a_further_delivery_is_a_409_that_keeps_the_sign_in_and_its_code()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.NoFurtherDelivery));

        var response = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        SignInState(response).ShouldBe(Waiting);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"NoFurtherDelivery\"}");
        _world.LoggedOutPacingKeys.ShouldBeEmpty();
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_502_on_resend_says_ended_when_the_resend_ended_the_sign_in()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);

        var response = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        SignInState(response).ShouldBe(Ended);
        (await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_resend_too_early_says_waiting_and_a_sent_one_too()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);

        var early = await client.PostAsync($"{Path}/{signInId}/code/resend", null);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        var sent = await client.PostAsync($"{Path}/{signInId}/code/resend", null);

        early.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        SignInState(early).ShouldBe(Waiting);
        sent.IsSuccessStatusCode.ShouldBeTrue();
        SignInState(sent).ShouldBe(Waiting);
    }

    [Test]
    public async Task A_flood_wait_on_the_code_says_ended()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.FloodWait, 30);

        var response = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        SignInState(response).ShouldBe(Ended);
    }

    [Test]
    public async Task An_expired_sign_in_says_ended_on_its_410()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var half = TimeSpan.FromSeconds(TelegramDefaults.SignInLifetimeSeconds / 2);
        var code = await StartAsync(client);
        _time.Advance(half);
        var password = await StartAsync(client);
        _time.Advance(half);

        var codeGone = await client.PostAsJsonAsync($"{Path}/{code}/code", new { code = "12345" });
        _time.Advance(half);
        var passwordGone = await client.PostAsJsonAsync($"{Path}/{password}/password", new { password = "pw" });

        codeGone.StatusCode.ShouldBe(HttpStatusCode.Gone);
        SignInState(codeGone).ShouldBe(Ended);
        passwordGone.StatusCode.ShouldBe(HttpStatusCode.Gone);
        SignInState(passwordGone).ShouldBe(Ended);
    }

    [Test]
    public async Task A_sign_in_whose_session_may_remain_says_ended()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var signInId = await StartAsync(client);
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.SignInFailed);
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var response = await client.PostAsJsonAsync($"{Path}/{signInId}/code", new { code = "12345" });

        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"SessionMayRemain\"}");
        SignInState(response).ShouldBe(Ended);
    }

    [Test]
    public async Task No_sign_in_state_on_a_404_on_the_start_routes_or_on_cancel()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var unknown = Guid.NewGuid();
        var responses = new List<HttpResponseMessage>
        {
            await client.PostAsJsonAsync($"{Path}/{unknown}/code", new { code = "12345" }),
            await client.PostAsync($"{Path}/{unknown}/code/resend", null),
            await client.PostAsJsonAsync($"{Path}/{unknown}/password", new { password = "pw" }),
            await client.PostAsync($"{Path}/{unknown}/cancel", null),
        };
        var first = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });
        responses.Add(first);
        var firstId = JsonDocument.Parse(await first.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();
        var created = await client.PostAsJsonAsync($"{Path}/{firstId}/code", new { code = "12345" });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var renewal = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" });
        responses.Add(renewal);
        responses.Add(await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = "+41790000042" }));
        var waiting = await StartAsync(client);
        responses.Add(await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" }));
        responses.Add(await client.PostAsync($"{Path}/{waiting}/cancel", null));
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);
        var renewalId = JsonDocument.Parse(await renewal.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();
        responses.Add(await client.PostAsync($"{Path}/{renewalId}/cancel", null));
        responses.Add(await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" }));

        responses.Select(response => (int)response.StatusCode).ShouldBe([404, 404, 404, 404, 200, 200, 409, 429, 204, 204, 422]);
        foreach (var response in responses)
        {
            response.Headers.Contains(SignInHeader).ShouldBeFalse();
        }
    }

    private static string? SignInState(HttpResponseMessage response) =>
        response.Headers.TryGetValues(SignInHeader, out var values) ? string.Join(",", values) : null;

    private static async Task<Guid> StartAsync(HttpClient client)
    {
        var started = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = "+41790000042" });
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();
    }

    private DistillApiFactory CreateFactory() =>
        new(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(new FakeTelegramConnectionFactory(_world));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_time);
        });
}
