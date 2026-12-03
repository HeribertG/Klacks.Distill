// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The web link of a Misskey note or chat message on the owner's own server: <c>https://&lt;host&gt;/notes/&lt;note id&gt;</c> or
/// <c>https://&lt;host&gt;/chat/messages/&lt;message id&gt;</c>. Built at read time only from the account's stored host, validated again
/// here (<see cref="NetworkHostRule"/>, so a tampered row gives no link), and the id of the message's external id
/// (<see cref="MisskeyExternalId"/>, ASCII letters and digits only). Both parts are checked against their alphabet before they are put
/// into one fixed format, so no input can add a path segment, a query or a fragment; anything else gives null. The server is never
/// asked. A note of a remote author has a local id on the owner's server, so the local link always works.
/// </summary>
public sealed class MisskeyNoteLinkBuilder : INoteLinkBuilder
{
    private const string NoteLinkFormat = "https://{0}/notes/{1}";
    private const string ChatLinkFormat = "https://{0}/chat/messages/{1}";

    public SourceKind Kind => SourceKind.Misskey;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source)
    {
        var host = NetworkHostRule.Normalize(source.MailHost);
        if (host is null || !MisskeyExternalId.TryParse(source.ExternalId, out var kind, out var id))
        {
            return null;
        }

        var format = kind == MisskeyItemKind.Chat ? ChatLinkFormat : NoteLinkFormat;
        return string.Format(CultureInfo.InvariantCulture, format, host, id);
    }
}
