// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of the sign-in: the password and, when the owner has an authenticator (always in the internet mode), either its code or a
/// recovery code, never both.
/// </summary>
public sealed class OwnerLoginInput : IValidatableObject
{
    public const string BothCodesText = "Send either the authenticator code or a recovery code, not both.";

    [Required]
    [MaxLength(OwnerPasswordRules.MaxLength)]
    public string Password { get; set; } = string.Empty;

    [MaxLength(TotpDefaults.InputLength)]
    public string? TotpCode { get; set; }

    [MaxLength(RecoveryCodeDefaults.InputLength)]
    public string? RecoveryCode { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TotpCode is not null && RecoveryCode is not null)
        {
            yield return new ValidationResult(BothCodesText, [nameof(RecoveryCode)]);
        }
    }
}