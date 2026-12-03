// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One source account as the assistant model may see it: the display name the owner gave it, its kind, whether it is read, when it
/// was last read, the code of its last error, whether it needs a new sign-in and its effective mode. No host, user name, folder,
/// icon or secret.
/// </summary>
/// <param name="Id">The id of the account</param>
/// <param name="DisplayName">The display name the owner gave the account</param>
/// <param name="Kind">Mail, Slack, Telegram, WhatsApp, Signal, Mastodon, HackerNews, Discourse or Misskey</param>
/// <param name="IsEnabled">Whether passes read the account</param>
/// <param name="LastSyncUtc">When the account was last read; null when never</param>
/// <param name="LastError">A plain error code such as SlackRateLimited, or Other for any other stored text; null when there is no error</param>
/// <param name="NeedsSignIn">Whether the provider rejected the stored secret</param>
/// <param name="EffectiveMode">Distill (its messages may go through a model) or NotifyOnly</param>
public sealed record AssistantAccountItem(
    Guid Id,
    string DisplayName,
    SourceKind Kind,
    bool IsEnabled,
    DateTime? LastSyncUtc,
    string? LastError,
    bool NeedsSignIn,
    SourceProcessingMode EffectiveMode)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(Assignment).Append(Id).Append(Separator);
        builder.Append(nameof(Kind)).Append(Assignment).Append(Kind).Append(Separator);
        builder.Append(nameof(EffectiveMode)).Append(Assignment).Append(EffectiveMode);
        return true;
    }
}
