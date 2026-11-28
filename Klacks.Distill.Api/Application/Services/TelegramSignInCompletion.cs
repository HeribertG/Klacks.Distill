// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Finishes an authorized Telegram sign-in (design 4.2 "Completion") and ends it in every case (removed from the store, connection
/// disposed by whoever removed it). Every method expects the caller to hold the sign-in's <see cref="PendingTelegramSignIn.Gate"/>.
/// Nothing here takes the caller's request token: the Telegram calls are bounded by <see cref="TelegramSignInRules.CallTimeoutSeconds"/>
/// and the database writes run to their end, because a dropped request must not leave an authorized session that is neither stored
/// nor ended. It reads the signed-in user, protects <c>{ api_hash, session }</c> (refusing a value over
/// <see cref="FieldLimits.MaxProtectedSecretLength"/>, logged by length only), and then either renews the account being renewed (only
/// when the Telegram user is the stored one; otherwise the new session is logged out and nothing changes: <c>WrongAccount</c>; the old
/// stored session is not logged out remotely) or, under the application-wide creation lock, adds a new account (a second account of the
/// same Telegram user is refused, the new session is logged out and the existing account is untouched: <c>AccountAlreadyExists</c>).
/// Every way out after Telegram authorized the session that does not store it (no session bytes, a value over the limit, a Telegram
/// failure, a timeout, an unexpected exception) logs the new session out first, so no full-access device stays behind in the user's
/// Telegram that Distill can no longer end. A new account is NotifyOnly with the preview on, with the name and icon chosen at the
/// start, its user name the first name and the last two phone digits. After a stored account the connection's session is read once
/// more after disposal (the library may save on dispose); newer bytes replace the stored ones through the same checked renewal write.
/// The log-out of a session Distill does not keep is best effort,
/// bounded by <see cref="TelegramDefaults.LogOutTimeoutSeconds"/>. Log lines carry ids and kinds only.
/// </summary>
/// <param name="accounts">Reads, adds and renews the account</param>
/// <param name="store">Ends the sign-in</param>
/// <param name="protector">Protects the stored secret</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="logger">Logs results by kind</param>
public sealed class TelegramSignInCompletion(
    ISourceAccountRepository accounts,
    IPendingTelegramSignInStore store,
    ISecretProtector protector,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ILogger<TelegramSignInCompletion> logger)
{
    public async Task<SubmitTelegramSignInOutcome> CompleteAsync(PendingTelegramSignIn pending)
    {
        var (outcome, stored) = await StoreAuthorizedAsync(pending);
        if (outcome.Completed is { } completed && stored is { } session)
        {
            await KeepSessionSavedOnDisposeAsync(pending, completed.AccountId, session.TelegramUserId, session.Bytes);
        }

        return outcome;
    }

    private async Task<(SubmitTelegramSignInOutcome Outcome, (string TelegramUserId, byte[] Bytes)? Stored)> StoreAuthorizedAsync(
        PendingTelegramSignIn pending)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        try
        {
            var self = await pending.Connection.GetSelfAsync(timeout.Token);
            if (pending.Connection.LatestSession is not { Length: > 0 } session)
            {
                logger.LogError("Telegram sign-in {SignInId} has no session to store; its session is ended", pending.Id);
                await LogOutQuietlyAsync(pending);
                return (new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.TelegramUnavailable), null);
            }

            var protectedSecret = protector.Protect(TelegramStoredSecret.From(pending.ApiHash, session).Serialize());
            if (protectedSecret.Length > FieldLimits.MaxProtectedSecretLength)
            {
                logger.LogError(
                    "Telegram sign-in {SignInId} produced a protected session of {Length} characters, over the limit; its session is ended",
                    pending.Id,
                    protectedSecret.Length);
                await LogOutQuietlyAsync(pending);
                return (new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.TelegramUnavailable), null);
            }

            var telegramUserId = self.UserId.ToString(CultureInfo.InvariantCulture);
            var outcome = pending.AccountId is { } accountId
                ? await RenewAsync(pending, accountId, telegramUserId, protectedSecret)
                : await CreateAsync(pending, self, telegramUserId, protectedSecret);
            return (outcome, (telegramUserId, session));
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Telegram sign-in {SignInId} could not be completed ({Kind}); its session is ended", pending.Id, exception.Kind);
            await LogOutQuietlyAsync(pending);
            return (exception.Kind == TelegramErrorKind.FloodWait
                ? new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.RateLimited, RetryAfterSeconds: exception.RetryAfterSeconds)
                : new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.TelegramUnavailable), null);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Telegram sign-in {SignInId} timed out while completing; its session is ended", pending.Id);
            await LogOutQuietlyAsync(pending);
            return (new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.TelegramUnavailable), null);
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Telegram sign-in {SignInId} failed after Telegram authorized it ({ExceptionType}); its session is ended",
                pending.Id,
                exception.GetType().Name);
            await LogOutQuietlyAsync(pending);
            throw;
        }
        finally
        {
            await EndAsync(pending);
        }
    }

    /// <summary>
    /// Ends a sign-in that may already be authorized without storing it: logs its session out (best effort), then ends it.
    /// </summary>
    public async Task AbandonAsync(PendingTelegramSignIn pending)
    {
        await LogOutQuietlyAsync(pending);
        await EndAsync(pending);
    }

    /// <summary>
    /// Removes the sign-in from the store and disposes its connection, once: only when this call removed it.
    /// </summary>
    public async Task EndAsync(PendingTelegramSignIn pending)
    {
        if (store.Remove(pending.Id) is { } removed)
        {
            await removed.Connection.DisposeAsync();
        }
    }

    private async Task KeepSessionSavedOnDisposeAsync(PendingTelegramSignIn pending, Guid accountId, string telegramUserId, byte[] stored)
    {
        if (pending.Connection.LatestSession is not { Length: > 0 } latest || latest.AsSpan().SequenceEqual(stored))
        {
            return;
        }

        var protectedSecret = protector.Protect(TelegramStoredSecret.From(pending.ApiHash, latest).Serialize());
        if (protectedSecret.Length > FieldLimits.MaxProtectedSecretLength)
        {
            logger.LogError(
                "The Telegram session of source account {AccountId} saved at disposal has {Length} characters, over the limit; the first one is kept",
                accountId,
                protectedSecret.Length);
            return;
        }

        if (!await accounts.SaveRenewedTelegramSessionAsync(accountId, telegramUserId, protectedSecret, CancellationToken.None))
        {
            logger.LogWarning("The Telegram session of source account {AccountId} saved at disposal could not be stored", accountId);
        }
    }

    private async Task<SubmitTelegramSignInOutcome> RenewAsync(
        PendingTelegramSignIn pending, Guid accountId, string telegramUserId, string protectedSecret)
    {
        var account = await accounts.FindAsync(accountId, CancellationToken.None);
        if (account is null || !SourceAccountKinds.IsTelegram(account))
        {
            await LogOutQuietlyAsync(pending);
            logger.LogWarning("Telegram sign-in for source account {AccountId} ended: the account is gone", accountId);
            return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.UnknownSignIn);
        }

        if (!string.Equals(account.ExternalUserId, telegramUserId, StringComparison.Ordinal))
        {
            await LogOutQuietlyAsync(pending);
            logger.LogWarning("Telegram sign-in for source account {AccountId} was another Telegram user; nothing changed", accountId);
            return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Refused, Refusal: TelegramSignInRefusal.WrongAccount);
        }

        if (!await accounts.SaveRenewedTelegramSessionAsync(accountId, telegramUserId, protectedSecret, CancellationToken.None))
        {
            await LogOutQuietlyAsync(pending);
            logger.LogWarning("Telegram sign-in for source account {AccountId} ended: the account is gone", accountId);
            return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.UnknownSignIn);
        }

        logger.LogInformation("Telegram session of source account {AccountId} was renewed", accountId);
        return new SubmitTelegramSignInOutcome(
            SubmitTelegramSignInResult.Renewed, new TelegramSignInCompleted(accountId, true, account.DisplayName));
    }

    private async Task<SubmitTelegramSignInOutcome> CreateAsync(
        PendingTelegramSignIn pending, TelegramSelf self, string telegramUserId, string protectedSecret)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Telegram,
            AuthKind = SourceAuthKind.TelegramSession,
            DisplayName = pending.DisplayName,
            Host = string.Empty,
            UseSsl = true,
            UserName = UserNameOf(self),
            ProtectedSecret = protectedSecret,
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = true,
            IconKey = pending.IconKey,
            ExternalUserId = telegramUserId,
            TelegramApiId = pending.ApiId,
            CreatedUtc = clock.UtcNow,
        };

        bool added;
        using (await creationLock.AcquireAsync(CancellationToken.None))
        {
            added = await accounts.AddTelegramAsync(account, CancellationToken.None);
        }

        if (!added)
        {
            await LogOutQuietlyAsync(pending);
            logger.LogWarning("Telegram account was not created: {Refusal}", TelegramSignInRefusal.AccountAlreadyExists);
            return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Refused, Refusal: TelegramSignInRefusal.AccountAlreadyExists);
        }

        logger.LogInformation("Telegram source account {AccountId} was created", account.Id);
        return new SubmitTelegramSignInOutcome(
            SubmitTelegramSignInResult.Created, new TelegramSignInCompleted(account.Id, false, account.DisplayName));
    }

    private async Task LogOutQuietlyAsync(PendingTelegramSignIn pending)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramDefaults.LogOutTimeoutSeconds));
        try
        {
            await pending.Connection.LogOutAsync(timeout.Token);
        }
        catch (Exception exception) when (exception is TelegramCallException or OperationCanceledException)
        {
            logger.LogWarning("The new Telegram session of sign-in {SignInId} could not be logged out", pending.Id);
        }
    }

    private static string UserNameOf(TelegramSelf self) =>
        TextSanitizer.CleanName(
            self.PhoneLastDigits.Length > 0
                ? string.Format(CultureInfo.InvariantCulture, TelegramSignInRules.UserNameFormat, self.FirstName, self.PhoneLastDigits)
                : self.FirstName,
            FieldLimits.NameLength);
}
