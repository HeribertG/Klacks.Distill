// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One <c>message</c> line of a helper after parsing (contract section 5), in memory only. <see cref="ReceivedUtc"/> is the sender's
/// time, clamped to the server's when it lies more than a day ahead. <see cref="ContentLabel"/> is the <c>preview.*</c> label key of a
/// message without text (null for text). <see cref="PreviewText"/> is the start of the other person's text (at most 600 code points)
/// or null. The string form shows the sequence number, the external id and the context only: never text, a name, a label or a key.
/// </summary>
public sealed record LinkedDeviceMessage(
    long Seq,
    string ExternalId,
    string ChatKey,
    bool ChatIsGroup,
    string ChatLabel,
    string SenderKey,
    string SenderName,
    bool SenderIsBot,
    ChatContext Context,
    DateTime ReceivedUtc,
    bool Disappearing,
    bool ViewOnce,
    bool Restricted,
    bool FromMe,
    string? ContentLabel,
    string? PreviewText)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Seq)).Append(" = ").Append(Seq)
            .Append(", ").Append(nameof(ExternalId)).Append(" = ").Append(ExternalId?.Length ?? 0)
            .Append(", ").Append(nameof(Context)).Append(" = ").Append(Context);
        return true;
    }
}
