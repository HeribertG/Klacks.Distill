// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores a new passkey from the browser's answer to a registration. A class, not a record, so that no generated ToString can print the
/// ceremony id or the label.
/// </summary>
/// <param name="ceremonyId">The ceremony id from the HttpOnly cookie; null when the request carried none</param>
/// <param name="label">The owner's own name for the passkey</param>
/// <param name="credential">The browser's answer</param>
/// <param name="sessionId">The session of the request</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
/// <param name="recoveryRestricted">Whether the session is restricted to the recovery way: the new passkey then waits before it counts</param>
public sealed class CompletePasskeyRegistrationCommand(
    string? ceremonyId, string? label, JsonElement credential, Guid sessionId, SignInDevice device, bool recoveryRestricted)
    : IRequest<PasskeyOutcome>
{
    public string? CeremonyId { get; } = ceremonyId;

    public string? Label { get; } = label;

    public JsonElement Credential { get; } = credential;

    public Guid SessionId { get; } = sessionId;

    public SignInDevice Device { get; } = device;

    public bool RecoveryRestricted { get; } = recoveryRestricted;
}
