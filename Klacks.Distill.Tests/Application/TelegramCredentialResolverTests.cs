// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class TelegramCredentialResolverTests
{
    private const string ApiHash = "0123456789abcdef0123456789abcdef";

    private DataProtectionSecretProtector _protector = null!;
    private IMicrosoftTokenClient _microsoft = null!;

    [SetUp]
    public void SetUp()
    {
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _microsoft = Substitute.For<IMicrosoftTokenClient>();
    }

    [Test]
    public async Task A_telegram_account_resolves_to_its_stored_secret_without_asking_microsoft()
    {
        var json = TelegramStoredSecret.From(ApiHash, [1, 2]).Serialize();
        var account = Account(_protector.Protect(json));

        var resolution = await Resolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBe(json);
        await _microsoft.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_telegram_account_that_needs_a_sign_in_is_not_resolved()
    {
        var account = Account(_protector.Protect(TelegramStoredSecret.From(ApiHash, [1, 2]).Serialize()));
        account.NeedsSignIn = true;

        var resolution = await Resolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
    }

    [Test]
    public async Task An_undecryptable_secret_asks_for_a_sign_in_without_setting_the_flag()
    {
        var account = Account("not-protected");
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        await repository.AddAsync(account, CancellationToken.None);

        var resolution = await Resolver(repository).ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        repository.Read(account.Id).NeedsSignIn.ShouldBeFalse();
        repository.Calls.ShouldBeEmpty();
    }

    private MailboxCredentialResolver Resolver(ISourceAccountRepository? repository = null) =>
        new(
            repository ?? new InMemorySourceAccountRepository(conditionalWrites: true),
            _protector,
            _microsoft,
            Substitute.For<IMicrosoftAccessTokenCache>(),
            Options.Create(new MicrosoftSignInOptions()),
            NullLogger<MailboxCredentialResolver>.Instance);

    private static SourceAccount Account(string protectedSecret) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, ProtectedSecret = protectedSecret,
        ExternalUserId = "1000", TelegramApiId = 12345, ProcessingMode = SourceProcessingMode.NotifyOnly,
    };
}
