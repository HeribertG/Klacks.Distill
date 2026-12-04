// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class OwnerSetupInput
{
    [Required]
    [MinLength(OwnerPasswordRules.MinLength)]
    [MaxLength(OwnerPasswordRules.MaxLength)]
    public string Password { get; set; } = string.Empty;

    [MaxLength(SetupCodeRules.MaxInputLength)]
    public string? SetupCode { get; set; }
}
