// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Asks Microsoft at most once per call, and never before the interval has passed, whether the user finished the sign-in. When
/// Microsoft issued the tokens, the new access token is first tried once at the fixed Microsoft mail server for the mailbox address
/// (read-only, never the stored host), outside every lock: if the mail server rejects the login (wrong Microsoft account signed in,
/// or IMAP switched off for the mailbox) nothing is saved and nothing is created, and the stored sign-in and secret stay untouched.
/// If the mail server cannot be checked (unreachable, TLS or any other failure) the sign-in is saved anyway and the outcome says the
/// mailbox was not verified, because an outage must not throw away a sign-in the user just completed. Then the refresh token is
/// encrypted and stored: as a new Microsoft account (refused when an account for the same mailbox and mail server exists; the check
/// and the insert happen under the application-wide mailbox creation lock, the same one that password mailboxes use), or for the existing account whose sign-in is renewed (its references and notes
/// stay, and an access token cached for it from the old sign-in is dropped). Saving and dropping happen inside the refresh lock of
/// the account, so a refresh with the old refresh token that is in flight finishes and writes first and the renewal comes last; the
/// lock is not held during the mail server check. Nothing from the poll on is cancellable by the caller: Microsoft accepts a device
/// code only once, so an answer with the tokens that a dropped connection discarded would lose the sign-in. The poll stays bounded by
/// the timeout of the HTTP client, the mail server check by its own timeout. The access token of the sign-in itself is not kept. Declined, expired and failed sign-ins end and are forgotten, also one whose application Microsoft rejected; a
/// poll that got no usable answer from Microsoft does not end the sign-in, it is asked again after the interval. Log lines carry the
/// result kind and the account id, never a code, a token or a mailbox address. A renewal also drops the cached Graph token of the
/// account; a verified renewal keeps its open-link state (the consent stays at Microsoft), an unverified one turns enabled open links
/// into "needs renewal" in the same write, because another Microsoft account may have signed in and the links would then search its
/// mailbox. An open-link sign-in is handed to
/// <see cref="IOpenLinkConsentCompleter"/> once Microsoft issued the tokens; everything before (expiry, interval, poll, decline) is the same.
/// </summary>
/// <param name="repository">Stores the new account or the renewed sign-in</param>
/// <param name="tokenClient">Polls Microsoft's token endpoint</param>
/// <param name="pendingSignIns">The started sign-ins</param>
/// <param name="protector">Encrypts the refresh token</param>
/// <param name="tokenCache">Drops the cached access token of a renewed account</param>
/// <param name="mailboxTester">Checks the login with the new access token</param>
/// <param name="creationLock">Serialises the duplicate check and the insert of a new account, shared with password mailboxes</param>
/// <param name="clock">Decides whether the code expired and whether the interval passed</param>
/// <param name="logger">Logs the end of a sign-in by result kind and account id</param>
/// <param name="graphTokens">Drops the cached Graph token of a renewed account</param>
/// <param name="openLinkConsent">Ends an open-link sign-in</param>
public sealed class CompleteMicrosoftSignInCommandHandler(
    ISourceAccountRepository repository,
    IMicrosoftTokenClient tokenClient,
    IPendingSignInStore pendingSignIns,
    ISecretProtector protector,
    IMicrosoftAccessTokenCache tokenCache,
    ISourceConnectionTester mailboxTester,
    IMailboxCreationLock creationLock,
    IDistillClock clock,
    ILogger<CompleteMicrosoftSignInCommandHandler> logger,
    IMicrosoftGraphTokenCache graphTokens,
    IOpenLinkConsentCompleter openLinkConsent)
    : IRequestHandler<CompleteMicrosoftSignInCommand, CompleteMicrosoftSignInOutcome>
{
    public async Task<CompleteMicrosoftSignInOutcome> Handle(CompleteMicrosoftSignInCommand request, CancellationToken cancellationToken)
    {
        var signIn = pendingSignIns.Find(request.SignInId);
        if (signIn is null)
        {
            return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.UnknownSignIn, null);
        }

        var now = clock.UtcNow;
        if (now >= signIn.ExpiresUtc)
        {
            return End(signIn, CompleteMicrosoftSignInResult.Expired);
        }

        if (!pendingSignIns.TryReservePoll(signIn.Id, now))
        {
            return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Pending, null);
        }

        var poll = await tokenClient.PollDeviceCodeAsync(signIn.DeviceCode, CancellationToken.None);
        switch (poll.Kind)
        {
            case MicrosoftTokenPollKind.Pending:
            case MicrosoftTokenPollKind.Unavailable:
                return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Pending, null);
            case MicrosoftTokenPollKind.SlowDown:
                pendingSignIns.SlowDown(signIn.Id);
                return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Pending, null);
            case MicrosoftTokenPollKind.Succeeded when !string.IsNullOrEmpty(poll.Tokens?.RefreshToken):
                return signIn.Purpose == MicrosoftSignInPurpose.OpenLinks
                    ? await openLinkConsent.CompleteAsync(signIn, poll.Tokens)
                    : await StoreAsync(signIn, poll.Tokens, now);
            case MicrosoftTokenPollKind.Declined:
                return End(signIn, CompleteMicrosoftSignInResult.Declined);
            case MicrosoftTokenPollKind.Expired:
                return End(signIn, CompleteMicrosoftSignInResult.Expired);
            case MicrosoftTokenPollKind.ClientRejected:
                return End(signIn, CompleteMicrosoftSignInResult.ClientRejected);
            default:
                return End(signIn, CompleteMicrosoftSignInResult.Failed);
        }
    }

    private async Task<CompleteMicrosoftSignInOutcome> StoreAsync(PendingMicrosoftSignIn signIn, MicrosoftTokens tokens, DateTime now)
    {
        pendingSignIns.Remove(signIn.Id);
        var protectedSecret = protector.Protect(tokens.RefreshToken!);
        var accountId = signIn.AccountId ?? Guid.NewGuid();

        var probe = await mailboxTester.TestAsync(
            ProbeAccount(accountId, signIn.MailboxAddress, now), MailboxCredential.AccessToken(tokens.AccessToken), CancellationToken.None);
        if (probe.Kind == SourceConnectionTestKind.AuthenticationFailed)
        {
            return End(signIn, CompleteMicrosoftSignInResult.MailboxRefusedLogin);
        }

        var verified = probe.Kind is SourceConnectionTestKind.Connected or SourceConnectionTestKind.FolderNotFound;
        if (!verified)
        {
            logger.LogWarning("Microsoft sign-in is saved without a mail server check: {Kind}", probe.Kind);
        }

        return signIn.AccountId is null
            ? await CreateAccountAsync(signIn, accountId, protectedSecret, verified, now)
            : await RenewAccountAsync(accountId, protectedSecret, verified);
    }

    private async Task<CompleteMicrosoftSignInOutcome> RenewAccountAsync(Guid accountId, string protectedSecret, bool verified)
    {
        bool renewed;
        using (await tokenCache.LockAsync(accountId, CancellationToken.None))
        {
            renewed = await repository.SaveRenewedSignInAsync(accountId, protectedSecret, verified, CancellationToken.None);
            tokenCache.Forget(accountId);
            graphTokens.Forget(accountId);
        }

        if (!renewed)
        {
            logger.LogWarning("Microsoft sign-in ended: {Result}", CompleteMicrosoftSignInResult.UnknownAccount);
            return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.UnknownAccount, null);
        }

        logger.LogInformation("Microsoft sign-in renewed for source account {AccountId}", accountId);
        return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Completed, accountId, Renewed: true, MailboxVerified: verified);
    }

    private async Task<CompleteMicrosoftSignInOutcome> CreateAccountAsync(
        PendingMicrosoftSignIn signIn, Guid accountId, string protectedSecret, bool verified, DateTime now)
    {
        var account = ProbeAccount(accountId, signIn.MailboxAddress, now);
        account.DisplayName = signIn.DisplayName;
        account.IconKey = signIn.IconKey;
        account.ProtectedSecret = protectedSecret;

        using (await creationLock.AcquireAsync(CancellationToken.None))
        {
            var existing = await repository.ListAsync(CancellationToken.None);
            if (existing.Any(stored => SourceAccountMailbox.IsMicrosoftMailbox(stored, signIn.MailboxAddress)))
            {
                return End(signIn, CompleteMicrosoftSignInResult.AccountAlreadyExists);
            }

            await repository.AddAsync(account, CancellationToken.None);
        }

        logger.LogInformation("Microsoft sign-in created source account {AccountId}", account.Id);
        return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Completed, account.Id, Renewed: false, MailboxVerified: verified);
    }

    private static SourceAccount ProbeAccount(Guid accountId, string mailboxAddress, DateTime now) => new()
    {
        Id = accountId,
        Kind = SourceKind.Imap,
        AuthKind = SourceAuthKind.MicrosoftOAuth,
        Host = MicrosoftMailboxDefaults.ImapHost,
        Port = MicrosoftMailboxDefaults.ImapPort,
        UseSsl = true,
        UserName = mailboxAddress,
        Folder = MicrosoftMailboxDefaults.Folder,
        IsEnabled = true,
        NeedsSignIn = false,
        CreatedUtc = now,
    };

    private CompleteMicrosoftSignInOutcome End(PendingMicrosoftSignIn signIn, CompleteMicrosoftSignInResult result)
    {
        pendingSignIns.Remove(signIn.Id);
        logger.LogWarning("Microsoft sign-in ended: {Result}", result);
        return new CompleteMicrosoftSignInOutcome(result, null);
    }
}
