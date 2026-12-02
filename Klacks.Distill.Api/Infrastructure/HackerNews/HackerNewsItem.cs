// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// One Hacker News item as Distill reads it, every value re-validated by <see cref="HackerNewsItemMapper"/>. Its string form shows only
/// the id and the type, never the author, the title or the text.
/// </summary>
/// <param name="Id">The item id</param>
/// <param name="Type">The item type as given (story, comment, poll, job, pollopt), or null</param>
/// <param name="By">The author's user name when it has the shape of one, else null</param>
/// <param name="CreatedUtc">The creation time, or null when missing or out of range</param>
/// <param name="Html">The raw HTML text, cut before it is ever parsed</param>
/// <param name="Title">The cleaned title of a story or poll, or null</param>
/// <param name="Parent">The id of the parent item, or null</param>
/// <param name="Kids">The ids of the direct replies, capped</param>
/// <param name="Deleted">True when the item is deleted</param>
/// <param name="Dead">True when the item is dead</param>
public sealed record HackerNewsItem(
    string Id,
    string? Type,
    string? By,
    DateTime? CreatedUtc,
    string? Html,
    string? Title,
    string? Parent,
    IReadOnlyList<string> Kids,
    bool Deleted,
    bool Dead)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id).Append(", ").Append(nameof(Type)).Append(" = ").Append(Type);
        return true;
    }
}
