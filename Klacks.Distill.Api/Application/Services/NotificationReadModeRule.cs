// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// How much of a notification a notification-list source reads: <see cref="StricterMode"/> is Distill only when both the mode the
/// pass was given and the account's effective mode (<see cref="SourceProcessingRules.EffectiveMode"/>) are Distill;
/// <see cref="ReadModeOf"/> gives the text in Distill mode, else a preview or nothing by the account's preview switch;
/// <see cref="StoredModeOf"/> is the mode of a stored entry read again.
/// </summary>
internal static class NotificationReadModeRule
{
    /// <param name="mode">The mode the pass was given</param>
    /// <param name="account">The account, whose kind and stored mode give its effective mode</param>
    internal static SourceProcessingMode StricterMode(SourceProcessingMode mode, SourceAccount account) =>
        mode == SourceProcessingMode.Distill
        && SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.Distill
            ? SourceProcessingMode.Distill
            : SourceProcessingMode.NotifyOnly;

    /// <param name="mode">The mode after <see cref="StricterMode"/></param>
    /// <param name="account">The account, whose preview switch decides in notify-only mode</param>
    internal static NotificationReadMode ReadModeOf(SourceProcessingMode mode, SourceAccount account) =>
        mode == SourceProcessingMode.Distill ? NotificationReadMode.Text
        : account.NotifyPreviewEnabled ? NotificationReadMode.Preview
        : NotificationReadMode.None;

    /// <summary>
    /// The read mode of a stored entry read again: preview or nothing when it was captured excluded from the AI, else as a Distill pass
    /// of the account would read it.
    /// </summary>
    /// <param name="account">The account, whose effective mode and preview switch decide</param>
    /// <param name="excludedFromAi">Whether the stored reference is excluded from the AI</param>
    internal static NotificationReadMode StoredModeOf(SourceAccount account, bool excludedFromAi) =>
        ReadModeOf(excludedFromAi ? SourceProcessingMode.NotifyOnly : StricterMode(SourceProcessingMode.Distill, account), account);
}
