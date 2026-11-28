// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;
using TL;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Runs the connection test (a Telegram error with its own text, then a success whose user carries the full phone number, then a lost
/// session) and the removal of a Telegram account (a log-out that fails with its own text) through the real wrapper over a scripted
/// client, and scans every response (headers, content headers and body), every log line with its exception text and every exception message for the
/// api_hash, the session bytes, the phone number and Telegram's error texts.
/// </summary>
[TestFixture]
public class TelegramAccountLeakApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string ApiHash = "c0ffee00c0ffee00c0ffee00c0ffee00";
    private const string PhoneDigits = "41795550187";
    private const string TestErrorMarker = "TELEGRAM_TEST_ERROR_MARKER_4b2c";
    private const string LogOutErrorMarker = "TELEGRAM_LOGOUT_ERROR_MARKER_8d1e";
    private const string LostSessionError = "AUTH_KEY_UNREGISTERED";
    private const int BadRequest = 400;
    private const int Unauthorized = 401;
    private const int NoNumber = -1;
    private static readonly byte[] Session = [231, 232, 233, 234, 235, 236, 237, 238];
    private static readonly string?[] TraceCategories = [null, "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Klacks"];

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown() => await TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task No_secret_or_telegram_error_text_leaves_the_connection_test_or_the_removal()
    {
        var script = new TelegramScript()
            .Fail<TL.Methods.Users_GetUsers>(new RpcException(BadRequest, TestErrorMarker, NoNumber))
            .Answer<TL.Methods.Users_GetUsers>(_ => new UserBase[]
            {
                new User { id = FakeTelegram.SelfUserId, first_name = "Owner", phone = PhoneDigits },
            })
            .Fail<TL.Methods.Users_GetUsers>(new RpcException(Unauthorized, LostSessionError, NoNumber))
            .Fail<TL.Methods.Auth_LogOut>(new RpcException(BadRequest, LogOutErrorMarker, NoNumber));
        ScriptedTelegramConnectionFactory? connections = null;
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(provider =>
                connections = new ScriptedTelegramConnectionFactory(script, provider.GetRequiredService<ILogger<WTelegramConnection>>()));
            services.AddLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Trace);
                foreach (var category in TraceCategories)
                {
                    logging.AddFilter(category, LogLevel.Trace);
                }
            });
        });
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedAsync(factory);
        var responses = new List<string>();

        var unreachable = await Collect(await client.PostAsync($"{AccountsPath}/{accountId}/test", null));
        var connected = await Collect(await client.PostAsync($"{AccountsPath}/{accountId}/test", null));
        var lost = await Collect(await client.PostAsync($"{AccountsPath}/{accountId}/test", null));
        var removed = await Collect(await client.DeleteAsync($"{AccountsPath}/{accountId}"));
        responses.AddRange([unreachable, connected, lost, removed]);

        unreachable.ShouldContain("\"kind\":\"TelegramUnreachable\"");
        connected.ShouldContain("\"kind\":\"Connected\"");
        lost.ShouldContain("\"kind\":\"SignInRequired\"");
        removed.ShouldContain("X-Distill-Remote-Logout: failed");
        script.Sent.OfType<TL.Methods.Users_GetUsers>().Count().ShouldBe(3);
        script.Sent.ShouldNotContain(request => request is TL.Methods.Auth_LogOut);
        connections!.Requests.Select(request => request.Purpose)
            .ShouldBe([TelegramConnectionPurpose.Test, TelegramConnectionPurpose.Test, TelegramConnectionPurpose.Test]);

        var secrets = new[]
        {
            ("Telegram api_hash", ApiHash), ("Telegram session", Convert.ToBase64String(Session)),
            ("Telegram session without padding", Convert.ToBase64String(Session).TrimEnd('=')),
            ("Telegram phone digits", PhoneDigits), ("Telegram error text of the test", TestErrorMarker),
            ("Telegram error text of the log-out", LogOutErrorMarker), ("Telegram lost-session error text", LostSessionError),
        };
        var exceptionMessages = factory.Logs.Exceptions;
        SecretLeakScan.FindLeak(secrets, [], [.. responses, .. exceptionMessages], factory.Logs.Entries).ShouldBeNull();
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_log_out_that_fails_with_its_own_text_is_reported_as_failed_without_the_text()
    {
        var script = new TelegramScript().Fail<TL.Methods.Auth_LogOut>(new RpcException(BadRequest, LogOutErrorMarker, NoNumber));
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(provider =>
                new ScriptedTelegramConnectionFactory(script, provider.GetRequiredService<ILogger<WTelegramConnection>>()));
        });
        using var client = await factory.CreateSignedInClientAsync();
        var accountId = await SeedAsync(factory);

        var removed = await Collect(await client.DeleteAsync($"{AccountsPath}/{accountId}"));

        removed.ShouldContain("X-Distill-Remote-Logout: failed");
        script.Sent.Single().ShouldBeOfType<TL.Methods.Auth_LogOut>();
        SecretLeakScan.FindLeak(
                [("Telegram error text of the log-out", LogOutErrorMarker), ("Telegram api_hash", ApiHash)], [], [removed], factory.Logs.Entries)
            .ShouldBeNull();
    }

    private static async Task<Guid> SeedAsync(DistillApiFactory factory)
    {
        var protector = factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            Host = string.Empty, UseSsl = true, UserName = "Owner (…87)", Folder = string.Empty, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true,
            ProtectedSecret = protector.Protect(TelegramStoredSecret.From(ApiHash, Session).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345,
            CreatedUtc = DateTime.UtcNow,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private static async Task<string> Collect(HttpResponseMessage response) =>
        string.Join("\n", response.Headers.Concat(response.Content.Headers).Select(header => $"{header.Key}: {string.Join(",", header.Value)}"))
        + "\n" + await response.Content.ReadAsStringAsync();
}
