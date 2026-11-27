// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class CreateSourceAccountCommandHandlerTests
{
    private const string Password = "mailbox-password";
    private const string Host = "imap.example.org";
    private const string UserName = "me@example.org";

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task The_account_is_stored_enabled_with_an_encrypted_secret()
    {
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        SourceAccount? stored = null;
        await repository.AddAsync(Arg.Do<SourceAccount>(account => stored = account), Arg.Any<CancellationToken>());
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var handler = new CreateSourceAccountCommandHandler(repository, protector, NewClock(), new MailboxCreationLock());

        var outcome = await handler.Handle(new CreateSourceAccountCommand(NewInput(Host, UserName)), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSourceAccountResult.Created);
        stored.ShouldNotBeNull();
        stored.Id.ShouldBe(outcome.AccountId!.Value);
        stored.Kind.ShouldBe(SourceKind.Imap);
        stored.AuthKind.ShouldBe(SourceAuthKind.Password);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.Folder.ShouldBe("INBOX");
        stored.IsEnabled.ShouldBeTrue();
        stored.CreatedUtc.ShouldBe(Now);
        stored.ProtectedSecret.ShouldNotContain(Password);
        protector.Unprotect(stored.ProtectedSecret).ShouldBe(Password);
    }

    [TestCase(Host, UserName)]
    [TestCase("IMAP.EXAMPLE.ORG", "ME@EXAMPLE.ORG")]
    [TestCase("  imap.example.org  ", "  me@example.org  ")]
    [TestCase("Imap.Example.Org", "me@example.org")]
    public async Task A_second_password_account_for_the_same_host_and_user_is_refused_and_nothing_is_stored(string host, string userName)
    {
        var (handler, repository) = NewHandler();
        await repository.AddAsync(NewStored(SourceAuthKind.Password, Host, UserName), CancellationToken.None);

        var outcome = await handler.Handle(new CreateSourceAccountCommand(NewInput(host, userName)), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSourceAccountResult.AlreadyExists);
        outcome.AccountId.ShouldBeNull();
        (await repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [TestCase(Host, "someone.else@example.org")]
    [TestCase("imap.other.example", UserName)]
    public async Task A_different_user_on_the_same_host_or_the_same_user_on_another_host_is_accepted(string host, string userName)
    {
        var (handler, repository) = NewHandler();
        await repository.AddAsync(NewStored(SourceAuthKind.Password, Host, UserName), CancellationToken.None);

        var outcome = await handler.Handle(new CreateSourceAccountCommand(NewInput(host, userName)), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSourceAccountResult.Created);
        (await repository.ListAsync(CancellationToken.None)).Count.ShouldBe(2);
    }

    [Test]
    public async Task A_password_account_for_a_mailbox_that_a_microsoft_account_reads_is_refused()
    {
        var (handler, repository) = NewHandler();
        await repository.AddAsync(NewStored(SourceAuthKind.MicrosoftOAuth, MicrosoftMailboxDefaults.ImapHost, UserName), CancellationToken.None);

        var outcome = await handler.Handle(
            new CreateSourceAccountCommand(NewInput(MicrosoftMailboxDefaults.ImapHost.ToUpperInvariant(), UserName.ToUpperInvariant())),
            CancellationToken.None);

        outcome.Result.ShouldBe(CreateSourceAccountResult.AlreadyExists);
    }

    [TestCase("Work\r\nMail", "Work Mail")]
    [TestCase("  Private  ", "Private")]
    [TestCase("{RLO}Private{LRI}", "Private")]
    public async Task The_name_is_cleaned_with_the_account_name_rule(string typed, string expected)
    {
        var (handler, repository) = NewHandler();
        var input = NewInput(Host, UserName);
        input.DisplayName = typed.Replace("{RLO}", char.ConvertFromUtf32(0x202E), StringComparison.Ordinal)
            .Replace("{LRI}", char.ConvertFromUtf32(0x2066), StringComparison.Ordinal);

        var outcome = await handler.Handle(new CreateSourceAccountCommand(input), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSourceAccountResult.Created);
        (await repository.ListAsync(CancellationToken.None)).Single().DisplayName.ShouldBe(expected);
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_and_nothing_is_stored()
    {
        var (handler, repository) = NewHandler();
        var input = NewInput(Host, UserName);
        input.DisplayName = char.ConvertFromUtf32(0x202E) + "\r\n";

        var outcome = await handler.Handle(new CreateSourceAccountCommand(input), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSourceAccountResult.InvalidName);
        outcome.AccountId.ShouldBeNull();
        (await repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_refusal_does_not_encrypt_the_password()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        await repository.AddAsync(NewStored(SourceAuthKind.Password, Host, UserName), CancellationToken.None);
        var protector = Substitute.For<ISecretProtector>();
        var handler = new CreateSourceAccountCommandHandler(repository, protector, NewClock(), new MailboxCreationLock());

        await handler.Handle(new CreateSourceAccountCommand(NewInput(Host, UserName)), CancellationToken.None);

        protector.DidNotReceiveWithAnyArgs().Protect(default!);
    }

    private static (CreateSourceAccountCommandHandler Handler, InMemorySourceAccountRepository Repository) NewHandler()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        return (new CreateSourceAccountCommandHandler(repository, protector, NewClock(), new MailboxCreationLock()), repository);
    }

    private static IDistillClock NewClock()
    {
        var clock = Substitute.For<IDistillClock>();
        clock.UtcNow.Returns(Now);
        return clock;
    }

    private static SourceAccountInput NewInput(string host, string userName) => new()
    {
        DisplayName = "Private", Host = host, Port = 993, UseSsl = true, UserName = userName, Password = Password,
    };

    private static SourceAccount NewStored(SourceAuthKind authKind, string host, string userName) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Existing", Host = host, Port = 993, UseSsl = true,
        UserName = userName, ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };
}
