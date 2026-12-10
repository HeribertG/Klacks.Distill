// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Changing server, port, encryption and user name of a password mailbox (owner finding F20, 2026-12-10): the new settings are tested
/// first and stored only when the test connected; the stored password is kept unless a new one is given; refusals try nothing.
/// </summary>
[TestFixture]
public class ChangeMailboxConnectionCommandHandlerTests
{
    private const string StoredPassword = "stored-mailbox-password";
    private const string NewPassword = "  new password with spaces  ";
    private const string OldHost = "imap.klacks-software.ch";
    private const string NewHost = "imap.mail.hostpoint.ch";
    private const string UserName = "me@klacks-software.ch";
    private const string NewUserName = "other@klacks-software.ch";
    private const string PreviousError = "ServerUnreachable";
    private const int NewPort = 143;
    private const int MessageCount = 12;
    private const long UidValidity = 7;
    private const long LastSeenUid = 42;

    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private InMemorySourceAccountRepository _repository = null!;
    private ISourceConnectionTester _tester = null!;
    private SignInHaltLedger _halts = null!;
    private ChangeMailboxConnectionCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _tester = Substitute.For<ISourceConnectionTester>();
        _tester.TestAsync(default!, default!, default).ReturnsForAnyArgs(SourceConnectionTestResult.Connected(MessageCount));
        _halts = new SignInHaltLedger();
        var credentials = Substitute.For<IMailboxCredentialResolver>();
        credentials.ResolveAsync(default!, default).ReturnsForAnyArgs(call =>
            MailboxCredentialResolution.Resolved(MailboxCredential.Password(_protector.Unprotect(call.Arg<SourceAccount>().ProtectedSecret))));
        _handler = new ChangeMailboxConnectionCommandHandler(_repository, _protector, credentials, _tester, _halts, new MailboxCreationLock());
    }

    [Test]
    public async Task A_connected_test_on_the_stored_server_keeps_the_password_clears_the_last_error_and_starts_the_new_user_fresh()
    {
        var account = await AddAsync(SourceAuthKind.Password);

        var outcome = await _handler.Handle(
            new ChangeMailboxConnectionCommand(account.Id, Input(null, $" {OldHost.ToUpperInvariant()}. ", NewUserName)), CancellationToken.None);

        outcome.Result.ShouldBe(ChangeMailboxConnectionResult.Tested);
        outcome.Change!.Saved.ShouldBeTrue();
        outcome.Change.Test.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        var after = _repository.Read(account.Id);
        after.Port.ShouldBe(NewPort);
        after.UseSsl.ShouldBeFalse();
        after.UserName.ShouldBe(NewUserName);
        after.ProtectedSecret.ShouldBe(account.ProtectedSecret);
        after.LastError.ShouldBeNull();
        after.UidValidity.ShouldBeNull();
        after.LastSeenUid.ShouldBeNull();
        await _tester.Received(1).TestAsync(
            Arg.Is<SourceAccount>(tested => tested.Port == NewPort && !tested.UseSsl && tested.UserName == NewUserName),
            Arg.Is<MailboxCredential>(credential => credential.Secret == StoredPassword && !credential.IsAccessToken),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_changed_server_without_a_new_password_is_refused_so_the_stored_password_never_goes_to_a_typed_server()
    {
        var account = await AddAsync(SourceAuthKind.Password);

        var outcome = await _handler.Handle(Command(account.Id, password: "   "), CancellationToken.None);

        outcome.Result.ShouldBe(ChangeMailboxConnectionResult.PasswordRequired);
        outcome.Change.ShouldBeNull();
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        _repository.Read(account.Id).Host.ShouldBe(OldHost);
    }

    [Test]
    public async Task A_changed_server_with_a_new_password_is_stored_and_starts_the_mailbox_fresh()
    {
        var account = await AddAsync(SourceAuthKind.Password);

        var outcome = await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);

        outcome.Change!.Saved.ShouldBeTrue();
        var after = _repository.Read(account.Id);
        after.Host.ShouldBe(NewHost);
        after.UidValidity.ShouldBeNull();
        after.LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task A_password_changed_during_the_test_with_the_stored_one_stores_nothing()
    {
        var account = await AddAsync(SourceAuthKind.Password);
        var changedSecret = _protector.Protect(NewPassword);
        _tester.TestAsync(default!, default!, default).ReturnsForAnyArgs(async _ =>
        {
            await _repository.SavePasswordSecretAsync(account.Id, changedSecret, CancellationToken.None);
            return SourceConnectionTestResult.Connected(MessageCount);
        });

        var outcome = await _handler.Handle(
            new ChangeMailboxConnectionCommand(account.Id, Input(null, OldHost, NewUserName)), CancellationToken.None);

        outcome.Change!.Saved.ShouldBeFalse();
        var after = _repository.Read(account.Id);
        after.UserName.ShouldBe(UserName);
        after.ProtectedSecret.ShouldBe(changedSecret);
    }

    [Test]
    public async Task A_new_password_is_tested_and_stored_encrypted_exactly_as_given()
    {
        var account = await AddAsync(SourceAuthKind.Password);

        await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);

        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe(NewPassword);
        await _tester.Received(1).TestAsync(
            Arg.Any<SourceAccount>(), Arg.Is<MailboxCredential>(credential => credential.Secret == NewPassword), Arg.Any<CancellationToken>());
    }

    [TestCase(SourceConnectionTestKind.AuthenticationFailed)]
    [TestCase(SourceConnectionTestKind.ServerUnreachable)]
    public async Task A_failed_test_stores_nothing(SourceConnectionTestKind kind)
    {
        var account = await AddAsync(SourceAuthKind.Password);
        _tester.TestAsync(default!, default!, default).ReturnsForAnyArgs(SourceConnectionTestResult.Failure(kind));

        var outcome = await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);

        outcome.Change!.Saved.ShouldBeFalse();
        outcome.Change.Test.Kind.ShouldBe(kind);
        var after = _repository.Read(account.Id);
        after.Host.ShouldBe(OldHost);
        after.ProtectedSecret.ShouldBe(account.ProtectedSecret);
        after.LastError.ShouldBe(PreviousError);
    }

    [Test]
    public async Task The_third_rejected_password_halts_the_new_mailbox_and_the_fourth_try_contacts_nobody()
    {
        var account = await AddAsync(SourceAuthKind.Password);
        _tester.TestAsync(default!, default!, default)
            .ReturnsForAnyArgs(SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);
        await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);
        var third = await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);
        _tester.ClearReceivedCalls();
        var fourth = await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);

        third.Change!.Test.Kind.ShouldBe(SourceConnectionTestKind.SignInHalted);
        fourth.Change!.Test.Kind.ShouldBe(SourceConnectionTestKind.SignInHalted);
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [Test]
    public async Task A_microsoft_account_is_refused_without_a_test()
    {
        var account = await AddAsync(SourceAuthKind.MicrosoftOAuth);

        var outcome = await _handler.Handle(Command(account.Id, NewPassword), CancellationToken.None);

        outcome.Result.ShouldBe(ChangeMailboxConnectionResult.NotPasswordAccount);
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [TestCase("outlook.office365.com")]
    [TestCase(" Outlook.Office365.com. ")]
    [TestCase("imap-mail.outlook.com")]
    public async Task A_microsoft_mail_server_never_gets_the_password(string host)
    {
        var account = await AddAsync(SourceAuthKind.Password);

        var outcome = await _handler.Handle(Command(account.Id, NewPassword, host), CancellationToken.None);

        outcome.Result.ShouldBe(ChangeMailboxConnectionResult.MicrosoftHost);
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [Test]
    public async Task A_mailbox_another_account_reads_is_refused_without_a_test()
    {
        var account = await AddAsync(SourceAuthKind.Password);
        var other = await AddAsync(SourceAuthKind.Password);
        other.Host.ShouldBe(OldHost);

        var outcome = await _handler.Handle(
            new ChangeMailboxConnectionCommand(account.Id, Input(NewPassword, $" {OldHost.ToUpperInvariant()} ", UserName)), CancellationToken.None);

        outcome.Result.ShouldBe(ChangeMailboxConnectionResult.AlreadyExists);
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [Test]
    public async Task The_own_settings_may_stay_the_same()
    {
        var account = await AddAsync(SourceAuthKind.Password);

        var outcome = await _handler.Handle(
            new ChangeMailboxConnectionCommand(account.Id, Input(null, OldHost, UserName)), CancellationToken.None);

        outcome.Change!.Saved.ShouldBeTrue();
        var after = _repository.Read(account.Id);
        after.UidValidity.ShouldBe(UidValidity);
        after.LastSeenUid.ShouldBe(LastSeenUid);
    }

    [Test]
    public async Task An_unknown_account_is_reported()
    {
        var outcome = await _handler.Handle(Command(Guid.NewGuid(), NewPassword), CancellationToken.None);

        outcome.Result.ShouldBe(ChangeMailboxConnectionResult.UnknownAccount);
        outcome.Change.ShouldBeNull();
    }

    private static ChangeMailboxConnectionCommand Command(Guid accountId, string? password, string host = NewHost) =>
        new(accountId, Input(password, host, NewUserName));

    private static MailboxConnectionInput Input(string? password, string host, string userName) => new()
    {
        Host = host, Port = NewPort, UseSsl = false, UserName = userName, Password = password,
    };

    private async Task<SourceAccount> AddAsync(SourceAuthKind authKind)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Marketing", Host = OldHost, Port = 993,
            UseSsl = true, UserName = UserName, ProtectedSecret = _protector.Protect(StoredPassword), Folder = "INBOX",
            UidValidity = UidValidity, LastSeenUid = LastSeenUid, IsEnabled = true, LastError = PreviousError, LastSyncUtc = Now,
            CreatedUtc = Now,
        };
        await _repository.AddAsync(account, CancellationToken.None);
        return account;
    }
}
