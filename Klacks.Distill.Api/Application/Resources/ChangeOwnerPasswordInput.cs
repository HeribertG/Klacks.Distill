// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class ChangeOwnerPasswordInput
{
    [Required]
    [MaxLength(OwnerPasswordRules.MaxLength)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MinLength(OwnerPasswordRules.MinLength)]
    [MaxLength(OwnerPasswordRules.MaxLength)]
    public string NewPassword { get; set; } = string.Empty;
}
