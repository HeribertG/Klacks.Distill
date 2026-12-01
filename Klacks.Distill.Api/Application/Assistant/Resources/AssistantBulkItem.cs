// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One bulk message as the assistant model may see it: header data and the pre-check state, never an external id. The string form
/// shows the id and the platform, never a text.
/// </summary>
/// <param name="Id">The id of the message reference</param>
/// <param name="ReceivedUtc">When the message was received</param>
/// <param name="Platform">Where the message came from</param>
/// <param name="AccountName">The display name the owner gave the account</param>
/// <param name="SenderName">The sender's name as stored</param>
/// <param name="SenderAddress">The sender's address as stored</param>
/// <param name="Subject">The subject as stored</param>
/// <param name="PreChecked">True when the relevance check has run</param>
/// <param name="Promoted">True when the owner promoted the message for a check</param>
public sealed record AssistantBulkItem(
    Guid Id,
    DateTime ReceivedUtc,
    MessagePlatform Platform,
    string AccountName,
    string SenderName,
    string SenderAddress,
    string Subject,
    bool PreChecked,
    bool Promoted)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(Assignment).Append(Id).Append(Separator);
        builder.Append(nameof(Platform)).Append(Assignment).Append(Platform);
        return true;
    }
}
