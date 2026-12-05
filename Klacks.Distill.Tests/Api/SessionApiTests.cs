// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SessionApiTests
{
    private const string StatePath = "/api/session";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string LogoutPath = "/api/session/logout";
    private const string PasswordPath = "/api/session/password";
    private const string DevicesPath = "/api/session/devices";
    private const string Password = "session-api-password-5c2e";
    private const string WrongPassword = "session-api-wrong-pass-8f1a";
    private const string NewPassword = "session-api-new-password-0b9d";
    private const string CookieName = "distill_session";
    private const string SetCookieHeader = "Set-Cookie";
    private const string CookieHeader = "Cookie";
    private const string ExpiresAttribute = "expires=";
    private const string SetupRequired = "SetupRequired";
    private const string SignedIn = "SignedIn";
    private const string SignedOut = "SignedOut";
    private const string FrameworkWebCategory = "Microsoft.AspNetCore";
    private const string FrameworkDataCategory = "Microsoft.EntityFrameworkCore";
    private const string FrameworkWebMarker = "Request starting";
    private const string FrameworkDataMarker = "Executed DbCommand";
    private const int SessionDays = OwnerSessionDefaults.AbsoluteDays;
    private const int DayTolerance = 1;
    private const int PastClockOffsetDays = 60;

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);

    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory _factory = null!;
    private readonly List<string> _responses = [];

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _time = new AdjustableTimeProvider(Start);
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(_time));
        _responses.Clear();
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task A_fresh_installation_asks_for_the_setup_and_names_the_password_rules()
    {
        using var client = _factory.CreateGuardedClient();

        var state = await StateAsync(client);

        state.GetProperty("state").GetString().ShouldBe(SetupRequired);
        state.GetProperty("passwordMinLength").GetInt32().ShouldBe(OwnerPasswordRules.MinLength);
        state.GetProperty("passwordMaxLength").GetInt32().ShouldBe(OwnerPasswordRules.MaxLength);
    }

    [Test]
    public async Task The_setup_signs_in_with_a_persistent_http_only_strict_cookie_for_the_absolute_limit_of_seven_days()
    {
        using var client = _factory.CreateGuardedClient();

        var response = await PostAsync(client, SetupPath, new { password = Password });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cookie = SessionSetCookie(response);
        var attributes = cookie.ToLowerInvariant();
        attributes.ShouldContain("httponly");
        attributes.ShouldContain("samesite=strict");
        attributes.ShouldContain("path=/");
        attributes.ShouldNotContain("secure");
        (Expires(cookie) - DateTimeOffset.UtcNow).TotalDays.ShouldBe(SessionDays, DayTolerance);
        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SignedIn);
    }

    [Test]
    public async Task The_cookie_lifetime_follows_the_real_clock_even_when_the_application_clock_is_far_in_the_past()
    {
        var pastClock = new AdjustableTimeProvider(DateTimeOffset.UtcNow.AddDays(-PastClockOffsetDays));
        using var factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(pastClock));
        using var client = factory.CreateGuardedClient();

        var response = await PostAsync(client, SetupPath, new { password = Password });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (Expires(SessionSetCookie(response)) - DateTimeOffset.UtcNow).TotalDays.ShouldBe(SessionDays, DayTolerance);
        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SignedIn);
    }

    [Test]
    public async Task A_second_setup_is_refused_and_the_first_password_stays_valid()
    {
        using var first = _factory.CreateGuardedClient();
        await PostAsync(first, SetupPath, new { password = Password });
        using var second = _factory.CreateGuardedClient();

        (await PostAsync(second, SetupPath, new { password = NewPassword })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await PostAsync(second, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Of_two_simultaneous_setups_exactly_one_wins_and_only_its_password_signs_in()
    {
        using var first = _factory.CreateGuardedClient();
        using var second = _factory.CreateGuardedClient();

        var answers = await Task.WhenAll(
            first.PostAsJsonAsync(SetupPath, new { password = Password }),
            second.PostAsJsonAsync(SetupPath, new { password = NewPassword }));

        answers.Select(answer => answer.StatusCode).OrderBy(code => code)
            .ShouldBe([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
        answers.Count(answer => answer.Headers.Contains(SetCookieHeader)).ShouldBe(1);
        var winner = answers[0].StatusCode == HttpStatusCode.NoContent ? Password : NewPassword;
        var loser = winner == Password ? NewPassword : Password;
        using var fresh = _factory.CreateGuardedClient();
        (await PostAsync(fresh, LoginPath, new { password = loser })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(fresh, LoginPath, new { password = winner })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase(OwnerPasswordRules.MinLength - 1)]
    [TestCase(OwnerPasswordRules.MaxLength + 1)]
    public async Task A_setup_password_outside_the_length_rules_is_refused_and_no_owner_is_created(int length)
    {
        using var client = _factory.CreateGuardedClient();
        var password = new string('x', length);

        var response = await PostAsync(client, SetupPath, new { password });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(password);
        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SetupRequired);
    }

    [Test]
    public async Task A_sign_in_before_the_setup_is_answered_with_conflict()
    {
        using var client = _factory.CreateGuardedClient();

        (await PostAsync(client, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_wrong_password_is_401_and_the_right_one_signs_in()
    {
        await SetupOwnerAsync();
        using var client = _factory.CreateGuardedClient();
        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SignedOut);

        var wrong = await PostAsync(client, LoginPath, new { password = WrongPassword });
        var right = await PostAsync(client, LoginPath, new { password = Password });

        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrong.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        right.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SignedIn);
    }

    [Test]
    public async Task The_sign_out_ends_the_session_of_this_device_on_the_server_so_a_copied_cookie_stops_working()
    {
        using var client = _factory.CreateGuardedClient();
        var copiedCookie = SessionCookieValue(await PostAsync(client, SetupPath, new { password = Password }));
        (await StateWithCookieAsync(_factory, copiedCookie)).ShouldBe(SignedIn);

        (await PostAsync(client, LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SignedOut);
        (await StateWithCookieAsync(_factory, copiedCookie)).ShouldBe(SignedOut);
        (await PostPasswordWithCookieAsync(_factory, copiedCookie)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_sign_out_ends_only_this_device_and_the_other_stays_signed_in()
    {
        using var first = await SetupOwnerAsync();
        using var second = _factory.CreateGuardedClient();
        (await PostAsync(second, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await PostAsync(first, LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StateAsync(first)).GetProperty("state").GetString().ShouldBe(SignedOut);
        (await StateAsync(second)).GetProperty("state").GetString().ShouldBe(SignedIn);
    }

    [Test]
    public async Task An_anonymous_sign_out_changes_nothing_and_leaves_a_signed_in_session_signed_in()
    {
        using var signedIn = await SetupOwnerAsync();
        using var anonymous = _factory.CreateGuardedClient();

        (await PostAsync(anonymous, LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using (var context = TestDatabase.CreateContext())
        {
            (await context.OwnerSessions.CountAsync(session => session.RevokedUtc != null)).ShouldBe(0);
        }

        (await StateAsync(signedIn)).GetProperty("state").GetString().ShouldBe(SignedIn);
    }

    [Test]
    public async Task A_route_that_needs_the_session_answers_401_without_a_redirect()
    {
        await SetupOwnerAsync();
        using var client = _factory.CreateGuardedClient(allowAutoRedirect: false);

        var response = await PostAsync(client, PasswordPath, new { currentPassword = Password, newPassword = NewPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task After_five_wrong_passwords_the_right_one_is_locked_with_retry_after_until_the_lockout_ends()
    {
        await SetupOwnerAsync();
        using var client = _factory.CreateGuardedClient();
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            (await PostAsync(client, LoginPath, new { password = WrongPassword })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var locked = await PostAsync(client, LoginPath, new { password = Password });

        locked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        locked.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));
        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));
        (await PostAsync(client, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task After_five_wrong_current_passwords_the_change_is_locked_with_retry_after_and_the_session_stays()
    {
        using var client = await SetupOwnerAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordChangeMaxFailures; attempt++)
        {
            (await PostAsync(client, PasswordPath, new { currentPassword = WrongPassword, newPassword = NewPassword })).StatusCode
                .ShouldBe(HttpStatusCode.UnprocessableEntity);
        }

        var locked = await PostAsync(client, PasswordPath, new { currentPassword = Password, newPassword = NewPassword });

        locked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        locked.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes));
        locked.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        (await StateAsync(client)).GetProperty("state").GetString().ShouldBe(SignedIn);
        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes));
        (await PostAsync(client, PasswordPath, new { currentPassword = Password, newPassword = NewPassword })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_password_change_needs_the_current_password_and_ends_every_other_session_but_keeps_this_cookie()
    {
        using var changer = await SetupOwnerAsync();
        using var other = _factory.CreateGuardedClient();
        var otherCookie = SessionCookieValue(await PostAsync(other, LoginPath, new { password = Password }));

        (await PostAsync(changer, PasswordPath, new { currentPassword = WrongPassword, newPassword = NewPassword })).StatusCode
            .ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await StateAsync(changer)).GetProperty("state").GetString().ShouldBe(SignedIn);

        var changed = await PostAsync(changer, PasswordPath, new { currentPassword = Password, newPassword = NewPassword });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        changed.Headers.Contains(SetCookieHeader).ShouldBeFalse();

        (await StateAsync(changer)).GetProperty("state").GetString().ShouldBe(SignedIn);
        (await StateWithCookieAsync(_factory, otherCookie)).ShouldBe(SignedOut);
        (await PostPasswordWithCookieAsync(_factory, otherCookie)).ShouldBe(HttpStatusCode.Unauthorized);
        (await StateAsync(other)).GetProperty("state").GetString().ShouldBe(SignedOut);
        using var fresh = _factory.CreateGuardedClient();
        (await PostAsync(fresh, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(fresh, LoginPath, new { password = NewPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_new_password_outside_the_length_rules_is_refused_and_the_old_one_stays()
    {
        using var client = await SetupOwnerAsync();

        (await PostAsync(client, PasswordPath, new { currentPassword = Password, newPassword = "short" })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);

        using var fresh = _factory.CreateGuardedClient();
        (await PostAsync(fresh, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_cookie_never_outlives_its_owner_and_never_works_for_a_new_owner()
    {
        using var old = _factory.CreateGuardedClient();
        var oldCookie = SessionCookieValue(await PostAsync(old, SetupPath, new { password = Password }));

        await TestDatabase.RemoveOwnerAsync();
        (await StateAsync(old)).GetProperty("state").GetString().ShouldBe(SetupRequired);

        using var newcomer = _factory.CreateGuardedClient();
        (await PostAsync(newcomer, SetupPath, new { password = NewPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StateAsync(old)).GetProperty("state").GetString().ShouldBe(SignedOut);
        (await StateWithCookieAsync(_factory, oldCookie)).ShouldBe(SignedOut);
        (await PostPasswordWithCookieAsync(_factory, oldCookie)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_cookie_survives_a_restart_with_the_same_key_ring_and_fails_with_another_one()
    {
        var keyRing = Path.Combine(Path.GetTempPath(), $"distill-session-keyring-{Guid.NewGuid():N}");
        try
        {
            string cookie;
            using (var before = new DistillApiFactory(keyRingPath: keyRing))
            {
                using var client = before.CreateGuardedClient();
                cookie = SessionCookieValue(await PostAsync(client, SetupPath, new { password = Password }));
            }

            using (var after = new DistillApiFactory(keyRingPath: keyRing))
            {
                (await StateWithCookieAsync(after, cookie)).ShouldBe(SignedIn);
            }

            (await StateWithCookieAsync(_factory, cookie)).ShouldBe(SignedOut);
        }
        finally
        {
            if (Directory.Exists(keyRing))
            {
                Directory.Delete(keyRing, recursive: true);
            }
        }
    }

    [Test]
    public async Task No_password_hash_session_hash_or_cookie_appears_in_any_response_or_log_line()
    {
        using var client = _factory.CreateGuardedClient();
        var firstCookie = SessionCookieValue(await PostAsync(client, SetupPath, new { password = Password }));
        var firstHash = await StoredPasswordHashAsync();
        await PostAsync(client, LoginPath, new { password = WrongPassword });
        await PostAsync(client, PasswordPath, new { currentPassword = WrongPassword, newPassword = NewPassword });
        await PostAsync(client, PasswordPath, new { currentPassword = Password, newPassword = NewPassword });
        var secondHash = await StoredPasswordHashAsync();
        using var second = _factory.CreateGuardedClient();
        var secondCookie = SessionCookieValue(await PostAsync(second, LoginPath, new { password = NewPassword }));
        await GetAsync(second, DevicesPath);
        await PostAsync(client, SetupPath, new { password = "x" });

        var secrets = new List<(string Kind, string Value)>
        {
            ("password", Password),
            ("wrong password", WrongPassword),
            ("new password", NewPassword),
            ("first stored hash", firstHash),
            ("second stored hash", secondHash),
        };
        secrets.AddRange((await StoredSessionHashesAsync()).Select(hash => ("session hash", hash)));
        var cookies = new List<(string Kind, string Value)>
        {
            ("first cookie value", CookieValueOnly(firstCookie)),
            ("second cookie value", CookieValueOnly(secondCookie)),
        };

        SecretLeakScan.FindLeak(secrets, cookies, _responses, _factory.Logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task No_secret_appears_in_any_response_or_log_line_at_information_level_including_sign_out_and_failing_paths()
    {
        _factory.Dispose();
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<TimeProvider>(_time);
            services.Configure<LoggerFilterOptions>(options =>
            {
                options.Rules.Add(new LoggerFilterRule(null, FrameworkWebCategory, LogLevel.Information, null));
                options.Rules.Add(new LoggerFilterRule(null, FrameworkDataCategory, LogLevel.Information, null));
            });
        });
        var secrets = new List<(string Kind, string Value)> { ("password", Password), ("wrong password", WrongPassword), ("new password", NewPassword) };
        var cookies = new List<string>();

        using var first = _factory.CreateGuardedClient();
        cookies.Add(SessionCookieValue(await PostAsync(first, SetupPath, new { password = Password })));
        await RememberStoredOwnerAsync(secrets);
        using var second = _factory.CreateGuardedClient();
        cookies.Add(SessionCookieValue(await PostAsync(second, LoginPath, new { password = Password })));
        await PostAsync(second, LoginPath, new { password = WrongPassword });
        await PostAsync(first, PasswordPath, new { currentPassword = WrongPassword, newPassword = NewPassword });
        await PostAsync(first, PasswordPath, new { currentPassword = Password, newPassword = NewPassword });
        using var third = _factory.CreateGuardedClient();
        cookies.Add(SessionCookieValue(await PostAsync(third, LoginPath, new { password = NewPassword })));
        await GetAsync(third, DevicesPath);
        await RememberStoredOwnerAsync(secrets);
        await PostAsync(first, LogoutPath, null);
        await RememberStoredOwnerAsync(secrets);
        await PostAsync(first, LogoutPath, null);
        foreach (var cookie in cookies)
        {
            await StateWithCookieAsync(_factory, cookie);
            await PostPasswordWithCookieAsync(_factory, cookie);
        }

        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            await PostAsync(second, LoginPath, new { password = WrongPassword });
        }

        (await PostAsync(second, LoginPath, new { password = NewPassword })).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        await PostAsync(second, SetupPath, new { password = "x" });

        var entries = _factory.Logs.Entries;
        entries.ShouldContain(entry => entry.Message.Contains(FrameworkWebMarker, StringComparison.Ordinal));
        entries.ShouldContain(entry => entry.Message.Contains(FrameworkDataMarker, StringComparison.Ordinal));
        var cookieSecrets = cookies.Select((cookie, index) => ($"cookie value #{index}", CookieValueOnly(cookie))).ToList();
        SecretLeakScan.FindLeak(secrets, cookieSecrets, _responses, entries).ShouldBeNull();
    }

    private static async Task RememberStoredOwnerAsync(List<(string Kind, string Value)> secrets)
    {
        secrets.Add(("stored hash", await StoredPasswordHashAsync()));
        secrets.AddRange((await StoredSessionHashesAsync()).Select(hash => ("session hash", hash)));
    }

    private async Task<HttpClient> SetupOwnerAsync()
    {
        var client = _factory.CreateGuardedClient();
        (await PostAsync(client, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return client;
    }

    private async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object? body)
    {
        var response = body is null ? await client.PostAsync(path, content: null) : await client.PostAsJsonAsync(path, body);
        _responses.Add(await response.Content.ReadAsStringAsync());
        _responses.Add(string.Join("\n", response.Headers.Select(header => $"{header.Key}: {string.Join(",", header.Value)}")));
        return response;
    }

    private static string SessionSetCookie(HttpResponseMessage response) =>
        response.Headers.GetValues(SetCookieHeader).Single(value => value.StartsWith(CookieName + "=", StringComparison.Ordinal));

    private static string SessionCookieValue(HttpResponseMessage response) => SessionSetCookie(response).Split(';')[0];

    private static string CookieValueOnly(string cookie) => cookie.Split('=', 2)[1];

    private static DateTimeOffset Expires(string setCookie) =>
        DateTimeOffset.Parse(
            setCookie.Split(';').Single(part => part.Trim().StartsWith(ExpiresAttribute, StringComparison.OrdinalIgnoreCase))
                .Split('=', 2)[1].Trim(),
            CultureInfo.InvariantCulture);

    private static async Task<string> StoredPasswordHashAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.OwnerAccounts.AsNoTracking().SingleAsync()).PasswordHash;
    }

    private static async Task<List<string>> StoredSessionHashesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerSessions.AsNoTracking().Select(session => session.TokenHash).ToListAsync();
    }

    private async Task GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        _responses.Add(await response.Content.ReadAsStringAsync());
        _responses.Add(string.Join("\n", response.Headers.Select(header => $"{header.Key}: {string.Join(",", header.Value)}")));
    }

    private static async Task<JsonElement> StateAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync(StatePath)).RootElement.Clone();

    private static async Task<string?> StateWithCookieAsync(DistillApiFactory factory, string cookie)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, StatePath);
        request.Headers.Add(CookieHeader, cookie);
        var response = await client.SendAsync(request);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("state").GetString();
    }

    private static async Task<HttpStatusCode> PostPasswordWithCookieAsync(DistillApiFactory factory, string cookie)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Post, PasswordPath)
        {
            Content = JsonContent.Create(new { currentPassword = NewPassword, newPassword = Password }),
        };
        request.Headers.Add(CookieHeader, cookie);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
