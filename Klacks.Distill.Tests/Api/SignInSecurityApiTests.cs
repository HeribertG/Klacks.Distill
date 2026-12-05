// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The persistent brake and the sign-in log on the real application: a lock outlives a restart, a flood against a locked way writes
/// nothing, every session step writes its row in the closed vocabulary with the address of the request and no secret anywhere, the log
/// route needs the session and pages, and the address counted is the one of the trusted proxy's forwarded header only (two clients
/// behind the proxy count apart, also behind the unix domain socket on real Kestrel, where a loopback caller keeps its own address; a caller outside the proxy network cannot change
/// its address with the header).
/// </summary>
[TestFixture]
public class SignInSecurityApiTests
{
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string LogoutPath = "/api/session/logout";
    private const string PasswordPath = "/api/session/password";
    private const string DevicesPath = "/api/session/devices";
    private const string EventsPath = "/api/session/events";
    private const string Password = "sign-in-security-password-6d1f";
    private const string WrongPassword = "sign-in-security-wrong-pass-9e2a";
    private const string NewPassword = "sign-in-security-new-password-3c7b";
    private const string CookieName = "distill_session";
    private const string SetCookieHeader = "Set-Cookie";
    private const string ForwardedForHeader = "X-Forwarded-For";
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string ClientA = "203.0.113.10";
    private const string ClientB = "203.0.113.20";
    private const string ClientC = "203.0.113.30";
    private const string Loopback = "127.0.0.1";
    private const string UnixHost = "unix:";
    private const int Flood = 20;
    private const string TestTotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string WrongCode = "000000";
    private const string Unreadable = "not-protected-yet";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly IPAddress PeerAddress = IPAddress.Parse("198.51.100.44");
    private static readonly IPAddress ProxyAddress = IPAddress.Parse("172.30.0.5");

    private string _folder = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-sign-in-security-{Guid.NewGuid():N}");
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task A_lock_outlives_a_restart_of_the_application()
    {
        using (var first = LocalFactory(new AdjustableTimeProvider(Start)))
        {
            using var client = first.CreateGuardedClient();
            (await PostAsync(client, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            using var other = first.CreateGuardedClient();
            for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
            {
                (await PostAsync(other, LoginPath, new { password = WrongPassword })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            }
        }

        using var restarted = LocalFactory(new AdjustableTimeProvider(Start.AddMinutes(1)));
        using var again = restarted.CreateGuardedClient();
        var refused = await PostAsync(again, LoginPath, new { password = Password });

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes - 1));
    }

    [Test]
    public async Task A_flood_against_a_locked_way_writes_no_log_row_and_changes_no_counter()
    {
        using var factory = LocalFactory(new AdjustableTimeProvider(Start));
        using var owner = factory.CreateGuardedClient();
        await PostAsync(owner, SetupPath, new { password = Password });
        using var attacker = factory.CreateGuardedClient();
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            await PostAsync(attacker, LoginPath, new { password = WrongPassword });
        }

        var before = await DumpAsync();
        for (var attempt = 0; attempt < Flood; attempt++)
        {
            (await PostAsync(attacker, LoginPath, new { password = WrongPassword })).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        }

        (await DumpAsync()).ShouldBe(before);
    }

    [Test]
    public async Task Every_session_step_writes_its_row_with_the_address_of_the_request_and_nothing_secret_leaks()
    {
        var time = new AdjustableTimeProvider(Start);
        using var factory = LocalFactory(time);
        var cookies = new List<string>();
        using var first = factory.CreateGuardedClient();
        cookies.Add(CookieOf(await StepAsync(time, first, SetupPath, new { password = Password })));
        using var second = factory.CreateGuardedClient();
        await StepAsync(time, second, LoginPath, new { password = WrongPassword });
        cookies.Add(CookieOf(await StepAsync(time, second, LoginPath, new { password = Password })));
        await StepAsync(time, first, PasswordPath, new { currentPassword = WrongPassword, newPassword = NewPassword });
        await StepAsync(time, first, PasswordPath, new { currentPassword = Password, newPassword = NewPassword });
        using var third = factory.CreateGuardedClient();
        cookies.Add(CookieOf(await StepAsync(time, third, LoginPath, new { password = NewPassword })));
        var thirdId = JsonDocument.Parse(await first.GetStringAsync(DevicesPath)).RootElement.EnumerateArray()
            .Single(device => !device.GetProperty("current").GetBoolean()).GetProperty("id").GetString();
        time.Advance(TimeSpan.FromSeconds(1));
        (await first.DeleteAsync($"{DevicesPath}/{thirdId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        time.Advance(TimeSpan.FromSeconds(1));
        (await first.DeleteAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var fourth = factory.CreateGuardedClient();
        cookies.Add(CookieOf(await StepAsync(time, fourth, LoginPath, new { password = NewPassword })));
        await StepAsync(time, fourth, LogoutPath, null);
        using var fifth = factory.CreateGuardedClient();
        cookies.Add(CookieOf(await StepAsync(time, fifth, LoginPath, new { password = NewPassword })));

        var body = await fifth.GetStringAsync($"{EventsPath}?pageSize={ListPaging.MaxPageSize}");

        var page = JsonDocument.Parse(body).RootElement;
        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.Select(item => (item.GetProperty("kind").GetString(), item.GetProperty("outcome").GetString())).ShouldBe(
        [
            ("SignIn", "Succeeded"),
            ("SignOut", "Succeeded"),
            ("SignIn", "Succeeded"),
            ("SignOutEverywhere", "Succeeded"),
            ("DeviceSignOut", "Succeeded"),
            ("SignIn", "Succeeded"),
            ("PasswordChange", "Succeeded"),
            ("PasswordChange", "Failed"),
            ("SignIn", "Succeeded"),
            ("SignIn", "Failed"),
            ("Setup", "Succeeded"),
        ]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(items.Count);
        items.ShouldAllBe(item => item.GetProperty("ip").GetString() == PeerAddress.ToString());
        items.Select(item => item.GetProperty("currentSession").GetBoolean()).ShouldBe([true, .. Enumerable.Repeat(false, items.Count - 1)]);
        items.Select(item => item.GetProperty("method").ValueKind == JsonValueKind.Null).ShouldBe(
            [false, true, false, true, true, false, false, false, false, false, false]);
        items.Any(item => item.TryGetProperty("sessionId", out _) || item.TryGetProperty("id", out _)).ShouldBeFalse();

        var secrets = new List<(string Kind, string Value)>
        {
            ("password", Password), ("wrong password", WrongPassword), ("new password", NewPassword),
        };
        secrets.AddRange(cookies.Select((cookie, index) => ($"cookie value #{index}", cookie)));
        secrets.AddRange((await SessionHashesAsync()).Select(hash => ("session hash", hash)));
        SecretLeakScan.FindLeak(secrets, [], [body, await DumpAsync()], factory.Logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task The_log_route_needs_the_session_and_answers_pages()
    {
        var time = new AdjustableTimeProvider(Start);
        using var factory = LocalFactory(time);
        using var anonymous = factory.CreateGuardedClient();
        (await anonymous.GetAsync(EventsPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var client = factory.CreateGuardedClient();
        await StepAsync(time, client, SetupPath, new { password = Password });
        using var other = factory.CreateGuardedClient();
        await StepAsync(time, other, LoginPath, new { password = WrongPassword });

        (await client.GetAsync($"{EventsPath}?pageSize={ListPaging.MaxPageSize + 1}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.GetAsync($"{EventsPath}?page=0")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var page = JsonDocument.Parse(await client.GetStringAsync($"{EventsPath}?page=2&pageSize=1")).RootElement;

        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.GetProperty("page").GetInt32().ShouldBe(2);
        page.GetProperty("pageSize").GetInt32().ShouldBe(1);
        page.GetProperty("items").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(SignInEventKind.Setup));
    }

    [Test]
    public async Task Behind_the_trusted_proxy_two_clients_count_apart_by_their_forwarded_address()
    {
        await CreateOwnerAsync();
        await GiveOwnerAuthenticatorAsync(Unreadable);
        using var factory = new DistillApiFactory(
            services => services.AddSingleton<IStartupFilter>(new PeerAddressStartupFilter(ProxyAddress)),
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));
        using var clientA = PublicClient(factory, ClientA);
        using var clientB = PublicClient(factory, ClientB);
        await GiveOwnerAuthenticatorAsync(factory.Services.GetRequiredService<ISecretProtector>().Protect(TestTotpSecret));
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            (await PostAsync(clientA, LoginPath, new { password = WrongPassword, totpCode = WrongCode })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        (await PostAsync(clientA, LoginPath, new { password = Password, totpCode = CurrentCode() })).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await PostAsync(clientB, LoginPath, new { password = Password, totpCode = CurrentCode() })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var rows = await EventsAsync();
        rows.Where(row => row.Outcome == SignInEventOutcome.Failed).ShouldAllBe(row => row.Ip == ClientA);
        rows.ShouldContain(row => row.Kind == SignInEventKind.AddressLocked && row.Ip == ClientA);
        rows.Single(row => row.Outcome == SignInEventOutcome.Succeeded).Ip.ShouldBe(ClientB);
    }

    [Test]
    public async Task Behind_the_unix_socket_only_a_connection_without_an_ip_address_sets_the_logged_and_counted_address_on_kestrel()
    {
        await CreateOwnerAsync();
        await GiveOwnerAuthenticatorAsync(Unreadable);
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        using var factory = DistillApiFactory.StartOnUnixSocket(
            socket, InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), null));
        using var client = UnixSocketHttp.Client(socket, PublicHost);
        factory.Services.GetRequiredService<DeploymentProxyTrust>().TrustsUnixSocket.ShouldBeTrue();

        (await PublicLoginAsync(client, WrongPassword, ClientA)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PublicLoginAsync(client, WrongPassword, ClientB)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var local = new HttpClient { BaseAddress = new Uri(factory.KestrelAddresses.First(address => !address.Contains(UnixHost, StringComparison.Ordinal))) };
        (await PublicLoginAsync(local, WrongPassword, ClientC)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var rows = await EventsAsync();
        rows.Select(row => row.Ip).ShouldBe([ClientA, ClientB, Loopback], ignoreOrder: true);
        await using var context = TestDatabase.CreateContext();
        var keys = await context.AuthThrottles.AsNoTracking().Select(row => row.Key).ToListAsync();
        keys.ShouldContain(AuthThrottleCounters.AddressKey(ClientA));
        keys.ShouldContain(AuthThrottleCounters.AddressKey(ClientB));
        keys.ShouldContain(AuthThrottleCounters.AddressKey(Loopback));
        keys.ShouldNotContain(AuthThrottleCounters.AddressKey(ClientC));
        keys.ShouldNotContain(AuthThrottleCounters.AddressKey(null));
    }

    [Test]
    public async Task A_caller_outside_the_proxy_network_cannot_escape_its_counter_with_a_forwarded_header_on_kestrel()
    {
        await CreateOwnerAsync();
        await GiveOwnerAuthenticatorAsync(Unreadable);
        using var factory = DistillApiFactory.StartOnKestrel(
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));
        using var client = new HttpClient { BaseAddress = new Uri(factory.KestrelAddresses.Single()) };

        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            (await PublicLoginAsync(client, WrongPassword, $"192.0.2.{attempt + 1}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var refused = await PublicLoginAsync(client, Password, "192.0.2.99");

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await EventsAsync()).ShouldAllBe(row => row.Ip == Loopback);
    }

    [Test]
    public void The_log_row_and_the_brake_row_hold_no_free_text_but_the_address_and_the_key()
    {
        StringProperties<SignInEvent>().ShouldBe([nameof(SignInEvent.Ip)]);
        StringProperties<AuthThrottleEntry>().ShouldBe([nameof(AuthThrottleEntry.Key)]);
    }

    private static string[] StringProperties<T>() =>
        typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.PropertyType == typeof(string))
            .Select(property => property.Name)
            .ToArray();

    private static DistillApiFactory LocalFactory(TimeProvider time) =>
        new(services =>
        {
            services.AddSingleton(time);
            services.AddSingleton<IStartupFilter>(new PeerAddressStartupFilter(PeerAddress));
        });

    private static async Task CreateOwnerAsync()
    {
        using var local = new DistillApiFactory();
        using var client = local.CreateGuardedClient();
        (await PostAsync(client, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await TestDatabase.ResetAsync();
    }

    /// <summary>Gives the owner an authenticator, so the internet mode starts; a placeholder secret refuses every code.</summary>
    private static async Task GiveOwnerAuthenticatorAsync(string protectedSecret)
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.ProtectedTotpSecret, protectedSecret)
            .SetProperty(owner => owner.TotpEnrolledUtc, DateTime.UtcNow)
            .SetProperty(owner => owner.TotpLastStep, (long?)null));
    }

    private static string CurrentCode()
    {
        Base32.TryDecode(TestTotpSecret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(DateTime.UtcNow));
    }

    private static HttpClient PublicClient(DistillApiFactory factory, string forwardedFor)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        client.DefaultRequestHeaders.Add(ForwardedForHeader, forwardedFor);
        return client;
    }

    private static async Task<HttpResponseMessage> PublicLoginAsync(HttpClient client, string password, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath) { Content = JsonContent.Create(new { password, totpCode = WrongCode }) };
        request.Headers.Host = PublicHost;
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        request.Headers.Add(ForwardedForHeader, forwardedFor);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> StepAsync(AdjustableTimeProvider time, HttpClient client, string path, object? body)
    {
        time.Advance(TimeSpan.FromSeconds(1));
        return await PostAsync(client, path, body);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object? body) =>
        client.PostAsync(path, body is null ? null : JsonContent.Create(body));

    private static string CookieOf(HttpResponseMessage response)
    {
        var header = response.Headers.GetValues(SetCookieHeader)
            .Last(value => value.StartsWith(CookieName + "=", StringComparison.Ordinal));
        return SetCookieHeaderValue.Parse(header).Value.ToString();
    }

    private static async Task<List<SignInEvent>> EventsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SignInEvents.AsNoTracking().OrderBy(row => row.OccurredUtc).ToListAsync();
    }

    private static async Task<string> DumpAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var events = await context.SignInEvents.AsNoTracking().OrderBy(row => row.Id).ToListAsync();
        var throttle = await context.AuthThrottles.AsNoTracking().OrderBy(row => row.Key).ToListAsync();
        return JsonSerializer.Serialize(new { events, throttle });
    }

    private static async Task<List<string>> SessionHashesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerSessions.AsNoTracking().Select(session => session.TokenHash).ToListAsync();
    }
}
