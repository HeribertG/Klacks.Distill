// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// Runs the Misskey MiAuth authorisation in Distill's backend. <see cref="StartAsync"/> refuses a host that is not normalised and a
/// fourth pending attempt before contacting the server, then probes the server (<see cref="MisskeyApiClient.ProbeAsync"/>), makes a
/// fresh lower-case UUID v4 session, keeps the attempt in <see cref="MisskeyAuthorisationStore"/> and returns the consent address
/// built only from the normalised host, the session and fixed values (application name and exactly
/// <see cref="MisskeyDefaults.RequestedPermissions"/>; no callback, no icon). <see cref="PollAsync"/> asks the server at most once per
/// <see cref="MisskeyDefaults.PollIntervalSeconds"/> and attempt, and never twice at once. Until the token arrives it checks the
/// session: <c>ok: false</c> stays pending (a refusal looks the same, so only the deadline ends it, as expired), a rate limit waits,
/// any other failure stays pending and ends as failed when it is still failing at the deadline. The check hands the token out only
/// once, so it runs with <see cref="CancellationToken.None"/> (bounded by the client's timeout): a poll the caller abandons can never
/// lose a token the server already gave away. The token is protected at once and kept only protected, with the identity of the check
/// answer; in the same poll and from then on, only the token probe (<see cref="IMisskeyTokenProbe"/>) is asked: ok hands the attempt
/// on exactly once as <see cref="MisskeyPollOutcome.Authorised"/> (it then waits for <see cref="Complete"/>), a missing permission
/// and a refused token end it, a rate limit or an unavailable server retries only the probe until the deadline (then failed). The
/// deadline is reported by the first poll after it, within the store's grace. Log
/// lines carry the attempt id and states only, never the host, the session, the token, a name or a user.
/// </summary>
/// <param name="client">The read-only Misskey client (meta and check routes, both tokenless)</param>
/// <param name="store">The pending attempts</param>
/// <param name="tokenProbe">Proves a new token reads notifications</param>
/// <param name="protector">Protects the fetched token</param>
/// <param name="clock">UTC now for the start</param>
/// <param name="logger">Logs states without content</param>
public sealed class MisskeyAuthorisationService(
    MisskeyApiClient client,
    MisskeyAuthorisationStore store,
    IMisskeyTokenProbe tokenProbe,
    ISecretProtector protector,
    IDistillClock clock,
    ILogger<MisskeyAuthorisationService> logger) : IMisskeyAuthorisation
{
    private const string AuthorizeUrlFormat = "https://{0}/miauth/{1}?name={2}&permission={3}";
    private const string SessionFormat = "D";

    public async Task<MisskeyAuthorisationStart> StartAsync(
        string host, MisskeyAuthorisationOptions options, Guid? renewAccountId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (!MastodonApiPaths.IsNormalisedHost(host))
        {
            return new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.InvalidServer);
        }

        if (!store.TryReserve(now))
        {
            return new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.TooManyPending);
        }

        var committed = false;
        try
        {
            var probe = await client.ProbeAsync(host, cancellationToken);
            if (probe.Kind != MisskeyProbeKind.Ok)
            {
                logger.LogInformation("A Misskey authorisation did not start: {Kind}", probe.Kind);
                return new MisskeyAuthorisationStart(StartResultOf(probe.Kind), RetryAfterSeconds: probe.RetryAfterSeconds);
            }

            var session = Guid.NewGuid().ToString(SessionFormat, CultureInfo.InvariantCulture).ToLowerInvariant();
            var pending = new PendingMisskeyAuthorisation(
                Guid.NewGuid(), host, session, now.AddSeconds(MisskeyDefaults.MaxAuthorisationSeconds),
                now.AddSeconds(MisskeyDefaults.PollIntervalSeconds), options, renewAccountId);
            store.Commit(pending);
            committed = true;
            logger.LogInformation("Misskey authorisation {AttemptId} started", pending.Id);
            return new MisskeyAuthorisationStart(
                StartMisskeyAuthorisationResult.Started, pending.Id, AuthorizeUrlOf(host, session),
                MisskeyDefaults.MaxAuthorisationSeconds, MisskeyDefaults.PollIntervalSeconds);
        }
        finally
        {
            if (!committed)
            {
                store.Release();
            }
        }
    }

    public async Task<MisskeyPollOutcome?> PollAsync(Guid attemptId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (store.Get(attemptId, nowUtc) is not { } pending)
        {
            return null;
        }

        if (nowUtc >= pending.ExpiresUtc)
        {
            return End(pending, pending.ProtectedToken is null && !pending.LastCheckFailed
                ? MisskeyAuthorisationState.Expired
                : MisskeyAuthorisationState.Failed);
        }

        if (pending.HandedOn || nowUtc < pending.NextCheckUtc || !pending.TryBeginPoll())
        {
            return new MisskeyPollOutcome(MisskeyAuthorisationState.Pending);
        }

        try
        {
            pending.NextCheckUtc = nowUtc.AddSeconds(MisskeyDefaults.PollIntervalSeconds);
            if (pending.ProtectedToken is null)
            {
                var checkedOutcome = await CheckSessionAsync(pending, nowUtc);
                if (checkedOutcome is not null)
                {
                    return checkedOutcome;
                }
            }

            return await ProbeTokenAsync(pending, nowUtc, cancellationToken);
        }
        finally
        {
            pending.EndPoll();
        }
    }

    public bool Complete(Guid attemptId) => store.Remove(attemptId);

    public void Cancel(Guid attemptId) => store.Remove(attemptId);

    private static StartMisskeyAuthorisationResult StartResultOf(MisskeyProbeKind kind) => kind switch
    {
        MisskeyProbeKind.NotMisskey => StartMisskeyAuthorisationResult.NotMisskey,
        MisskeyProbeKind.TooOld => StartMisskeyAuthorisationResult.TooOld,
        MisskeyProbeKind.RateLimited => StartMisskeyAuthorisationResult.RateLimited,
        _ => StartMisskeyAuthorisationResult.ServerUnavailable,
    };

    private static string AuthorizeUrlOf(string host, string session) =>
        string.Format(
            CultureInfo.InvariantCulture, AuthorizeUrlFormat, host, session, Uri.EscapeDataString(MisskeyDefaults.ApplicationName),
            MisskeyDefaults.RequestedPermissions);

    private async Task<MisskeyPollOutcome?> CheckSessionAsync(PendingMisskeyAuthorisation pending, DateTime nowUtc)
    {
        var answer = await client.CheckAsync(pending.Host, pending.Session, CancellationToken.None);
        if (answer.Kind == NetworkCallKind.RateLimited)
        {
            pending.LastCheckFailed = false;
            return RateLimited(pending, nowUtc, answer.RetryAfterSeconds);
        }

        if (answer.Kind != NetworkCallKind.Ok)
        {
            pending.LastCheckFailed = true;
            return new MisskeyPollOutcome(MisskeyAuthorisationState.Pending);
        }

        pending.LastCheckFailed = false;
        if (answer.Value is not { } handedOut)
        {
            return new MisskeyPollOutcome(MisskeyAuthorisationState.Pending);
        }

        pending.Identity = new MisskeyIdentity(handedOut.UserId, handedOut.UserName);
        pending.ProtectedToken = protector.Protect(handedOut.Token);
        logger.LogInformation("Misskey authorisation {AttemptId} received its token", pending.Id);
        return null;
    }

    private async Task<MisskeyPollOutcome> ProbeTokenAsync(
        PendingMisskeyAuthorisation pending, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var probe = await tokenProbe.ProbeAsync(
            pending.RenewAccountId ?? Guid.Empty, pending.Host, protector.Unprotect(pending.ProtectedToken!), cancellationToken);
        switch (probe.Result)
        {
            case MisskeyTokenProbeResult.Ok:
                pending.HandedOn = true;
                logger.LogInformation("Misskey authorisation {AttemptId} proved its token", pending.Id);
                return new MisskeyPollOutcome(
                    MisskeyAuthorisationState.Pending,
                    Authorised: new MisskeyAuthorisedAttempt(
                        pending.Id, pending.Host, pending.ProtectedToken!, pending.Identity!, pending.Options,
                        pending.RenewAccountId));
            case MisskeyTokenProbeResult.MissingPermission:
                return End(pending, MisskeyAuthorisationState.MissingPermission);
            case MisskeyTokenProbeResult.Refused:
                return End(pending, MisskeyAuthorisationState.Failed);
            case MisskeyTokenProbeResult.RateLimited:
                return RateLimited(pending, nowUtc, probe.RetryAfterSeconds);
            default:
                return new MisskeyPollOutcome(MisskeyAuthorisationState.Pending);
        }
    }

    private MisskeyPollOutcome RateLimited(PendingMisskeyAuthorisation pending, DateTime nowUtc, int? retryAfterSeconds)
    {
        var seconds = Math.Max(retryAfterSeconds ?? MisskeyDefaults.PollIntervalSeconds, MisskeyDefaults.PollIntervalSeconds);
        pending.NextCheckUtc = nowUtc.AddSeconds(seconds);
        logger.LogInformation("Misskey authorisation {AttemptId} is rate limited", pending.Id);
        return new MisskeyPollOutcome(MisskeyAuthorisationState.RateLimited, seconds);
    }

    private MisskeyPollOutcome End(PendingMisskeyAuthorisation pending, MisskeyAuthorisationState state)
    {
        store.Remove(pending.Id);
        logger.LogInformation("Misskey authorisation {AttemptId} ended: {State}", pending.Id, state);
        return new MisskeyPollOutcome(state);
    }
}
