// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A new access token for an existing Mastodon account; the same rules as on create. The instance is never part of it: the stored
/// host is used.
/// </summary>
public sealed class MastodonTokenInput
{
    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    [RegularExpression(MastodonTokenRules.TokenPattern)]
    public string AccessToken { get; set; } = string.Empty;
}
