// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Holds at most one proposed action until the owner confirms it, it expires or another message cancels it.
/// </summary>
public interface IPendingAssistantActionStore
{
    /// <summary>
    /// Opens a proposal and returns the id of the one it replaced, or null.
    /// </summary>
    Guid? Open(PendingAssistantAction action);

    /// <summary>
    /// The open proposal, or null when there is none or it has expired.
    /// </summary>
    PendingAssistantAction? Current();

    /// <summary>
    /// Takes the open proposal when it has this id and has not expired; only one caller gets it.
    /// </summary>
    PendingAssistantAction? TryTake(Guid id);

    /// <summary>
    /// Drops the open proposal and returns its id, or null when none was open.
    /// </summary>
    Guid? Cancel();

    /// <summary>
    /// Drops the open proposal when it has this id; returns false otherwise.
    /// </summary>
    bool Cancel(Guid id);
}
