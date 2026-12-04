// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces the owner password after checking the current one. A class, not a record, so that no generated ToString can print
/// either password.
/// </summary>
/// <param name="currentPassword">The password in use now</param>
/// <param name="newPassword">The password that replaces it</param>
/// <param name="currentSessionId">The session of the request, the one session that stays signed in</param>
public sealed class ChangeOwnerPasswordCommand(string currentPassword, string newPassword, Guid currentSessionId)
    : IRequest<ChangeOwnerPasswordOutcome>
{
    public string CurrentPassword { get; } = currentPassword;

    public string NewPassword { get; } = newPassword;

    public Guid CurrentSessionId { get; } = currentSessionId;
}
