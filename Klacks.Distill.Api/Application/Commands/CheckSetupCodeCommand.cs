// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Checks the one-time setup code of the internet mode before the setup asks for the password, so that a setup page opened from the
/// setup link can go straight on (and a dead link shows at once). A class, not a record, so that no generated ToString can print the
/// setup code.
/// </summary>
/// <param name="setupCode">The one-time setup code</param>
/// <param name="device">The device and address of the request, for the sign-in log</param>
public sealed class CheckSetupCodeCommand(string? setupCode, SignInDevice device) : IRequest<SecondFactorOutcome>
{
    public string? SetupCode { get; } = setupCode;

    public SignInDevice Device { get; } = device;
}
