// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of a look-up before an approval.
/// </summary>
/// <param name="Outcome">Whether the text could be read</param>
/// <param name="Candidates">The address or network that was entered, or the addresses a host name resolves to</param>
public sealed record PrivateDestinationLookupResult(
    PrivateDestinationLookupOutcome Outcome, IReadOnlyList<PrivateDestinationCandidate> Candidates);
