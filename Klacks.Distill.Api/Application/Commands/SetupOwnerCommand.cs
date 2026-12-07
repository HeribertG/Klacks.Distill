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
/// <param name="enrolmentId">The id of the waiting authenticator set-up of the setup; needed in the internet mode only</param>
/// <param name="totpCode">The code that confirms that set-up; needed in the internet mode only</param>
/// <param name="passkey">The first passkey instead of the authenticator (internet mode only): the ceremony id from the HttpOnly cookie,
/// the label and the browser's answer; null when the setup chose the authenticator app</param>
public sealed class SetupOwnerCommand(
    string password,
    SignInDevice device,
    string? setupCode = null,
    string? enrolmentId = null,
    string? totpCode = null,
    SetupPasskeyAnswer? passkey = null)
    : IRequest<SetupOwnerOutcome>
{
    public string Password { get; } = password;

    public SignInDevice Device { get; } = device;

    public string? SetupCode { get; } = setupCode;

    public string? EnrolmentId { get; } = enrolmentId;

    public string? TotpCode { get; } = totpCode;

    public SetupPasskeyAnswer? Passkey { get; } = passkey;
}
