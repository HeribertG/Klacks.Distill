// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the user pastes to add a Mastodon account: the instance (a host name or an https address, 1 to 300 characters; the host
/// rule is applied by the handler before anything is sent), the access token of his own application there (16 to 200 visible ASCII
/// characters, trimmed), an optional name in Distill (empty = the account name on the instance), the processing mode from the first
/// pass on (<see cref="SourceProcessingMode.Distill"/> by default, or <see cref="SourceProcessingMode.NotifyOnly"/>; any other value
/// is refused), whether notify-only notes show a text preview (default true), whether messages that bots address to the owner are
/// read (default true), and optionally the icon (one of the allowed keys; absent or null = none). The token is a secret: never
/// logged or returned.
/// </summary>
public sealed class MastodonAccountInput
{
    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    [AccountIconKey]
    public string? IconKey { get; set; }

    [EnumDataType(typeof(SourceProcessingMode))]
    public SourceProcessingMode ProcessingMode { get; set; } = SourceProcessingMode.Distill;

    public bool NotifyPreviewEnabled { get; set; } = true;

    public bool IncludeBotMessages { get; set; } = true;

    [Required]
    [MaxLength(MastodonDefaults.MaxInstanceInputChars)]
    public string Instance { get; set; } = string.Empty;

    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    [RegularExpression(MastodonTokenRules.TokenPattern)]
    public string AccessToken { get; set; } = string.Empty;
}
