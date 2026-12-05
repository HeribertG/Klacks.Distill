// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Signs the owner in with the browser's answer to a passkey sign-in. A class, not a record, so that no generated ToString can print the
/// ceremony id.
/// </summary>
/// <param name="ceremonyId">The ceremony id from the HttpOnly cookie; null when the request carried none</param>
/// <param name="assertion">The browser's answer</param>
/// <param name="device">The device and address of the request</param>
/// <param name="replacedSessionId">The session of a still valid cookie the request came with; null without one</param>
public sealed class CompletePasskeySignInCommand(string? ceremonyId, JsonElement assertion, SignInDevice device, Guid? replacedSessionId)
    : IRequest<PasskeyOutcome>
{
    public string? CeremonyId { get; } = ceremonyId;

    public JsonElement Assertion { get; } = assertion;

    public SignInDevice Device { get; } = device;

    public Guid? ReplacedSessionId { get; } = replacedSessionId;
}
