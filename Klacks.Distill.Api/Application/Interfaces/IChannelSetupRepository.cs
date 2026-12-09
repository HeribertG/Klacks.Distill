// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Stores the single row of the channel setup guide and the kinds chosen in it. Self-committing like the other settings repositories.
/// </summary>
public interface IChannelSetupRepository
{
    /// <summary>The guide with its choices; a fresh <see cref="ChannelSetupState.NotStarted"/> guide when no row exists.</summary>
    Task<ChannelSetupGuide> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Records the one self-opening and sets the state to <see cref="ChannelSetupState.Choosing"/>, only when the guide never opened
    /// itself and is <see cref="ChannelSetupState.NotStarted"/>. Atomic across requests.
    /// </summary>
    /// <returns>True for the one caller that claimed it</returns>
    Task<bool> TryClaimAutoOpenAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Records the one comeback of a guide that opened itself and was then closed without an answer (postponed, or left in the selection
    /// without any write), only when it never came back before. The state becomes <see cref="ChannelSetupState.Guiding"/> when kinds
    /// are chosen, else <see cref="ChannelSetupState.Choosing"/>. Atomic across requests.
    /// </summary>
    /// <returns>True for the one caller that claimed it</returns>
    Task<bool> TryClaimComebackAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the chosen kinds by <paramref name="kinds"/> and sets the state to <see cref="ChannelSetupState.Guiding"/>. Every kind
    /// in the list gets <paramref name="nowUtc"/> as its time of choice and is no longer skipped.
    /// </summary>
    Task ChooseAsync(IReadOnlyList<SourceKind> kinds, DateTime nowUtc, CancellationToken cancellationToken);

    /// <returns>False when the kind is not among the chosen kinds</returns>
    Task<bool> SkipAsync(SourceKind kind, CancellationToken cancellationToken);

    Task SetStateAsync(ChannelSetupState state, DateTime nowUtc, CancellationToken cancellationToken);
}
