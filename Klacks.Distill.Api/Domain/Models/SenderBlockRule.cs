// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A row of <c>sender_block_rule</c>: messages of this sender (an exact address, or a whole domain when the owner chose it), optionally
/// only those whose subject contains <see cref="SubjectPhrase"/>, never become a note and never reach a model. The mailbox itself is
/// never touched. <see cref="Sender"/> is stored in lower case; <see cref="HitCount"/> and <see cref="LastHitUtc"/> count the messages
/// the rule held back.
/// </summary>
public class SenderBlockRule
{
    public Guid Id { get; set; }

    public SenderBlockChannel Channel { get; set; }

    public SenderBlockScope Scope { get; set; }

    [MaxLength(SenderBlockLimits.MaxSenderLength)]
    public string Sender { get; set; } = string.Empty;

    [MaxLength(SenderBlockLimits.MaxSubjectPhraseLength)]
    public string? SubjectPhrase { get; set; }

    public int HitCount { get; set; }

    public DateTime? LastHitUtc { get; set; }

    public DateTime CreatedUtc { get; set; }
}
