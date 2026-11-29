// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// What the rest of Distill may ask of the helper supervisor. Tasks C4a and C4b extend it with linking, the connection test and the
/// remote unlink.
/// </summary>
public interface ILinkedDeviceHelpers
{
    IReadOnlyList<LinkedDeviceSessionSnapshot> Snapshot();

    /// <summary>
    /// Marks the account as being removed: from now on every new line of its helper is refused as "account gone" at once, and the
    /// supervisor neither starts nor restarts its helper.
    /// </summary>
    void BeginRemoval(Guid accountId);

    /// <summary>
    /// Lets a helper whose restarts were stopped (crash limit, rejected binary, a terminal state other than "unlinked") start again at
    /// the next tick («Erneut versuchen»).
    /// </summary>
    RestartHelperResult Restart(Guid accountId);
}
