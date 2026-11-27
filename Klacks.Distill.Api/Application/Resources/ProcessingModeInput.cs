// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The processing mode of a chat account (<c>Distill</c> or <c>NotifyOnly</c>, required, a defined value of the enum, decision D25)
/// and, optionally, whether its notify-only notes show a text preview (design Amendment A) and whether messages that bots and apps
/// address to the owner are read; a switch left out keeps its stored value.
/// </summary>
public sealed class ProcessingModeInput
{
    [Required]
    [EnumDataType(typeof(SourceProcessingMode))]
    public SourceProcessingMode? Mode { get; set; }

    public bool? NotifyPreviewEnabled { get; set; }

    public bool? IncludeBotMessages { get; set; }
}
