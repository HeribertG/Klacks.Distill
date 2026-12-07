// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.AspNetCore.DataProtection;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Keeps the waiting passkey ceremonies. An anonymous sign-in ceremony is kept by nobody on the server: its id is the ceremony itself
/// (purpose, options with the challenge, end), encrypted and signed with the Data Protection key ring, so a flood of anonymous starts
/// costs no memory and can never push out the owner's own sign-in (the earlier memory budget could be evicted from a /56). Against a
/// replay the store remembers a taken sign-in challenge (by the SHA-256 of its options) until its end; a refused answer gives the
/// challenge back (<see cref="Release"/>), so only answers that passed, and the few in flight, are remembered, never a stranger's
/// flood. A restart forgets them, but a replay would need the owner's signed answer and his cookie within the five minutes.
/// Ceremonies of a signed-in session (step-up, registration) stay in memory under one lock, keyed by the SHA-256 of the random id in
/// the cookie, at most <see cref="PasskeyDefaults.MaxPendingSessionCeremonies"/> (the oldest goes); they are taken once, whatever
/// follows. The registration of the first passkey by the setup of the internet mode (no session yet) has one slot of its own: a new start
/// replaces the waiting one (only a caller with the setup code starts one), it is kept under the SHA-256 of its random id and taken once
/// when the id matches, so only the browser that holds the cookie of the latest start can answer it. Expired entries are dropped on
/// every write.
/// </summary>
/// <param name="time">The moment expired ceremonies and claims are dropped at</param>
/// <param name="protection">Encrypts and signs the anonymous sign-in ceremonies</param>
public sealed class PasskeyCeremonyStore(TimeProvider time, IDataProtectionProvider protection) : IPasskeyCeremonyStore
{
    private const string ProtectorPurpose = "Klacks.Distill.PasskeySignInCeremony.v1";

    private readonly IDataProtector _protector = protection.CreateProtector(ProtectorPurpose);
    private readonly Lock _gate = new();
    private readonly Dictionary<string, PendingPasskeyCeremony> _sessionCeremonies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _takenSignIns = new(StringComparer.Ordinal);
    private (string Hash, PendingPasskeyCeremony Ceremony)? _setupCeremony;

    public string Begin(PendingPasskeyCeremony ceremony)
    {
        if (ceremony.Purpose == PasskeyCeremonyPurpose.SetupRegistration)
        {
            return BeginSetup(ceremony);
        }

        if (ceremony.SessionId is null)
        {
            return _protector.Protect(JsonSerializer.Serialize(ceremony));
        }

        var id = NewId();
        lock (_gate)
        {
            DropExpired(time.GetUtcNow().UtcDateTime);
            foreach (var oldest in _sessionCeremonies.OrderBy(entry => entry.Value.ExpiresUtc)
                         .Take(_sessionCeremonies.Count - PasskeyDefaults.MaxPendingSessionCeremonies + 1).ToList())
            {
                _sessionCeremonies.Remove(oldest.Key);
            }

            _sessionCeremonies[OwnerSessionTokens.Hash(id)] = ceremony;
        }

        return id;
    }

    public PendingPasskeyCeremony? TakeFor(string? ceremonyId, PasskeyCeremonyPurpose purpose, Guid? sessionId, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(ceremonyId))
        {
            return null;
        }

        if (purpose == PasskeyCeremonyPurpose.SetupRegistration)
        {
            return sessionId is null ? TakeSetup(ceremonyId, nowUtc) : null;
        }

        if (sessionId is null)
        {
            return TakeSignIn(ceremonyId, purpose, nowUtc);
        }

        lock (_gate)
        {
            return _sessionCeremonies.Remove(OwnerSessionTokens.Hash(ceremonyId), out var ceremony)
                && ceremony.ExpiresUtc > nowUtc
                && ceremony.Purpose == purpose
                && ceremony.SessionId == sessionId
                ? ceremony
                : null;
        }
    }

    public void Release(PendingPasskeyCeremony ceremony)
    {
        if (ceremony.SessionId is not null)
        {
            return;
        }

        lock (_gate)
        {
            _takenSignIns.Remove(ChallengeKey(ceremony));
        }
    }

    private string BeginSetup(PendingPasskeyCeremony ceremony)
    {
        var id = NewId();
        lock (_gate)
        {
            _setupCeremony = (OwnerSessionTokens.Hash(id), ceremony);
        }

        return id;
    }

    private PendingPasskeyCeremony? TakeSetup(string ceremonyId, DateTime nowUtc)
    {
        var hash = Encoding.ASCII.GetBytes(OwnerSessionTokens.Hash(ceremonyId));
        lock (_gate)
        {
            if (_setupCeremony is not { } waiting
                || !CryptographicOperations.FixedTimeEquals(hash, Encoding.ASCII.GetBytes(waiting.Hash)))
            {
                return null;
            }

            _setupCeremony = null;
            return waiting.Ceremony.ExpiresUtc > nowUtc && waiting.Ceremony.SessionId is null ? waiting.Ceremony : null;
        }
    }

    private static string NewId() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(PasskeyDefaults.ChallengeBytes));

    private PendingPasskeyCeremony? TakeSignIn(string ceremonyId, PasskeyCeremonyPurpose purpose, DateTime nowUtc)
    {
        PendingPasskeyCeremony? ceremony;
        try
        {
            ceremony = JsonSerializer.Deserialize<PendingPasskeyCeremony>(_protector.Unprotect(ceremonyId));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }

        if (ceremony is null || ceremony.SessionId is not null || ceremony.Purpose != purpose || ceremony.ExpiresUtc <= nowUtc)
        {
            return null;
        }

        lock (_gate)
        {
            DropExpired(nowUtc);
            return _takenSignIns.TryAdd(ChallengeKey(ceremony), ceremony.ExpiresUtc) ? ceremony : null;
        }
    }

    private void DropExpired(DateTime nowUtc)
    {
        foreach (var expired in _sessionCeremonies.Where(entry => entry.Value.ExpiresUtc <= nowUtc).Select(entry => entry.Key).ToList())
        {
            _sessionCeremonies.Remove(expired);
        }

        foreach (var expired in _takenSignIns.Where(entry => entry.Value <= nowUtc).Select(entry => entry.Key).ToList())
        {
            _takenSignIns.Remove(expired);
        }

        if (_setupCeremony is { } setup && setup.Ceremony.ExpiresUtc <= nowUtc)
        {
            _setupCeremony = null;
        }
    }

    private static string ChallengeKey(PendingPasskeyCeremony ceremony) => OwnerSessionTokens.Hash(ceremony.OptionsJson);
}
