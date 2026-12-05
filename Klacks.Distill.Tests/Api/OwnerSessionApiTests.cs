// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The server-side owner sessions on the real application with a clock the test moves: the device list (closed vocabulary, the current
/// device marked, no session id or hash in the answer), signing one device out, signing out everywhere, the idle end that slides with
/// use (written at most once a minute), the absolute end after seven days whatever the use, the limit of ten active sessions, and the one
/// sign-in again for a cookie of the time before server-side sessions.
/// </summary>
[TestFixture]
public class OwnerSessionApiTests
{
    private const string StatePath = "/api/session";
    private const string LoginPath = "/api/session/login";
    private const string DevicesPath = "/api/session/devices";
    private const string SetCookieHeader = "Set-Cookie";
    private const string CookieHeader = "Cookie";
    private const string CookieName = "distill_session";
    private const string SignedIn = "SignedIn";
    private const string SignedOut = "SignedOut";
    private const string IPhoneSafari =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1";
    private const string WindowsEdge =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0";
    private const string OldStampClaimType = "distill:stamp";
    private const string OldStampValue = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";
    private const int MinutesWithinIdleTime = 60;

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _time = new AdjustableTimeProvider(Start);
        _factory = new DistillApiFactory(services => services.AddSingleton<TimeProvider>(_time));
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task The_device_list_names_each_device_from_the_closed_vocabulary_marks_this_one_and_never_shows_an_id_of_a_cookie()
    {
        using var phone = await SignedInClientAsync(IPhoneSafari);
        using var laptop = await SignedInClientAsync(WindowsEdge);

        var response = await laptop.GetAsync(DevicesPath);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var devices = JsonDocument.Parse(body).RootElement.EnumerateArray().ToList();
        devices.Count.ShouldBe(2);
        var current = devices.Single(device => device.GetProperty("current").GetBoolean());
        current.GetProperty("platform").GetString().ShouldBe("Windows");
        current.GetProperty("browser").GetString().ShouldBe("Edge");
        current.GetProperty("authMethod").GetString().ShouldBe("Password");
        var other = devices.Single(device => !device.GetProperty("current").GetBoolean());
        other.GetProperty("platform").GetString().ShouldBe("IPhone");
        other.GetProperty("browser").GetString().ShouldBe("Safari");
        body.ShouldNotContain("Mozilla");
        foreach (var hash in await StoredHashesAsync())
        {
            body.ShouldNotContain(hash, Case.Insensitive);
        }
    }

    [Test]
    public async Task Signing_out_another_device_ends_its_session_on_its_next_request_and_leaves_this_one()
    {
        using var phone = await SignedInClientAsync(IPhoneSafari);
        using var laptop = await SignedInClientAsync(WindowsEdge);
        var phoneId = await DeviceIdAsync(laptop, current: false);

        var answer = await laptop.DeleteAsync($"{DevicesPath}/{phoneId}");

        answer.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        answer.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        (await phone.GetAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StateAsync(phone)).ShouldBe(SignedOut);
        (await StateAsync(laptop)).ShouldBe(SignedIn);
        (await laptop.DeleteAsync($"{DevicesPath}/{phoneId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Signing_out_this_device_from_the_list_deletes_its_cookie()
    {
        using var laptop = await SignedInClientAsync(WindowsEdge);
        var ownId = await DeviceIdAsync(laptop, current: true);

        var answer = await laptop.DeleteAsync($"{DevicesPath}/{ownId}");

        answer.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        answer.Headers.GetValues(SetCookieHeader).ShouldContain(value => value.StartsWith(CookieName + "=;", StringComparison.Ordinal));
        (await StateAsync(laptop)).ShouldBe(SignedOut);
    }

    [Test]
    public async Task Signing_out_everywhere_ends_every_session_this_one_included()
    {
        using var phone = await SignedInClientAsync(IPhoneSafari);
        using var laptop = await SignedInClientAsync(WindowsEdge);

        (await laptop.DeleteAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StateAsync(phone)).ShouldBe(SignedOut);
        (await StateAsync(laptop)).ShouldBe(SignedOut);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerSessions.CountAsync(session => session.RevokedUtc == null)).ShouldBe(0);
    }

    [Test]
    public async Task A_session_ends_after_forty_eight_hours_without_a_request()
    {
        using var client = await SignedInClientAsync(WindowsEdge);
        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours) - TimeSpan.FromSeconds(1));
        (await StateAsync(client)).ShouldBe(SignedIn);

        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours));

        (await StateAsync(client)).ShouldBe(SignedOut);
    }

    [Test]
    public async Task Use_slides_the_idle_end_but_writes_the_last_use_at_most_once_a_minute()
    {
        using var client = await SignedInClientAsync(WindowsEdge);
        var created = (await StoredSessionAsync()).LastSeenUtc;

        _time.Advance(TimeSpan.FromSeconds(OwnerSessionDefaults.TouchIntervalSeconds - 1));
        await StateAsync(client);
        (await StoredSessionAsync()).LastSeenUtc.ShouldBe(created);

        _time.Advance(TimeSpan.FromSeconds(2));
        await StateAsync(client);
        var touched = await StoredSessionAsync();
        touched.LastSeenUtc.ShouldBe(_time.GetUtcNow().UtcDateTime);
        touched.IdleExpiresUtc.ShouldBe(_time.GetUtcNow().UtcDateTime.AddHours(OwnerSessionDefaults.IdleHours));

        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours) - TimeSpan.FromMinutes(1));
        (await StateAsync(client)).ShouldBe(SignedIn);
    }

    [Test]
    public async Task A_session_ends_seven_days_after_the_sign_in_even_when_it_is_used_every_hour()
    {
        using var client = await SignedInClientAsync(WindowsEdge);
        var end = Start.AddDays(OwnerSessionDefaults.AbsoluteDays);
        while (_time.GetUtcNow() < end - TimeSpan.FromMinutes(MinutesWithinIdleTime))
        {
            _time.Advance(TimeSpan.FromMinutes(MinutesWithinIdleTime));
            (await StateAsync(client)).ShouldBe(SignedIn);
        }

        _time.Advance(end - _time.GetUtcNow());

        (await StateAsync(client)).ShouldBe(SignedOut);
    }

    [Test]
    public async Task The_eleventh_sign_in_ends_the_session_that_was_unused_the_longest()
    {
        var clients = new List<HttpClient>();
        try
        {
            for (var index = 0; index < OwnerSessionDefaults.MaxActive; index++)
            {
                clients.Add(await SignedInClientAsync(WindowsEdge));
                _time.Advance(TimeSpan.FromMinutes(1));
            }

            clients.Add(await SignedInClientAsync(IPhoneSafari));

            (await StateAsync(clients[0])).ShouldBe(SignedOut);
            foreach (var client in clients.Skip(1))
            {
                (await StateAsync(client)).ShouldBe(SignedIn);
            }

            JsonDocument.Parse(await clients[^1].GetStringAsync(DevicesPath)).RootElement.GetArrayLength().ShouldBe(OwnerSessionDefaults.MaxActive);
        }
        finally
        {
            clients.ForEach(client => client.Dispose());
        }
    }

    [Test]
    public async Task A_cookie_of_the_time_before_server_side_sessions_is_refused_once_and_deleted()
    {
        using (await SignedInClientAsync(WindowsEdge))
        {
        }

        var oldCookie = ProtectOldStampCookie();
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, StatePath);
        request.Headers.Add(CookieHeader, $"{CookieName}={oldCookie}");

        var response = await client.SendAsync(request);

        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("state").GetString().ShouldBe(SignedOut);
        response.Headers.GetValues(SetCookieHeader).ShouldContain(value => value.StartsWith(CookieName + "=;", StringComparison.Ordinal));
    }

    [Test]
    public async Task Signing_in_again_with_a_valid_cookie_ends_its_session_and_takes_no_second_slot()
    {
        using var client = await SignedInClientAsync(WindowsEdge);
        var firstId = await DeviceIdAsync(client, current: true);

        (await client.PostAsJsonAsync(LoginPath, new { password = DistillApiFactory.TestOwnerPassword })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        var active = await context.OwnerSessions.Where(session => session.RevokedUtc == null).ToListAsync();
        active.Count.ShouldBe(1);
        active[0].Id.ShouldNotBe(firstId);
        (await context.OwnerSessions.SingleAsync(session => session.Id == firstId)).RevokedUtc.ShouldNotBeNull();
        (await StateAsync(client)).ShouldBe(SignedIn);
    }

    [Test]
    public async Task A_sign_in_with_an_old_cookie_works_and_the_last_session_cookie_of_the_answer_is_the_new_valid_one()
    {
        using (await SignedInClientAsync(WindowsEdge))
        {
        }

        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath)
        {
            Content = JsonContent.Create(new { password = DistillApiFactory.TestOwnerPassword }),
        };
        request.Headers.Add(CookieHeader, $"{CookieName}={ProtectOldStampCookie()}");
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var last = response.Headers.GetValues(SetCookieHeader).Last(value => value.StartsWith(CookieName + "=", StringComparison.Ordinal));
        var value = last.Split(';')[0][(CookieName.Length + 1)..];
        value.ShouldNotBeEmpty();
        using var check = new HttpRequestMessage(HttpMethod.Get, StatePath);
        check.Headers.Add(CookieHeader, $"{CookieName}={value}");
        JsonDocument.Parse(await (await client.SendAsync(check)).Content.ReadAsStringAsync()).RootElement
            .GetProperty("state").GetString().ShouldBe(SignedIn);
    }

    private string ProtectOldStampCookie()
    {
        var options = _factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, SessionCookie.OwnerName), new Claim(OldStampClaimType, OldStampValue)],
            CookieAuthenticationDefaults.AuthenticationScheme));
        var properties = new AuthenticationProperties
        {
            IsPersistent = true,
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(1),
        };
        return options.TicketDataFormat.Protect(new AuthenticationTicket(principal, properties, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private async Task<HttpClient> SignedInClientAsync(string userAgent)
    {
        var client = _factory.CreateGuardedClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        await DistillApiFactory.SignInAsync(client);
        return client;
    }

    private static async Task<Guid> DeviceIdAsync(HttpClient client, bool current) =>
        JsonDocument.Parse(await client.GetStringAsync(DevicesPath)).RootElement.EnumerateArray()
            .Single(device => device.GetProperty("current").GetBoolean() == current)
            .GetProperty("id").GetGuid();

    private static async Task<string?> StateAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync(StatePath)).RootElement.GetProperty("state").GetString();

    private static async Task<List<string>> StoredHashesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerSessions.Select(session => session.TokenHash).ToListAsync();
    }

    private static async Task<Klacks.Distill.Api.Domain.Models.OwnerSession> StoredSessionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerSessions.AsNoTracking().SingleAsync();
    }
}
