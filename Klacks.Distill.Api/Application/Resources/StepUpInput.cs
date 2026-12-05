// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of the step-up: the password and, when the owner has an authenticator, its code.
/// </summary>
public sealed class StepUpInput
{
    [Required]
    [MaxLength(OwnerPasswordRules.MaxLength)]
    public string Password { get; set; } = string.Empty;

    [MaxLength(TotpDefaults.InputLength)]
    public string? TotpCode { get; set; }
}