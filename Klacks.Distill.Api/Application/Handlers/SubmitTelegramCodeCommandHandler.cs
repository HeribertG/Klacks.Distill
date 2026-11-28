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
/// Sends the login code of a waiting Telegram sign-in, one step at a time per sign-in (its gate; a second submission waits and then
/// finds the sign-in ended or in its next state). The clock is read first. An unknown or ended sign-in is unknown; one past its lifetime
/// ends as expired without asking Telegram (also when the lookup swept it); one waiting for the password is the wrong phase. The code
/// call is awaited through <see cref="TelegramAuthorizingCall"/>, not with the request. A wrong code counts a try (the
/// <see cref="TelegramDefaults.MaxCodeTries"/>th ends the sign-in, and no later code reaches Telegram); an expired code, a number without
/// an account and a flood wait end it (a flood wait also closes the process-wide <see cref="ITelegramSignInFloodGate"/>); a timeout or any other failure end it after a log-out of the new session (when that log-out is
/// not confirmed: the session may remain). The two-step password
/// step keeps it; signed in, <see cref="TelegramSignInCompletion"/> finishes it. The code goes straight to Telegram and is kept nowhere.
/// Every outcome carries the sign-in's state as the store holds it after the step.
/// </summary>
/// <param name="store">Holds the waiting sign-ins</param>
/// <param name="completion">Finishes or ends a sign-in</param>
/// <param name="signInFloodGate">Closed by a flood answer</param>
/// <param name="clock">Expiry check</param>
/// <param name="timeProvider">Drives the bounds of the code call</param>
/// <param name="logger">Logs kinds only</param>
public sealed class SubmitTelegramCodeCommandHandler(
    IPendingTelegramSignInStore store,
    TelegramSignInCompletion completion,
    ITelegramSignInFloodGate signInFloodGate,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<SubmitTelegramCodeCommandHandler> logger) : IRequestHandler<SubmitTelegramCodeCommand, SubmitTelegramSignInOutcome>
{
    public async Task<SubmitTelegramSignInOutcome> Handle(SubmitTelegramCodeCommand request, CancellationToken cancellationToken) =>
        await StepAsync(request, cancellationToken) with { State = store.StateOf(request.SignInId) };

    private async Task<SubmitTelegramSignInOutcome> StepAsync(SubmitTelegramCodeCommand request, CancellationToken cancellationToken)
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

            if (pending.Phase != TelegramSignInPhase.CodeRequired)
            {
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.WrongPhase);
            }

            TelegramAuthorizationStep step;
            try
            {
                step = await TelegramAuthorizingCall.AwaitAsync(
                    pending.Connection.SignInAsync(pending.PhoneNumber, pending.PhoneCodeHash, request.Code, CancellationToken.None),
                    timeProvider);
            }
            catch (TelegramCallException exception)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the code was not accepted ({Kind})", pending.Id, exception.Kind);
                return await FailureAsync(pending, exception);
            }
            catch (TelegramCallUnsettledException)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the code call did not settle; its session may remain", pending.Id);
                await completion.AbandonAsync(pending);
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.SessionMayRemain);
            }
            catch (OperationCanceledException)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the code call timed out; its session is ended", pending.Id);
                return await AbandonAsync(pending);
            }

            switch (step)
            {
                case TelegramAuthorizationStep.PasswordRequired:
                    pending.Phase = TelegramSignInPhase.PasswordRequired;
                    return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.PasswordRequired);
                case TelegramAuthorizationStep.SignUpRequired:
                    logger.LogWarning("Telegram sign-in {SignInId} was refused: {Refusal}", pending.Id, TelegramSignInRefusal.NotRegistered);
                    await completion.EndAsync(pending);
                    return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Refused, Refusal: TelegramSignInRefusal.NotRegistered);
                default:
                    return await completion.CompleteAsync(pending);
            }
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
            case TelegramErrorKind.CodeInvalid:
                pending.CodeTries++;
                if (pending.CodeTries >= TelegramDefaults.MaxCodeTries)
                {
                    await completion.EndAsync(pending);
                }

                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Refused, Refusal: TelegramSignInRefusal.CodeInvalid);
            case TelegramErrorKind.CodeExpired:
                await completion.EndAsync(pending);
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Expired);
            case TelegramErrorKind.NotRegistered:
                await completion.EndAsync(pending);
                return new SubmitTelegramSignInOutcome(SubmitTelegramSignInResult.Refused, Refusal: TelegramSignInRefusal.NotRegistered);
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
