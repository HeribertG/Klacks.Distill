// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Signs the owner in. A class, not a record, so that no generated ToString can print the password.
/// </summary>
/// <param name="password">The password typed at the sign-in</param>
public sealed class LoginOwnerCommand(string password) : IRequest<OwnerLoginOutcome>
{
    public string Password { get; } = password;
}
