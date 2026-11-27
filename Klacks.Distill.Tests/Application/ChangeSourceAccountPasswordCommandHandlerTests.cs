// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class ChangeSourceAccountPasswordCommandHandlerTests
{
    private const string OldPassword = "old-mailbox-password";
    private const string NewPassword = "  new mailbox password with spaces  ";
    private const string PreviousError = "AuthenticationException";
    private const long UidValidity = 7;
    private const long LastSeenUid = 42;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    [Test]
    public async Task The_new_password_is_stored_encrypted_exactly_as_given_and_nothing_else_changes()
    {
        var (handler, repository, account) = await NewSetupAsync(SourceAuthKind.Password);
        var before = repository.Read(account.Id);

        var result = await handler.Handle(new ChangeSourceAccountPasswordCommand(account.Id, NewPassword), CancellationToken.None);

        result.ShouldBe(ChangeSourceAccountPasswordResult.Changed);
        var after = repository.Read(account.Id);
        after.ProtectedSecret.ShouldNotBe(before.ProtectedSecret);
        after.ProtectedSecret.ShouldNotContain(NewPassword.Trim());
        _protector.Unprotect(after.ProtectedSecret).ShouldBe(NewPassword);
        after.LastError.ShouldBe(PreviousError);
        after.UidValidity.ShouldBe(UidValidity);
        after.LastSeenUid.ShouldBe(LastSeenUid);
        after.LastSyncUtc.ShouldBe(Now);
        after.IsEnabled.ShouldBeTrue();
        after.NeedsSignIn.ShouldBeFalse();
        after.Host.ShouldBe(before.Host);
        after.UserName.ShouldBe(before.UserName);
        after.AuthKind.ShouldBe(SourceAuthKind.Password);
    }

    [Test]
    public async Task A_microsoft_account_keeps_its_secret_and_is_reported_as_no_password_account()
    {
        var (handler, repository, account) = await NewSetupAsync(SourceAuthKind.MicrosoftOAuth);
        var before = repository.Read(account.Id);

        var result = await handler.Handle(new ChangeSourceAccountPasswordCommand(account.Id, NewPassword), CancellationToken.None);

        result.ShouldBe(ChangeSourceAccountPasswordResult.NotPasswordAccount);
        repository.Read(account.Id).ProtectedSecret.ShouldBe(before.ProtectedSecret);
    }

    [Test]
    public async Task An_unknown_account_is_reported_and_the_password_is_not_encrypted()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var protector = Substitute.For<ISecretProtector>();
        var handler = new ChangeSourceAccountPasswordCommandHandler(repository, protector);

        var result = await handler.Handle(new ChangeSourceAccountPasswordCommand(Guid.NewGuid(), NewPassword), CancellationToken.None);

        result.ShouldBe(ChangeSourceAccountPasswordResult.UnknownAccount);
        protector.DidNotReceiveWithAnyArgs().Protect(default!);
    }

    [Test]
    public async Task An_account_deleted_between_the_read_and_the_write_is_reported_as_unknown()
    {
        var repository = Substitute.For<ISourceAccountRepository>();
        var account = NewAccount(SourceAuthKind.Password);
        repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        repository.SavePasswordSecretAsync(account.Id, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        var handler = new ChangeSourceAccountPasswordCommandHandler(repository, _protector);

        var result = await handler.Handle(new ChangeSourceAccountPasswordCommand(account.Id, NewPassword), CancellationToken.None);

        result.ShouldBe(ChangeSourceAccountPasswordResult.UnknownAccount);
    }

    private async Task<(ChangeSourceAccountPasswordCommandHandler Handler, InMemorySourceAccountRepository Repository, SourceAccount Account)>
        NewSetupAsync(SourceAuthKind authKind)
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = NewAccount(authKind);
        await repository.AddAsync(account, CancellationToken.None);
        return (new ChangeSourceAccountPasswordCommandHandler(repository, _protector), repository, account);
    }

    private SourceAccount NewAccount(SourceAuthKind authKind) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Private", Host = "imap.example.org", Port = 993,
        UseSsl = true, UserName = "me@example.org", ProtectedSecret = _protector.Protect(OldPassword), Folder = "INBOX",
        UidValidity = UidValidity, LastSeenUid = LastSeenUid, IsEnabled = true, NeedsSignIn = false, LastError = PreviousError,
        LastSyncUtc = Now, CreatedUtc = Now,
    };
}
