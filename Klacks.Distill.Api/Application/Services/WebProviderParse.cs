// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// What <see cref="WebProviderAnswerParser"/> made of a model answer.
/// </summary>
/// <param name="IsValid">False when the text is not the fixed JSON shape at all</param>
/// <param name="Proposals">The candidates that passed every rule, at most <see cref="Constants.WebSearchLimits.MaxCandidates"/></param>
/// <param name="Rejected">How many candidates were dropped, per reason; a reason that never occurred is absent</param>
public sealed record WebProviderParse(
    bool IsValid, IReadOnlyList<WebProviderProposal> Proposals, IReadOnlyDictionary<WebCandidateRejection, int> Rejected);
