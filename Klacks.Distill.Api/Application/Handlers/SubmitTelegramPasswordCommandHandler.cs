// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Sends the two-step password of a waiting Telegram sign-in that is in the password phase (otherwise: the wrong phase, nothing sent),
/// one step at a time per sign-in. The clock is read first; one past its lifetime ends as expired without asking Telegram. The password
/// call is awaited through <see cref="TelegramAuthorizingCall"/>, not with the request. A wrong password counts a try (the
/// <see cref="TelegramDefaults.MaxPasswordTries"/>th ends the sign-in, and no later password reaches Telegram); a flood wait ends it
/// and closes the process-wide <see cref="ITelegramSignInFloodGate"/>;
/// a timeout or any other failure end it after a log-out of the new session (when that log-out is not confirmed: the session may
/// remain); signed in, <see cref="TelegramSignInCompletion"/>
/// finishes it. The password goes straight to the SRP check and is kept nowhere. Every outcome carries the sign-in's state as the store
/// holds it after the step.
/// </summary>
/// <param name="store">Holds the waiting sign-ins</param>
/// <param name="completion">Finishes or ends a sign-in</param>
/// <param name="signInFloodGate">Closed by a flood answer</param>
/// <param name="clock">Expiry check</param>
/// <param name="timeProvider">Drives the bounds of the password call</param>
/// <param name="logger">Logs kinds only</param>
public sealed class SubmitTelegramPasswordCommandHandler(
    IPendingTelegramSignInStore store,
    TelegramSignInCompletion completion,
    ITelegramSignInFloodGate signInFloodGate,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<SubmitTelegramPasswordCommandHandler> logger) : IRequestHandler<SubmitTelegramPasswordCommand, SubmitTelegramSignInOutcome>
{
    public async Task<SubmitTelegramSignInOutcome> Handle(SubmitTelegramPasswordCommand request, CancellationToken cancellationToken) =>
        await StepAsync(request, cancellationToken) with { State = store.StateOf(request.SignInId) };

    private async Task<SubmitTelegramSignInOutcome> StepAsync(SubmitTelegramPasswordCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (store.Find(request.SignInId, now, out var expired) is not { } pending)
        {
            return new SubmitTelegramSignInOutcome(expired ? SubmitTelegramSignInResult.Expired : SubmitTelegramSignInResult.UnknownSignIn);
        }

        await pending.Gate.WaitAsync(cancellationToken);
        try
        {
            if (store.Find(pending.Id) is null)
            {
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.UnknownSignIn);
            }

            if (pending.ExpiresUtc <= now)
            {
                await completion.EndAsync(pending);
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Expired);
            }

            if (pending.Phase != TelegramSignInPhase.PasswordRequired)
            {
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.WrongPhase);
            }

            try
            {
                await TelegramAuthorizingCall.AwaitAsync(
                    pending.Connection.CheckPasswordAsync(request.Password, CancellationToken.None), timeProvider);
            }
            catch (TelegramCallException exception)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the password was not accepted ({Kind})", pending.Id, exception.Kind);
                return await FailureAsync(pending, exception);
            }
            catch (TelegramCallUnsettledException)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the password call did not settle; its session may remain", pending.Id);
                await completion.AbandonAsync(pending);
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.SessionMayRemain);
            }
            catch (OperationCanceledException)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the password call timed out; its session is ended", pending.Id);
                return await AbandonAsync(pending);
            }

            return await completion.CompleteAsync(pending);
        }
        finally
        {
            pending.Gate.Release();
        }
    }

    private async Task<SubmitTelegramSignInOutcome> FailureAsync(PendingTelegramSignIn pending, TelegramCallException exception)
    {
        switch (exception.Kind)
        {
            case TelegramErrorKind.PasswordInvalid:
                pending.PasswordTries++;
                if (pending.PasswordTries >= TelegramDefaults.MaxPasswordTries)
                {
                    await completion.EndAsync(pending);
                }

                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Refused, Refusal: TelegramSignInRefusal.PasswordInvalid);
            case TelegramErrorKind.FloodWait:
                signInFloodGate.Close(clock.UtcNow, exception.RetryAfterSeconds);
                await completion.EndAsync(pending);
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.RateLimited, RetryAfterSeconds: exception.RetryAfterSeconds);
            default:
                return await AbandonAsync(pending);
        }
    }

    private async Task<SubmitTelegramSignInOutcome> AbandonAsync(PendingTelegramSignIn pending) =>
        new(await completion.AbandonAsync(pending) ? SubmitTelegramSignInResult.TelegramUnavailable : SubmitTelegramSignInResult.SessionMayRemain);
}
