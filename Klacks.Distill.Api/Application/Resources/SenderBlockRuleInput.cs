// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A new sender block rule, made from a mail note: the server takes the sender from the note's stored reference, never from the
/// client.
/// </summary>
/// <param name="MessageRefId">The reference of the mail note the rule is made from</param>
/// <param name="SubjectPhrase">Optional word or phrase the subject must contain, at most
/// <see cref="SenderBlockLimits.MaxSubjectPhraseLength"/> characters; null or blank is none</param>
/// <param name="WholeDomain">True holds back every address of the sender's domain instead of the one address</param>
public sealed class SenderBlockRuleInput
{
    [Required]
    public Guid? MessageRefId { get; set; }

    [MaxLength(SenderBlockLimits.MaxSubjectPhraseLength)]
    public string? SubjectPhrase { get; set; }

    public bool WholeDomain { get; set; }
}
