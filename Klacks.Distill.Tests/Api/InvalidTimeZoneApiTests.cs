// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Klacks.Distill.Tests.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class InvalidTimeZoneApiTests
{
    private const string UnknownTimeZone = "Nowhere/Invalid-Zone";
    private const string SettingsPath = "/api/settings";
    private const string SetupPath = "/api/session/setup";
    private const string PasswordPath = "/api/session/password";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string RunPath = "/api/pipeline/run";
    private const string MicrosoftSignInsPath = "/api/microsoft-sign-ins";
    private const string TelegramSignInsPath = "/api/telegram-sign-ins";
    private const string NewPassword = "another-owner-password-3b9c";

    private DistillApiFactory _factory = null!;
    private FakeTelegram _telegram = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _telegram = new FakeTelegram();
        _factory = new DistillApiFactory(services =>
        {
            services.Configure<DistillOptions>(options => options.TimeZoneId = UnknownTimeZone);
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(new FakeTelegramConnectionFactory(_telegram));
        });
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task Setup_is_a_server_error_and_creates_no_owner_when_the_configured_time_zone_does_not_exist()
    {
        using var client = _factory.CreateGuardedClient();

        var response = await client.PostAsJsonAsync(SetupPath, new { password = DistillApiFactory.TestOwnerPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Every_route_that_needs_the_clock_is_a_server_error_and_every_other_route_keeps_working()
    {
        await CreateOwnerWithAValidTimeZoneAsync();
        using var client = await _factory.CreateSignedInClientAsync();
        var account = new { displayName = "Mail", host = "imap.example.test", port = 993, useSsl = true, userName = "me@example.test", password = "secret" };
        var settings = new { noteLanguage = "de", dailyTokenBudget = 1 };
        var passwords = new { currentPassword = DistillApiFactory.TestOwnerPassword, newPassword = NewPassword };

        (await client.GetAsync(SettingsPath)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PutAsJsonAsync(SettingsPath, settings)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync("/api/assistant/welcome", new { language = "en" })).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync(SourceAccountsPath, account)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync(PasswordPath, passwords)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync("/api/llm/models/sync", null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync("/api/llm/providers/deepseek/models/sync", null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync("/api/llm/providers/discover", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var microsoft = new { displayName = "Outlook", mailboxAddress = "someone@outlook.com" };
        (await client.PostAsJsonAsync(MicrosoftSignInsPath, microsoft)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync($"{MicrosoftSignInsPath}/accounts/{Guid.NewGuid()}", null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync($"{MicrosoftSignInsPath}/accounts/{Guid.NewGuid()}/open-links", null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync($"{MicrosoftSignInsPath}/{Guid.NewGuid()}/complete", null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync("/api/slack-accounts", new { userToken = "xoxp-1111-2222-time-zone-test" })).StatusCode
            .ShouldBe(HttpStatusCode.InternalServerError);
        var telegram = new { apiId = "12345", apiHash = "0123456789abcdef0123456789abcdef", phoneNumber = "+41790000042" };
        (await client.PostAsJsonAsync(TelegramSignInsPath, telegram)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync($"{TelegramSignInsPath}/accounts/{Guid.NewGuid()}", new { phoneNumber = "+41790000042" }))
            .StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync($"{TelegramSignInsPath}/{Guid.NewGuid()}/code", new { code = "12345" }))
            .StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsJsonAsync($"{TelegramSignInsPath}/{Guid.NewGuid()}/password", new { password = "pw" }))
            .StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync($"{TelegramSignInsPath}/{Guid.NewGuid()}/code/resend", null))
            .StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await client.PostAsync($"{TelegramSignInsPath}/{Guid.NewGuid()}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _telegram.Requests.ShouldBeEmpty();
        _telegram.Calls.ShouldBeEmpty();

        (await client.PutAsJsonAsync($"/api/slack-accounts/{Guid.NewGuid()}/token", new { userToken = "xoxp-1111-2222-time-zone-test" }))
            .StatusCode.ShouldNotBe(HttpStatusCode.InternalServerError);
        (await client.GetAsync("/api/settings/polling")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PutAsJsonAsync("/api/settings/polling", new { autoPollingEnabled = true, pollIntervalMinutes = 30 }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"{SourceAccountsPath}/{Guid.NewGuid()}/processing-mode", new { mode = "NotifyOnly" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync($"{SourceAccountsPath}/{Guid.NewGuid()}/display-name", new { displayName = "Renamed" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync($"{SourceAccountsPath}/{Guid.NewGuid()}/icon", new { iconKey = "mail-at" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsync($"/api/notes/{Guid.NewGuid()}/done", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"/api/notes/{Guid.NewGuid()}/done")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsync($"/api/notes/{Guid.NewGuid()}/kept-open", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"/api/notes/{Guid.NewGuid()}/kept-open")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var counts = await client.GetFromJsonAsync<JsonElement>("/api/notes/counts");
        var listedAtUtc = counts.GetProperty("listedAtUtc").GetString();
        var digest = counts.GetProperty("openDigest").GetString();
        (await client.PostAsJsonAsync("/api/notes/done", new { filter = new { state = "Open" }, count = 1, listedAtUtc, digest }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        foreach (var path in new[] { "/api/session", "/api/notes", "/api/notes/counts", "/api/messages/bulk", "/api/messages/failed", SourceAccountsPath, "/api/pipeline/status", "/api/llm/models", "/api/llm/providers", "/api/llm/models/sync-log", "/api/slack/app-manifest" })
        {
            (await client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }
    }

    [Test]
    public async Task The_provider_discovery_with_a_web_search_needs_the_clock_and_is_a_server_error_while_the_plain_discovery_keeps_working()
    {
        await CreateOwnerWithAValidTimeZoneAsync();
        _factory.Dispose();
        _factory = new DistillApiFactory(services =>
        {
            services.Configure<DistillOptions>(options => options.TimeZoneId = UnknownTimeZone);
            services.RemoveAll<IProviderConnectivityProbe>();
            var probe = Substitute.For<IProviderConnectivityProbe>();
            probe.ProbeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ProviderConnectivity.Unknown);
            services.AddSingleton(probe);
        });
        using var client = await _factory.CreateSignedInClientAsync();

        (await client.PostAsync("/api/llm/providers/discover", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/llm/providers/discover", new { webSearch = false })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/llm/providers/discover", new { webSearch = true })).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
    }

    private static async Task CreateOwnerWithAValidTimeZoneAsync()
    {
        using var valid = new DistillApiFactory();
        using var client = await valid.CreateSignedInClientAsync();
    }
}
