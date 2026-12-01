// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Uses the stored session of a Telegram account outside a pass, always under the account's session lock (decision D26) and always
/// with the account as it is stored once the lock is held, so a session a pass rotated meanwhile is the one used. The connection test
/// (design 7.4) opens one connection with the purpose Test and reads only the own user: Connected without a message count when it is
/// the stored Telegram user, Failed for another user; a lost or unreadable session (also one the library cannot load, which shows on
/// the first call) flags the account as needing a new sign-in, conditionally on the secret it used (a renewal meanwhile wins and the
/// test then reports Failed); a flood wait and an unreachable Telegram have their own kinds and flag nothing; a refused request is
/// Failed; the last error is left as it is. While the account's flood gate (<see cref="ITelegramFloodGate"/>, the one a pass consults)
/// is closed, the test answers a flood wait without any Telegram call (after the checks that need no call: gone, not Telegram, no
/// usable session); a flood answer to a test, a removal or the log-out of a replaced session closes that gate. The removal never
/// consults the gate, so deleting stays possible: it tries its log-out once and reports Failed on a flood wait. Connecting and reading
/// the own user in a test are bounded by <see cref="TelegramDefaults.ConnectionTestTimeoutSeconds"/> together with the request's token, so
/// a Telegram that does not answer holds the account lock no longer than that: past the limit the test answers TelegramUnreachable (a
/// request dropped by the caller still ends as cancelled). The removal ends the
/// account's own Telegram session first (purpose Removal, at most
/// <see cref="TelegramDefaults.LogOutTimeoutSeconds"/>; an account that needs a new sign-in or has no readable session is not
/// contacted) and then removes the rows while still holding the lock, so no waiting pass connects with the ended session. Only the
/// wait for the lock follows the caller's token: once the lock is held, the log-out is bounded by its own time limit and the rows are
/// removed whatever happened, so a dropped request never leaves an account behind whose session was already ended. A renewal ends the
/// session it replaced the same way (<see cref="LogOutReplacedSessionAsync"/>, under the lock the renewal holds). A session the
/// library rotated during the test is kept by <see cref="TelegramSessionKeeper"/>, read after the connection is disposed. Log lines
/// carry the account id and kinds only.
/// </summary>
/// <param name="accounts">Re-reads the account, flags a lost session and removes the rows</param>
/// <param name="credentials">Decrypts the stored secret</param>
/// <param name="connections">Opens the connection</param>
/// <param name="sessionLock">One user of a session at a time</param>
/// <param name="floodGate">Skips the test of an account while a flood wait runs; a flood answer closes it</param>
/// <param name="keeper">Keeps a rotated session</param>
/// <param name="timeProvider">"Now" for the flood gate; drives the limits of the test and of the log-out</param>
/// <param name="logger">Logs kinds</param>
public sealed class TelegramAccountSession(
    ISourceAccountRepository accounts,
    IMailboxCredentialResolver credentials,
    ITelegramConnectionFactory connections,
    ITelegramSessionLock sessionLock,
    ITelegramFloodGate floodGate,
    TelegramSessionKeeper keeper,
    TimeProvider timeProvider,
    ILogger<TelegramAccountSession> logger)
{
    /// <returns>The test result, or null when the account no longer exists</returns>
    public async Task<SourceConnectionTestResult?> TestAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var lease = await sessionLock.AcquireAsync(accountId, cancellationToken);
        var account = await accounts.FindAsync(accountId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        if (!SourceAccountKinds.IsTelegram(account))
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }

        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return SourceConnectionTestResult.Failure(resolution.Status == MailboxCredentialStatus.SignInRequired
                ? SourceConnectionTestKind.SignInRequired
                : SourceConnectionTestKind.Failed);
        }

        if (!TelegramStoredSecret.TryParse(credential.Secret, out var secret))
        {
            logger.LogWarning("The stored Telegram session of source account {AccountId} cannot be read", account.Id);
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
        }

        if (account.TelegramApiId is not { } apiId
            || !long.TryParse(account.ExternalUserId, NumberStyles.None, CultureInfo.InvariantCulture, out var selfId))
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }

        if (floodGate.ClosedUntil(account.Id, timeProvider.GetUtcNow().UtcDateTime) is not null)
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.TelegramFloodWait);
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramDefaults.ConnectionTestTimeoutSeconds), timeProvider);
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var connection = connections.Create(new TelegramConnectionRequest(
            account.Id, apiId, secret.ApiHash, secret.Session, TelegramConnectionPurpose.Test, NotificationReadMode.None, selfId));
        try
        {
            await connection.ConnectAsync(bounded.Token);
            var self = await connection.GetSelfAsync(bounded.Token);
            if (self.UserId == selfId)
            {
                return SourceConnectionTestResult.ConnectedWithoutCount();
            }

            logger.LogWarning("The Telegram session of source account {AccountId} belongs to another Telegram user", account.Id);
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Connection test of Telegram source account {AccountId} failed: {Kind}", account.Id, exception.Kind);
            CloseFloodGateOn(account.Id, exception);
            return exception.Kind == TelegramErrorKind.SignInRequired
                ? await FlagLostSessionAsync(account)
                : SourceConnectionTestResult.Failure(KindOf(exception.Kind));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Connection test of Telegram source account {AccountId} got no answer in time", account.Id);
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.TelegramUnreachable);
        }
        finally
        {
            await connection.DisposeAsync();
            await keeper.SaveAsync(account, secret, connection.LatestSession);
        }
    }

    /// <returns>Whether the account was removed and whether its Telegram session was ended first</returns>
    public async Task<DeleteSourceAccountOutcome> LogOutAndRemoveAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using var lease = await sessionLock.AcquireAsync(accountId, cancellationToken);
        var account = await accounts.FindAsync(accountId, CancellationToken.None);
        if (account is null)
        {
            return new DeleteSourceAccountOutcome(false, RemoteLogoutResult.NotNeeded);
        }

        var remoteLogout = SourceAccountKinds.IsTelegram(account) ? await LogOutAsync(account) : RemoteLogoutResult.NotNeeded;
        var removed = await accounts.RemoveAsync(accountId, CancellationToken.None);
        return new DeleteSourceAccountOutcome(removed, removed ? remoteLogout : RemoteLogoutResult.NotNeeded);
    }

    /// <summary>
    /// Ends the session a renewal has just replaced, once, best effort, in the same way as the removal ends a session. The caller
    /// holds the account's session lock across its renewal write and this call, and passes the account as it read it under that lock
    /// before the write (the old secret and the old "needs sign-in" flag). A flagged account or an unreadable old secret is not
    /// contacted and reports Failed: a flag may also come from bytes the library could not load, so Distill cannot know that the old
    /// session is gone.
    /// </summary>
    /// <param name="replaced">The account with the replaced secret</param>
    public Task<RemoteLogoutResult> LogOutReplacedSessionAsync(SourceAccount replaced) => LogOutAsync(replaced);

    private async Task<RemoteLogoutResult> LogOutAsync(SourceAccount account)
    {
        var resolution = await credentials.ResolveAsync(account, CancellationToken.None);
        if (resolution.Credential is not { } credential || !TelegramStoredSecret.TryParse(credential.Secret, out var secret)
            || account.TelegramApiId is not { } apiId)
        {
            logger.LogWarning("Source account {AccountId} has no usable Telegram session to end", account.Id);
            return RemoteLogoutResult.Failed;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramDefaults.LogOutTimeoutSeconds), timeProvider);
        var connection = connections.Create(new TelegramConnectionRequest(
            account.Id, apiId, secret.ApiHash, secret.Session, TelegramConnectionPurpose.Removal, NotificationReadMode.None, 0));
        try
        {
            await connection.ConnectAsync(timeout.Token);
            await connection.LogOutAsync(timeout.Token);
            logger.LogInformation("Telegram session of source account {AccountId} was ended", account.Id);
            return RemoteLogoutResult.Done;
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Telegram session of source account {AccountId} could not be ended: {Kind}", account.Id, exception.Kind);
            CloseFloodGateOn(account.Id, exception);
            return RemoteLogoutResult.Failed;
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Telegram session of source account {AccountId} could not be ended in time", account.Id);
            return RemoteLogoutResult.Failed;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Telegram session of source account {AccountId} could not be ended ({ExceptionType})",
                account.Id,
                exception.GetType().Name);
            return RemoteLogoutResult.Failed;
        }
        finally
        {
            await connection.DisposeAsync();
        }
    }

    private async Task<SourceConnectionTestResult> FlagLostSessionAsync(SourceAccount account)
    {
        if (await accounts.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, CancellationToken.None))
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
        }

        logger.LogWarning("The stored secret of source account {AccountId} changed during the connection test; nothing was flagged", account.Id);
        return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
    }

    private void CloseFloodGateOn(Guid accountId, TelegramCallException exception)
    {
        if (exception.Kind == TelegramErrorKind.FloodWait)
        {
            floodGate.Close(
                accountId,
                timeProvider.GetUtcNow().UtcDateTime.AddSeconds(exception.RetryAfterSeconds ?? TelegramDefaults.DefaultFloodWaitSeconds));
        }
    }

    private static SourceConnectionTestKind KindOf(TelegramErrorKind kind) => kind switch
    {
        TelegramErrorKind.FloodWait => SourceConnectionTestKind.TelegramFloodWait,
        TelegramErrorKind.MethodRefused => SourceConnectionTestKind.Failed,
        _ => SourceConnectionTestKind.TelegramUnreachable,
    };
}
