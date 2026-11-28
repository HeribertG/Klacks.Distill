// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The session keeper writes a rotated Telegram session only when the bytes changed, protected together with the api_hash, conditional
/// on the secret the caller started from, never above the length limit, hands the stored secret back without changing the account it
/// was handed, and logs no bytes.
/// </summary>
[TestFixture]
public class TelegramSessionKeeperTests
{
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string StartingSecret = "starting-protected-secret";
    private static readonly byte[] UsedSession = [1, 2, 3];
    private static readonly byte[] RotatedSession = [211, 212, 213, 214, 215, 216];

    private InMemorySourceAccountRepository _accounts = null!;
    private LogCapture _logs = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public async Task SetUp()
    {
        _accounts = new InMemorySourceAccountRepository(conditionalWrites: true);
        _logs = new LogCapture();
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, ProtectedSecret = StartingSecret,
            ExternalUserId = "1000", TelegramApiId = 12345, ProcessingMode = SourceProcessingMode.NotifyOnly,
        };
        await _accounts.AddAsync(_account, CancellationToken.None);
    }

    [Test]
    public async Task A_changed_session_is_stored_protected_with_the_api_hash_and_handed_back_without_changing_the_account()
    {
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

        var handedBack = await Keeper(protector).SaveAsync(_account, Used(), RotatedSession);

        var stored = _accounts.Read(_account.Id).ProtectedSecret;
        stored.ShouldNotContain(ApiHash);
        stored.ShouldNotContain(Convert.ToBase64String(RotatedSession));
        TelegramStoredSecret.TryParse(protector.Unprotect(stored), out var secret).ShouldBeTrue();
        secret!.Session.ShouldBe(RotatedSession);
        secret.ApiHash.ShouldBe(ApiHash);
        handedBack.ShouldBe(stored);
        _account.ProtectedSecret.ShouldBe(StartingSecret);
        _accounts.Calls.ShouldBe(["SaveRotatedSecret:True"]);
    }

    [Test]
    public async Task A_rotated_session_keeps_the_authorization_id_of_the_session_it_rotates()
    {
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var authorization = Guid.NewGuid();

        (await Keeper(protector).SaveAsync(_account, TelegramStoredSecret.From(ApiHash, UsedSession, authorization), RotatedSession))
            .ShouldNotBeNull();

        TelegramStoredSecret.TryParse(protector.Unprotect(_accounts.Read(_account.Id).ProtectedSecret), out var secret).ShouldBeTrue();
        secret!.AuthorizationId.ShouldBe(authorization);
        secret.Session.ShouldBe(RotatedSession);
    }

    [Test]
    public async Task No_session_an_empty_one_or_the_unchanged_one_is_not_written_or_even_protected()
    {
        var protector = Substitute.For<ISecretProtector>();
        var keeper = Keeper(protector);

        (await keeper.SaveAsync(_account, Used(), null)).ShouldBeNull();
        (await keeper.SaveAsync(_account, Used(), [])).ShouldBeNull();
        (await keeper.SaveAsync(_account, Used(), UsedSession.ToArray())).ShouldBeNull();

        _accounts.Calls.ShouldBeEmpty();
        protector.DidNotReceiveWithAnyArgs().Protect(default!);
    }

    [Test]
    public async Task A_secret_changed_meanwhile_is_not_overwritten()
    {
        var protector = Substitute.For<ISecretProtector>();
        protector.Protect(Arg.Any<string>()).Returns("rotated-protected");
        await _accounts.SaveRotatedSecretAsync(_account.Id, StartingSecret, "renewed-protected", CancellationToken.None);
        _accounts.Calls.Clear();

        (await Keeper(protector).SaveAsync(_account, Used(), RotatedSession)).ShouldBeNull();

        _accounts.Read(_account.Id).ProtectedSecret.ShouldBe("renewed-protected");
        _account.ProtectedSecret.ShouldBe(StartingSecret);
        _accounts.Calls.ShouldBe(["SaveRotatedSecret:False"]);
    }

    [Test]
    public async Task A_protected_value_at_the_limit_is_stored_and_one_over_it_is_refused_without_a_write()
    {
        var protector = Substitute.For<ISecretProtector>();
        protector.Protect(Arg.Any<string>()).Returns(
            new string('p', FieldLimits.MaxProtectedSecretLength + 1), new string('q', FieldLimits.MaxProtectedSecretLength));
        var keeper = Keeper(protector);

        (await keeper.SaveAsync(_account, Used(), RotatedSession)).ShouldBeNull();
        _accounts.Calls.ShouldBeEmpty();
        _accounts.Read(_account.Id).ProtectedSecret.ShouldBe(StartingSecret);

        (await keeper.SaveAsync(_account, Used(), RotatedSession)).ShouldNotBeNull();
        _accounts.Read(_account.Id).ProtectedSecret.Length.ShouldBe(FieldLimits.MaxProtectedSecretLength);
        _logs.ErrorCount.ShouldBe(1);
    }

    [Test]
    public async Task No_log_line_carries_session_bytes_or_the_api_hash()
    {
        var protector = Substitute.For<ISecretProtector>();
        protector.Protect(Arg.Any<string>()).Returns(new string('p', FieldLimits.MaxProtectedSecretLength + 1), "rotated-protected");
        var keeper = Keeper(protector);
        await keeper.SaveAsync(_account, Used(), RotatedSession);
        await _accounts.SaveRotatedSecretAsync(_account.Id, StartingSecret, "renewed-protected", CancellationToken.None);
        await keeper.SaveAsync(_account, Used(), RotatedSession);

        _logs.Entries.Count.ShouldBe(2);
        _logs.AllText.ShouldAllBe(text => !text.Contains(ApiHash)
            && !text.Contains(Convert.ToBase64String(RotatedSession))
            && !text.Contains(Convert.ToBase64String(UsedSession))
            && !text.Contains("rotated-protected"));
    }

    private static TelegramStoredSecret Used() => TelegramStoredSecret.From(ApiHash, UsedSession);

    private TelegramSessionKeeper Keeper(ISecretProtector protector) =>
        new(_accounts, protector, new CapturingLogger<TelegramSessionKeeper>(_logs));
}
