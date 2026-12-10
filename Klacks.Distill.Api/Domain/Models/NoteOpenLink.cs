// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The open link of one note: what it shows, how the UI gets it, and the address when it is delivered directly (null on request).
/// The string form leaves the URL out: a Gmail search URL carries the Message-ID and the mailbox address.
/// </summary>
/// <param name="Kind">Exact message, search or mailbox start page</param>
/// <param name="Via">Directly in the list, or on request at click time</param>
/// <param name="Url">The checked address for <see cref="NoteOpenVia.Direct"/>; null for <see cref="NoteOpenVia.OnRequest"/> and <see cref="NoteOpenVia.SetUp"/></param>
public sealed record NoteOpenLink(NoteOpenLinkKind Kind, NoteOpenVia Via, string? Url)
{
    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    public static NoteOpenLink Direct(NoteOpenLinkKind kind, string url) => new(kind, NoteOpenVia.Direct, url);

    public static NoteOpenLink OnRequest() => new(NoteOpenLinkKind.Exact, NoteOpenVia.OnRequest, null);

    public static NoteOpenLink SetUpFirst() => new(NoteOpenLinkKind.Exact, NoteOpenVia.SetUp, null);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(Assignment).Append(Kind).Append(MemberSeparator)
            .Append(nameof(Via)).Append(Assignment).Append(Via);
        return true;
    }
}
