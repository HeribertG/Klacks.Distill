// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Cancels the recovery way without a session, with a current code of the owner's authenticator app (security review 2026-12-06): the
/// way back for an owner whose password way is locked and who has no passkey. A class, not a record, so that no generated ToString can
/// print the code.
/// </summary>
/// <param name="code">The code of the authenticator app</param>
/// <param name="device">The device and address of the request, for the brake and the sign-in log</param>
public sealed class CancelPendingChangesWithCodeCommand(string? code, SignInDevice device) : IRequest<SecondFactorOutcome>
{
    public string? Code { get; } = code;

    public SignInDevice Device { get; } = device;
}
