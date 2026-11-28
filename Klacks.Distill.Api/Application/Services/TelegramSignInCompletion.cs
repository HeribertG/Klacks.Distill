// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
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
/// nor ended. It reads the signed-in user, protects <c>{ api_hash, session, authorization }</c> (the authorization id is this
/// sign-in's id; a value over <see cref="FieldLimits.MaxProtectedSecretLength"/> is refused, logged by length only), and then either
/// renews the account being renewed or, under the application-wide creation lock, adds a new account (a second account of the same
/// Telegram user is refused, the new session is logged out and the existing account is untouched: <c>AccountAlreadyExists</c>).
/// A renewal runs under the account's session lock (<see cref="ITelegramSessionLock"/>, the same one a pass, a connection test and a
/// removal hold) and re-reads the account there: only the same Telegram user (otherwise <c>WrongAccount</c>), and only while the
/// account still holds the authorization this sign-in set out to replace, that is the protected secret read at the start or a rotation
/// of it (same authorization id; a pass may rotate the old session while the user types the code). When another sign-in renewed the
/// account meanwhile, nothing is written, the new session is logged out and the sign-in ends as <c>RenewalSuperseded</c>. The write
/// itself is conditional on the secret re-read under the lock. A write that throws is checked by reading the account again under the
/// same lock: when it already holds the new secret (the write committed and only its answer was lost), the renewal goes on as a
/// success; when that read throws too, whether the account holds the new or the old session is unknown, so NEITHER session is logged
/// out (either may be the stored one), the sign-in ends and the answer is <see cref="SubmitTelegramSignInResult.SessionMayRemain"/>;
/// otherwise the exception leaves as before (new session logged out first). Only after that write succeeded, and still under the same lock (so no
/// pass or test uses either session meanwhile), the session it replaced is ended once, best effort, through
/// <see cref="TelegramAccountSession.LogOutReplacedSessionAsync"/> (purpose Removal, at most
/// <see cref="TelegramDefaults.LogOutTimeoutSeconds"/>); its result is reported with the renewal and never fails it. The sign-in's own
/// connection (which holds the new session) is disposed before the lock is released, so a waiting pass never uses the new session while
/// that connection is still open.
/// Every way out after Telegram authorized the session that does not store it (no session bytes, a value over the limit, a Telegram
/// failure, a timeout, a refusal, an unexpected exception) tries to log the new session out first. That log-out is best effort,
/// bounded by <see cref="TelegramDefaults.LogOutTimeoutSeconds"/>: it counts as confirmed only when Telegram ended the session or
/// answered that the key was never signed in; otherwise the way out answers <see cref="SubmitTelegramSignInResult.SessionMayRemain"/>
/// (also instead of a refusal, a flood wait or an unexpected exception), so the user is told to look in Telegram's device list. It
/// never claims that no session can be left behind (a crash between the authorization and the write, for one, leaves it). A new
/// account is NotifyOnly with the preview on, with the name and icon chosen at the start, its user name the first name and the last two
/// phone digits. After a stored account the connection's session is read once more after the connection is disposed: the library hands
/// out the session only through its save callback, whenever it writes the session (not because of the disposal), so bytes it saved
/// after the completion read them would otherwise be lost; newer bytes replace the stored ones through the conditional rotation write
/// (<see cref="ISourceAccountRepository.SaveRotatedSecretAsync"/>: the secret only, conditional on the secret this completion stored, so
/// a pass that rotated the session meanwhile wins, and a "needs sign-in" flag or a last error a pass or a test set after the lock was
/// released stays). A flood wait Telegram answers while completing (reading the own user, or the log-out of the new session) closes
/// the process-wide sign-in flood gate (<see cref="ITelegramSignInFloodGate"/>). Log lines carry ids and kinds only.
/// </summary>
/// <param name="accounts">Reads, adds and renews the account</param>
/// <param name="store">Ends the sign-in</param>
/// <param name="protector">Protects the stored secret and reads the one being replaced</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="sessionLock">One user of an account's session at a time; held across the renewal</param>
/// <param name="accountSession">Ends the session a renewal replaced</param>
/// <param name="signInFloodGate">Closed by a flood answer while completing</param>
/// <param name="timeProvider">Drives the bounds of the Telegram calls</param>
/// <param name="logger">Logs results by kind</param>
public sealed class TelegramSignInCompletion(
    ISourceAccountRepository accounts,
    IPendingTelegramSignInStore store,
    ISecretProtector protector,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ITelegramSessionLock sessionLock,
    TelegramAccountSession accountSession,
    ITelegramSignInFloodGate signInFloodGate,
    TimeProvider timeProvider,
    ILogger<TelegramSignInCompletion> logger)
{
    private static readonly SubmitTelegramSignInOutcome Unavailable = new(SubmitTelegramSignInResult.TelegramUnavailable);
    private static readonly SubmitTelegramSignInOutcome SessionMayRemain = new(SubmitTelegramSignInResult.SessionMayRemain);
    private static readonly SubmitTelegramSignInOutcome UnknownSignIn = new(SubmitTelegramSignInResult.UnknownSignIn);

    public async Task<SubmitTelegramSignInOutcome> CompleteAsync(PendingTelegramSignIn pending)
    {
        var (outcome, stored) = await StoreAuthorizedAsync(pending);
        if (outcome.Completed is { } completed && stored is { } written)
        {
            await KeepSessionSavedAfterDisposalAsync(pending, completed.AccountId, written);
        }

        return outcome;
    }

    /// <summary>
    /// Ends a sign-in that may already be authorized without storing it: logs its session out (best effort), then ends it.
    /// </summary>
    /// <returns>True when the log-out was confirmed (Telegram ended the session, or answered that the key was never signed in);
    /// false when the session may remain</returns>
    public async Task<bool> AbandonAsync(PendingTelegramSignIn pending)
    {
        var loggedOut = await LogOutQuietlyAsync(pending);
        await EndAsync(pending);
        return loggedOut;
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

    private async Task<(SubmitTelegramSignInOutcome Outcome, TelegramWrittenSession? Stored)> StoreAuthorizedAsync(PendingTelegramSignIn pending)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds), timeProvider);
        try
        {
            var self = await pending.Connection.GetSelfAsync(timeout.Token);
            if (pending.Connection.LatestSession is not { Length: > 0 } session)
            {
                logger.LogError("Telegram sign-in {SignInId} has no session to store; its session is ended", pending.Id);
                return (await EndUnstoredAsync(pending, Unavailable), null);
            }

            var protectedSecret = protector.Protect(TelegramStoredSecret.From(pending.ApiHash, session, pending.Id).Serialize());
            if (protectedSecret.Length > FieldLimits.MaxProtectedSecretLength)
            {
                logger.LogError(
                    "Telegram sign-in {SignInId} produced a protected session of {Length} characters, over the limit; its session is ended",
                    pending.Id,
                    protectedSecret.Length);
                return (await EndUnstoredAsync(pending, Unavailable), null);
            }

            var stored = new TelegramWrittenSession(self.UserId.ToString(CultureInfo.InvariantCulture), session, protectedSecret);
            var outcome = pending.AccountId is { } accountId
                ? await RenewAsync(pending, accountId, stored)
                : await CreateAsync(pending, self, stored);
            return (outcome, stored);
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Telegram sign-in {SignInId} could not be completed ({Kind}); its session is ended", pending.Id, exception.Kind);
            if (exception.Kind == TelegramErrorKind.FloodWait)
            {
                signInFloodGate.Close(clock.UtcNow, exception.RetryAfterSeconds);
            }

            return (await EndUnstoredAsync(pending, exception.Kind == TelegramErrorKind.FloodWait
                ? new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.RateLimited, RetryAfterSeconds: exception.RetryAfterSeconds)
                : Unavailable), null);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Telegram sign-in {SignInId} timed out while completing; its session is ended", pending.Id);
            return (await EndUnstoredAsync(pending, Unavailable), null);
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Telegram sign-in {SignInId} failed after Telegram authorized it ({ExceptionType}); its session is ended",
                pending.Id,
                exception.GetType().Name);
            if (!await LogOutQuietlyAsync(pending))
            {
                return (SessionMayRemain, null);
            }

            throw;
        }
        finally
        {
            await EndAsync(pending);
        }
    }

    private async Task KeepSessionSavedAfterDisposalAsync(PendingTelegramSignIn pending, Guid accountId, TelegramWrittenSession stored)
    {
        if (pending.Connection.LatestSession is not { Length: > 0 } latest || latest.AsSpan().SequenceEqual(stored.Bytes))
        {
            return;
        }

        var protectedSecret = protector.Protect(TelegramStoredSecret.From(pending.ApiHash, latest, pending.Id).Serialize());
        if (protectedSecret.Length > FieldLimits.MaxProtectedSecretLength)
        {
            logger.LogError(
                "The Telegram session of source account {AccountId} saved after disposal has {Length} characters, over the limit; the first one is kept",
                accountId,
                protectedSecret.Length);
            return;
        }

        if (!await accounts.SaveRotatedSecretAsync(accountId, stored.ProtectedSecret, protectedSecret, CancellationToken.None))
        {
            logger.LogWarning(
                "The Telegram session of source account {AccountId} saved after disposal was not stored: the secret changed meanwhile", accountId);
        }
    }

    private async Task<SubmitTelegramSignInOutcome> RenewAsync(PendingTelegramSignIn pending, Guid accountId, TelegramWrittenSession stored)
    {
        using var lease = await sessionLock.AcquireAsync(accountId, CancellationToken.None);
        var account = await accounts.FindAsync(accountId, CancellationToken.None);
        if (account is null || !SourceAccountKinds.IsTelegram(account))
        {
            logger.LogWarning("Telegram sign-in for source account {AccountId} ended: the account is gone", accountId);
            return await EndUnstoredAsync(pending, UnknownSignIn);
        }

        if (!string.Equals(account.ExternalUserId, stored.TelegramUserId, StringComparison.Ordinal))
        {
            logger.LogWarning("Telegram sign-in for source account {AccountId} was another Telegram user; nothing changed", accountId);
            return await EndUnstoredAsync(pending, Refused(TelegramSignInRefusal.WrongAccount));
        }

        var write = StillHoldsTheReplacedAuthorization(pending, account)
            ? await WriteRenewalAsync(account, stored)
            : TelegramRenewalWrite.NotWritten;
        if (write == TelegramRenewalWrite.NotWritten)
        {
            logger.LogWarning("Telegram sign-in for source account {AccountId} ended: another sign-in renewed it meanwhile", accountId);
            return await EndUnstoredAsync(pending, Refused(TelegramSignInRefusal.RenewalSuperseded));
        }

        if (write == TelegramRenewalWrite.Unknown)
        {
            logger.LogError(
                "Telegram sign-in for source account {AccountId} ended: whether its session was stored is unknown; neither session is logged out",
                accountId);
            await EndAsync(pending);
            return SessionMayRemain;
        }

        logger.LogInformation("Telegram session of source account {AccountId} was renewed", accountId);
        var remoteLogout = await LogOutReplacedSessionAsync(account);
        await EndAsync(pending);
        return new SubmitTelegramSignInOutcome(
            SubmitTelegramSignInResult.Renewed, new TelegramSignInCompleted(accountId, true, account.DisplayName), RemoteLogout: remoteLogout);
    }

    private async Task<TelegramRenewalWrite> WriteRenewalAsync(SourceAccount account, TelegramWrittenSession stored)
    {
        try
        {
            return await accounts.SaveRenewedTelegramSessionAsync(
                    account.Id, stored.TelegramUserId, account.ProtectedSecret, stored.ProtectedSecret, CancellationToken.None)
                ? TelegramRenewalWrite.Written
                : TelegramRenewalWrite.NotWritten;
        }
        catch (Exception exception)
        {
            SourceAccount? reread;
            try
            {
                reread = await accounts.FindAsync(account.Id, CancellationToken.None);
            }
            catch (Exception rereadFailure)
            {
                logger.LogError(
                    "The renewal write of source account {AccountId} failed ({ExceptionType}) and so did the read after it ({RereadType})",
                    account.Id,
                    exception.GetType().Name,
                    rereadFailure.GetType().Name);
                return TelegramRenewalWrite.Unknown;
            }

            if (reread is not null && string.Equals(reread.ProtectedSecret, stored.ProtectedSecret, StringComparison.Ordinal))
            {
                logger.LogWarning(
                    "The renewal write of source account {AccountId} failed ({ExceptionType}) after it was stored; the renewal goes on",
                    account.Id,
                    exception.GetType().Name);
                return TelegramRenewalWrite.Written;
            }

            throw;
        }
    }

    private async Task<RemoteLogoutResult> LogOutReplacedSessionAsync(SourceAccount replaced)
    {
        try
        {
            return await accountSession.LogOutReplacedSessionAsync(replaced);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "The replaced Telegram session of source account {AccountId} could not be ended ({ExceptionType})",
                replaced.Id,
                exception.GetType().Name);
            return RemoteLogoutResult.Failed;
        }
    }

    private bool StillHoldsTheReplacedAuthorization(PendingTelegramSignIn pending, SourceAccount account)
    {
        if (string.Equals(account.ProtectedSecret, pending.ReplacedProtectedSecret, StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            return TelegramStoredSecret.TryParse(protector.Unprotect(account.ProtectedSecret), out var current)
                && current.AuthorizationId == pending.ReplacedAuthorizationId;
        }
        catch (CryptographicException)
        {
            logger.LogWarning("The stored secret of source account {AccountId} cannot be decrypted", account.Id);
            return false;
        }
    }

    private async Task<SubmitTelegramSignInOutcome> CreateAsync(PendingTelegramSignIn pending, TelegramSelf self, TelegramWrittenSession stored)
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
            ProtectedSecret = stored.ProtectedSecret,
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = true,
            IconKey = pending.IconKey,
            ExternalUserId = stored.TelegramUserId,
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
            logger.LogWarning("Telegram account was not created: {Refusal}", TelegramSignInRefusal.AccountAlreadyExists);
            return await EndUnstoredAsync(pending, Refused(TelegramSignInRefusal.AccountAlreadyExists));
        }

        logger.LogInformation("Telegram source account {AccountId} was created", account.Id);
        return new SubmitTelegramSignInOutcome(
            SubmitTelegramSignInResult.Created, new TelegramSignInCompleted(account.Id, false, account.DisplayName));
    }

    private async Task<SubmitTelegramSignInOutcome> EndUnstoredAsync(PendingTelegramSignIn pending, SubmitTelegramSignInOutcome outcome) =>
        await LogOutQuietlyAsync(pending) ? outcome : SessionMayRemain;

    private async Task<bool> LogOutQuietlyAsync(PendingTelegramSignIn pending)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramDefaults.LogOutTimeoutSeconds), timeProvider);
        try
        {
            await pending.Connection.LogOutAsync(timeout.Token);
            return true;
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.SignInRequired)
        {
            logger.LogInformation("The new Telegram session of sign-in {SignInId} was not signed in; nothing to log out", pending.Id);
            return true;
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.FloodWait)
        {
            logger.LogWarning("The new Telegram session of sign-in {SignInId} could not be logged out ({Kind}); it may remain", pending.Id, exception.Kind);
            signInFloodGate.Close(clock.UtcNow, exception.RetryAfterSeconds);
            return false;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "The new Telegram session of sign-in {SignInId} could not be logged out ({ExceptionType}); it may remain",
                pending.Id,
                exception.GetType().Name);
            return false;
        }
    }

    private static SubmitTelegramSignInOutcome Refused(TelegramSignInRefusal refusal) =>
        new(SubmitTelegramSignInResult.Refused, Refusal: refusal);

    private static string UserNameOf(TelegramSelf self) =>
        TextSanitizer.CleanName(
            self.PhoneLastDigits.Length > 0
                ? string.Format(CultureInfo.InvariantCulture, TelegramSignInRules.UserNameFormat, self.FirstName, self.PhoneLastDigits)
                : self.FirstName,
            FieldLimits.NameLength);
}
