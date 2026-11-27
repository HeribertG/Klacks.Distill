// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The new password of a password mailbox. Checked like the password on create: required (an empty or white-space-only text is
/// refused) and at most 800 characters. It is stored exactly as given and never trimmed.
/// </summary>
public sealed class SourceAccountPasswordInput
{
    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    public string Password { get; set; } = string.Empty;
}
