// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Renews the freshness of the session of the request with the browser's answer to a passkey step-up. A class, not a record, so that
/// no generated ToString can print the ceremony id.
/// </summary>
/// <param name="ceremonyId">The ceremony id from the HttpOnly cookie; null when the request carried none</param>
/// <param name="assertion">The browser's answer</param>
/// <param name="sessionId">The session of the request</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
/// <param name="recoveryRestricted">Whether the session is restricted to the recovery way; only such a session may step up with a
/// passkey still in its wait</param>
public sealed class PasskeyStepUpCommand(
    string? ceremonyId, JsonElement assertion, Guid sessionId, SignInDevice device, bool recoveryRestricted)
    : IRequest<PasskeyOutcome>
{
    public string? CeremonyId { get; } = ceremonyId;

    public JsonElement Assertion { get; } = assertion;

    public Guid SessionId { get; } = sessionId;

    public SignInDevice Device { get; } = device;

    public bool RecoveryRestricted { get; } = recoveryRestricted;
}
