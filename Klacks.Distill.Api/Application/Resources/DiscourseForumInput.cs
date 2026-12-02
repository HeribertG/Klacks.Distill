// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the owner enters to add a Discourse forum: its address (a host name or an https address, 1 to 300 characters; the host rule is
/// applied by the handler before anything is sent), an optional name in Distill (empty = the forum title), optionally the icon, the
/// processing mode from the first pass on (<see cref="SourceProcessingMode.Distill"/> by default, or
/// <see cref="SourceProcessingMode.NotifyOnly"/>; any other value is refused) and whether notify-only notes show a text preview
/// (default true). There is no secret: the key is obtained through the forum's device authorisation.
/// </summary>
public sealed class DiscourseForumInput
{
    [Required]
    [MaxLength(DiscourseDefaults.MaxForumInputChars)]
    public string Forum { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string? DisplayName { get; set; }

    [AccountIconKey]
    public string? IconKey { get; set; }

    [EnumDataType(typeof(SourceProcessingMode))]
    public SourceProcessingMode ProcessingMode { get; set; } = SourceProcessingMode.Distill;

    public bool NotifyPreviewEnabled { get; set; } = true;
}
