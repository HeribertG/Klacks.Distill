// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts the passkey step of the first setup in the internet mode (the other choice is the authenticator app). A class, not a record,
/// so that no generated ToString can print the setup code.
/// </summary>
/// <param name="setupCode">The one-time setup code</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
public sealed class StartSetupPasskeyCommand(string? setupCode, SignInDevice device) : IRequest<SecondFactorOutcome>
{
    public string? SetupCode { get; } = setupCode;

    public SignInDevice Device { get; } = device;
}
