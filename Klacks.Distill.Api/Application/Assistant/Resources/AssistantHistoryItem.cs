// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One message of the assistant history as the API returns it to the owner. The string form shows the id and the role, never the text.
/// </summary>
/// <param name="Id">The id of the stored message</param>
/// <param name="Role">Who wrote it</param>
/// <param name="Content">The message in plain text</param>
/// <param name="CreatedUtc">When it was stored</param>
public sealed record AssistantHistoryItem(Guid Id, AssistantRole Role, string Content, DateTime CreatedUtc)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(Assignment).Append(Id).Append(Separator);
        builder.Append(nameof(Role)).Append(Assignment).Append(Role);
        return true;
    }
}
