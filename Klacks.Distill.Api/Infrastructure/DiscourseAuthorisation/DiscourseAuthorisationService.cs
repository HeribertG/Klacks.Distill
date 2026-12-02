// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// Runs the Discourse device authorisation in Distill's backend. <see cref="StartAsync"/> refuses a host that is not normalised or a
/// stored client id of the wrong shape, and a fourth pending attempt, before contacting the forum; then it probes the forum, makes a
/// fresh RSA key pair of <see cref="DiscourseDefaults.RsaKeyBits"/> bits and a random nonce, requests a device code (a new client id
/// unless a renewal gives the stored one), keeps the attempt in <see cref="DiscourseAuthorisationStore"/> and returns the user code and
/// the activation link it builds itself on the stored host (with the request token only when the forum's link is exactly that link).
/// The RSA key is disposed on every path that does not keep the attempt. <see cref="PollAsync"/> asks the forum at most once per
/// interval and attempt, and never twice at once (a poll that arrives while one runs answers pending from memory): pending stays
/// pending, a denial or an expired code ends the attempt, an authorised payload is decrypted (<see cref="DiscourseKeyPayload"/>; a
/// payload that fails any check ends the attempt as failed) and the key is protected at once and kept only protected. From then on the
/// forum is never polled again: only the identity of the key is asked (<see cref="IDiscourseIdentityLookup"/>), retried after a rate
/// limit or an unavailable forum until the deadline (then failed), failed for a refused key, and once found handed on exactly once as
/// <see cref="DiscoursePollOutcome.Authorised"/>; the attempt then waits for <see cref="Complete"/>. The deadline ends an attempt as
/// expired (as failed once a key was collected). Log lines carry the attempt id and states only, never the host, a code, the nonce or
/// the key.
/// </summary>
/// <param name="client">The authorisation client</param>
/// <param name="store">The pending attempts</param>
/// <param name="identityLookup">Asks the forum who a key belongs to</param>
/// <param name="protector">Protects the collected key</param>
/// <param name="clock">UTC now for the start</param>
/// <param name="logger">Logs states without content</param>
public sealed class DiscourseAuthorisationService(
    DiscourseAuthorisationClient client,
    DiscourseAuthorisationStore store,
    IDiscourseIdentityLookup identityLookup,
    ISecretProtector protector,
    IDistillClock clock,
    ILogger<DiscourseAuthorisationService> logger) : IDiscourseAuthorisation
{
    private const string ActivationUrlFormat = "https://{0}{1}";
    private const string ClientIdFormat = "N";

    public async Task<DiscourseAuthorisationStart> StartAsync(
        string host, DiscourseAuthorisationOptions options, Guid? renewAccountId, string? clientId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (!MastodonApiPaths.IsNormalisedHost(host) || (clientId is not null && !DiscourseUserApiKeyRules.IsClientId(clientId)))
        {
            return new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.InvalidForum);
        }

        if (!store.TryReserve(now))
        {
            return new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.TooManyPending);
        }

        var committed = false;
        RSA? rsa = null;
        try
        {
            var probe = await client.ProbeAsync(host, cancellationToken);
            if (probe.Kind != DiscourseProbeKind.Ok)
            {
                logger.LogInformation("A Discourse authorisation did not start: {Kind}", probe.Kind);
                return new DiscourseAuthorisationStart(StartResultOf(probe.Kind), RetryAfterSeconds: probe.RetryAfterSeconds);
            }

            rsa = RSA.Create(DiscourseDefaults.RsaKeyBits);
            var nonce = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(DiscourseDefaults.NonceBytes));
            var requestedClientId = clientId ?? Guid.NewGuid().ToString(ClientIdFormat, CultureInfo.InvariantCulture);
            var request = await client.RequestDeviceCodeAsync(
                host, requestedClientId, rsa.ExportSubjectPublicKeyInfoPem(), nonce, cancellationToken);
            if (!request.IsOk)
            {
                logger.LogInformation("A Discourse authorisation did not start: {Kind}", request.Kind);
                return new DiscourseAuthorisationStart(DeviceResultOf(request.Kind), RetryAfterSeconds: request.RetryAfterSeconds);
            }

            var device = request.Value;
            var pending = new PendingDiscourseAuthorisation(
                Guid.NewGuid(), host, probe.Title ?? string.Empty, requestedClientId, nonce, rsa, device.DeviceCode,
                now.AddSeconds(device.ExpiresInSeconds), now.AddSeconds(device.IntervalSeconds), device.IntervalSeconds, options,
                renewAccountId);
            store.Commit(pending);
            committed = true;
            rsa = null;
            logger.LogInformation("Discourse authorisation {AttemptId} started", pending.Id);
            return new DiscourseAuthorisationStart(
                StartDiscourseAuthorisationResult.Started, pending.Id, device.UserCode, ActivationUrlOf(host, device.RequestToken),
                device.ExpiresInSeconds, device.IntervalSeconds);
        }
        finally
        {
            rsa?.Dispose();
            if (!committed)
            {
                store.Release();
            }
        }
    }

    public async Task<DiscoursePollOutcome?> PollAsync(Guid attemptId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (store.Get(attemptId, nowUtc) is not { } pending)
        {
            return null;
        }

        if (nowUtc >= pending.ExpiresUtc)
        {
            return End(pending, pending.ProtectedKey is null ? DiscourseAuthorisationState.Expired : DiscourseAuthorisationState.Failed);
        }

        if (pending.HandedOn || nowUtc < pending.NextForumPollUtc || !pending.TryBeginPoll())
        {
            return new DiscoursePollOutcome(DiscourseAuthorisationState.Pending);
        }

        try
        {
            pending.NextForumPollUtc = nowUtc.AddSeconds(pending.IntervalSeconds);
            if (pending.ProtectedKey is null)
            {
                var collected = await CollectKeyAsync(pending, nowUtc, cancellationToken);
                if (collected is not null)
                {
                    return collected;
                }
            }

            return await IdentifyAsync(pending, nowUtc, cancellationToken);
        }
        finally
        {
            pending.EndPoll();
        }
    }

    public bool Complete(Guid attemptId) => store.Remove(attemptId);

    public void Cancel(Guid attemptId) => store.Remove(attemptId);

    private static StartDiscourseAuthorisationResult StartResultOf(DiscourseProbeKind kind) => kind switch
    {
        DiscourseProbeKind.NotDiscourse => StartDiscourseAuthorisationResult.NotDiscourse,
        DiscourseProbeKind.NoDeviceCode => StartDiscourseAuthorisationResult.NoDeviceCode,
        DiscourseProbeKind.RateLimited => StartDiscourseAuthorisationResult.RateLimited,
        _ => StartDiscourseAuthorisationResult.ServerUnavailable,
    };

    private static StartDiscourseAuthorisationResult DeviceResultOf(NetworkCallKind kind) => kind switch
    {
        NetworkCallKind.Forbidden => StartDiscourseAuthorisationResult.ScopeNotAllowed,
        NetworkCallKind.RateLimited => StartDiscourseAuthorisationResult.RateLimited,
        _ => StartDiscourseAuthorisationResult.ServerUnavailable,
    };

    private static string ActivationUrlOf(string host, string? requestToken) =>
        string.Format(CultureInfo.InvariantCulture, ActivationUrlFormat, host, DiscourseAuthorisationConstants.ActivatePath)
        + (requestToken is null ? string.Empty : DiscourseAuthorisationConstants.RequestQueryPrefix + requestToken);

    private async Task<DiscoursePollOutcome?> CollectKeyAsync(
        PendingDiscourseAuthorisation pending, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var answer = await client.PollAsync(pending.Host, pending.DeviceCode, cancellationToken);
        if (answer.Kind == NetworkCallKind.RateLimited)
        {
            return RateLimited(pending, nowUtc, answer.RetryAfterSeconds);
        }

        if (!answer.IsOk)
        {
            return new DiscoursePollOutcome(DiscourseAuthorisationState.Pending);
        }

        switch (answer.Value.Status)
        {
            case DiscourseAuthorisationConstants.PendingStatus:
                return new DiscoursePollOutcome(DiscourseAuthorisationState.Pending);
            case DiscourseAuthorisationConstants.DeniedStatus:
                return End(pending, DiscourseAuthorisationState.Denied);
            case DiscourseAuthorisationConstants.ExpiredStatus:
                return End(pending, DiscourseAuthorisationState.Expired);
        }

        if (pending.DecryptKey(answer.Value.Payload!) is not { } key)
        {
            return End(pending, DiscourseAuthorisationState.Failed);
        }

        pending.ProtectedKey = protector.Protect(key);
        return null;
    }

    private async Task<DiscoursePollOutcome> IdentifyAsync(PendingDiscourseAuthorisation pending, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var check = await identityLookup.CheckAsync(
            pending.RenewAccountId ?? Guid.Empty, pending.Host, protector.Unprotect(pending.ProtectedKey!), cancellationToken);
        switch (check.Kind)
        {
            case DiscourseIdentityCheckKind.Found when check.Identity is { } identity:
                pending.HandedOn = true;
                logger.LogInformation("Discourse authorisation {AttemptId} identified its key", pending.Id);
                return new DiscoursePollOutcome(
                    DiscourseAuthorisationState.Pending,
                    Authorised: new DiscourseAuthorisedAttempt(
                        pending.Id, pending.Host, pending.ClientId, pending.ForumTitle, pending.ProtectedKey!, identity, pending.Options,
                        pending.RenewAccountId));
            case DiscourseIdentityCheckKind.RateLimited:
                return RateLimited(pending, nowUtc, check.RetryAfterSeconds);
            case DiscourseIdentityCheckKind.KeyRefused:
                return End(pending, DiscourseAuthorisationState.Failed);
            default:
                return new DiscoursePollOutcome(DiscourseAuthorisationState.Pending);
        }
    }

    private DiscoursePollOutcome RateLimited(PendingDiscourseAuthorisation pending, DateTime nowUtc, int? retryAfterSeconds)
    {
        var seconds = Math.Max(retryAfterSeconds ?? pending.IntervalSeconds, pending.IntervalSeconds);
        pending.NextForumPollUtc = nowUtc.AddSeconds(seconds);
        logger.LogInformation("Discourse authorisation {AttemptId} is rate limited", pending.Id);
        return new DiscoursePollOutcome(DiscourseAuthorisationState.RateLimited, seconds);
    }

    private DiscoursePollOutcome End(PendingDiscourseAuthorisation pending, DiscourseAuthorisationState state)
    {
        store.Remove(pending.Id);
        logger.LogInformation("Discourse authorisation {AttemptId} ended: {State}", pending.Id, state);
        return new DiscoursePollOutcome(state);
    }
}
