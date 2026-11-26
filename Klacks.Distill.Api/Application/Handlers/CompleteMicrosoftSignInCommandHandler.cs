// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Asks Microsoft at most once per call, and never before the interval has passed, whether the user finished the sign-in. On success
/// the refresh token is encrypted and stored: as a new Microsoft account, or for the existing account whose sign-in is renewed (its
/// references and notes stay, and an access token cached for it from the old sign-in is dropped). Saving and dropping happen inside
/// the refresh lock of the account, so a refresh with the old refresh token that is in flight finishes and writes first and the
/// renewal comes last; once Microsoft has issued the tokens the device code is spent, so this part is not cancellable. The access token of the sign-in
/// itself is not kept. Declined, expired and failed sign-ins end and are forgotten; a poll that got no usable answer from Microsoft
/// does not end the sign-in, it is asked again after the interval. Log lines carry the result kind and the account id, never a code
/// or a token.
/// </summary>
/// <param name="repository">Stores the new account or the renewed sign-in</param>
/// <param name="tokenClient">Polls Microsoft's token endpoint</param>
/// <param name="pendingSignIns">The started sign-ins</param>
/// <param name="protector">Encrypts the refresh token</param>
/// <param name="tokenCache">Drops the cached access token of a renewed account</param>
/// <param name="clock">Decides whether the code expired and whether the interval passed</param>
/// <param name="logger">Logs the end of a sign-in by result kind and account id</param>
public sealed class CompleteMicrosoftSignInCommandHandler(
    ISourceAccountRepository repository,
    IMicrosoftTokenClient tokenClient,
    IPendingSignInStore pendingSignIns,
    ISecretProtector protector,
    IMicrosoftAccessTokenCache tokenCache,
    IDistillClock clock,
    ILogger<CompleteMicrosoftSignInCommandHandler> logger)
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

        var poll = await tokenClient.PollDeviceCodeAsync(signIn.DeviceCode, cancellationToken);
        switch (poll.Kind)
        {
            case MicrosoftTokenPollKind.Pending:
            case MicrosoftTokenPollKind.Unavailable:
                return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Pending, null);
            case MicrosoftTokenPollKind.SlowDown:
                pendingSignIns.SlowDown(signIn.Id);
                return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Pending, null);
            case MicrosoftTokenPollKind.Succeeded when !string.IsNullOrEmpty(poll.Tokens?.RefreshToken):
                return await StoreAsync(signIn, poll.Tokens.RefreshToken, now);
            case MicrosoftTokenPollKind.Declined:
                return End(signIn, CompleteMicrosoftSignInResult.Declined);
            case MicrosoftTokenPollKind.Expired:
                return End(signIn, CompleteMicrosoftSignInResult.Expired);
            default:
                return End(signIn, CompleteMicrosoftSignInResult.Failed);
        }
    }

    private async Task<CompleteMicrosoftSignInOutcome> StoreAsync(PendingMicrosoftSignIn signIn, string refreshToken, DateTime now)
    {
        pendingSignIns.Remove(signIn.Id);
        var protectedSecret = protector.Protect(refreshToken);

        if (signIn.AccountId is { } accountId)
        {
            bool renewed;
            using (await tokenCache.LockAsync(accountId, CancellationToken.None))
            {
                renewed = await repository.SaveRenewedSignInAsync(accountId, protectedSecret, CancellationToken.None);
                tokenCache.Forget(accountId);
            }

            if (!renewed)
            {
                logger.LogWarning("Microsoft sign-in ended: {Result}", CompleteMicrosoftSignInResult.UnknownAccount);
                return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.UnknownAccount, null);
            }

            logger.LogInformation("Microsoft sign-in renewed for source account {AccountId}", accountId);
            return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Completed, accountId);
        }

        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Imap,
            AuthKind = SourceAuthKind.MicrosoftOAuth,
            DisplayName = signIn.DisplayName,
            Host = MicrosoftMailboxDefaults.ImapHost,
            Port = MicrosoftMailboxDefaults.ImapPort,
            UseSsl = true,
            UserName = signIn.MailboxAddress,
            ProtectedSecret = protectedSecret,
            Folder = MicrosoftMailboxDefaults.Folder,
            IsEnabled = true,
            NeedsSignIn = false,
            CreatedUtc = now,
        };
        await repository.AddAsync(account, CancellationToken.None);
        logger.LogInformation("Microsoft sign-in created source account {AccountId}", account.Id);
        return new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Completed, account.Id);
    }

    private CompleteMicrosoftSignInOutcome End(PendingMicrosoftSignIn signIn, CompleteMicrosoftSignInResult result)
    {
        pendingSignIns.Remove(signIn.Id);
        logger.LogWarning("Microsoft sign-in ended: {Result}", result);
        return new CompleteMicrosoftSignInOutcome(result, null);
    }
}
