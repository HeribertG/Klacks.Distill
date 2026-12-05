// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Checks the owner password under the persistent brake of the password way (the whole way and the client address,
/// <see cref="AuthThrottleCounters.ForPassword"/>) and opens a new server-side session for this device. A locked attempt is refused
/// before the password is looked at, and nothing is counted or logged for it. A wrong password is written to the sign-in log, with one
/// more row for every counter it locked; a success removes the counters of the way and is logged with its new session. The session is
/// opened only while the hash the password was checked against is still stored: a password change that committed in between wins, the
/// sign-in answers "wrong password", and the counters stay (they are removed only after the session is open). The whole password way
/// escalates only in the internet mode. A correct password in an old hash format is re-hashed and saved afterwards, but only over the
/// hash it was checked against. A sign-in that came with a still valid cookie ends that cookie's session, so it takes no second slot.
/// </summary>
/// <param name="repository">Reads the owner row, saves a re-hash</param>
/// <param name="hasher">Checks the password</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="time">The moment of the attempt</param>
/// <param name="deployment">The deployment mode, which picks the rule of the whole password way</param>
/// <param name="sessions">Opens the session</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class LoginOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    IAuthThrottleRepository throttle,
    TimeProvider time,
    IOptions<DeploymentOptions> deployment,
    OwnerSessionIssuer sessions,
    SignInEventRecorder events,
    ILogger<LoginOwnerCommandHandler> logger) : IRequestHandler<LoginOwnerCommand, OwnerLoginOutcome>
{
    public async Task<OwnerLoginOutcome> Handle(LoginOwnerCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new OwnerLoginOutcome(OwnerLoginResult.SetupRequired, null, null);
        }

        var counters = AuthThrottleCounters.ForPassword(request.Device.Ip, deployment.Value.Mode);
        var reservation = await throttle.ReserveAsync(counters, time.GetUtcNow().UtcDateTime, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            logger.LogWarning("Owner sign-in refused: locked after too many wrong passwords");
            return new OwnerLoginOutcome(OwnerLoginResult.Locked, null, retryAfter);
        }

        var check = hasher.Verify(owner.PasswordHash, request.Password);
        if (check == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner sign-in refused: wrong password");
            await events.RecordFailureAsync(SignInEventKind.SignIn, OwnerAuthMethod.Password, request.Device, null, reservation);
            return new OwnerLoginOutcome(OwnerLoginResult.WrongPassword, null, null);
        }

        var opened = await sessions.OpenAsync(owner.PasswordHash, OwnerAuthMethod.Password, request.Device, request.ReplacedSessionId, cancellationToken);
        if (opened is null)
        {
            logger.LogWarning("Owner sign-in refused: the password was changed meanwhile");
            await events.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Failed, OwnerAuthMethod.Password, request.Device, null);
            return new OwnerLoginOutcome(OwnerLoginResult.WrongPassword, null, null);
        }

        await throttle.ClearAsync(counters, cancellationToken);
        if (check == OwnerPasswordCheck.CorrectRehashNeeded
            && !await repository.SavePasswordHashAsync(owner.PasswordHash, hasher.Hash(request.Password), cancellationToken))
        {
            logger.LogInformation("Owner password re-hash skipped: the password was changed meanwhile");
        }

        logger.LogInformation("Owner signed in");
        await events.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password, request.Device, opened.Id);
        return new OwnerLoginOutcome(OwnerLoginResult.SignedIn, opened.PlainToken, null);
    }
}
