// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of the look-up answer.
/// </summary>
/// <param name="Candidates">The address or network that was entered, or the addresses a host name resolves to</param>
public sealed record PrivateDestinationCandidates(IReadOnlyList<PrivateDestinationCandidate> Candidates);
