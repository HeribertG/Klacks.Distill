// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Creates the owner on first start. A class, not a record, so that no generated ToString can print the password.
/// </summary>
/// <param name="password">The chosen owner password</param>
public sealed class SetupOwnerCommand(string password) : IRequest<SetupOwnerOutcome>
{
    public string Password { get; } = password;
}
