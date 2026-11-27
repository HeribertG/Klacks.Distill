// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class MailboxProposalInput
{
    [Required]
    [MaxLength(FieldLimits.NameLength)]
    [RegularExpression(MailboxAddressRules.Pattern)]
    public string Address { get; set; } = string.Empty;
}
