// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the owner enters to add a Misskey server: its address (a host name or an https address, 1 to 300 characters; the host rule is
/// applied by the handler before anything is sent), an optional name in Distill (empty = the server name), optionally the icon, the
/// processing mode from the first pass on (<see cref="SourceProcessingMode.Distill"/> by default, or
/// <see cref="SourceProcessingMode.NotifyOnly"/>; any other value is refused) and whether notify-only notes show a text preview
/// (default true). There is no secret: the token is obtained through the server's MiAuth consent page.
/// </summary>
public sealed class MisskeyServerInput
{
    [Required]
    [MaxLength(MisskeyDefaults.MaxServerInputChars)]
    public string Server { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    [AccountIconKey]
    public string? IconKey { get; set; }

    [EnumDataType(typeof(SourceProcessingMode))]
    public SourceProcessingMode ProcessingMode { get; set; } = SourceProcessingMode.Distill;

    public bool NotifyPreviewEnabled { get; set; } = true;
}
