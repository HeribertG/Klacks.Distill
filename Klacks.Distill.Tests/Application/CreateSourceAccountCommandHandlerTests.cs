// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class CreateSourceAccountCommandHandlerTests
{
    private const string Password = "mailbox-password";

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task The_account_is_stored_enabled_with_an_encrypted_secret()
    {
        var repository = Substitute.For<ISourceAccountRepository>();
        SourceAccount? stored = null;
        await repository.AddAsync(Arg.Do<SourceAccount>(account => stored = account), Arg.Any<CancellationToken>());
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var clock = Substitute.For<IDistillClock>();
        clock.UtcNow.Returns(Now);
        var handler = new CreateSourceAccountCommandHandler(repository, protector, clock);
        var input = new SourceAccountInput
        {
            DisplayName = "Private", Host = "imap.example.org", Port = 993, UseSsl = true, UserName = "me", Password = Password,
        };

        var id = await handler.Handle(new CreateSourceAccountCommand(input), CancellationToken.None);

        stored.ShouldNotBeNull();
        stored.Id.ShouldBe(id);
        stored.Kind.ShouldBe(SourceKind.Imap);
        stored.AuthKind.ShouldBe(SourceAuthKind.Password);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.Folder.ShouldBe("INBOX");
        stored.IsEnabled.ShouldBeTrue();
        stored.CreatedUtc.ShouldBe(Now);
        stored.ProtectedSecret.ShouldNotContain(Password);
        protector.Unprotect(stored.ProtectedSecret).ShouldBe(Password);
    }
}
