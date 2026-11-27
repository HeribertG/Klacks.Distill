// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the user pastes to add a Slack account: an optional name in Distill (empty = the workspace name), the user token of his
/// own Slack app (1 to 800 characters, starts with <c>xoxp-</c>, trimmed) and whether notify-only notes show a text preview (default
/// true; only meaningful once the account is switched to NotifyOnly, design Amendment A). The token is a secret: never logged or returned.
/// </summary>
public sealed class SlackAccountInput
{
    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    public bool NotifyPreviewEnabled { get; set; } = true;

    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    [RegularExpression(SlackTokenRules.UserTokenPattern)]
    public string UserToken { get; set; } = string.Empty;
}
