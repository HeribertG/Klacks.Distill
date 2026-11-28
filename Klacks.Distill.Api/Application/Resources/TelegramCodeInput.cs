// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The login code from the user's Telegram app: 1 to 10 digits; an empty code is refused with 400 before Telegram is asked (an empty
/// code would otherwise ask Telegram for a resend). Write-only: never stored, logged or returned.
/// </summary>
public sealed class TelegramCodeInput
{
    [Required]
    [RegularExpression(TelegramSignInRules.CodePattern)]
    public string Code { get; set; } = string.Empty;
}
