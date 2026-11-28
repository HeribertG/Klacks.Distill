// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the user enters to connect a Telegram account: an optional name in Distill (empty = "Telegram"), optionally the icon (one of
/// the allowed keys; absent or null = none, carried to the account that is created when the sign-in completes), his own api_id and
/// api_hash from my.telegram.org, and his phone number with country code. The api_hash and the phone number are secrets: never logged,
/// never returned, never echoed in an error.
/// </summary>
public sealed class TelegramSignInInput
{
    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    [AccountIconKey]
    public string? IconKey { get; set; }

    [Required]
    [RegularExpression(TelegramSignInRules.ApiIdPattern)]
    public string ApiId { get; set; } = string.Empty;

    [Required]
    [RegularExpression(TelegramSignInRules.ApiHashPattern)]
    public string ApiHash { get; set; } = string.Empty;

    [Required]
    [RegularExpression(TelegramSignInRules.PhoneNumberPattern)]
    public string PhoneNumber { get; set; } = string.Empty;
}
