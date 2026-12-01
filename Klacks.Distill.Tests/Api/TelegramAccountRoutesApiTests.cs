// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The shared account routes for a Telegram account: delete ends Distill's own session first and says so in a header (also when that
/// fails or no session can be read, and the rows are removed in every case), a mail or Slack delete carries no such header, the
/// password route and Distill mode are refused with 409 and change nothing, NotifyOnly with the preview and bot switches is accepted,
/// and the connection test reads the own user only and maps a lost session and a flood wait.
/// </summary>
[TestFixture]
public class TelegramAccountRoutesApiTests
{
    private const string HeaderName = "X-Distill-Remote-Logout";
    private const string AccountsPath = "/api/source-accounts";
    private const string PreviousError = "previous-error";

    private FakeTelegram _world = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _world = new FakeTelegram();
    }

    [TearDown]
    public async Task TearDown() => await TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task Deleting_a_telegram_account_ends_its_session_and_says_done()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);

        var response = await client.DeleteAsync($"{AccountsPath}/{accountId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.GetValues(HeaderName).Single().ShouldBe("done");
        _world.LogOuts.ShouldBe(1);
        _world.Requests.Single().Purpose.ShouldBe(TelegramConnectionPurpose.Removal);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_failed_log_out_still_deletes_and_says_failed()
    {
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);

        var response = await client.DeleteAsync($"{AccountsPath}/{accountId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.GetValues(HeaderName).Single().ShouldBe("failed");
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_telegram_account_without_a_usable_session_is_deleted_with_failed_and_no_telegram_call()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var flagged = await SeedTelegramAsync(factory, account => account.NeedsSignIn = true);

        var response = await client.DeleteAsync($"{AccountsPath}/{flagged}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.GetValues(HeaderName).Single().ShouldBe("failed");
        _world.Requests.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Deleting_a_mail_or_slack_account_or_an_unknown_id_sends_no_remote_logout_header()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var mail = await SeedAsync(new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Mail", Host = "imap.test",
            Port = 993, UseSsl = true, UserName = "someone@example.test", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true,
            ProcessingMode = SourceProcessingMode.Distill, CreatedUtc = DateTime.UtcNow,
        });
        var slack = await SeedAsync(new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = "x", Folder = string.Empty, IsEnabled = true,
            ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01", CreatedUtc = DateTime.UtcNow,
        });

        foreach (var id in new[] { mail, slack })
        {
            var response = await client.DeleteAsync($"{AccountsPath}/{id}");
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            response.Headers.Contains(HeaderName).ShouldBeFalse();
        }

        var unknown = await client.DeleteAsync($"{AccountsPath}/{Guid.NewGuid()}");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.Headers.Contains(HeaderName).ShouldBeFalse();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_password_route_is_refused_and_changes_nothing()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);
        var before = await StoredAsync();

        (await client.PutAsJsonAsync($"{AccountsPath}/{accountId}/password", new { password = "x" })).StatusCode
            .ShouldBe(HttpStatusCode.Conflict);

        var after = await StoredAsync();
        after.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        after.NotifyPreviewEnabled.ShouldBe(before.NotifyPreviewEnabled);
        after.IncludeBotMessages.ShouldBe(before.IncludeBotMessages);
        after.ProtectedSecret.ShouldBe(before.ProtectedSecret);
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Distill_mode_is_the_users_own_switch_and_can_be_switched_off_again()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);
        (await StoredAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);

        (await client.PutAsJsonAsync(
                $"{AccountsPath}/{accountId}/processing-mode", new { mode = "Distill", notifyPreviewEnabled = false, includeBotMessages = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StoredAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);

        (await client.PutAsJsonAsync(
                $"{AccountsPath}/{accountId}/processing-mode", new { mode = "NotifyOnly", notifyPreviewEnabled = true, includeBotMessages = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StoredAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Notify_only_with_the_preview_and_bot_switches_is_accepted()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);

        (await client.PutAsJsonAsync(
                $"{AccountsPath}/{accountId}/processing-mode", new { mode = "NotifyOnly", notifyPreviewEnabled = false, includeBotMessages = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var stored = await StoredAsync();
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
        stored.IncludeBotMessages.ShouldBeFalse();
    }

    [Test]
    public async Task The_connection_test_reads_the_own_user_only_and_leaves_the_last_error()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);

        var response = await client.PostAsync($"{AccountsPath}/{accountId}/test", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("\"kind\":\"Connected\"");
        body.ShouldContain("\"messageCount\":null");
        _world.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.GetSelf]);
        _world.Requests.Single().Purpose.ShouldBe(TelegramConnectionPurpose.Test);
        (await StoredAsync()).LastError.ShouldBe(PreviousError);
    }

    [Test]
    public async Task A_lost_session_in_the_connection_test_answers_sign_in_required_and_flags_the_account()
    {
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(TelegramErrorKind.SignInRequired));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);

        var response = await client.PostAsync($"{AccountsPath}/{accountId}/test", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("\"kind\":\"SignInRequired\"");
        var stored = await StoredAsync();
        stored.NeedsSignIn.ShouldBeTrue();
        stored.LastError.ShouldBe(PreviousError);
    }

    [TestCase(TelegramErrorKind.FloodWait, "TelegramFloodWait")]
    [TestCase(TelegramErrorKind.Unreachable, "TelegramUnreachable")]
    public async Task A_flood_wait_or_an_unreachable_telegram_has_its_own_kind_and_flags_nothing(TelegramErrorKind error, string kind)
    {
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(error, 30));
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedTelegramAsync(factory);

        var response = await client.PostAsync($"{AccountsPath}/{accountId}/test", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain($"\"kind\":\"{kind}\"");
        (await StoredAsync()).NeedsSignIn.ShouldBeFalse();
    }

    private static async Task<SourceAccount> StoredAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return await check.SourceAccounts.AsNoTracking().SingleAsync();
    }

    private static async Task<Guid> SeedTelegramAsync(DistillApiFactory factory, Action<SourceAccount>? change = null)
    {
        var protector = factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            Host = string.Empty, UseSsl = true, UserName = "Owner (…42)", Folder = string.Empty, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true, IncludeBotMessages = true,
            ProtectedSecret = protector.Protect(TelegramStoredSecret.From("0123456789abcdef0123456789abcdef", [1, 2]).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345,
            LastError = PreviousError, CreatedUtc = DateTime.UtcNow,
        };
        change?.Invoke(account);
        return await SeedAsync(account);
    }

    private static async Task<Guid> SeedAsync(SourceAccount account)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private DistillApiFactory CreateFactory() =>
        new(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(new FakeTelegramConnectionFactory(_world));
        });
}
