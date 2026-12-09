// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts a Telegram sign-in (design 4.2). A given name that is empty after <see cref="AccountDisplayNameRule"/> is refused first; then
/// the clock is read (an invalid time zone fails before anything is sent), the api_id and api_hash are taken from the input or, for a
/// renewal, from the stored account (an unknown account, one that is not Telegram, or a stored secret that cannot be read stop here),
/// then, while a flood wait Telegram answered to any sign-in call still runs (<see cref="ITelegramSignInFloodGate"/>), the start is
/// rate-limited with the seconds left and nothing is reserved or sent; otherwise a place in the store is reserved (two waiting at most, and none while the same account already has a sign-in reserved or waiting:
/// then the start is refused as already renewing) before Telegram is asked; a failure before the sign-in is held gives the place back.
/// The new sign-in is held from then on under its
/// own gate, so every way out ends it through <see cref="TelegramSignInCompletion"/>: the code request is awaited through
/// <see cref="TelegramAuthorizingCall"/> (its own bound and a settle wait after a timeout), never by the request (only connecting is). A
/// connection that fails or is cut off ends it without a log-out (nothing was sent yet); a refusal or a flood wait of the code request
/// ends it (nothing was authorized); a timeout or any other failure of the code request ends it after a log-out of the new session (in
/// case Telegram authorized it), and when that log-out is not confirmed the start answers that a session may remain. A number
/// that must set up a login e-mail first is refused (Distill never sends an e-mail verification). When Telegram answers the code
/// request with a finished authorization, the sign-in is completed at once, as after a correct code. Nothing of the input is logged.
/// </summary>
/// <param name="accounts">Reads the account to renew</param>
/// <param name="connections">Opens the sign-in connection</param>
/// <param name="store">Holds the waiting sign-in</param>
/// <param name="completion">Completes an already authorized sign-in and ends a failed one</param>
/// <param name="protector">Decrypts the stored api_hash of an account to renew</param>
/// <param name="signInFloodGate">Refuses a start while a flood wait of a sign-in runs; a flood answer closes it</param>
/// <param name="clock">Expiry and code time</param>
/// <param name="timeProvider">Drives the bounds of the code request</param>
/// <param name="logger">Logs the result kind</param>
public sealed class StartTelegramSignInCommandHandler(
    ISourceAccountRepository accounts,
    ITelegramConnectionFactory connections,
    IPendingTelegramSignInStore store,
    TelegramSignInCompletion completion,
    ISecretProtector protector,
    ITelegramSignInFloodGate signInFloodGate,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<StartTelegramSignInCommandHandler> logger) : IRequestHandler<StartTelegramSignInCommand, StartTelegramSignInOutcome>
{
    public async Task<StartTelegramSignInOutcome> Handle(StartTelegramSignInCommand request, CancellationToken cancellationToken)
    {
        var requestedName = request.AccountId is null ? request.Input?.DisplayName : null;
        var displayName = AccountDisplayNameRule.Normalize(requestedName);
        if (!string.IsNullOrWhiteSpace(requestedName) && displayName.Length == 0)
        {
            logger.LogWarning("Telegram sign-in did not start: {Result}", StartTelegramSignInResult.InvalidName);
            return new StartTelegramSignInOutcome(StartTelegramSignInResult.InvalidName);
        }

        var now = clock.UtcNow;
        var (credentials, failure) = await CredentialsOfAsync(request, cancellationToken);
        if (credentials is not { } found)
        {
            return failure!;
        }

        if (signInFloodGate.ClosedUntil(now) is { } closedUntil)
        {
            logger.LogWarning("Telegram sign-in did not start: {Result} (a flood wait of a sign-in still runs)", StartTelegramSignInResult.RateLimited);
            return new StartTelegramSignInOutcome(
                StartTelegramSignInResult.RateLimited, RetryAfterSeconds: (int)Math.Ceiling((closedUntil - now).TotalSeconds));
        }

        var reservation = store.TryReserve(now, request.AccountId);
        if (reservation != TelegramSignInReservation.Reserved)
        {
            var refused = reservation == TelegramSignInReservation.AccountBusy
                ? StartTelegramSignInResult.AlreadyRenewing
                : StartTelegramSignInResult.TooManyPending;
            logger.LogWarning("Telegram sign-in did not start: {Result}", refused);
            return new StartTelegramSignInOutcome(refused);
        }

        var signInId = Guid.NewGuid();
        PendingTelegramSignIn pending;
        var added = false;
        try
        {
            pending = new PendingTelegramSignIn
            {
                Id = signInId,
                Connection = connections.Create(new TelegramConnectionRequest(
                    signInId, found.ApiId, found.ApiHash, null, TelegramConnectionPurpose.SignIn, NotificationReadMode.None, selfUserId: 0)),
                ApiId = found.ApiId,
                ApiHash = found.ApiHash,
                PhoneNumber = TelegramSignInRules.NormalizePhoneNumber(request.PhoneNumber),
                DisplayName = displayName.Length > 0 ? displayName : TelegramDefaults.DefaultDisplayName,
                IconKey = request.AccountId is null ? request.Input?.IconKey : null,
                AccountId = request.AccountId,
                ReplacedProtectedSecret = found.ReplacedProtectedSecret,
                ReplacedAuthorizationId = found.ReplacedAuthorizationId,
                ExpiresUtc = now.AddSeconds(TelegramDefaults.SignInLifetimeSeconds),
                CodeSentUtc = now,
                Phase = TelegramSignInPhase.CodeRequired,
            };
            store.AddReserved(pending);
            added = true;
        }
        finally
        {
            if (!added)
            {
                store.ReleaseReservation(request.AccountId);
            }
        }

        await pending.Gate.WaitAsync(CancellationToken.None);
        var kept = false;
        try
        {
            var outcome = await RequestCodeAsync(pending, cancellationToken);
            kept = outcome.Result == StartTelegramSignInResult.Started;
            return outcome;
        }
        finally
        {
            if (!kept)
            {
                await completion.EndAsync(pending);
            }

            pending.Gate.Release();
        }
    }

    private async Task<StartTelegramSignInOutcome> RequestCodeAsync(PendingTelegramSignIn pending, CancellationToken cancellationToken)
    {
        try
        {
            await pending.Connection.ConnectAsync(cancellationToken);
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Telegram sign-in could not connect: {Kind}", exception.Kind);
            CloseFloodGateOn(exception);
            return Failure(exception);
        }

        TelegramSentCode sent;
        try
        {
            sent = await TelegramAuthorizingCall.AwaitAsync(
                pending.Connection.SendCodeAsync(pending.PhoneNumber, CancellationToken.None), timeProvider);
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Telegram sign-in could not be started: {Kind}", exception.Kind);
            CloseFloodGateOn(exception);
            var outcome = Failure(exception);
            return outcome.Result == StartTelegramSignInResult.TelegramUnavailable ? await AbandonAsync(pending) : outcome;
        }
        catch (TelegramCallUnsettledException)
        {
            logger.LogWarning("Telegram sign-in could not be started: the code request did not settle; its session may remain");
            await completion.AbandonAsync(pending);
            return new StartTelegramSignInOutcome(StartTelegramSignInResult.SessionMayRemain);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Telegram sign-in could not be started: the code request timed out");
            return await AbandonAsync(pending);
        }

        if (sent.AlreadyAuthorized)
        {
            logger.LogInformation("Telegram sign-in {SignInId} was authorized by the code request itself", pending.Id);
            return new StartTelegramSignInOutcome(StartTelegramSignInResult.Completed, Completion: await completion.CompleteAsync(pending));
        }

        if (sent.EmailSetupRequired)
        {
            logger.LogWarning("Telegram sign-in was refused: {Refusal}", TelegramSignInRefusal.EmailLoginRequired);
            return Refused(TelegramSignInRefusal.EmailLoginRequired);
        }

        pending.PhoneCodeHash = sent.PhoneCodeHash;
        logger.LogInformation(
            "Telegram sign-in {SignInId} is waiting for its code, sent by {Delivery} ({CodeType}, next {NextCodeType})",
            pending.Id, sent.Delivery, sent.CodeType, sent.NextCodeType);
        return new StartTelegramSignInOutcome(
            StartTelegramSignInResult.Started,
            new TelegramSignInStarted(pending.Id, sent.Delivery, pending.ExpiresUtc, TelegramDefaults.CodeResendAfterSeconds));
    }

    private async Task<(
            (int ApiId, string ApiHash, string? ReplacedProtectedSecret, Guid? ReplacedAuthorizationId)? Credentials,
            StartTelegramSignInOutcome? Failure)>
        CredentialsOfAsync(StartTelegramSignInCommand request, CancellationToken cancellationToken)
    {
        if (request.AccountId is not { } accountId)
        {
            return int.TryParse(request.Input?.ApiId, NumberStyles.None, CultureInfo.InvariantCulture, out var apiId) && apiId > 0
                ? ((apiId, request.Input!.ApiHash, null, null), null)
                : (null, Refused(TelegramSignInRefusal.ApiCredentialsInvalid));
        }

        var account = await accounts.FindAsync(accountId, cancellationToken);
        if (account is null)
        {
            return (null, new StartTelegramSignInOutcome(StartTelegramSignInResult.UnknownAccount));
        }

        if (!SourceAccountKinds.IsTelegram(account) || account.TelegramApiId is not > 0)
        {
            return (null, new StartTelegramSignInOutcome(StartTelegramSignInResult.NotTelegramAccount));
        }

        try
        {
            return TelegramStoredSecret.TryParse(protector.Unprotect(account.ProtectedSecret), out var secret)
                ? ((account.TelegramApiId.Value, secret.ApiHash, account.ProtectedSecret, secret.AuthorizationId), null)
                : (null, Refused(TelegramSignInRefusal.ApiCredentialsInvalid));
        }
        catch (CryptographicException)
        {
            logger.LogWarning("The stored secret of source account {AccountId} cannot be decrypted", accountId);
            return (null, Refused(TelegramSignInRefusal.ApiCredentialsInvalid));
        }
    }

    private void CloseFloodGateOn(TelegramCallException exception)
    {
        if (exception.Kind == TelegramErrorKind.FloodWait)
        {
            signInFloodGate.Close(clock.UtcNow, exception.RetryAfterSeconds);
        }
    }

    private async Task<StartTelegramSignInOutcome> AbandonAsync(PendingTelegramSignIn pending) =>
        new(await completion.AbandonAsync(pending) ? StartTelegramSignInResult.TelegramUnavailable : StartTelegramSignInResult.SessionMayRemain);

    private static StartTelegramSignInOutcome Refused(TelegramSignInRefusal refusal) =>
        new(StartTelegramSignInResult.Refused, Refusal: refusal);

    private static StartTelegramSignInOutcome Failure(TelegramCallException exception) => exception.Kind switch
    {
        TelegramErrorKind.ApiCredentialsInvalid => Refused(TelegramSignInRefusal.ApiCredentialsInvalid),
        TelegramErrorKind.ApiIdPublished => Refused(TelegramSignInRefusal.ApiIdPublished),
        TelegramErrorKind.PhoneNumberInvalid => Refused(TelegramSignInRefusal.PhoneNumberInvalid),
        TelegramErrorKind.PhoneNumberBanned => Refused(TelegramSignInRefusal.PhoneNumberBanned),
        TelegramErrorKind.NotRegistered => Refused(TelegramSignInRefusal.NotRegistered),
        TelegramErrorKind.FloodWait => new StartTelegramSignInOutcome(
            StartTelegramSignInResult.RateLimited, RetryAfterSeconds: exception.RetryAfterSeconds),
        _ => new StartTelegramSignInOutcome(StartTelegramSignInResult.TelegramUnavailable),
    };
}
