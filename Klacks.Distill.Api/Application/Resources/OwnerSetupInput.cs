// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of the first setup: the password; in the internet mode also the setup code and exactly one second factor, either the
/// confirmed authenticator (enrolment id and code) or the first passkey (label and the browser's answer; the ceremony is named by the
/// HttpOnly cookie, never by the body).
/// </summary>
public sealed class OwnerSetupInput
{
    [Required]
    [MinLength(OwnerPasswordRules.MinLength)]
    [MaxLength(OwnerPasswordRules.MaxLength)]
    public string Password { get; set; } = string.Empty;

    [MaxLength(SetupCodeRules.MaxInputLength)]
    public string? SetupCode { get; set; }

    [MaxLength(TotpDefaults.EnrolmentIdInputLength)]
    public string? EnrolmentId { get; set; }

    [MaxLength(TotpDefaults.InputLength)]
    public string? TotpCode { get; set; }

    [MaxLength(PasskeyDefaults.LabelMaxLength)]
    public string? PasskeyLabel { get; set; }

    public JsonElement? PasskeyCredential { get; set; }

    public override string ToString() => nameof(OwnerSetupInput);
}
