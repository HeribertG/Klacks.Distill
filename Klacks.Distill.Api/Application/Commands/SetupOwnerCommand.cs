// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Creates the owner on first start. A class, not a record, so that no generated ToString can print the password.
/// </summary>
/// <param name="password">The chosen owner password</param>
/// <param name="device">The device and address of the setup, stored with the first session</param>
/// <param name="setupCode">The one-time setup code; needed in the internet mode only, ignored in the local mode</param>
public sealed class SetupOwnerCommand(string password, SignInDevice device, string? setupCode = null) : IRequest<SetupOwnerOutcome>
{
    public string Password { get; } = password;

    public SignInDevice Device { get; } = device;

    public string? SetupCode { get; } = setupCode;
}
