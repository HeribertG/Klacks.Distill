// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The phone number for a new sign-in of an existing Telegram account; api_id and api_hash come from the stored account. A secret.
/// </summary>
public sealed class TelegramRenewSignInInput
{
    [Required]
    [RegularExpression(TelegramSignInRules.PhoneNumberPattern)]
    public string PhoneNumber { get; set; } = string.Empty;
}
