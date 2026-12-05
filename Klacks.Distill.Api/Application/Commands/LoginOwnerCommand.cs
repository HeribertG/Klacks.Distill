// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Signs the owner in. A class, not a record, so that no generated ToString can print the password.
/// </summary>
/// <param name="password">The password typed at the sign-in</param>
/// <param name="device">The device and address the sign-in came from, stored with the new session</param>
/// <param name="replacedSessionId">The session of the still valid cookie the sign-in came with; it ends with this sign-in</param>
public sealed class LoginOwnerCommand(string password, SignInDevice device, Guid? replacedSessionId = null) : IRequest<OwnerLoginOutcome>
{
    public string Password { get; } = password;

    public SignInDevice Device { get; } = device;

    public Guid? ReplacedSessionId { get; } = replacedSessionId;
}
