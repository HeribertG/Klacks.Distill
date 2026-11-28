// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The two-step password of the user's Telegram account, 1 to 256 characters, used once for this sign-in. Write-only: never stored,
/// logged or returned.
/// </summary>
public sealed class TelegramPasswordInput
{
    [Required(AllowEmptyStrings = false)]
    [MinLength(TelegramSignInRules.PasswordMinLength)]
    [MaxLength(TelegramSignInRules.PasswordMaxLength)]
    public string Password { get; set; } = string.Empty;
}
