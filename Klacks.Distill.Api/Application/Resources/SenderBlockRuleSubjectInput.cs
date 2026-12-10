// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The changed subject phrase of a sender block rule; the sender itself cannot be changed (delete the rule and make a new one).
/// </summary>
/// <param name="SubjectPhrase">Word or phrase the subject must contain, at most <see cref="SenderBlockLimits.MaxSubjectPhraseLength"/>
/// characters; null or blank removes it</param>
public sealed class SenderBlockRuleSubjectInput
{
    [MaxLength(SenderBlockLimits.MaxSubjectPhraseLength)]
    public string? SubjectPhrase { get; set; }
}
