// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One sender block rule as the API returns it.
/// </summary>
/// <param name="Id">The rule's id</param>
/// <param name="Channel">The kind of source it applies to (Mail)</param>
/// <param name="Scope">Whether <paramref name="Sender"/> is one address or a whole domain</param>
/// <param name="Sender">The address or the domain, in lower case</param>
/// <param name="SubjectPhrase">The word or phrase the subject must contain; null for every subject</param>
/// <param name="HitCount">How many messages the rule held back</param>
/// <param name="LastHitUtc">When it last held one back; null never</param>
/// <param name="CreatedUtc">When the owner made it</param>
public sealed record SenderBlockRuleSummary(
    Guid Id,
    SenderBlockChannel Channel,
    SenderBlockScope Scope,
    string Sender,
    string? SubjectPhrase,
    int HitCount,
    DateTime? LastHitUtc,
    DateTime CreatedUtc);
