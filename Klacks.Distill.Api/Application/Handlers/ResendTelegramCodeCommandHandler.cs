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
/// Asks Telegram for a new code of a waiting sign-in in the code phase, not before <see cref="TelegramDefaults.CodeResendAfterSeconds"/>
/// after the last one (then too early, with the seconds left). An unknown, ended or expired sign-in is unknown; one in the password
/// phase is the wrong phase (nothing sent, the sign-in stays). The new code hash replaces the old one. A flood wait is rate-limited,
/// closes the process-wide <see cref="ITelegramSignInFloodGate"/>, and the sign-in stays until it expires. When Telegram has no further
/// way to deliver a code (<see cref="TelegramErrorKind.NoFurtherDelivery"/>), nothing is logged out, the sign-in stays and the code
/// already sent stays valid; that answer is kept on the sign-in, so every later resend of it (in the code phase) answers the same at
/// once, before the spacing check and without a call to Telegram. Any other
/// Telegram failure, a call that times out (awaited through <see cref="TelegramAuthorizingCall"/>) and an answer that unexpectedly
/// authorizes the session end the sign-in after a log-out of the new session, as the start does (Telegram may have authorized the
/// session before the failure; unavailable, and when that log-out is not confirmed: the session may remain): a resend never creates
/// an account. Every outcome carries the sign-in's state as the store holds it after the step.
/// </summary>
/// <param name="store">Holds the waiting sign-ins</param>
/// <param name="completion">Ends a sign-in after a log-out</param>
/// <param name="signInFloodGate">Closed by a flood answer</param>
/// <param name="clock">The resend spacing</param>
/// <param name="timeProvider">Drives the bounds of the resend call</param>
/// <param name="logger">Logs kinds and the way a new code went only</param>
public sealed class ResendTelegramCodeCommandHandler(
    IPendingTelegramSignInStore store,
    TelegramSignInCompletion completion,
    ITelegramSignInFloodGate signInFloodGate,
    IDistillClock clock,
    TimeProvider timeProvider,
    ILogger<ResendTelegramCodeCommandHandler> logger) : IRequestHandler<ResendTelegramCodeCommand, ResendTelegramCodeOutcome>
{
    public async Task<ResendTelegramCodeOutcome> Handle(ResendTelegramCodeCommand request, CancellationToken cancellationToken) =>
        await StepAsync(request, cancellationToken) with { State = store.StateOf(request.SignInId) };

    private async Task<ResendTelegramCodeOutcome> StepAsync(ResendTelegramCodeCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (store.Find(request.SignInId, now, out _) is not { } pending || pending.ExpiresUtc <= now)
        {
            return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.UnknownSignIn);
        }

        await pending.Gate.WaitAsync(cancellationToken);
        try
        {
            if (store.Find(pending.Id) is null)
            {
                return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.UnknownSignIn);
            }

            if (pending.Phase != TelegramSignInPhase.CodeRequired)
            {
                return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.WrongPhase);
            }

            if (pending.NoFurtherDelivery)
            {
                return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.NoFurtherDelivery);
            }

            var allowedFrom = pending.CodeSentUtc.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
            if (now < allowedFrom)
            {
                return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.TooEarly, (int)Math.Ceiling((allowedFrom - now).TotalSeconds));
            }

            return await ResendAsync(pending, now);
        }
        finally
        {
            pending.Gate.Release();
        }
    }

    private async Task<ResendTelegramCodeOutcome> ResendAsync(PendingTelegramSignIn pending, DateTime now)
    {
        try
        {
            var sent = await TelegramAuthorizingCall.AwaitAsync(
                pending.Connection.ResendCodeAsync(pending.PhoneNumber, pending.PhoneCodeHash, CancellationToken.None), timeProvider);
            if (sent.AlreadyAuthorized)
            {
                logger.LogWarning("Telegram sign-in {SignInId}: the resend authorized the session; it is ended", pending.Id);
                return await AbandonAsync(pending);
            }

            pending.PhoneCodeHash = sent.PhoneCodeHash;
            pending.CodeSentUtc = now;
            logger.LogInformation(
                "Telegram sign-in {SignInId}: code resent by {Delivery} ({CodeType}, next {NextCodeType})",
                pending.Id, sent.Delivery, sent.CodeType, sent.NextCodeType);
            return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.Resent);
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.FloodWait)
        {
            logger.LogWarning("Telegram sign-in {SignInId}: no new code ({Kind})", pending.Id, exception.Kind);
            signInFloodGate.Close(clock.UtcNow, exception.RetryAfterSeconds);
            return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.RateLimited, exception.RetryAfterSeconds);
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.NoFurtherDelivery)
        {
            logger.LogWarning("Telegram sign-in {SignInId}: no new code ({Kind}); the sign-in stays", pending.Id, exception.Kind);
            pending.NoFurtherDelivery = true;
            return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.NoFurtherDelivery);
        }
        catch (TelegramCallException exception)
        {
            logger.LogWarning("Telegram sign-in {SignInId}: no new code ({Kind}); its session is ended", pending.Id, exception.Kind);
            return await AbandonAsync(pending);
        }
        catch (TelegramCallUnsettledException)
        {
            logger.LogWarning("Telegram sign-in {SignInId}: the resend did not settle; its session may remain", pending.Id);
            await completion.AbandonAsync(pending);
            return new ResendTelegramCodeOutcome(ResendTelegramCodeResult.SessionMayRemain);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Telegram sign-in {SignInId}: the resend timed out; its session is ended", pending.Id);
            return await AbandonAsync(pending);
        }
    }

    private async Task<ResendTelegramCodeOutcome> AbandonAsync(PendingTelegramSignIn pending) =>
        new(await completion.AbandonAsync(pending) ? ResendTelegramCodeResult.TelegramUnavailable : ResendTelegramCodeResult.SessionMayRemain);
}
