// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One message of the assistant's running thread: the owner's question or the final answer of a completed turn, stored in plain text
/// (the pseudonyms of a turn live in memory only). Tool calls, tool results and failed or cancelled turns are never stored. A row is
/// deleted after the retention time and when the owner clears the history. The class has no string form of its own, so a log line or an
/// exception that prints it shows the type name and never the content.
/// </summary>
public class AssistantMessage
{
    public Guid Id { get; set; }

    public AssistantRole Role { get; set; }

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }
}
