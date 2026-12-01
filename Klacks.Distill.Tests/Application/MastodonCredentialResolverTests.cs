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
/// A Mastodon account gets its decrypted access token as the credential, on a PC without any Microsoft configuration and without
/// asking Microsoft. The credential path is the one of the chat kinds; no code is Mastodon-specific, this test pins that.
/// </summary>
[TestFixture]
public class MastodonCredentialResolverTests
{
    private const string Token = "mastodon-token-marker-0123456789abcdef";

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
        var resolution = await CreateResolver().ResolveAsync(Mastodon(_protector.Protect(Token)), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBe(Token);
        resolution.Credential.IsAccessToken.ShouldBeTrue();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_flagged_account_needs_sign_in()
    {
        var account = Mastodon(_protector.Protect(Token));
        account.NeedsSignIn = true;

        (await CreateResolver().ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
    }

    [Test]
    public async Task An_undecryptable_secret_needs_sign_in_and_does_not_set_the_flag()
    {
        var resolution = await CreateResolver().ResolveAsync(Mastodon("not-a-protected-value"), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        string.Join("\n", _logs.AllText).ShouldNotContain(Token);
    }

    [TestCase(SourceKind.Mastodon, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Mastodon, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MastodonToken)]
    public async Task A_row_whose_kind_and_sign_in_kind_disagree_about_mastodon_gets_no_credential(SourceKind kind, SourceAuthKind authKind)
    {
        var account = Mastodon(_protector.Protect(Token));
        account.Kind = kind;
        account.AuthKind = authKind;

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Credential.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    private MailboxCredentialResolver CreateResolver() => new(
        _accounts,
        _protector,
        _tokenClient,
        new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
        Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
        new CapturingLogger<MailboxCredentialResolver>(_logs));

    private static SourceAccount Mastodon(string protectedSecret) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, ProtectedSecret = protectedSecret,
        IsEnabled = true,
    };
}
