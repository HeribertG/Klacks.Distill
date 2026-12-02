// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What the owner chose for a new Discourse account while it is being authorised. Its string form shows the mode and the preview
/// switch only.
/// </summary>
/// <param name="DisplayName">The name the owner gave, or null for the forum title</param>
/// <param name="ProcessingMode">The processing mode of the new account</param>
/// <param name="NotifyPreviewEnabled">Whether a notify-only note shows a preview</param>
/// <param name="IconKey">The chosen icon, or null</param>
public sealed record DiscourseAuthorisationOptions(
    string? DisplayName, SourceProcessingMode ProcessingMode, bool NotifyPreviewEnabled, string? IconKey)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ProcessingMode)).Append(" = ").Append(ProcessingMode)
            .Append(", ").Append(nameof(NotifyPreviewEnabled)).Append(" = ").Append(NotifyPreviewEnabled);
        return true;
    }
}
