// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A Misskey account gets its decrypted access token as the credential through the chat path of the resolver, without asking
/// Microsoft. No code is Misskey-specific; this test pins that the token is decrypted like every other chat secret.
/// </summary>
[TestFixture]
public class MisskeyCredentialResolverTests
{
    private const string Token = "aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1dE";

    private ISourceAccountRepository _accounts = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _accounts = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
    }

    [Test]
    public async Task The_decrypted_token_is_the_credential()
    {
        var resolution = await CreateResolver().ResolveAsync(Misskey(_protector.Protect(Token)), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBe(Token);
        resolution.Credential.IsAccessToken.ShouldBeTrue();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_flagged_account_needs_sign_in()
    {
        var account = Misskey(_protector.Protect(Token));
        account.NeedsSignIn = true;

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
    }

    [Test]
    public async Task An_undecryptable_secret_needs_sign_in()
    {
        var resolution = await CreateResolver().ResolveAsync(Misskey("not-a-protected-value"), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        string.Join("\n", _logs.AllText).ShouldNotContain(Token);
    }

    private MailboxCredentialResolver CreateResolver() => new(
        _accounts,
        _protector,
        _tokenClient,
        new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
        Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
        new CapturingLogger<MailboxCredentialResolver>(_logs));

    private static SourceAccount Misskey(string protectedSecret) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, ProtectedSecret = protectedSecret,
        IsEnabled = true,
    };
}
